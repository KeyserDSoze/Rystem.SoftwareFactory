"""Orchestrate disposable Tart VMs. Generated code never runs on this host."""
import io
import ipaddress
import json
import os
from pathlib import Path
import re
import subprocess
import tarfile
import time
import uuid
import zipfile

import runner

HERE = Path(__file__).resolve().parent
config_path = Path(os.environ["FACTORY_NATIVE_CONFIG"]).expanduser().resolve(strict=True)
config = json.loads(config_path.read_text())
profiles = config["profiles"]
native = {"ios", "android", "unreal", "blender"}
if not profiles or any(p not in native for p in profiles):
    raise SystemExit("Configure at least one supported native profile.")
for profile in profiles.values():
    for key in ("template", "user", "hostKeyAlias"):
        if not re.fullmatch(r"[A-Za-z0-9._-]+", profile[key]):
            raise SystemExit("Invalid native profile " + key)
    for key in ("identityFile", "knownHostsFile"):
        if not Path(profile[key]).expanduser().is_file():
            raise SystemExit("Missing native SSH file: " + key)

capabilities = list(profiles)
if config.get("managed", False):
    capabilities += ["dotnet", "react"]


def command(args, timeout=300):
    return subprocess.run(args, capture_output=True, text=True, timeout=timeout, check=True).stdout.strip()


def payload(archive, tools):
    buffer = io.BytesIO()
    with tarfile.open(fileobj=buffer, mode="w") as tar:
        files = {"project.zip": archive, "tools.json": json.dumps(tools).encode(),
                 "native_guest.py": (HERE / "native_guest.py").read_bytes(),
                 "native_blender_tests.py": (HERE / "native_blender_tests.py").read_bytes()}
        for name, data in files.items():
            info = tarfile.TarInfo(name)
            info.size = len(data)
            info.mode = 0o600
            tar.addfile(info, io.BytesIO(data))
    return buffer.getvalue()


def ssh(profile, address):
    return ["ssh", "-F", "/dev/null", "-T", "-o", "BatchMode=yes", "-o", "IdentitiesOnly=yes",
            "-o", "IdentityAgent=none", "-o", "StrictHostKeyChecking=yes", "-o", "ConnectTimeout=5",
            "-o", "GlobalKnownHostsFile=/dev/null", "-o", "HostKeyAlias=" + profile["hostKeyAlias"],
            "-o", "UserKnownHostsFile=" + str(Path(profile["knownHostsFile"]).expanduser().resolve()),
            "-i", str(Path(profile["identityFile"]).expanduser().resolve()), profile["user"] + "@" + address]


def verify_native(platform, archive):
    profile = profiles[platform]
    vm = "factory-" + uuid.uuid4().hex
    cloned = False
    process = None
    try:
        command(["tart", "clone", profile["template"], vm])
        cloned = True
        process = subprocess.Popen(["tart", "run", "--no-graphics", "--net-host", vm],
                                   stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        deadline = time.monotonic() + 180
        address = None
        while time.monotonic() < deadline and process.poll() is None:
            try:
                candidate = command(["tart", "ip", vm], timeout=10)
                ipaddress.ip_address(candidate)
                subprocess.run(ssh(profile, candidate) + ["true"], stdout=subprocess.DEVNULL,
                               stderr=subprocess.DEVNULL, timeout=8, check=True)
                address = candidate
                break
            except (ValueError, subprocess.SubprocessError):
                time.sleep(2)
        if not address:
            raise RuntimeError("The VM did not become available with the pinned SSH host key.")
        folder = "/tmp/" + vm
        remote = (f"umask 077; mkdir {folder} && tar -xf - -C {folder} && "
                  f"/usr/bin/env python3 {folder}/native_guest.py {platform} {folder}/project.zip {folder}/tools.json")
        response = subprocess.run(ssh(profile, address) + [remote], input=payload(archive, profile.get("tools", {})),
                                  capture_output=True, timeout=2400, check=True)
        return json.loads(response.stdout)
    finally:
        if cloned:
            try:
                subprocess.run(["tart", "stop", vm], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=60, check=False)
            finally:
                if process and process.poll() is None:
                    process.terminate()
                    try:
                        process.wait(timeout=15)
                    except subprocess.TimeoutExpired:
                        process.kill()
                        process.wait()
                command(["tart", "delete", vm], timeout=120)


def verify(job):
    archive = runner.archive_for(job)
    with zipfile.ZipFile(io.BytesIO(archive)) as z:
        platforms = json.loads(z.read("platforms.json"))
    if not platforms or any(p not in capabilities for p in platforms):
        raise RuntimeError("The job requires an unsupported platform.")
    results = []
    managed = [p for p in platforms if p in ("dotnet", "react")]
    if managed:
        results.append(runner.verify_docker(archive, job["phase"], managed))
    for platform in platforms:
        if platform in native:
            results.append(verify_native(platform, archive))
    return runner.attach_report(runner.combine(results, job["phase"]), archive)


if __name__ == "__main__":
    runner.serve(capabilities, verify)
