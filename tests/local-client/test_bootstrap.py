"""Exercise the shell bootstrap without changing the host or contacting a network."""
import hashlib
import json
import os
from pathlib import Path
import platform
import shutil
import subprocess
import tempfile
import unittest
import zipfile


@unittest.skipUnless(platform.system() == "Linux", "Linux shell smoke tests")
class BootstrapTest(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.root = Path(self.temp.name)
        self.bin = self.root / "bin"
        self.bin.mkdir()
        self.script = self.root / "install.sh"
        shutil.copy(Path(__file__).resolve().parents[2] / "src/frontend/public/install.sh", self.script)
        self.env = dict(os.environ, PATH=str(self.bin) + os.pathsep + os.environ["PATH"],
                        FACTORY_BOOTSTRAP_ROOT=str(self.root), FACTORY_BOOTSTRAP_CALLS=str(self.root / "calls"))
        self.tool("docker", '#!/bin/sh\nexit 0\n')
        self.tool("id", '#!/bin/sh\nif [ "$1" = "-u" ]; then echo 1000; else echo testuser; fi\n')

    def tearDown(self):
        self.temp.cleanup()

    def tool(self, name, content):
        path = self.bin / name
        path.write_text(content)
        path.chmod(0o755)
        return path

    def run_script(self, *args):
        return subprocess.run(["sh", str(self.script), *args], env=self.env, text=True,
                              capture_output=True, timeout=30)

    def test_existing_docker_and_bundled_client(self):
        client = self.root / "client" / "Factory.Local"
        client.parent.mkdir()
        client.write_text('#!/bin/sh\nprintf "%s\\n" "$@" > "$FACTORY_BOOTSTRAP_CALLS"\n')
        client.chmod(0o755)
        result = self.run_script("--no-autostart", "--allow-pages")
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual((self.root / "calls").read_text().splitlines(), ["install", "--no-autostart", "--allow-pages"])

    def test_prerequisites_only_and_unknown_option(self):
        self.assertEqual(self.run_script("--prerequisites-only").returncode, 0)
        self.assertNotEqual(self.run_script("--unknown").returncode, 0)
        self.assertFalse((self.root / "calls").exists())

    def test_standalone_download_checks_checksum(self):
        arch = "arm64" if platform.machine() in ("aarch64", "arm64") else "x64"
        asset = f"software-factory-local-linux-{arch}.zip"
        archive = self.root / asset
        with zipfile.ZipFile(archive, "w") as out:
            item = zipfile.ZipInfo("client/Factory.Local")
            item.external_attr = 0o100755 << 16
            out.writestr(item, '#!/bin/sh\nprintf "%s\\n" "$@" > "$FACTORY_BOOTSTRAP_CALLS"\n')
        digest = hashlib.sha256(archive.read_bytes()).hexdigest()
        (self.root / "SHA256SUMS").write_text(f"{digest}  {asset}\n")
        (self.root / "releases.json").write_text(json.dumps([], indent=2))
        (self.root / "releases.json").write_text('[\n  {"tag_name": "factory-local-v1.0.1"}\n]\n')
        self.tool("curl", '''#!/usr/bin/env python3
import os, shutil, sys
from pathlib import Path
args = sys.argv[1:]
dest = Path(args[args.index("-o") + 1])
url = args[args.index("-o") - 1]
name = "releases.json" if "api.github.com" in url else url.rsplit("/", 1)[-1]
shutil.copy(Path(os.environ["FACTORY_BOOTSTRAP_ROOT"]) / name, dest)
''')
        result = self.run_script()
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertEqual((self.root / "calls").read_text().strip(), "install")
        (self.root / "calls").unlink()
        (self.root / "SHA256SUMS").write_text(f"{'0' * 64}  {asset}\n")
        result = self.run_script()
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("checksum", result.stderr.lower())
        self.assertFalse((self.root / "calls").exists())


if __name__ == "__main__":
    unittest.main()
