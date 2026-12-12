"""WP12 world UI atlas: every marker, ring band, pin, plate, tile and icon in one 1024x1024 texture.

  blender.exe -b --factory-startup --python ui_atlas.py
Shapes are signed-distance fields drawn with numpy and anti-aliased per pixel, white on transparent so one
material tints them (vertex colour). Outputs:
  Assets/NewCity/UI/Textures/T_WorldUI_Atlas.png   straight alpha, sRGB
  Assets/NewCity/UI/Textures/WorldUI_Atlas.json    name -> pixel rect (x, y from the bottom) + 9-slice border
  Artifacts/NewCity/Art/ui/atlas_preview.png       the atlas over a dark and a light backdrop, for review
"""
import json
import math
import os

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
TEX_OUT = os.path.join(ROOT, "Assets", "NewCity", "UI", "Textures")
ART_OUT = os.path.join(ROOT, "Artifacts", "NewCity", "Art", "ui")
SIZE = 1024
PAD = 6


# ---------------------------------------------------------------- SDF helpers (cell space: x, y in [-1, 1], y up)

def grid(w, h):
    ys, xs = np.mgrid[0:h, 0:w].astype(np.float32)
    s = 2.0 / min(w, h)
    x = (xs + 0.5 - w / 2) * s
    y = (h / 2 - ys - 0.5) * s
    return x, y, s


def circle(x, y, cx, cy, r):
    return np.hypot(x - cx, y - cy) - r


def box(x, y, cx, cy, hw, hh, r=0.0, ang=0.0):
    px, py = x - cx, y - cy
    if ang:
        c, s = math.cos(-ang), math.sin(-ang)
        px, py = px * c - py * s, px * s + py * c
    qx, qy = np.abs(px) - hw + r, np.abs(py) - hh + r
    return np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - r


def seg(x, y, ax, ay, bx, by, r):
    pax, pay, bax, bay = x - ax, y - ay, bx - ax, by - ay
    h = np.clip((pax * bax + pay * bay) / (bax * bax + bay * bay), 0, 1)
    return np.hypot(pax - bax * h, pay - bay * h) - r


def poly(x, y, pts):
    d = np.full(x.shape, 1e9, np.float32)
    inside = np.zeros(x.shape, bool)
    n = len(pts)
    for i in range(n):
        ax, ay = pts[i]
        bx, by = pts[(i + 1) % n]
        d = np.minimum(d, seg(x, y, ax, ay, bx, by, 0.0))
        cond = ((ay > y) != (by > y)) & (x < (bx - ax) * (y - ay) / (by - ay + 1e-12) + ax)
        inside ^= cond
    return np.where(inside, -d, d)


def arc(x, y, cx, cy, R, a0, a1, r):
    """Arc of radius R from angle a0 to a1 (radians, counter-clockwise), round caps, half-thickness r."""
    ang = np.arctan2(y - cy, x - cx)
    span = (a1 - a0) % (2 * math.pi)
    rel = (ang - a0) % (2 * math.pi)
    on = rel <= span
    d_ring = np.abs(np.hypot(x - cx, y - cy) - R) - r
    e0 = circle(x, y, cx + R * math.cos(a0), cy + R * math.sin(a0), r)
    e1 = circle(x, y, cx + R * math.cos(a1), cy + R * math.sin(a1), r)
    return np.where(on, d_ring, np.minimum(e0, e1))


def U(*ds):
    out = ds[0]
    for d in ds[1:]:
        out = np.minimum(out, d)
    return out


def SUB(a, b):
    return np.maximum(a, -b)


def cover(d, s):
    return np.clip(0.5 - d / s, 0.0, 1.0)


def tri(x, y, pts):
    return poly(x, y, pts)


# ---------------------------------------------------------------- elements: fn(w, h) -> (rgb grey [h,w], alpha [h,w])

def solid(d, s, grey=1.0):
    a = cover(d, s)
    return np.full(a.shape, grey, np.float32), a


def icon(fn):
    def make(w, h):
        x, y, s = grid(w, h)
        x, y = x / 0.86, y / 0.86     # small inner margin
        return solid(fn(x, y), s / 0.86)
    return make


