"""24 Dec: the unique pieces the A5-A8 areas still miss (see Docs/Recovery/New_City/A5_A8_Missing_Models.md).

Reuses the building kit (Tools/Blender/NewCity/buildings/kitlib.py) and the WP4d helpers (areas_a5_a8/a58_modules.py):
same 20 shared material slots, metric UV0, vertex tint + baked AO, LOD0/1/2 children, < 2k tris LOD0 per module.
Freestanding pieces: pivot bottom centre, front faces -y (= -Z in Unity, doc convention).

  blender -b --factory-startup --python Docs/ClaudeBrain/tools/blender/build_area_pieces.py -- --area A6 [--only Name]

Output: Assets/NewCity/Art/Models/<Folder>/<Name>.fbx, report Artifacts/NewCity/Areas/<Area>/tri_report.json
"""
import json
import math
import os
import random
import sys
import time
import zlib

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
for p in (os.path.join(ROOT, "Tools", "Blender", "NewCity", "buildings"),
          os.path.join(ROOT, "Tools", "Blender", "NewCity", "areas_a5_a8")):
    if p not in sys.path:
        sys.path.insert(0, p)

import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

import kitlib  # noqa: E402
from kitlib import (BRICK, BRICK_BROWN, CONCRETE, FABRIC, FLAT, GALV, GLASS, LIGHT, METAL, PAINTED, SIGN, SLATE,  # noqa: E402
                    STONE, WOOD, ZUP, Frame, cyl,
                    fbox, fquad, wbox)
from a58_modules import CONC_T, TAG_COLS, rail_run  # noqa: E402  (tag: own spray-paint version below)
from parts import chimney  # noqa: E402

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def arg(name, default=None):
    if name in ARGS:
        i = ARGS.index(name)
        return ARGS[i + 1] if i + 1 < len(ARGS) and not ARGS[i + 1].startswith("--") else True
    return default


AREA = arg("--area", "A6")
ONLY = [s for s in (arg("--only", "") or "").split(",") if s]
MODULE = (2000, 700, 150)      # manager 24 Dec: < 2k tris per module
WALL = (1200, 400, 60)
BRICK_T = (0.95, 0.9, 0.85)

# ================================================================ spray paint (24 Dec, replaces a58 `tag` blobs)
# Geometry graffiti, vertex-tinted on M_Brick_Painted: bubble-letter throw-ups (capsule strokes: offset dark
# outline, fill, fade band, counters, shine, drips, overspray halo), single-stroke tags with drips and swooshes,
# crossed-out tags, stencil stars. Abstract letterforms only: no readable words (no-world-text rule).

PAINT = [(0.95, 0.25, 0.55), (0.15, 0.65, 0.95), (0.98, 0.8, 0.1), (0.3, 0.85, 0.35), (0.95, 0.45, 0.1),
         (0.6, 0.3, 0.85), (0.93, 0.93, 0.93), (0.85, 0.1, 0.1)]
INK = [(0.04, 0.04, 0.05), (0.08, 0.1, 0.25), (0.22, 0.04, 0.08)]
WALL_GREY = (0.45, 0.42, 0.4)
# glyph skeletons in a unit box (u, z): fat capsule strokes read as bubble letters
GLYPHS = [
    [((0.5, 0.0), (0.5, 1.0))],
    [((0.25, 0.0), (0.25, 1.0)), ((0.25, 0.0), (0.85, 0.05))],
    [((0.1, 0.0), (0.5, 1.0)), ((0.5, 1.0), (0.9, 0.0))],
    [((0.8, 0.9), (0.2, 0.7)), ((0.2, 0.7), (0.8, 0.3)), ((0.8, 0.3), (0.2, 0.1))],
    [((0.2, 0.0), (0.2, 1.0)), ((0.2, 0.5), (0.85, 1.0)), ((0.2, 0.5), (0.85, 0.0))],
    [((0.15, 0.0), (0.15, 1.0)), ((0.15, 1.0), (0.85, 0.0)), ((0.85, 0.0), (0.85, 1.0))],
    [((0.5, 0.3), (0.5, 0.7))],                     # bubble O (fat, gets a counter)
    [((0.2, 0.0), (0.2, 1.0)), ((0.2, 1.0), (0.8, 0.65)), ((0.8, 0.65), (0.2, 0.45))],
]


def _mix(a, b, t):
    return tuple(a[i] * (1 - t) + b[i] * t for i in range(3))


