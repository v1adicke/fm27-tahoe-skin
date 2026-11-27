# light theme team instruction pictures (tactics > team instructions, in and out of possession).
# the stock ones are white line art with neon accents for dark tiles; on white they fall apart. every
# stock variant gets its own flat 2d diagram here: graphite lines on transparent, one meaning colour
# (green = encouraged / chosen, red = discouraged, amber = a little less), same stroke everywhere.
# output: skin/images/instructions/*.png and skin/modules/94-light-instructions.uss (light only)
import re
import sys
from pathlib import Path

# run with python -I too (no script folder on sys.path), so the helper is found by path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import fm27  # noqa: E402
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent.parent
STOCK = fm27.uss_dump() / "FMImages_2x.uss"
IMG = ROOT / "skin/images/instructions"
OUT = ROOT / "skin/modules/94-light-instructions.uss"

W, H = 124, 72          # logical box, the same as the stock tile icon
S = 12                  # internal pixels per unit (4x the 3x output)
OUT_SCALE = 3

INK = (58, 58, 60, 255)
SOFT = (58, 58, 60, 120)        # pitch markings
MUTED = (174, 174, 178, 255)
ACC = (40, 160, 72, 255)
NEG = (214, 48, 40, 255)
AMB = (214, 124, 0, 255)
LW = 2.0                        # main stroke
PW = 1.3                        # pitch outline


def rgba(c, a):
    return (c[0], c[1], c[2], a)