def band_glow(w, h):
    """Selection ring profile across V: crisp bright core plus a soft glow on both sides."""
    _, y, _ = grid(w, h)
    v = np.abs((np.arange(h, dtype=np.float32) + 0.5) / h * 2 - 1)[:, None] * np.ones((1, w), np.float32)
    core = np.clip((0.22 - v) / 0.06 + 0.5, 0, 1)
    glow = np.exp(-((v / 0.5) ** 2) * 2.2) * 0.55
    a = np.clip(np.maximum(core, glow), 0, 1)
    return np.ones_like(a), a


def band_solid(w, h):
    """Trouble / tension ring profile: thick solid band with soft outer edge."""
    v = np.abs((np.arange(h, dtype=np.float32) + 0.5) / h * 2 - 1)[:, None] * np.ones((1, w), np.float32)
    core = np.clip((0.55 - v) / 0.08 + 0.5, 0, 1)
    glow = np.exp(-((np.maximum(v - 0.5, 0) / 0.25) ** 2)) * 0.5
    a = np.clip(np.maximum(core, glow * (v > 0.5)), 0, 1)
    return np.ones_like(a), a


def fill_radial(w, h):
    """Area fill: faint centre, stronger towards the rim (reads as a zone, not a blob)."""
    x, y, s = grid(w, h)
    r = np.hypot(x, y)
    a = np.where(r < 1, 0.12 + 0.55 * r ** 4, 0) * cover(r - 1, s)
    return np.ones_like(a), a.astype(np.float32)


def disc_soft(w, h):
    x, y, _ = grid(w, h)
    r = np.hypot(x, y)
    a = np.clip(1 - r, 0, 1) ** 1.6
    return np.ones_like(a), a.astype(np.float32)


def chevron(w, h):
    x, y, s = grid(w, h)
    d = U(seg(x, y, -0.5, 0.55, 0.25, 0.0, 0.2), seg(x, y, -0.5, -0.55, 0.25, 0.0, 0.2))
    core = cover(d, s)
    glow = np.exp(-np.maximum(d, 0) / 0.12) * 0.45
    return np.ones_like(core), np.maximum(core, glow).astype(np.float32)


def rim_shape(d, s, rim=0.09, inner_grey=1.0, rim_grey=0.62):
    a = cover(d, s)
    grey = np.where(d > -rim, rim_grey, inner_grey).astype(np.float32)
    # soft drop shadow below the shape so it reads on bright ground
    return grey, a


def pin_drop(w, h):
    x, y, s = grid(w, h)
    d = U(circle(x, y, 0, 0.3, 0.62), tri(x, y, [(-0.5, 0.0), (0.5, 0.0), (0, -0.98)]))
    return rim_shape(d, s)


def badge_shield(w, h):
    x, y, s = grid(w, h)
    d = poly(x, y, [(-0.78, 0.66), (0, 0.92), (0.78, 0.66), (0.74, -0.05), (0.45, -0.55), (0, -0.92),
                    (-0.45, -0.55), (-0.74, -0.05)]) - 0.04
    return rim_shape(d, s)


def plate_fill(w, h):
    x, y, s = grid(w, h)
    ax = w / min(w, h)
    d = box(x, y, 0, 0, ax - 0.06, 0.94, 0.42)
    return solid(d, s)


def plate_border(w, h):
    x, y, s = grid(w, h)
    ax = w / min(w, h)
    d = np.abs(box(x, y, 0, 0, ax - 0.08, 0.92, 0.42)) - 0.07
    return solid(d, s)


def tile(w, h):
    """Command button tile: rounded, lit from the top, darker bottom lip (tinted by colour)."""
    x, y, s = grid(w, h)
    d = box(x, y, 0, 0, 0.96, 0.96, 0.22)
    a = cover(d, s)
    grey = 0.80 + 0.20 * (y + 1) / 2
    grey = np.where(y < -0.78, 0.55, grey)
    grey = np.where((d > -0.07) & (y > 0), 1.0, grey)
    return grey.astype(np.float32), a


