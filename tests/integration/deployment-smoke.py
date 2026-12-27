"""Check the deployed web proxy, authentication and persistent API storage."""
import json
from pathlib import Path
import sys
import time
import uuid
from urllib.error import HTTPError, URLError
from urllib.request import Request, urlopen

base = sys.argv[1].rstrip("/")
env = dict(line.split("=", 1) for line in (Path(__file__).resolve().parents[2] / ".env").read_text().splitlines()
           if line and not line.startswith("#") and "=" in line)
token = env["FACTORY_ADMIN_TOKEN"]


def request(path, body=None, authenticated=True):
    headers = {"Authorization": "Bearer " + token} if authenticated else {}
    if body is not None:
        headers["Content-Type"] = "application/json"
    data = json.dumps(body).encode() if body is not None else None
    with urlopen(Request(base + path, data=data, headers=headers), timeout=10) as response:
        return json.load(response)


for attempt in range(60):
    try:
        if request("/health", authenticated=False)["status"] == "ok":
            break
    except (OSError, URLError, ValueError):
        pass
    time.sleep(2)
else:
    raise SystemExit("Deployment did not become healthy.")

try:
    request("/api/suites", authenticated=False)
    raise SystemExit("Unauthenticated request was accepted.")
except HTTPError as exc:
    if exc.code != 401:
        raise

name = "deployment-smoke-" + uuid.uuid4().hex
created = request("/api/suites", {"name": name})
suites = request("/api/suites")
if not any(s["value"]["id"] == created["id"] and s["value"]["name"] == name for s in suites):
    raise SystemExit("Created suite was not returned by storage.")
print("Deployment smoke test passed.")