class Pic:
    def __init__(self):
        self.im = Image.new("RGBA", (W * S, H * S), (0, 0, 0, 0))
        self.d = ImageDraw.Draw(self.im)

    def p(self, x, y):
        return (x * S, y * S)

    # --- primitives
    def line(self, pts, c=INK, w=LW):
        q = [self.p(*t) for t in pts]
        self.d.line(q, fill=c, width=max(1, round(w * S)), joint="curve")
        r = w * S / 2
        for x, y in (q[0], q[-1]):
            self.d.ellipse((x - r, y - r, x + r, y + r), fill=c)

    def rect(self, x0, y0, x1, y1, c=INK, w=PW, fill=None, r=0):
        box = (x0 * S, y0 * S, x1 * S, y1 * S)
        if r:
            self.d.rounded_rectangle(box, radius=r * S, fill=fill, outline=c, width=round(w * S) if c else 0)
        else:
            self.d.rectangle(box, fill=fill, outline=c, width=round(w * S) if c else 0)

    def zone(self, x0, y0, x1, y1, c=ACC, a=60):
        self.d.rectangle((x0 * S, y0 * S, x1 * S, y1 * S), fill=rgba(c, a))

    def poly(self, pts, fill):
        self.d.polygon([self.p(*t) for t in pts], fill=fill)

    def dot(self, x, y, r=3, c=INK):
        self.d.ellipse(((x - r) * S, (y - r) * S, (x + r) * S, (y + r) * S), fill=c)

    def ring(self, x, y, r, c=INK, w=LW):
        self.d.ellipse(((x - r) * S, (y - r) * S, (x + r) * S, (y + r) * S), outline=c, width=round(w * S))

    def arc(self, x, y, r, a0, a1, c=INK, w=LW):
        self.d.arc(((x - r) * S, (y - r) * S, (x + r) * S, (y + r) * S), a0, a1, fill=c, width=round(w * S))

    def head(self, tip, frm, c=INK, size=5.0):
        import math
        dx, dy = tip[0] - frm[0], tip[1] - frm[1]
        n = math.hypot(dx, dy) or 1
        ux, uy = dx / n, dy / n
        bx, by = tip[0] - ux * size, tip[1] - uy * size
        px, py = -uy * size * 0.55, ux * size * 0.55
        self.poly([tip, (bx + px, by + py), (bx - px, by - py)], c)
        return (bx + ux * 0.5, by + uy * 0.5)

    def arrow(self, a, b, c=INK, w=LW, size=5.0):
        base = self.head(b, a, c, size)
        self.line([a, base], c, w)

    def bez(self, a, ctl, b, n=40):
        return [((1 - t) ** 2 * a[0] + 2 * (1 - t) * t * ctl[0] + t * t * b[0],
                 (1 - t) ** 2 * a[1] + 2 * (1 - t) * t * ctl[1] + t * t * b[1]) for t in (i / n for i in range(n + 1))]

    def curve(self, a, ctl, b, c=INK, w=LW, size=5.0, dashed=False):
        pts = self.bez(a, ctl, b)
        # stop the stroke where the head starts
        import math
        L, cut = 0.0, len(pts) - 1
        for i in range(len(pts) - 1, 0, -1):
            L += math.dist(pts[i], pts[i - 1])
            if L >= size * 0.8:
                cut = i
                break
        body = pts[:cut + 1]
        if dashed:
            self.dashes(body, c, w)
        else:
            self.line(body, c, w)
        self.head(pts[-1], pts[max(0, cut - 2)], c, size)

    def dashes(self, pts, c=INK, w=LW, on=3.2, off=2.4):
        import math
        acc, seg, drawing = 0.0, [pts[0]], True
        for i in range(1, len(pts)):
            a, b = pts[i - 1], pts[i]
            d = math.dist(a, b)
            t = 0.0
            while t < d:
                left = (on if drawing else off) - acc
                step = min(left, d - t)
                t += step
                acc += step
                q = (a[0] + (b[0] - a[0]) * t / d, a[1] + (b[1] - a[1]) * t / d)
                if drawing:
                    seg.append(q)
                if acc >= (on if drawing else off) - 1e-6:
                    if drawing and len(seg) > 1:
                        self.line(seg, c, w)
                    drawing = not drawing
                    acc = 0.0
                    seg = [q]

    def chevron(self, x, y, size=6, up=True, c=INK, w=LW):
        s = 1 if up else -1
        self.line([(x - size, y + s * size * 0.55), (x, y - s * size * 0.55), (x + size, y + s * size * 0.55)], c, w)

    def chevron_h(self, x, y, size=6, right=True, c=INK, w=LW):
        s = 1 if right else -1
        self.line([(x - s * size * 0.55, y - size), (x + s * size * 0.55, y), (x - s * size * 0.55, y + size)], c, w)

    def cross(self, x, y, r=2.6, c=INK, w=1.6):
        self.line([(x - r, y - r), (x + r, y + r)], c, w)
        self.line([(x - r, y + r), (x + r, y - r)], c, w)

    def tick(self, x, y, r=3.2, c=ACC, w=LW):
        self.line([(x - r, y), (x - r * 0.3, y + r * 0.7), (x + r, y - r * 0.8)], c, w)

    def ball(self, x, y, r=3.4, c=INK):
        # a football: outline, a centre pentagon and the five seams out to the edge
        import math
        self.ring(x, y, r, c, max(1.0, r * 0.16))
        k = r * 0.36
        pts = [(x + k * math.cos(math.radians(-90 + i * 72)), y + k * math.sin(math.radians(-90 + i * 72))) for i in range(5)]
        self.poly(pts, c)
        if r >= 5:
            for a, b in zip(pts, [(x + r * math.cos(math.radians(-90 + i * 72)), y + r * math.sin(math.radians(-90 + i * 72))) for i in range(5)]):
                self.line([a, b], c, max(0.8, r * 0.1))

    def sparkle(self, x, y, r=3.2, c=MUTED):
        k = r * 0.28
        self.poly([(x, y - r), (x + k, y - k), (x + r, y), (x + k, y + k), (x, y + r), (x - k, y + k), (x - r, y), (x - k, y - k)], c)

    # --- pitches
    def pitch_land(self, x0=14, y0=8, x1=110, y1=64, c=INK):
        mx, my = (x0 + x1) / 2, (y0 + y1) / 2
        h = y1 - y0
        self.rect(x0, y0, x1, y1, c, PW)
        self.line([(mx, y0), (mx, y1)], SOFT, 1.0)
        self.ring(mx, my, h * 0.17, SOFT, 1.0)
        for side in (0, 1):
            bx = x0 if side == 0 else x1
            dirn = 1 if side == 0 else -1
            bw, bh = (x1 - x0) * 0.13, h * 0.56
            pts = [(bx, my - bh / 2), (bx + dirn * bw, my - bh / 2), (bx + dirn * bw, my + bh / 2), (bx, my + bh / 2)]
            self.line(pts, SOFT, 1.0)

    def pitch_port(self, x0=34, y0=4, x1=90, y1=68, c=INK, half_line=True):
        mx, my = (x0 + x1) / 2, (y0 + y1) / 2
        w = x1 - x0
        self.rect(x0, y0, x1, y1, c, PW)
        if half_line:
            self.line([(x0, my), (x1, my)], SOFT, 1.0)
            self.ring(mx, my, w * 0.17, SOFT, 1.0)
        for side in (0, 1):
            by = y0 if side == 0 else y1
            dirn = 1 if side == 0 else -1
            bw, bh = w * 0.5, (y1 - y0) * 0.13
            self.line([(mx - bw / 2, by), (mx - bw / 2, by + dirn * bh), (mx + bw / 2, by + dirn * bh), (mx + bw / 2, by)], SOFT, 1.0)

    def box_top(self, cx=62, top=6, w=70, h=34, c=INK):
        # final third seen from the halfway line: goal line on top, penalty box, six yard box, arc
        self.line([(cx - w / 2 - 12, top), (cx + w / 2 + 12, top)], c, PW)
        self.line([(cx - w / 2, top), (cx - w / 2, top + h), (cx + w / 2, top + h), (cx + w / 2, top)], c, PW)
        self.line([(cx - w * 0.2, top), (cx - w * 0.2, top + h * 0.38), (cx + w * 0.2, top + h * 0.38), (cx + w * 0.2, top)], c, PW)
        self.arc(cx, top + h, w * 0.16, 0, 180, c, PW)
        self.rect(cx - 6, top - 3.4, cx + 6, top, None, fill=MUTED)

    def box_bottom(self, cx=62, bottom=66, w=70, h=26, c=INK):
        self.line([(cx - w / 2 - 12, bottom), (cx + w / 2 + 12, bottom)], c, PW)
        self.line([(cx - w / 2, bottom), (cx - w / 2, bottom - h), (cx + w / 2, bottom - h), (cx + w / 2, bottom)], c, PW)
        self.line([(cx - w * 0.2, bottom), (cx - w * 0.2, bottom - h * 0.4), (cx + w * 0.2, bottom - h * 0.4), (cx + w * 0.2, bottom)], c, PW)

    def save(self, name):
        out = self.im.resize((W * OUT_SCALE, H * OUT_SCALE), Image.LANCZOS)
        out.save(IMG / f"{name}.png", optimize=True)


# ---------------------------------------------------------------- families

def directness(v):
    p = Pic()
    order = ["Much-shorter", "Shorter", "standard--null-", "more-direct", "much-more-direct"]
    pick = order.index(v)
    for i in range(5):
        y = 62 - i * 12
        x1 = 44 + i * 13
        c = ACC if i == pick else MUTED
        p.arrow((22, y), (x1, y), c, 2.2, 5)
        p.ball(x1 + 6, y, 3.0, c if i == pick else MUTED)
    p.save("directness-" + v)


def cross_zone(p, kind):
    cx, top, w, h = 64, 8, 64, 34
    six_l, six_r = cx - w * 0.2, cx + w * 0.2
    if kind == "near-post":
        p.zone(six_l, top, cx - 4, top + h * 0.62)
    elif kind == "far-post":
        p.zone(cx + 4, top, six_r, top + h * 0.62)
    elif kind == "centre":
        p.zone(cx - 6, top, cx + 6, top + h * 0.75)
    elif kind == "target-forward":
        p.zone(six_l, top + h * 0.38, six_r, top + h)
    elif kind == "pull-back":
        p.zone(six_l, top + h * 0.45, six_r, top + h + 8)
    elif kind in ("standard", "mixed"):
        p.zone(six_l, top, six_r, top + h, MUTED, 90)
    p.box_top(cx, top, w, h)
    p.dot(cx, top + h * 0.66, 1.0, INK)
    p.curve((14, 50), (14, 26), (28, 20), INK, LW, 4.5)