def panel(w, h):
    x, y, s = grid(w, h)
    d = box(x, y, 0, 0, 0.97, 0.97, 0.16)
    a = cover(d, s)
    grey = np.where(d > -0.045, 1.0, 0.82).astype(np.float32)
    return grey, a


def seg_bar(w, h):
    x, y, s = grid(w, h)
    ax = w / min(w, h)
    d = box(x, y, 0, 0, 0.84, 1.84, 0.4)   # cell is 24 x 48: x in [-1, 1], y in [-2, 2]
    return solid(d, s)


# ---------------------------------------------------------------- icons (white glyphs)

def i_shield(x, y):
    s = poly(x, y, [(-0.7, 0.62), (0, 0.9), (0.7, 0.62), (0.66, -0.02), (0.4, -0.5), (0, -0.88), (-0.4, -0.5),
                    (-0.66, -0.02)])
    return SUB(s, np.abs(s + 0.2) - 0.05)


def i_runner(x, y):
    return U(circle(x, y, 0.28, 0.66, 0.17),
             seg(x, y, 0.16, 0.38, -0.06, -0.06, 0.13),
             seg(x, y, 0.12, 0.3, 0.42, 0.12, 0.085), seg(x, y, 0.42, 0.12, 0.6, 0.3, 0.085),
             seg(x, y, 0.08, 0.3, -0.26, 0.22, 0.085), seg(x, y, -0.26, 0.22, -0.42, -0.02, 0.085),
             seg(x, y, -0.06, -0.06, 0.26, -0.36, 0.1), seg(x, y, 0.26, -0.36, 0.16, -0.82, 0.09),
             seg(x, y, -0.06, -0.06, -0.34, -0.42, 0.1), seg(x, y, -0.34, -0.42, -0.72, -0.46, 0.09))


def i_horse(x, y):
    d = poly(x, y, [(-0.48, -0.86), (0.5, -0.86), (0.44, -0.58), (0.18, -0.42), (0.14, -0.1), (0.52, -0.3),
                    (0.74, -0.12), (0.66, 0.16), (0.28, 0.54), (0.16, 0.86), (0.02, 0.62), (-0.24, 0.68),
                    (-0.46, 0.4), (-0.52, -0.08), (-0.36, -0.56)])
    return SUB(d, circle(x, y, 0.26, 0.26, 0.07))


def i_dog(x, y):
    d = poly(x, y, [(-0.5, -0.82), (0.18, -0.82), (0.08, -0.42), (0.72, -0.24), (0.8, 0.02), (0.36, 0.22),
                    (0.28, 0.5), (0.1, 0.88), (-0.06, 0.48), (-0.32, 0.42), (-0.56, 0.02)])
    return SUB(d, circle(x, y, 0.24, 0.14, 0.07))


def person(x, y, cx, cy, k):
    return U(circle(x, y, cx, cy + 0.36 * k, 0.21 * k), box(x, y, cx, cy - 0.32 * k, 0.4 * k, 0.3 * k, 0.26 * k))


def i_people(x, y):
    front = person(x, y, 0, -0.18, 1.0)
    sides = U(person(x, y, -0.55, 0.05, 0.78), person(x, y, 0.55, 0.05, 0.78))
    return U(front, SUB(sides, front - 0.09))


def i_cross(x, y):
    return U(seg(x, y, -0.62, -0.62, 0.62, 0.62, 0.15), seg(x, y, -0.62, 0.62, 0.62, -0.62, 0.15))


def i_alert(x, y):
    return U(seg(x, y, 0, 0.12, 0, 0.76, 0.15), circle(x, y, 0, -0.56, 0.17))


def i_house(x, y):
    d = poly(x, y, [(-0.86, 0.02), (0, 0.84), (0.86, 0.02), (0.62, 0.02), (0.62, -0.82), (-0.62, -0.82),
                    (-0.62, 0.02)])
    return SUB(d, box(x, y, 0, -0.52, 0.18, 0.32, 0.04))


