"""Run reproducible quality checks and write a summary of actual outcomes."""
import argparse
import html
import json
from pathlib import Path
import shutil
import subprocess
from datetime import datetime, timezone

root = Path(__file__).resolve().parents[1]
parser = argparse.ArgumentParser()
parser.add_argument("--full", action="store_true", help="Include dependency and container filesystem scans")
args = parser.parse_args()
checks = []
solutions = sorted(root.glob("*.slnx"))
if solutions:
    checks.append(("Backend tests", ["dotnet", "test", solutions[0].name]))
if (root / "src/frontend/package.json").exists():
    checks += [
        ("Frontend build", ["npm", "run", "build", "--prefix", "src/frontend"]),
    ]
    import json as package_json
    package = package_json.loads((root / "src/frontend/package.json").read_text())
    if "test" in package.get("scripts", {}):
        checks.append(("Frontend unit tests", ["npm", "test", "--prefix", "src/frontend"]))
if not checks:
    raise SystemExit("No supported checks found.")
if args.full:
    if solutions:
        checks.append(("NuGet audit", ["dotnet", "list", solutions[0].name, "package", "--vulnerable", "--include-transitive"]))
    if (root / "src/frontend/package.json").exists():
        checks.append(("npm audit", ["npm", "audit", "--prefix", "src/frontend"]))
    checks.append(("Trivy filesystem scan", ["trivy", "fs", "--scanners", "vuln,secret,misconfig", "--exit-code", "1", "."]))
results = []
for name, command in checks:
    if not shutil.which(command[0]):
        results.append({"name": name, "status": "unavailable", "exitCode": None})
        continue
    try:
        run = subprocess.run(command, cwd=root, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                             text=True, timeout=1200, check=False)
        results.append({"name": name, "status": "passed" if run.returncode == 0 else "failed",
                        "exitCode": run.returncode})
    except subprocess.TimeoutExpired:
        results.append({"name": name, "status": "timeout", "exitCode": None})

out = root / "reports" / "quality"
out.mkdir(parents=True, exist_ok=True)
stamp = datetime.now(timezone.utc).isoformat()
data = {"generatedAt": stamp, "scope": "full" if args.full else "standard", "checks": results}
(out / "results.json").write_text(json.dumps(data, indent=2) + "\n")
lines = ["# Quality report", "", f"Generated {stamp}", "", "| Check | Result |", "| --- | --- |"]
lines += [f"| {r['name']} | {r['status']} |" for r in results]
lines += ["", "Exit codes describe tool execution. Review tool-specific findings before making security claims."]
report = "\n".join(lines) + "\n"
(out / "report.md").write_text(report)
(out / "report.html").write_text("<!doctype html><meta charset=utf-8><title>Quality report</title><pre>" + html.escape(report) + "</pre>")
print(report)
raise SystemExit(0 if all(r["status"] == "passed" for r in results) else 1)
