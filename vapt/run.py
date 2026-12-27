"""Run OWASP ZAP against a local, authorized test deployment."""
import argparse
import json
from pathlib import Path
import subprocess
import tempfile
from urllib.parse import urlparse

parser = argparse.ArgumentParser()
parser.add_argument("--target", default="http://127.0.0.1:5173")
parser.add_argument("--active", action="store_true", help="Explicitly enable active scanning")
args = parser.parse_args()
url = urlparse(args.target)
if url.scheme not in ("http", "https") or url.hostname not in ("127.0.0.1", "localhost"):
    raise SystemExit("Use a local test deployment on loopback.")
root = Path(__file__).resolve().parents[1]
out = root / "reports" / "vapt"
out.mkdir(parents=True, exist_ok=True)
with tempfile.TemporaryDirectory() as temp:
    directory = Path(temp)
    directory.chmod(0o777)
    command = ["docker", "run", "--rm", "--network", "host", "-v", f"{directory}:/zap/wrk:rw",
               "ghcr.io/zaproxy/zaproxy:stable", "zap-full-scan.py" if args.active else "zap-baseline.py",
               "-t", args.target, "-J", "scan.json", "-r", "scan.html"]
    result = subprocess.run(command, check=False, timeout=1800)
    report = directory / "scan.json"
    if not report.exists():
        raise SystemExit("ZAP did not produce a report.")
    data = json.loads(report.read_text())
    alerts = [{"name": a.get("name"), "risk": a.get("riskdesc"), "count": a.get("count")}
              for site in data.get("site", []) for a in site.get("alerts", [])]
    # Retain only a summary. Raw scans can contain sensitive URLs and responses.
    (out / "results.json").write_text(json.dumps({"active": args.active, "exitCode": result.returncode,
                                                 "alerts": alerts}, indent=2) + "\n")
    lines = ["# ZAP report", "", "Mode: " + ("active" if args.active else "passive baseline"), ""]
    lines += [f"- {a['name']}: {a['risk']} ({a['count']})" for a in alerts]
    (out / "report.md").write_text("\n".join(lines) + "\n")
    print("\n".join(lines))
    raise SystemExit(0 if result.returncode == 0 else 1)
