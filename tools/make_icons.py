# squad status icons (condition, sharpness, morale, happiness) as sf symbols style glyphs.
# white glyph pngs tinted per state from the skin, so one image serves both themes.
# glyphs come from the sf symbols inside sf pro (pua codepoints), faces are drawn here (sf has no sad face).
# output: skin/images/status/*.png and skin/modules/61-status-icons.uss
# second part: plain ui / game concept icons swapped for real sf symbols (outline, medium weight) in
# skin/images/symbols/*.png and skin/modules/62-symbol-icons.uss; the stock tint rules still colour them
import re
import sys
from pathlib import Path

# run with python -I too (no script folder on sys.path), so the helper is found by path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import fm27  # noqa: E402
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parent.parent
STOCK = [fm27.uss_dump() / "FMImages_2x.uss",
         fm27.uss_dump() / "FMImages_SVG.uss"]
FONT = ROOT / "fonts/SF-Pro-Text-Semibold.otf"
IMG = ROOT / "skin/images/status"
OUT = ROOT / "skin/modules/61-status-icons.uss"
PX = 40  # image size; shown at 16-32px

GLYPHS = {
    "heart": 0x1002B5, "bandage": 0x100394,
    "arrow-down": 0x100079, "arrow-down-right": 0x100089, "arrow-right": 0x10007D,
    "arrow-up-right": 0x100085, "arrow-up": 0x100077,
    "sq-xmark": 0x1000E1, "sq-arrow-down": 0x100109, "sq-chevron-down": 0x100101, "sq-minus": 0x1000DF,
    "sq-chevron-up": 0x1000FF, "sq-arrow-up": 0x100107, "sq-check": 0x1000F3,
}


