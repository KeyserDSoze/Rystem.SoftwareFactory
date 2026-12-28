"""Host-side worker. Generated .NET and web code runs only in Docker."""
import hashlib
import json
import os
from pathlib import Path
import tempfile
import time
import uuid
from urllib.parse import urlparse
from urllib.request import HTTPRedirectHandler, Request, build_opener

base = os.environ.get("FACTORY_WORKER_URL", os.environ.get("FACTORY_URL", "http://127.0.0.1:8080")).rstrip("/")
registered = bool(os.environ.get("FACTORY_WORKER_TOKEN"))
token = os.environ.get("FACTORY_WORKER_TOKEN") or os.environ.get("FACTORY_RUNNER_TOKEN", "")
image = os.environ.get("FACTORY_RUNNER_IMAGE", "software-factory-runner:local")
url = urlparse(base)
if (not token or not url.hostname or url.username or url.password or url.query or url.fragment or
        (url.scheme != "https" and not (url.scheme == "http" and
         (url.hostname in ("127.0.0.1", "localhost", "::1") or os.environ.get("FACTORY_ALLOW_INSECURE_HTTP") == "1")))):
    raise SystemExit("Set a worker credential and use HTTPS or loopback HTTP. Remote HTTP requires explicit opt-in.")


class NoRedirect(HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        raise ValueError("Worker redirects are disabled.")


opener = build_opener(NoRedirect())


def call(path, body=None, binary=False):
    data = json.dumps(body).encode() if body is not None else None
    headers = {"Authorization": "Bearer " + token}
    if data is not None:
        headers["Content-Type"] = "application/json"
    route = "/api/worker/jobs" if registered else "/api/runner/jobs"
    with opener.open(Request(base + route + path, data=data, headers=headers), timeout=60) as response:
        raw = response.read(100_000_001)
        if len(raw) > 100_000_000:
            raise ValueError("Response exceeds size limit.")
        if binary:
            if registered and response.headers.get("X-Factory-Sha256", "").lower() != hashlib.sha256(raw).hexdigest():
                raise ValueError("Archive checksum mismatch.")
            return raw
        return json.loads(raw) if raw else None


def archive_for(job):
    return call(f"/{job['id']}/archive?lease={job['lease']}", binary=True)


def attach_report(result, archive):
    if registered and not result.get("infrastructureError"):
        checks = result.pop("checks", [])
        groups = {}
        for check in checks:
            groups.setdefault(check["platform"], []).append(check)
        selected = []
        if groups:
            limit = 1000 // len(groups)
            for group in groups.values():
                group.sort(key=lambda c: c["status"] != "failed")
                selected.extend(group[:limit])
        result["report"] = {"archiveSha256": hashlib.sha256(archive).hexdigest(), "checks": selected}
    return result


def verify_docker(archive, phase, platforms):
    import subprocess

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
                   "-e", "FACTORY_VERIFY_PLATFORMS=" + ",".join(platforms), image, phase]
        try:
            result = subprocess.run(command, capture_output=True, text=True, timeout=1200, check=False)
        finally:
            subprocess.run(["docker", "rm", "-f", container], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, check=False)
        if result.returncode:
            raise RuntimeError("Container failed: " + result.stderr[-3000:])
        return json.loads(result.stdout)


def combine(results, phase):
    """Infrastructure errors never count as expected failing tests."""
    if not results or any(r.get("infrastructureError") for r in results):
        raise RuntimeError("A platform could not run its tests.")
    if any(not isinstance(r.get("passed"), bool) for r in results):
        raise RuntimeError("Invalid platform result.")
    passed = all(r["passed"] for r in results)
    expected = not passed and all(r["passed"] or r.get("expectedFailure") for r in results)
    return {"passed": passed, "expectedFailure": expected,
            "summary": "\n".join(r["summary"] for r in results)[:25000] or "No test summary.",
            "infrastructureError": False, "checks": [c for r in results for c in r.get("checks", [])]}


def serve(capabilities, verify):
    while True:
        try:
            job = call("/claim", {"capabilities": capabilities})
            if job is None:
                time.sleep(5)
                continue
            try:
                result = verify(job)
            except Exception as exc:
                result = {"passed": False, "expectedFailure": False, "infrastructureError": True,
                          "summary": "Runner error: " + str(exc)[:3000]}
            call(f"/{job['id']}/complete", {"lease": job["lease"], **result})
        except Exception as exc:
            print("Worker request failed:", type(exc).__name__, flush=True)
            time.sleep(5)


def selected_platforms(job, archive):
    """The claimed job is authoritative. Older API versions omit platforms."""
    platforms = job.get("platforms")
    if platforms is None:
        import io
        import zipfile
        with zipfile.ZipFile(io.BytesIO(archive)) as z:
            platforms = json.loads(z.read("platforms.json"))
    allowed = {"dotnet", "react", "ios", "android", "unreal", "blender"}
    if (not isinstance(platforms, list) or not platforms or
            any(not isinstance(p, str) or p not in allowed for p in platforms) or
            len(set(platforms)) != len(platforms)):
        raise ValueError("Invalid job platforms.")
    return platforms


def verify(job):
    archive = archive_for(job)
    platforms = selected_platforms(job, archive)
    if any(p not in ("dotnet", "react") for p in platforms):
        raise ValueError("This worker cannot verify native platforms.")
    return attach_report(combine([verify_docker(archive, job["phase"], platforms)], job["phase"]), archive)


if __name__ == "__main__":
    serve(["dotnet", "react"], verify)
