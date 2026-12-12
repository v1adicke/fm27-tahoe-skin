#!/usr/bin/env python3
"""Tiny PNG writer for swatches.
  make_png.py solid out.png 64 64 "#ff2d55"
"""
from __future__ import annotations

import struct
import sys
import zlib
from pathlib import Path


def _chunk(kind: bytes, payload: bytes) -> bytes:
    return struct.pack(">I", len(payload)) + kind + payload + struct.pack(">I", zlib.crc32(kind + payload) & 0xFFFFFFFF)


def _png(width: int, height: int, rows: list[bytes]) -> bytes:
    raw = b"".join(b"\x00" + r for r in rows)
    return (b"\x89PNG\r\n\x1a\n"
            + _chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0))
            + _chunk(b"IDAT", zlib.compress(raw, 9))
            + _chunk(b"IEND", b""))


def solid_png(width: int, height: int, rgb: tuple[int, int, int], alpha: int = 255) -> bytes:
    row = bytes(list(rgb) + [alpha]) * width
    return _png(width, height, [row] * height)


def parse_hex(s: str) -> tuple[int, int, int]:
    s = s.lstrip("#")
    return int(s[0:2], 16), int(s[2:4], 16), int(s[4:6], 16)


def main() -> None:
    if len(sys.argv) != 6 or sys.argv[1] != "solid":
        sys.exit(__doc__)
    _, _, out, w, h, colour = sys.argv
    Path(out).write_bytes(solid_png(int(w), int(h), parse_hex(colour)))
    print(out)


if __name__ == "__main__":
    main()
