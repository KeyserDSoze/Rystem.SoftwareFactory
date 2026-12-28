import hashlib
import os
from pathlib import Path
import sys
import unittest
from unittest.mock import patch, MagicMock

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "scripts"))
os.environ.setdefault("FACTORY_RUNNER_TOKEN", "test-token")
import runner


class RemoteTests(unittest.TestCase):
    def test_registered_report_is_bound_to_archive_and_bounded(self):
        result = {"passed": False, "checks": [
            {"name": str(i), "status": "passed", "platform": "dotnet"} for i in range(1200)
        ] + [{"name": "failed", "status": "failed", "platform": "react"}]}
        with patch.object(runner, "registered", True):
            report = runner.attach_report(result, b"zip")["report"]
        self.assertEqual(report["archiveSha256"], hashlib.sha256(b"zip").hexdigest())
        self.assertLessEqual(len(report["checks"]), 1000)
        self.assertIn("react", {c["platform"] for c in report["checks"]})

    def test_job_platforms_override_untrusted_archive_metadata(self):
        import io
        import zipfile
        archive = io.BytesIO()
        with zipfile.ZipFile(archive, "w") as z:
            z.writestr("platforms.json", '["react"]')
        self.assertEqual(["dotnet"], runner.selected_platforms({"platforms": ["dotnet"]}, archive.getvalue()))
        self.assertEqual(["react"], runner.selected_platforms({}, archive.getvalue()))
        with self.assertRaises(ValueError):
            runner.selected_platforms({"platforms": ["unknown"]}, archive.getvalue())

    def test_bad_archive_digest_is_rejected(self):
        response = MagicMock()
        response.__enter__.return_value = response
        response.read.return_value = b"zip"
        response.headers = {"X-Factory-Sha256": "wrong"}
        with patch.object(runner, "registered", True), patch.object(runner.opener, "open", return_value=response):
            with self.assertRaisesRegex(ValueError, "checksum"):
                runner.call("/job/archive", binary=True)
