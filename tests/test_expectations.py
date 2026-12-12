import json
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "tools"))

import build  # noqa: E402


class ExpectationTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.dir = Path(self.tmp.name)
        self.dry = self.dir / "dryrun.json"
        self.dry.write_text(json.dumps([
            {"selector": ".body-md", "matches": 100},
            {"selector": ".no-such-class", "matches": 0},
        ]))

    def tearDown(self):
        self.tmp.cleanup()

    def expectations(self, data):
        p = self.dir / "expectations.json"
        p.write_text(json.dumps(data))
        return p

    def test_build_fails_on_zero_matches(self):
        exp = self.expectations({".no-such-class": {"min": 1}})
        with self.assertRaises(build.BuildError) as cm:
            build.check_expectations(self.dry, exp)
        self.assertIn("'.no-such-class' matched 0 < 1", str(cm.exception))

    def test_expectations_pass(self):
        exp = self.expectations({".body-md": {"min": 50}})
        build.check_expectations(self.dry, exp)  # no exception

    def test_missing_expectations_file_is_fine(self):
        build.check_expectations(self.dry, self.dir / "absent.json")


if __name__ == "__main__":
    unittest.main()
