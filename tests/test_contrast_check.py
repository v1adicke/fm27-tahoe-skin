import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "tools"))

import contrast_check as cc  # noqa: E402


class ContrastTests(unittest.TestCase):
    def test_white_on_black_is_21(self):
        self.assertAlmostEqual(cc.contrast("#ffffff", "#000000"), 21.0, delta=0.01)

    def test_alpha_composite(self):
        # 85 % white over black -> #D9D9D9 -> contrast 14.84
        self.assertAlmostEqual(cc.contrast("rgba(255, 255, 255, 0.85)", "#000000"), 14.84, delta=0.05)

    def test_resolve_var_chain(self):
        vars_ = {"--a": "var(--b)", "--b": "var(--c)", "--c": "#123456"}
        self.assertEqual(cc.resolve(vars_, "--a"), "#123456")

    def test_parse_short_hex(self):
        self.assertEqual(cc.parse_color("#fff"), (1.0, 1.0, 1.0, 1.0))
        self.assertEqual(cc.parse_color("#00000080")[3], 128 / 255)

    def test_parse_root_sheet(self):
        text = ":root {\n    --a: #fff;\n    --b: rgba(0, 0, 0, 0.5);\n}\n"
        self.assertEqual(cc.parse_root_vars(text), {"--a": "#fff", "--b": "rgba(0, 0, 0, 0.5)"})


if __name__ == "__main__":
    unittest.main()
