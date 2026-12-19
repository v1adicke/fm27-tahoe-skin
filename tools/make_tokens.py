#!/usr/bin/env python3
"""Writes skin/tokens/tahoe.tokens.json (both themes). Unknown stock names are dropped."""
from __future__ import annotations

import json
import math
import re
from pathlib import Path

import fm27

OUT = fm27.ROOT / "skin/tokens/tahoe.tokens.json"

# ---------------------------------------------------------------- colour helpers

def hex_to_rgb(h: str) -> tuple[int, int, int]:
    h = h.lstrip("#")
    return int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16)


def rgb_to_hex(rgb) -> str:
    return "#%02X%02X%02X" % tuple(max(0, min(255, round(c))) for c in rgb)


def rgba(h: str, a: float) -> str:
    r, g, b = hex_to_rgb(h)
    s = f"{round(a, 3):.3f}".rstrip("0").rstrip(".") or "0"
    return f"rgba({r}, {g}, {b}, {s})"


def mix(a: str, b: str, t: float) -> str:
    """sRGB mix: t = 0 -> a, t = 1 -> b."""
    ra, rb = hex_to_rgb(a), hex_to_rgb(b)
    return rgb_to_hex([ra[i] + (rb[i] - ra[i]) * t for i in range(3)])


# --- OKLab for the attribute-style ramp (perceptually even steps) ---
def _srgb_to_lin(c):
    c /= 255
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def _lin_to_srgb(c):
    c = max(0.0, min(1.0, c))
    return 255 * (12.92 * c if c <= 0.0031308 else 1.055 * c ** (1 / 2.4) - 0.055)


def to_oklab(h: str):
    r, g, b = (_srgb_to_lin(c) for c in hex_to_rgb(h))
    l = 0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b
    m = 0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b
    s = 0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b
    l, m, s = l ** (1 / 3), m ** (1 / 3), s ** (1 / 3)
    return (0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s,
            1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s,
            0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s)


def from_oklab(L, a, b) -> str:
    l = (L + 0.3963377774 * a + 0.2158037573 * b) ** 3
    m = (L - 0.1055613458 * a - 0.0638541728 * b) ** 3
    s = (L - 0.0894841775 * a - 1.2914855480 * b) ** 3
    r = 4.0767416621 * l - 3.3077115913 * m + 0.2309699292 * s
    g = -1.2684380046 * l + 2.6097574011 * m - 0.3413193965 * s
    bb = -0.0041960863 * l - 0.7034186147 * m + 1.7076147010 * s
    return rgb_to_hex([_lin_to_srgb(r), _lin_to_srgb(g), _lin_to_srgb(bb)])


def _oklab_to_lin(L, a, b):
    l = (L + 0.3963377774 * a + 0.2158037573 * b) ** 3
    m = (L - 0.1055613458 * a - 0.0638541728 * b) ** 3
    s = (L - 0.0894841775 * a - 1.2914855480 * b) ** 3
    return (4.0767416621 * l - 3.3077115913 * m + 0.2309699292 * s,
            -1.2684380046 * l + 2.6097574011 * m - 0.3413193965 * s,
            -0.0041960863 * l - 0.7034186147 * m + 1.7076147010 * s)


def to_oklch(h: str):
    L, a, b = to_oklab(h)
    return L, math.hypot(a, b), math.degrees(math.atan2(b, a)) % 360


def oklch_in_gamut(L: float, C: float, H: float) -> str:
    """the largest chroma <= C that fits sRGB at this lightness and hue (clipping channels would move the hue)."""
    ca, sa = math.cos(math.radians(H)), math.sin(math.radians(H))

    def fits(c):
        return all(-1e-6 <= x <= 1 + 1e-6 for x in _oklab_to_lin(L, c * ca, c * sa))

    if not fits(C):
        lo, hi = 0.0, C
        for _ in range(40):
            mid = (lo + hi) / 2
            lo, hi = (mid, hi) if fits(mid) else (lo, mid)
        C = lo
    return from_oklab(L, C * ca, C * sa)


def ramp(anchors: list[str], n: int) -> list[str]:
    """n colours along the anchors, interpolated in OKLab."""
    labs = [to_oklab(a) for a in anchors]
    out = []
    for i in range(n):
        t = i / (n - 1) * (len(anchors) - 1)
        k = min(int(t), len(anchors) - 2)
        f = t - k
        p, q = labs[k], labs[k + 1]
        out.append(from_oklab(*[p[j] + (q[j] - p[j]) * f for j in range(3)]))
    return out


# ---------------------------------------------------------------- palette

SYS = {  # name: (dark, light, accessible-dark, accessible-light)
    "red": ("#FF4245", "#FF383C", "#FF6165", "#E9152D"),
    "orange": ("#FF9230", "#FF8D28", "#FFA056", "#C55300"),
    "yellow": ("#FFD600", "#FFCC00", "#FEDF43", "#A16A00"),
    "green": ("#30D158", "#34C759", "#4AD968", "#008932"),
    "mint": ("#00DAC3", "#00C8B3", "#54DFCB", "#008575"),
    "teal": ("#00D2E0", "#00C3D0", "#3BDDEC", "#008198"),
    "cyan": ("#3CD3FE", "#00C0E8", "#6DD9FF", "#007EAE"),
    "blue": ("#0091FF", "#0088FF", "#5CB8FF", "#1E6EF4"),
    "indigo": ("#6D7CFF", "#6155F5", "#A7AAFF", "#564ADE"),
    "purple": ("#DB34F2", "#CB30E0", "#EA8DFF", "#B02FC2"),
    "pink": ("#FF375F", "#FF2D55", "#FF8AC4", "#E7124D"),
    "brown": ("#B78A66", "#AC7F5E", "#DBA679", "#956D51"),
}
GRAY = {  # greys dark / light
    1: ("#8E8E93", "#8E8E93"), 2: ("#636366", "#AEAEB2"), 3: ("#48484A", "#C7C7CC"),
    4: ("#3A3A3C", "#D1D1D6"), 5: ("#2C2C2E", "#E5E5EA"), 6: ("#1C1C1E", "#F2F2F7"),
}
WHITE, BLACK = "#FFFFFF", "#000000"
# a bit stronger than usual: fm is far denser than a normal app and small grey data got lost
LABEL = (rgba(WHITE, 0.9), rgba(BLACK, 0.9))
SECONDARY = ("rgba(235, 235, 245, 0.68)", "rgba(60, 60, 67, 0.72)")
TERTIARY = ("rgba(235, 235, 245, 0.42)", "rgba(60, 60, 67, 0.45)")
# separators: 10 %, anything louder is too much on a dense table
SEPARATOR = ("rgba(255, 255, 255, 0.1)", "rgba(0, 0, 0, 0.1)")
TRANSPARENT = "rgba(0, 0, 0, 0)"


def wb(dark_alpha: float, light_alpha: float) -> dict:
    """white-with-alpha in dark, black-with-alpha in light."""
    return {"dark": rgba(WHITE, dark_alpha), "light": rgba(BLACK, light_alpha)}


def bw(dark_alpha: float, light_alpha: float) -> dict:
    """black-with-alpha in dark, white-with-alpha in light (scrims)."""
    return {"dark": rgba(BLACK, dark_alpha), "light": rgba(WHITE, light_alpha)}


def dl(dark: str, light: str) -> dict:
    return {"dark": dark, "light": light}


def gray(n: int) -> dict:
    return dl(*GRAY[n])


# ---------------------------------------------------------------- club accent (attribute highlights)

# must match ClubAccent.Steps in the companion (TahoeCompanion.Core/ClubAccent.cs): one class per hue step
ACCENT_STEPS = 24
ACCENT_MODULE = fm27.ROOT / "skin/modules/46-club-accent.uss"
# every step keeps the lightness and chroma of this blue (the highlight that read well in both themes,
# 1.0.1 feedback), only the hue moves: every club highlights equally strong
ACCENT_REF = {"dark": "#0091FF", "light": "#0088FF"}
ACCENT_ALPHA = {"key": (0.18, 0.24), "pref": (0.09, 0.12), "pref-dot": (0.5, 0.4)}


def accent_colour(theme: str, hue: float) -> str:
    L, C, _ = to_oklch(ACCENT_REF[theme])
    return oklch_in_gamut(L, C, hue)


