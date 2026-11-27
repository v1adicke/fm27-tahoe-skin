import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "tools"))

import fm27  # noqa: E402
import literal_audit  # noqa: E402


class LiteralAuditTests(unittest.TestCase):
    def test_audit_ignores_var_values(self):
        with tempfile.TemporaryDirectory() as d:
            (Path(d) / "a.uss").write_text(".x { color: var(--c); background-color: #fff; border-top-color: rgba(0, 0, 0, 0.5); width: 3px; }\n")
            rows = literal_audit.audit(Path(d))
        self.assertEqual([(r["property"], r["value"]) for r in rows],
                         [("background-color", "#fff"), ("border-top-color", "rgba(0, 0, 0, 0.5)")])
        self.assertEqual(rows[0]["selector"], ".x")
        self.assertEqual(rows[0]["sheet"], "a.uss")

    def test_audit_finds_white_text(self):
        rows = literal_audit.audit(fm27.uss_dump())
        white = [r for r in rows if r["property"] == "color" and r["value"].lower() in ("#ffffff", "#fff")]
        self.assertGreaterEqual(len(white), 90)


if __name__ == "__main__":
    unittest.main()
