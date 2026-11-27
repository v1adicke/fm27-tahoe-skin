import json
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent


class FontsManifestTests(unittest.TestCase):
    def test_fonts_json_files_exist(self):
        # Apple's fonts are personal use only and never in the repository: checked where they are installed
        if not (ROOT / "fonts").is_dir():
            self.skipTest("no fonts/ folder (Apple fonts are not part of the repository)")
        files = json.loads((ROOT / "skin/fonts.json").read_text())["files"]
        self.assertGreaterEqual(len(files), 10)
        missing = [f for f in files if not (ROOT / "fonts" / f).is_file()]
        self.assertEqual(missing, [])

    def test_inter_files_cover_every_sf_slot(self):
        swap = json.loads((ROOT / "skin/fonts-inter.json").read_text())
        sf = set(json.loads((ROOT / "skin/fonts.json").read_text())["files"])
        self.assertEqual(sorted(sf - set(swap["map"])), [])
        missing = [f for f in set(swap["map"].values()) | {swap["license"]} if not (ROOT / swap["dir"] / f).is_file()]
        self.assertEqual(missing, [])

    def test_font_variables_only_reference_listed_fonts(self):
        import re
        files = set(json.loads((ROOT / "skin/fonts.json").read_text())["files"])
        tokens = (ROOT / "skin/tokens/apple.tokens.json").read_text()
        used = set(re.findall(r'url\(\\"fonts/([^"\\]+)\\"\)', tokens))
        self.assertTrue(used, "tokens declare no fonts")
        self.assertEqual(sorted(used - files), [])

    def test_modules_load_fonts_only_through_variables(self):
        # every url() makes a new font asset in game, so modules must use var(--apple-font-*)
        for m in (ROOT / "skin/modules").glob("*.uss"):
            if m.name == "smoke.uss":
                continue
            self.assertNotIn('url("fonts/', m.read_text(), m.name)

    def test_module_font_variables_exist(self):
        import re
        tokens = json.loads((ROOT / "skin/tokens/apple.tokens.json").read_text())["variables"]
        for m in (ROOT / "skin/modules").glob("*.uss"):
            for name in set(re.findall(r"var\((--apple-font-[a-z-]+)\)", m.read_text())):
                self.assertIn(name, tokens, f"{m.name}: {name}")


if __name__ == "__main__":
    unittest.main()
