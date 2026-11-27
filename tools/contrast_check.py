#!/usr/bin/env python3
"""WCAG contrast for token pairs.
  contrast_check.py skin/tokens/generated/dark.uss --pairs skin/tokens/contrast-pairs.json
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

Color = tuple[float, float, float, float]


def parse_color(s: str) -> Color:
    s = s.strip()
    if s.startswith("#"):
        h = s[1:]
        if len(h) in (3, 4):
            h = "".join(c * 2 for c in h)
        if len(h) == 6:
            h += "ff"
        if len(h) != 8:
            raise ValueError(f"bad hex colour {s!r}")
        r, g, b, a = (int(h[i:i + 2], 16) for i in (0, 2, 4, 6))
        return r / 255, g / 255, b / 255, a / 255
    m = re.fullmatch(r"rgba?\(\s*([\d.]+)\s*,\s*([\d.]+)\s*,\s*([\d.]+)\s*(?:,\s*([\d.]+)\s*)?\)", s)
    if not m:
        raise ValueError(f"unsupported colour {s!r}")
    r, g, b = (float(m.group(i)) / 255 for i in (1, 2, 3))
    a = float(m.group(4)) if m.group(4) is not None else 1.0
    return r, g, b, a


def composite(fg: Color, bg: Color) -> tuple[float, float, float]:
    a = fg[3]
    return tuple(fg[i] * a + bg[i] * (1 - a) for i in range(3))  # type: ignore[return-value]


def _lum(rgb) -> float:
    def ch(c):
        return c / 12.92 if c <= 0.03928 else ((c + 0.055) / 1.055) ** 2.4
    r, g, b = (ch(c) for c in rgb)
    return 0.2126 * r + 0.7152 * g + 0.0722 * b


def contrast(fg: str, bg: str) -> float:
    b = parse_color(bg)
    bg_rgb = b[:3]
    fg_rgb = composite(parse_color(fg), (*bg_rgb, 1.0))
    l1, l2 = _lum(fg_rgb), _lum(bg_rgb)
    hi, lo = max(l1, l2), min(l1, l2)
    return (hi + 0.05) / (lo + 0.05)


def resolve(vars_: dict[str, str], name: str, depth: int = 32) -> str:
    value = vars_[name]
    while depth and value.strip().startswith("var("):
        inner = re.fullmatch(r"var\(\s*(--[\w-]+)\s*\)", value.strip())
        if not inner:
            break
        value = vars_[inner.group(1)]
        depth -= 1
    return value.strip()


def parse_root_vars(text: str) -> dict[str, str]:
    text = re.sub(r"/\*.*?\*/", "", text, flags=re.S)
    return {m.group(1): m.group(2).strip() for m in re.finditer(r"(--[\w-]+)\s*:\s*([^;]+);", text)}


def check(sheet: Path, pairs: list) -> list[str]:
    vars_ = parse_root_vars(sheet.read_text())
    failures = []
    for fg, bg, minimum in pairs:
        ratio = contrast(resolve(vars_, fg), resolve(vars_, bg))
        status = "ok " if ratio >= minimum else "LOW"
        print(f"{status} {ratio:5.2f} >= {minimum:<4} {fg} on {bg}")
        if ratio < minimum:
            failures.append(f"{fg} on {bg}: {ratio:.2f} < {minimum}")
    return failures


def main() -> None:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("sheet")
    ap.add_argument("--pairs", required=True)
    a = ap.parse_args()
    failures = check(Path(a.sheet), json.loads(Path(a.pairs).read_text()))
    if failures:
        sys.exit("contrast failures:\n  " + "\n  ".join(failures))
    print("all pairs pass")


if __name__ == "__main__":
    main()
