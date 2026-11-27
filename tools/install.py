#!/usr/bin/env python3
"""Copy built skins from dist/ into the game's user skins folder (or remove them).
  install.py [--variant NAME] [--apply] [--uninstall] [--target DIR] [--dist dist]
"""
from __future__ import annotations

import argparse
import shutil
import sys
from pathlib import Path

import fm27
from build import load_variants


def sync(src: Path, dst: Path) -> None:
    # update in place so the companion's file watcher keeps its folder; main.uss goes last
    files = [f.relative_to(src) for f in src.rglob("*") if f.is_file() and f.name != "dryrun.json"]
    files.sort(key=lambda f: f.name == "main.uss")
    for rel in files:
        out = dst / rel
        if out.exists() and out.stat().st_size == (src / rel).stat().st_size and out.read_bytes() == (src / rel).read_bytes():
            continue
        out.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(src / rel, out)
    keep = set(files)
    for f in list(dst.rglob("*")):
        if f.is_file() and f.relative_to(dst) not in keep:
            f.unlink()


def main() -> None:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--variant")
    ap.add_argument("--apply", action="store_true")
    ap.add_argument("--uninstall", action="store_true")
    ap.add_argument("--target")
    ap.add_argument("--dist", default=str(fm27.ROOT / "dist"))
    a = ap.parse_args()
    target = Path(a.target) if a.target else fm27.skins_root()
    variants = [v for v in load_variants(fm27.ROOT / "skin") if not a.variant or v["folder"] == a.variant]
    if not variants:
        sys.exit(f"no variant {a.variant!r}")
    verb = "remove" if a.uninstall else "copy"
    for v in variants:
        src, dst = Path(a.dist) / v["folder"], target / v["folder"]
        if a.uninstall:
            print(f"{verb if a.apply else 'would ' + verb} {dst}")
            if a.apply and dst.is_dir():
                shutil.rmtree(dst)
            continue
        if not (src / "main.uss").is_file():
            sys.exit(f"build first: tools/build.py --variant {v['folder']}")
        print(f"{verb if a.apply else 'would ' + verb} {src} -> {dst}")
        if a.apply:
            sync(src, dst)
    if not a.apply:
        print("(dry run — add --apply to do it)")


if __name__ == "__main__":
    main()
