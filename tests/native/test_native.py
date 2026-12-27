import importlib
import io
import json
import os
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch, MagicMock
import zipfile

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "scripts"))
os.environ.setdefault("FACTORY_RUNNER_TOKEN", "test-token")
import native_guest
import runner


class NativeTests(unittest.TestCase):
    def test_result_distinguishes_assertions_from_infrastructure(self):
        self.assertTrue(native_guest.result("test", 2, 1, 1)["expectedFailure"])
        self.assertTrue(native_guest.result("test", 2, 0)["passed"])
        for total, failed, code in ((0, 0, 0), (1, 0, 1), (1, 2, 1)):
            with self.assertRaises(RuntimeError):
                native_guest.result("test", total, failed, code)

    def test_archive_rejects_traversal_and_duplicates(self):
        for names in (["../escape"], ["/escape"], ["src/A", "src/a"]):
            with tempfile.TemporaryDirectory() as temp:
                path = Path(temp)
                archive = path / "project.zip"
                with zipfile.ZipFile(archive, "w") as z:
                    for name in names:
                        z.writestr(name, "test")
                with self.assertRaises(ValueError):
                    native_guest.extract(archive, path / "project")

    def test_mixed_results_require_real_failure_and_no_infrastructure_error(self):
        passed = {"passed": True, "summary": "pass"}
        failed = {"passed": False, "expectedFailure": True, "summary": "fail"}
        self.assertEqual(runner.combine([passed, failed], "red")["expectedFailure"], True)
        with self.assertRaises(RuntimeError):
            runner.combine([passed, {"infrastructureError": True}], "red")

    def test_vm_is_host_only_and_deleted_after_use(self):
        with tempfile.TemporaryDirectory() as temp:
            path = Path(temp)
            (path / "key").touch()
            (path / "known").touch()
            profile = {"template": "factory-blender", "user": "factory",
                       "hostKeyAlias": "factory-blender-template", "identityFile": str(path / "key"),
                       "knownHostsFile": str(path / "known"), "tools": {}}
            config = path / "config.json"
            config.write_text(json.dumps({"profiles": {"blender": profile}}))
            with patch.dict(os.environ, {"FACTORY_NATIVE_CONFIG": str(config)}):
                sys.modules.pop("native_runner", None)
                native = importlib.import_module("native_runner")
                process = MagicMock()
                process.poll.return_value = None
                with patch.object(native, "command", side_effect=["", "127.0.0.1", ""]) as cmd, \
                     patch.object(native.subprocess, "Popen", return_value=process) as popen, \
                     patch.object(native.subprocess, "run") as run:
                    run.side_effect = [MagicMock(), MagicMock(stdout=b'{"passed":true,"summary":"ok"}'), MagicMock()]
                    answer = native.verify_native("blender", b"archive")
                self.assertTrue(answer["passed"])
                self.assertIn("--net-host", popen.call_args.args[0])
                self.assertIn("StrictHostKeyChecking=yes", run.call_args_list[0].args[0])
                self.assertEqual(cmd.call_args_list[-1].args[0][:2], ["tart", "delete"])


if __name__ == "__main__":
    unittest.main()
