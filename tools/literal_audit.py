#!/usr/bin/env python3
"""Lists stock rules that use literal colours instead of variables.
  literal_audit.py [--group-by value|selector] [--value "#ffffff"] [--md out.md]
"""
from __future__ import annotations

import argparse
import re
from collections import Counter, defaultdict
from pathlib import Path

import fm27

PROPS = re.compile(r"(?:^|;)\s*(color|background-color|border-(?:top-|right-|bottom-|left-)?color|-unity-background-image-tint-color)\s*:\s*(#[0-9a-fA-F]{3,8}|rgba?\([^)]*\))", re.I)
SKIP = {"rgba(0, 0, 0, 0)", "rgba(255, 255, 255, 0)"}


def audit(uss_dir: Path) -> list[dict]:
    rows = []
    for sheet in sorted(Path(uss_dir).glob("*.uss")):
        text = re.sub(r"/\*.*?\*/", "", sheet.read_text(), flags=re.S)
        for m in re.finditer(r"([^{}]+)\{([^}]*)\}", text):
            selectors = [s.strip() for s in m.group(1).split(",") if s.strip()]
            for pm in PROPS.finditer(m.group(2)):
                value = pm.group(2).strip()
                if value.lower() in SKIP:
                    continue
                for sel in selectors:
                    rows.append({"sheet": sheet.name, "selector": sel, "property": pm.group(1).lower(), "value": value})
    return rows


def to_markdown(rows: list[dict], group_by: str) -> str:
    out = ["# Literal colours in the stock sheets", ""]
    if group_by == "value":
        by = defaultdict(list)
        for r in rows:
            by[r["value"].lower()].append(r)
        for value, rs in sorted(by.items(), key=lambda kv: -len(kv[1])):
            out.append(f"## `{value}` ({len(rs)})")
            for r in rs[:60]:
                out.append(f"- `{r['selector']}` {r['property']} ({r['sheet']})")
            if len(rs) > 60:
                out.append(f"- … {len(rs) - 60} more")
            out.append("")
    else:
        for r in rows:
            out.append(f"- `{r['selector']}` {r['property']}: `{r['value']}` ({r['sheet']})")
    return "\n".join(out) + "\n"


def main() -> None:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--dir", default=str(fm27.uss_dump()))
    ap.add_argument("--group-by", choices=["value", "selector"], default="value")
    ap.add_argument("--value")
    ap.add_argument("--md")
    a = ap.parse_args()
    rows = audit(Path(a.dir))
    if a.value:
        rows = [r for r in rows if r["value"].lower() == a.value.lower()]
    if a.md:
        Path(a.md).write_text(to_markdown(rows, a.group_by))
        print(f"{len(rows)} rows -> {a.md}")
        return
    counts = Counter(r["value"].lower() for r in rows)
    print(f"{len(rows)} literal colour declarations, {len(counts)} distinct values")
    for value, n in counts.most_common(40):
        print(f"{n:5}  {value}")


if __name__ == "__main__":
    main()