def accent_set(dark: str, light: str) -> dict:
    return {
        "key": dl(rgba(dark, ACCENT_ALPHA["key"][0]), rgba(light, ACCENT_ALPHA["key"][1])),
        "pref": dl(rgba(dark, ACCENT_ALPHA["pref"][0]), rgba(light, ACCENT_ALPHA["pref"][1])),
        "edge": dl(dark, light),
        "pref-dot": dl(rgba(dark, ACCENT_ALPHA["pref-dot"][0]), rgba(light, ACCENT_ALPHA["pref-dot"][1])),
    }


# white / grey / black clubs, screens without a club header, no companion. firmer than the grey of 1.0
# (feedback: key rows hard to find on the graphite card), with a clear edge on key rows
ACCENT_NEUTRAL = {
    "key": wb(0.15, 0.09),
    "pref": wb(0.075, 0.045),
    "edge": dl("#AEAEB2", "#8E8E93"),
    "pref-dot": wb(0.4, 0.3),
}


def accent_module() -> str:
    out = ["/* generated by tools/make_tokens.py, edit that, not this file.",
           "   attribute highlights in the club colour: the companion marks a player or staff report card with",
           "   tahoe-accent-<n> (the header's hue in 15 degree steps) and the rows below it take that step's colours.",
           "   tahoe-accent-neutral (white, grey and black clubs) needs no rule: the :root values are the neutral set */",
           ""]
    for n in range(ACCENT_STEPS):
        t = f"--tahoe-accent-{n}"
        out += [f".tahoe-accent-{n} {{",
                f"    --tahoe-attr-key: var({t}-key);",
                f"    --tahoe-attr-pref: var({t}-pref);",
                f"    --tahoe-attr-key-edge: var({t}-edge);",
                f"    --tahoe-attr-key-dot: var({t}-edge);",
                f"    --tahoe-attr-pref-dot: var({t}-pref-dot);",
                "}", ""]
    return "\n".join(out)


# ---------------------------------------------------------------- the map

def readable_on_white(h: str) -> str:
    # same hue, darker and a bit richer, so pastel role colours read on white (0.52 still looked washed out)
    L, a, b = to_oklab(h)
    return from_oklab(min(L, 0.46), a * 1.3, b * 1.3)


def calm_on_dark(h: str) -> str:
    # dark: the stock role pastels include neon lime and yellow; same hue, less chroma, an even lightness
    L, a, b = to_oklab(h)
    return from_oklab(min(max(L, 0.74), 0.84), a * 0.72, b * 0.72)


