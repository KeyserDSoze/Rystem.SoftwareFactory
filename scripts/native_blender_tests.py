"""Executed by Blender's Python in the disposable guest."""
import json
import os
from pathlib import Path
import sys
import unittest

root = Path(os.environ["FACTORY_BLENDER_ROOT"])
sys.path.insert(0, str(root / "src/blender"))
suite = unittest.defaultTestLoader.discover(str(root / "tests/blender"), pattern="test_*.py")
class Results(unittest.TextTestResult):
    def __init__(self, *args, **kwargs):
        super().__init__(*args, **kwargs)
        self.checks = []

    def record(self, test, status):
        self.checks.append({"name": test.id()[:500], "status": status, "platform": "blender"})

    def addSuccess(self, test):
        super().addSuccess(test)
        self.record(test, "passed")

    def addFailure(self, test, error):
        super().addFailure(test, error)
        self.record(test, "failed")

    def addSkip(self, test, reason):
        super().addSkip(test, reason)
        self.record(test, "skipped")


outcome = unittest.TextTestRunner(verbosity=2, resultclass=Results).run(suite)
details = "\n".join(text for _, text in outcome.errors + outcome.failures)[-4000:]
Path(os.environ["FACTORY_BLENDER_REPORT"]).write_text(json.dumps({
    "total": outcome.testsRun - len(outcome.skipped),
    "failures": len(outcome.failures), "errors": len(outcome.errors), "details": details, "checks": outcome.checks
}))
if not outcome.wasSuccessful():
    raise RuntimeError("Blender tests failed.")
