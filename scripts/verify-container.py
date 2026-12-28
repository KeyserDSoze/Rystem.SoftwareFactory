"""Runs only inside the isolated verification container."""
import json
import os
from pathlib import Path, PurePosixPath
import shutil
import subprocess
import sys
import xml.etree.ElementTree as ET
import zipfile

ROOT = Path("/work/project")
phase = sys.argv[1]
summary = []
checks = []
failed = False


def run(args, cwd=ROOT, timeout=600, stdout_only=False):
    result = subprocess.run(args, cwd=cwd, text=True, capture_output=True, timeout=timeout, check=False)
    return result.returncode, result.stdout if stdout_only else result.stdout + result.stderr


def require(args, cwd=ROOT):
    code, output = run(args, cwd)
    if code:
        raise RuntimeError("Command failed: " + args[0] + "\n" + output[-5000:])
    return output


def extract():
    ROOT.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile("/input/project.zip") as archive:
        if sum(item.file_size for item in archive.infolist()) > 100_000_000:
            raise ValueError("Archive exceeds size limit.")
        for item in archive.infolist():
            path = PurePosixPath(item.filename)
            if path.is_absolute() or ".." in path.parts or "\\" in item.filename or ":" in item.filename:
                raise ValueError("Unsafe archive path.")
            if item.is_dir():
                continue
            destination = ROOT.joinpath(*path.parts)
            destination.parent.mkdir(parents=True, exist_ok=True)
            with archive.open(item) as source, destination.open("wb") as target:
                shutil.copyfileobj(source, target)


try:
    if phase not in ("red", "green"):
        raise ValueError("Unknown verification phase.")
    os.environ["PW_DISABLE_TS_ESM"] = "1"
    os.environ["DOTNET_NOLOGO"] = "1"
    os.environ["HOME"] = "/tmp/home"
    os.environ["DOTNET_CLI_HOME"] = "/tmp/home"
    os.environ["NUGET_PACKAGES"] = "/tmp/nuget"
    os.environ["NPM_CONFIG_CACHE"] = "/tmp/npm-cache"
    Path("/tmp/home").mkdir(exist_ok=True)
    shutil.copytree("/opt/nuget", "/tmp/nuget")
    shutil.copytree("/opt/npm-cache", "/tmp/npm-cache")
    extract()
    requested = json.loads((ROOT / "platforms.json").read_text())
    selected = os.environ.get("FACTORY_VERIFY_PLATFORMS", ",".join(requested)).split(",")
    if not selected or any(p not in ("dotnet", "react") or p not in requested for p in selected):
        raise ValueError("This container verifies selected .NET and React platforms only.")
    platforms = selected
    if "dotnet" in platforms:
        project = "tests/backend/Factory.Project.Tests.csproj"
        require(["dotnet", "restore", project, "--source", "/tmp/nuget"])
        code, output = run(["dotnet", "test", project, "--no-restore", "-m:1", "-nr:false",
                            "--logger", "trx", "--results-directory", "/tmp/results"])
        reports = list(Path("/tmp/results").glob("*.trx"))
        if not reports:
            raise RuntimeError("No xUnit test report.\n" + output[-5000:])
        counts = []
        cases = []
        for report in reports:
            root = ET.parse(report).getroot()
            counter = root.find(".//{*}Counters")
            if counter is None:
                raise RuntimeError("Missing xUnit counters.")
            counts.append((int(counter.get("executed", "0")), int(counter.get("failed", "0")),
                           int(counter.get("error", "0"))))
            for item in root.findall(".//{*}UnitTestResult"):
                name = item.get("testName") or "Unnamed"
                status = {"Passed": "passed", "Failed": "failed", "NotExecuted": "skipped"}.get(item.get("outcome"))
                if status:
                    checks.append({"name": name[:500], "status": status, "platform": "dotnet"})
                cases.append(f"{name}: {item.get('outcome')}")
        executed, errors, invalid = map(sum, zip(*counts))
        if not executed or invalid or (code != 0 and not errors):
            raise RuntimeError("Invalid xUnit run.\n" + output[-5000:])
        failed |= errors > 0
        summary.append(f"xUnit: {executed} executed, {errors} failed.")
        summary.extend(cases[:250])
        if errors:
            summary.append(output[-3000:])
        if phase == "green":
            require(["dotnet", "build", "src/backend/Applications/Applications.csproj",
                     "--source", "/tmp/nuget", "-m:1", "-nr:false"])
    if "react" in platforms:
        if "dotnet" in platforms:
            require(["dotnet", "restore", "src/backend/Applications/Applications.csproj", "--source", "/tmp/nuget"])
        for folder in ("src/frontend", "tests/frontend"):
            require(["npm", "install", "--offline", "--ignore-scripts", "--no-audit", "--no-fund"], ROOT / folder)
        if phase == "green":
            require(["npm", "run", "build"], ROOT / "src/frontend")
        code, output = run(["./node_modules/.bin/playwright", "test", "--reporter=json"], ROOT / "tests/frontend", stdout_only=True)
        try:
            report = json.loads(output)
            stats = report["stats"]
            count = stats["expected"] + stats["unexpected"] + stats.get("flaky", 0)
            errors = stats["unexpected"]
        except (ValueError, KeyError) as exc:
            raise RuntimeError("No valid Playwright report.\n" + output[-5000:]) from exc
        if not count or (code != 0 and not errors):
            raise RuntimeError("Invalid Playwright run.\n" + output[-5000:])
        failed |= errors > 0
        summary.append(f"Playwright: {count} executed, {errors} failed.")
        def titles(suites):
            for suite in suites:
                for spec in suite.get("specs", []):
                    statuses = [result.get("status") for test in spec.get("tests", []) for result in test.get("results", [])]
                    status = "failed" if not spec.get("ok") else "passed" if "passed" in statuses else "skipped"
                    name = spec.get("title", "Unnamed")[:500]
                    checks.append({"name": name, "status": status, "platform": "react"})
                    yield name + ": " + status
                yield from titles(suite.get("suites", []))
        summary.extend(list(titles(report.get("suites", [])))[:250])
    checks.sort(key=lambda c: c["status"] != "failed")
    if len(platforms) > 1:
        checks = [c for p in platforms for c in [x for x in checks if x["platform"] == p][:500]]
    print(json.dumps({"passed": not failed, "expectedFailure": failed, "infrastructureError": False, "summary": "\n".join(summary)[:25000], "checks": checks[:1000]}))
except Exception as exc:
    print(json.dumps({"passed": False, "expectedFailure": False, "infrastructureError": True, "summary": ("Verification infrastructure error: " + str(exc))[:25000]}))