def build_variables() -> dict:
    v: dict[str, object] = {}

    # --- own tokens
    v["--tahoe-text-tertiary"] = dl(*TERTIARY)
    v["--tahoe-separator"] = dl(*SEPARATOR)
    v["--tahoe-glass-surface"] = dl("rgba(42, 42, 42, 0.94)", "rgba(246, 246, 246, 0.94)")
    v["--tahoe-glass-border"] = wb(0.12, 0.08)
    # status icon states (make_icons.py): 1 bad .. 5 good, palette colours instead of fm neon;
    # light gets deeper yellow/green so the glyphs hold up on white
    v["--tahoe-state-1"] = dl(SYS["red"][0], SYS["red"][1])
    v["--tahoe-state-2"] = dl(SYS["orange"][0], SYS["orange"][1])
    # coloured by state so the column reads at a glance (graphite good states were tried, the user wanted
    # colour back): red, orange, yellow middle, two greens
    v["--tahoe-state-3"] = dl("#FFD60A", "#E0A800")
    v["--tahoe-state-4"] = dl("#7FD98F", "#5DBB6E")
    v["--tahoe-state-5"] = dl("#30D158", "#28A745")
    v["--tahoe-state-neutral"] = dl("#636366", "#C7C7CC")
    v["--tahoe-state-white"] = dl(WHITE, WHITE)
    # hovered tile: a hint, not a grey slab (white 5 % over the dark group, a light grey on white)
    # coaching adjective tags (staff, head coach profile): neon text on a pale fill was unreadable in light.
    # the same tinted capsule as the status tags: neutral for the middle, orange for unsuited, greens up top
    for name, (dk, lt) in {"unsuited": (SYS["orange"][0], SYS["orange"][3]),
                           "good": ("#C4DC4B", "#3DA958"), "very-good": ("#9FD957", "#22A04B"),
                           "outstanding": ("#6BD560", "#0E8F3E"), "elite": (SYS["green"][0], "#007A33")}.items():
        v[f"--status-coaching-adjective-ratings-{name}-text"] = dl(dk, lt)
        v[f"--status-coaching-adjective-ratings-{name}-surface"] = dl(rgba(dk, 0.16), rgba(lt, 0.12))
        # opaque version: drawn as a tinted image over the literal stock fill, which must not show through
        v[f"--tahoe-coaching-{name}-fill"] = dl(mix(dk, "#262626", 0.84), mix(lt, WHITE, 0.88))
    for name in ("average", "competent", "reasonable"):
        v[f"--status-coaching-adjective-ratings-{name}-text"] = dl("rgba(255, 255, 255, 0.85)", "rgba(0, 0, 0, 0.75)")
        v[f"--status-coaching-adjective-ratings-{name}-surface"] = wb(0.0, 0.0)
        v[f"--tahoe-coaching-{name}-fill"] = dl("rgba(0, 0, 0, 0)", "rgba(0, 0, 0, 0)")
    v["--tahoe-gold-text"] = dl("#FFB82A", "#B86E00")
    # plain system colours for small fills (radial gauges, level pies)
    for hue in ("green", "yellow", "orange", "red", "blue", "purple", "teal"):
        v[f"--tahoe-fill-{hue}"] = dl(SYS[hue][0], SYS[hue][1])
    # message / category tags: dark mode needs a light foreground on a deeper tint (the plain system
    # colours read dark-on-dark at 11 px); light keeps the accessible dark text on a pale tint
    for hue in ("blue", "teal", "green", "pink", "orange", "purple", "red", "yellow", "indigo"):
        v[f"--tahoe-tag-{hue}-text"] = dl(mix(SYS[hue][0], WHITE, 0.38), SYS[hue][3])
        v[f"--tahoe-tag-{hue}-bg"] = dl(rgba(SYS[hue][0], 0.24), rgba(SYS[hue][1], 0.13))
    # unread message: the whole row in a soft blue (grey would look like the selected row)
    v["--tahoe-message-unread-bg"] = dl(rgba(SYS["blue"][0], 0.16), rgba(SYS["blue"][1], 0.09))
    # chart series (supporter mix, pies): the system colours softened, full strength was garish in big areas
    for hue in ("green", "mint", "blue", "pink", "purple", "orange", "teal", "yellow", "red"):
        v[f"--tahoe-chart-{hue}"] = dl(mix(SYS[hue][0], "#1E1E1E", 0.22), mix(SYS[hue][1], WHITE, 0.32))
    v["--tahoe-tile-hover"] = dl("rgba(255, 255, 255, 0.085)", "#F7F7F9")
    v["--tahoe-text-selection"] = dl("rgba(255, 255, 255, 0.28)", "rgba(0, 0, 0, 0.16)")
    v["--tahoe-scrim"] = dl("rgba(0, 0, 0, 0.22)", "rgba(0, 0, 0, 0.06)")
    # staff role colours (coaching team, staff lists): the stock -20 shades are pastels for dark
    # backgrounds; light keeps the hue at a readable lightness
    stock_vars = fm27.uss_dump() / "FigmaStyleVariables.uss"
    if stock_vars.exists():
        for name, hexv in re.findall(r"(--staff-[a-z-]+-20):\s*(#[0-9a-fA-F]{6});", stock_vars.read_text()):
            v[name] = dl(calm_on_dark(hexv), readable_on_white(hexv))
    # start / loading screens: desktop wallpaper with a glass card on top
    v["--tahoe-wallpaper"] = dl('url("images/wallpaper-dark.png")', 'url("images/wallpaper-light.png")')
    v["--tahoe-glass-card"] = dl("rgba(44, 44, 48, 0.74)", "rgba(255, 255, 255, 0.72)")
    v["--tahoe-club-opacity"] = dl("0.55", "0.45")
    v["--tahoe-surface-elevated"] = dl("#2B2B2B", "#FFFFFF")

    # --- surfaces and text (§4.1)
    v["--colours-ui-deep"] = dl("#1E1E1E", "#E5E5EA")
    v["--colours-ui-base"] = dl("#232323", "#F2F2F7")
    v["--colours-ui-soft"] = dl("#2B2B2B", "#FFFFFF")
    v["--colours-ui-strong"] = dl("#363636", "#FFFFFF")
    v["--colours-ui-text-strong"] = dl(*LABEL)
    v["--colours-ui-text-soft"] = dl(*SECONDARY)
    v["--global-text-primary"] = dl(*LABEL)
    v["--global-text-secondary"] = dl(*SECONDARY)
    v["--global-text-primary-alt"] = dl(BLACK, WHITE)
    for k in ("men-primary", "primary-mens", "women-primary", "primary-womens"):
        v[f"--global-text-{k}"] = dl(*LABEL)
    for k in ("men-secondary", "secondary-mens", "women-secondary", "secondary-womens"):
        v[f"--global-text-{k}"] = dl(*SECONDARY)
    v["--global-border-color"] = dl(*SEPARATOR)
    v["--global-icon-surface"] = dl(*LABEL)
    v["--global-icon-surface-alt"] = dl(BLACK, WHITE)
    v["--global-icon-surface-transparency"] = dl(*TERTIARY)
    v["--global-surface-icon-standard"] = dl(*LABEL)
    v["--global-surface-icon-alternate"] = dl(BLACK, WHITE)
    v["--global-sink-surface-base"] = bw(0.40, 0.06)
    v["--global-sink-surface-soft"] = bw(0.20, 0.03)
    v["--global-sink-surface-strong"] = bw(0.65, 0.10)
    v["--colours-nav-on-light-text"] = dl(rgba(BLACK, 0.85), rgba(BLACK, 0.85))

    # --- layout modules / surfaces
    v["--layout-modules-tiles-background"] = dl("rgba(255, 255, 255, 0.055)", "#FFFFFF")
    # groups are a fill, no outline (light theme keeps the hairline, white on light grey needs it)
    v["--layout-modules-tiles-border-color"] = dl("rgba(255, 255, 255, 0)", SEPARATOR[1])
    v["--layout-modules-tiles-border-radius"] = "12px"
    v["--layout-modules-tiles-border-thickness"] = "1px"
    v["--layout-modules-tiles-heading"] = dl(*SECONDARY)
    v["--layout-modules-tiles-title-color"] = dl(*SECONDARY)
    v["--layout-modules-tiles-interaction-border-color"] = dl("rgba(255, 255, 255, 0)", "rgba(0, 0, 0, 0.08)")
    v["--layout-modules-tiles-interaction-surface-default"] = dl("rgba(28, 28, 30, 0.85)", "rgba(255, 255, 255, 0.85)")
    v["--layout-modules-tiles-interaction-surface-hover"] = dl("rgba(44, 44, 46, 0.85)", "rgba(242, 242, 247, 0.9)")
    v["--layout-modules-tiles-interaction-surface-pressed"] = dl("rgba(58, 58, 60, 0.85)", "rgba(229, 229, 234, 0.9)")
    v["--layout-modules-tiles-surface-default"] = wb(0.35, 0.25)
    v["--layout-modules-block-surface"] = dl("rgba(255, 255, 255, 0.055)", "#FFFFFF")
    v["--layout-modules-block-border-colour"] = dl("rgba(255, 255, 255, 0)", SEPARATOR[1])
    v["--layout-modules-block-color"] = wb(0.20, 0.15)
    v["--layout-modules-block-radius"] = "12px"
    # attribute highlights (key / preferable rows of the role) follow the club of the page: see ACCENT_* above
    # and 46-club-accent.uss. :root holds the neutral set
    v["--tahoe-chart-axis"] = wb(0.3, 0.25)
    for n in range(ACCENT_STEPS):
        for part, val in accent_set(accent_colour("dark", n * 360 / ACCENT_STEPS),
                                    accent_colour("light", n * 360 / ACCENT_STEPS)).items():
            v[f"--tahoe-accent-{n}-{part}"] = val
    v["--tahoe-attr-key"] = ACCENT_NEUTRAL["key"]
    v["--tahoe-attr-pref"] = ACCENT_NEUTRAL["pref"]
    v["--tahoe-attr-key-edge"] = ACCENT_NEUTRAL["edge"]
    v["--tahoe-attr-key-dot"] = ACCENT_NEUTRAL["edge"]
    v["--tahoe-attr-pref-dot"] = ACCENT_NEUTRAL["pref-dot"]
    # the empty step of segmented bars (recruitment focus) used the old grey legend dot
    v["--tahoe-segment-empty"] = dl("#55555A", "#D8D8DC")
    # --color: a stock root var (literal white) read only by .finances-projection-text-color-neutral (salary page:
    # payroll, percentage, wage columns); white on white in light. the label colour in both themes
    v["--color"] = dl(*LABEL)
    # segmented control drawn from its segments (schedule view bar): track = the segment fill composited on the
    # window, selected = the raised pill (light white, dark a lifted grey)
    v["--tahoe-segment-track"] = dl("#323232", "#DADADF")
    v["--tahoe-segment-selected"] = dl("#5A5A5E", "#FFFFFF")
    # secondary control on an entity header (actions): a quiet plate that takes the header's tint, not a grey slab
    v["--tahoe-header-control"] = dl("rgba(255, 255, 255, 0.10)", "rgba(255, 255, 255, 0.70)")
    v["--tahoe-header-control-hover"] = dl("rgba(255, 255, 255, 0.16)", "rgba(255, 255, 255, 0.92)")
    v["--tahoe-header-control-pressed"] = dl("rgba(255, 255, 255, 0.06)", "rgba(255, 255, 255, 0.50)")
    v["--tahoe-header-control-border"] = dl("rgba(255, 255, 255, 0.14)", "rgba(0, 0, 0, 0.12)")
    # cards sitting on an identity surface (fixtures in a competition header): their own plate on the tint
    v["--tahoe-identity-card"] = dl("rgba(255, 255, 255, 0.06)", "rgba(255, 255, 255, 0.78)")
    v["--tahoe-identity-card-border"] = dl("rgba(255, 255, 255, 0)", "rgba(0, 0, 0, 0.06)")
    # inset group inside a card (attribute columns, finance sections): a step darker than the card
    # inset groups (profile attribute columns, dialog groups): in dark a step lighter than the card, as grouped
    # boxes are in a dark ui; a black wash made the attribute columns read as holes (user, keeper profile)
    v["--tahoe-inset"] = dl("rgba(255, 255, 255, 0.03)", "#F5F5F7")
    # pitch in tiles: graphite instead of grass, the lines stay white
    v["--pitch-tile-default-background"] = dl("#262626", "#F5F5F7")
    v["--tahoe-pitch-preview"] = dl("#3A3A3C", "#E8E8ED")
    v["--tahoe-pitch-lines"] = dl("rgba(255, 255, 255, 0.4)", "rgba(0, 0, 0, 0.22)")
    # toolbar keeps only a hint of the club colour
    v["--tahoe-toolbar-club-opacity"] = "0.14"
    # tahoe toolbar: controls sit in glass capsules, the selected item is a lighter pill
    v["--tahoe-toolbar-pill"] = dl("rgba(255, 255, 255, 0.07)", "rgba(0, 0, 0, 0.05)")
    v["--tahoe-toolbar-pill-border"] = wb(0.08, 0.06)
    v["--tahoe-selected-pill"] = dl("rgba(255, 255, 255, 0.16)", "rgba(0, 0, 0, 0.08)")
    # graphite accent: an "on" switch is system grey, not green
    v["--tahoe-switch-on"] = dl("#8E8E93", "#8E8E93")
    # radio buttons: thin ring, graphite when checked
    v["--tahoe-radio-border"] = dl("rgba(255, 255, 255, 0.30)", "rgba(0, 0, 0, 0.25)")
    v["--tahoe-radio-fill"] = dl("rgba(255, 255, 255, 0.06)", "#FFFFFF")
    # entity page headers (player, club): a soft club tint, not a wall of colour
    v["--tahoe-entity-club-opacity"] = "0.22"
    # overlay border that game tiles draw on top of themselves: a faint edge, not an outline
    v["--tahoe-tile-edge"] = wb(0.06, 0.08)
    # popovers (tutorial tips, menus): popover material without blur
    v["--tahoe-popover"] = dl("#323232", "#FAFAFA")
    # report headers keep their content inside the club gradient, so a graphite veil goes on top of it instead
    v["--tahoe-entity-header-veil"] = dl("rgba(30, 30, 30, 0.6)", "rgba(236, 236, 236, 0.6)")
    v["--layout-modules-cell-surface-default"] = wb(0.06, 0.04)
    v["--layout-modules-cell-surface-hover"] = wb(0.10, 0.07)
    v["--layout-modules-cell-surface-pressed"] = wb(0.06, 0.04)
    v["--layout-modules-cell-border-color"] = wb(0.08, 0.08)
    v["--layout-modules-cell-text-base"] = dl(*LABEL)
    v["--layout-modules-cell-text-soft"] = dl(*SECONDARY)
    # cards sit above the #1E1E1E window, so they are lighter than it (dark elevation)
    v["--layout-surfaces-cards-surface"] = dl("#2A2A2A", "#FFFFFF")
    v["--tiles-surface-light-default"] = dl("#2A2A2A", "#FFFFFF")              # .tile-default-background
    v["--internal-design-system-surface-tile"] = wb(0.04, 0.03)               # .background-color-global-lift-surface-soft
    v["--layout-ui-tiles-interaction-surface-light-default"] = wb(0.06, 0.04)  # .layout-tile-interaction-button-background
    v["--layout-surfaces-color"] = dl(*SEPARATOR)
    # dialogs, menus and tooltips are opaque: at 0.96 bright things behind them still ghosted through
    v["--layout-surfaces-modal-surface"] = dl("#323232", "#FFFFFF")
    # light uses the grouped grey so the white cards inside stand out
    v["--layout-surfaces-modules-modal"] = dl("#2C2C2E", "#F2F2F7")
    v["--layout-surfaces-report-surface-default"] = dl("#1E1E1E", "#F2F2F7")
    v["--layout-surfaces-tools-surface"] = dl("#1E1E1E", "#F2F2F7")
    v["--layout-surfaces-border-radius"] = "10px"
    v["--layout-surfaces-border-width"] = "1px"
    v["--layout-surfaces-breadcrumb-divider-active"] = dl(WHITE, BLACK)
    v["--layout-surfaces-breadcrumb-divider-inactive"] = dl(*TERTIARY)
    v["--layout-surfaces-breadcrumb-title-active"] = dl(*LABEL)
    v["--layout-surfaces-breadcrumb-title-inactive"] = dl(*SECONDARY)
    v["--layout-ui-cards-dark-background"] = dl("#2A2A2A", "#FFFFFF")
    v["--layout-ui-cards-light-background"] = dl("#2A2A2A", "#FFFFFF")
    v["--layout-ui-cards-dark-border"] = dl(*SEPARATOR)
    v["--layout-ui-cards-light-border"] = dl(*SEPARATOR)
    v["--layout-ui-cell-focus-mens-background-pressed"] = wb(0.16, 0.09)
    v["--layout-ui-cell-focus-default-text"] = dl(*LABEL)
    for g in ("mens", "womens"):
        v[f"--layout-ui-cell-focus-{g}-normal-text"] = dl(*LABEL)
        v[f"--layout-ui-cell-focus-{g}-virtual-text"] = dl(*SECONDARY)

    # --- accent and states (§4.2): monochrome
    v["--brand-theme-primary"] = dl(WHITE, "#1D1D1F")
    v["--brand-theme-primary-soft"] = dl(rgba(WHITE, 0.85), "#3A3A3C")
    v["--brand-theme-accent"] = dl(WHITE, BLACK)
    v["--brand-theme-accent-40"] = wb(0.40, 0.40)
    v["--brand-theme-primary-0"] = wb(0.0, 0.0)
    v["--brand-theme-primary-08"] = wb(0.08, 0.08)
    v["--brand-theme-primary-16"] = wb(0.16, 0.16)
    v["--brand-theme-primary-70"] = wb(0.70, 0.70)
    v["--brand-theme-light"] = dl("#8E8E93", "#6E6E73")
    # prominent buttons (continue, actions, edit search): graphite default button with white text instead of
    # solid white / black. dark: a deep graphite (a mid grey read as a stray light patch on the dark bars)
    v["--tahoe-prominent"] = dl("#48484A", "#6E6E73")
    v["--tahoe-prominent-hover"] = dl("#545456", "#636366")
    # plain progress bars (budgets, loading) were solid black: graphite like the accent
    v["--data-progress-indicator-foreground"] = dl("#C7C7CC", "#48484A")
    v["--tahoe-on-prominent"] = dl(WHITE, WHITE)
    v["--brand-theme-primary-accent"] = dl("#48484A", "#6E6E73")
    v["--brand-theme-primary-accent-soft"] = dl("#545456", "#636366")
    v["--brand-theme-ui-base"] = dl(WHITE, "#1D1D1F")
    v["--brand-theme-ui-soft"] = dl(rgba(WHITE, 0.85), "#3A3A3C")

    v["--theme-core-primary-surface-default"] = dl("#48484A", "#6E6E73")
    v["--theme-core-primary-surface-hover"] = dl("#545456", "#636366")
    v["--theme-core-primary-surface-disabled"] = wb(0.25, 0.20)
    v["--theme-core-primary-border-default"] = TRANSPARENT
    v["--theme-core-base-surface-base-default"] = wb(0.10, 0.05)
    v["--theme-core-base-surface-base-hover"] = wb(0.14, 0.09)
    v["--theme-core-base-surface-base-pressed"] = wb(0.06, 0.04)
    v["--theme-core-base-surface-base-disabled"] = wb(0.04, 0.03)
    v["--theme-core-base-surface-soft-default"] = wb(0.04, 0.03)
    v["--theme-core-base-surface-soft-hover"] = wb(0.10, 0.07)
    v["--theme-core-base-surface-soft-pressed"] = wb(0.06, 0.04)
    v["--theme-core-base-surface-soft-disabled"] = wb(0.02, 0.02)
    # dark controls are fill only, light ones keep a thin edge
    v["--theme-core-base-border-base-default"] = wb(0.04, 0.12)
    v["--theme-core-base-border-base-disabled"] = wb(0.08, 0.06)
    v["--theme-core-base-border-soft-default"] = wb(0.10, 0.08)
    v["--theme-core-base-border-soft-disabled"] = wb(0.06, 0.04)
    v["--theme-core-overlay-surface-default"] = wb(0.06, 0.04)
    v["--theme-core-overlay-surface-hover"] = wb(0.14, 0.09)
    v["--theme-core-overlay-surface-disabled"] = wb(0.03, 0.03)
    v["--theme-core-overlay-border-selected"] = dl(WHITE, BLACK)
    v["--theme-core-overlay-border-unselected"] = wb(0.35, 0.30)
    v["--theme-core-overlay-border-disabled"] = wb(0.12, 0.10)
    v["--theme-core-secondary-border-default"] = wb(0.56, 0.50)
    v["--theme-core-secondary-border-hover"] = wb(0.85, 0.80)
    v["--theme-core-secondary-border-disabled"] = wb(0.30, 0.25)
    v["--theme-core-tertiary-surface-default"] = wb(0.75, 0.70)
    v["--theme-core-tertiary-surface-hover"] = wb(0.85, 0.80)
    v["--theme-core-tertiary-surface-pressed"] = wb(0.56, 0.50)
    v["--theme-core-tertiary-surface-disabled"] = wb(0.35, 0.30)

    for prefix in ("--core-controls", "--layout-ui-core-controls"):
        for plat in ("pc", "console"):
            v[f"{prefix}-surface-{plat}-default"] = wb(0.08, 0.05)
            v[f"{prefix}-surface-{plat}-hover"] = wb(0.14, 0.09)
            v[f"{prefix}-surface-{plat}-active"] = wb(0.16, 0.10)
            v[f"{prefix}-surface-{plat}-pressed"] = wb(0.06, 0.04)
            v[f"{prefix}-surface-{plat}-disabled"] = wb(0.04, 0.03)
            v[f"{prefix}-border-{plat}-default"] = wb(0.14, 0.12)
            v[f"{prefix}-border-{plat}-hover"] = wb(0.20, 0.16)
            v[f"{prefix}-border-{plat}-active"] = wb(0.20, 0.16)
            v[f"{prefix}-border-{plat}-pressed"] = wb(0.20, 0.16)
            v[f"{prefix}-border-{plat}-disabled"] = wb(0.08, 0.06)
        v[f"{prefix}-icon-default"] = dl(*LABEL)
        v[f"{prefix}-icon-disabled"] = dl(*TERTIARY)
        v[f"{prefix}-text-default"] = dl(*LABEL)
        v[f"{prefix}-text-disabled"] = dl(*TERTIARY)

    v["--buttons-global-primary-text"] = dl(*LABEL)
    v["--buttons-text-default"] = dl(*LABEL)
    v["--buttons-icons-default"] = dl(*LABEL)
    v["--buttons-primary-surface-default"] = dl(WHITE, "#1D1D1F")
    v["--buttons-primary-surface-hover"] = dl(rgba(WHITE, 0.85), "#3A3A3C")
    v["--buttons-primary-surface-disabled"] = wb(0.25, 0.20)
    v["--buttons-primary-border-default"] = TRANSPARENT
    v["--buttons-primary-border-disabled"] = TRANSPARENT
    v["--buttons-secondary-border-default"] = wb(0.18, 0.25)
    v["--buttons-secondary-border-hover"] = wb(0.50, 0.40)
    v["--buttons-secondary-border-disabled"] = wb(0.15, 0.12)
    v["--buttons-toggle-active-base-background"] = wb(0.14, 0.09)
    v["--buttons-toggle-active-base-surface"] = wb(0.14, 0.09)
    v["--buttons-toggle-active-base-hover"] = wb(0.20, 0.13)
    v["--buttons-toggle-active-base-border"] = wb(0.20, 0.16)
    # selected segment: grey pill in dark, white pill in light; the label is always the primary text
    v["--buttons-toggle-active-primary-surface"] = dl("#636366", "#FFFFFF")
    v["--buttons-toggle-active-primary-hover"] = dl("#6E6E73", "#F5F5F7")
    v["--buttons-toggle-active-primary-border"] = TRANSPARENT
    # off toggles / list radio rows: filled, no outline (dark); light keeps a thin edge
    v["--buttons-toggle-notactive-background"] = wb(0.05, 0.0)
    v["--buttons-toggle-notactive-surface"] = TRANSPARENT
    v["--buttons-toggle-notactive-hover"] = wb(0.10, 0.07)
    v["--buttons-toggle-notactive-surface-hover"] = wb(0.08, 0.05)
    v["--buttons-toggle-notactive-border"] = dl("rgba(255, 255, 255, 0)", "rgba(0, 0, 0, 0.12)")
    v["--buttons-toggle-notactive-border-hover"] = wb(0.35, 0.28)
    v["--buttons-toggle-disabled-background"] = TRANSPARENT
    v["--buttons-toggle-disabled-border"] = wb(0.08, 0.06)
    # modal scrim (cards, popups, processing): a white veil in light washed the screen out instead of
    # stepping it back; a light black dim like behind a modal sheet
    # spider charts (data hub, player key attributes): the middle grade of the value labels is the stock
    # lavender #E6E6FA, invisible on white; graphite in light, near white in dark
    v["--colours-brand-light"] = dl("#EBEBF5", "#48484A")
    v["--midnight-alpha-65"] = dl("rgba(0, 0, 0, 0.65)", "rgba(0, 0, 0, 0.25)")
    # the navy "midnight" surface (team selection, conversations, search) becomes the window background
    v["--midnight"] = dl("#1E1E1E", "#E5E5EA")
    v["--tahoe-window-midnight"] = dl("#1E1E1E", "#E5E5EA")
    v["--midnight-alpha-80"] = dl("rgba(0, 0, 0, 0.55)", "rgba(0, 0, 0, 0.06)")
    v["--layout-ui-tiles-interaction-border-default"] = wb(0.06, 0.10)
    # tile outlines: dark groups have none, light ones keep a faint edge
    v["--layout-ui-tiles-light-border"] = wb(0.0, 0.08)
    v["--buttons-global-secondary-text"] = dl(*SECONDARY)
    v["--buttons-global-icon-surface"] = dl(*LABEL)
    v["--buttons-global-radius-extra-small"] = "4px"
    v["--buttons-global-radius-small"] = "6px"
    v["--buttons-global-radius-regular"] = "8px"
    v["--interaction-global-color-aa-contrast"] = wb(0.65, 0.60)
    v["--interaction-global-color-feedback-active"] = dl(WHITE, BLACK)
    v["--interaction-global-color-feedback-disabled"] = dl(*TERTIARY)
    # feedback colours are used as text: light theme takes the accessible variants (AA on white)
    v["--interaction-global-color-feedback-negative"] = dl(SYS["red"][0], SYS["red"][3])
    v["--interaction-global-color-feedback-positive"] = dl(SYS["green"][0], SYS["green"][3])
    v["--interaction-global-color-feedback-warning"] = dl(SYS["orange"][0], SYS["orange"][3])
    v["--interaction-global-color-max-contrast"] = dl(WHITE, BLACK)
    v["--interaction-global-icon-surface"] = dl(*LABEL)
    v["--interaction-global-text-base"] = dl(*LABEL)
    v["--interaction-global-text-soft"] = dl(*SECONDARY)
    v["--interaction-global-text-disabled"] = dl(*TERTIARY)
    v["--interaction-global-radius-sm"] = "4px"
    v["--interaction-global-radius-md"] = "6px"
    v["--interaction-global-radius-lg"] = "8px"

    # continue button: graphite prominent fill; "must respond" keeps a warning colour
    v["--continue-button-default-background"] = dl("#48484A", "#6E6E73")
    v["--continue-button-default-background-hover"] = dl("#545456", "#636366")
    v["--continue-button-default-background-secondary"] = dl("#48484A", "#6E6E73")
    v["--continue-button-default-border"] = TRANSPARENT
    v["--continue-button-default-grad-l"] = dl("#48484A", "#6E6E73")
    v["--continue-button-default-grad-r"] = dl("#48484A", "#6E6E73")
    v["--continue-button-standard-surface"] = dl("#48484A", "#6E6E73")
    v["--continue-button-standard-surface-gradient-l"] = dl("#48484A", "#6E6E73")
    v["--continue-button-standard-surface-gradient-r"] = dl("#48484A", "#6E6E73")
    v["--continue-button-standard-surface-hover-gradient-l"] = dl("#545456", "#636366")
    v["--continue-button-standard-surface-hover-gradient-r"] = dl("#545456", "#636366")
    v["--continue-button-standard-border"] = TRANSPARENT
    v["--continue-button-standard-border-hover"] = TRANSPARENT
    v["--continue-button-match-default-border"] = TRANSPARENT
    v["--continue-button-must-respond-background"] = dl(SYS["orange"][0], SYS["orange"][1])
    v["--continue-button-must-respond-background-hover"] = dl(SYS["orange"][2], SYS["orange"][3])
    v["--continue-button-must-respond-background-secondary"] = TRANSPARENT
    v["--continue-button-must-respond-border"] = TRANSPARENT
    v["--continue-button-response-required-border"] = TRANSPARENT
    v["--continue-button-response-required-surface"] = dl(SYS["orange"][0], SYS["orange"][1])
    v["--continue-button-response-required-surface-hover"] = dl(SYS["orange"][2], SYS["orange"][3])
    v["--continue-button-response-required-surface-gradient-l"] = dl(SYS["orange"][0], SYS["orange"][1])
    v["--continue-button-response-required-surface-gradient-r"] = dl(SYS["orange"][0], SYS["orange"][1])
    v["--continue-button-response-required-surface-hover-gradient-l"] = dl(SYS["orange"][2], SYS["orange"][3])
    v["--continue-button-response-required-surface-hover-gradient-r"] = dl(SYS["orange"][2], SYS["orange"][3])
    v["--accessibility-focus"] = wb(0.50, 0.40)
    v["--controller-focus-border-colour"] = wb(0.50, 0.40)

    # --- data tables
    v["--data-tables-background"] = TRANSPARENT
    v["--data-tables-background-odd"] = wb(0.035, 0.025)
    v["--data-tables-background-hover"] = wb(0.07, 0.045)
    v["--data-tables-background-selected"] = wb(0.16, 0.09)
    v["--data-tables-background-focus-cell"] = wb(0.20, 0.12)
    v["--data-tables-background-accent"] = wb(0.04, 0.03)
    v["--data-tables-border"] = wb(0.08, 0.08)
    v["--data-tables-border-selected"] = wb(0.50, 0.40)
    for name, hue in (("blue", "blue"), ("green", "green"), ("orange", "orange"), ("purple", "purple"), ("red", "red")):
        v[f"--data-tables-accent-{name}"] = dl(SYS[hue][0], SYS[hue][1])
    v["--data-tables-key-accent"] = dl(mix(SYS["blue"][0], WHITE, 0.55), SYS["blue"][3])
    v["--data-tables-preferred-accent"] = dl(mix(SYS["green"][0], WHITE, 0.55), SYS["green"][3])
    v["--data-tables-ip-key-highlight"] = dl(SYS["pink"][0], SYS["pink"][1])
    v["--data-tables-ip-preferred-highlight"] = dl(SYS["purple"][0], SYS["purple"][1])
    v["--data-tables-oop-key-highlight"] = dl(SYS["mint"][0], SYS["mint"][1])
    v["--data-tables-oop-preferred-highlight"] = dl(SYS["blue"][0], SYS["blue"][1])
    v["--data-tables-ip-key-accent"] = dl(rgba(SYS["pink"][0], 0.12), rgba(SYS["pink"][1], 0.12))
    v["--data-tables-ip-preferred-accent"] = dl(rgba(SYS["purple"][0], 0.12), rgba(SYS["purple"][1], 0.12))
    v["--data-tables-oop-key-accent"] = dl(rgba(SYS["mint"][0], 0.12), rgba(SYS["mint"][1], 0.12))
    v["--data-tables-oop-preferred-accent"] = dl(rgba(SYS["blue"][0], 0.12), rgba(SYS["blue"][1], 0.12))

    # --- brand foundation / highlights / fm legacy -> greys and semantic colours
    v["--colours-brand-foundation-twilight"] = gray(5)
    v["--colours-brand-foundation-twilight-base"] = gray(5)
    v["--colours-brand-foundation-twilight-soft"] = gray(4)
    v["--colours-brand-foundation-twilight-strong"] = gray(4)
    v["--colours-brand-foundation-twilight-16"] = wb(0.16, 0.16)
    v["--colours-brand-foundation-twilight-base-0"] = TRANSPARENT
    v["--colours-brand-foundation-twilight-strong-0"] = TRANSPARENT
    v["--colours-brand-foundation-twinight"] = gray(4)
    v["--colours-brand-foundation-twinight-base"] = gray(4)
    v["--colours-brand-foundation-twinight-strong"] = gray(3)
    v["--colours-brand-foundation-twinight-120"] = gray(3)
    v["--colours-brand-foundation-horizon"] = gray(1)
    v["--colours-brand-foundation-horizon-base"] = dl(WHITE, BLACK)
    v["--colours-brand-foundation-horizon-soft"] = gray(2)
    v["--colours-brand-foundation-horizon-base-soft"] = gray(3)
    v["--colours-brand-foundation-horizon-base-8"] = wb(0.08, 0.08)
    v["--colours-brand-foundation-horizon-base-20"] = wb(0.20, 0.20)
    v["--colours-brand-foundation-midnight"] = dl(BLACK, "#E5E5EA")
    v["--colours-brand-foundation-midnight-base"] = dl(BLACK, "#E5E5EA")
    v["--colours-brand-foundation-midnight-100"] = dl("#2A2A2A", WHITE)
    v["--colours-brand-foundation-midnight-soft"] = dl("#2A2A2A", WHITE)
    v["--colours-brand-foundation-midnight-60"] = dl("rgba(28, 28, 30, 0.6)", "rgba(255, 255, 255, 0.6)")
    v["--colours-brand-foundation-midnight-70"] = dl("rgba(28, 28, 30, 0.7)", "rgba(255, 255, 255, 0.7)")
    for n in (5, 72, 76, 80, 85):
        v[f"--colours-brand-foundation-midnight-base-{n}"] = bw(n / 100, n / 100)
    v["--colours-brand-foundation-air"] = dl("#F2F2F7", "#1D1D1F")
    v["--colours-brand-foundation-cloud"] = dl("#D1D1D6", "#48484A")
    v["--colours-brand-foundation-white"] = dl(WHITE, "#1D1D1F")
    v["--colours-brand-highlight-pink"] = dl(*SECONDARY)
    v["--colours-brand-highlight-pink-base"] = dl(*SECONDARY)
    v["--colours-brand-highlight-pink-40"] = wb(0.40, 0.40)
    for k, hue in (("orange", "orange"), ("red", "red")):
        base, light = SYS[hue][0], SYS[hue][1]
        v[f"--colours-brand-highlight-{k}"] = dl(base, light)
        v[f"--colours-brand-highlight-{k}-base"] = dl(base, light)
        v[f"--colours-brand-highlight-{k}-deep"] = dl(SYS[hue][2], SYS[hue][3])
        v[f"--colours-brand-highlight-{k}-soft"] = dl(mix(base, WHITE, 0.3), mix(light, BLACK, 0.15))
        v[f"--colours-brand-highlight-{k}-strong"] = dl(base, light)
    v["--colours-brand-highlight-red-deep-0"] = TRANSPARENT
    v["--colours-brand-highlight-red-strong-0"] = TRANSPARENT
    v["--colours-brand-tints-highlight-red-80"] = dl(SYS["red"][2], SYS["red"][3])
    # stock accent text (overall balance, notification actions): label colour, grey read as disabled
    v["--colours-brand-tints-horizon-120"] = dl(*LABEL)
    v["--colours-brand-tints-twilight-120"] = gray(1)
    for n in (8, 20, 30):
        v[f"--colours-brand-tints-horizon-alpha-{n}"] = wb(n / 100, n / 100)
    for n in (5, 65, 80, 85):
        v[f"--colours-brand-tints-midnight-{n}"] = bw(n / 100, n / 100)
    v["--colours-brand-hyper-turquoise"] = dl(SYS["teal"][0], SYS["teal"][1])
    v["--colours-brand-fm25-lilac"] = wb(0.50, 0.40)
    v["--colours-brand-fm25-midnight"] = dl(BLACK, "#E5E5EA")
    v["--colours-brand-fm25-midnight-60"] = dl("#2A2A2A", WHITE)
    v["--colours-brand-fm25twlight-light"] = gray(2)
    v["--colours-brand-fm-grey"] = dl("#F2F2F7", "#1D1D1F")
    v["--colours-brand-fm-orange"] = dl(SYS["orange"][0], SYS["orange"][1])
    v["--colours-brand-fm-yellow"] = dl(SYS["orange"][0], SYS["orange"][1])
    v["--colours-brand-fm-purple"] = gray(5)
    v["--colours-brand-fm-purple-dark"] = gray(6)
    v["--colours-brand-fm-purple-light"] = gray(4)
    v["--colours-brand-fm-ultra-violet"] = gray(2)
    v["--colours-brand-accent"] = dl(SYS["teal"][0], SYS["teal"][1])
    v["--colours-brand-accent-alpha-20"] = dl(rgba(SYS["teal"][0], 0.2), rgba(SYS["teal"][1], 0.2))

    # --- base colour families (§4.3): strong/base = system, deep = accessible, soft = pastel (dark) / accessible (light)
    for hue, (d, l, ad, al) in SYS.items():
        if hue in ("indigo", "mint", "brown"):
            continue  # no stock family
        pastel_d, pastel_l = mix(d, WHITE, 0.65), al
        darker_d, darker_l = mix(d, BLACK, 0.40), mix(l, BLACK, 0.40)
        v[f"--colours-base-{hue}-base"] = dl(d, l)
        v[f"--colours-base-{hue}-strong"] = dl(d, al)   # "strong" is mostly text -> accessible in light
        v[f"--colours-base-{hue}-deep"] = dl(ad, al)
        v[f"--colours-base-{hue}-soft"] = dl(pastel_d, pastel_l)
        v[f"--colours-base-{hue}-20"] = dl(pastel_d, pastel_l)
        v[f"--colours-base-{hue}-40"] = dl(pastel_d, pastel_l)
        v[f"--colours-base-{hue}-50"] = dl(d, l)
        v[f"--colours-base-{hue}-60"] = dl(darker_d, darker_l)
        v[f"--colours-base-{hue}-80"] = dl(darker_d, darker_l)
        for n in (4, 8, 16, 20, 24, 35, 40, 50, 65):
            v[f"--colours-base-{hue}-base-{n}"] = dl(rgba(d, n / 100), rgba(l, n / 100))
    # lime: the palette has no lime -> a yellow-green between green and yellow
    lime_d, lime_l = mix(SYS["green"][0], SYS["yellow"][0], 0.45), mix(SYS["green"][1], SYS["yellow"][1], 0.45)
    v["--colours-base-lime-base"] = dl(lime_d, lime_l)
    v["--colours-base-lime-strong"] = dl(lime_d, lime_l)
    v["--colours-base-lime-deep"] = dl(mix(lime_d, BLACK, 0.3), "#5B7A00")
    v["--colours-base-lime-soft"] = dl(mix(lime_d, WHITE, 0.65), "#5B7A00")
    v["--colours-base-lime-20"] = dl(mix(lime_d, WHITE, 0.65), "#5B7A00")
    v["--colours-base-lime-40"] = dl(mix(lime_d, WHITE, 0.65), "#5B7A00")
    v["--colours-base-lime-50"] = dl(lime_d, lime_l)
    v["--colours-base-lime-60"] = dl(mix(lime_d, BLACK, 0.4), mix(lime_l, BLACK, 0.4))
    for n in (8, 16, 35):
        v[f"--colours-base-lime-base-{n}"] = dl(rgba(lime_d, n / 100), rgba(lime_l, n / 100))
    # greys
    v["--colours-base-grey-base"] = gray(1)
    v["--colours-base-grey-strong"] = gray(2)
    v["--colours-base-grey-soft"] = dl("#D1D1D6", "#48484A")
    v["--colours-base-grey-deep"] = dl("#48484A", "#AEAEB2")
    v["--colours-base-grey-20"] = dl("#C7C7CC", "#48484A")
    v["--colours-base-grey-40"] = dl("#C7C7CC", "#48484A")
    v["--colours-base-grey-50"] = gray(1)
    v["--colours-base-grey-80"] = dl("#3A3A3C", "#D1D1D6")
    for n in (8, 35):
        v[f"--colours-base-grey-base-{n}"] = dl(rgba("#8E8E93", n / 100), rgba("#8E8E93", n / 100))
    v["--colours-base-neutral-black"] = dl(BLACK, WHITE)
    v["--colours-base-neutral-white"] = dl(WHITE, BLACK)

    # --- linear scales (attribute-style ramps): red -> orange -> yellow -> green
    # dark: a soft green stop after yellow, straight from yellow to green the upper grades were olive (#CCD636)
    anchors_d = [SYS["red"][0], SYS["orange"][0], SYS["yellow"][0], "#8FDC6E", SYS["green"][0]]
    # light theme uses the accessible variants, plain systemYellow on white is unreadable
    # a yellow-green stop in between, straight from accessible yellow to green the top grades were olive
    anchors_l = [SYS["red"][3], SYS["orange"][3], SYS["yellow"][3], "#4F8A10", SYS["green"][3]]
    r10_d, r10_l = ramp(anchors_d, 10), ramp(anchors_l, 10)
    # fills (bars) can use the plain light colours, the accessible ones turn brown as a fill
    r10_fill_l = ramp([SYS["red"][1], SYS["orange"][1], SYS["yellow"][1], SYS["green"][1]], 10)
    r20_d, r20_l = ramp(anchors_d, 20), ramp(anchors_l, 20)
    for i in range(1, 11):
        v[f"--colours-linear-scale-strong-{i}"] = dl(r10_d[i - 1], r10_l[i - 1])
        # tactical effectiveness bars read the stock neon "ondark" ramp
        v[f"--colours-data-linear-scale-strong-ondark-{i}"] = dl(r10_d[i - 1], r10_fill_l[i - 1])
        v[f"--colours-linear-scale-soft-{i}"] = dl(mix(r10_d[i - 1], BLACK, 0.55), mix(r10_l[i - 1], WHITE, 0.6))
        for a in (16, 26, 35, 80):
            v[f"--colours-linear-scale-strong-{i}-alpha-{a}"] = dl(rgba(r10_d[i - 1], a / 100), rgba(r10_l[i - 1], a / 100))
    for i in range(1, 21):
        v[f"--colours-linear-scale-{i}"] = dl(r20_d[i - 1], r20_l[i - 1])
        v[f"--colours-linear-scale-{i}-alpha-16"] = dl(rgba(r20_d[i - 1], 0.16), rgba(r20_l[i - 1], 0.16))

    # --- charts
    palette = ["blue", "green", "orange", "purple", "red", "cyan", "yellow", "pink", "indigo", "mint", "teal", "brown"]
    for i in range(1, 21):
        hue = palette[(i - 1) % len(palette)]
        v[f"--colours-chart-attribute-line-{i}"] = dl(SYS[hue][0], SYS[hue][1])
    v["--colours-chart-attribute-fill"] = dl(rgba(SYS["blue"][0], 0.25), rgba(SYS["blue"][1], 0.2))
    v["--colours-chart-ability-line"] = dl(SYS["green"][0], SYS["green"][1])
    v["--colours-chart-ability-fill"] = dl(rgba(SYS["green"][0], 0.35), rgba(SYS["green"][1], 0.3))
    v["--colours-chart-ability-recent-line"] = dl(SYS["mint"][0], SYS["mint"][1])
    v["--colours-chart-ability-recent-fill"] = dl(rgba(SYS["mint"][0], 0.35), rgba(SYS["mint"][1], 0.3))
    v["--colours-chart-fifa-ranking-line"] = dl(SYS["blue"][0], SYS["blue"][1])
    v["--colours-chart-financial-line"] = dl(SYS["green"][0], SYS["green"][1])
    v["--colours-chart-league-line"] = dl(SYS["blue"][0], SYS["blue"][1])
    v["--colours-chart-league-line-1"] = dl(SYS["blue"][0], SYS["blue"][1])
    v["--colours-chart-league-line-2"] = dl(SYS["orange"][0], SYS["orange"][1])
    v["--colours-chart-recruitment-axis"] = dl(*SEPARATOR)
    v["--colours-chart-recruitment-datapoint-fill"] = dl(SYS["blue"][0], SYS["blue"][1])
    v["--colours-chart-squad-injury-line-1"] = dl(SYS["red"][0], SYS["red"][1])
    v["--colours-chart-squad-injury-line-2"] = dl(SYS["orange"][0], SYS["orange"][1])
    v["--colours-chart-squad-injury-fill-1"] = dl(rgba(SYS["red"][0], 0.35), rgba(SYS["red"][1], 0.3))
    v["--colours-chart-squad-injury-fill-2"] = dl(rgba(SYS["orange"][0], 0.35), rgba(SYS["orange"][1], 0.3))
    v["--colours-chart-wage-expenditure-line"] = dl(SYS["green"][0], SYS["green"][1])
    v["--colours-chart-wage-expenditure-line-1"] = dl(SYS["green"][0], SYS["green"][1])
    v["--colours-chart-wage-expenditure-line-2"] = dl(SYS["purple"][0], SYS["purple"][1])

    # --- badges (facility ratings etc.): tinted capsules, the text keeps the light hue
    for hue in ["blue", "cyan", "green", "orange", "pink", "purple", "red", "teal", "yellow"]:
        v[f"--theme-color-{hue}-soft-surface"] = dl(rgba(SYS[hue][0], 0.16), rgba(SYS[hue][1], 0.14))
    v["--theme-color-lime-soft-surface"] = dl(rgba(SYS["green"][0], 0.16), rgba(SYS["green"][1], 0.14))
    v["--theme-color-grey-soft-surface"] = wb(0.10, 0.06)

    # average rating capsule: no outline; "no rating" is a faint fill, not a grey blob
    v["--data-average-rating-border-default"] = dl("rgba(255, 255, 255, 0)", "rgba(0, 0, 0, 0)")
    v["--data-average-rating-surface-not-available"] = dl("rgba(0, 0, 0, 0)", "rgba(0, 0, 0, 0)")
    # no rating yet (did not play): a faint slot with a grey dash, so the cell reads as empty on purpose. a
    # darker capsule made a column of grey blobs at the start of a season, nothing at all looked broken
    v["--tahoe-rating-null"] = dl("rgba(255, 255, 255, 0.07)", "rgba(0, 0, 0, 0.05)")
    # level rings (reputation and other 5-step gauges): a magnitude, not good or bad, so graphite steps on a
    # faint track like signal bars; the stock pie was lime on white and its empty steps vanished in light
    v["--tahoe-level-fill"] = wb(0.82, 0.68)
    v["--tahoe-level-track"] = wb(0.16, 0.10)
    # the scale itself: soft red for poor, grey for average, one green getting stronger (no lime/teal mix)
    v["--data-average-rating-surface-0-6"] = dl(rgba(SYS["red"][0], 0.30), rgba(SYS["red"][1], 0.22))
    v["--data-average-rating-surface-6-7"] = wb(0.14, 0.08)
    v["--data-average-rating-surface-7-8"] = dl(rgba(SYS["green"][0], 0.22), rgba(SYS["green"][1], 0.18))
    v["--data-average-rating-surface-8-9"] = dl(rgba(SYS["green"][0], 0.38), rgba(SYS["green"][1], 0.30))
    v["--data-average-rating-surface-9-10"] = dl(rgba(SYS["green"][0], 0.56), rgba(SYS["green"][1], 0.44))
    # form bars (last five matches, squad and profile): the game paints them with the capsule surfaces above,
    # which are see-through on purpose (the capsule carries coloured text) and made 7 px bars look faded. the
    # bars carry no text, so they get the full colour: red, a visible grey, green stepping up to solid
    v["--tahoe-form-0-6"] = dl(SYS["red"][0], SYS["red"][1])
    v["--tahoe-form-6-7"] = wb(0.42, 0.30)
    v["--tahoe-form-7-8"] = dl(rgba(SYS["green"][0], 0.62), rgba(SYS["green"][1], 0.62))
    v["--tahoe-form-8-9"] = dl(rgba(SYS["green"][0], 0.82), rgba(SYS["green"][1], 0.82))
    v["--tahoe-form-9-10"] = dl(SYS["green"][0], SYS["green"][1])
    v["--tahoe-form-none"] = wb(0.18, 0.12)
    # dim behind a sheet (the match dialog): the screen steps back like a window behind a sheet; the
    # general --tahoe-scrim is lighter, made for small pop-ups
    v["--tahoe-sheet-scrim"] = dl("rgba(0, 0, 0, 0.5)", "rgba(0, 0, 0, 0.22)")
    # the sheet itself is solid: the 96 % modal surface let the scores page behind show through the text
    v["--tahoe-sheet-surface"] = dl("#323232", "#FFFFFF")

    # --- training calendar: calendar style events (flat tint of the category colour + soft edge), no gradients
    for cat, hue in {"physical-and-recovery": "red", "footballing-development": "pink", "tactical-understanding": "green",
                     "match-preparation": "blue", "extra-curricular": "orange"}.items():
        fill = dl(rgba(SYS[hue][0], 0.18), rgba(SYS[hue][1], 0.16))
        v[f"--colours-calendar-training-{cat}-start"] = fill
        v[f"--colours-calendar-training-{cat}-end"] = fill
        v[f"--colours-calendar-training-{cat}-border"] = dl(rgba(SYS[hue][0], 0.35), rgba(SYS[hue][1], 0.35))
        v[f"--tahoe-cal-{cat}-bar"] = dl(SYS[hue][0], SYS[hue][1])
    v["--colours-calendar-training-rest-border"] = wb(0.10, 0.10)
    v["--colours-calendar-training-travel-border"] = wb(0.10, 0.10)

    # position groups keep their meaning (gk, defence, dm, midfield, am, attack). the labels on them are the
    # label colour, so the pills are tags: a soft opaque tint of the system colour (dark: a deep tint),
    # hover a step stronger. the solid dark fills with black text read as a mess
    for grp, hue in {"defender": "teal", "defensive-midfield": "green", "midfield": "blue",
                     "attacking-midfield": "purple", "striker": "pink"}.items():
        # dark: its own muted tint of the hue on the graphite group (a straight darkening read as heavy blocks)
        v[f"--colours-tactics-{grp}-foreground"] = dl(mix(SYS[hue][0], "#2B2B2B", 0.76), mix(SYS[hue][1], WHITE, 0.74))
        v[f"--colours-tactics-{grp}-background"] = dl(mix(SYS[hue][0], "#2B2B2B", 0.66), mix(SYS[hue][1], WHITE, 0.62))
    v["--colours-tactics-goalkeeper-foreground"] = dl("#3A3A3C", "#E5E5EA")
    v["--colours-tactics-goalkeeper-background"] = dl("#48484A", "#D8D8DC")

    # --- tactics chrome (teal panel shades -> greys)
    for n, (d, l) in {"00": ("#48484A", "#AEAEB2"), "20": ("#3A3A3C", "#C7C7CC"), "40": ("#2C2C2E", "#D1D1D6"),
                      "50": ("#262626", "#E5E5EA"), "60": ("#1E1E1E", "#F2F2F7"), "80": ("#161616", "#FFFFFF")}.items():
        v[f"--colours-tactics-base-{n}"] = dl(d, l)

    # --- typography (§4.5): family tokens; per-class weights live in 10-typography.uss
    # a desktop type scale instead of the stock one (body 13, subheadline 11, headline 13, title3 15, title2 17,
    # title1 22, large title 26); the game panel is scaled ~1.14 so the stock 14 px read as 16 on screen
    for name, px in {"body-md": 13, "body-sm": 11, "body-xs": 10, "label-regular": 13, "label-small": 11,
                     "heading-sm": 13, "heading-md": 15, "heading-lg": 17, "heading-xl": 22, "heading-xxl": 26,
                     "thematic-xs": 12, "thematic-sm": 13, "thematic-md": 15, "thematic-lg": 20, "thematic-xl": 22,
                     "condensed-xs": 11, "condensed-sm": 12, "condensed-md": 13, "messages-rg": 13}.items():
        # through the stock size vars, so the in-game text scaling can still reach them
        stock = {6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 18, 19, 20, 22, 24, 26, 30, 32, 36, 40}
        v[f"--{name}-size"] = f"var(--typography-size-{px})" if px in stock else f"{px}px"

    # every font file is loaded once here; the game makes a new font asset for each url(), so modules use var()
    v["--tahoe-font-text-regular"] = 'url("fonts/text-regular.ttf")'
    v["--tahoe-font-text-medium"] = 'url("fonts/text-medium.ttf")'
    v["--tahoe-font-text-semibold"] = 'url("fonts/text-semibold.ttf")'
    v["--tahoe-font-text-bold"] = 'url("fonts/text-bold.ttf")'
    v["--tahoe-font-text-italic"] = 'url("fonts/text-italic.ttf")'
    v["--tahoe-font-display-regular"] = 'url("fonts/display-regular.ttf")'
    v["--tahoe-font-display-semibold"] = 'url("fonts/display-semibold.ttf")'
    v["--tahoe-font-display-bold"] = 'url("fonts/display-bold.ttf")'
    v["--tahoe-font-compact-regular"] = 'url("fonts/compact-regular.ttf")'
    v["--tahoe-font-compact-semibold"] = 'url("fonts/compact-semibold.ttf")'
    v["--tahoe-font-compact-display-semibold"] = 'url("fonts/compact-display-semibold.ttf")'
    v["--tahoe-font-compact-display-bold"] = 'url("fonts/compact-display-bold.ttf")'
    v["--typography-family-primary"] = "var(--tahoe-font-text-regular)"
    v["--typography-family-thematic"] = "var(--tahoe-font-display-semibold)"
    v["--typography-family-condensed"] = "var(--tahoe-font-compact-regular)"
    # "bold" on a single weight file is unity's fake bold. weight stays normal, 11-real-bold.uss (make_bold.py)
    # gives those rules the real semibold file. the var matters: sheets attached deeper in the tree beat ours
    v["--typography-weight-bold"] = "normal"

    # --- shape (§4.6)
    v["--border-radius-radius-4"] = "6px"
    v["--global-radius-small"] = "6px"
    v["--numbers-border-radius-small"] = "6px"
    v["--numbers-border-radius-large"] = "12px"
    v["--numbers-border-radius-extra-large"] = "16px"

    # --- motion
    v["--global-transition-buttons"] = "0.15s"
    v["--global-transition-short"] = "0.1s"
    v["--global-transition-medium"] = "0.2s"
    v["--global-transition-long"] = "0.3s"
    v["--global-transition-animation-buttons"] = "ease-out"
    return v


def main() -> None:
    known = fm27.known_variables()
    variables = build_variables()
    kept = {k: variables[k] for k in sorted(variables) if k.startswith("--tahoe-") or k in known}
    dropped = sorted(set(variables) - set(kept))
    tokens = {
        "version": 1,
        "variables": kept,
        "alpha_families": {
            "--colours-alpha-light-": {"dark": {"rgb": [255, 255, 255], "scale": 1.0},
                                       "light": {"rgb": [0, 0, 0], "scale": 0.6}},
            "--colours-alpha-dark-": {"dark": {"rgb": [0, 0, 0], "scale": 1.0},
                                      "light": {"rgb": [255, 255, 255], "scale": 1.0}},
        },
    }
    OUT.write_text(json.dumps(tokens, indent=2) + "\n")
    ACCENT_MODULE.write_text(accent_module())
    print(f"{len(kept)} variables written to {OUT}; {len(dropped)} names not in stock vocabulary dropped")
    if dropped:
        print("  dropped:", ", ".join(dropped[:40]), "…" if len(dropped) > 40 else "")


if __name__ == "__main__":
    main()
