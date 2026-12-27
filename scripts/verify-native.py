"""Run a native platform's tests on an explicitly selected trusted host."""
import argparse
from pathlib import Path
import subprocess

parser = argparse.ArgumentParser()
parser.add_argument("platform", choices=["ios", "android", "unreal", "blender"])
parser.add_argument("project", type=Path, help="Trusted project directory")
parser.add_argument("--xcode-project", default="")
parser.add_argument("--scheme", default="")
parser.add_argument("--destination", default="")
parser.add_argument("--unreal-editor", default="UnrealEditor-Cmd")
parser.add_argument("--uproject", default="")
parser.add_argument("--test-filter", default="Project")
parser.add_argument("--blender", default="blender")
args = parser.parse_args()
root = args.project.resolve(strict=True)


def local_file(name):
    if not name:
        parser.error("A project file is required.")
    path = (root / name).resolve(strict=True)
    if not path.is_relative_to(root):
        parser.error("Project files must be inside the selected directory.")
    return str(path)


if args.platform == "ios":
    if not args.scheme or not args.destination:
        parser.error("iOS requires --xcode-project, --scheme and --destination.")
    command = ["xcodebuild", "-project", local_file(args.xcode_project), "-scheme", args.scheme,
               "-destination", args.destination, "test"]
elif args.platform == "android":
    wrapper = root / "gradlew"
    if not wrapper.is_file():
        parser.error("The Android project needs a Gradle wrapper.")
    command = [str(wrapper), "testDebugUnitTest", "connectedDebugAndroidTest"]
elif args.platform == "unreal":
    command = [args.unreal_editor, local_file(args.uproject), "-unattended", "-nop4", "-NullRHI",
               "-ExecCmds=Automation RunTests " + args.test_filter + ";Quit",
               "-TestExit=Automation Test Queue Empty", "-ReportExportPath=" + str(root / "reports/unreal")]
else:
    command = [args.blender, "--background", "--python", local_file("tests/blender/run_tests.py")]
raise SystemExit(subprocess.run(command, cwd=root, check=False).returncode)
