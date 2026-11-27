#!/usr/bin/env python3
"""Build dist/<variant>/ from skin/variants.json: tokens + modules -> main.uss, lint, dry run.
  build.py [--variant NAME] [--expect] [--no-dryrun]
"""
from __future__ import annotations

import argparse
import json
import re
import shutil
import subprocess
import sys
from pathlib import Path

import fm27
import gen_tokens

RULE_BUDGET = 1500
HEADER = "/* {name} — built by tools/build.py from skin/ ({modules}). Edit the sources, not this file. */\n"


class BuildError(Exception):
    pass


def _strip_comments(text: str) -> str:
    return re.sub(r"/\*.*?\*/", "", text, flags=re.S)


def _rules(text: str):
    """Yield (selector, declarations) for every selector of every rule."""
    fm27.ensure_import()
    from uss_dryrun import selectors_from_uss  # type: ignore

    yield from selectors_from_uss(text)


def check_performance_rules(text: str) -> None:
    clean = _strip_comments(text)
    count = clean.count("{")
    if count > RULE_BUDGET:
        raise BuildError(f"rule budget exceeded: {count} rules > {RULE_BUDGET}")
    for sel, decl in _rules(clean):
        parts = sel.split()
        if any(p == "*" or p.startswith("*.") or p.startswith("*#") for p in parts):
            raise BuildError(f"universal selector not allowed (performance): '{sel}'")
        for r in re.findall(r"border(?:-[a-z-]+)?-radius\s*:\s*([^;]+)", decl):
            if any(int(n) > 64 for n in re.findall(r"(\d+)px", r)):
                raise BuildError(f"radius over 64px renders as an ellipse in unity, use half the height: '{sel}'")
        if re.search(r"(^|;)\s*transition", decl) and not re.search(r"[.#]", sel):
            raise BuildError(f"transition on a selector without class or id not allowed (performance): '{sel}'")


def _lint(main_uss: Path) -> None:
    r = subprocess.run([sys.executable, str(fm27.tools_path() / "uss_dryrun.py"), str(main_uss), "--lint"],
                       capture_output=True, text=True)
    if r.returncode:
        raise BuildError("lint failed:\n" + (r.stdout + r.stderr).strip())


def _dryrun(main_uss: Path, out_json: Path) -> None:
    r = subprocess.run([sys.executable, str(fm27.tools_path() / "uss_dryrun.py"), str(main_uss), "--json", str(out_json)],
                       capture_output=True, text=True)
    if r.returncode:
        raise BuildError("dry run failed:\n" + (r.stdout + r.stderr).strip())


def check_expectations(dryrun_json: Path, expectations: Path) -> None:
    if not expectations.is_file():
        return
    want = json.loads(expectations.read_text())
    got = json.loads(dryrun_json.read_text())
    hits = {}
    rows = got.get("rules", got) if isinstance(got, dict) else got
    for row in rows:
        sel = row.get("selector") if isinstance(row, dict) else None
        if sel is not None:
            hits[sel] = max(hits.get(sel, 0), int(row.get("matches", row.get("count", 0))))
    missing = []
    for sel, spec in want.items():
        n = hits.get(sel, 0)
        if n < int(spec.get("min", 1)):
            missing.append(f"selector '{sel}' matched {n} < {spec.get('min', 1)}")
    if missing:
        raise BuildError("expectations failed:\n  " + "\n  ".join(missing))