def i_ball(x, y):
    def pentagon(cx, cy, r, rot):
        return poly(x, y, [(cx + r * math.cos(rot + k * 2 * math.pi / 5), cy + r * math.sin(rot + k * 2 * math.pi / 5))
                           for k in range(5)])
    holes = [pentagon(0, 0, 0.27, math.pi / 2)]
    for k in range(5):
        a = -math.pi / 2 + k * 2 * math.pi / 5
        holes.append(pentagon(0.8 * math.cos(a), 0.8 * math.sin(a), 0.26, a))
    return SUB(circle(x, y, 0, 0, 0.84), U(*holes) - 0.0)


def i_bus(x, y):
    body = box(x, y, 0, 0.08, 0.88, 0.52, 0.16)
    wins = U(*[box(x, y, cx, 0.26, 0.16, 0.14, 0.04) for cx in (-0.56, -0.18, 0.2)], box(x, y, 0.62, 0.18, 0.13, 0.22, 0.04))
    wheels = U(circle(x, y, -0.48, -0.48, 0.2), circle(x, y, 0.5, -0.48, 0.2))
    return U(SUB(SUB(body, wins), wheels - 0.08), wheels)


def i_move(x, y):
    return U(seg(x, y, -0.55, -0.78, -0.55, -0.02, 0.14),
             arc(x, y, -0.15, -0.02, 0.4, math.pi / 2, math.pi, 0.14),
             seg(x, y, -0.15, 0.38, 0.3, 0.38, 0.14),
             tri(x, y, [(0.26, 0.76), (0.86, 0.38), (0.26, 0.0)]))


def i_retreat(x, y):
    return i_move(-x, y)


def i_cuffs(x, y):
    return U(np.abs(circle(x, y, -0.42, -0.2, 0.32)) - 0.09, np.abs(circle(x, y, 0.42, -0.2, 0.32)) - 0.09,
             seg(x, y, -0.3, 0.16, -0.12, 0.42, 0.07), seg(x, y, 0.3, 0.16, 0.12, 0.42, 0.07),
             np.abs(circle(x, y, 0, 0.5, 0.12)) - 0.05)


def i_disperse(x, y):
    parts = [circle(x, y, 0, 0, 0.17)]
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2
        c, s = math.cos(a), math.sin(a)
        parts.append(seg(x, y, 0.32 * c, 0.32 * s, 0.62 * c, 0.62 * s, 0.09))
        tip, side = (0.9 * c, 0.9 * s), (-s, c)
        b = (0.56 * c, 0.56 * s)
        parts.append(tri(x, y, [tip, (b[0] + 0.2 * side[0], b[1] + 0.2 * side[1]),
                                (b[0] - 0.2 * side[0], b[1] - 0.2 * side[1])]))
    return U(*parts)


def i_block(x, y):
    bar = box(x, y, 0, 0.26, 0.88, 0.24, 0.06)
    stripes = U(*[box(x, y, cx, 0.26, 0.09, 0.5, 0.0, ang=0.6) for cx in (-0.5, 0.0, 0.5)])
    legs = U(seg(x, y, -0.6, 0.0, -0.6, -0.82, 0.08), seg(x, y, 0.6, 0.0, 0.6, -0.82, 0.08),
             seg(x, y, -0.82, -0.82, -0.38, -0.82, 0.08), seg(x, y, 0.38, -0.82, 0.82, -0.82, 0.08))
    return U(SUB(bar, stripes), legs)


def i_van(x, y):
    body = U(box(x, y, -0.18, 0.06, 0.68, 0.5, 0.12), poly(x, y, [(0.4, 0.5), (0.62, 0.5), (0.9, 0.04), (0.9, -0.44), (0.4, -0.44)]))
    wins = U(box(x, y, 0.6, 0.22, 0.12, 0.17, 0.03), box(x, y, -0.2, 0.24, 0.42, 0.12, 0.03))
    wheels = U(circle(x, y, -0.5, -0.46, 0.2), circle(x, y, 0.52, -0.46, 0.2))
    return U(SUB(SUB(body, wins), wheels - 0.08), wheels)


def i_flag(x, y):
    return U(seg(x, y, -0.6, -0.86, -0.6, 0.82, 0.07),
             poly(x, y, [(-0.56, 0.82), (0.8, 0.52), (-0.56, 0.12)]))


