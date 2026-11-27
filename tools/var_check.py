#!/usr/bin/env python3
# which custom properties the skin sets that no stock sheet defines any more (renamed in a game update),
# against ../FM27/manifests/uss-variables.json. own --apple-* tokens are skipped.
# usage: tools/var_check.py [dist/tahoe-light/main.uss] [--save reports/x.txt]
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
args = [a for a in sys.argv[1:] if not a.startswith("--")]
uss = Path(args[0]) if args else ROOT / "dist/tahoe-light/main.uss"
stock = set(json.loads((ROOT.parent / "FM27/manifests/uss-variables.json").read_text()))
ours = sorted(set(re.findall(r"(--[a-zA-Z0-9_-]+)\s*:", uss.read_text())))
gone = [v for v in ours if not v.startswith("--apple-") and v not in stock]
out = f"{len(ours)} variables set, {len(gone)} not defined by any stock sheet:\n" + "\n".join(gone)
print(out)
if "--save" in sys.argv:
    Path(sys.argv[sys.argv.index("--save") + 1]).write_text(out + "\n")
