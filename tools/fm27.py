"""Locate the FM27 research base (../FM27) and expose its tools and dumps.

Env override: FM27_RESEARCH_DIR. Nothing here touches the game install.
"""
from __future__ import annotations

import json
import os
import sys
from functools import lru_cache
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
FM27_DIR = Path(os.environ.get("FM27_RESEARCH_DIR", ROOT.parent / "FM27")).resolve()


def tools_path() -> Path:
    return FM27_DIR / "tools"


def uss_dump() -> Path:
    return FM27_DIR / ".toolchain" / "work" / "uss"


def uxml_dump() -> Path:
    return FM27_DIR / ".toolchain" / "work" / "uxml"


def manifests() -> Path:
    return FM27_DIR / "manifests"


def ensure_import() -> None:
    """Make `import uss_dryrun`, `import fm27paths` etc. work."""
    p = str(tools_path())
    if p not in sys.path:
        sys.path.insert(0, p)


@lru_cache(maxsize=1)
def known_variables() -> set[str]:
    """Names of the custom properties defined by the stock style sheets."""
    data = json.loads((manifests() / "uss-variables.json").read_text())
    names = data["variables"] if isinstance(data, dict) and "variables" in data else data
    if isinstance(names, dict):
        return set(names.keys())
    return {n if isinstance(n, str) else n["name"] for n in names}


def skins_root() -> Path:
    ensure_import()
    import fm27paths  # type: ignore

    return Path(fm27paths.user_dir()) / "skins"
