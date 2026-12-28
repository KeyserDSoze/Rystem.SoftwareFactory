"""Package a published client and the committed Compose stack into a release ZIP."""
import argparse
import io
from pathlib import Path
import subprocess
import tarfile
import tempfile
import zipfile

parser = argparse.ArgumentParser()
parser.add_argument("--rid", required=True, choices=["win-x64", "win-arm64", "osx-x64", "osx-arm64", "linux-x64", "linux-arm64"])
parser.add_argument("--version", required=True)
parser.add_argument("--ref", default="HEAD", help="Git tree or commit to package")
parser.add_argument("--client", type=Path, required=True)
parser.add_argument("--output", type=Path, required=True)
args = parser.parse_args()
if not args.version or any(c not in "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789.-" for c in args.version):
    parser.error("Invalid version")
root = Path(__file__).resolve().parents[1]
args.output.mkdir(parents=True, exist_ok=True)
with tempfile.TemporaryDirectory() as temp:
    bundle = Path(temp)
    stack = bundle / "stack"
    stack.mkdir()
    archive = subprocess.check_output(["git", "archive", args.ref], cwd=root)
    with tarfile.open(fileobj=io.BytesIO(archive)) as tar:
        tar.extractall(stack, filter="data")
    import shutil
    shutil.copytree(args.client, bundle / "client")
    executable = bundle / "client" / ("Factory.Local.exe" if args.rid.startswith("win-") else "Factory.Local")
    if not executable.is_file():
        raise SystemExit("Published client executable missing")
    if not args.rid.startswith("win-"):
        executable.chmod(0o755)
    (bundle / "bundle-version.txt").write_text(args.version + "\n")
    shell = bundle / "install.sh"
    shell.write_text('#!/bin/sh\nset -eu\ncd "$(dirname "$0")"\nexec ./client/Factory.Local install "$@"\n')
    shell.chmod(0o755)
    (bundle / "install.ps1").write_text('$ErrorActionPreference = "Stop"\n& (Join-Path $PSScriptRoot "client/Factory.Local.exe") install @args\nexit $LASTEXITCODE\n')
    target = args.output / ("software-factory-local-" + args.rid + ".zip")
    with zipfile.ZipFile(target, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=6) as out:
        for path in sorted(bundle.rglob("*")):
            if path.is_file():
                out.write(path, path.relative_to(bundle))
    print(target)
