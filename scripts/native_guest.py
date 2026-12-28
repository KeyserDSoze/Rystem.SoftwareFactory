"""Runs inside a disposable VM. Never invoke this on a host with generated projects."""
import json
import os
from pathlib import Path, PurePosixPath
import subprocess
import sys
import tempfile
import time
import xml.etree.ElementTree as ET
import zipfile


def run(args, cwd, timeout=900, env=None):
    p = subprocess.run(args, cwd=cwd, env=env, text=True, capture_output=True, timeout=timeout)
    return p.returncode, (p.stdout + p.stderr)[-6000:]


def require(args, cwd, timeout=900):
    code, output = run(args, cwd, timeout)
    if code:
        raise RuntimeError(f"{args[0]} failed: {output}")
    return output


def extract(archive, root):
    root.mkdir()
    with zipfile.ZipFile(archive) as z:
        if sum(i.file_size for i in z.infolist()) > 100_000_000:
            raise ValueError("Archive exceeds size limit.")
        seen = set()
        for item in z.infolist():
            path = PurePosixPath(item.filename)
            if path.is_absolute() or ".." in path.parts or "\\" in item.filename or ":" in item.filename:
                raise ValueError("Unsafe archive path.")
            if item.is_dir():
                continue
            key = str(path).lower()
            if key in seen:
                raise ValueError("Duplicate archive path.")
            seen.add(key)
            target = root.joinpath(*path.parts)
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_bytes(z.read(item))


def result(platform, total, failures, code=0, detail="", checks=None):
    if total < 1 or failures > total or failures < 0 or (code != 0 and not failures):
        raise RuntimeError(f"{platform}: no valid test results. {detail}")
    return {"passed": failures == 0 and code == 0, "expectedFailure": failures > 0,
            "summary": f"{platform}: {total} executed, {failures} failed.", "infrastructureError": False,
            "checks": checks if checks is not None else [{"name": f"{platform} test summary ({total} executed)",
                "status": "failed" if failures else "passed", "platform": platform.lower()}]}


def ios(root, tools, temp):
    project = root / "src/ios"
    require([tools.get("xcodegen", "xcodegen"), "generate", "--spec", "project.yml"], project)
    destination = tools.get("destination")
    if not destination:
        raise ValueError("An iOS simulator destination is required.")
    xcode = tools.get("xcodebuild", "xcodebuild")
    common = [xcode, "-project", "FactoryApp.xcodeproj", "-scheme", "FactoryApp",
              "-destination", destination, "-derivedDataPath", str(temp / "derived")]
    require(common + ["build-for-testing"], project)
    bundle = temp / "results.xcresult"
    code, output = run(common + ["test-without-building", "-resultBundlePath", str(bundle)], project)
    data = json.loads(require([tools.get("xcrun", "xcrun"), "xcresulttool", "get", "test-results",
                               "summary", "--path", str(bundle)], project))
    tree = json.loads(require([tools.get("xcrun", "xcrun"), "xcresulttool", "get", "test-results",
                               "tests", "--path", str(bundle)], project))
    def cases(nodes):
        for node in nodes:
            status = {"Passed": "passed", "Failed": "failed", "Skipped": "skipped"}.get(node.get("result"))
            if node.get("nodeType") == "Test Case" and status:
                yield {"name": str(node.get("name", "iOS test"))[:500], "status": status, "platform": "ios"}
            yield from cases(node.get("children", []))
    checks = list(cases(tree.get("testNodes", [])))
    return result("iOS", int(data["passedTests"]) + int(data["failedTests"]), int(data["failedTests"]), code, output, checks or None)


