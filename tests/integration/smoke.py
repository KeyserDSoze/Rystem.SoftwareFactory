"""Exercise the API with in-memory storage and no external AI calls."""
import json
import os
from pathlib import Path
import subprocess
import time
from urllib.error import HTTPError, URLError
from urllib.request import Request, urlopen
import zipfile
import io

root = Path(__file__).resolve().parents[2]
token = "integration-test-token-with-sufficient-length"
base = "http://127.0.0.1:5087"
env = {**os.environ, "Security__AdminToken": token, "Storage__UseMemory": "true",
       "ASPNETCORE_URLS": base, "DOTNET_NOLOGO": "1"}
process = subprocess.Popen(["dotnet", "src/backend/Applications/bin/Debug/net11.0/Applications.dll"],
                           cwd=root, env=env, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)


def call(path, body=None, authenticated=True, binary=False):
    headers = {"Authorization": "Bearer " + token} if authenticated else {}
    if body is not None:
        headers["Content-Type"] = "application/json"
    request = Request(base + path, data=json.dumps(body).encode() if body is not None else None, headers=headers)
    with urlopen(request, timeout=30) as response:
        data = response.read()
        return data if binary else json.loads(data)


try:
    for _ in range(120):
        try:
            call("/health", authenticated=False)
            break
        except (URLError, ConnectionError):
            if process.poll() is not None:
                raise RuntimeError("API exited during startup.")
            time.sleep(.25)
    else:
        raise RuntimeError("API did not start.")
    try:
        call("/api/projects", authenticated=False)
        raise AssertionError("Anonymous access was accepted.")
    except HTTPError as exc:
        assert exc.code == 401
    suite = call("/api/suites", {"name": "Suite"})
    project = call("/api/projects", {"name": "Inventory", "brief": "Track stock", "suiteId": suite["id"], "platforms": ["dotnet"]})
    path = "/api/projects/" + project["value"]["id"]
    features = [{"id": "stock", "name": "Stock", "description": "Track stock", "children": [],
                 "acceptanceCriteria": ["Stock is listed"], "flows": [{"id": "list-stock", "description": "List stock",
                 "featureIds": ["stock"], "steps": ["Open stock"], "expected": "Items are visible"}]}]
    project = call(path + "/design", {"revision": project["revision"], "features": features})
    project = call(path + "/approve-design", {"revision": project["revision"]})
    project = call(path + "/run", {"revision": project["revision"]})
    assert project["value"]["stage"] == "ScriptReady"
    archive = zipfile.ZipFile(io.BytesIO(call(path + "/archive", binary=True)))
    assert ".specify/templates/spec-template.md" in archive.namelist()
    assert "specs/001-stock/spec.md" in archive.namelist()
    try:
        call(path + "/approve-script", {"revision": 0})
        raise AssertionError("Stale revision was accepted.")
    except HTTPError as exc:
        assert exc.code == 409
    print("API smoke test passed.")
finally:
    process.terminate()
    process.wait(timeout=10)