def glyph(name, cp, keep=False):
    big = PX * 4
    f = ImageFont.truetype(str(FONT), int(big * 0.82))
    im = Image.new("L", (big * 2, big * 2), 0)
    ImageDraw.Draw(im).text((big // 2, big // 2), chr(cp), font=f, fill=255)
    im = im.crop(im.getbbox())
    w, h = im.size
    s = big * 0.9 / max(w, h)
    im = im.resize((max(1, round(w * s)), max(1, round(h * s))), Image.LANCZOS)
    canvas = Image.new("L", (big, big), 0)
    canvas.paste(im, ((big - im.width) // 2, (big - im.height) // 2))
    if keep:
        return canvas
    save(name, canvas)


def heart_levels():
    # condition 1..5 as a heart filled from the bottom (1 = a fifth, 5 = full): a level used to show only as a
    # colour, every heart was full. the outline keeps the empty part readable at 16 px
    from PIL import ImageChops, ImageFilter
    full = glyph("heart", GLYPHS["heart"], keep=True)
    big = full.width
    k = int(big * 0.13) | 1
    outline = ImageChops.subtract(full, full.filter(ImageFilter.MinFilter(k)))
    top, bottom = full.getbbox()[1], full.getbbox()[3]
    for lvl in range(1, 6):
        cut = round(bottom - (bottom - top) * lvl / 5)
        band = Image.new("L", full.size, 0)
        ImageDraw.Draw(band).rectangle((0, cut, big, big), fill=255)
        save(f"heart-{lvl}", ImageChops.lighter(outline, ImageChops.multiply(full, band)))


def level_rings():
    # level icons in place of the stock sprites (reputation: lime / yellow / red pies by level; analyst level:
    # a solid black donut at 100 %): one white mask, the empty part at 30 % and the filled part opaque, so the
    # single tint (--apple-level-fill) gives graphite steps on a faint track in both themes
    big = PX * 4
    c, r0 = big / 2, big * 0.46
    r1 = r0 - big * 0.15
    track, full = 77, 255

    def ring(parts, hole=True):
        # parts: (start, end, value) in degrees clockwise from 12 o'clock
        im = Image.new("L", (big, big), 0)
        d = ImageDraw.Draw(im)
        for a0, a1, v in parts:
            d.pieslice((c - r0, c - r0, c + r0, c + r0), a0 - 90, a1 - 90, fill=v)
        if hole:
            d.ellipse((c - r1, c - r1, c + r1, c + r1), fill=0)
        return im

    # reputation as wedges with thin gaps, like the pies the game draws itself (SIRadialGauge) everywhere else
    gap = 10
    for lvl in range(1, 7):
        save(f"pie6-{lvl}", ring([(i * 60 + gap / 2, (i + 1) * 60 - gap / 2, full if i < lvl else track) for i in range(6)], hole=False))
    for pct in (0, 50, 100):
        parts = [(0, 360, track)]
        if pct:
            parts.append((0, 360 * pct / 100, full))
        # a pie too: a full ring read as an empty "o" next to the reputation pies
        save(f"level-{pct}", ring(parts, hole=False))


def face(name, mouth):
    # filled circle, eyes and mouth cut out. mouth: -2 sad .. 0 flat .. 2 big smile
    big = PX * 4
    im = Image.new("L", (big, big), 0)
    d = ImageDraw.Draw(im)
    m = big * 0.05
    d.ellipse((m, m, big - m, big - m), fill=255)
    er = big * 0.065
    for ex in (0.36, 0.64):
        d.ellipse((big * ex - er, big * 0.38 - er, big * ex + er, big * 0.40 + er), fill=0)
    w = big * 0.075
    x0, x1, y = big * 0.30, big * 0.70, big * 0.64
    if mouth == 0:
        d.line((x0 + big * 0.04, y, x1 - big * 0.04, y), fill=0, width=int(w))
    else:
        depth = big * 0.07 * abs(mouth)
        if mouth > 0:
            box = (x0, y - depth * 1.6, x1, y + depth)
            d.arc(box, 20, 160, fill=0, width=int(w))
        else:
            box = (x0, y - depth * 0.4, x1, y + depth * 2.2)
            d.arc(box, 200, 340, fill=0, width=int(w))
    save(name, im)


def save(name, mask):
    mask = mask.resize((PX, PX), Image.LANCZOS)
    out = Image.new("RGBA", (PX, PX), (255, 255, 255, 0))
    out.putalpha(mask)
    out.save(IMG / f"{name}.png", optimize=True)


SYM_FONT = ROOT / "fonts/SF-Pro-Text-Medium.otf"
SYM_IMG = ROOT / "skin/images/symbols"
SYM_OUT = ROOT / "skin/modules/62-symbol-icons.uss"
SYM_PX = 48

# sf symbol codepoints (sf pro pua), found by rendering the font, there are no glyph names in it
SYM = {
    "magnifyingglass": 0x1002AB, "gearshape": 0x1008CB, "globe": 0x1001AA, "book": 0x10025A,
    "pencil": 0x10020A, "calendar": 0x100249, "chevron.down": 0x100188, "chevron.left": 0x100189,
    "xmark": 0x100184, "trash": 0x100211, "house": 0x10039E, "line.3.horizontal": 0x100307,
    "lock": 0x1003A0, "plus": 0x10017C, "bubble.left": 0x100324, "checkmark": 0x100185,
    "hand.thumbsup": 0x10027F, "hand.thumbsdown": 0x100281, "exclamationmark.triangle": 0x1001FE,
    "ellipsis": 0x100360, "pause": 0x100285, "forward.end": 0x10028F, "eye": 0x1002ED,
    "chart.line.uptrend": 0x100441, "person": 0x100269, "person.2": 0x10026B,
    "arrow.left.arrow.right": 0x10012D, "trophy": 0x10080F, "binoculars": 0x10080D, "star": 0x1002C2,
    "clock": 0x10042B, "chart.bar": 0x10043E, "sportscourt": 0x100750, "building.2": 0x100752,
    "bandage": 0x100393, "soccerball": 0x1009A5, "scope": 0x100429, "tv": 0x1003B2,
    "figure.run": 0x100433, "mic": 0x1002B0, "lightbulb": 0x1006ED, "person.badge.plus": 0x100715,
    "checklist": 0x1002FA, "checkmark.circle": 0x100062, "xmark.circle": 0x100060, "minus.circle": 0x10004E,
    "arrow.down.left.circle": 0x100086, "arrow.up.right.circle": 0x100084,
    "arrow.left.arrow.right.circle": 0x100080, "dollarsign.circle": 0x100597, "person.fill": 0x10026A,
    "shield": 0x100666, "bed.double": 0x100669, "airplane": 0x100453, "flag": 0x1002C9,
    "square.grid.2x2": 0x1006E6, "info.circle": 0x100174,
    "bolt": 0x1002E5, "tag": 0x1002E1, "character.bubble": 0x100330,
    "arrow.up.arrow.down": 0x10012C,
}

# stock icon base class -> symbol. only plain pictograms; anything carrying data (cards, kits, flags,
# ratings) stays stock
CONCEPTS = {
    "nd-search": "magnifyingglass", "nd-settings": "gearshape", "nd-globe": "globe", "nd-fmpedia": "book",
    "nd-edit": "pencil",
    "ui-concepts-calendar": "calendar", "ui-concepts-chevron-down": "chevron.down",
    "ui-concepts-chevron-left": "chevron.left", "ui-concepts-cog": "gearshape", "ui-concepts-cross": "xmark",
    "ui-concepts-delete": "trash", "ui-concepts-edit": "pencil", "ui-concepts-globe": "globe",
    "ui-concepts-home": "house", "ui-concepts-menu": "line.3.horizontal", "ui-concepts-padlock-closed": "lock",
    "ui-concepts-plus": "plus", "ui-concepts-player-search": "magnifyingglass",
    "ui-concepts-speech-bubble": "bubble.left", "ui-concepts-tick": "checkmark",
    "ui-concepts-thumbs-up": "hand.thumbsup", "ui-concepts-thumbs-down": "hand.thumbsdown",
    "ui-concepts-warning": "exclamationmark.triangle", "ui-concepts-additional-menu": "ellipsis",
    "ui-concepts-pause": "pause", "ui-concepts-skip": "forward.end", "ui-concepts-object-preview": "eye",
    "ui-concepts-development": "chart.line.uptrend",
    "game-concepts-player": "person", "game-concepts-squad-info": "person.2", "game-concepts-fans": "person.2",
    "game-concepts-transfer": "arrow.left.arrow.right", "game-concepts-trophy": "trophy",
    "game-concepts-scouting-magnifying-glass": "magnifyingglass", "game-concepts-shortlist": "star",
    "game-concepts-time": "clock", "game-concepts-stats": "chart.bar", "game-concepts-match": "sportscourt",
    "game-concepts-board": "building.2", "game-concepts-medical-centre": "bandage",
    "game-concepts-goal": "soccerball", "game-concepts-goal-allowed": "soccerball", "game-concepts-target": "scope", "game-concepts-tv": "tv",
    "game-concepts-training-general": "figure.run", "game-concepts-press-conference": "mic",
    "game-concepts-fmpedia": "book", "game-concepts-advice-dugout": "lightbulb",
    "game-concepts-jobs": "person.badge.plus", "game-concepts-responsibilites": "checklist",
    "game-concepts-team-dynamics": "person.2", "game-concepts-stadium": "sportscourt",
    "game-concepts-focus": "scope", "game-concepts-continent-europe": "globe",
    "game-concepts-scouting-budget": "dollarsign.circle", "game-concepts-transfer-in": "arrow.down.left.circle",
    "game-concepts-transfer-out": "arrow.up.right.circle",
    "game-concepts-transfer-in-and-out": "arrow.left.arrow.right.circle",
    "game-concepts-status-open": "checkmark.circle", "game-concepts-status-limited": "minus.circle",
    "game-concepts-status-closed": "xmark.circle", "game-concepts-player-instructions": "person.fill",
    "game-concepts-training-physical": "figure.run", "game-concepts-in-possession": "soccerball",
    "game-concepts-out-of-possession": "shield", "game-concepts-training-rest": "bed.double",
    "game-concepts-abroad-plane": "airplane", "game-concepts-training-set-pieces": "flag",
    "game-concepts-miscellaneous": "square.grid.2x2", "ui-concepts-more-info": "info.circle",
    # money totals (transfer history): a dark coin stack and a low res sprite
    "game-concepts-coins": "dollarsign.circle", "game-concepts-money-net": "arrow.up.arrow.down",
    "game-concepts-money-avg": "dollarsign.circle",
    # scout report pros and cons
    "game-concepts-procons-international_experience": "flag",
    "game-concepts-procons-important_matches": "trophy",
    "game-concepts-procons-consistency": "checkmark.circle",
    "game-concepts-procons-strength": "bolt",
    "game-concepts-procons-strongest_attribute": "star",
    "game-concepts-procons-versatility": "square.grid.2x2",
    "game-concepts-procons-personality": "person",
    "game-concepts-procons-team_personality": "person.2",
    "game-concepts-procons-chemistry": "person.2",
    "game-concepts-procons-language": "character.bubble",
    "game-concepts-procons-agent_owned": "dollarsign.circle",
    "game-concepts-procons-injury-prone": "bandage",
    "game-concepts-procons-longterm-injury": "bandage",
    "game-concepts-procons-wage-demands": "dollarsign.circle",
    "game-concepts-procons-asking-price": "tag",
    "game-concepts-procons-min-fee": "tag",
    "game-concepts-procons-estimate-cost": "tag",
    "game-concepts-procons-transfer": "arrow.left.arrow.right",
    "game-concepts-procons-transfer-centre": "arrow.left.arrow.right",
    "game-concepts-procons-interest-in-transfer-dp-mq-transfer": "arrow.left.arrow.right",
    "game-concepts-procons-interest_in_loan": "arrow.left.arrow.right",
    "game-concepts-procons-player-form": "chart.line.uptrend",
    "game-concepts-procons-weakest-area": "exclamationmark.triangle",
    "game-concepts-procons-weakest_attribute": "exclamationmark.triangle",
    "game-concepts-procons-tactical-fit-poor": "exclamationmark.triangle",
    "game-concepts-procons-unavailability": "xmark.circle",
    "game-concepts-procons-work_permit": "checklist",
    "game-concepts-procons-registration": "checklist",
    "game-concepts-procons-home_grown_registration": "checklist",
    "game-concepts-procons-adaptability": "globe",
    "game-concepts-procons-vision": "eye",
    "game-concepts-procons-training_development": "chart.line.uptrend",
    "game-concepts-procons-training_attribute_increase": "chart.line.uptrend",
    "game-concepts-procons-training-rating": "figure.run",
    "game-concepts-procons-training_ideal_training_focus": "scope",
}


def symbol(name, cp, px=None, suffix=""):
    # drawn at a fixed font size and centred, so symbols keep their own relative sizes like in sf.
    # the game shrinks skin pictures without mipmaps, so a 48 px picture at 16 px came out jagged: the small
    # variants get their own 32 px picture (2x)
    px = px or SYM_PX
    big = px * 4
    f = ImageFont.truetype(str(SYM_FONT), int(big * 0.78))
    im = Image.new("L", (big * 2, big * 2), 0)
    ImageDraw.Draw(im).text((big // 2, big // 2), chr(cp), font=f, fill=255)
    im = im.crop(im.getbbox())
    w, h = im.size
    if max(w, h) > big * 0.92:
        s = big * 0.92 / max(w, h)
        im = im.resize((max(1, round(w * s)), max(1, round(h * s))), Image.LANCZOS)
    canvas = Image.new("L", (big, big), 0)
    canvas.paste(im, ((big - im.width) // 2, (big - im.height) // 2))
    mask = canvas.resize((px, px), Image.LANCZOS)
    out = Image.new("RGBA", (px, px), (255, 255, 255, 0))
    out.putalpha(mask)
    out.save(SYM_IMG / f"{name}{suffix}.png", optimize=True)


def symbols(text):
    SYM_IMG.mkdir(parents=True, exist_ok=True)
    for name in set(CONCEPTS.values()):
        symbol(name, SYM[name])
        symbol(name, SYM[name], 32, "-sm")
    stock = set(re.findall(r"^\.([a-z0-9_-]+)\s*[,{]", text, flags=re.M))
    lines = ["/* generated by tools/make_icons.py, don't edit. plain stock pictograms as sf symbols;",
             "   the existing tint rules keep colouring them */", ""]
    count = 0
    for base, name in sorted(CONCEPTS.items()):
        cls = sorted(c for c in stock if c == base or re.fullmatch(re.escape(base) + r"_[a-z0-9]+", c))
        if not cls:
            print("no stock class for", base)
            continue
        count += len(cls)
        small = [c for c in cls if c.endswith("_small")]
        rest = [c for c in cls if c not in small]
        for group, file in ((rest, name), (small, name + "-sm")):
            if not group:
                continue
            lines.append(",\n".join("." + c for c in group) + " {")
            lines.append(f'    background-image: url("images/symbols/{file}.png");')
            lines.append("    -unity-background-scale-mode: scale-to-fit;")
            lines.append("}")
            lines.append("")
    SYM_OUT.write_text("\n".join(lines))
    print(f"{SYM_OUT.name}: {count} classes, {len(CONCEPTS)} concepts")


def state_for(cls):
    # (image, state token) for a stock class, or None
    m = re.match(r"scaling-icons-condition-level-([a-z0-9-]+?)(---white)?-size", cls)
    if m:
        lvl, white = m.group(1), m.group(2)
        if white:
            return "bandage", "white"
        if lvl in ("injured", "recurring"):
            return "bandage", "1"
        if lvl == "slightly-injured":
            return "bandage", "2"
        return f"heart-{lvl}", lvl
    m = re.match(r"scaling-icons-form-morale-(\d+)-size", cls)
    if m:
        n = int(m.group(1))
        arrow = "arrow-down" if n <= 3 else "arrow-down-right" if n <= 7 else "arrow-right" if n <= 12 \
            else "arrow-up-right" if n <= 16 else "arrow-up"
        st = "1" if n <= 3 else "2" if n <= 8 else "3" if n <= 12 else "4" if n <= 15 else "5"
        return arrow, st
    m = re.match(r"scaling-icons-sharpness-sharpness-(\d+)-size", cls)
    if m:
        n = int(m.group(1))
        img = ["sq-xmark", "sq-arrow-down", "sq-chevron-down", "sq-minus", "sq-chevron-up", "sq-arrow-up", "sq-check"]
        st = ["1", "2", "2", "3", "4", "4", "5"]
        if 1 <= n <= 7:
            return img[n - 1], st[n - 1]
    m = re.match(r"scaling-icons-morale-happiness-(\w+?)-size", cls)
    if m:
        v = m.group(1)
        if v == "neutral":
            return "face-0", "neutral"
        if v.isdigit() and 1 <= int(v) <= 5:
            # 3 already reads "happy" in game, so it gets the good tone
            return ["face-sad", "face-low", "face-up", "face-happy", "face-happy"][int(v) - 1], "12455"[int(v) - 1]
    # the happiness tile uses a named set; "dissatisfied" shows a slight smile in game ("slightly happy")
    m = re.match(r"scaling-icons-morale-morale-([a-z-]+)$", cls)
    if m:
        return {"very-unhappy": ("face-sad", "1"), "unhappy": ("face-low", "2"), "dissatisfied": ("face-up", "4"),
                "satisfied": ("face-up", "5"), "delighted": ("face-happy", "5"),
                "unknown": ("face-0", "neutral")}.get(m.group(1))
    return None


def main():
    IMG.mkdir(parents=True, exist_ok=True)
    for name, cp in GLYPHS.items():
        glyph(name, cp)
    heart_levels()
    level_rings()
    for name, mouth in (("face-sad", -2), ("face-low", -1), ("face-0", 0), ("face-up", 1), ("face-happy", 2)):
        face(name, mouth)
    text = "".join(p.read_text() for p in STOCK)
    classes = sorted(set(re.findall(r"\.(scaling-icons-(?:condition-level|sharpness-sharpness|form-morale|morale-happiness|morale-morale)-[a-z0-9-]+)", text)))
    groups, missed = {}, []
    for c in classes:
        r = state_for(c)
        if r:
            groups.setdefault(r, []).append(c)
        else:
            missed.append(c)
    lines = ["/* generated by tools/make_icons.py, don't edit. squad status icons as sf symbols style glyphs,",
             "   tinted by state (--apple-state-*) instead of the stock neon sprites */", ""]
    for (img, st), cls in sorted(groups.items()):
        lines.append(",\n".join("." + c for c in cls) + " {")
        lines.append(f'    background-image: url("images/status/{img}.png");')
        lines.append(f"    -unity-background-image-tint-color: var(--apple-state-{st});")
        lines.append("    -unity-background-scale-mode: scale-to-fit;")
        lines.append("}")
        lines.append("")
    # level rings: the club reputation stepper (6 levels) and the analyst level gauge (0 / 50 / 100)
    lines += ["/* level rings: graphite steps on a faint track instead of the coloured pies */", ""]
    rings = [(f"data_display_radial-stepper_6_small_level-{n}", f"pie6-{n}") for n in range(1, 7)]
    rings += [(f"ui-concepts-radial_gauge_{n}", f"level-{n}") for n in (0, 50, 100)]
    for cls, img in rings:
        lines.append(f".{cls} {{")
        lines.append(f'    background-image: url("images/status/{img}.png");')
        lines.append("    -unity-background-image-tint-color: var(--apple-level-fill);")
        lines.append("    -unity-background-scale-mode: scale-to-fit;")
        lines.append("}")
        lines.append("")
    OUT.write_text("\n".join(lines))
    print(f"{OUT.name}: {len(classes) - len(missed)} classes, {len(groups)} rules, missed: {missed}")
    symbols(text)
    return 0


if __name__ == "__main__":
    sys.exit(main())