def cross_strat(v):
    p = Pic()
    cross_zone(p, v)
    p.save("cross-strat-" + v)


def cross_location(v):
    p = Pic()
    cross_zone(p, v)
    p.save("cross-location-" + v)


def attacking_transition(v):
    p = Pic()
    if v == "hold-shape":
        p.ring(62, 40, 18, rgba(NEG, 90), 1.6)
        p.ring(62, 40, 11, NEG, LW)
        p.dot(62, 40, 4.5)
    elif v == "press":
        p.dot(62, 52, 4.5)
        p.arrow((62, 45), (62, 14), ACC, 2.4, 6)
        p.arrow((57, 47), (36, 28), ACC, 2.4, 6)
        p.arrow((67, 47), (88, 28), ACC, 2.4, 6)
    else:
        p.dot(62, 36, 4.5)
        for a, b in (((55, 36), (30, 36)), ((69, 36), (94, 36)), ((62, 29), (62, 10)), ((62, 43), (62, 62))):
            p.arrow(a, b, INK, LW, 5)
    p.save("attacking-transition-" + v)


def creative_freedom(v):
    p = Pic()
    if v == "more-disciplined":
        p.ring(62, 36, 15, NEG, LW)
    elif v == "more-expressive":
        import math
        for i in range(16):
            a0 = i * 22.5
            if i % 2 == 0:
                p.arc(62, 36, 15, a0, a0 + 13, ACC, LW)
        for x, y, r in ((40, 20, 4.2), (86, 52, 4.2), (90, 24, 3)):
            p.sparkle(x, y, r, ACC)
    else:
        p.ring(62, 36, 15, INK, LW)
        for x, y, r in ((40, 22, 3.4), (86, 50, 3.4)):
            p.sparkle(x, y, r, MUTED)
    p.ball(62, 36, 9, INK)
    p.save("creative-freedom-" + v)


def set_pieces(v):
    p = Pic()
    p.line([(30, 64), (30, 12)], INK, LW)
    p.poly([(31, 12), (48, 16), (31, 21)], INK)
    p.ball(38, 56, 3.6)
    if v == "keep-ball-in-play":
        p.curve((44, 56), (80, 54), (88, 24), INK, LW, 5)
        p.cross(90, 36, 3.4, NEG, LW)
    else:
        p.curve((44, 56), (82, 56), (88, 22), ACC, LW, 5)
        p.tick(94, 38, 3.6, ACC)
    p.save("set-pieces-" + v)


def time_wasting(v):
    p = Pic()
    cx, cy, r = 62, 40, 23
    p.rect(57, 7, 67, 11, None, fill=INK)
    p.line([(62, 11), (62, 17)], INK, LW)
    p.line([(80, 20), (84, 16)], INK, LW)
    amount = {"never": 0, "sometimes": 0.35, "frequently": 0.8}[v]
    if amount:
        p.d.pieslice(((cx - r + 3) * S, (cy - r + 3) * S, (cx + r - 3) * S, (cy + r - 3) * S),
                     -90, -90 + 360 * amount, fill=rgba(NEG if v == "frequently" else AMB, 150))
    p.ring(cx, cy, r, INK, LW)
    p.line([(cx, cy), (cx, cy - r + 6)], INK, LW)
    p.dot(cx, cy, 2.2)
    p.save("time-wasting-" + v)


def team_width(v):
    p = Pic()
    p.box_top(62, 6, 44, 18)
    p.line([(16, 6), (16, 66)], INK, PW)
    p.line([(108, 6), (108, 66)], INK, PW)
    y = 50
    if v == "standard":
        p.arrow((50, y), (34, y), INK, LW, 5); p.arrow((74, y), (90, y), INK, LW, 5)
    elif v == "more-direct":       # wider (the stock name says direct)
        p.arrow((50, y), (26, y), ACC, LW, 5); p.arrow((74, y), (98, y), ACC, LW, 5)
    elif v == "much-more-direct":
        p.arrow((50, y), (20, y), ACC, LW, 5); p.arrow((74, y), (104, y), ACC, LW, 5)
    elif v == "more-narrow":
        p.arrow((30, y), (52, y), ACC, LW, 5); p.arrow((94, y), (72, y), ACC, LW, 5)
    elif v == "much-more-narrow":
        p.arrow((40, y), (56, y), ACC, LW, 5); p.arrow((84, y), (68, y), ACC, LW, 5)
    p.save("team-width-" + v)


def tempo(v):
    p = Pic()
    cx, cy, r = 62, 62, 46
    amount = {"much-lower": 0.1, "lower": 0.28, "standard": 0.5, "higher": 0.74, "much-higher": 1.0}[v]
    p.arc(cx, cy, r, 180, 360, rgba(MUTED, 160), 5)
    p.arc(cx, cy, r, 180, 180 + 180 * amount, INK, 5)
    # bolt
    p.poly([(64, 34), (55, 50), (62, 50), (59, 62), (69, 45), (62, 45), (66, 34)], INK)
    p.save("tempo-" + v)


