"""Host-side worker. Only Docker containers execute generated code."""
import json
import os
from pathlib import Path
import subprocess
import tempfile
import time
import uuid
from urllib.parse import urlparse
from urllib.request import Request, urlopen

base = os.environ.get("FACTORY_URL", "http://127.0.0.1:8080").rstrip("/")
token = os.environ["FACTORY_RUNNER_TOKEN"]
image = os.environ.get("FACTORY_RUNNER_IMAGE", "software-factory-runner:local")
url = urlparse(base)
if url.scheme != "https" and not (url.scheme == "http" and url.hostname in ("127.0.0.1", "localhost", "::1")):
    raise SystemExit("Use HTTPS or a loopback HTTP address.")


def call(path, body=None, binary=False):
    data = json.dumps(body).encode() if body is not None else None
    headers = {"Authorization": "Bearer " + token}
    if data is not None:
        headers["Content-Type"] = "application/json"
    with urlopen(Request(base + "/api/runner/jobs" + path, data=data, headers=headers), timeout=60) as response:
        raw = response.read()
        return raw if binary else (json.loads(raw) if raw else None)


def verify(job):
    archive = call(f"/{job['id']}/archive?lease={job['lease']}", binary=True)
    with tempfile.TemporaryDirectory() as temp:
        path = Path(temp) / "project.zip"
        path.write_bytes(archive)
        path.chmod(0o444)
        container = "factory-verify-" + uuid.uuid4().hex
        command = ["docker", "run", "--rm", "--name", container, "--network", "none", "--read-only",
                   "--cap-drop", "ALL", "--security-opt", "no-new-privileges",
                   "--pids-limit", "256", "--memory", "4g", "--cpus", "2",
                   "--tmpfs", "/work:rw,exec,size=3g,mode=1777",
                   "--tmpfs", "/tmp:rw,exec,size=3g,mode=1777",
                   "--mount", f"type=bind,source={path},target=/input/project.zip,readonly",
                   image, job["phase"]]
        try:
            result = subprocess.run(command, capture_output=True, text=True, timeout=1200, check=False)
        finally:
            subprocess.run(["docker", "rm", "-f", container], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, check=False)
        if result.returncode:
            raise RuntimeError("Container failed: " + result.stderr[-3000:])
        return json.loads(result.stdout)


while True:
    try:
        job = call("/claim", {})
        if job is None:
            time.sleep(5)
            continue
        try:
            result = verify(job)
        except Exception as exc:
            result = {"passed": False, "expectedFailure": False, "summary": "Runner error: " + str(exc)[:3000]}
        call(f"/{job['id']}/complete", {"lease": job["lease"], **result})
    except Exception as exc:
        print("Worker request failed:", type(exc).__name__, flush=True)
        time.sleep(5)
