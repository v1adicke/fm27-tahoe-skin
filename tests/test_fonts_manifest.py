import json
import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
TOKENS = ROOT / "skin/tokens/tahoe.tokens.json"


def font_sets():
    return {p.stem.removeprefix("fonts-"): json.loads(p.read_text()) for p in (ROOT / "skin").glob("fonts-*.json")}


def slots():
    return set(re.findall(r'url\(\\"fonts/([^"\\]+)\\"\)', TOKENS.read_text()))


class FontsManifestTests(unittest.TestCase):
    def test_inter_set_exists(self):
        self.assertIn("inter", font_sets())

    def test_every_set_fills_every_slot(self):
        used = slots()
        self.assertTrue(used, "tokens declare no fonts")
        for name, fs in font_sets().items():
            self.assertEqual(sorted(used - set(fs["map"])), [], name)

    def test_font_files_exist(self):
        # a local set whose folder isn't on this machine is skipped (only Inter is in the repository)
        for name, fs in font_sets().items():
            folder = ROOT / fs["dir"]
            if not folder.is_dir():
                continue
            wanted = set(fs["map"].values()) | ({fs["license"]} if fs.get("license") else set())
            self.assertEqual(sorted(f for f in wanted if not (folder / f).is_file()), [], name)

    def test_modules_load_fonts_only_through_variables(self):
        # every url() makes a new font asset in game, so modules must use var(--tahoe-font-*)
        for m in (ROOT / "skin/modules").glob("*.uss"):
            if m.name == "smoke.uss":
                continue
            self.assertNotIn('url("fonts/', m.read_text(), m.name)

    def test_module_font_variables_exist(self):
        tokens = json.loads(TOKENS.read_text())["variables"]
        for m in (ROOT / "skin/modules").glob("*.uss"):
            for name in set(re.findall(r"var\((--tahoe-font-[a-z-]+)\)", m.read_text())):
                self.assertIn(name, tokens, f"{m.name}: {name}")


if __name__ == "__main__":
    unittest.main()