def gk_distribute(v):
    p = Pic()
    x0, y0, x1, y1 = 14, 8, 110, 64
    my = (y0 + y1) / 2
    gk = (20, my)
    L = x1 - x0
    if v == "distrubute-to-centrebacks":
        p.zone(x0 + 4, my - 12, x0 + L * 0.28, my + 12)
    elif v == "distrubute-to-fullbacks":
        p.zone(x0 + 4, y0, x0 + L * 0.3, y0 + 13); p.zone(x0 + 4, y1 - 13, x0 + L * 0.3, y1)
    elif v == "distrubute-to-flanks":
        p.zone(x0 + L * 0.32, y0, x0 + L * 0.68, y0 + 13); p.zone(x0 + L * 0.32, y1 - 13, x0 + L * 0.68, y1)
    elif v == "distrubute-to-playmaker":
        p.zone(x0 + L * 0.36, my - 13, x0 + L * 0.64, my + 13)
    elif v in ("distrbute-over-opposition-defence", "distrubute-to-target-forward"):
        p.zone(x0 + L * 0.8, y0, x1, y1) if v.startswith("distrbute") else p.zone(x0 + L * 0.78, my - 13, x1, my + 13)
    p.pitch_land(x0, y0, x1, y1)
    p.dot(*gk, 3)
    if v == "balanced":
        for ty in (my - 18, my, my + 18):
            p.arrow((24, my), (46, ty), INK, LW, 4.5)
    elif v in ("distrbute-over-opposition-defence", "distrubute-to-target-forward"):
        p.curve((25, my), (60, my - 22), (x0 + L * 0.84, my), INK, LW, 5)
    else:
        tx = {"distrubute-to-centrebacks": (x0 + L * 0.2, my), "distrubute-to-fullbacks": (x0 + L * 0.2, y0 + 8),
              "distrubute-to-flanks": (x0 + L * 0.5, y0 + 7), "distrubute-to-playmaker": (x0 + L * 0.5, my)}[v]
        p.arrow((25, my), tx, INK, LW, 4.5)
        if v in ("distrubute-to-fullbacks", "distrubute-to-flanks"):
            p.arrow((25, my), (tx[0], y1 - (tx[1] - y0)), INK, LW, 4.5)
    p.save("gk-distribute-" + v)


def gk_speed(v):
    p = Pic()
    p.box_bottom(62, 66, 54, 14)
    p.dot(62, 60, 3.2)
    p.arrow((62, 54), (62, 10), INK, 2.4, 6)
    for x in (34, 90):
        for i in range(3):
            y = 26 + i * 10
            if v == "distrbute-quickly":
                c = ACC
            elif v == "slow-pace-down":
                c = AMB if i == 2 else MUTED
            else:
                c = MUTED
            p.chevron(x, y, 7, True, c, 2.2)
    p.save("gk-speed-" + v)


def goal_kicks(v):
    p = Pic()
    p.rect(14, 6, 110, 66, INK, PW)
    p.arc(62, 6, 10, 0, 180, SOFT, 1.0)
    p.line([(46, 66), (46, 58), (78, 58), (78, 66)], INK, PW)
    p.dot(62, 62, 3.2)
    if v == "long":
        p.arrow((62, 56), (62, 12), ACC, 2.4, 6)
    elif v == "short":
        for t in ((44, 40), (62, 36), (80, 40)):
            p.arrow((62, 56), t, ACC, 2.2, 5)
    else:
        p.arrow((62, 56), (62, 14), INK, 2.2, 5.5)
        p.arrow((58, 56), (42, 42), INK, 2.2, 5)
        p.arrow((66, 56), (82, 42), INK, 2.2, 5)
    p.save("goal-kicks-" + v)


def build_up(v):
    p = Pic()
    top, left, bot, right = (62, 12), (40, 36), (62, 62), (84, 36)
    for o in ((54, 36), (98, 36), (26, 36)):
        p.cross(*o, 2.4, MUTED, 1.6)
    inner_c = ACC if v == "Play-through-press" else MUTED
    outer_c = ACC if v == "Bypass-press" else MUTED
    if v == "standard":
        inner_c = outer_c = INK
    p.arrow((60, 58), (43, 40), inner_c, LW, 4.5)
    p.arrow((44, 32), (58, 15), inner_c, LW, 4.5)
    p.curve((67, 60), (100, 38), (67, 14), outer_c, LW, 4.5)
    for d in (top, left, bot):
        p.dot(*d, 3.6)
    p.save("build-up-" + v)


def patience(v):
    p = Pic()
    p.line([(10, 10), (114, 10)], INK, PW)
    box_c = ACC if v != "standard" else MUTED
    p.zone(42, 10, 82, 20, box_c, 70)
    p.line([(42, 10), (42, 20), (82, 20), (82, 10)], INK, PW)
    wing = ACC if v == "hit-early-crosses" else MUTED
    mid = ACC if v == "work-ball-intothe-box" else MUTED
    if v == "standard":
        wing = mid = INK
    p.curve((16, 50), (14, 14), (38, 16), wing, LW, 4.5)
    p.curve((108, 50), (110, 14), (86, 16), wing, LW, 4.5)
    for x in (48, 62, 76):
        p.arrow((x + (x - 62) * 0.2, 58), (x, 26), mid, LW, 4.5)
    p.save("patience-" + v)


def shots_distance(v):
    p = Pic()
    p.box_top(62, 6, 56, 26)
    p.dot(62, 64, 2.8)
    c = {"discourage": NEG, "encourage": ACC, "standard": INK}[v]
    p.arrow((62, 59), (62, 12), c, 2.4, 6)
    if v == "discourage":
        p.cross(74, 44, 3.4, NEG, LW)
    elif v == "encourage":
        p.tick(76, 44, 3.6, ACC)
    p.save("shots-distance-" + v)


def dribbling(v):
    p = Pic()
    c = {"discourage": NEG, "encourage": ACC, "standard": INK}[v]
    for x, y in ((34, 22), (58, 46), (70, 18), (90, 52)):
        p.cross(x, y, 2.6, MUTED, 1.6)
    p.dot(18, 54, 3.6)
    pts = [(24, 50), (46, 30), (62, 42), (78, 26), (98, 16)]
    p.dashes(pts[:-1] + [(94, 19)], c, LW)
    p.head((100, 14), (78, 26), c, 6)
    if v == "discourage":
        p.cross(104, 50, 3.4, NEG, LW)
    elif v == "encourage":
        p.tick(104, 52, 3.8, ACC)
    p.save("dribbling-" + v)


