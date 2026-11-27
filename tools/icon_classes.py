#!/usr/bin/env python3
"""Groups the stock icon classes (background-image sprites) by prefix.
  icon_classes.py [--dir <uss dump>]
"""
from __future__ import annotations

import argparse
import re
from collections import defaultdict
from pathlib import Path

import fm27

GROUPS = ("ui-concepts", "game-concepts", "scaling-icons", "tactic_icons")
RULE = re.compile(r"([^{}]+)\{([^}]*)\}")


def _rules(uss_dir: Path):
    for sheet in sorted(Path(uss_dir).glob("*.uss")):
        text = re.sub(r"/\*.*?\*/", "", sheet.read_text(), flags=re.S)
        for m in RULE.finditer(text):
            yield [s.strip() for s in m.group(1).split(",") if s.strip()], m.group(2)


def icon_rules(uss_dir: Path) -> dict[str, list[str]]:
    groups: dict[str, list[str]] = defaultdict(list)
    seen = set()
    for selectors, decl in _rules(uss_dir):
        if "background-image" not in decl or "url(" not in decl:
            continue
        for sel in selectors:
            if not re.fullmatch(r"\.[\w-]+", sel) or sel in seen:
                continue
            seen.add(sel)
            name = sel[1:]
            group = next((g for g in GROUPS if name.startswith(g)), "other")
            groups[group].append(sel)
    return dict(groups)


def tinted_in_stock(uss_dir: Path) -> set[str]:
    """Icon classes that already set a tint colour somewhere in the stock sheets."""
    out = set()
    for selectors, decl in _rules(uss_dir):
        if "-unity-background-image-tint-color" in decl:
            out.update(s for s in selectors if re.fullmatch(r"\.[\w-]+", s))
    return out


def main() -> None:
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--dir", default=str(fm27.uss_dump()))
    a = ap.parse_args()
    groups = icon_rules(Path(a.dir))
    tinted = tinted_in_stock(Path(a.dir))
    for g, names in sorted(groups.items(), key=lambda kv: -len(kv[1])):
        print(f"{g:14} {len(names):5} classes, {sum(n in tinted for n in names)} already tinted")


if __name__ == "__main__":
    main()
