# soft blurred "desktop" wallpapers for the start and loading screens, like the macos ones behind
# glass windows. cool and nearly grey so the monochrome chrome still leads. output: skin/images/wallpaper-*.png
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parent.parent
W, H = 1280, 720

THEMES = {
    "light": {
        "base": (233, 236, 242),
        "blobs": [((-200, -250, 700, 450), (205, 216, 236)), ((600, 300, 1500, 1000), (220, 214, 236)),
                  ((850, -300, 1600, 350), (244, 245, 248)), ((-150, 380, 650, 1050), (214, 226, 238))],
    },
    "dark": {
        "base": (22, 23, 28),
        "blobs": [((-200, -250, 700, 450), (36, 44, 64)), ((600, 300, 1500, 1000), (42, 36, 60)),
                  ((850, -300, 1600, 350), (30, 32, 40)), ((-150, 380, 650, 1050), (28, 38, 52))],
    },
}


def make(name, t):
    im = Image.new("RGB", (W, H), t["base"])
    d = ImageDraw.Draw(im)
    for box, col in t["blobs"]:
        d.ellipse(box, fill=col)
    im = im.filter(ImageFilter.GaussianBlur(160))
    out = ROOT / "skin/images" / f"wallpaper-{name}.png"
    im.save(out, optimize=True)
    return out


if __name__ == "__main__":
    for name, t in THEMES.items():
        p = make(name, t)
        print(p.name, p.stat().st_size // 1024, "KB")