def passing_reception(v):
    p = Pic()
    space = ACC if v == "pass-into-space" else (INK if v == "standard" else MUTED)
    feet = ACC if v == "pass-to-feet" else (INK if v == "standard" else MUTED)
    p.dot(18, 58, 2.6)
    p.rect(88, 10, 104, 26, None, fill=rgba(space, 70))
    p.rect(88, 10, 104, 26, space, 1.4)
    p.curve((22, 54), (40, 16), (84, 18), space, LW, 5)
    p.arrow((23, 58), (90, 58), feet, LW, 5)
    p.dot(97, 58, 3.6)
    p.save("passing-reception-" + v)


def progress_through(v):
    p = Pic()
    x0, y0, x1, y1 = 14, 8, 110, 64
    my = (y0 + y1) / 2
    lanes = {"left-flank": [y0 + 8], "right-flank": [y1 - 8], "both-flanks": [y0 + 8, y1 - 8],
             "central": [my], "balanced": [y0 + 9, my, y1 - 9]}[v]
    if v != "balanced":
        for y in lanes:
            p.zone(x0, y - 7, x1, y + 7)
    p.pitch_land(x0, y0, x1, y1)
    for y in lanes:
        p.arrow((28, y), (96, y), ACC if v != "balanced" else INK, LW, 5)
    p.save("progress-through-" + v)


def supporting_runs(v):
    # a winger on each flank; an overlap goes round the outside of him, an underlap inside
    p = Pic()
    x0, y0, x1, y1 = 14, 8, 110, 64
    my = (y0 + y1) / 2
    p.pitch_land(x0, y0, x1, y1)
    wing = {"top": y0 + 12, "bot": y1 - 12}
    for side in ("top", "bot"):
        p.dot(72, wing[side], 3.2, INK)

    def run(side, kind, c):
        s = -1 if side == "top" else 1
        start = (34, my + s * 10)
        if kind == "overlap":
            p.curve(start, (60, wing[side] + s * 9), (100, wing[side] + s * 4), c, LW, 5, dashed=True)
        else:
            p.curve(start, (66, wing[side] - s * 16), (100, wing[side] - s * 8), c, LW, 5, dashed=True)

    if v == "standard":
        for side in ("top", "bot"):
            run(side, "overlap", MUTED)
    else:
        kind, side = v.split("-", 1)
        for sd in {"left": ["top"], "right": ["bot"], "both-flanks": ["top", "bot"]}[side]:
            run(sd, kind, ACC)
    p.save("supporting-runs-" + v)


def crossing_engagement(v):
    p = Pic()
    p.box_bottom(62, 66, 60, 18)
    c = {"invite-crosses": ACC, "stop-crosses": NEG, "standard": INK}[v]
    p.dot(46, 26, 3.2); p.dot(78, 26, 3.2)
    for s in (-1, 1):
        x = 62 + s * 46
        p.curve((x, 14), (x, 50), (62 + s * 18, 54), c, LW, 5)
        if v == "invite-crosses":
            p.tick(x - s * 2, 30, 3.2, ACC)
        elif v == "stop-crosses":
            p.cross(x - s * 1, 30, 3.0, NEG, LW)
    p.save("crossing-engagement-" + v)


def def_line(v):
    p = Pic()
    x0, y0, x1, y1 = 34, 4, 90, 68
    ys = {"much-higher": 14, "higher": 24, "standard": 34, "lower": 46, "much-lower": 56}
    y = ys[v]
    c = INK if v == "standard" else ACC
    p.zone(x0, y, x1, y1, c, 40)
    p.pitch_port(x0, y0, x1, y1)
    p.line([(x0 + 4, y), (x1 - 4, y)], c, 1.4)
    for i in range(4):
        p.dot(x0 + 9 + i * 12.7, y, 3.2, c)
    p.save("def-line-" + v)


def def_line_secondary(v):
    p = Pic()
    x0, y0, x1, y1 = 34, 4, 90, 68
    p.pitch_port(x0, y0, x1, y1)
    y = 38
    for i in range(4):
        p.dot(x0 + 9 + i * 12.7, y, 3.2)
    if v == "drop-off":
        for x in (50, 74):
            p.chevron(x, 52, 6, False, ACC, 2.2)
    elif v == "step-up":
        for x in (50, 74):
            p.chevron(x, 24, 6, True, ACC, 2.2)
    p.save("def-line-secondary-" + v)


def def_transition(v):
    p = Pic()
    p.pitch_port(34, 4, 90, 68)
    if v == "counter":
        for i in range(3):
            p.chevron(62, 22 + i * 11, 9, True, ACC, 2.6)
    elif v == "regroup":
        for i in range(3):
            p.chevron(62, 26 + i * 11, 9, False, NEG, 2.6)
    else:
        p.chevron(62, 28, 9, True, INK, 2.6)
        p.chevron(62, 44, 9, False, INK, 2.6)
    p.save("def-transition-" + v)


def line_of_engagement(v):
    p = Pic()
    x0, y0, x1, y1 = 34, 4, 90, 68
    y = {"high-press": 16, "mid-block": 36, "low-block": 54}[v]
    p.zone(x0, y, x1, y1, ACC, 36)
    p.pitch_port(x0, y0, x1, y1)
    p.line([(x0 - 8, y), (x1 + 8, y)], ACC, 2.6)
    p.save("line-of-engagement-" + v)


def pressing_trap(v):
    p = Pic()
    x0, y0, x1, y1 = 34, 4, 90, 68
    mx = (x0 + x1) / 2
    if v == "trap-inside":
        p.poly([(x0, y1), (x1, y1), (mx + 8, y0 + 18), (mx - 8, y0 + 18)], rgba(ACC, 50))
    elif v == "trap-outside":
        p.poly([(x0, y0), (x0 + 14, y0), (x0 + 6, y1), (x0, y1)], rgba(ACC, 50))
        p.poly([(x1, y0), (x1 - 14, y0), (x1 - 6, y1), (x1, y1)], rgba(ACC, 50))
    p.pitch_port(x0, y0, x1, y1)
    if v == "trap-inside":
        p.chevron_h(mx - 8, 36, 4.5, True, ACC, 2.2); p.chevron_h(mx + 8, 36, 4.5, False, ACC, 2.2)
    elif v == "trap-outside":
        p.chevron_h(mx - 8, 36, 4.5, False, ACC, 2.2); p.chevron_h(mx + 8, 36, 4.5, True, ACC, 2.2)
    p.save("pressing-trap-" + v)


