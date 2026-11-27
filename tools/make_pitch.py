#!/usr/bin/env python3
# draws the landscape mini pitch lines (white, transparent background) used instead of the green sprite
# needs pillow: .venv/bin/python tools/make_pitch.py
from pathlib import Path

from PIL import Image, ImageDraw

OUT = Path(__file__).resolve().parent.parent / "skin/images"


def pitch(w, h, scale):
    im = Image.new("RGBA", (w * scale, h * scale), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    lw = max(1, scale)
    c = (255, 255, 255, 255)
    m = 4 * scale
    x0, y0, x1, y1 = m, m, w * scale - m, h * scale - m
    d.rounded_rectangle((x0, y0, x1, y1), radius=3 * scale, outline=c, width=lw)
    cx, cy = (x0 + x1) // 2, (y0 + y1) // 2
    d.line((cx, y0, cx, y1), fill=c, width=lw)
    r = (y1 - y0) * 0.17
    d.ellipse((cx - r, cy - r, cx + r, cy + r), outline=c, width=lw)
    bw, bh = (x1 - x0) * 0.15, (y1 - y0) * 0.58
    gw, gh = (x1 - x0) * 0.05, (y1 - y0) * 0.28
    for side in (0, 1):
        if side == 0:
            d.rectangle((x0, cy - bh / 2, x0 + bw, cy + bh / 2), outline=c, width=lw)
            d.rectangle((x0, cy - gh / 2, x0 + gw, cy + gh / 2), outline=c, width=lw)
        else:
            d.rectangle((x1 - bw, cy - bh / 2, x1, cy + bh / 2), outline=c, width=lw)
            d.rectangle((x1 - gw, cy - gh / 2, x1, cy + gh / 2), outline=c, width=lw)
    return im


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    pitch(200, 140, 1).save(OUT / "mini-pitch.png")
    pitch(200, 140, 2).save(OUT / "mini-pitch@2x.png")
    print("ok")