def i_flame(x, y):
    outer = U(circle(x, y, 0, -0.32, 0.5), poly(x, y, [(-0.46, -0.2), (0.0, 0.92), (0.2, 0.3), (0.46, -0.2)]))
    inner = U(circle(x, y, 0.02, -0.42, 0.24), poly(x, y, [(-0.2, -0.36), (0.02, 0.2), (0.24, -0.36)]))
    return SUB(outer, inner)


def i_check(x, y):
    return U(seg(x, y, -0.6, 0.0, -0.16, -0.46, 0.14), seg(x, y, -0.16, -0.46, 0.66, 0.58, 0.14))


def i_target(x, y):
    ticks = U(seg(x, y, 0, 0.6, 0, 0.92, 0.07), seg(x, y, 0, -0.6, 0, -0.92, 0.07),
              seg(x, y, 0.6, 0, 0.92, 0, 0.07), seg(x, y, -0.6, 0, -0.92, 0, 0.07))
    return U(np.abs(circle(x, y, 0, 0, 0.56)) - 0.09, ticks, circle(x, y, 0, 0, 0.15))


def i_eye(x, y):
    almond = np.maximum(circle(x, y, 0, -0.62, 1.0), circle(x, y, 0, 0.62, 1.0))
    return U(SUB(almond, circle(x, y, 0, 0, 0.34)), circle(x, y, 0, 0, 0.2))


def i_star(x, y):
    pts = []
    for k in range(10):
        r = 0.9 if k % 2 == 0 else 0.38
        a = math.pi / 2 + k * math.pi / 5
        pts.append((r * math.cos(a), r * math.sin(a) - 0.06))
    return poly(x, y, pts)


def i_megaphone(x, y):
    cone = poly(x, y, [(-0.5, 0.2), (0.6, 0.62), (0.6, -0.62), (-0.5, -0.2)])
    return U(cone, box(x, y, -0.66, 0.0, 0.16, 0.24, 0.04), seg(x, y, -0.4, -0.2, -0.28, -0.7, 0.08))


def i_skull(x, y):
    head = U(circle(x, y, 0, 0.18, 0.62), box(x, y, 0, -0.42, 0.34, 0.3, 0.1))
    holes = U(circle(x, y, -0.25, 0.12, 0.17), circle(x, y, 0.25, 0.12, 0.17),
              tri(x, y, [(0, -0.06), (-0.09, -0.24), (0.09, -0.24)]),
              box(x, y, -0.12, -0.6, 0.04, 0.14), box(x, y, 0.12, -0.6, 0.04, 0.14))
    return SUB(head, holes)


def i_car(x, y):
    body = U(box(x, y, 0, -0.12, 0.9, 0.28, 0.12), poly(x, y, [(-0.5, 0.12), (-0.3, 0.5), (0.36, 0.5), (0.58, 0.12)]))
    wins = U(poly(x, y, [(-0.36, 0.16), (-0.22, 0.4), (-0.04, 0.4), (-0.04, 0.16)]),
             poly(x, y, [(0.06, 0.16), (0.06, 0.4), (0.3, 0.4), (0.44, 0.16)]))
    wheels = U(circle(x, y, -0.5, -0.42, 0.2), circle(x, y, 0.5, -0.42, 0.2))
    return U(SUB(SUB(body, wins), wheels - 0.08), wheels)


ICONS = {
    "icon_shield": i_shield, "icon_runner": i_runner, "icon_horse": i_horse, "icon_dog": i_dog,
    "icon_people": i_people, "icon_cross": i_cross, "icon_alert": i_alert, "icon_home": i_house,
    "icon_matchday": i_ball, "icon_away": i_bus, "icon_move": i_move, "icon_retreat": i_retreat,
    "icon_arrest": i_cuffs, "icon_disperse": i_disperse, "icon_block": i_block, "icon_van": i_van,
    "icon_flag": i_flag, "icon_heat": i_flame, "icon_check": i_check, "icon_secure": i_target,
    "icon_patrol": i_eye, "icon_star": i_star, "icon_megaphone": i_megaphone, "icon_skull": i_skull,
    "icon_car": i_car,
}