def prevent_short_gk(v):
    p = Pic()
    p.line([(30, 8), (94, 8)], INK, PW)
    p.line([(46, 8), (46, 18), (78, 18), (78, 8)], INK, PW)
    p.dot(62, 13, 3)
    c = ACC if v == "yes" else MUTED
    for s in (-1, 1):
        p.arrow((62 + s * 4, 16), (62 + s * 26, 30), INK if v == "no" else MUTED, LW, 4.5)
        for i in range(2):
            p.chevron(62 + s * (24 + i * 9), 46 + i * 9, 6, True, c, 2.2)
    if v == "yes":
        p.chevron(62, 44, 7, True, ACC, 2.2)
    p.save("prevent-short-gk-" + v)


def tackling(v):
    p = Pic()
    lit = {"ease-of-tackles": 1, "standard": 2, "tackle-harder": 3}[v]
    c = {"ease-of-tackles": ACC, "standard": INK, "tackle-harder": NEG}[v]
    for i in range(3):
        p.chevron_h(30 + i * 16, 36, 13, True, c if i < lit else MUTED, 3.0)
    p.ball(96, 36, 9)
    p.save("tackling-" + v)


def trigger_press(v):
    p = Pic()
    p.dot(62, 60, 5, INK)
    up = v in ("standard", "more-often", "much-more-often")
    n = {"much-less-often": 3, "less-often": 2, "standard": 1, "more-often": 2, "much-more-often": 3}[v]
    c = {"much-less-often": NEG, "less-often": AMB, "standard": INK, "more-often": ACC, "much-more-often": ACC}[v]
    for i in range(3):
        y = 16 + i * 10
        p.chevron(62, y, 7, up, c if i >= 3 - n else MUTED, 2.4)
    bc = ACC if v in ("more-often", "much-more-often") else MUTED
    for sx, sy, dx, dy in ((26, 20, 1, 1), (98, 20, -1, 1), (34, 44, 1, 1), (90, 44, -1, 1)):
        p.line([(sx, sy + dy * 8), (sx, sy), (sx + dx * 8, sy)], bc, 2.4)
    p.save("trigger-press-" + v)


# ---------------------------------------------------------------- player instructions (the pi sheet)
# same language as the team pictures: the player is a graphite dot, opponents are muted crosses, the chosen
# behaviour is green, a standard setting is drawn in graphite

def attacking_width(v):
    p = Pic()
    p.line([(16, 8), (16, 64)], INK, PW)
    p.line([(108, 8), (108, 64)], INK, PW)
    p.dashes([(62, 8), (62, 64)], SOFT, 1.0)
    if v == "stay-wider":
        p.dot(70, 40, 3.6)
        p.arrow((76, 40), (102, 40), ACC, LW, 5)
    elif v == "sit-narrower":
        p.dot(94, 40, 3.6)
        p.arrow((88, 40), (68, 40), ACC, LW, 5)
    elif v == "move-into-channels":
        for x in (72, 98):
            p.cross(x, 22, 2.6, MUTED, 1.6)
        p.dot(98, 58, 3.6)
        p.curve((96, 52), (88, 36), (85, 14), ACC, LW, 5)
    else:
        p.dot(84, 40, 3.6)
        p.arrow((90, 40), (102, 40), MUTED, LW, 4.5)
        p.arrow((78, 40), (66, 40), MUTED, LW, 4.5)
    p.save("attacking-width-" + v)


def dribbling_direction(v):
    p = Pic()
    p.line([(108, 6), (108, 66)], INK, PW)
    for x, y in ((80, 30), (96, 22)):
        p.cross(x, y, 2.6, MUTED, 1.6)
    p.dot(98, 60, 3.6)
    inside = ACC if v == "cut-inside-with-ball" else (INK if v.startswith("standard") else MUTED)
    wide = ACC if v == "run-wide-with-ball" else (INK if v.startswith("standard") else MUTED)
    p.dashes(p.bez((96, 55), (88, 30), (56, 20))[:-4], inside, LW)
    p.head((52, 19), (60, 21), inside, 5.5)
    p.dashes([(101, 54), (101, 16)], wide, LW)
    p.head((101, 10), (101, 18), wide, 5.5)
    p.ball(104, 64, 2.6)
    p.save("dribbling-direction-" + v)


def forward_runs(v):
    p = Pic()
    p.dashes([(18, 36), (106, 36)], SOFT, 1.0)
    p.dot(62, 58, 3.8)
    if v == "make-more-runs":
        p.arrow((58, 53), (38, 14), ACC, LW, 5)
        p.arrow((62, 52), (62, 10), ACC, LW, 5)
        p.arrow((66, 53), (86, 14), ACC, LW, 5)
    elif v == "make-fewer-runs":
        p.arrow((62, 52), (62, 40), MUTED, LW, 4.5)
        p.cross(62, 22, 3.6, NEG, LW)
    else:
        p.arrow((62, 52), (62, 18), INK, LW, 5)
    p.save("forward-runs-" + v)


def hold_up_ball(v):
    p = Pic()
    if v == "yes":
        p.cross(62, 14, 2.8, MUTED, 1.6)
        p.ring(62, 42, 18, rgba(ACC, 90), 1.6)
        p.ring(62, 42, 11, ACC, LW)
        p.dot(62, 42, 3.8)
        p.ball(72, 50, 3.0)
    else:
        p.cross(50, 18, 2.8, MUTED, 1.6)
        p.dot(50, 46, 3.8)
        p.arrow((56, 43), (94, 24), INK, LW, 5)
        p.ball(100, 21, 3.0)
    p.save("hold-up-ball-" + v)