def build_variant(variant: dict, out: Path, src: Path | None = None, root_selector: str = ":root",
                  expect: bool = False, dryrun: bool = True, fonts: str = "sf") -> Path:
    src = Path(src) if src else fm27.ROOT / "skin"
    out = Path(out)
    known = fm27.known_variables()
    tokens = gen_tokens.load_tokens(src / "tokens" / "apple.tokens.json")
    generated = gen_tokens.generate(tokens, variant["theme"], known, root_selector)
    fm27.ensure_import()
    from uss_dryrun import flatten  # type: ignore

    parts = [HEADER.format(name=variant["name"], modules=", ".join(variant["modules"]) or "no modules"),
             f"\n/* ===== tokens ({variant['theme']}) ===== */\n", generated]
    for m in variant["modules"]:
        path = src / "modules" / m
        if not path.is_file():
            raise BuildError(f"module not found: {path}")
        parts.append(f"\n/* ===== {m} ===== */\n" + flatten(path).strip() + "\n")
    text = "".join(parts)
    check_performance_rules(text)
    # the release swaps Apple's fonts (personal use only) for Inter: same slots, other files
    font_dir, font_files, licence = fm27.ROOT / "fonts", None, None
    if fonts == "inter":
        swap = json.loads((src / "fonts-inter.json").read_text())
        font_dir = fm27.ROOT / swap["dir"]
        licence = font_dir / swap["license"]
        for sf, inter in swap["map"].items():
            text = text.replace(f"fonts/{sf}", f"fonts/{inter}")
        font_files = sorted(set(swap["map"].values()))
    for ref in sorted(set(re.findall(r'url\(\s*["\']?fonts/([^"\')]+)["\']?\s*\)', _strip_comments(text)))):
        if not (font_dir / ref).is_file():
            raise BuildError(f"font file missing: {font_dir.name}/{ref} (referenced by a module or token)")

    tmp = out / (variant["folder"] + ".tmp")
    if tmp.exists():
        shutil.rmtree(tmp)
    tmp.mkdir(parents=True)
    try:
        (tmp / "main.uss").write_text(text)
        (tmp / "skin.json").write_text(json.dumps({"Name": variant["name"], "Sheets": ["main.uss"]}, indent=4) + "\n")
        _lint(tmp / "main.uss")
        fonts_json = src / "fonts.json"
        if font_files is None and fonts_json.is_file():
            font_files = json.loads(fonts_json.read_text()).get("files", [])
        if font_files:
            (tmp / "fonts").mkdir()
            for f in font_files:
                p = font_dir / f
                if not p.is_file():
                    raise BuildError(f"font file missing: {p}")
                shutil.copy(p, tmp / "fonts" / f)
            if licence is not None:
                shutil.copy(licence, tmp / "fonts" / "Inter-LICENSE.txt")
        if (src / "images").is_dir():
            shutil.copytree(src / "images", tmp / "images")
        if dryrun:
            _dryrun(tmp / "main.uss", tmp / "dryrun.json")
            if expect:
                check_expectations(tmp / "dryrun.json", src / "expectations.json")
    except BaseException:
        shutil.rmtree(tmp, ignore_errors=True)
        raise
    final = out / variant["folder"]
    if final.exists():
        shutil.rmtree(final)
    tmp.rename(final)
    return final


def load_variants(src: Path) -> list[dict]:
    return json.loads((src / "variants.json").read_text())["variants"]


def main() -> None:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--variant")
    ap.add_argument("--out", default=str(fm27.ROOT / "dist"))
    ap.add_argument("--root-selector", default=":root")
    ap.add_argument("--expect", action="store_true")
    ap.add_argument("--no-dryrun", action="store_true")
    ap.add_argument("--fonts", choices=["sf", "inter"], default="sf",
                    help="sf: Apple's fonts from fonts/ (personal use); inter: Inter from fonts-inter/ (release)")
    a = ap.parse_args()
    src = fm27.ROOT / "skin"
    variants = [v for v in load_variants(src) if not a.variant or v["folder"] == a.variant]
    if not variants:
        sys.exit(f"no variant {a.variant!r} in {src / 'variants.json'}")
    for v in variants:
        try:
            folder = build_variant(v, Path(a.out), src, a.root_selector, a.expect, not a.no_dryrun, a.fonts)
        except BuildError as e:
            sys.exit(f"{v['folder']}: {e}")
        rules = _strip_comments((folder / "main.uss").read_text()).count("{")
        print(f"{v['folder']:14} {rules:5} rules -> {folder}")


if __name__ == "__main__":
    main()
