import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "tools"))

import icon_classes  # noqa: E402


class IconClassesTests(unittest.TestCase):
    def test_icon_rules_groups_ui_concepts(self):
        with tempfile.TemporaryDirectory() as d:
            (Path(d) / "FMImages_1x.uss").write_text(
                ".ui-concepts-chevron-down_small { background-image: url(asset:1); }\n"
                ".game-concepts-injury_medium { background-image: url(asset:2); }\n"
                ".ui-concepts-tick_small { background-image: url(asset:3); -unity-background-image-tint-color: #ff0000; }\n"
                ".body-md { color: #fff; }\n")
            groups = icon_classes.icon_rules(Path(d))
            tinted = icon_classes.tinted_in_stock(Path(d))
        self.assertEqual(groups["ui-concepts"], [".ui-concepts-chevron-down_small", ".ui-concepts-tick_small"])
        self.assertEqual(groups["game-concepts"], [".game-concepts-injury_medium"])
        self.assertEqual(tinted, {".ui-concepts-tick_small"})


if __name__ == "__main__":
    unittest.main()
