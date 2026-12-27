"""Executed by Blender's Python in the disposable guest."""
import json
import os
from pathlib import Path
import sys
import unittest

root = Path(os.environ["FACTORY_BLENDER_ROOT"])
sys.path.insert(0, str(root / "src/blender"))
suite = unittest.defaultTestLoader.discover(str(root / "tests/blender"), pattern="test_*.py")
outcome = unittest.TextTestRunner(verbosity=2).run(suite)
details = "\n".join(text for _, text in outcome.errors + outcome.failures)[-4000:]
Path(os.environ["FACTORY_BLENDER_REPORT"]).write_text(json.dumps({
    "total": outcome.testsRun - len(outcome.skipped),
    "failures": len(outcome.failures), "errors": len(outcome.errors), "details": details
}))
if not outcome.wasSuccessful():
    raise RuntimeError("Blender tests failed.")