def marking(v):
    p = Pic()
    tight = v == "tigher"
    p.ring(62, 20, 4.2, MUTED, LW)
    y = 33 if tight else 54
    p.dot(62, y, 3.8)
    c = ACC if tight else INK
    p.line([(76, 20), (76, y)], c, 1.6)
    for yy in (20, y):
        p.line([(72, yy), (80, yy)], c, 1.6)
    if not tight:
        p.dashes([(62, 26), (62, y - 6)], SOFT, 1.0)
    p.save("marking-" + v)


def marking_target(v):
    p = Pic()
    if v == "mark-specific-player":
        for x, y in ((36, 22), (88, 26)):
            p.ring(x, y, 4.0, MUTED, LW)
        p.ring(62, 18, 5.0, ACC, LW)
        p.dot(62, 50, 3.8)
        p.line([(62, 44), (62, 25)], ACC, LW)
    else:
        p.rect(36, 12, 88, 60, SOFT, 1.0, r=6)
        for x, y in ((48, 24), (78, 30)):
            p.ring(x, y, 4.0, MUTED, LW)
        p.dot(62, 46, 3.8)
    p.save("marking-target-" + v)


def passing_risk(v):
    p = Pic()
    for x, y in ((50, 30), (68, 46), (82, 22)):
        p.cross(x, y, 2.6, MUTED, 1.6)
    p.dot(20, 56, 3.6)
    if v == "take-more-risks":
        p.arrow((26, 53), (100, 14), ACC, LW, 5)
        p.ball(106, 11, 3.0)
    elif v == "take-fewer-risks":
        p.dot(46, 60, 3.0, INK)
        p.arrow((26, 57), (40, 59.5), ACC, LW, 4.5)
    else:
        p.dot(60, 60, 3.0, INK)
        p.arrow((26, 56), (54, 59), INK, LW, 4.5)
    p.save("passing-risk-" + v)


def cross_from(v):
    p = Pic()
    p.box_top(70, 8, 60, 32)
    spot = {"cross-from-deep": (20, 60), "cross-from-byline": (20, 14), "balanced": (20, 38)}[v]
    c = INK if v == "balanced" else ACC
    p.dot(*spot, 3.6)
    p.curve((spot[0] + 4, spot[1] - 3), ((spot[0] + 64) / 2, min(spot[1], 26) - 14), (64, 24), c, LW, 5)
    p.save("cross-from-" + v)


def freedom_of_movement(v):
    p = Pic()
    if v == "freedom":
        p.rect(44, 22, 80, 50, MUTED, 1.0, r=6)
        p.dot(62, 36, 3.8)
        p.curve((66, 33), (84, 24), (100, 14), ACC, LW, 5)
        p.curve((58, 39), (40, 50), (24, 58), ACC, LW, 5)
        p.curve((66, 39), (86, 48), (102, 56), ACC, LW, 5)
    else:
        p.rect(44, 22, 80, 50, INK, PW, r=6)
        p.dot(62, 36, 3.8)
    p.save("freedom-of-movement-" + v)