def _capsule(fr, a, b, r, d, segs):
    (ax, az), (bx, bz) = a, b
    ang = math.atan2(bz - az, bx - ax) if (bx, bz) != (ax, az) else math.pi / 2
    half = max(2, segs // 2)
    pts = []
    for (cx, cz), start in (((bx, bz), ang - math.pi / 2), ((ax, az), ang + math.pi / 2)):
        for i in range(half + 1):
            t = start + math.pi * i / half
            pts.append(fr.p(cx + r * math.cos(t), cz + r * math.sin(t), d))
    return pts


def _ribbon(mb, fr, pts, wdt, d, col):
    for (u0, z0), (u1, z1) in zip(pts, pts[1:]):
        L = math.hypot(u1 - u0, z1 - z0) or 1e-4
        nu, nz = -(z1 - z0) / L * wdt / 2, (u1 - u0) / L * wdt / 2
        mb.face([fr.p(u0 - nu, z0 - nz, d), fr.p(u1 - nu, z1 - nz, d), fr.p(u1 + nu, z1 + nz, d), fr.p(u0 + nu, z0 + nz, d)],
                PAINTED, col, fr.N)


def _drip(mb, fr, u, z, length, wdt, d, col):
    mb.face([fr.p(u - wdt / 2, z - length, d), fr.p(u + wdt / 2, z - length, d), fr.p(u + wdt / 2, z, d), fr.p(u - wdt / 2, z, d)],
            PAINTED, col, fr.N)
    mb.face([fr.p(u - wdt, z - length - wdt * 1.4, d), fr.p(u + wdt, z - length - wdt * 1.4, d), fr.p(u + wdt, z - length, d),
             fr.p(u - wdt, z - length, d)], PAINTED, col, fr.N)


def throwup(mb, fr, uc, zc, w, h, rnd, d=0.0):
    lod0 = mb.lod == 0
    segs = 8 if lod0 else 6
    n = rnd.randint(3, 4)
    fill = rnd.choice(PAINT)
    fill2 = _mix(fill, (1.0, 1.0, 1.0), 0.45) if rnd.random() < 0.5 else rnd.choice(PAINT)
    ink = rnd.choice(INK)
    lh, step = h * 0.62, w / n
    if lod0:   # overspray halo: a faint mist of the fill around the piece
        mb.face([fr.p(uc + w * 0.56 * math.cos(2 * math.pi * i / 10), zc + h * 0.5 * math.sin(2 * math.pi * i / 10), d)
                 for i in range(10)], PAINTED, _mix(fill, WALL_GREY, 0.72), fr.N)
    letters = []
    for i in range(n):
        g = rnd.choice(GLYPHS)
        s = rnd.uniform(0.85, 1.12)
        x0 = uc - w / 2 + step * (i + 0.12)
        zb = zc - lh * s / 2 + rnd.uniform(-0.1, 0.1) * h
        tilt = rnd.uniform(-0.3, 0.3)
        r = lh * s * (0.38 if len(g) == 1 and g[0][0][1] > 0.2 else rnd.uniform(0.25, 0.3))   # fat: strokes melt together
        strokes = [tuple((x0 + gu * step * 1.05 + tilt * (gz - 0.5) * lh * 0.6, zb + gz * lh * s + tilt * (gu - 0.5) * lh) for gu, gz in seg) for seg in g]
        letters.append((strokes, r, x0 + step * 0.42, zb + lh * s * 0.5, zb))
    for strokes, r, *_ in letters:                       # offset outline = outline + 3D drop in one pass
        for a, b in strokes:
            mb.face(_capsule(fr, (a[0] + 0.03, a[1] - 0.04), (b[0] + 0.03, b[1] - 0.04), r * 1.32, d + 0.004, segs), PAINTED, ink, fr.N)
    for strokes, r, *_ in letters:
        for a, b in strokes:
            mb.face(_capsule(fr, a, b, r, d + 0.008, segs), PAINTED, fill, fr.N)
            if lod0:   # fade band: the upper part of each stroke in the second colour
                mb.face(_capsule(fr, (a[0], a[1] + r * 0.38), (b[0], b[1] + r * 0.38), r * 0.5, d + 0.011, segs), PAINTED, fill2, fr.N)
    for k, (strokes, r, cu, cz, zb) in enumerate(letters):
        if len(strokes) == 1 or k % 2 == 1:              # counters
            mb.face([fr.p(cu + r * 0.32 * math.cos(2 * math.pi * i / 6), cz + r * 0.55 * math.sin(2 * math.pi * i / 6), d + 0.014)
                     for i in range(6)], PAINTED, ink, fr.N)
        if lod0 and k % 2 == 0:                          # shine
            mb.face([fr.p(cu - r * 0.5, cz + r * 0.5, d + 0.016), fr.p(cu - r * 0.3, cz + r * 0.5, d + 0.016),
                     fr.p(cu - r * 0.35, cz + r * 0.95, d + 0.016), fr.p(cu - r * 0.55, cz + r * 0.95, d + 0.016)],
                    PAINTED, (1.0, 1.0, 1.0), fr.N)
        if lod0 and rnd.random() < 0.6:                  # drips
            _drip(mb, fr, cu + rnd.uniform(-r, r) * 0.6, zb - r * 0.6, rnd.uniform(0.12, 0.45), 0.035, d + 0.008, fill)


def tag_stroke(mb, fr, uc, zc, w, h, rnd, d=0.0, crossed=False):
    col = rnd.choice(INK + PAINT[:3] + PAINT[6:7])
    wdt = max(0.03, min(0.07, h * 0.06))
    m = 18 if mb.lod == 0 else 7
    pts, u, ph = [], uc - w / 2, rnd.uniform(0, 6.28)
    for k in range(m):                                   # cursive handstyle: looping sine with drifting pace
        amp = rnd.uniform(0.25, 0.45) * h
        pts.append((u + 0.35 * w / m * math.cos(ph * 1.5), zc + amp * math.sin(ph)))
        ph += rnd.uniform(1.1, 2.3)
        u += w / m * rnd.uniform(0.6, 1.4)
    _ribbon(mb, fr, pts, wdt, d + 0.006, col)
    if mb.lod == 0:
        sw = [(uc - w * 0.45, zc - h * 0.5), (uc, zc - h * 0.58), (uc + w * 0.45, zc - h * 0.45), (uc + w * 0.55, zc - h * 0.2)]
        _ribbon(mb, fr, sw, wdt * 0.8, d + 0.006, col)
        for _ in range(rnd.randint(1, 3)):
            pu, pz = rnd.choice(pts)
            _drip(mb, fr, pu, pz - wdt, rnd.uniform(0.1, 0.35), wdt * 0.6, d + 0.006, col)
    if crossed:
        strike = rnd.choice([(0.85, 0.1, 0.1), (0.04, 0.04, 0.05)])
        _ribbon(mb, fr, [(uc - w * 0.55, zc - h * 0.25), (uc + w * 0.55, zc + h * 0.3)], wdt * 1.8, d + 0.01, strike)


def stencil(mb, fr, uc, zc, s, rnd, d=0.0):
    col = rnd.choice([(0.04, 0.04, 0.05), (0.93, 0.93, 0.93), (0.85, 0.1, 0.1)])
    R, r = s * 0.5, s * 0.2
    outer = [(uc + R * math.cos(math.pi / 2 + 2 * math.pi * i / 5), zc + R * math.sin(math.pi / 2 + 2 * math.pi * i / 5)) for i in range(5)]
    inner = [(uc + r * math.cos(math.pi / 2 + math.pi / 5 + 2 * math.pi * i / 5), zc + r * math.sin(math.pi / 2 + math.pi / 5 + 2 * math.pi * i / 5))
             for i in range(5)]
    mb.face([fr.p(u, z, d + 0.006) for u, z in inner], PAINTED, col, fr.N)
    for i in range(5):                                   # star points as triangles (no concave faces)
        a, b = inner[i - 1], inner[i]
        mb.face([fr.p(*a, d + 0.006), fr.p(*b, d + 0.006), fr.p(*outer[i], d + 0.006)], PAINTED, col, fr.N)
    if mb.lod == 0:                                      # stencil bars (abstract, no letters)
        for k in range(3):
            u0 = uc - s * 0.5 + k * s * 0.36
            mb.face([fr.p(u0, zc - s * 0.72, d + 0.006), fr.p(u0 + s * 0.28, zc - s * 0.72, d + 0.006),
                     fr.p(u0 + s * 0.28, zc - s * 0.62, d + 0.006), fr.p(u0, zc - s * 0.62, d + 0.006)], PAINTED, col, fr.N)


def tag(mb, fr, uc, zc, w, h, rnd, d=0.0, kind=None):
    """Spray-paint piece inside a w x h box centred (uc, zc); partial coverage, varied mix per seed."""
    if mb.lod == 2:
        return
    kind = kind or rnd.choice(["throwup", "throwup", "tag", "crossed", "mix", "stencil_tag"])
    sz = rnd.uniform(0.7, 1.0)
    w2, h2 = w * sz, h * sz
    uc += rnd.uniform(-1, 1) * (w - w2) / 2
    if kind == "throwup":
        throwup(mb, fr, uc, zc, w2, h2, rnd, d)
    elif kind in ("tag", "crossed"):
        tag_stroke(mb, fr, uc, zc, w2 * 0.85, h2 * 0.5, rnd, d, crossed=kind == "crossed")
    elif kind == "mix":
        throwup(mb, fr, uc - w2 * 0.2, zc, w2 * 0.6, h2 * 0.85, rnd, d)
        tag_stroke(mb, fr, uc + w2 * 0.33, zc + h2 * 0.2, w2 * 0.3, h2 * 0.25, rnd, d + 0.02, crossed=rnd.random() < 0.5)
    else:
        stencil(mb, fr, uc - w2 * 0.3, zc, min(h2 * 0.6, w2 * 0.3), rnd, d)
        tag_stroke(mb, fr, uc + w2 * 0.15, zc - h2 * 0.1, w2 * 0.5, h2 * 0.35, rnd, d)
REGISTRY = []


def reg(area, folder, name, fn, budget, **kw):
    REGISTRY.append(dict(area=area, folder=folder, name=name, fn=fn, budget=budget, kw=kw))


def piers(mb, x0, x1, y0, y1, h, step, mat, tint, w=0.45):
    n = max(1, int(round((x1 - x0) / step)))
    for k in range(n + 1):
        x = x0 + (x1 - x0) * k / n
        wbox(mb, x - w / 2, x + w / 2, y0 - 0.06, y1 + 0.06, 0.0, h, mat, tint, skip=("-z",))


# ================================================================ A6 North End

def graffiti_wall(mb, *, L=10.0, H=2.4, seed=1):
    """2.4 m estate boundary wall, brick piers every 2.5 m, concrete coping, big tags both faces."""
    rnd = random.Random(seed)
    t = 0.35
    x0, x1 = -L / 2, L / 2
    wbox(mb, x0, x1, -t / 2, t / 2, 0.0, H, BRICK, BRICK_T, skip=("-z",))
    if mb.lod < 2:
        piers(mb, x0 + 0.2, x1 - 0.2, -t / 2, t / 2, H + 0.12, 2.5, BRICK_BROWN, BRICK_T)
        wbox(mb, x0 - 0.05, x1 + 0.05, -t / 2 - 0.05, t / 2 + 0.05, H, H + 0.08, CONCRETE, CONC_T, skip=("-z",))
    front = Frame((x0, -t / 2, 0), (1, 0, 0))
    back = Frame((x1, t / 2, 0), (-1, 0, 0))
    for fr, n in ((front, 3), (back, 2)):
        for k in range(n):
            tag(mb, fr, L * (k + 0.5) / n, 1.15, L / n * 0.6, 1.6, rnd, d=0.07)   # blobs stay inside the wall ends


def estate_wall(mb, *, L=10.0, seed=2):
    """Low 1.1 m brick wall with galvanised railing on top (estate frontage), one tag each face."""
    rnd = random.Random(seed)
    t, H = 0.3, 1.1
    x0, x1 = -L / 2, L / 2
    wbox(mb, x0, x1, -t / 2, t / 2, 0.0, H, BRICK, BRICK_T, skip=("-z",))
    if mb.lod < 2:
        wbox(mb, x0 - 0.04, x1 + 0.04, -t / 2 - 0.04, t / 2 + 0.04, H, H + 0.07, CONCRETE, CONC_T, skip=("-z",))
        piers(mb, x0 + 0.2, x1 - 0.2, -t / 2, t / 2, H + 0.15, 5.0, BRICK_BROWN, BRICK_T, w=0.4)
    rail_run(mb, (x0 + 0.2, 0, 0), (x1 - 0.2, 0, 0), H + 0.07, 0.9, GALV, (0.35, 0.45, 0.4), spacing=2.5)
    tag(mb, Frame((x0, -t / 2, 0), (1, 0, 0)), L * 0.35, 0.55, 3.0, 0.8, rnd, d=0.05)
    tag(mb, Frame((x1, t / 2, 0), (-1, 0, 0)), L * 0.6, 0.55, 2.6, 0.8, rnd, d=0.05)


def bin_store(mb, *, seed=3):
    """6 x 3 x 2.1 m brick bin store: open-slatted galvanised doors at the front, felt roof, 4 wheelie bins,
    graffiti on the end walls."""
    rnd = random.Random(seed)
    W, D, H, t = 6.0, 3.0, 2.1, 0.25
    x0, x1, y0, y1 = -W / 2, W / 2, -D / 2, D / 2
    wbox(mb, x0, x1, y1 - t, y1, 0.0, H, BRICK, BRICK_T, skip=("-z",))                 # back
    wbox(mb, x0, x0 + t, y0, y1 - t, 0.0, H, BRICK, BRICK_T, skip=("-z", "+y"))      # ends
    wbox(mb, x1 - t, x1, y0, y1 - t, 0.0, H, BRICK, BRICK_T, skip=("-z", "+y"))
    wbox(mb, -0.15, 0.15, y0, y0 + t, 0.0, H, BRICK, BRICK_T, skip=("-z",))          # centre pier
    wbox(mb, x0 - 0.1, x1 + 0.1, y0 - 0.15, y1 + 0.1, H, H + 0.12, FLAT, (0.35, 0.35, 0.37))
    front = Frame((x0, y0, 0), (1, 0, 0))
    if mb.lod == 0:
        for u0, u1 in ((t, W / 2 - 0.15), (W / 2 + 0.15, W - t)):
            fbox(mb, front, u0, u1, 1.75, 1.85, -0.08, -0.02, GALV, (0.55, 0.6, 0.6))
            fbox(mb, front, u0, u1, 0.15, 0.25, -0.08, -0.02, GALV, (0.55, 0.6, 0.6))
            n = 7
            for k in range(n):
                u = u0 + (u1 - u0) * (k + 0.5) / n
                fbox(mb, front, u - 0.05, u + 0.05, 0.15, 1.85, -0.07, -0.03, GALV, (0.55, 0.6, 0.6),
                     skip=("top", "bottom", "back"))
    else:
        fquad(mb, front, t, W - t, 0.15, 1.85, -0.05, GALV, (0.5, 0.55, 0.55))
    if mb.lod < 2:
        cols = [(0.15, 0.2, 0.15), (0.12, 0.12, 0.13), (0.15, 0.25, 0.45), (0.12, 0.12, 0.13)]
        for k in range(4):
            cx = x0 + t + 0.15 + 0.6 + k * 1.3
            wbox(mb, cx - 0.3, cx + 0.3, -0.2, 0.55, 0.0, 1.05, METAL, cols[k], skip=("-z",))
            wbox(mb, cx - 0.33, cx + 0.33, -0.24, 0.58, 1.05, 1.1, METAL, cols[k], skip=("-z",))
    tag(mb, Frame((x0, y1, 0), (0, -1, 0)), D / 2, 1.1, 2.0, 1.2, rnd)
    tag(mb, Frame((x1, y0, 0), (0, 1, 0)), D / 2, 1.1, 2.0, 1.2, rnd)


def playground(mb, *, seed=4):
    """12 x 10 m fenced play area: rubber surface, swings, slide, roundabout; gate gap on the front."""
    rnd = random.Random(seed)
    W, D = 12.0, 10.0
    x0, x1, y0, y1 = -W / 2, W / 2, -D / 2, D / 2
    # raised rubber pad on a 0.22 m concrete edging: clears grass zones and kerbed pavement in any dressing
    S = 0.22
    mb.face([Vector((x0, y0, S)), Vector((x1, y0, S)), Vector((x1, y1, S)), Vector((x0, y1, S))],
            PAINTED, (0.7, 0.3, 0.22), ZUP)
    e = 0.15
    for bx in ((x0 - e, x1 + e, y0 - e, y0), (x0 - e, x1 + e, y1, y1 + e), (x0 - e, x0, y0, y1), (x1, x1 + e, y0, y1)):
        wbox(mb, *bx, 0.0, S + 0.02, CONCRETE, CONC_T, skip=("-z",))
    fence = (0.15, 0.32, 0.22)
    for a, b in (((x0, y0), (-0.8, y0)), ((0.8, y0), (x1, y0)), ((x1, y0), (x1, y1)), ((x1, y1), (x0, y1)),
                 ((x0, y1), (x0, y0))):
        rail_run(mb, (a[0], a[1], 0), (b[0], b[1], 0), 0.0, 1.1, METAL, fence, spacing=2.4, rails=3 if mb.lod == 0 else 2)
    if mb.lod == 2:
        wbox(mb, -4.5, -0.5, 1.5, 3.5, 0.0, 2.2, METAL, (0.85, 0.3, 0.15), skip=("-z",))   # swing block
        wbox(mb, 2.0, 5.0, -1.0, 3.5, 0.0, 1.5, PAINTED, (0.2, 0.45, 0.85), skip=("-z",))  # slide block
        return
    segs = 6 if mb.lod == 0 else 4
    red = (0.85, 0.25, 0.12)
    # swings: A-frames at both ends, top bar, 2 seats on chains
    for x in (-4.5, -0.5):
        for dy in (-1.0, 1.0):
            cyl(mb, (x, 2.5 + dy, 0), (x, 2.5, 2.2), 0.05, segs, PAINTED, red, cap_b=False)
    cyl(mb, (-4.5, 2.5, 2.2), (-0.5, 2.5, 2.2), 0.06, segs, PAINTED, red)
    for sx in (-3.5, -1.5):
        for dx in (-0.22, 0.22):
            wbox(mb, sx + dx - 0.015, sx + dx + 0.015, 2.485, 2.515, 0.45, 2.2, GALV, (0.6, 0.6, 0.6),
                 skip=("-z", "+z"))
        wbox(mb, sx - 0.25, sx + 0.25, 2.35, 2.65, 0.42, 0.47, METAL, (0.1, 0.1, 0.1))
    # slide: platform on 4 legs, ladder, chute down to the front
    blue, yel = (0.2, 0.45, 0.85), (0.98, 0.8, 0.15)
    for px in (3.0, 4.0):
        for py in (2.5, 3.5):
            wbox(mb, px - 0.05, px + 0.05, py - 0.05, py + 0.05, 0.0, 1.5, METAL, blue, skip=("-z", "+z"))
    wbox(mb, 2.95, 4.05, 2.45, 3.55, 1.5, 1.58, PAINTED, yel)
    if mb.lod == 0:
        for k in range(5):
            z = 0.3 * (k + 1)
            wbox(mb, 3.05, 3.95, 3.55 + 0.25 * (5 - k) - 0.02, 3.55 + 0.25 * (5 - k) + 0.02, z - 0.03, z + 0.01,
                 METAL, blue)
    chute = Frame((3.1, 2.45, 1.55), (0, -1, 0))
    mb.face([Vector((3.1, 2.45, 1.55)), Vector((3.9, 2.45, 1.55)), Vector((3.9, -0.6, 0.25)), Vector((3.1, -0.6, 0.25))],
            PAINTED, yel, Vector((0, 0.39, 0.92)))
    for x in (3.05, 3.95):
        mb.face([Vector((x, 2.45, 1.55)), Vector((x, -0.6, 0.25)), Vector((x, -0.6, 0.45)), Vector((x, 2.45, 1.75))],
                PAINTED, blue, Vector((1 if x > 3.5 else -1, 0, 0)))
    # roundabout
    cyl(mb, (-2.0, -2.0, 0.22), (-2.0, -2.0, 0.4), 1.3, 10 if mb.lod == 0 else 6, PAINTED, (0.2, 0.4, 0.9),
        cap_b=True, smooth=False)
    if mb.lod == 0:
        cyl(mb, (-2.0, -2.0, 0.4), (-2.0, -2.0, 1.1), 0.05, 4, PAINTED, red)
        for k in range(3):
            a = 2 * math.pi * k / 3
            cyl(mb, (-2.0, -2.0, 1.05), (-2.0 + 1.1 * math.cos(a), -2.0 + 1.1 * math.sin(a), 0.95), 0.03, 4, PAINTED, red)
    # bench + bin by the gate
    wbox(mb, 1.4, 3.2, -4.6, -4.2, 0.42, 0.48, WOOD, (0.45, 0.3, 0.18))
    wbox(mb, 1.5, 1.6, -4.55, -4.25, 0.0, 0.42, METAL, (0.12, 0.12, 0.12), skip=("-z",))
    wbox(mb, 3.0, 3.1, -4.55, -4.25, 0.0, 0.42, METAL, (0.12, 0.12, 0.12), skip=("-z",))
    _ = (rnd, TAG_COLS, chute)


PLY = (0.78, 0.64, 0.44)       # plywood boards
CHAR = (0.09, 0.08, 0.08)       # burnt paint
RUST = (0.42, 0.22, 0.12)


def boards(mb, fr, u0, z0, u1, z1, rnd, d=0.03):
    """Plywood over an opening: one sheet + two battens (LOD0), one quad on LOD1+."""
    fbox(mb, fr, u0, u1, z0, z1, 0.0, d, WOOD, PLY, skip=("back",))
    if mb.lod == 0:
        for z in (z0 + (z1 - z0) * 0.25, z0 + (z1 - z0) * 0.7):
            fbox(mb, fr, u0 - 0.05, u1 + 0.05, z, z + 0.1, d, d + 0.03, WOOD, (0.6, 0.48, 0.32), skip=("back",))


def dish(mb, fr, u, z, d=0.0):
    """Satellite dish on a wall bracket at (u, z) of a facade frame."""
    if mb.lod == 2:
        return
    fbox(mb, fr, u - 0.04, u + 0.04, z - 0.05, z + 0.05, d, d + 0.35, METAL, (0.3, 0.3, 0.3), skip=("back",))
    c = fr.p(u, z + 0.05, d + 0.38)
    cyl(mb, c, c + fr.N * 0.08 + Vector((0, 0, 0.03)), 0.32, 8 if mb.lod == 0 else 5, PAINTED, (0.88, 0.88, 0.86),
        r2=0.3, cap_a=True, cap_b=True, smooth=False)


def boarded_house(mb, *, seed=5):
    """North End empty terrace: 5 x 9 m, two floors, slate roof, boarded door and windows, dish, tag.
    Pivot front-left bottom (row module convention), front -y."""
    rnd = random.Random(seed)
    W, D, E = 5.0, 9.0, 6.0
    bt = (0.9, 0.82, 0.76)
    wbox(mb, 0.0, W, 0.0, D, 0.0, E, BRICK, bt, skip=("-z", "+z"))
    # roof: ridge along x at mid depth
    R = E + 2.4
    for a, b, n in (((0, -0.25), (0, D / 2), (0, -0.94, 0.34)), ((0, D + 0.25), (0, D / 2), (0, 0.94, 0.34))):
        mb.face([Vector((-0.05, a[1], E - 0.08)), Vector((W + 0.05, a[1], E - 0.08)), Vector((W + 0.05, b[1], R)),
                 Vector((-0.05, b[1], R))], SLATE, (0.75, 0.75, 0.78), Vector(n))
    for x, s in ((0.0, -1), (W, 1)):
        mb.face([Vector((x, 0, E)), Vector((x, D, E)), Vector((x, D / 2, R))], BRICK, bt, Vector((s, 0, 0)))
    if mb.lod < 2:
        chimney(mb, W - 0.9, W - 0.1, D / 2 - 0.4, D / 2 + 0.4, R - 0.6, R + 1.1, brick_tint=bt, pots=1)
    fr = Frame((0, 0, 0), (1, 0, 0))
    boards(mb, fr, 0.5, 0.0, 1.5, 2.1, rnd)                 # door 2.1 m
    boards(mb, fr, 2.3, 0.9, 4.3, 2.4, rnd)                 # bay window
    boards(mb, fr, 0.6, 3.6, 1.8, 5.1, rnd)
    boards(mb, fr, 2.9, 3.6, 4.2, 5.1, rnd)
    if mb.lod < 2:
        fbox(mb, fr, 0.0, W, 2.75, 2.9, 0.0, 0.05, STONE, (0.8, 0.78, 0.72), skip=("back",))   # string course
    dish(mb, fr, 2.3, 5.4)
    tag(mb, fr, 3.3, 1.65, 2.0, 1.2, rnd, d=0.07)


def corner_bookies(mb, *, seed=6):
    """Corner betting shop (front, -y) + takeaway (left end, -x): 10 x 10 m, two floors, flat roof + parapet.
    No lettering: fascia colours only. Pivot front-left bottom."""
    rnd = random.Random(seed)
    W, D, E = 10.0, 10.0, 6.2
    bt = (0.92, 0.86, 0.8)
    wbox(mb, 0.0, W, 0.0, D, 0.0, E, BRICK, bt, skip=("-z",))
    if mb.lod < 2:
        for bx in ((-0.1, W + 0.1, -0.1, 0.25), (-0.1, 0.25, -0.1, D + 0.1), (W - 0.25, W + 0.1, -0.1, D + 0.1),
                   (-0.1, W + 0.1, D - 0.25, D + 0.1)):
            wbox(mb, *bx, E, E + 0.35, CONCRETE, CONC_T, skip=("-z",))
    front = Frame((0, 0, 0), (1, 0, 0))
    left = Frame((0, D, 0), (0, -1, 0))
    for fr, L, fascia, door_u in ((front, W, (0.05, 0.3, 0.16), 8.0), (left, D, (0.8, 0.12, 0.08), 1.0)):
        fbox(mb, fr, 0.0, L, 3.0, 3.75, 0.0, 0.18, SIGN, fascia, skip=("back",))             # fascia board
        fquad(mb, fr, 0.4, L - 0.4, 0.5, 2.8, 0.02, GLASS, (0.35, 0.4, 0.42))                 # shop glass
        fbox(mb, fr, door_u - 0.5, door_u + 0.5, 0.0, 2.1, 0.0, 0.04, METAL, (0.15, 0.15, 0.16), skip=("back",))
        if mb.lod == 0:
            fbox(mb, fr, 0.0, L, 0.0, 0.5, 0.0, 0.08, PAINTED, fascia, skip=("back",))         # stall riser
            for k in range(3):
                u = L * (k + 0.5) / 3
                fquad(mb, fr, u - 0.6, u + 0.6, 4.3, 5.6, 0.01, GLASS, (0.25, 0.28, 0.3))     # upstairs windows
        else:
            fquad(mb, fr, 0.6, L - 0.6, 4.3, 5.6, 0.01, GLASS, (0.25, 0.28, 0.3))
    if mb.lod < 2:
        fbox(mb, left, 3.0, 5.0, 2.2, 2.75, 0.02, 0.06, LIGHT, (1.0, 0.85, 0.4), skip=("back",))   # lit menu board
        fbox(mb, front, 0.6, 6.4, 2.15, 2.8, 0.02, 0.04, PAINTED, (0.12, 0.35, 0.18), skip=("back",))  # papered window
    dish(mb, front, 8.8, 5.0)
    tag(mb, Frame((W, D, 0), (-1, 0, 0)), 5.0, 1.4, 3.0, 1.4, rnd)


def wall_dish(mb, *, seed=7):
    """Satellite dish for any facade: pivot on the ground at the wall line, dish 5.2 m up, sticks out to -y."""
    dish(mb, Frame((0, 0, 0), (1, 0, 0)), 0.0, 5.2)


def graffiti_decal(mb, *, seed=8, kind="throwup", W=3.0, H=1.6, zc=1.25):
    """Spray paint for any wall, garage door or shutter: pivot on the ground at the wall line, W x H around zc,
    2 cm proud. Variants: throw-up, crossed-out tags, stencil + tag, throw-up + tag."""
    rnd = random.Random(seed)
    tag(mb, Frame((-W / 2, 0, 0), (1, 0, 0)), W / 2, zc, W, H, rnd, d=0.02, kind=kind)


def chain_link(mb, *, L=5.0, H=2.0, seed=9):
    """5 m chain-link section: galvanised posts, top rail, wire as a coarse grid of thin strips. Bottom centre."""
    fr = Frame((-L / 2, 0, 0), (1, 0, 0))
    g = (0.55, 0.58, 0.56)
    for u in (0.0, L):
        fbox(mb, fr, u - 0.04, u + 0.04, 0.0, H + 0.05, -0.04, 0.04, GALV, g, skip=("bottom",))
    fbox(mb, fr, 0.0, L, H - 0.04, H, -0.025, 0.025, GALV, g, skip=("left", "right"))
    if mb.lod == 2:
        fquad(mb, fr, 0.0, L, 0.0, H, 0.0, GALV, (0.45, 0.48, 0.46))
        return
    n = 12 if mb.lod == 0 else 5
    for k in range(1, n):
        u = L * k / n
        fbox(mb, fr, u - 0.012, u + 0.012, 0.05, H - 0.04, -0.01, 0.01, GALV, g, skip=("top", "bottom", "back"))
    for z in ((0.4, 0.9, 1.4) if mb.lod == 0 else (1.0,)):
        fbox(mb, fr, 0.0, L, z, z + 0.025, -0.01, 0.01, GALV, g, skip=("left", "right", "back"))


def burnt_car(mb, *, seed=10):
    """Burnt-out hatchback on its rims, 4.2 m long along y (front -y, like the kit vehicles). Bottom centre."""
    rnd = random.Random(seed)
    L, Wd = 4.2, 1.72
    tints = [CHAR, RUST, (0.2, 0.17, 0.15)]
    wbox(mb, -Wd / 2, Wd / 2, -L / 2, L / 2, 0.22, 0.85, METAL, rnd.choice(tints))
    # cabin with empty window holes (dark insides)
    wbox(mb, -0.78, 0.78, -0.6, 1.3, 0.85, 1.38, METAL, CHAR, skip=("-z",))
    if mb.lod < 2:
        for x, s in ((-0.79, -1), (0.79, 1)):
            mb.face([Vector((x, -0.45, 0.92)), Vector((x, 1.15, 0.92)), Vector((x, 1.15, 1.3)), Vector((x, -0.45, 1.3))],
                    METAL, (0.02, 0.02, 0.02), Vector((s, 0, 0)))
        wbox(mb, -0.9, 0.9, -L / 2 - 0.05, -L / 2 + 0.25, 0.3, 0.55, METAL, RUST)          # bumper
    segs = 8 if mb.lod == 0 else 5
    if mb.lod < 2:
        for x in (-Wd / 2 - 0.02, Wd / 2 + 0.02):
            for y in (-1.3, 1.3):
                cyl(mb, (x, y, 0.3), (x + (0.12 if x > 0 else -0.12), y, 0.3), 0.3, segs, METAL, RUST, cap_b=True,
                    smooth=False)
    if mb.lod == 0:   # soot on the ground
        mb.face([Vector((-1.4, -2.6, 0.02)), Vector((1.4, -2.6, 0.02)), Vector((1.4, 2.6, 0.02)), Vector((-1.4, 2.6, 0.02))],
                FLAT, (0.08, 0.08, 0.08), ZUP)


def goalposts(mb, *, seed=11):
    """Kids' goal 3.66 x 1.83 m, white frame, back stanchions, net as a few strips. Mouth faces -y. Bottom centre."""
    w = (0.95, 0.95, 0.93)
    segs = 6 if mb.lod == 0 else 4
    for x in (-1.83, 1.83):
        cyl(mb, (x, 0, 0), (x, 0, 1.83), 0.05, segs, PAINTED, w, cap_b=False)
        cyl(mb, (x, 0, 1.83), (x, 1.1, 0.0), 0.03, 4, PAINTED, w, cap_b=False)
    cyl(mb, (-1.88, 0, 1.83), (1.88, 0, 1.83), 0.05, segs, PAINTED, w)
    if mb.lod == 0:
        for k in range(1, 6):
            x = -1.83 + 3.66 * k / 6
            mb.face([Vector((x - 0.01, 0.02, 1.8)), Vector((x + 0.01, 0.02, 1.8)), Vector((x + 0.01, 1.1, 0.02)),
                     Vector((x - 0.01, 1.1, 0.02))], FABRIC, (0.85, 0.85, 0.85), Vector((0, -0.85, -0.5)))


def car_park_bays(mb, *, n=6, seed=12):
    """n parking bays 2.5 x 5 m side by side along x, open to -y (aisle), white lines 2 cm proud of a 4 cm yard.
    Bottom centre. Walkable: no footprint in Unity."""
    W, D, t, z = 2.5 * n, 5.0, 0.1, 0.065
    x0 = -W / 2

    def strip(a0, a1, b0, b1):
        mb.face([Vector((a0, b0, z)), Vector((a1, b0, z)), Vector((a1, b1, z)), Vector((a0, b1, z))], PAINTED,
                (0.95, 0.95, 0.92), ZUP)
    for k in range(n + 1):
        x = x0 + 2.5 * k
        strip(x - t / 2, x + t / 2, -D / 2, D / 2)
    strip(x0, x0 + W, D / 2 - t, D / 2)


# ================================================================ A7 East Docks

HULL = (0.12, 0.2, 0.32)
ANTIFOUL = (0.55, 0.12, 0.1)
CREAM = (0.92, 0.9, 0.84)


def gatehouse(mb, *, seed=21):
    """Dock gate hut 4 x 3 x 2.8 m with a window band and a raised barrier arm (walkable). Bottom centre, front -y."""
    W, D, H = 4.0, 3.0, 2.8
    wbox(mb, -W / 2, W / 2, -D / 2, D / 2, 0.0, H, PAINTED, CREAM, skip=("-z",))
    wbox(mb, -W / 2 - 0.15, W / 2 + 0.15, -D / 2 - 0.15, D / 2 + 0.15, H, H + 0.15, METAL, (0.2, 0.25, 0.3))
    fr = Frame((-W / 2, -D / 2, 0), (1, 0, 0))
    fquad(mb, fr, 0.3, W - 0.3, 1.1, 2.2, 0.01, GLASS, (0.3, 0.36, 0.4))
    fquad(mb, Frame((W / 2, -D / 2, 0), (0, 1, 0)), 0.4, D - 0.4, 1.1, 2.2, 0.01, GLASS, (0.3, 0.36, 0.4))
    fbox(mb, Frame((-W / 2, D / 2, 0), (0, -1, 0)), 0.8, 1.8, 0.0, 2.1, 0.0, 0.04, METAL, (0.2, 0.3, 0.45), skip=("back",))
    # barrier post + arm raised at ~75 deg, red/white bands
    wbox(mb, W / 2 + 0.4, W / 2 + 0.7, -D / 2 - 0.3, -D / 2, 0.0, 1.0, METAL, (0.85, 0.15, 0.1), skip=("-z",))
    if mb.lod < 2:
        a = math.radians(75)
        base = Vector((W / 2 + 0.55, -D / 2 - 0.15, 1.0))
        for k in range(4):
            p0 = base + Vector((math.cos(a), 0, math.sin(a))) * (1.3 * k)
            p1 = base + Vector((math.cos(a), 0, math.sin(a))) * (1.3 * (k + 1))
            cyl(mb, p0, p1, 0.05, 4, PAINTED, (0.9, 0.1, 0.08) if k % 2 == 0 else (0.95, 0.95, 0.95), cap_b=k == 3,
                smooth=False)


def cargo_ship(mb, *, seed=22):
    """Coaster ~60 m, moored (visual only). Pivot at the waterline, long axis x, bow +x. Hull -1.5..+4.0, bridge at the stern."""
    rnd = random.Random(seed)
    L, B = 27.0, 6.0
    wbox(mb, -L, L, -B, B, 1.0, 4.0, METAL, HULL, skip=("-x", "+x"))
    wbox(mb, -L, L, -B, B, -1.5, 1.0, METAL, ANTIFOUL, skip=("-x", "+x", "-z"))
    # bow wedge and flat transom
    for z0, z1, t in ((-1.5, 1.0, ANTIFOUL), (1.0, 4.0, HULL)):
        mb.face([Vector((L, -B, z0)), Vector((L + 4, 0, z0)), Vector((L + 4, 0, z1)), Vector((L, -B, z1))], METAL, t,
                Vector((0.83, -0.55, 0)))
        mb.face([Vector((L + 4, 0, z0)), Vector((L, B, z0)), Vector((L, B, z1)), Vector((L + 4, 0, z1))], METAL, t,
                Vector((0.83, 0.55, 0)))
        mb.face([Vector((-L, B, z0)), Vector((-L, -B, z0)), Vector((-L, -B, z1)), Vector((-L, B, z1))], METAL, t,
                Vector((-1, 0, 0)))
    mb.face([Vector((L, -B, 4.0)), Vector((L + 4, 0, 4.0)), Vector((L, B, 4.0))], PAINTED, (0.45, 0.2, 0.15), ZUP)
    mb.face([Vector((-L, -B, 4.0)), Vector((L, -B, 4.0)), Vector((L, B, 4.0)), Vector((-L, B, 4.0))], PAINTED,
            (0.45, 0.2, 0.15), ZUP)
    # hatches with a few containers on top
    for k in range(4):
        x0 = -14 + k * 9.5
        wbox(mb, x0, x0 + 8.5, -4.6, 4.6, 4.0, 4.9, METAL, (0.25, 0.3, 0.35), skip=("-z",))
        if mb.lod < 2 and k in (1, 3):
            col = rnd.choice([(0.2, 0.35, 0.6), (0.75, 0.3, 0.12), (0.3, 0.45, 0.3)])
            wbox(mb, x0 + 0.2, x0 + 6.3, -2.4, 0.0, 4.9, 7.5, METAL, col, skip=("-z",))
    # stern house, bridge, funnel
    wbox(mb, -L + 1, -L + 10, -5.0, 5.0, 4.0, 10.0, PAINTED, CREAM, skip=("-z",))
    wbox(mb, -L + 6, -L + 10.5, -6.0, 6.0, 10.0, 12.2, PAINTED, CREAM, skip=("-z",))
    fquad(mb, Frame((-L + 10.5, -6.0, 0), (0, 1, 0)), 0.5, 11.5, 10.6, 11.7, 0.01, GLASS, (0.15, 0.2, 0.25))
    if mb.lod < 2:
        cyl(mb, (-L + 3.5, 0, 10.0), (-L + 3.5, 0, 14.0), 1.0, 8 if mb.lod == 0 else 5, PAINTED, (0.85, 0.75, 0.1),
            smooth=False)
        cyl(mb, (L - 1, 0, 4.0), (L - 1, 0, 11.0), 0.15, 4, METAL, (0.8, 0.8, 0.8))     # foremast


def tug(mb, *, seed=23):
    """Harbour tug 12 m, pivot at the waterline, bow +x. Visual only."""
    L, B = 5.0, 2.2
    wbox(mb, -L, L, -B, B, -1.0, 1.4, METAL, (0.12, 0.12, 0.13), skip=("-x", "+x", "-z"))
    mb.face([Vector((L, -B, -1.0)), Vector((L + 1.6, 0, -1.0)), Vector((L + 1.6, 0, 1.6)), Vector((L, -B, 1.4))], METAL,
            (0.12, 0.12, 0.13), Vector((0.8, -0.6, 0)))
    mb.face([Vector((L + 1.6, 0, -1.0)), Vector((L, B, -1.0)), Vector((L, B, 1.4)), Vector((L + 1.6, 0, 1.6))], METAL,
            (0.12, 0.12, 0.13), Vector((0.8, 0.6, 0)))
    mb.face([Vector((-L, B, -1.0)), Vector((-L, -B, -1.0)), Vector((-L, -B, 1.4)), Vector((-L, B, 1.4))], METAL,
            (0.12, 0.12, 0.13), Vector((-1, 0, 0)))
    mb.face([Vector((-L, -B, 1.4)), Vector((L, -B, 1.4)), Vector((L + 1.6, 0, 1.6)), Vector((L, B, 1.4)),
             Vector((-L, B, 1.4))], PAINTED, (0.35, 0.3, 0.25), ZUP)
    wbox(mb, -1.5, 2.5, -1.6, 1.6, 1.4, 3.4, PAINTED, (0.85, 0.2, 0.12), skip=("-z",))
    wbox(mb, 0.0, 2.6, -1.4, 1.4, 3.4, 4.6, PAINTED, CREAM, skip=("-z",))
    fquad(mb, Frame((2.6, -1.4, 0), (0, 1, 0)), 0.2, 2.6, 3.8, 4.4, 0.01, GLASS, (0.15, 0.2, 0.25))
    if mb.lod < 2:
        cyl(mb, (-0.8, 0, 3.4), (-0.8, 0, 5.4), 0.45, 6, PAINTED, (0.1, 0.1, 0.1), smooth=False)
        cyl(mb, (-L, -B - 0.15, 0.8), (L, -B - 0.15, 0.8), 0.25, 6, FABRIC, (0.12, 0.12, 0.12), smooth=False)   # fender
        cyl(mb, (-L, B + 0.15, 0.8), (L, B + 0.15, 0.8), 0.25, 6, FABRIC, (0.12, 0.12, 0.12), smooth=False)


def rail_wagon(mb, *, seed=24):
    """Covered goods van 12 m long along x on two bogies, wheels on the rail top (z 0). Bottom centre."""
    rnd = random.Random(seed)
    col = rnd.choice([(0.45, 0.2, 0.12), (0.3, 0.32, 0.36), (0.25, 0.35, 0.3)])
    wbox(mb, -6.0, 6.0, -1.4, 1.4, 1.2, 3.9, METAL, col, skip=("-z",))
    wbox(mb, -6.3, 6.3, -1.2, 1.2, 0.9, 1.2, METAL, (0.1, 0.1, 0.1))
    if mb.lod < 2:
        fbox(mb, Frame((-1.5, -1.4, 0), (1, 0, 0)), 0.0, 3.0, 1.3, 3.6, 0.0, 0.05, METAL, (0.8, 0.8, 0.78),
             skip=("back",))   # sliding door panel
        for bx in (-4.0, 4.0):
            wbox(mb, bx - 1.3, bx + 1.3, -1.0, 1.0, 0.35, 0.9, METAL, (0.08, 0.08, 0.08))
            if mb.lod == 0:
                for wx in (bx - 0.9, bx + 0.9):
                    for wy in (-0.72, 0.72):
                        cyl(mb, (wx, wy - 0.05, 0.45), (wx, wy + 0.05, 0.45), 0.45, 8, METAL, (0.15, 0.15, 0.15),
                            cap_a=True, smooth=False)


def mooring_bollard(mb, *, seed=25):
    """Cast-iron mooring bollard, 0.6 m high. Bottom centre."""
    s = 8 if mb.lod == 0 else 5
    cyl(mb, (0, 0, 0), (0, 0, 0.45), 0.22, s, METAL, (0.1, 0.1, 0.11), smooth=False)
    cyl(mb, (0, 0, 0.45), (0, 0, 0.6), 0.32, s, METAL, (0.1, 0.1, 0.11), smooth=False)


def pallet_stack(mb, *, seed=26):
    """Two pallets of crates side by side, 2.6 x 1.2 x ~1.5 m. Bottom centre."""
    rnd = random.Random(seed)
    for x0 in (-1.3, 0.1):
        h = rnd.uniform(1.0, 1.6)
        wbox(mb, x0, x0 + 1.2, -0.5, 0.5, 0.0, 0.15, WOOD, (0.6, 0.48, 0.3))
        wbox(mb, x0 + 0.05, x0 + 1.15, -0.45, 0.45, 0.15, h, WOOD if rnd.random() < 0.6 else FABRIC,
             rnd.choice([(0.7, 0.55, 0.35), (0.25, 0.35, 0.55), (0.85, 0.85, 0.82)]), skip=("-z",))


def floodlight(mb, *, seed=27):
    """18 m yard floodlight mast with a 4-lamp head facing -y. Bottom centre."""
    cyl(mb, (0, 0, 0), (0, 0, 18.0), 0.22, 6 if mb.lod == 0 else 4, GALV, (0.6, 0.62, 0.6), r2=0.12, smooth=False)
    wbox(mb, -1.2, 1.2, -0.3, 0.1, 17.6, 18.4, METAL, (0.2, 0.2, 0.2))
    if mb.lod < 2:
        for x in (-0.8, -0.27, 0.27, 0.8):
            fquad(mb, Frame((x - 0.22, -0.31, 0), (1, 0, 0)), 0.0, 0.44, 17.7, 18.3, 0.0, LIGHT, (1.0, 0.95, 0.85))


def forklift(mb, *, seed=28):
    """Yard forklift, 3 m long along y (forks -y), yellow. Bottom centre."""
    y = (0.95, 0.72, 0.1)
    wbox(mb, -0.6, 0.6, -0.6, 1.6, 0.3, 1.3, PAINTED, y)
    wbox(mb, -0.55, 0.55, 1.2, 1.7, 0.3, 1.5, METAL, (0.2, 0.2, 0.2))                    # counterweight
    for x in (-0.55, 0.5):
        wbox(mb, x, x + 0.05, -0.3, 1.0, 1.3, 2.3, METAL, (0.15, 0.15, 0.15))               # cab posts
    wbox(mb, -0.6, 0.6, -0.35, 1.05, 2.3, 2.38, METAL, (0.15, 0.15, 0.15))
    wbox(mb, -0.45, 0.45, -0.75, -0.6, 0.1, 2.6, METAL, (0.2, 0.2, 0.2))                    # mast
    for x in (-0.35, 0.25):
        wbox(mb, x, x + 0.1, -1.9, -0.6, 0.1, 0.16, METAL, (0.25, 0.25, 0.25))              # forks
    if mb.lod < 2:
        for wy in (-0.3, 1.2):
            for x in (-0.62, 0.62):
                cyl(mb, (x - 0.1 * (1 if x > 0 else -1), wy, 0.3), (x, wy, 0.3), 0.3, 6, METAL, (0.08, 0.08, 0.08),
                    cap_b=True, smooth=False)


# ================================================================ A8 Old Town

LIMESTONE = (0.86, 0.8, 0.68)
OAK = (0.16, 0.11, 0.08)
LIMEWASH_T = (0.95, 0.92, 0.84)


def gable_roof(mb, x0, x1, y0, y1, eave, ridge, mat=SLATE, tint=(0.62, 0.62, 0.66), wall_mat=None, wall_tint=None, o=0.3):
    """Ridge along x at mid depth; gable ends (wall material) at x0/x1."""
    ym = (y0 + y1) / 2
    for a, n in ((y0 - o, (0, -1, 1)), (y1 + o, (0, 1, 1))):
        mb.face([Vector((x0 - o, a, eave - 0.1)), Vector((x1 + o, a, eave - 0.1)), Vector((x1 + o, ym, ridge)),
                 Vector((x0 - o, ym, ridge))], mat, tint, Vector(n).normalized())
    if wall_mat:
        for x, s in ((x0, -1), (x1, 1)):
            mb.face([Vector((x, y0, eave)), Vector((x, y1, eave)), Vector((x, ym, ridge))], wall_mat, wall_tint,
                    Vector((s, 0, 0)))


def lancets(mb, fr, us, z0, z1, w=0.7):
    for u in us:
        fquad(mb, fr, u - w / 2, u + w / 2, z0, z1, 0.02, GLASS, (0.12, 0.14, 0.18))
        if mb.lod == 0:
            mb.face([fr.p(u - w / 2, z1, 0.02), fr.p(u + w / 2, z1, 0.02), fr.p(u, z1 + w * 0.6, 0.02)], GLASS,
                    (0.12, 0.14, 0.18), fr.N)


def church_stmarks(mb, *, seed=31):
    """St Mark's (A8's own church, on the St Mary's footprints so the greybox stays): west tower 6.5 m square,
    17 m to the parapet + broach spire to 31 m; nave 17.5 x 11.5 m; lower chancel; south porch.
    Frame = Unity area-local (x, z) at yaw 0: pivot at the footprint origin, front (south) -y."""
    st = LIMESTONE
    # tower + spire
    wbox(mb, 0.0, 6.5, 2.5, 9.0, 0.0, 17.0, STONE, st, skip=("-z",))
    if mb.lod < 2:
        for z in (6.0, 11.5):
            wbox(mb, -0.1, 6.6, 2.4, 9.1, z, z + 0.25, STONE, (0.78, 0.72, 0.6), skip=("-z",))
        for fr, L in ((Frame((0, 2.5, 0), (1, 0, 0)), 6.5), (Frame((0, 9.0, 0), (0, -1, 0)), 6.5),
                      (Frame((6.5, 9.0, 0), (-1, 0, 0)), 6.5)):
            lancets(mb, fr, (L / 2 - 1.0, L / 2 + 1.0), 13.2, 15.2, 0.6)    # belfry openings
        lancets(mb, Frame((0, 2.5, 0), (1, 0, 0)), (3.25,), 3.0, 7.5, 1.4)   # west window (south face)
    c = Vector((3.25, 5.75, 17.0))
    corners = [Vector((0.0, 2.5, 17.0)), Vector((6.5, 2.5, 17.0)), Vector((6.5, 9.0, 17.0)), Vector((0.0, 9.0, 17.0))]
    tip = c + Vector((0, 0, 14.0))
    for i in range(4):
        a, b = corners[i], corners[(i + 1) % 4]
        n = (b - a).cross(tip - a).normalized()
        mb.face([a, b, tip], SLATE, (0.45, 0.47, 0.5), n)
    # nave with buttresses and lancets, steep roof
    wbox(mb, 6.5, 24.0, 0.0, 11.5, 0.0, 7.0, STONE, st, skip=("-z", "-x"))
    gable_roof(mb, 6.5, 24.0, 0.0, 11.5, 7.0, 13.0, wall_mat=STONE, wall_tint=st)
    south = Frame((6.5, 0.0, 0), (1, 0, 0))
    north = Frame((24.0, 11.5, 0), (-1, 0, 0))
    lancets(mb, south, (5.0, 9.0, 13.5, 16.0), 2.2, 5.6)
    lancets(mb, north, (2.5, 6.5, 10.5, 14.5), 2.2, 5.6)
    if mb.lod < 2:
        for u in (3.2, 7.2, 11.2, 15.2):
            fbox(mb, south, u - 0.3, u + 0.3, 0.0, 5.5, 0.0, 0.7, STONE, (0.8, 0.74, 0.62), skip=("back",))
    # chancel
    wbox(mb, 24.0, 30.0, 2.0, 9.5, 0.0, 6.0, STONE, st, skip=("-z", "-x"))
    gable_roof(mb, 24.0, 30.0, 2.0, 9.5, 6.0, 10.0, wall_mat=STONE, wall_tint=st, o=0.2)
    lancets(mb, Frame((30.0, 2.0, 0), (0, 1, 0)), (2.6, 3.75, 4.9), 2.0, 5.2, 0.6)   # east window
    # south porch (door 2.1 m in a 3.6 m porch)
    wbox(mb, 8.7, 12.3, -3.0, 0.0, 0.0, 3.6, STONE, st, skip=("-z",))
    gable_roof(mb, 8.7, 12.3, -3.0, 0.0, 3.6, 5.4, wall_mat=None, o=0.15)
    fbox(mb, Frame((8.7, -3.0, 0), (1, 0, 0)), 1.25, 2.35, 0.0, 2.4, -0.05, 0.02, METAL, (0.08, 0.08, 0.08),
         skip=("back",))


def timber_frame(mb, fr, L, z0, z1, d, rnd):
    """Close-studding + a mid rail in dark oak on a limewashed panel (LOD0/1)."""
    if mb.lod == 2:
        return
    step = 0.6 if mb.lod == 0 else 1.2
    n = int(L / step)
    for k in range(n + 1):
        u = min(L - 0.08, k * L / n)
        fbox(mb, fr, u, u + 0.12, z0, z1, d, d + 0.04, WOOD, OAK, skip=("back", "top", "bottom"))
    for z in (z0, (z0 + z1) / 2, z1 - 0.12):
        fbox(mb, fr, 0.0, L, z, z + 0.12, d, d + 0.05, WOOD, OAK, skip=("back", "left", "right"))


def old_inn(mb, *, seed=32):
    """Coaching inn, 9 m front (south, -y) x 12 m deep, stone ground floor, jettied timber-framed upper floor,
    steep roof, hanging sign (no lettering), door 2.1 m, west end (x 0) on the side street.
    Pivot front-left bottom."""
    rnd = random.Random(seed)
    W, D = 9.0, 12.0
    G, E, J = 3.2, 6.6, 0.45            # ground floor top, eaves, jetty
    wbox(mb, 0.0, W, 0.0, D, 0.0, G, STONE, LIMESTONE, skip=("-z",))
    wbox(mb, -J, W, -J, D, G, E, PAINTED, LIMEWASH_T, skip=("-z",))
    gable_roof(mb, -J, W, -J, D, E, E + 4.2, wall_mat=PAINTED, wall_tint=LIMEWASH_T)
    front = Frame((-J, -J, 0), (1, 0, 0))
    side = Frame((-J, D, 0), (0, -1, 0))
    timber_frame(mb, front, W + J, G, E, 0.0, rnd)
    timber_frame(mb, side, D + J, G, E, 0.0, rnd)
    gf = Frame((0, 0, 0), (1, 0, 0))
    fbox(mb, gf, 3.9, 5.1, 0.0, 2.1, 0.0, 0.05, WOOD, (0.35, 0.08, 0.06), skip=("back",))          # door 2.1 m
    for u0 in (0.7, 6.0):
        fquad(mb, gf, u0, u0 + 2.3, 0.9, 2.4, 0.03, GLASS, (0.55, 0.42, 0.22))                     # warm bar windows
    fquad(mb, Frame((0, D, 0), (0, -1, 0)), 3.0, 6.0, 0.9, 2.4, 0.03, GLASS, (0.55, 0.42, 0.22))
    for k in range(3):
        fquad(mb, front, 1.3 + k * 3.0, 2.5 + k * 3.0, 4.2, 5.6, 0.07, GLASS, (0.18, 0.2, 0.22))
    if mb.lod < 2:
        chimney(mb, W - 1.6, W - 0.6, D * 0.6, D * 0.6 + 1.0, E + 1.5, E + 5.4, brick_tint=(0.85, 0.75, 0.68), pots=2)
        # hanging sign on an iron bracket at the corner (painted board, no text)
        wbox(mb, -J - 1.1, -J, -J - 0.05, -J + 0.05, 3.9, 3.98, METAL, (0.08, 0.08, 0.08))
        wbox(mb, -J - 1.0, -J - 0.2, -J - 0.04, -J + 0.04, 2.7, 3.85, SIGN, (0.6, 0.12, 0.1))
        fbox(mb, gf, 0.3, W - 0.3, 2.65, 3.1, 0.0, 0.1, SIGN, (0.12, 0.2, 0.12), skip=("back",))     # fascia, no text


def stone_front(mb, *, variant=0, seed=33):
    """Old Town stone shop-house, 5 m front x 9 m deep, two floors (6.2 m), slate roof; painted shopfront below,
    two sashes above. Pivot front-left bottom, front -y."""
    W, D, E = 5.0, 9.0, 6.2
    stone = [LIMESTONE, (0.78, 0.74, 0.66), (0.9, 0.86, 0.76)][variant % 3]
    shop = [(0.1, 0.25, 0.4), (0.45, 0.08, 0.1), (0.15, 0.3, 0.2)][variant % 3]
    wbox(mb, 0.0, W, 0.0, D, 0.0, E, STONE, stone, skip=("-z", "+z"))
    gable_roof(mb, 0.0, W, 0.0, D, E, E + 3.0, wall_mat=STONE, wall_tint=stone, o=0.15)
    fr = Frame((0, 0, 0), (1, 0, 0))
    fbox(mb, fr, 0.2, W - 0.2, 0.0, 3.3, 0.0, 0.12, PAINTED, shop, skip=("back",))
    fquad(mb, fr, 0.5, 3.2, 0.7, 2.7, 0.13, GLASS, (0.3, 0.34, 0.36))
    fbox(mb, fr, 3.5, 4.5, 0.0, 2.1, 0.12, 0.14, WOOD, (0.1, 0.1, 0.1), skip=("back",))
    for u in (1.4, 3.6):
        fquad(mb, fr, u - 0.5, u + 0.5, 4.0, 5.6, 0.02, GLASS, (0.2, 0.22, 0.25))
        if mb.lod == 0:
            fbox(mb, fr, u - 0.65, u + 0.65, 3.85, 4.0, 0.0, 0.08, STONE, (0.95, 0.93, 0.88), skip=("back",))
    if mb.lod < 2 and variant % 2 == 0:
        chimney(mb, W - 0.9, W - 0.2, D / 2 - 0.4, D / 2 + 0.4, E + 1.8, E + 3.8, brick_tint=stone, pots=2)


def churchyard_wall(mb, *, seed=34):
    """Dry-stone churchyard wall, 10 m along x, 0.95 m high with a rounded coping; pivot bottom centre."""
    rnd = random.Random(seed)
    n = 5 if mb.lod == 0 else (2 if mb.lod == 1 else 1)
    for k in range(n):
        x0 = -5.0 + k * 10.0 / n
        t = rnd.uniform(-0.04, 0.04)
        wbox(mb, x0, x0 + 10.0 / n, -0.28, 0.28, 0.0, 0.8 + t, STONE, (0.7 + t, 0.66 + t, 0.58), skip=("-z",))
    wbox(mb, -5.05, 5.05, -0.33, 0.33, 0.8, 0.95, STONE, (0.62, 0.6, 0.55), skip=("-z",))


def gravestones(mb, *, seed=35):
    """Cluster of 9 headstones + 1 chest tomb over 6 x 4 m, leaning a little; pivot centre."""
    rnd = random.Random(seed)
    n = 9 if mb.lod == 0 else (5 if mb.lod == 1 else 3)
    for k in range(n):
        cx, cy = -2.4 + (k % 3) * 2.4 + rnd.uniform(-0.3, 0.3), -1.4 + (k // 3) * 1.4
        h = rnd.uniform(0.7, 1.15)
        lean = rnd.uniform(-0.08, 0.08)
        tint = rnd.choice([(0.62, 0.62, 0.6), (0.5, 0.52, 0.5), (0.72, 0.7, 0.64)])
        v = [Vector((cx - 0.32, cy - 0.06, 0.0)), Vector((cx + 0.32, cy - 0.06, 0.0)), Vector((cx + 0.32 + lean, cy - 0.06, h)),
             Vector((cx - 0.32 + lean, cy - 0.06, h))]
        mb.face(v, STONE, tint, Vector((0, -1, 0)))
        mb.face([p + Vector((0, 0.12, 0)) for p in reversed(v)], STONE, tint, Vector((0, 1, 0)))
        mb.face([v[3], v[2], v[2] + Vector((0, 0.12, 0)), v[3] + Vector((0, 0.12, 0))], STONE, tint, Vector((0, 0, 1)))
    if mb.lod < 2:
        wbox(mb, 1.6, 3.4, 1.2, 2.0, 0.0, 0.75, STONE, (0.66, 0.64, 0.58), skip=("-z",))


# ================================================================ A5 Seafront

PASTELS = [(0.95, 0.93, 0.86), (0.78, 0.88, 0.9), (0.95, 0.86, 0.78)]
SEA_GREEN = (0.12, 0.42, 0.4)


def seafront_hotel(mb, *, variant=0, seed=41):
    """Seaside hotel, 10 m front (-y) x 10 m deep, 3 floors (9.3 m) + parapet, painted render, two full-height
    bay windows, a glazed porch canopy over a 2.1 m door and a first-floor balcony rail. Pivot front-left."""
    W, D, H = 10.0, 10.0, 9.3
    col = PASTELS[variant % 3]
    wbox(mb, 0.0, W, 0.0, D, 0.0, H, PAINTED, col, skip=("-z",))
    fr = Frame((0, 0, 0), (1, 0, 0))
    fbox(mb, fr, -0.1, W + 0.1, H, H + 0.8, -0.1, 0.0, PAINTED, (0.97, 0.97, 0.95), skip=("back",))      # parapet
    if mb.lod < 2:
        for u0 in (0.8, 6.6):                                                                      # bays, 2.6 m wide
            fbox(mb, fr, u0, u0 + 2.6, 0.0, 9.0, 0.0, 0.75, PAINTED, (0.97, 0.97, 0.95), skip=("back",))
            for z0 in (0.8, 3.9, 7.0):
                fquad(mb, fr, u0 + 0.25, u0 + 2.35, z0, z0 + 1.6, 0.77, GLASS, (0.2, 0.26, 0.3))
        fbox(mb, fr, 3.9, 6.1, 3.0, 3.12, 0.0, 1.6, PAINTED, (0.97, 0.97, 0.95), skip=("back",))  # balcony
        if mb.lod == 0:
            for u in (4.0, 4.7, 5.4, 6.0):
                fbox(mb, fr, u, u + 0.06, 3.12, 4.1, 1.54, 1.6, METAL, SEA_GREEN, skip=("back",))
            fbox(mb, fr, 3.9, 6.1, 4.05, 4.12, 1.52, 1.62, METAL, SEA_GREEN, skip=("back",))
    else:
        for z0 in (0.8, 3.9, 7.0):
            fquad(mb, fr, 0.8, 9.2, z0, z0 + 1.6, -0.02, GLASS, (0.2, 0.26, 0.3))
    fbox(mb, fr, 4.4, 5.6, 0.0, 2.1, 0.0, 0.03, WOOD, SEA_GREEN, skip=("back",))                  # door 2.1 m
    fbox(mb, fr, 3.6, 6.4, 2.7, 2.85, 0.0, 1.6, GLASS, (0.5, 0.6, 0.62), skip=("back",))         # porch canopy
    if mb.lod < 2:
        for u in (3.75, 6.25):
            fbox(mb, fr, u - 0.06, u + 0.06, 0.0, 2.7, 1.43, 1.55, METAL, SEA_GREEN, skip=("back",))
        fquad(mb, fr, 4.0, 4.8, 3.9, 5.5, -0.02, GLASS, (0.2, 0.26, 0.3))
        fquad(mb, fr, 5.2, 6.0, 7.0, 8.6, -0.02, GLASS, (0.2, 0.26, 0.3))


def chip_kiosk(mb, *, seed=42):
    """Promenade chip kiosk 3 x 2.4 m, 2.6 m high, striped awning over a serving hatch on -y (no text); pivot centre."""
    wbox(mb, -1.5, 1.5, -1.2, 1.2, 0.0, 2.6, PAINTED, (0.96, 0.96, 0.92), skip=("-z",))
    wbox(mb, -1.65, 1.65, -1.35, 1.35, 2.6, 2.75, PAINTED, (0.15, 0.3, 0.55), skip=("-z",))
    fr = Frame((-1.5, -1.2, 0), (1, 0, 0))
    fquad(mb, fr, 0.4, 2.6, 1.0, 2.1, 0.02, GLASS, (0.55, 0.45, 0.25))                            # lit hatch
    fbox(mb, fr, 0.3, 2.7, 0.95, 1.0, 0.0, 0.35, METAL, (0.7, 0.7, 0.7), skip=("back",))         # counter
    n = 6 if mb.lod == 0 else 2
    for k in range(n):
        c = (0.85, 0.15, 0.12) if k % 2 == 0 else (0.97, 0.97, 0.95)
        u0 = 3.0 * k / n
        mb.face([fr.p(u0, 2.45, 0.0), fr.p(u0 + 3.0 / n, 2.45, 0.0), fr.p(u0 + 3.0 / n, 2.05, 0.8), fr.p(u0, 2.05, 0.8)],
                FABRIC, c, Vector((0, -0.45, 0.9)).normalized())


def prom_shelter(mb, *, seed=43):
    """Victorian promenade shelter 6 x 3 m: hipped roof on 6 posts, glazed back screen, bench; pivot centre, open -y."""
    for x in (-2.8, 0.0, 2.8):
        for y in (-1.3, 1.3):
            wbox(mb, x - 0.08, x + 0.08, y - 0.08, y + 0.08, 0.0, 2.6, METAL, SEA_GREEN, skip=("-z",))
    mb.face([Vector((-3.3, -1.8, 2.6)), Vector((3.3, -1.8, 2.6)), Vector((2.2, 0.0, 3.6)), Vector((-2.2, 0.0, 3.6))], SLATE,
            (0.5, 0.52, 0.56), Vector((0, -1, 1)).normalized())
    mb.face([Vector((3.3, 1.8, 2.6)), Vector((-3.3, 1.8, 2.6)), Vector((-2.2, 0.0, 3.6)), Vector((2.2, 0.0, 3.6))], SLATE,
            (0.5, 0.52, 0.56), Vector((0, 1, 1)).normalized())
    for s in (-1, 1):
        mb.face([Vector((3.3 * s, -1.8 * s, 2.6)), Vector((3.3 * s, 1.8 * s, 2.6)), Vector((2.2 * s, 0.0, 3.6))], SLATE,
                (0.5, 0.52, 0.56), Vector((s, 0, 1)).normalized())
    wbox(mb, -2.8, 2.8, 1.25, 1.33, 0.5, 2.3, GLASS, (0.45, 0.55, 0.58), skip=("-z",))
    wbox(mb, -2.6, 2.6, 0.55, 1.2, 0.42, 0.5, WOOD, (0.45, 0.3, 0.18), skip=("-z",))
    if mb.lod < 2:
        wbox(mb, -2.6, 2.6, 1.1, 1.2, 0.5, 1.0, WOOD, (0.45, 0.3, 0.18), skip=("-z",))


def deckchairs(mb, *, seed=44):
    """Six striped deckchairs facing the sea (-y) over 5 x 2.5 m; pivot centre."""
    rnd = random.Random(seed)
    stripes = [(0.85, 0.15, 0.12), (0.15, 0.35, 0.75), (0.15, 0.6, 0.3), (0.95, 0.75, 0.1)]
    n = 6 if mb.lod == 0 else (4 if mb.lod == 1 else 2)
    for k in range(n):
        x, y = -2.0 + (k % 3) * 2.0 + rnd.uniform(-0.2, 0.2), -0.6 + (k // 3) * 1.4
        c = stripes[k % 4]
        mb.face([Vector((x - 0.3, y - 0.5, 0.35)), Vector((x + 0.3, y - 0.5, 0.35)), Vector((x + 0.3, y + 0.25, 0.9)),
                 Vector((x - 0.3, y + 0.25, 0.9))], FABRIC, c, Vector((0, -0.6, 0.8)).normalized())
        if mb.lod < 2:
            for s in (-1, 1):
                wbox(mb, x + s * 0.32 - 0.02, x + s * 0.32 + 0.02, y - 0.55, y + 0.3, 0.0, 0.08, WOOD, (0.6, 0.45, 0.28))


def windbreak_parasol(mb, *, seed=45):
    """4 m striped windbreak (along x, at y +0.8) and a beach parasol; pivot centre."""
    n = 6 if mb.lod == 0 else 3
    for k in range(n):
        c = (0.85, 0.15, 0.12) if k % 2 == 0 else (0.97, 0.97, 0.95)
        x0 = -2.0 + 4.0 * k / n
        mb.face([Vector((x0, 0.8, 0.0)), Vector((x0 + 4.0 / n, 0.8, 0.0)), Vector((x0 + 4.0 / n, 0.8, 1.2)), Vector((x0, 0.8, 1.2))],
                FABRIC, c, Vector((0, -1, 0)))
    cyl(mb, (0.6, -0.4, 0.0), (0.6, -0.4, 2.1), 0.03, 4, METAL, (0.85, 0.85, 0.85), smooth=False)
    segs = 8 if mb.lod == 0 else 6
    tip = Vector((0.6, -0.4, 2.25))
    for i in range(segs):
        a0, a1 = 2 * math.pi * i / segs, 2 * math.pi * (i + 1) / segs
        p0 = Vector((0.6 + 1.1 * math.cos(a0), -0.4 + 1.1 * math.sin(a0), 1.85))
        p1 = Vector((0.6 + 1.1 * math.cos(a1), -0.4 + 1.1 * math.sin(a1), 1.85))
        c = (0.15, 0.35, 0.75) if i % 2 == 0 else (0.97, 0.97, 0.95)
        mb.face([p0, p1, tip], FABRIC, c, (p1 - p0).cross(tip - p0).normalized())


def seawall_corner(mb, *, seed=46):
    """Stone pier at a sea-wall corner: 1.4 m square from the sand (-3 m) to 0.9 m above the promenade, with a
    coping cap and ball finial; pivot at promenade level, centre."""
    wbox(mb, -0.7, 0.7, -0.7, 0.7, -3.0, 0.75, STONE, (0.68, 0.66, 0.6), skip=("-z",))
    wbox(mb, -0.85, 0.85, -0.85, 0.85, 0.75, 0.95, STONE, (0.8, 0.78, 0.72), skip=("-z",))
    if mb.lod < 2:
        cyl(mb, (0, 0, 0.95), (0, 0, 1.45), 0.25, 8 if mb.lod == 0 else 5, STONE, (0.8, 0.78, 0.72), smooth=False)


for _v in range(3):
    reg("A5", "Seafront", f"Seafront_Hotel_W10_{'ABC'[_v]}", seafront_hotel, MODULE, variant=_v)
reg("A5", "Seafront", "Seafront_ChipKiosk", chip_kiosk, (400, 160, 40))
reg("A5", "Seafront", "Seafront_PromShelter", prom_shelter, (400, 200, 100))
reg("A5", "Seafront", "Seafront_Deckchairs", deckchairs, (200, 120, 40))
reg("A5", "Seafront", "Seafront_WindbreakParasol", windbreak_parasol, (200, 100, 40))
reg("A5", "Seafront", "Seafront_SeaWallCorner", seawall_corner, (120, 80, 24))

reg("A8", "OldTown", "OldTown_ChurchyardWall_W10", churchyard_wall, (200, 60, 24))
reg("A8", "OldTown", "OldTown_Gravestones", gravestones, (200, 100, 40))
reg("A8", "OldTown", "OldTown_Church_StMarks", church_stmarks, MODULE)
reg("A8", "OldTown", "OldTown_Pub_Inn", old_inn, MODULE)
for _v in range(3):
    reg("A8", "OldTown", f"OldTown_StoneFront_W5_{'ABC'[_v]}", stone_front, (900, 300, 60), variant=_v)

reg("A7", "EastDocks", "Docks_Gatehouse", gatehouse, MODULE)
reg("A7", "EastDocks", "Docks_CargoShip", cargo_ship, MODULE)
reg("A7", "EastDocks", "Docks_Tug", tug, (800, 300, 60))
reg("A7", "EastDocks", "Docks_RailWagon", rail_wagon, (800, 250, 40))
reg("A7", "EastDocks", "Docks_MooringBollard", mooring_bollard, (80, 40))
reg("A7", "EastDocks", "Docks_PalletStack", pallet_stack, (120, 60))
reg("A7", "EastDocks", "Docks_Floodlight", floodlight, (200, 80, 30))
reg("A7", "EastDocks", "Docks_Forklift", forklift, (500, 160))

reg("A6", "NorthEnd", "NorthEnd_BoardedHouse_W5", boarded_house, MODULE)
reg("A6", "NorthEnd", "NorthEnd_CornerBookies", corner_bookies, MODULE)
reg("A6", "NorthEnd", "NorthEnd_SatelliteDish", wall_dish, (200, 80))
reg("A6", "NorthEnd", "NorthEnd_GraffitiDecal", graffiti_decal, (400, 150))
reg("A6", "NorthEnd", "NorthEnd_GraffitiDecal_Tags", graffiti_decal, (200, 80), seed=81, kind="crossed", W=2.4, H=1.0, zc=1.3)
reg("A6", "NorthEnd", "NorthEnd_GraffitiDecal_Stencil", graffiti_decal, (200, 80), seed=82, kind="stencil_tag", W=2.0, H=1.2, zc=1.35)
reg("A6", "NorthEnd", "NorthEnd_GraffitiDecal_Mix", graffiti_decal, (400, 150), seed=83, kind="mix", W=3.2, H=1.5, zc=1.2)
reg("A6", "NorthEnd", "NorthEnd_ChainLink_W5", chain_link, (400, 150, 30))
reg("A6", "NorthEnd", "NorthEnd_BurntCar", burnt_car, (600, 200, 40))
reg("A6", "NorthEnd", "NorthEnd_Goalposts", goalposts, (300, 100))
reg("A6", "NorthEnd", "NorthEnd_CarParkBays_6", car_park_bays, (60, 30))
reg("A6", "NorthEnd", "NorthEnd_GraffitiWall_W10", graffiti_wall, (1200, 500, 60))
reg("A6", "NorthEnd", "NorthEnd_EstateWall_W10", estate_wall, WALL)
reg("A6", "NorthEnd", "NorthEnd_BinStore", bin_store, MODULE)
reg("A6", "NorthEnd", "NorthEnd_Playground", playground, MODULE)


# ================================================================ build

def build_one(entry, out):
    name = entry["name"]
    kw = dict(entry["kw"])
    kw.setdefault("seed", zlib.crc32(name.encode("utf-8")) & 0xFFFF)
    objs, tris = [], []
    for lod in range(len(entry["budget"])):
        mb = kitlib.MB(lod)
        entry["fn"](mb, **kw)
        obj = kitlib.make_object(mb, f"{name}_LOD{lod}", ao=True, rays=20 if lod == 0 else 12)
        objs.append(obj)
        tris.append(kitlib.tri_count(obj))
    root = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(root)
    for o in objs:
        o.parent = root
    kitlib.export_fbx(root, objs, os.path.join(out, name + ".fbx"))
    d = objs[0].dimensions
    return tris, (round(d.x, 2), round(d.y, 2), round(d.z, 2))


def main():
    t0 = time.time()
    report_path = os.path.join(ROOT, "Artifacts", "NewCity", "Areas", AREA, "tri_report.json")
    rep = {}
    if os.path.exists(report_path):
        with open(report_path, "r", encoding="utf-8") as fh:
            rep = json.load(fh)
    n = 0
    for entry in REGISTRY:
        if entry["area"] != AREA or (ONLY and not any(s in entry["name"] for s in ONLY)):
            continue
        out = os.path.join(ROOT, "Assets", "NewCity", "Art", "Models", entry["folder"])
        os.makedirs(out, exist_ok=True)
        kitlib.clear_scene()
        tris, dims = build_one(entry, out)
        ok = all(a <= b for a, b in zip(tris, entry["budget"]))
        rep[entry["name"]] = dict(lods=tris, budget=list(entry["budget"]), within=ok, size_m=dims)
        n += 1
        print(f"{entry['name']:30s} LODs {tris} budget {list(entry['budget'])} {'OK' if ok else 'OVER'} {dims}", flush=True)
    os.makedirs(os.path.dirname(report_path), exist_ok=True)
    with open(report_path, "w", encoding="utf-8") as fh:
        json.dump(rep, fh, indent=1, sort_keys=True)
    print(f"done {n} modules in {time.time() - t0:.0f}s")


main()
