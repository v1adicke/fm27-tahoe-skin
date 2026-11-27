import json
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / "tools"))

import contrast_check as cc  # noqa: E402
import fm27  # noqa: E402
import gen_tokens  # noqa: E402

TOKENS = ROOT / "skin/tokens/apple.tokens.json"
PAIRS = ROOT / "skin/tokens/contrast-pairs.json"

REQUIRED = [
    "--colours-ui-deep", "--colours-ui-base", "--colours-ui-soft", "--colours-ui-strong",
    "--colours-ui-text-strong", "--colours-ui-text-soft", "--global-text-primary", "--global-text-secondary",
    "--global-text-primary-alt", "--apple-text-tertiary", "--global-border-color",
    "--brand-theme-primary", "--brand-theme-primary-soft", "--brand-theme-accent", "--brand-theme-accent-40",
    "--brand-theme-ui-base", "--brand-theme-ui-soft",
    "--theme-core-primary-surface-default", "--theme-core-base-surface-base-hover",
    "--data-tables-background-selected", "--data-tables-background-hover", "--data-tables-background-odd",
    "--accessibility-focus", "--controller-focus-border-colour",
    "--interaction-global-color-feedback-positive", "--interaction-global-color-feedback-negative",
    "--interaction-global-color-feedback-warning",
    "--colours-linear-scale-strong-1", "--colours-linear-scale-strong-10",
    "--typography-family-primary", "--typography-family-thematic", "--typography-family-condensed",
    "--border-radius-radius-4", "--global-radius-small", "--layout-modules-tiles-border-radius",
    "--layout-modules-tiles-border-thickness", "--layout-modules-block-radius",
    "--global-transition-buttons", "--layout-surfaces-modal-surface", "--layout-modules-tiles-background",
]


class TokensFileTests(unittest.TestCase):
    def setUp(self):
        self.tokens = gen_tokens.load_tokens(TOKENS)
        self.known = fm27.known_variables()

    def test_all_variables_known(self):
        bad = [n for n in self.tokens["variables"] if not n.startswith("--apple-") and n not in self.known]
        self.assertEqual(bad, [])

    def test_covers_required_families(self):
        names = set(self.tokens["variables"])
        missing = [n for n in REQUIRED if n not in names]
        self.assertEqual(missing, [])
        self.assertGreaterEqual(len(names), 120)

    def test_contrast_pairs_pass_in_both_themes(self):
        pairs = json.loads(PAIRS.read_text())
        for theme in ("dark", "light"):
            sheet = gen_tokens.generate(self.tokens, theme, self.known)
            vars_ = cc.parse_root_vars(sheet)
            for fg, bg, minimum in pairs:
                ratio = cc.contrast(cc.resolve(vars_, fg), cc.resolve(vars_, bg))
                self.assertGreaterEqual(ratio, minimum, f"{theme}: {fg} on {bg} = {ratio:.2f}")


if __name__ == "__main__":
    unittest.main()
