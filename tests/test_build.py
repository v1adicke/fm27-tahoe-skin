import json
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "tools"))

import build  # noqa: E402

TOKENS = {"version": 1, "variables": {"--colours-ui-deep": {"dark": "#000000", "light": "#E5E5EA"},
                                       "--tahoe-text-tertiary": "#777777"}}


class BuildTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.src = Path(self.tmp.name) / "skin"
        (self.src / "modules").mkdir(parents=True)
        (self.src / "tokens").mkdir()
        (self.src / "tokens" / "tahoe.tokens.json").write_text(json.dumps(TOKENS))
        # an empty font set: no slots, so any font url in a module is an error
        (self.src / "fonts-inter.json").write_text(json.dumps({"dir": self.tmp.name, "map": {}}))
        self.out = Path(self.tmp.name) / "dist"

    def tearDown(self):
        self.tmp.cleanup()

    def variant(self, modules, name="Tahoe Dark", folder="tahoe-dark"):
        return {"folder": folder, "name": name, "theme": "dark", "modules": modules}

    def module(self, name, text):
        (self.src / "modules" / name).write_text(text)
        return name

    def test_build_writes_manifest_with_exact_keys(self):
        m = self.module("a.uss", ".body-md { color: #fff; }\n")
        folder = build.build_variant(self.variant([m]), self.out, src=self.src, dryrun=False)
        manifest = (folder / "skin.json").read_text()
        self.assertEqual(json.loads(manifest), {"Name": "Tahoe Dark", "Sheets": ["main.uss"]})
        self.assertLess(manifest.index('"Name"'), manifest.index('"Sheets"'))

    def test_build_concatenates_tokens_then_modules(self):
        m = self.module("a.uss", ".body-md { color: #fff; }\n")
        folder = build.build_variant(self.variant([m]), self.out, src=self.src, dryrun=False)
        text = (folder / "main.uss").read_text()
        self.assertIn("--colours-ui-deep: #000000;", text)
        self.assertLess(text.index(":root {"), text.index(".body-md"))

    def test_build_fails_on_lint_error(self):
        m = self.module("bad.uss", ".body-md { colr: red; }\n")
        with self.assertRaises(build.BuildError):
            build.build_variant(self.variant([m]), self.out, src=self.src, dryrun=False)
        self.assertFalse((self.out / "tahoe-dark" / "main.uss").exists())

    def test_build_rejects_star_selector(self):
        m = self.module("star.uss", "* { color: red; }\n")
        with self.assertRaises(build.BuildError) as cm:
            build.build_variant(self.variant([m]), self.out, src=self.src, dryrun=False)
        self.assertIn("universal selector", str(cm.exception))

    def test_build_rejects_broad_transition(self):
        ok = self.module("ok.uss", ".a .b { transition: color 0.15s; }\n")
        build.build_variant(self.variant([ok]), self.out, src=self.src, dryrun=False)
        bad = self.module("bad.uss", "VisualElement { transition: color 0.15s; }\n")
        with self.assertRaises(build.BuildError) as cm:
            build.build_variant(self.variant([bad]), self.out, src=self.src, dryrun=False)
        self.assertIn("transition", str(cm.exception))

    def test_build_accepts_own_tahoe_variable(self):
        m = self.module("own.uss", ".body-md { color: var(--tahoe-text-tertiary); }\n")
        folder = build.build_variant(self.variant([m]), self.out, src=self.src, dryrun=False)
        self.assertIn("var(--tahoe-text-tertiary)", (folder / "main.uss").read_text())

    def test_build_fails_on_missing_font(self):
        m = self.module("font.uss", '.body-md { -unity-font-definition: url("fonts/nope.otf"); }\n')
        with self.assertRaises(build.BuildError) as cm:
            build.build_variant(self.variant([m]), self.out, src=self.src, dryrun=False)
        self.assertIn("nope.otf", str(cm.exception))

    def test_build_rule_budget(self):
        rules = "".join(f".c{i} {{ color: #fff; }}\n" for i in range(1501))
        m = self.module("many.uss", rules)
        with self.assertRaises(build.BuildError) as cm:
            build.build_variant(self.variant([m]), self.out, src=self.src, dryrun=False)
        self.assertIn("budget", str(cm.exception))


if __name__ == "__main__":
    unittest.main()
