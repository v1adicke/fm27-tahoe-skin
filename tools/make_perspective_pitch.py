# the perspective pitch behind the squad planner (recruitment > planner, squad planner tile): the stock one is
# a dark green picture for dark position tiles. here the same trapezoid in the tactics pitch grey (light) or
# graphite (dark), soft stripes, thin lines. the tiles are placed by the game, the picture only has to match
# the shape: far edge 20 % in from each side, halfway line a little above the middle
# output: skin/images/pitch-perspective-light.png, skin/images/pitch-perspective-dark.png
import math
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "skin/images"
W, H = 385, 329          # the stock panel box
S = 4                    # drawing scale, saved at 3x
INSET = 0.2              # far edge inset per side
THEMES = {
    "light": dict(fill=(229, 229, 234, 255), stripe=(222, 222, 228, 255), line=(255, 255, 255, 235)),
    "dark": dict(fill=(38, 38, 38, 255), stripe=(43, 43, 43, 255), line=(255, 255, 255, 44)),
}


def to_px(u, v):
    # u across (0..1), v from the far goal line (0) to the near one (1); the far half is squeezed a little
    y = v ** 1.32
    left = INSET * (1 - y)
    x = left + u * (1 - 2 * left)
    return x * W * S, y * H * S


def poly(d, pts, **kw):
    d.polygon([to_px(u, v) for u, v in pts], **kw)


def line(d, pts, c, w):
    q = [to_px(u, v) for u, v in pts]
    d.line(q, fill=c, width=w, joint="curve")


def rect(d, u0, v0, u1, v1, c, w):
    line(d, [(u0, v0), (u1, v0), (u1, v1), (u0, v1), (u0, v0)], c, w)


def draw(theme):
    t = THEMES[theme]
    im = Image.new("RGBA", (W * S, H * S), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    poly(d, [(0, 0), (1, 0), (1, 1), (0, 1)], fill=t["fill"])
    bands = 12
    for i in range(0, bands, 2):
        poly(d, [(0, i / bands), (1, i / bands), (1, (i + 1) / bands), (0, (i + 1) / bands)], fill=t["stripe"])
    lw = round(1.4 * S)
    c = t["line"]
    rect(d, 0.004, 0.003, 0.996, 0.997, c, lw)
    line(d, [(0, 0.5), (1, 0.5)], c, lw)
    # centre circle, 9.15 m on a 68 x 105 pitch
    ru, rv = 9.15 / 68, 9.15 / 105
    line(d, [(0.5 + ru * math.cos(a / 60 * 2 * math.pi), 0.5 + rv * math.sin(a / 60 * 2 * math.pi)) for a in range(61)], c, lw)
    for far in (True, False):
        def v(depth):
            return depth if far else 1 - depth
        bu, bd = 40.3 / 68 / 2, 16.5 / 105
        su, sd = 18.3 / 68 / 2, 5.5 / 105
        rect(d, 0.5 - bu, v(0), 0.5 + bu, v(bd), c, lw)
        rect(d, 0.5 - su, v(0), 0.5 + su, v(sd), c, lw)
    out = im.resize((W * 3, H * 3), Image.LANCZOS)
    out.save(OUT / f"pitch-perspective-{theme}.png", optimize=True)


if __name__ == "__main__":
    for th in THEMES:
        draw(th)
    print("pitch-perspective-light.png, pitch-perspective-dark.png")