def android(root, tools, temp):
    avd = tools.get("avd")
    if not avd:
        raise ValueError("An Android AVD is required.")
    emulator = subprocess.Popen([tools.get("emulator", "emulator"), "-avd", avd, "-no-window",
                                 "-no-audio", "-no-snapshot", "-no-boot-anim"],
                                stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    try:
        adb = tools.get("adb", "adb")
        deadline = time.monotonic() + 180
        while time.monotonic() < deadline and emulator.poll() is None:
            code, output = run([adb, "shell", "getprop", "sys.boot_completed"], root, timeout=10)
            if code == 0 and output.strip() == "1":
                break
            time.sleep(2)
        else:
            raise RuntimeError("The Android emulator did not boot.")
        return android_tests(root, tools, temp)
    finally:
        emulator.terminate()
        try:
            emulator.wait(timeout=15)
        except subprocess.TimeoutExpired:
            emulator.kill()
            emulator.wait()


def android_tests(root, tools, temp):
    project = root / "src/android"
    gradle = [tools.get("gradle", "gradle"), "--offline", "--no-daemon"]
    require(gradle + ["assembleDebug", "assembleDebugAndroidTest"], project)
    codes, logs = [], []
    for task in ("testDebugUnitTest", "connectedDebugAndroidTest"):
        code, output = run(gradle + [task], project)
        codes.append(code)
        logs.append(output)
    counts = []
    checks = []
    for pattern in ("app/build/test-results/testDebugUnitTest/**/*.xml",
                    "app/build/outputs/androidTest-results/connected/**/*.xml"):
        reports = list(project.glob(pattern))
        if not reports:
            raise RuntimeError("Missing Android test reports. " + "\n".join(logs)[-4000:])
        cases = [case for report in reports for case in ET.parse(report).iter("testcase")]
        executed = [c for c in cases if c.find("skipped") is None]
        failed = sum(c.find("failure") is not None or c.find("error") is not None for c in executed)
        if not executed:
            raise RuntimeError("Android reported no executed tests.")
        counts.append((len(executed), failed))
        for case in cases:
            status = ("skipped" if case.find("skipped") is not None else
                      "failed" if case.find("failure") is not None or case.find("error") is not None else "passed")
            checks.append({"name": (case.get("classname", "") + "." + case.get("name", "Android test"))[:500],
                           "status": status, "platform": "android"})
    total = sum(c[0] for c in counts)
    failures = sum(c[1] for c in counts)
    if any(codes) and not failures:
        raise RuntimeError("Gradle failed without a failing test. " + "\n".join(logs)[-4000:])
    return result("Android", total, failures, int(any(codes)), "\n".join(logs), checks)


def unreal(root, tools, temp):
    project = root / "src/unreal/FactoryGame.uproject"
    build = tools.get("build")
    editor = tools.get("editor")
    target = tools.get("target", "Mac")
    if not build or not editor:
        raise ValueError("Unreal requires configured build and editor executables.")
    require([build, "FactoryGameEditor", target, "Development", "-Project=" + str(project),
             "-WaitMutex"], project.parent)
    report = temp / "unreal-report"
    code, output = run([editor, str(project), "-unattended", "-nop4", "-NullRHI",
                        "-ExecCmds=Automation RunTests Project", "-TestExit=Automation Test Queue Empty",
                        "-ReportExportPath=" + str(report)], project.parent)
    data = json.loads((report / "index.json").read_text())
    tests = data.get("tests", [])
    if not tests or any(t.get("state") not in ("Success", "Fail") for t in tests):
        raise RuntimeError("Unreal did not finish its automation tests. " + output)
    return result("Unreal", len(tests), sum(t["state"] == "Fail" for t in tests), code, output,
                  [{"name": str(t.get("fullTestPath", t.get("testDisplayName", "Unreal test")))[:500],
                    "status": "failed" if t["state"] == "Fail" else "passed", "platform": "unreal"} for t in tests])


def blender(root, tools, temp):
    report = temp / "blender.json"
    env = dict(os.environ, FACTORY_BLENDER_REPORT=str(report), FACTORY_BLENDER_ROOT=str(root))
    code, output = run([tools.get("blender", "blender"), "--background", "--factory-startup",
                        "--python-exit-code", "1", "--python", str(Path(__file__).with_name("native_blender_tests.py"))],
                       root, env=env)
    if not report.exists():
        raise RuntimeError("Blender produced no test report. " + output)
    data = json.loads(report.read_text())
    if data["errors"]:
        raise RuntimeError("Blender test errors. " + data["details"])
    return result("Blender", data["total"], data["failures"], code, data["details"], data.get("checks"))


def main():
    platform, archive, config = sys.argv[1:]
    tools = json.loads(Path(config).read_text())
    with tempfile.TemporaryDirectory() as work:
        temp = Path(work)
        root = temp / "project"
        extract(archive, root)
        return {"ios": ios, "android": android, "unreal": unreal, "blender": blender}[platform](root, tools, temp)


if __name__ == "__main__":
    try:
        answer = main()
    except Exception as exc:
        answer = {"passed": False, "expectedFailure": False, "infrastructureError": True,
                  "summary": "Native verification error: " + str(exc)[-4000:]}
    print(json.dumps(answer))