# name: (w, h, fn, 9-slice border px (l, b, r, t) or None)
ELEMENTS = [
    ("band_glow", 256, 64, band_glow, None),
    ("band_solid", 256, 64, band_solid, None),
    ("fill_radial", 192, 192, fill_radial, None),
    ("pin_drop", 128, 160, pin_drop, None),
    ("badge_shield", 136, 150, badge_shield, None),
    ("chevron", 96, 96, chevron, None),
    ("disc_soft", 96, 96, disc_soft, None),
    ("plate_fill", 128, 64, plate_fill, (28, 28, 28, 28)),
    ("plate_border", 128, 64, plate_border, (28, 28, 28, 28)),
    ("tile", 128, 128, tile, (30, 30, 30, 30)),
    ("panel", 96, 96, panel, (20, 20, 20, 20)),
    ("seg_bar", 24, 48, seg_bar, (10, 10, 10, 10)),
] + [(n, 96, 96, icon(f), None) for n, f in ICONS.items()]


def main():
    os.makedirs(TEX_OUT, exist_ok=True)
    os.makedirs(ART_OUT, exist_ok=True)
    rgba = np.zeros((SIZE, SIZE, 4), np.float32)  # row 0 = top
    rects = {}
    cx = cy = PAD
    row_h = 0
    for name, w, h, fn, border in ELEMENTS:
        if cx + w + PAD > SIZE:
            cx, cy, row_h = PAD, cy + row_h + 2 * PAD, 0
        if cy + h + PAD > SIZE:
            raise RuntimeError("atlas full at " + name)
        grey, a = fn(w, h)
        rgba[cy:cy + h, cx:cx + w, 0:3] = grey[..., None]
        rgba[cy:cy + h, cx:cx + w, 3] = a
        # pad: extend edge colour (not alpha) so filtering never pulls in black
        rects[name] = {"x": cx, "y": SIZE - cy - h, "w": w, "h": h,
                       "border": list(border) if border else [0, 0, 0, 0]}
        cx += w + 2 * PAD
        row_h = max(row_h, h)
    # white RGB everywhere (alpha carries the shape) except shaded elements, so mips never darken edges
    shaded = np.zeros((SIZE, SIZE), bool)
    for name in ("pin_drop", "badge_shield", "tile", "panel"):
        r = rects[name]
        y0 = SIZE - r["y"] - r["h"]
        shaded[y0:y0 + r["h"], r["x"]:r["x"] + r["w"]] = True
    for c in range(3):
        rgba[..., c] = np.where(shaded, np.where(rgba[..., 3] > 0, rgba[..., c], 1.0), 1.0)

    save_png(rgba, os.path.join(TEX_OUT, "T_WorldUI_Atlas.png"))
    with open(os.path.join(TEX_OUT, "WorldUI_Atlas.json"), "w", encoding="utf-8") as f:
        json.dump({"size": SIZE, "rects": rects}, f, indent=1)

    # review preview: left half dark backdrop, right half pavement grey
    prev = np.zeros((SIZE, SIZE * 2, 4), np.float32)
    for i, bg in enumerate(((0.08, 0.1, 0.13), (0.55, 0.53, 0.5))):
        a = rgba[..., 3:4]
        prev[:, i * SIZE:(i + 1) * SIZE, :3] = rgba[..., :3] * a + np.array(bg, np.float32) * (1 - a)
        prev[:, i * SIZE:(i + 1) * SIZE, 3] = 1
    save_png(prev, os.path.join(ART_OUT, "atlas_preview.png"))
    print("ATLAS", len(rects), "elements, rows to y", cy + row_h)


def save_png(rgba, path):
    h, w = rgba.shape[:2]
    img = bpy.data.images.new(os.path.basename(path), w, h, alpha=True)
    img.colorspace_settings.name = "sRGB"
    img.pixels.foreach_set(np.ascontiguousarray(rgba[::-1]).ravel())
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    print("SAVED", path)


main()
