import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "tools"))

import gen_tokens  # noqa: E402


class GenerateTests(unittest.TestCase):
    def test_theme_value_selected(self):
        tokens = {"version": 1, "variables": {"--x": {"dark": "#000", "light": "#fff"}}}
        out = gen_tokens.generate(tokens, "light", known={"--x"})
        self.assertIn("--x: #fff;", out)
        self.assertNotIn("#000", out)

    def test_shared_value_in_both_themes(self):
        tokens = {"version": 1, "variables": {"--r": "6px"}}
        for theme in ("dark", "light"):
            self.assertIn("--r: 6px;", gen_tokens.generate(tokens, theme, known={"--r"}))

    def test_alpha_light_inverted_in_light_theme(self):
        tokens = {
            "version": 1,
            "variables": {},
            "alpha_families": {
                "--colours-alpha-light-": {
                    "dark": {"rgb": [255, 255, 255], "scale": 1.0},
                    "light": {"rgb": [0, 0, 0], "scale": 0.6},
                }
            },
        }
        known = {"--colours-alpha-light-20", "--colours-alpha-light-4"}
        light = gen_tokens.generate(tokens, "light", known=known)
        dark = gen_tokens.generate(tokens, "dark", known=known)
        self.assertIn("--colours-alpha-light-20: rgba(0, 0, 0, 0.12);", light)
        self.assertIn("--colours-alpha-light-4: rgba(0, 0, 0, 0.024);", light)
        self.assertIn("--colours-alpha-light-20: rgba(255, 255, 255, 0.2);", dark)

    def test_unknown_variable_rejected(self):
        tokens = {"version": 1, "variables": {"--nope": "1px"}}
        with self.assertRaises(gen_tokens.UnknownVariable):
            gen_tokens.generate(tokens, "dark", known={"--x"})

    def test_apple_prefixed_variable_allowed(self):
        tokens = {"version": 1, "variables": {"--apple-text-tertiary": "#111"}}
        out = gen_tokens.generate(tokens, "dark", known=set())
        self.assertIn("--apple-text-tertiary: #111;", out)

    def test_output_is_single_root_rule(self):
        tokens = {"version": 1, "variables": {"--a": "1px", "--b": "2px"}}
        out = gen_tokens.generate(tokens, "dark", known={"--a", "--b"})
        self.assertTrue(out.lstrip().startswith(":root {"), out[:40])
        self.assertEqual(out.count("{"), 1)
        self.assertEqual(out.count("}"), 1)

    def test_root_selector_override(self):
        tokens = {"version": 1, "variables": {"--a": "1px"}}
        out = gen_tokens.generate(tokens, "dark", known={"--a"}, root_selector="VisualElement")
        self.assertTrue(out.lstrip().startswith("VisualElement {"))


if __name__ == "__main__":
    unittest.main()
