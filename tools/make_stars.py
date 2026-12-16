# ability stars as flat rating stars: the stock pictures are drawn for a dark
# background (white outlines) and lose the empty half on light. one picture per stock star state and theme:
# ability = gold, potential = pale gold, empty = light grey (dark grey in dark). the youth states are silver in
# the game (the rating is against the youth level, not the first team), same here
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter
import math

OUT = Path(__file__).resolve().parent.parent / "skin/images/stars"
SIZE, BIG = 48, 480

# file name suffix -> theme -> colours
COLOURS = {
    "": {
        "light": {"a": (255, 159, 10), "p": (255, 214, 150), "e": (209, 209, 214)},
        "dark": {"a": (255, 159, 10), "p": (138, 100, 32), "e": (72, 72, 74)},
    },
    "-silver": {
        "light": {"a": (124, 126, 137), "p": (176, 177, 186), "e": (222, 222, 227)},
        "dark": {"a": (212, 212, 222), "p": (126, 126, 136), "e": (72, 72, 74)},
    },
}

# stock state -> (left half, right half): a ability, p potential, e empty
STATES = {
    "max-potential-level-fullfilled": ("a", "a"),
    "half-potential-level-none": ("a", "e"),
    "half-potential-level-half": ("a", "p"),
    "minimum-potential-level-full": ("p", "p"),
    "minimum-potential-level-half": ("p", "e"),
    "minimum-potential-level-none": ("e", "e"),
}


def star_mask():
    # five point star with rounded points, drawn big and scaled down
    cx, cy, r_out, r_in = BIG / 2, BIG / 2 + BIG * 0.03, BIG * 0.47, BIG * 0.2
    pts = []
    for i in range(10):
        r = r_out if i % 2 == 0 else r_in
        a = -math.pi / 2 + i * math.pi / 5
        pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    m = Image.new("L", (BIG, BIG), 0)
    ImageDraw.Draw(m).polygon(pts, fill=255)
    # round the points: shrink then grow
    m = m.filter(ImageFilter.MinFilter(25)).filter(ImageFilter.MaxFilter(25))
    return m


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    mask = star_mask()
    count = 0
    for suffix, themes in COLOURS.items():
        for theme, cols in themes.items():
            for state, (left, right) in STATES.items():
                img = Image.new("RGBA", (BIG, BIG), cols[right] + (0,))
                fill = Image.new("RGBA", (BIG, BIG), cols[right] + (255,))
                half = Image.new("RGBA", (BIG // 2, BIG), cols[left] + (255,))
                fill.paste(half, (0, 0))
                img.paste(fill, (0, 0), mask)
                img.resize((SIZE, SIZE), Image.LANCZOS).save(OUT / f"{theme}-{state}{suffix}.png")
                count += 1
    print(f"{count} stars -> {OUT}")


if __name__ == "__main__":
    main()