# stock class (without "tactic_icons-") -> drawing
def plan():
    m = {}
    for v in ("Much-shorter", "Shorter", "standard--null-", "more-direct", "much-more-direct"):
        m[f"in-possession-directness-var-{v}"] = (directness, v)
    for v in ("centre", "far-post", "near-post", "standard", "target-forward"):
        m[f"in-possession-final-third-cross-strat-var-{v}"] = (cross_strat, v)
    for v in ("hold-shape", "press", "standard"):
        m[f"in-possession-overview-attacking-transition-var-{v}"] = (attacking_transition, v)
    for v in ("Standard", "more-disciplined", "more-expressive"):
        m[f"in-possession-overview-creative-freedom-Property-1-{v}"] = (creative_freedom, v)
    for v in ("keep-ball-in-play", "play-for-set-pieces"):
        m[f"in-possession-overview-play-for-set-pieces-var-{v}"] = (set_pieces, v)
    for v in ("frequently", "never", "sometimes"):
        m[f"in-possession-overview-time-wasting-type-{v}"] = (time_wasting, v)
    for v in ("more-direct", "more-narrow", "much-more-direct", "much-more-narrow", "standard"):
        m[f"in-possession-team-width-var-{v}"] = (team_width, v)
    for v in ("higher", "lower", "much-higher", "much-lower", "standard"):
        m[f"in-possession-tempo-var-{v}"] = (tempo, v)
    t = "team-instructions-in-possession-"
    m[t + "build-up-gk-distrubition--distrubute-to--balanced"] = (gk_distribute, "balanced")
    for v in ("distrbute-over-opposition-defence", "distrubute-to-centrebacks", "distrubute-to-flanks",
              "distrubute-to-fullbacks", "distrubute-to-playmaker", "distrubute-to-target-forward"):
        m[t + f"build-up-gk-distrubition--distrubute-to--var-{v}"] = (gk_distribute, v)
    for v in ("balanced", "distrbute-quickly", "slow-pace-down"):
        m[t + f"build-up-gk-distrubition--speed--var-{v}"] = (gk_speed, v)
    for v in ("long", "mixed", "short"):
        m[t + f"build-up-goal-kicks-var-{v}"] = (goal_kicks, v)
    for v in ("Bypass-press", "Play-through-press", "standard"):
        m[t + f"build-up-strategy-var-{v}"] = (build_up, v)
    for v in ("centre", "mixed", "near-post", "pull-back"):
        m[t + f"final-third-cross-location-variation-{v}"] = (cross_location, v)
    for v in ("hit-early-crosses", "standard", "work-ball-intothe-box"):
        m[t + f"final-third-patience-variation-{v}"] = (patience, v)
    for v in ("discourage", "encourage", "standard"):
        m[t + f"final-third-shots-from-distance-variation-{v}"] = (shots_distance, v)
        m[t + f"progression-dribbling-var-{v}"] = (dribbling, v)
    for v in ("pass-into-space", "pass-to-feet", "standard"):
        m[t + f"progression-passing-reception-var-{v}"] = (passing_reception, v)
    for v in ("balanced", "both-flanks", "central", "left-flank", "right-flank"):
        m[t + f"progression-progress-through-{v}"] = (progress_through, v)
    for v in ("overlap-both-flanks", "overlap-left", "overlap-right", "standard", "underlap-both-flanks",
              "underlap-left", "underlap-right"):
        m[t + f"progression-supporting-runs-var-{v}"] = (supporting_runs, v)
    o = "team-instructions-out-of-possession-overview-"
    for v in ("invite-crosses", "standard", "stop-crosses"):
        m[o + f"crossing-engagement-variation-{v}"] = (crossing_engagement, v)
    for v in ("balanced", "drop-off", "step-up"):
        m[o + f"defensive-line-secondary-{v}"] = (def_line_secondary, v)
    for v in ("higher", "lower", "much-higher", "much-lower", "standard"):
        m[o + f"defensive-line-var-{v}"] = (def_line, v)
    for v in ("counter", "regroup", "standard"):
        m[o + f"defensive-transition-var-{v}"] = (def_transition, v)
    for v in ("high-press", "low-block", "mid-block"):
        m[o + f"line-of-engagement-var-{v}"] = (line_of_engagement, v)
    for v in ("standard", "trap-inside", "trap-outside"):
        m[o + f"pressing-trap-var-{v}"] = (pressing_trap, v)
    for v in ("no", "yes"):
        m[o + f"prevent-short-gk-distrubution-var-{v}"] = (prevent_short_gk, v)
    for v in ("ease-of-tackles", "standard", "tackle-harder"):
        m[o + f"tackling-var-{v}"] = (tackling, v)
    for v in ("less-often", "more-often", "much-less-often", "much-more-often", "standard"):
        m[o + f"trigger-press-var-{v}"] = (trigger_press, v)
    # player instructions: own pictures where the idea is new, the team picture where it is the same idea
    pi = "player-instructions-in-possession-"
    for v in ("move-into-channels", "sit-narrower", "standard--null-", "stay-wider"):
        m[pi + f"attacking-width-var-{v}"] = (attacking_width, v)
    for v in ("cut-inside-with-ball", "run-wide-with-ball", "standard--null-"):
        m[pi + f"dribbling-direction-var-{v}"] = (dribbling_direction, v)
    for v, team in (("dribble-less", "discourage"), ("dribble-more", "encourage"), ("standard--null-", "standard")):
        m[pi + f"dribbling-frequency-var-{v}"] = (dribbling, team)
    for v in ("make-fewer-runs", "make-more-runs", "standard--null-"):
        m[pi + f"forward-runs-var-{v}"] = (forward_runs, v)
    for v in ("follow", "freedom"):
        m[pi + f"freedom-of-movement-var-{v}"] = (freedom_of_movement, v)
    for v in ("no", "yes"):
        m[pi + f"hold-up-ball-var-{v}"] = (hold_up_ball, v)
    for v, team in (("shoot-less-often", "discourage"), ("shoot-more-often", "encourage"), ("standard--nul-", "standard")):
        m[pi + f"shooting-var-{v}"] = (shots_distance, team)
    po = "player-instructions-out-of-possession-"
    for v in ("mark-specific-player", "standard"):
        m[po + f"marking-target-var-{v}"] = (marking_target, v)
    for v in ("standard", "tigher"):
        m[po + f"marking-var-{v}"] = (marking, v)
    for v in ("ease-of-tackles", "standard", "tackle-harder"):
        m[po + f"tackling-var-{v}"] = (tackling, v)
    for v, team in (("less-often", "less-often"), ("more-often", "more-often"), ("standard--null-", "standard")):
        m[po + f"trigger-press-var-{v}"] = (trigger_press, team)
    for v in ("balanced", "cross-from-byline", "cross-from-deep"):
        m[f"pi_in_possession-cross-from-{v}"] = (cross_from, v)
    for v in ("balanced", "take-fewer-risks", "take-more-risks"):
        m[f"pi_in_possession-passing-risk-{v}"] = (passing_risk, v)
    for v, team in (("much-more-direct", "much-more-direct"), ("much-shorter", "Much-shorter"), ("standard", "standard--null-")):
        m[f"pi_in_possession-passing-strategy-{v}"] = (directness, team)
    return m


def main():
    IMG.mkdir(parents=True, exist_ok=True)
    stock = set(re.findall(r"^\.tactic_icons-((?:in-possession|team-instructions|player-instructions-[io]|pi_)[A-Za-z0-9_-]*)\s*\{", STOCK.read_text(), re.M))
    m = plan()
    missing = sorted(stock - set(m))
    extra = sorted(set(m) - stock)
    files = {}
    for cls, (fn, v) in sorted(m.items()):
        fn(v)
    # file name = drawing function + variant
    for cls, (fn, v) in m.items():
        name = fn.__name__.replace("_", "-") + "-" + v
        files[cls] = name
        assert (IMG / f"{name}.png").exists(), name
    lines = ["/* generated by tools/make_instructions.py, don't edit. light theme only: team and player instruction",
             "   pictures redrawn as graphite diagrams (the stock art is white line work for dark tiles). no tint on",
             "   them, the colours are in the png; the tile rule in 91-light-overrides tints only what isn't replaced",
             "   (#IconArea > #Icon.x beats that rule's #IconArea > #Icon, in the tactics screen and the pi sheet) */", ""]
    for cls in sorted(files):
        name = files[cls]
        lines += [f"#IconArea > #Icon.tactic_icons-{cls},",
                  f".tactic_icons-{cls} {{",
                  f'    background-image: url("images/instructions/{name}.png");',
                  "    -unity-background-image-tint-color: #FFFFFF;",
                  "    -unity-background-scale-mode: scale-to-fit;"]
        if "defensive-line-secondary" in cls:
            # the stock box for these is 72x50 (its picture filled it); the redrawn one uses the tile size
            lines += ["    width: 124px;", "    height: 72px;"]
        lines += ["}", ""]
    OUT.write_text("\n".join(lines))
    print(f"{len(files)} classes, {len(set(files.values()))} pictures; missing {missing}; not in stock {extra}")


if __name__ == "__main__":
    main()
