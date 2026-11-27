# FM27 can't load CFF fonts from a skin, so convert Apple's OTFs to TrueType outlines.
# needs fontTools: .venv/bin/python tools/otf2ttf.py
import sys
from pathlib import Path

from fontTools.pens.cu2quPen import Cu2QuPen
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.subset import Options, Subsetter
from fontTools.ttLib import TTFont, newTable

ROOT = Path(__file__).resolve().parent.parent
MAX_ERR = 1.0
REVERSE = True
# latin + ext, greek, cyrillic, vietnamese, punctuation, currency, arrows, math, shapes
# everything else (cjk, arabic...) falls back to the stock noto font
UNICODES = [*range(0x20, 0x530), *range(0x1E00, 0x1F00), *range(0x2000, 0x2300),
            *range(0x25A0, 0x2600), *range(0xFB00, 0xFB07), 0xFFFD]


def glyphs_to_quadratic(glyph_set, max_err=MAX_ERR, reverse=REVERSE):
    out = {}
    for name in glyph_set.keys():
        pen = TTGlyphPen(glyph_set)
        glyph_set[name].draw(Cu2QuPen(pen, max_err, reverse_direction=reverse))
        out[name] = pen.glyph()
    return out


def convert(src: Path, dst: Path):
    font = TTFont(src)
    opts = Options()
    opts.layout_features = ["*"]
    opts.name_IDs = ["*"]
    opts.notdef_outline = True
    opts.glyph_names = True
    sub = Subsetter(opts)
    sub.populate(unicodes=UNICODES)
    sub.subset(font)
    if "CFF " not in font:
        raise ValueError(f"{src.name} has no CFF table")
    glyph_order = font.getGlyphOrder()
    font["loca"] = newTable("loca")
    font["glyf"] = glyf = newTable("glyf")
    glyf.glyphOrder = glyph_order
    glyf.glyphs = glyphs_to_quadratic(font.getGlyphSet())
    del font["CFF "]
    if "VORG" in font:
        del font["VORG"]
    glyf.compile(font)
    font["maxp"] = maxp = newTable("maxp")
    maxp.tableVersion = 0x00010000
    for attr in ("maxZones", "maxTwilightPoints", "maxStorage", "maxFunctionDefs", "maxInstructionDefs",
                 "maxStackElements", "maxSizeOfInstructions", "maxComponentElements"):
        setattr(maxp, attr, 0)
    maxp.maxZones = 1
    maxp.maxComponentDepth = 0
    post = font["post"]
    post.formatType = 2.0
    post.extraNames = []
    post.mapping = {}
    post.glyphOrder = glyph_order
    font.sfntVersion = "\000\001\000\000"
    font.save(dst)


def main(argv):
    src_dir = ROOT / "fonts"
    for otf in sorted(src_dir.glob("*.otf")):
        ttf = otf.with_suffix(".ttf")
        if ttf.exists() and ttf.stat().st_mtime >= Path(__file__).stat().st_mtime:
            continue
        convert(otf, ttf)
        print(f"{otf.name} -> {ttf.name}")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
