"""Harbourne areas A5-A8 (WP4d): the landmarks and key-space pieces the existing kits do not cover.

Same build frame and conventions as the building kit (see buildings/kitlib.py, modules.py): x along
the front (viewer's right), y into the plot, z up; the front faces -y and becomes -Z in Unity.
Buildings: pivot front-left bottom. Freestanding structures and props: pivot bottom centre
(they are built around x = y = 0). Everything reuses the 20 shared material slots, metric UV0,
vertex colour tint (RGB) and baked AO (A).
"""
import math
import os
import random
import sys

from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
BLD = os.path.abspath(os.path.join(HERE, "..", "buildings"))
if BLD not in sys.path:
    sys.path.insert(0, BLD)

from kitlib import (BRICK, BRICK_BROWN, CONCRETE, FABRIC, FLAT, GALV, GLASS, LIGHT, METAL, PAINTED,  # noqa
                    PAVEMENT, SIGN, SLATE, STONE, WHITE, WOOD, ZUP, Frame, bevel_fbox, cyl, fbox, fquad, prism_along,
                    wbox)
from parts import (DOOR_COLS, FRAME_WHITE, RIDGE_GREY, RIDGE_RED, STONE_T, chimney, downpipe, flat_roof,  # noqa
                   hanging_sign, hip_roof, lantern, quoins, ring_band, roof_height_fn, roof_z, wall_grid)
from modules import Facade, _poly_frames, pediment  # noqa

COBBLE = "M_Cobble"
SAND = "M_Sand"
ASPHALT = "M_Asphalt"
GRASS = "M_Grass"

CONC_T = (0.86, 0.85, 0.81)
DARK_T = (0.12, 0.12, 0.13)
TAG_COLS = [(0.95, 0.25, 0.15), (0.2, 0.55, 0.95), (0.98, 0.8, 0.1), (0.3, 0.85, 0.35), (0.85, 0.3, 0.85),
            (0.95, 0.95, 0.95), (1.0, 0.5, 0.1)]
CRANE_YELLOW = (0.98, 0.72, 0.08)
TIMBER = (0.13, 0.1, 0.08)
LIMEWASH = [(0.95, 0.92, 0.84), (0.93, 0.85, 0.66), (0.92, 0.78, 0.74), (0.82, 0.86, 0.8), (0.95, 0.95, 0.93)]
SEA_RAIL = (0.32, 0.62, 0.66)
HUT_COLS = [(0.85, 0.2, 0.2), (0.2, 0.45, 0.85), (0.98, 0.82, 0.2), (0.3, 0.7, 0.45), (0.95, 0.55, 0.65),
            (0.4, 0.75, 0.85), (0.95, 0.95, 0.93)]


def rect(x0, y0, x1, y1):
    return [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]


# ---------------------------------------------------------------- cheap openings (no Facade sashes)

def _reveal(mb, fr, u0, z0, u1, z1, r, mat, tint, bottom=True):
    P = fr.p
    mb.face([P(u0, z0, 0), P(u0, z0, -r), P(u0, z1, -r), P(u0, z1, 0)], mat, tint, fr.U)
    mb.face([P(u1, z0, 0), P(u1, z0, -r), P(u1, z1, -r), P(u1, z1, 0)], mat, tint, -fr.U)
    mb.face([P(u0, z1, 0), P(u1, z1, 0), P(u1, z1, -r), P(u0, z1, -r)], mat, tint, -ZUP)
    if bottom:
        mb.face([P(u0, z0, 0), P(u1, z0, 0), P(u1, z0, -r), P(u0, z0, -r)], mat, tint, ZUP)


def win_part(mb, fr, u0, z0, u1, z1, *, wall_mat, wall_tint, frame=FRAME_WHITE, fmat=WOOD, recess=0.12,
             bars=1, rows=1, sill=None, lintel=None, fw=0.06):
    """Modern / industrial window. LOD0: recessed glass, frame ring, mullions and transoms.
    LOD1: flush frame + glass quads. LOD2: glass quad. sill / lintel: (mat, tint) or None."""
    lod = mb.lod
    if lod == 0:
        r = recess
        _reveal(mb, fr, u0, z0, u1, z1, r, wall_mat, wall_tint, bottom=sill is None)
        fquad(mb, fr, u0, u1, z0, z1, -r, GLASS, WHITE, uv="u")
        d = -r + 0.03
        fquad(mb, fr, u0, u0 + fw, z0, z1, d, fmat, frame)
        fquad(mb, fr, u1 - fw, u1, z0, z1, d, fmat, frame)
        fquad(mb, fr, u0 + fw, u1 - fw, z1 - fw, z1, d, fmat, frame)
        fquad(mb, fr, u0 + fw, u1 - fw, z0, z0 + fw, d, fmat, frame)
        for i in range(1, bars):
            u = u0 + (u1 - u0) * i / bars
            fquad(mb, fr, u - fw * 0.5, u + fw * 0.5, z0 + fw, z1 - fw, d + 0.002, fmat, frame)
        for i in range(1, rows):
            z = z0 + (z1 - z0) * i / rows
            fquad(mb, fr, u0 + fw, u1 - fw, z - fw * 0.5, z + fw * 0.5, d + 0.004, fmat, frame)
    elif lod == 1:
        fquad(mb, fr, u0 - 0.04, u1 + 0.04, z0 - 0.04, z1 + 0.04, 0.004, fmat, frame)
        fquad(mb, fr, u0 + 0.03, u1 - 0.03, z0 + 0.03, z1 - 0.03, 0.008, GLASS, WHITE, uv="u")
    else:
        fquad(mb, fr, u0, u1, z0, z1, 0.008, GLASS, WHITE, uv="u")
    if lod < 2 and sill:
        fbox(mb, fr, u0 - 0.06, u1 + 0.06, z0 - 0.07, z0, -0.03 if lod == 0 else 0.0, 0.06, sill[0], sill[1],
             skip=("back", "bottom") if lod == 0 else ("back", "bottom", "left", "right"))
    if lod < 2 and lintel:
        if lod == 0:
            fbox(mb, fr, u0 - 0.1, u1 + 0.1, z1, z1 + 0.2, 0.0, 0.025, lintel[0], lintel[1], skip=("back", "bottom"))
        else:
            fquad(mb, fr, u0 - 0.1, u1 + 0.1, z1, z1 + 0.2, 0.01, lintel[0], lintel[1])


def door_part(mb, fr, u0, z0, u1, z1, *, wall_mat, wall_tint, tint=(0.2, 0.2, 0.22), dmat=WOOD, recess=0.15,
              vision=False, frame=FRAME_WHITE, canopy=None, ribs=0):
    lod = mb.lod
    if lod == 0:
        _reveal(mb, fr, u0, z0, u1, z1, recess, wall_mat, wall_tint, bottom=False)
        fquad(mb, fr, u0, u1, z0, z1, -recess, dmat, tint)
        d = -recess + 0.03
        fw = 0.07
        fquad(mb, fr, u0, u0 + fw, z0, z1, d, WOOD, frame)
        fquad(mb, fr, u1 - fw, u1, z0, z1, d, WOOD, frame)
        fquad(mb, fr, u0 + fw, u1 - fw, z1 - fw, z1, d, WOOD, frame)
        if vision:
            w = u1 - u0
            fquad(mb, fr, u0 + w * 0.3, u1 - w * 0.3, z0 + (z1 - z0) * 0.55, z1 - 0.3, d - 0.02, GLASS, WHITE, uv="u")
        for k in range(ribs):
            z = z0 + (z1 - z0) * (k + 0.5) / ribs
            fquad(mb, fr, u0 + 0.08, u1 - 0.08, z - 0.025, z + 0.025, -recess + 0.015, dmat, tint)
    elif lod == 1:
        fquad(mb, fr, u0 - 0.05, u1 + 0.05, z0, z1 + 0.05, 0.004, WOOD, frame)
        fquad(mb, fr, u0 + 0.03, u1 - 0.03, z0, z1 - 0.03, 0.008, dmat, tint)
    else:
        fquad(mb, fr, u0, u1, z0, z1, 0.008, dmat, tint)
    if canopy and lod < 2:
        fbox(mb, fr, u0 - 0.35, u1 + 0.35, z1 + 0.12, z1 + 0.26, 0.0, 0.9, canopy[0], canopy[1], skip=("back",))


class Wall:
    """One flat wall with openings: holes cut only on LOD0, flush quads on LOD1/2."""

    def __init__(self, mb, fr, L, z0, z1, mat, tint=WHITE, extra_z=()):
        self.mb, self.fr, self.L, self.z0, self.z1, self.mat, self.tint = mb, fr, L, z0, z1, mat, tint
        self.extra_z = extra_z
        self.ops = []

    def win(self, u0, z0, u1, z1, **kw):
        self.ops.append((win_part, (u0, z0, u1, z1), kw))

    def door(self, u0, z0, u1, z1, **kw):
        self.ops.append((door_part, (u0, z0, u1, z1), kw))

    def hole(self, u0, z0, u1, z1, fn):
        """Custom opening: fn(mb, fr) fills it (the hole is cut on every LOD)."""
        self.ops.append((fn, (u0, z0, u1, z1), None))

    def build(self):
        mb = self.mb
        holes = [h for (fn, h, kw) in self.ops if mb.lod == 0 or kw is None]
        if holes:
            wall_grid(mb, self.fr, 0.0, self.L, self.z0, self.z1, holes, self.mat, self.tint, extra_z=self.extra_z)
        else:
            fquad(mb, self.fr, 0.0, self.L, self.z0, self.z1, 0.0, self.mat, self.tint)
        for fn, h, kw in self.ops:
            if kw is None:
                fn(mb, self.fr)
            else:
                fn(mb, self.fr, *h, wall_mat=self.mat, wall_tint=self.tint, **kw)


def tag(mb, fr, uc, zc, w, h, rnd, d=0.0):
    """Graffiti: overlapping bright blobs with dark letter strokes (vertex tint on M_Brick_Painted)."""
    if mb.lod == 2:
        return
    n = 3 if mb.lod == 0 else 1
    segs = 10 if mb.lod == 0 else 6
    for k in range(n):
        cu = uc + rnd.uniform(-w, w) * 0.25
        cz = zc + rnd.uniform(-h, h) * 0.15
        a, b = w * rnd.uniform(0.3, 0.5), h * rnd.uniform(0.3, 0.5)
        col = rnd.choice(TAG_COLS)
        pts = [fr.p(cu + a * math.cos(2 * math.pi * i / segs), cz + b * math.sin(2 * math.pi * i / segs),
                    d + 0.004 * (k + 1)) for i in range(segs)]
        mb.face(pts, PAINTED, col, fr.N)
    if mb.lod == 0:
        for k in range(rnd.randint(3, 5)):
            u = uc - w * 0.35 + k * w * 0.17
            s = rnd.uniform(-0.1, 0.1)
            mb.face([fr.p(u, zc - h * 0.22, d + 0.02), fr.p(u + 0.07, zc - h * 0.22, d + 0.02),
                     fr.p(u + 0.07 + s, zc + h * 0.24, d + 0.02), fr.p(u + s, zc + h * 0.24, d + 0.02)], PAINTED,
                    (0.04, 0.04, 0.05), fr.N)


def parapet(mb, poly, z, h, mat, tint, cop_mat=CONCRETE, cop_tint=CONC_T, roof_tint=WHITE):
    n = len(poly)
    mask = [True] * n
    if mb.lod == 2:
        for fr, L in _poly_frames(poly):
            fquad(mb, fr, 0.0, L, z, z + h, 0.0, mat, tint)
    else:
        ring_band(mb, poly, z, z + h, 0.0, mask, mat, tint, top=False, bottom=False, inner=0.25, back=True)
        ring_band(mb, poly, z + h, z + h + 0.08, 0.04, mask, cop_mat, cop_tint, inner=0.29, back=True)
    flat_roof(mb, poly, z + 0.05, tint=roof_tint)


def rail_run(mb, a, b, z, h, mat, tint, spacing=2.0, r=0.03, rails=2):
    """Handrail along a->b: posts and horizontal rails (thin boxes on LOD0, top rail only on LOD1)."""
    a, b = Vector(a), Vector(b)
    L = (b - a).length
    fr = Frame(a, b - a)
    lod = mb.lod
    if lod == 2:
        return
    fbox(mb, fr, 0.0, L, z + h - 0.05, z + h, -r, r, mat, tint)
    if lod == 0:
        for k in range(1, rails):
            zz = z + h * k / rails - 0.02
            fbox(mb, fr, 0.0, L, zz, zz + 0.035, -r * 0.6, r * 0.6, mat, tint, skip=("left", "right"))
        n = max(1, int(round(L / spacing)))
        for k in range(n + 1):
            u = L * k / n
            fbox(mb, fr, u - r, u + r, z, z + h - 0.05, -r, r, mat, tint, skip=("top", "bottom"))


# ================================================================ A6 North End

def estate_block(mb, *, seed=61):
    """1960s deck-access council block, 4 storeys x 8 flats (32 x 10 m) in brown brick with concrete
    floor bands; access decks with railings on the street side (project 1.6 m) and a concrete stair
    tower at the right end (x 32-36). Graffiti on the stair tower and the left end wall."""
    rnd = random.Random(seed)
    lod = mb.lod
    W, D, S, N = 32.0, 10.0, 2.8, 4
    ze = S * N
    bt = (1.0, 0.96, 0.92)
    poly = rect(0, 0, W, D)
    (ff, Lf), (fr_r, Lr), (fb, Lb), (fl, Ll) = _poly_frames(poly)
    front = Wall(mb, ff, W, 0.0, ze, BRICK_BROWN, bt)
    back = Wall(mb, fb, W, 0.0, ze, BRICK_BROWN, bt)
    left = Wall(mb, fl, D, 0.0, ze, BRICK_BROWN, bt)
    sill = (CONCRETE, CONC_T)
    for f in range(N):
        z = f * S
        for k in range(8):
            u = k * 4.0
            col = DOOR_COLS[(k + f * 3) % 5] if rnd.random() < 0.5 else (0.1, 0.22, 0.4)
            front.door(u + 0.5, z, u + 1.45, z + 2.1, tint=col, vision=True)
            front.win(u + 1.9, z + 1.0, u + 3.5, z + 2.2, bars=2, sill=sill)
            back.win(u + 0.4, z + 0.9, u + 1.9, z + 2.2, bars=2, sill=sill)
            back.win(u + 2.3, z + 1.1, u + 3.6, z + 2.2, bars=2, sill=sill)
        for u0 in (2.0, 6.8):
            left.win(u0, z + 1.0, u0 + 1.2, z + 2.2, bars=1, sill=sill)
    for w in (front, back, left):
        w.build()
    # floor bands (front hidden by the decks)
    for f in range(1, N):
        ring_band(mb, poly, f * S - 0.25, f * S, 0.04, [False, False, True, True], CONCRETE, CONC_T)
    ring_band(mb, poly, 0.0, 0.35, 0.03, [False, False, True, True], CONCRETE, (0.7, 0.69, 0.66))
    # access decks + railings
    P = ff.p
    for f in range(1, N):
        z = f * S
        fbox(mb, ff, 0.0, W, z - 0.28, z, 0.0, 1.6, CONCRETE, CONC_T, skip=("back",))
        fbox(mb, ff, 0.0, W, z, z + 0.3, 1.45, 1.6, CONCRETE, CONC_T, skip=("back", "bottom"))
        rail_run(mb, P(0.0, 0, 1.53), P(W, 0, 1.53), z + 0.3, 0.8, GALV, (0.55, 0.62, 0.6), spacing=2.0, r=0.025)
    if lod < 2:
        for u in (0.3, 8.0, 16.0, 24.0, W - 0.3):
            fbox(mb, ff, u - 0.15, u + 0.15, 0.0, S - 0.28, 1.2, 1.5, CONCRETE, CONC_T, skip=("back", "bottom", "top"))
    # stair tower x W..W+4, y -1.6..6
    tw = rect(W, -1.6, W + 4.0, 6.0)
    tfr = _poly_frames(tw)
    zt = ze + 1.4
    tf = Wall(mb, tfr[0][0], tfr[0][1], 0.0, zt, CONCRETE, CONC_T)
    tf.door(1.2, 0.0, 2.8, 2.3, tint=(0.25, 0.3, 0.35), dmat=GALV, vision=True, canopy=(CONCRETE, CONC_T))
    tf.win(1.6, 3.0, 2.4, zt - 1.0, bars=1, rows=6, fmat=METAL, frame=DARK_T)
    tf.build()
    for i in (1, 2):
        frm, L = tfr[i]
        fquad(mb, frm, 0.0, L, 0.0, zt, 0.0, CONCRETE, CONC_T)
    frm, L = tfr[3]
    fquad(mb, frm, L - 1.6, L, 0.0, ze, 0.0, CONCRETE, CONC_T)
    fquad(mb, frm, 0.0, L, ze, zt, 0.0, CONCRETE, CONC_T)
    parapet(mb, tw, zt, 0.3, CONCRETE, CONC_T)
    # main roof: parapet, water tank, vents
    parapet(mb, poly, ze, 0.6, BRICK_BROWN, bt)
    if lod < 2:
        wbox(mb, 10.0, 13.0, 4.0, 6.5, ze, ze + 1.6, CONCRETE, CONC_T, skip=("-z",))
        for x in (4.0, 20.0, 27.0):
            cyl(mb, (x, 5.0, ze), (x, 5.0, ze + 0.9), 0.15, 6, METAL, WHITE)
    # graffiti
    tag(mb, tfr[0][0], 2.0, 1.2, 3.2, 1.6, rnd)
    tag(mb, fl, 4.5, 1.1, 3.5, 1.4, rnd)
    tag(mb, fl, 8.5, 1.3, 2.0, 1.2, rnd)
    downpipe(mb, fb, 0.3, ze, gutter_out=0.3)


def tower_block(mb, *, seed=62):
    """North End landmark: 12-storey point block 18 x 14 m (ground 3.6 m + 11 x 2.8 m, 34.4 m, plant
    room to 38 m). Concrete front/back with ribbon windows and floor bands, brick end walls,
    stacked balconies, glazed entrance lobby with a canopy."""
    rnd = random.Random(seed)
    lod = mb.lod
    W, D = 18.0, 14.0
    zg, S, N = 3.6, 2.8, 11
    ze = zg + S * N
    poly = rect(0, 0, W, D)
    (ff, _), (fr_r, _), (fb, _), (fl, _) = _poly_frames(poly)
    ct = (0.84, 0.83, 0.79)
    bt = (0.98, 0.92, 0.86)
    front = Wall(mb, ff, W, 0.0, ze, CONCRETE, ct)
    back = Wall(mb, fb, W, 0.0, ze, CONCRETE, ct)
    right = Wall(mb, fr_r, D, 0.0, ze, BRICK_BROWN, bt)
    left = Wall(mb, fl, D, 0.0, ze, BRICK_BROWN, bt)
    for i in range(N):
        z = zg + i * S
        if lod == 2:
            for frm, L in ((ff, W), (fb, W)):
                fquad(mb, frm, 0.5, L - 0.5, z + 0.9, z + 2.3, 0.01, GLASS, WHITE, uv="u")
            continue
        for k in range(5):
            u = k * 3.6
            front.win(u + 0.5, z + 0.9, u + 3.1, z + 2.3, bars=3, fmat=WOOD)
            back.win(u + 0.6, z + 0.9, u + 3.0, z + 2.3, bars=2, fmat=WOOD)
        for w in (right, left):
            w.win(3.0, z + 1.4, 4.0, z + 2.3, bars=1)
            w.win(10.0, z + 1.4, 11.0, z + 2.3, bars=1)
    # ground floor: lobby in the centre bay, small windows elsewhere
    front.door(7.6, 0.0, 10.4, 2.6, tint=(0.3, 0.32, 0.35), dmat=GALV, vision=True)
    for u in (1.0, 4.4, 11.6, 15.0):
        front.win(u, 1.0, u + 2.2, 2.6, bars=2)
    back.door(2.0, 0.0, 4.4, 2.4, tint=(0.35, 0.38, 0.32), dmat=GALV, ribs=6)
    back.door(13.5, 0.0, 14.5, 2.2, tint=(0.2, 0.2, 0.22))
    for w in (front, back, right, left):
        w.build()
    for i in range(N + 1):
        z = zg + i * S
        ring_band(mb, poly, z - 0.3, z, 0.06, [True, False, True, False], CONCRETE, CONC_T)
    ring_band(mb, poly, 0.0, 0.5, 0.04, [True] * 4, CONCRETE, (0.7, 0.69, 0.66))
    # balconies on the front centre bay
    for i in range(N):
        z = zg + i * S
        if lod == 2:
            fbox(mb, ff, 7.4, 10.6, z - 0.2, z + 1.0, 0.0, 1.3, CONCRETE, (0.6, 0.72, 0.8),
                 skip=("back", "bottom", "top"))
            continue
        fbox(mb, ff, 7.4, 10.6, z - 0.2, z, 0.0, 1.3, CONCRETE, CONC_T, skip=("back",))
        fbox(mb, ff, 7.4, 10.6, z, z + 1.0, 1.2, 1.3, CONCRETE, (0.6, 0.72, 0.8), skip=("back", "bottom"))
    fbox(mb, ff, 6.8, 11.2, 2.8, 3.0, 0.0, 2.2, CONCRETE, CONC_T, skip=("back",))
    if lod < 2:
        for u in (7.0, 11.0):
            cyl(mb, ff.p(u, 0.0, 1.9), ff.p(u, 2.8, 1.9), 0.09, 6, METAL, WHITE, cap_b=False)
    parapet(mb, poly, ze, 0.8, CONCRETE, ct)
    wbox(mb, 5.0, 13.0, 4.0, 10.0, ze, ze + 3.2, CONCRETE, ct, skip=("-z",))
    if lod < 2:
        wbox(mb, 13.0, 15.5, 5.0, 8.0, ze, ze + 2.2, BRICK_BROWN, bt, skip=("-z",))
        for (x, y, h) in ((6.0, 5.0, 4.5), (12.0, 9.0, 3.5)):
            cyl(mb, (x, y, ze + 3.2), (x, y, ze + 3.2 + h), 0.05, 4, GALV, WHITE)
    tag(mb, fl, 4.0, 1.4, 4.0, 1.6, rnd)
    tag(mb, fr_r, 9.0, 1.3, 3.0, 1.4, rnd)


def garages(mb, *, seed=63):
    """Row of 5 lock-up garages (15 x 6 m) with up-and-over doors in faded colours, brick piers,
    concrete fascia, felt roof, graffiti on doors and end walls."""
    rnd = random.Random(seed)
    W, D, H = 15.0, 6.0, 2.6
    bt = (0.95, 0.9, 0.85)
    poly = rect(0, 0, W, D)
    (ff, _), (fr_r, _), (fb, _), (fl, _) = _poly_frames(poly)
    front = Wall(mb, ff, W, 0.0, H, BRICK, bt)
    cols = [(0.55, 0.62, 0.7), (0.7, 0.55, 0.45), (0.5, 0.6, 0.5), (0.85, 0.85, 0.8), (0.4, 0.45, 0.6)]
    for k in range(5):
        u = k * 3.0
        front.door(u + 0.3, 0.0, u + 2.7, 2.05, tint=cols[k], dmat=GALV, recess=0.1, ribs=5, frame=(0.5, 0.5, 0.5))
    front.build()
    for frm, L in ((fr_r, D), (fb, W), (fl, D)):
        fquad(mb, frm, 0.0, L, 0.0, H - 0.2 * (frm is fb), 0.0, BRICK, bt)
    fbox(mb, ff, -0.05, W + 0.05, H - 0.3, H, 0.0, 0.12, CONCRETE, CONC_T, skip=("back",))
    mb.face([Vector((0, 0, H)), Vector((W, 0, H)), Vector((W, D, H - 0.2)), Vector((0, D, H - 0.2))], FLAT,
            (0.8, 0.8, 0.8), ZUP)
    for k in range(5):
        if rnd.random() < 0.7:
            tag(mb, ff, k * 3.0 + 1.5, 1.1, 1.8, 1.0, rnd, d=-0.08 if mb.lod == 0 else 0.01)
    tag(mb, fl, 3.0, 1.2, 3.5, 1.4, rnd)
    tag(mb, fr_r, 3.0, 1.2, 3.0, 1.2, rnd)


def corner_pub(mb, *, style="north", seed=64):
    """Rival firm pub: 2-storey corner pub 12 x 10 m with a chamfered corner entrance.
    style 'north': dark green glazed-tile ground floor, red brick above (North End).
    style 'docks': oxblood tiles, brown brick, painted name band (East Docks)."""
    lod = mb.lod
    if style == "north":
        wall, wt, paint, up, ut = PAINTED, (0.1, 0.3, 0.2), (0.06, 0.2, 0.13), BRICK, (1.0, 0.94, 0.9)
    else:
        wall, wt, paint, up, ut = PAINTED, (0.42, 0.1, 0.08), (0.3, 0.06, 0.05), BRICK_BROWN, (1.0, 1.0, 1.0)
    W, D, c = 12.0, 10.0, 2.6
    poly = [(0.0, 0.0), (W - c, 0.0), (W, c), (W, D), (0.0, D)]
    frames = _poly_frames(poly)
    zg, ze = 3.8, 6.9
    low = [Facade(mb, fr, L, 0.0, zg, wall, wt, frame_tint=FRAME_WHITE) for fr, L in frames]
    upp = [Facade(mb, fr, L, zg, ze, up, ut, frame_tint=FRAME_WHITE) for fr, L in frames]
    Lf, Lc, Ls, Lb, Ll = [L for (_, L) in frames]
    low[0].pubbays(0.3, Lf, ["w", "w", "w"], zg, paint=paint)
    low[1].pubbays(0.0, Lc, ["d"], zg, paint=paint)
    low[2].pubbays(0.0, Ls - 0.4, ["w", "d", "w"], zg, paint=paint)
    low[3].door(2.0, 3.0, 2.4, door_tint=paint, fan_h=0.0001, step_h=0.0, recess=0.12, lintel="soldier")
    low[4].win(5.0, 1.0, 1.2, 2.6, simple=True, lintel="soldier", bars="1over1")
    sill, head = zg + 0.7, zg + 2.45
    for uc in (1.4, 4.2, 7.0):
        upp[0].win(uc, 1.1, sill, head, bars="2over2", lintel="stone")
    upp[1].win(Lc / 2, 1.0, sill, head, bars="2over2", lintel="stone")
    for uc in (1.8, 4.6, 7.4):
        upp[2].win(uc, 1.1, sill, head, bars="2over2", lintel="stone")
    for uc in (2.5, 7.0):
        upp[3].win(uc, 1.0, zg + 0.9, zg + 2.3, simple=True, lintel="soldier", bars="1over1")
        upp[4].win(uc, 1.0, zg + 0.9, zg + 2.3, simple=True, lintel="soldier", bars="1over1")
    for f in low + upp:
        f.build()
    mask = [True] * 5
    ring_band(mb, poly, zg, zg + 0.22, 0.07, mask, STONE, STONE_T)
    ring_band(mb, poly, ze - 0.28, ze, 0.1, mask, STONE, STONE_T)
    if style == "docks":
        for i in (0, 2):
            fr, L = frames[i]
            fbox(mb, fr, 0.6, L - 0.6, zg + 0.3, zg + 0.62, 0.0, 0.03, SIGN, (0.92, 0.88, 0.75), uv="u", skip=("back",))
    pitch = 30.0
    zr = roof_z(ze, 0.4, 0.2, pitch)
    hip_roof(mb, poly, zr, pitch, wall_top=ze, offsets=[0.4] * 5, sloped=[True] * 5, ridge_tint=RIDGE_GREY)
    rh = roof_height_fn(poly, zr, pitch, [True] * 5)
    for (cx, cy) in ((2.2, 5.0), (8.0, 6.5)):
        chimney(mb, cx - 0.45, cx + 0.45, cy - 0.35, cy + 0.35, rh(cx, cy) - 0.4, rh(5.5, 5.0) + 0.9, brick_tint=ut,
                pots=2)
    if lod != 2:
        hanging_sign(mb, frames[1][0], Lc / 2 - 0.8, zg + 2.4, out=1.0, w=0.75, h=0.95, sign_tint=paint,
                     frame_tint=(0.08, 0.08, 0.08))
        lantern(mb, frames[1][0], 0.3, 2.9, out=0.3)
        lantern(mb, frames[1][0], Lc - 0.3, 2.9, out=0.3)
    downpipe(mb, frames[3][0], 0.3, ze, gutter_out=0.45)


# ================================================================ A7 East Docks

def warehouse(mb, *, seed=71):
    """Victorian bonded warehouse 24 x 16 m, 5 storeys (3.2 m) of dark brick with segmental-headed
    iron windows, a central loading-door stack under a projecting hoist gable (cat-head with jib
    and chain) and a painted name band for the warehouse name (TextMeshPro)."""
    lod = mb.lod
    W, D, S, N = 24.0, 16.0, 3.2, 5
    ze = S * N
    bt = (0.92, 0.85, 0.82)
    poly = rect(0, 0, W, D)
    (ff, _), (fr_r, _), (fb, _), (fl, _) = _poly_frames(poly)
    walls = [Wall(mb, ff, W, 0.0, ze, BRICK_BROWN, bt), Wall(mb, fr_r, D, 0.0, ze, BRICK_BROWN, bt),
             Wall(mb, fb, W, 0.0, ze, BRICK_BROWN, bt), Wall(mb, fl, D, 0.0, ze, BRICK_BROWN, bt)]
    sill = (STONE, (0.8, 0.78, 0.74))
    lint = (BRICK, (0.85, 0.75, 0.72))
    green = (0.12, 0.25, 0.2)
    for f in range(N):
        z = f * S
        for k, u in enumerate((1.5, 4.5, 7.5, 15.0, 18.0, 21.0)):
            if f == 0 and k in (1, 4):
                walls[0].door(u - 1.2, 0.0, u + 1.2, 2.9, tint=green, ribs=4)
            else:
                walls[0].win(u - 0.8, z + 0.9, u + 0.8, z + 2.5, bars=3, rows=3, fmat=METAL, frame=DARK_T, sill=sill,
                             lintel=lint)
        walls[0].door(10.8, z + (0.0 if f == 0 else 0.15), 13.2, z + 2.7, tint=green, ribs=3 if f else 4)
        for i, w in ((1, walls[1]), (3, walls[3])):
            for u in (2.5, 6.2, 9.8, 13.5):
                w.win(u - 0.75, z + 0.9, u + 0.75, z + 2.5, bars=3, rows=3, fmat=METAL, frame=DARK_T, sill=sill,
                      lintel=lint)
        for u in (2.0, 6.0, 10.0, 14.0, 18.0, 22.0):
            walls[2].win(u - 0.7, z + 1.0, u + 0.7, z + 2.4, bars=2, rows=2, fmat=METAL, frame=DARK_T, sill=sill)
    for w in walls:
        w.build()
    for f in range(1, N):
        ring_band(mb, poly, f * S - 0.12, f * S, 0.03, [True] * 4, BRICK, (0.8, 0.7, 0.68))
    ring_band(mb, poly, 0.0, 0.6, 0.06, [True] * 4, STONE, (0.62, 0.6, 0.57))
    parapet(mb, poly, ze, 1.0, BRICK_BROWN, bt, cop_mat=STONE, cop_tint=(0.8, 0.78, 0.74))
    # loading gable (lucam) over the door stack: projecting timber hoist house with a slate roof
    if lod < 2:
        fbox(mb, ff, 10.4, 13.6, ze - 1.4, ze + 2.2, 0.0, 1.2, WOOD, green, skip=("back",))
        prism_along(mb, ff.p(10.2, 0, 0.6), ff.p(13.8, 0, 0.6),
                    [(-0.8, ze + 2.2), (0.0, ze + 3.2), (0.8, ze + 2.2)], SLATE, WHITE)
        cyl(mb, ff.p(12.0, ze + 1.6, 1.2), ff.p(12.0, ze + 1.6, 2.6), 0.12, 6, WOOD, (0.25, 0.18, 0.12))
        cyl(mb, ff.p(12.0, ze + 1.6, 2.4), ff.p(12.0, ze - 3.5, 2.4), 0.025, 4, METAL, WHITE, cap_b=False)
        fbox(mb, ff, 11.85, 12.15, ze - 3.9, ze - 3.5, 2.3, 2.5, METAL, WHITE)
    else:
        fbox(mb, ff, 10.4, 13.6, ze - 1.4, ze + 2.2, 0.0, 1.2, WOOD, green, skip=("back",))
    # name band across the front
    fbox(mb, ff, 1.0, 9.6, ze - 0.95, ze - 0.2, 0.0, 0.05, SIGN, (0.92, 0.9, 0.84), uv="u", skip=("back",))
    fbox(mb, ff, 14.4, 23.0, ze - 0.95, ze - 0.2, 0.0, 0.05, SIGN, (0.92, 0.9, 0.84), uv="u", skip=("back",))
    # loading dock platform
    fbox(mb, ff, 0.0, W, 0.0, 1.0, 0.0, 1.5, CONCRETE, CONC_T, skip=("back", "bottom"))
    if lod < 2:
        rail_run(mb, ff.p(0.0, 0, 1.45), ff.p(9.0, 0, 1.45), 1.0, 0.9, METAL, WHITE, spacing=1.5)
        rail_run(mb, ff.p(15.0, 0, 1.45), ff.p(W, 0, 1.45), 1.0, 0.9, METAL, WHITE, spacing=1.5)
    downpipe(mb, fr_r.shifted(0.0), 0.3, ze, gutter_out=0.3)


def steel_shed(mb, *, seed=72):
    """Modern portal-frame transit shed 30 x 20 m, eaves 8 m, 8 degree roof, blue-grey profiled
    cladding (ribs on LOD0), two roller shutters with yellow bollards and a personnel door."""
    lod = mb.lod
    W, D, ze, pitch = 30.0, 20.0, 8.0, 8.0
    clad = (0.42, 0.52, 0.62)
    poly = rect(0, 0, W, D)
    (ff, _), (fr_r, _), (fb, _), (fl, _) = _poly_frames(poly)
    zr = ze + (D / 2) * math.tan(math.radians(pitch))
    front = Wall(mb, ff, W, 0.0, ze, GALV, clad)
    for u0 in (3.0, 17.0):
        front.door(u0, 0.0, u0 + 6.0, 5.5, tint=(0.75, 0.76, 0.78), dmat=GALV, recess=0.2, ribs=10 if lod == 0 else 0,
                   frame=(0.3, 0.3, 0.32))
    front.door(12.0, 0.0, 13.1, 2.2, tint=(0.2, 0.3, 0.5), dmat=GALV, vision=True)
    front.win(25.0, 1.2, 28.0, 2.4, bars=3, fmat=METAL, frame=DARK_T)
    front.build()
    back = Wall(mb, fb, W, 0.0, ze, GALV, clad)
    back.build()
    for frm in (fr_r, fl):
        fquad(mb, frm, 0.0, D, 0.0, ze, 0.0, GALV, clad)
        mb.face([frm.p(0.0, ze), frm.p(D, ze), frm.p(D / 2, zr)], GALV, clad, frm.N)
    # low concrete plinth
    ring_band(mb, poly, 0.0, 1.0, 0.04, [True] * 4, CONCRETE, CONC_T)
    # roof: two slopes with a ridge along x
    ov = 0.3
    dz = ov * math.tan(math.radians(pitch))
    for (y0, y1) in ((-ov, D / 2), (D + ov, D / 2)):
        mb.face([Vector((-ov, y0, ze - dz)), Vector((W + ov, y0, ze - dz)), Vector((W + ov, y1, zr)),
                 Vector((-ov, y1, zr))], GALV, (0.62, 0.66, 0.7), ZUP)
    if lod < 2:
        prism_along(mb, (-ov, D / 2, 0), (W + ov, D / 2, 0), [(-0.25, zr - 0.02), (0.0, zr + 0.12), (0.25, zr - 0.02)],
                    GALV, (0.5, 0.52, 0.55))
        for frm in (ff, fb):
            fbox(mb, frm, -ov, W + ov, ze - 0.35, ze, 0.0, 0.25, GALV, (0.3, 0.32, 0.35), skip=("back",))
        # rooflights
        for x in (5.0, 13.0, 21.0):
            for (y0, y1) in ((2.0, 8.0), (12.0, 18.0)):
                zz0 = ze + min(y0, D - y0) * math.tan(math.radians(pitch)) + 0.02
                zz1 = ze + min(y1, D - y1) * math.tan(math.radians(pitch)) + 0.02
                mb.face([Vector((x, y0, zz0)), Vector((x + 3, y0, zz0)), Vector((x + 3, y1, zz1)), Vector((x, y1, zz1))],
                        GALV, (0.8, 0.86, 0.92), ZUP)
    if lod == 0:
        # profiled cladding ribs every metre on the long walls and ends
        for frm, L, skipu in ((ff, W, [(3.0, 9.0, 5.7), (17.0, 23.0, 5.7), (12.0, 13.1, 2.4), (25.0, 28.0, None)]),
                              (fb, W, []), (fr_r, D, []), (fl, D, [])):
            for k in range(1, int(L)):
                u = float(k)
                z0 = 1.0
                for a, b, zz in skipu:
                    if a - 0.1 <= u <= b + 0.1:
                        z0 = zz if zz else 2.5
                if frm in (fr_r, fl):
                    ztop = ze + min(u, L - u) * math.tan(math.radians(pitch)) - 0.05
                else:
                    ztop = ze - 0.36
                fbox(mb, frm, u - 0.04, u + 0.04, z0, ztop, 0.0, 0.035, GALV, clad, skip=("back", "top", "bottom"))
    # yellow bollards by the shutters
    if lod < 2:
        for u in (2.5, 9.5, 16.5, 23.5):
            p = ff.p(u, 0.0, 0.5)
            cyl(mb, (p.x, p.y, 0.0), (p.x, p.y, 1.1), 0.1, 6, GALV, CRANE_YELLOW)
    if lod < 2:
        fbox(mb, ff, 11.0, 14.2, 3.0, 3.9, 0.0, 0.05, SIGN, (0.95, 0.95, 0.95), uv="u", skip=("back",))
        fbox(mb, ff, 11.6, 13.5, 2.45, 2.55, 0.0, 1.0, GALV, (0.3, 0.32, 0.35), skip=("back",))
        for frm in (ff, fb):
            fbox(mb, frm, -ov, W + ov, ze - 0.5, ze - 0.3, 0.25, 0.45, GALV, (0.3, 0.32, 0.35), skip=("back",))
            for u in (0.4, W - 0.4):
                cyl(mb, frm.p(u, ze - 0.4, 0.35), frm.p(u, 0.0, 0.35), 0.06, 6 if lod == 0 else 4, GALV,
                    (0.3, 0.32, 0.35), cap_b=False)
        for u0 in (3.0, 17.0):
            for u in (u0 - 0.25, u0 + 6.0):
                fbox(mb, ff, u, u + 0.25, 0.0, 5.7, 0.0, 0.15, GALV, CRANE_YELLOW, skip=("back",))
        for x in (6.0, 15.0, 24.0):
            cyl(mb, (x, D / 2, zr), (x, D / 2, zr + 0.6), 0.3, 8 if lod == 0 else 6, GALV, (0.7, 0.72, 0.74))
            cyl(mb, (x, D / 2, zr + 0.6), (x, D / 2, zr + 0.75), 0.42, 8 if lod == 0 else 6, GALV, (0.7, 0.72, 0.74),
                cap_a=True)


def _member(mb, a, b, w, mat, tint, segs=4):
    cyl(mb, a, b, w, segs, mat, tint, cap_a=False, cap_b=False, smooth=False, phase=math.pi / 4)


def dock_crane(mb, *, seed=73):
    """East Docks landmark: level-luffing portal quay crane, about 42 m to the jib head. Portal 10.5 m
    gauge on rails along x, slewing cab and machinery house at 12 m, A-frame and a box jib luffed to
    40 degrees towards the water (-y). Painted crane yellow on M_Metal_Galvanised. Pivot bottom centre."""
    lod = mb.lod
    Y = CRANE_YELLOW
    seg = 4 if lod < 2 else 3
    g, s = 5.25, 4.0  # half gauge (y), half leg spacing along the rails (x)
    zp = 11.0
    # portal legs, sill beams and portal deck
    for x in (-s, s):
        for y in (-g, g):
            _member(mb, (x, y, 0.8), (x * 0.55, y * 0.25, zp), 0.45, GALV, Y, seg)
        wbox(mb, x - 1.6, x + 1.6, -g - 0.5, -g + 0.5, 0.0, 0.8, GALV, (0.25, 0.25, 0.27), skip=("-z",))
        wbox(mb, x - 1.6, x + 1.6, g - 0.5, g + 0.5, 0.0, 0.8, GALV, (0.25, 0.25, 0.27), skip=("-z",))
    for y in (-g, g):
        wbox(mb, -s - 0.3, s + 0.3, y - 0.35, y + 0.35, 0.8, 1.5, GALV, Y, skip=("-z",) if lod else ())
    if lod < 2:
        for x in (-s, s):
            _member(mb, (x, -g, 1.5), (x * 0.55, g * 0.25, zp - 0.5), 0.18, GALV, Y, seg)
            _member(mb, (x, g, 1.5), (x * 0.55, -g * 0.25, zp - 0.5), 0.18, GALV, Y, seg)
    wbox(mb, -3.0, 3.0, -2.2, 2.2, zp, zp + 0.9, GALV, Y)
    # slewing platform, machinery house, cab
    cyl(mb, (0, 0, zp + 0.9), (0, 0, zp + 1.5), 2.4, 12 if lod < 2 else 8, GALV, (0.3, 0.3, 0.32))
    wbox(mb, -2.6, 2.6, -1.0, 4.2, zp + 1.5, zp + 5.2, GALV, Y)
    prism_along(mb, (-2.7, 1.6, 0), (2.7, 1.6, 0), [(-2.75, zp + 5.2), (0.0, zp + 5.9), (2.75, zp + 5.2)], GALV,
                (0.55, 0.56, 0.58))
    wbox(mb, -2.6, 2.6, 4.2, 6.4, zp + 1.5, zp + 4.0, GALV, (0.3, 0.3, 0.32))  # counterweight
    # cab on the water side
    wbox(mb, 1.2, 2.9, -2.6, -1.0, zp + 2.0, zp + 4.4, GALV, Y)
    if lod < 2:
        fquad(mb, Frame((1.2, -2.6, 0.0), (1.0, 0.0)), 0.1, 1.6, zp + 3.0, zp + 4.2, 0.01, GLASS, WHITE, uv="u")
        fquad(mb, Frame((2.9, -2.6, 0.0), (0.0, 1.0)), 0.1, 1.5, zp + 3.0, zp + 4.2, 0.01, GLASS, WHITE, uv="u")
    # A-frame
    apex = Vector((0.0, 2.2, zp + 14.0))
    for x in (-2.2, 2.2):
        _member(mb, (x, -0.8, zp + 5.2), apex + Vector((x * 0.15, 0, 0)), 0.3, GALV, Y, seg)
        _member(mb, (x, 4.0, zp + 5.2), apex + Vector((x * 0.15, 0, 0)), 0.3, GALV, Y, seg)
    # jib: from the pivot at the front of the house, luffed 40 degrees out over the water
    piv = Vector((0.0, -1.2, zp + 4.6))
    ang = math.radians(40.0)
    L = 34.0
    tip = piv + Vector((0.0, -math.cos(ang) * L, math.sin(ang) * L))
    for x in (-0.7, 0.7):
        _member(mb, piv + Vector((x, 0, 0)), tip + Vector((x * 0.4, 0, 0)), 0.32 if lod < 2 else 0.35, GALV, Y, seg)
    if lod == 0:
        n = 10
        for k in range(n):
            t0, t1 = k / n, (k + 1) / n
            a = piv.lerp(tip, t0)
            b = piv.lerp(tip, t1)
            w0, w1 = 0.7 - 0.42 * t0, 0.7 - 0.42 * t1
            _member(mb, a + Vector((-w0, 0, 0)), b + Vector((w1, 0, 0)), 0.07, GALV, Y, 4)
            _member(mb, a + Vector((w0, 0, 0.0)), a + Vector((-w0, 0, 0.0)), 0.07, GALV, Y, 4)
    # luffing ties from the A-frame apex to the jib, jib head sheave, hoist rope and hook block
    _member(mb, apex, piv.lerp(tip, 0.62), 0.12, GALV, Y, seg)
    if lod < 2:
        wbox(mb, -0.5, 0.5, tip.y - 0.6, tip.y + 0.6, tip.z - 0.6, tip.z + 0.4, GALV, Y)
        hz = 14.0
        cyl(mb, (0.0, tip.y, tip.z - 0.6), (0.0, tip.y, hz + 1.0), 0.03, 3, METAL, WHITE, cap_b=False)
        wbox(mb, -0.35, 0.35, tip.y - 0.25, tip.y + 0.25, hz, hz + 1.0, GALV, Y)
        cyl(mb, (0.0, tip.y, hz), (0.0, tip.y, hz - 0.6), 0.08, 4, METAL, WHITE)
    # warning lamp on the A-frame apex
    if lod < 2:
        wbox(mb, -0.2, 0.2, 2.0, 2.4, apex.z + 0.1, apex.z + 0.4, LIGHT, (1.0, 0.12, 0.06))


def container(mb, *, length=12.19, tint=(0.2, 0.35, 0.6), seed=74):
    """ISO shipping container (20 ft or 40 ft) on M_Metal_Galvanised tinted by vertex colour: corrugated
    long sides (ribs on LOD0), door end with locking bars, corner castings. Pivot bottom centre, long
    axis along x; doors face +x."""
    lod = mb.lod
    hw, h = 1.22, 2.59
    hl = length / 2
    dark = tuple(c * 0.8 for c in tint)
    wbox(mb, -hl, hl, -hw, hw, 0.0, h, GALV, tint, skip=("-z",))
    if lod == 2:
        return
    # top and bottom rails and corner posts
    for y in (-hw, hw):
        for z0, z1 in ((0.0, 0.16), (h - 0.14, h)):
            fb_ = 0.03 if y > 0 else -0.03
            wbox(mb, -hl, hl, min(y, y + fb_), max(y, y + fb_), z0, z1, GALV, dark, skip=("-z", "+x", "-x"))
    if lod == 0:
        n = int(length / 0.55)
        for y, sgn in ((-hw, -1), (hw, 1)):
            for k in range(1, n):
                x = -hl + length * k / n
                wbox(mb, x - 0.1, x + 0.1, min(y, y + sgn * 0.04), max(y, y + sgn * 0.04), 0.16, h - 0.14, GALV, tint,
                     skip=("-z", "+z", "+y" if sgn < 0 else "-y"))
        for x0 in (-hl, hl - 0.18):
            for y0 in (-hw, hw - 0.18):
                wbox(mb, x0, x0 + 0.18, y0 - 0.01, y0 + 0.19, -0.0, 0.12, METAL, WHITE, skip=("-z",))
                wbox(mb, x0, x0 + 0.18, y0 - 0.01, y0 + 0.19, h - 0.12, h + 0.01, METAL, WHITE, skip=("-z",))
    # door end: seam and locking bars
    fr = Frame((hl, -hw, 0.0), (0.0, 1.0))
    fquad(mb, fr, hw - 0.02, hw + 0.02, 0.2, h - 0.2, 0.01, GALV, dark)
    if lod == 0:
        for u in (0.45, 1.0, 1.45, 2.0):
            cyl(mb, fr.p(u, 0.1, 0.05), fr.p(u, h - 0.1, 0.05), 0.025, 4, METAL, WHITE, cap_b=False)
    else:
        for u in (0.45, 1.0, 1.45, 2.0):
            fquad(mb, fr, u - 0.025, u + 0.025, 0.1, h - 0.1, 0.02, METAL, WHITE)


def quay_edge(mb, *, W=10.0, seed=75):
    """Quay wall section W m long: granite coping on the quay (z 0), stone wall face dropping 4 m to
    the water (front, -y), timber fender piles, a cast-iron mooring bollard and a ladder recess.
    Pivot front-left at quay level; the water surface sits at z -2.5."""
    lod = mb.lod
    fr = Frame((0.0, 0.0, 0.0), (1.0, 0.0))
    ct = (0.72, 0.7, 0.67)
    fquad(mb, fr, 0.0, W, -4.0, -0.25, 0.0, STONE, (0.6, 0.6, 0.58))
    fbox(mb, fr, 0.0, W, -0.25, 0.0, -0.6, 0.12, STONE, ct, skip=("back", "left", "right", "bottom") if lod else ("back",))
    if lod == 2:
        return
    for u in [1.25 + 2.5 * k for k in range(int(W / 2.5))]:
        fbox(mb, fr, u - 0.15, u + 0.15, -3.6, -0.3, 0.0, 0.3, WOOD, (0.35, 0.28, 0.2), skip=("back",))
    if lod == 0:
        fbox(mb, fr, 0.0, W, -1.2, -1.0, 0.3, 0.45, WOOD, (0.35, 0.28, 0.2), skip=("back",))
    # mooring bollard
    p = fr.p(W / 2, 0.0, -0.45)
    cyl(mb, (p.x, p.y, 0.0), (p.x, p.y, 0.55), 0.22, 10 if lod == 0 else 6, METAL, WHITE)
    cyl(mb, (p.x, p.y, 0.55), (p.x, p.y, 0.68), 0.3, 10 if lod == 0 else 6, METAL, WHITE)
    # ladder recess
    if lod == 0:
        for u in (2.3, 2.75):
            cyl(mb, fr.p(u, -3.8, 0.12), fr.p(u, 0.6, 0.12), 0.025, 4, METAL, WHITE, cap_b=True)
        for k in range(14):
            z = -3.6 + k * 0.3
            cyl(mb, fr.p(2.3, z, 0.12), fr.p(2.75, z, 0.12), 0.018, 3, METAL, WHITE, cap_b=False)


# ================================================================ A8 Old Town

def timber_house(mb, *, W=5.0, gable=True, paint=0, seed=81, arch=False):
    """Old Town jettied timber-framed house: rendered ground floor (or a through-passage with
    arch=True), first floor jettied 0.45 m with exposed dark timber studs over limewash, steep
    slate roof (gable to the street or eaves to the street), leaded casements, plank door,
    brick chimney. Depth 8 m. Pivot front-left at pavement level."""
    rnd = random.Random(seed)
    lod = mb.lod
    D = 8.0
    lw = LIMEWASH[paint % len(LIMEWASH)]
    z1, j = 2.7, 0.45
    z2 = z1 + 2.7
    lead = dict(bars=2, rows=3, fmat=WOOD, frame=TIMBER, recess=0.08, fw=0.05)
    # ground floor (front y=0), sides and back
    gpoly = rect(0, 0, W, D)
    (gf, _), (gr, _), (gb, _), (gl, _) = _poly_frames(gpoly)
    front = Wall(mb, gf, W, 0.0, z1, PAINTED, lw)
    if arch:
        aw = 2.8
        a0 = (W - aw) / 2

        def passage(m, fr):
            P = fr.p
            # passage side walls, ceiling, cobbled floor through the plot
            for u, n in ((a0, fr.U), (a0 + aw, -fr.U)):
                m.face([P(u, 0, 0), P(u, 0, -D), P(u, 2.6, -D), P(u, 2.6, 0)], PAINTED, lw, n)
            m.face([P(a0, 2.6, 0), P(a0 + aw, 2.6, 0), P(a0 + aw, 2.6, -D), P(a0, 2.6, -D)], WOOD, TIMBER, -ZUP)
            m.face([P(a0, 0.01, 0), P(a0 + aw, 0.01, 0), P(a0 + aw, 0.01, -D), P(a0, 0.01, -D)], COBBLE, WHITE, ZUP)
            fbox(m, fr, a0 - 0.2, a0 + aw + 0.2, 2.6, 2.85, 0.0, 0.12, WOOD, TIMBER, skip=("back",))
        front.hole(a0, 0.0, a0 + aw, 2.6, passage)
        back = Wall(mb, gb, W, 0.0, z1, PAINTED, lw)
        back.hole(W - a0 - aw, 0.0, W - a0, 2.6, lambda m, fr: None)
        back.build()
    else:
        front.door(0.5, 0.0, 1.45, 2.15, tint=DOOR_COLS[(seed + paint) % len(DOOR_COLS)], recess=0.12,
                   frame=TIMBER)
        front.win(1.9, 0.8, W - 0.6, 2.0, sill=(WOOD, TIMBER), **dict(lead, bars=4 if W > 4.5 else 3))
        fquad(mb, gb, 0.0, W, 0.0, z1, 0.0, PAINTED, lw)
        fbox(mb, gf, 0.38, 1.57, 0.0, 0.12, -0.12, 0.3, STONE, (0.78, 0.76, 0.72), skip=("back", "bottom"))
        if lod < 2:
            hood = [(0.0, 2.32), (0.55, 2.22), (0.55, 2.3), (0.0, 2.45)]
            prism_along(mb, gf.p(0.3, 0, 0), gf.p(1.65, 0, 0), [(dd, zz) for dd, zz in hood], SLATE,
                        (0.72, 0.6, 0.55), caps=True)
            fbox(mb, gf, 1.95, W - 0.65, 0.6, 0.78, 0.0, 0.24, WOOD, (0.15, 0.3, 0.2), skip=("back",))
            mb.face([gf.p(1.98, 0.86, 0.02), gf.p(W - 0.68, 0.86, 0.02), gf.p(W - 0.68, 0.86, 0.22),
                     gf.p(1.98, 0.86, 0.22)], GRASS, (0.95, 0.5, 0.6), ZUP)
            if lod == 0:
                for u in (0.45, 1.5):
                    cyl(mb, gf.p(u, 2.3, 0.0), gf.p(u, 1.95, 0.0), 0.03, 3, WOOD, TIMBER)
    front.build()
    for frm in (gr, gl):
        fquad(mb, frm, 0.0, D, 0.0, z1, 0.0, PAINTED, lw)
    ring_band(mb, gpoly, 0.0, 0.3, 0.03, [True, False, False, False], BRICK, (0.8, 0.75, 0.72))
    # jetty bressumer + joist ends
    fbox(mb, gf, 0.0, W, z1 - 0.05, z1 + 0.2, 0.0, j + 0.05, WOOD, TIMBER, skip=("back",))
    if lod == 0:
        for k in range(int(W / 0.5)):
            u = 0.25 + k * 0.5
            fbox(mb, gf, u - 0.06, u + 0.06, z1 - 0.18, z1 - 0.05, 0.0, j, WOOD, TIMBER, skip=("back", "top"))
    # upper floor, jettied forward (front at y = -j)
    upoly = rect(0, -j, W, D)
    (uf, _), (ur, _), (ub, _), (ul, _) = _poly_frames(upoly)
    up = Wall(mb, uf, W, z1 + 0.2, z2, PAINTED, lw)
    nwin = 2 if W > 4.5 else 1
    for i in range(nwin):
        uc = W * (i + 0.5) / nwin
        up.win(uc - 0.65, z1 + 1.0, uc + 0.65, z1 + 2.2, sill=(WOOD, TIMBER), **lead)
    up.build()
    for frm, L in ((ur, D + j), (ul, D + j)):
        fquad(mb, frm, 0.0, L, z1 + 0.2, z2, 0.0, PAINTED, lw)
    fquad(mb, ub, 0.0, W, z1 + 0.2, z2, 0.0, PAINTED, lw)
    # exposed studs, rails and braces on the jettied front
    if lod < 2:
        d = 0.0
        studs = [0.08] + [W * k / (nwin * 3) for k in range(1, nwin * 3)] + [W - 0.08]
        wins = [(W * (i + 0.5) / nwin - 0.72, W * (i + 0.5) / nwin + 0.72) for i in range(nwin)]
        for u in studs:
            inside = any(a < u < b for a, b in wins)
            spans = [(z1 + 0.2, z1 + 0.95), (z1 + 2.25, z2)] if inside else [(z1 + 0.2, z2)]
            for za, zb in spans:
                if lod == 0:
                    bevel_fbox(mb, uf, u - 0.08, u + 0.08, za, zb, d - 0.01, d + 0.045, WOOD, TIMBER, b=0.018)
                else:
                    fbox(mb, uf, u - 0.08, u + 0.08, za, zb, d, d + 0.04, WOOD, TIMBER, skip=("back", "top", "bottom"))
        for z in (z1 + 0.95, z1 + 2.25):
            if lod == 0:
                bevel_fbox(mb, uf, 0.0, W, z - 0.08, z + 0.08, d - 0.01, d + 0.04, WOOD, TIMBER, b=0.018)
            else:
                fbox(mb, uf, 0.0, W, z - 0.08, z + 0.08, d, d + 0.04, WOOD, TIMBER, skip=("back", "left", "right"))
        # side walls: corner posts, studs and a mid rail; ground-floor corner posts and door step
        for frm, L in ((ur, D + j), (ul, D + j)):
            n = int(L / 1.4)
            for k in range(n + 1):
                u = 0.08 + (L - 0.16) * k / n
                fbox(mb, frm, u - 0.08, u + 0.08, z1 + 0.2, z2, 0.0, 0.04, WOOD, TIMBER, skip=("back", "top", "bottom"))
            fbox(mb, frm, 0.0, L, z1 + 1.55, z1 + 1.7, 0.0, 0.04, WOOD, TIMBER, skip=("back", "left", "right"))
        for u in (0.0, W - 0.16):
            fbox(mb, gf, u, u + 0.16, 0.3, z1 - 0.05, 0.0, 0.04, WOOD, TIMBER, skip=("back", "bottom"))
        if lod == 0:
            # jetty brackets
            for u in ([0.2, W - 0.2] + ([W / 2] if W > 4.5 else [])):
                cyl(mb, gf.p(u, z1 - 0.8, 0.0), gf.p(u, z1 - 0.06, j - 0.05), 0.055, 4, WOOD, TIMBER, cap_b=False,
                    smooth=False, phase=math.pi / 4)
        fbox(mb, uf, 0.0, W, z2 - 0.14, z2, d, d + 0.05, WOOD, TIMBER, skip=("back",))
        if lod == 0:
            for (ua, ub_) in ((0.1, 0.9), (W - 0.1, W - 0.9)):
                mb.face([uf.p(ua, z1 + 0.25, 0.045), uf.p(ua + (0.12 if ua < ub_ else -0.12), z1 + 0.25, 0.045),
                         uf.p(ub_, z1 + 0.92, 0.045), uf.p(ub_ - (0.12 if ua < ub_ else -0.12), z1 + 0.92, 0.045)],
                        WOOD, TIMBER, uf.N)
    # roof
    pitch = 50.0
    ov = 0.3
    if gable:
        # gable to the street: ridge along y
        hw = W / 2
        rise = hw * math.tan(math.radians(pitch))
        dz = ov * math.tan(math.radians(pitch))
        prof = [(-(hw + ov), z2 - dz), (0.0, z2 + rise), (hw + ov, z2 - dz)]
        a, b = Vector((W / 2, -j - 0.35, 0)), Vector((W / 2, D + 0.2, 0))
        prism_along(mb, a, b, prof, SLATE, (0.72, 0.6, 0.55))
        for frm in (uf, ub):
            mb.face([frm.p(0.0, z2), frm.p(W, z2), frm.p(W / 2, z2 + rise)], PAINTED, lw, frm.N)
        if lod < 2:
            # bargeboards and an attic casement in the gable
            fr_b = Frame(uf.p(W / 2, 0, 0.36), uf.U)
            for s in (-1, 1):
                mb.face([fr_b.p(s * (hw + ov), z2 - dz - 0.22), fr_b.p(s * (hw + ov), z2 - dz), fr_b.p(0.0, z2 + rise),
                         fr_b.p(0.0, z2 + rise - 0.22)], WOOD, TIMBER, uf.N)
            fr_g = Frame(uf.p(0.0, 0, 0.025), uf.U)
            win_part(mb, fr_g, W / 2 - 0.4, z2 + 0.5, W / 2 + 0.4, z2 + 1.4, wall_mat=PAINTED, wall_tint=lw,
                     **dict(lead, recess=0.002))
        ridge = z2 + rise
        cx, cy = W - 0.6, D * 0.65
        if lod < 2:
            prism_along(mb, a, b, [(-0.13, ridge - 0.06), (0.0, ridge + 0.07), (0.13, ridge - 0.06)], SLATE,
                        (0.55, 0.38, 0.3))
            for x in (-ov + 0.05, W + ov - 0.05):
                cyl(mb, (x, -j - 0.3, z2 - dz - 0.06), (x, D + 0.15, z2 - dz - 0.06), 0.065, 6 if lod == 0 else 4,
                    METAL, WHITE, cap_a=True)
            cyl(mb, (W + ov - 0.05, D + 0.1, z2 - dz - 0.06), (W + ov - 0.05, D + 0.1, 0.0), 0.045, 6 if lod == 0 else 4,
                METAL, WHITE)
    else:
        hd = (D + j) / 2
        rise = hd * math.tan(math.radians(pitch))
        dz = ov * math.tan(math.radians(pitch))
        prof = [(-(hd + ov), z2 - dz), (0.0, z2 + rise), (hd + ov, z2 - dz)]
        yc = (D - j) / 2
        prism_along(mb, (-0.05, yc, 0), (W + 0.05, yc, 0), prof, SLATE, (0.72, 0.6, 0.55))
        for frm in (ur, ul):
            mb.face([frm.p(0.0, z2), frm.p(D + j, z2), frm.p((D + j) / 2, z2 + rise)], PAINTED, lw, frm.N)
        ridge = z2 + rise
        # dormer
        if lod < 2:
            dc = W / 2
            ydf = -j + 1.2
            zd = z2 + 1.2 * math.tan(math.radians(pitch)) - 0.2
            fr_d = Frame((dc - 0.7, ydf, 0), (1, 0))
            fquad(mb, fr_d, 0.0, 1.4, z2 - 0.1, zd + 1.3, 0.0, PAINTED, lw)
            win_part(mb, Frame((dc - 0.7, ydf - 0.025, 0), (1, 0)), 0.25, zd, 1.15, zd + 1.0, wall_mat=PAINTED,
                     wall_tint=lw, **dict(lead, recess=0.002))
            tp = math.tan(math.radians(pitch))
            zc = zd + 1.25
            yr = -j + (zc - z2) / tp
            for x in (dc - 0.7, dc + 0.7):
                mb.face([Vector((x, ydf, z2 + (ydf + j) * tp)), Vector((x, ydf, zc)), Vector((x, yr, zc))], PAINTED, lw,
                        (1 if x > dc else -1, 0, 0))
            prism_along(mb, (dc, ydf - 0.15, 0), (dc, ydf + 1.6, 0),
                        [(-0.85, zd + 1.25), (0.0, zd + 1.85), (0.85, zd + 1.25)], SLATE, (0.72, 0.6, 0.55))
        cx, cy = 0.6, yc
        if lod < 2:
            prism_along(mb, (-0.05, yc, 0), (W + 0.05, yc, 0), [(-0.13, ridge - 0.06), (0.0, ridge + 0.07),
                                                              (0.13, ridge - 0.06)], SLATE, (0.55, 0.38, 0.3))
            for y in (-j - ov + 0.05, D + ov - 0.05):
                cyl(mb, (-0.05, y, z2 - dz - 0.06), (W + 0.05, y, z2 - dz - 0.06), 0.065, 6 if lod == 0 else 4, METAL,
                    WHITE, cap_a=True)
            cyl(mb, (W - 0.15, D + ov - 0.05, z2 - dz - 0.06), (W - 0.15, D + ov - 0.05, 0.0), 0.045,
                6 if lod == 0 else 4, METAL, WHITE)
    chimney(mb, cx - 0.4, cx + 0.4, cy - 0.35, cy + 0.35, z2, ridge + 0.9, brick_tint=(0.95, 0.88, 0.85), pots=2)
    if lod < 2 and rnd.random() < 0.5 and not arch:
        hanging_sign(mb, gf, W - 0.3, 2.3, out=0.8, w=0.55, h=0.65, sign_tint=(0.12, 0.2, 0.15),
                     frame_tint=(0.06, 0.06, 0.06))


def market_cross(mb, *, seed=82):
    """Old Town landmark: octagonal butter cross 7.4 m across, three stone steps, eight columns
    carrying a stone frieze, an octagonal slate roof, a timber lantern and a weather vane finial
    (about 12 m). Pivot bottom centre."""
    lod = mb.lod
    st = (0.86, 0.82, 0.74)
    n = 8
    segs = 8 if lod < 2 else 6

    def octo(r, rot=math.pi / 8):
        return [(r * math.cos(rot + 2 * math.pi * i / n), r * math.sin(rot + 2 * math.pi * i / n)) for i in range(n)]

    z = 0.0
    for k, (r, h) in enumerate(((4.4, 0.22), (4.0, 0.22), (3.6, 0.22))):
        poly = octo(r)
        ring_band(mb, poly, z, z + h, 0.0, [True] * n, STONE, st, top=False, bottom=False) if lod < 2 else None
        if lod == 2:
            for fr, L in _poly_frames(poly):
                fquad(mb, fr, 0.0, L, z, z + h, 0.0, STONE, st)
        z += h
        mb.face([Vector((x, y, z)) for x, y in poly], STONE if k < 2 else COBBLE, st if k < 2 else WHITE, ZUP)
    zb = z
    rc = 3.2
    zc = zb + 3.2
    for (x, y) in octo(rc):
        cyl(mb, (x, y, zb), (x, y, zc), 0.22, segs, STONE, st, cap_b=False)
        if lod < 2:
            wbox(mb, x - 0.3, x + 0.3, y - 0.3, y + 0.3, zb, zb + 0.35, STONE, st, skip=("-z",))
            wbox(mb, x - 0.3, x + 0.3, y - 0.3, y + 0.3, zc - 0.3, zc, STONE, st, skip=("-z",))
    # frieze ring (with a lower face inside)
    fz0, fz1 = zc, zc + 1.0
    poly = octo(rc + 0.35)
    for fr, L in _poly_frames(poly):
        fquad(mb, fr, 0.0, L, fz0, fz1, 0.0, STONE, st)
        if lod < 2:
            fquad(mb, fr, 0.0, L, fz0, fz1, -0.5, STONE, (0.7, 0.67, 0.6), facing=-1)
            fbox(mb, fr, -0.05, L + 0.05, fz1 - 0.15, fz1, 0.0, 0.12, STONE, st, skip=("back", "left", "right"))
    inner = octo(rc - 0.15)
    mb.face([Vector((x, y, fz0)) for x, y in inner], STONE, (0.6, 0.58, 0.54), -ZUP)
    # roof: octagonal pyramid
    ro = octo(rc + 0.7)
    rz = fz1 + 0.05
    apex = rz + 3.0
    for i in range(n):
        a, b = ro[i], ro[(i + 1) % n]
        mb.face([Vector((a[0], a[1], rz)), Vector((b[0], b[1], rz)), Vector((0, 0, apex))], SLATE, WHITE, None)
        if lod < 2:
            cyl(mb, (a[0], a[1], rz), (0, 0, apex), 0.06, 3, STONE, (0.62, 0.64, 0.68), cap_b=False)
    for i in range(n):
        a, b = ro[i], ro[(i + 1) % n]
        mb.face([Vector((a[0], a[1], rz)), Vector((b[0], b[1], rz)), Vector((0, 0, rz))], STONE, (0.55, 0.53, 0.5),
                -ZUP)
    # lantern + finial
    lz = apex - 0.6
    lr = 0.55
    cyl(mb, (0, 0, lz), (0, 0, lz + 1.2), lr, 8 if lod < 2 else 6, WOOD, (0.9, 0.88, 0.82))
    cyl(mb, (0, 0, lz + 1.2), (0, 0, lz + 1.9), lr + 0.15, 8 if lod < 2 else 6, SLATE, WHITE, r2=0.03)
    if lod < 2:
        cyl(mb, (0, 0, lz + 1.9), (0, 0, lz + 2.9), 0.03, 4, METAL, (0.6, 0.5, 0.2))
        mb.face([Vector((0, -0.02, lz + 2.55)), Vector((0.6, -0.02, lz + 2.55)), Vector((0.6, -0.02, lz + 2.75)),
                 Vector((0.0, -0.02, lz + 2.8))], METAL, (0.6, 0.5, 0.2), (0, -1, 0))
        mb.face([Vector((0, 0.02, lz + 2.55)), Vector((0.6, 0.02, lz + 2.55)), Vector((0.6, 0.02, lz + 2.75)),
                 Vector((0.0, 0.02, lz + 2.8))], METAL, (0.6, 0.5, 0.2), (0, 1, 0))
        # central stone shaft with the old market cross inside
        cyl(mb, (0, 0, zb), (0, 0, zb + 2.6), 0.18, 8 if lod == 0 else 4, STONE, st)
        wbox(mb, -0.08, 0.08, -0.08, 0.08, zb + 2.6, zb + 3.1, STONE, st, skip=("-z",))
        wbox(mb, -0.3, 0.3, -0.08, 0.08, zb + 2.75, zb + 2.9, STONE, st)


# ================================================================ A5 Seafront

WHEEL_R = 15.0
WHEEL_HUB = 19.0
WHEEL_N = 16


def wheel_frame(mb, *, seed=51):
    """Seafront landmark, static part of the big wheel (32 m): two raked A-frame legs either side of
    the hub (axle at 18 m), the axle, a boarding platform with steps and a ticket booth.
    Pivot bottom centre; the wheel turns in the x-z plane (faces the promenade, -y)."""
    lod = mb.lod
    Y = (0.95, 0.95, 0.95)
    seg = 6 if lod < 2 else 4
    for y in (-2.2, 2.2):
        for x in (-7.0, 7.0):
            cyl(mb, (x, y * 2.2, 0.0), (0.0, y, WHEEL_HUB), 0.38, seg, GALV, Y, cap_b=False)
        if lod < 2:
            _member(mb, (-4.0, y * 1.7, 7.0), (4.0, y * 1.7, 7.0), 0.15, GALV, Y)
        wbox(mb, -0.6, 0.6, y - 0.6, y + 0.6, WHEEL_HUB - 0.6, WHEEL_HUB + 0.6, GALV, Y)
    cyl(mb, (0, -2.9, WHEEL_HUB), (0, 2.9, WHEEL_HUB), 0.35, seg, METAL, WHITE, cap_a=True)
    for x in (-7.0, 7.0):
        for y in (-4.84, 4.84):
            wbox(mb, x - 0.8, x + 0.8, y - 0.8, y + 0.8, 0.0, 0.5, CONCRETE, CONC_T, skip=("-z",))
    # boarding platform under the wheel bottom with steps and a booth
    zp = 1.2
    wbox(mb, -4.0, 4.0, -6.0, -1.0, 0.0, zp, CONCRETE, CONC_T, skip=("-z",))
    for k in range(4):
        wbox(mb, -1.5, 1.5, -6.0 - 0.35 * (k + 1), -6.0 - 0.35 * k, 0.0, zp - 0.3 * k - 0.3, CONCRETE, CONC_T,
             skip=("-z",)) if lod < 2 else None
    if lod < 2:
        rail_run(mb, (-4.0, -6.0, 0), (-1.6, -6.0, 0), zp, 1.0, GALV, SEA_RAIL)
        rail_run(mb, (1.6, -6.0, 0), (4.0, -6.0, 0), zp, 1.0, GALV, SEA_RAIL)
    if lod < 2:
        for y in (-2.2, 2.2):
            for t in (0.22, 0.45, 0.68):
                ya = y * 2.2 + (y - y * 2.2) * t
                za = WHEEL_HUB * t
                _member(mb, (-7.0 * (1 - t), ya, za), (7.0 * (1 - t), ya, za), 0.12, GALV, (0.95, 0.95, 0.95), 4)
            for a, b in ((0.22, 0.45), (0.45, 0.68)):
                for sx in (-1, 1):
                    pa = Vector((sx * 7.0 * (1 - a), y * 2.2 + (y - y * 2.2) * a, WHEEL_HUB * a))
                    pb = Vector((-sx * 7.0 * (1 - b), y * 2.2 + (y - y * 2.2) * b, WHEEL_HUB * b))
                    _member(mb, pa, pb, 0.08, GALV, (0.95, 0.95, 0.95), 4)
        for x in (-7.0, 7.0):
            for t in (0.3, 0.6):
                _member(mb, (x * (1 - t), -4.84 + 2.64 * t, WHEEL_HUB * t), (x * (1 - t), 4.84 - 2.64 * t, WHEEL_HUB * t),
                        0.1, GALV, (0.95, 0.95, 0.95), 4)
        # boarding canopy on four posts
        for (x, y) in ((-3.0, -5.6), (3.0, -5.6), (-3.0, -2.6), (3.0, -2.6)):
            cyl(mb, (x, y, zp), (x, y, zp + 2.6), 0.06, 6, GALV, SEA_RAIL)
        mb.face([Vector((-3.3, -5.9, zp + 2.75)), Vector((3.3, -5.9, zp + 2.75)), Vector((3.3, -2.3, zp + 2.6)),
                 Vector((-3.3, -2.3, zp + 2.6))], FABRIC, (0.9, 0.15, 0.2), ZUP)
        mb.face([Vector((-3.3, -5.9, zp + 2.75)), Vector((3.3, -5.9, zp + 2.75)), Vector((3.3, -2.3, zp + 2.6)),
                 Vector((-3.3, -2.3, zp + 2.6))], FABRIC, (0.9, 0.15, 0.2), -ZUP)
        rail_run(mb, (-4.0, -6.0, 0), (-4.0, -1.0, 0), zp, 1.0, GALV, SEA_RAIL)
        rail_run(mb, (4.0, -1.0, 0), (4.0, -6.0, 0), zp, 1.0, GALV, SEA_RAIL)
    wbox(mb, 4.6, 7.0, -6.5, -4.3, 0.0, 2.5, WOOD, (0.9, 0.2, 0.2), skip=("-z",))
    prism_along(mb, (4.4, -5.4, 0), (7.2, -5.4, 0), [(-1.4, 2.4), (0.0, 3.0), (1.4, 2.4)], WOOD, (0.95, 0.95, 0.93))
    if lod < 2:
        fr = Frame((4.6, -6.5, 0), (1, 0))
        fquad(mb, fr, 0.4, 2.0, 1.1, 2.1, 0.01, GLASS, WHITE, uv="u")
        fquad(mb, fr, 0.2, 2.2, 2.15, 2.45, 0.02, SIGN, (0.98, 0.85, 0.2), uv="u")


def wheel_rotor(mb, *, seed=52):
    """Turning part of the big wheel: two rims (R 15 m, 2.4 m apart), 16 spokes per side to the hub,
    cross ties and gondola hangers, bulb lights on the rims (M_Emissive_Lights, warm white).
    Pivot at the hub centre: place at (0, 0, 18) on Seafront_BigWheel_Frame and rotate about Y in Unity.
    Gondolas hang from the hangers at radius 15 m, angle k * 22.5 degrees."""
    lod = mb.lod
    Y = (0.95, 0.95, 0.95)
    R = WHEEL_R
    nr = 32 if lod == 0 else (24 if lod == 1 else 16)
    seg = 4 if lod < 2 else 3

    def pt(a, r, y):
        return Vector((r * math.cos(a), y, r * math.sin(a)))

    for y in (-1.2, 1.2):
        for k in range(nr):
            a0, a1 = 2 * math.pi * k / nr, 2 * math.pi * (k + 1) / nr
            _member(mb, pt(a0, R, y), pt(a1, R, y), 0.22, GALV, Y, seg)
            if lod < 2:
                _member(mb, pt(a0, R - 1.0, y), pt(a1, R - 1.0, y), 0.1, GALV, Y, 3)
        for k in range(WHEEL_N if lod < 2 else 8):
            a = 2 * math.pi * k / (WHEEL_N if lod < 2 else 8)
            _member(mb, pt(a, 0.5, y * 1.6), pt(a, R, y), 0.08 if lod < 2 else 0.1, GALV, Y, 3)
    cyl(mb, (0, -2.0, 0), (0, 2.0, 0), 0.9, 8 if lod < 2 else 6, GALV, Y, cap_a=True)
    for k in range(WHEEL_N):
        a = 2 * math.pi * k / WHEEL_N
        _member(mb, pt(a, R, -1.2), pt(a, R, 1.2), 0.12, GALV, Y, seg)
        if lod < 2:
            # bulbs on the rims between spokes
            for y in (-1.31, 1.31):
                for t in (0.25, 0.5, 0.75):
                    b = a + 2 * math.pi * t / WHEEL_N
                    c = pt(b, R + 0.25, y)
                    s = 0.14
                    nrm = (0, -1, 0) if y < 0 else (0, 1, 0)
                    mb.face([c + Vector((-s, 0, -s)), c + Vector((s, 0, -s)), c + Vector((s, 0, s)),
                             c + Vector((-s, 0, s))], LIGHT, (1.0, 0.85, 0.6), nrm)


def wheel_gondola(mb, *, seed=53):
    """Enclosed big-wheel gondola (2.2 x 1.8 x 2.3 m), colour by vertex tint, glazed band and roof cap.
    Pivot at the hang point on top (z 0), body below; it hangs from the rotor's hangers."""
    lod = mb.lod
    col = HUT_COLS[seed % len(HUT_COLS)]
    hw, hd = 1.1, 0.9
    zt, zb = -0.5, -2.8
    if lod == 2:
        # far: one coloured box with a glazed band (keeps the wheel readable; never culled before 3 %)
        wbox(mb, -hw, hw, -hd, hd, zb, zt, GALV, col, skip=("-z",))
        fquad(mb, Frame((-hw, -hd, 0), (1, 0)), 0.1, 2 * hw - 0.1, zb + 1.0, zt - 0.25, 0.01, GLASS, WHITE, uv="u")
        fquad(mb, Frame((hw, hd, 0), (-1, 0)), 0.1, 2 * hw - 0.1, zb + 1.0, zt - 0.25, 0.01, GLASS, WHITE, uv="u")
        return
    wbox(mb, -hw, hw, -hd, hd, zb, zb + 1.0, GALV, col)
    wbox(mb, -hw, hw, -hd, hd, zt - 0.25, zt, GALV, col, skip=("-z",))
    if lod == 0:
        for frm, L in _poly_frames(rect(-hw, -hd, hw, hd)):
            fquad(mb, frm, 0.06, L - 0.06, zb + 1.0, zt - 0.25, -0.03, GLASS, WHITE, uv="u")
            for u in (0.0, L):
                fbox(mb, frm, u - 0.05, u + 0.05, zb + 1.0, zt - 0.25, -0.05, 0.0, GALV, col, skip=("back", "top", "bottom"))
        cyl(mb, (0, 0, zt), (0, 0, 0.0), 0.06, 4, METAL, WHITE)
    else:
        wbox(mb, -hw + 0.03, hw - 0.03, -hd + 0.03, hd - 0.03, zb + 1.0, zt - 0.25, GLASS, WHITE, skip=("-z", "+z"))
        cyl(mb, (0, 0, zt), (0, 0, 0.0), 0.06, 3, METAL, WHITE, cap_b=False)
    prism_along(mb, (-hw - 0.1, 0, 0), (hw + 0.1, 0, 0), [(-hd - 0.1, zt), (0.0, zt + 0.25), (hd + 0.1, zt)], GALV,
                (0.95, 0.95, 0.93))


def arcade(mb, *, seed=54):
    """Seafront amusement arcade 16 x 14 m, 2 storeys of painted render with an art-deco stepped
    parapet, a deep fascia for the arcade name, an open frontage (glass doors and shutters up),
    bulb lights around the fascia and a striped canopy. Pivot front-left."""
    lod = mb.lod
    W, D = 16.0, 14.0
    zg, ze = 4.2, 8.0
    rt = (0.96, 0.95, 0.92)
    accent = (0.15, 0.55, 0.75)
    poly = rect(0, 0, W, D)
    (ff, _), (fr_r, _), (fb, _), (fl, _) = _poly_frames(poly)
    front = Wall(mb, ff, W, 0.0, ze, PAINTED, rt, extra_z=(zg,))
    # open frontage: four glazed bays between pilasters
    for k in range(4):
        u = 0.6 + k * 3.8
        front.door(u, 0.0, u + 3.2, 3.0, tint=(0.25, 0.25, 0.28), dmat=GLASS, recess=0.5, frame=(0.85, 0.85, 0.85))
    for k in range(5):
        u = 1.0 + k * 3.0
        front.win(u, zg + 1.6, u + 2.0, zg + 3.0, bars=2, rows=1, frame=WHITE, fmat=WOOD, sill=(PAINTED, accent),
                  lintel=(PAINTED, accent))
    front.build()
    for frm, L in ((fr_r, D), (fl, D)):
        w = Wall(mb, frm, L, 0.0, ze, PAINTED, rt)
        for u in (3.0, 7.0, 11.0):
            w.win(u - 0.7, zg + 1.6, u + 0.7, zg + 3.0, bars=2, frame=WHITE, sill=(PAINTED, accent))
        if frm is fl:
            w.door(D - 2.2, 0.0, D - 1.2, 2.2, tint=(0.3, 0.32, 0.35), dmat=GALV)
        w.build()
        if lod < 2:
            for z in (zg + 0.5, zg + 0.75, zg + 1.0):
                fbox(mb, frm, 0.0, L - 0.4, z, z + 0.1, 0.0, 0.05, PAINTED, accent, skip=("back", "left"))
    fquad(mb, fb, 0.0, W, 0.0, ze, 0.0, PAINTED, (0.9, 0.89, 0.86))
    # fascia band for the name, with bulbs
    fbox(mb, ff, 0.0, W, 3.1, zg + 1.2, 0.0, 0.25, PAINTED, accent, skip=("back",))
    fbox(mb, ff, 0.6, W - 0.6, 3.4, zg + 0.9, 0.0, 0.27, SIGN, (0.98, 0.9, 0.3), uv="u", skip=("back",))
    if lod < 2:
        n = 24 if lod == 0 else 12
        for k in range(n + 1):
            u = 0.3 + (W - 0.6) * k / n
            for z in (3.2, zg + 1.08):
                fquad(mb, ff, u - 0.07, u + 0.07, z - 0.07, z + 0.07, 0.28, LIGHT, (1.0, 0.82, 0.55))
    # pilasters
    for k in range(5):
        u = k * 3.8
        if lod == 0:
            bevel_fbox(mb, ff, u, min(W, u + 0.6), 0.0, 3.1, -0.01, 0.2, PAINTED, accent, b=0.03)
            bevel_fbox(mb, ff, u - 0.08, min(W, u + 0.6) + 0.08, 2.75, 3.1, 0.15, 0.32, PAINTED, rt, b=0.025)
        else:
            fbox(mb, ff, u, min(W, u + 0.6), 0.0, 3.1, 0.0, 0.2, PAINTED, accent, skip=("back",))
    # vertical fin sign on the left corner (ARCADE, TextMeshPro on both faces) with bulbs on its edge
    fin = Frame((0.0, 0.0, 0.0), (0.0, -1.0))
    fbox(mb, fin, -0.2, 1.4, zg + 0.2, ze + 2.4, -0.55, -0.3, PAINTED, accent)
    for side in (1, -1):
        fquad(mb, fin, -0.1, 1.3, zg + 0.4, ze + 2.2, -0.295 if side > 0 else -0.555, SIGN, (0.98, 0.9, 0.3), uv="u",
              facing=side)
    if lod < 2:
        for k in range(14 if lod == 0 else 7):
            z = zg + 0.4 + (ze + 1.8 - zg) * k / (13 if lod == 0 else 6)
            fquad(mb, Frame((0.3, -1.42, 0.0), (1.0, 0.0)), 0.07, 0.18, z, z + 0.11, 0.0, LIGHT, (1.0, 0.82, 0.55))
        # roof plant
        for x in (4.0, 11.0):
            wbox(mb, x, x + 1.6, 9.0, 10.2, ze, ze + 1.1, GALV, (0.85, 0.86, 0.86), skip=("-z",))
        cyl(mb, (7.5, 11.5, ze), (7.5, 11.5, ze + 1.4), 0.25, 6, GALV, WHITE)
        downpipe(mb, fb, 0.3, ze, gutter_out=0.3)
        downpipe(mb, fb, W - 0.3, ze, gutter_out=0.3)
    # art-deco stepped parapet
    ring_band(mb, poly, ze - 0.25, ze, 0.08, [True, True, False, True], PAINTED, accent)
    for (a, b, h) in ((W / 2 - 4.0, W / 2 + 4.0, 1.7), (W / 2 - 2.0, W / 2 + 2.0, 2.6)):
        fbox(mb, ff, a, b, ze + 0.88, ze + h, -0.25, 0.0, PAINTED, rt, skip=("bottom",))
    fbox(mb, ff, W / 2 - 1.6, W / 2 + 1.6, ze + 0.9, ze + 2.1, 0.0, 0.03, SIGN, (0.98, 0.4, 0.5), uv="u",
         skip=("back",))
    parapet(mb, poly, ze, 0.8, PAINTED, rt, cop_mat=PAINTED, cop_tint=accent)
    # striped canopy over the frontage
    if lod < 2:
        nst = 16
        for k in range(nst):
            u0, u1 = W * k / nst, W * (k + 1) / nst
            col = (0.9, 0.15, 0.2) if k % 2 == 0 else (0.97, 0.96, 0.92)
            mb.face([ff.p(u0, 3.05, 0.25), ff.p(u1, 3.05, 0.25), ff.p(u1, 2.7, 1.6), ff.p(u0, 2.7, 1.6)], FABRIC, col,
                    -ZUP * 0.0 + ZUP + ff.N * 0.3)


def beach_huts(mb, *, n=5, seed=55):
    """Row of n beach huts, 2.5 m each (2.4 x 2.6 m huts with 0.1 m gaps), timber boarding in seaside
    colours, pitched roofs, double doors, a raised timber deck. Pivot front-left."""
    rnd = random.Random(seed)
    lod = mb.lod
    hw, D, zf = 2.4, 2.6, 0.35
    for i in range(n):
        x0 = i * 2.5
        col = HUT_COLS[(i * 3 + seed) % len(HUT_COLS)]
        trim = (0.97, 0.96, 0.93)
        poly = rect(x0, 0.0, x0 + hw, D)
        (ff, _), (fr_r, _), (fb, _), (fl, _) = _poly_frames(poly)
        zw = zf + 2.0
        front = Wall(mb, ff, hw, zf, zw, WOOD, col)
        front.door(0.3, zf, 1.2, zf + 1.85, tint=trim if i % 2 else col, frame=trim, recess=0.06)
        front.door(1.2, zf, 2.1, zf + 1.85, tint=trim if i % 2 else col, frame=trim, recess=0.06)
        front.build()
        for frm, L in ((fr_r, D), (fl, D)):
            fquad(mb, frm, 0.0, L, zf, zw, 0.0, WOOD, col)
        fquad(mb, fb, 0.0, hw, zf, zw, 0.0, WOOD, col)
        rise = 0.9
        for frm in (ff, fb):
            mb.face([frm.p(0.0, zw), frm.p(hw, zw), frm.p(hw / 2, zw + rise)], WOOD, col if frm is fb else trim, frm.N)
        prof = [(-(hw / 2 + 0.15), zw - 0.1), (0.0, zw + rise + 0.03), (hw / 2 + 0.15, zw - 0.1)]
        prism_along(mb, (x0 + hw / 2, -0.25, 0), (x0 + hw / 2, D + 0.1, 0), prof, FLAT,
                    (0.55, 0.58, 0.6) if rnd.random() < 0.5 else (0.75, 0.35, 0.3))
        # deck and stilts
        fbox(mb, ff, -0.05, hw + 0.05, zf - 0.08, zf, 0.0, 0.8, WOOD, (0.7, 0.62, 0.5), skip=("back",))
        wbox(mb, x0, x0 + hw, 0.0, D, 0.0, zf, WOOD, (0.45, 0.4, 0.34), skip=("-z", "+z"))


def lifeguard_hut(mb, *, seed=56):
    """RNLI-style lifeguard lookout: timber hut on a 2.4 m steel frame, wrap-round windows, stair,
    red/yellow flag on a pole, rescue board rack. Pivot bottom centre."""
    lod = mb.lod
    red, yel = (0.85, 0.12, 0.1), (0.98, 0.8, 0.1)
    hw, hd = 1.8, 1.6
    zf = 2.4
    zw = zf + 2.4
    for x in (-hw + 0.15, hw - 0.15):
        for y in (-hd + 0.15, hd - 0.15):
            _member(mb, (x, y, 0.0), (x, y, zf), 0.09, GALV, WHITE)
    if lod < 2:
        _member(mb, (-hw + 0.15, -hd + 0.15, 0.3), (hw - 0.15, -hd + 0.15, zf - 0.2), 0.05, GALV, WHITE)
        _member(mb, (-hw + 0.15, hd - 0.15, 0.3), (hw - 0.15, hd - 0.15, zf - 0.2), 0.05, GALV, WHITE)
    wbox(mb, -hw - 0.6, hw + 0.2, -hd - 0.2, hd + 0.2, zf - 0.15, zf, WOOD, (0.6, 0.55, 0.48))
    poly = rect(-hw + 0.1, -hd + 0.1, hw - 0.1, hd - 0.1)
    for i, (frm, L) in enumerate(_poly_frames(poly)):
        w = Wall(mb, frm, L, zf, zw, WOOD, red)
        if i != 2:
            w.win(0.3, zf + 1.1, L - 0.3, zf + 2.1, bars=3, frame=(0.95, 0.95, 0.95))
        else:
            w.door(L / 2 - 0.45, zf, L / 2 + 0.45, zf + 2.0, tint=yel, frame=(0.95, 0.95, 0.95))
        w.build()
    flat_roof(mb, rect(-hw - 0.2, -hd - 0.2, hw + 0.2, hd + 0.2), zw + 0.15, tint=(0.95, 0.95, 0.95))
    wbox(mb, -hw - 0.2, hw + 0.2, -hd - 0.2, hd + 0.2, zw, zw + 0.15, WOOD, yel, skip=("+z",))
    # stair at the back
    if lod < 2:
        for k in range(8):
            z = zf - 0.3 * (k + 1)
            y = hd + 0.3 + 0.28 * k
            wbox(mb, -0.5, 0.5, y, y + 0.28, z, z + 0.05, GALV, WHITE) if z > 0 else None
    # flag pole
    cyl(mb, (hw - 0.2, -hd - 0.1, zw), (hw - 0.2, -hd - 0.1, zw + 3.0), 0.04, 4, GALV, WHITE)
    if lod < 2:
        for k, c in enumerate((red, yel)):
            f = [Vector((hw - 0.17, -hd - 0.1, zw + 2.3 + 0.35 * k)), Vector((hw + 0.9, -hd - 0.1, zw + 2.3 + 0.35 * k)),
                 Vector((hw + 0.9, -hd - 0.1, zw + 2.65 + 0.35 * k)), Vector((hw - 0.17, -hd - 0.1, zw + 2.65 + 0.35 * k))]
            mb.face(f, FABRIC, c, (0, -1, 0), uv="u")
            mb.face(f, FABRIC, c, (0, 1, 0), uv="u")
    fbox(mb, Frame((-hw + 0.1, -hd + 0.1, 0), (1, 0)), 0.4, 2 * hw - 0.6, zw - 0.32, zw - 0.02, 0.0, 0.05, SIGN,
         (0.98, 0.8, 0.1), uv="u", skip=("back",))


def promenade(mb, *, W=10.0, steps=False, seed=57):
    """Sea wall + promenade edge, W m long: curved concrete wave wall dropping 3 m to the beach (-y),
    granite coping and seafront railings in pale green-blue, lamp sockets every 10 m. steps=True
    cuts a 3 m flight of steps down to the sand in the middle. Pivot front-left at promenade
    level; the beach (M_Sand) is at z -3.0 in front of the wall."""
    lod = mb.lod
    fr = Frame((0.0, 0.0, 0.0), (1.0, 0.0))
    zs = -3.0
    a0, a1 = (W / 2 - 1.5, W / 2 + 1.5) if steps else (W, W)
    # curved wave wall profile (concave face towards the sea)
    prof = [(0.0, 0.0), (-0.05, -0.6), (-0.25, -1.3), (-0.6, -2.1), (-1.1, zs)]
    if lod == 2:
        prof = [(0.0, 0.0), (-0.3, -1.3), (-1.1, zs)]
    for (u0, u1) in ((0.0, a0), (a1, W)):
        if u1 - u0 < 1e-3:
            continue
        for i in range(len(prof) - 1):
            (da, za), (db, zb) = prof[i], prof[i + 1]
            mb.face([fr.p(u0, za, -da), fr.p(u1, za, -da), fr.p(u1, zb, -db), fr.p(u0, zb, -db)], CONCRETE, (0.8, 0.8, 0.77),
                    fr.N)
        # coping and railing
        fbox(mb, fr, u0, u1, -0.05, 0.12, -0.5, 0.12, STONE, (0.75, 0.74, 0.72),
             skip=("back",) + (("left",) if u0 > 0 else ()) if lod == 0 else ("back", "left", "right", "bottom"))
        rail_run(mb, fr.p(u0 + 0.05, 0, -0.2), fr.p(u1 - 0.05, 0, -0.2), 0.12, 1.0, GALV, SEA_RAIL, spacing=1.25, rails=3)
    if steps:
        n = 10 if lod < 2 else 0
        if lod == 2:
            mb.face([Vector((a0, 0.0, 0.0)), Vector((a1, 0.0, 0.0)), Vector((a1, -3.6, zs)), Vector((a0, -3.6, zs))],
                    CONCRETE, CONC_T, (0, -1, 1))
        for k in range(n):
            z = -0.3 * (k + 1)
            y = -0.35 * k
            wbox(mb, a0, a1, y - 0.35 - 0.12, y - 0.12 + (0.6 if k == 0 else 0.0), zs, z + 0.3, CONCRETE, CONC_T,
                 skip=("-z",))
        for u in (a0, a1):
            wbox(mb, u - 0.15, u + 0.15, -3.6, 0.0, zs, 0.15, CONCRETE, CONC_T, skip=("-z",))
    # lamp socket plinth (place Lamp_Victorian on it)
    if lod < 2:
        wbox(mb, W / 2 - 0.25 + (2.5 if steps else 0.0), W / 2 + 0.25 + (2.5 if steps else 0.0), 0.3, 0.8, 0.0, 0.25,
             STONE, (0.75, 0.74, 0.72), skip=("-z",))


def beach_bar(mb, *, seed=58):
    """Timber beach bar kiosk 6 x 4 m: serving hatch with a raised shutter on the sea side, bar
    counter, corrugated roof with an overhang, chalkboard menu and name board. Pivot front-left."""
    lod = mb.lod
    W, D, zw = 6.0, 4.0, 2.8
    col = (0.25, 0.55, 0.65)
    poly = rect(0, 0, W, D)
    (ff, _), (fr_r, _), (fb, _), (fl, _) = _poly_frames(poly)
    front = Wall(mb, ff, W, 0.0, zw, WOOD, col)

    def hatch(m, fr):
        fbox(m, fr, 0.8, 5.2, 0.0, 1.05, 0.0, 0.45, WOOD, (0.6, 0.45, 0.3), skip=("back",))
        fquad(m, fr, 0.8, 5.2, 1.05, 2.2, -0.6, WOOD, (0.3, 0.25, 0.2))
        for u in (0.8, 5.2):
            m.face([fr.p(u, 1.05, 0), fr.p(u, 1.05, -0.6), fr.p(u, 2.2, -0.6), fr.p(u, 2.2, 0)], WOOD, col,
                   fr.U if u < 3 else -fr.U)
        m.face([fr.p(0.8, 2.2, 0), fr.p(5.2, 2.2, 0), fr.p(5.2, 2.2, -0.6), fr.p(0.8, 2.2, -0.6)], WOOD, col, -ZUP)
        if m.lod < 2:
            m.face([fr.p(0.7, 2.2, 0.02), fr.p(5.3, 2.2, 0.02), fr.p(5.3, 2.75, 1.1), fr.p(0.7, 2.75, 1.1)], WOOD,
                   (0.95, 0.95, 0.92), -fr.N * 0.0 + ZUP)
    front.hole(0.8, 1.05, 5.2, 2.2, hatch)
    front.build()
    for frm, L in ((fr_r, D), (fl, D)):
        w = Wall(mb, frm, L, 0.0, zw, WOOD, col)
        if frm is fl:
            w.door(1.5, 0.0, 2.4, 2.1, tint=(0.95, 0.95, 0.92), frame=(0.95, 0.95, 0.92))
        w.build()
    fquad(mb, fb, 0.0, W, 0.0, zw, 0.0, WOOD, col)
    ov = 0.6
    mb.face([Vector((-ov, -ov - 0.4, zw + 0.3)), Vector((W + ov, -ov - 0.4, zw + 0.3)), Vector((W + ov, D + ov, zw + 0.05)),
             Vector((-ov, D + ov, zw + 0.05))], GALV, (0.85, 0.88, 0.9), ZUP)
    mb.face([Vector((-ov, -ov - 0.4, zw + 0.22)), Vector((W + ov, -ov - 0.4, zw + 0.22)), Vector((W + ov, D + ov, zw - 0.03)),
             Vector((-ov, D + ov, zw - 0.03))], WOOD, (0.9, 0.9, 0.88), -ZUP)
    fbox(mb, ff, 0.5, W - 0.5, zw + 0.3, zw + 0.85, ov + 0.4, ov + 0.45, SIGN, (0.98, 0.95, 0.85), uv="u")
    if lod < 2:
        fbox(mb, ff, 5.4, 5.95, 0.0, 1.2, 0.3, 0.35, SIGN, (0.08, 0.1, 0.09), uv="u")
        for u in (-0.4, W + 0.4):
            cyl(mb, ff.p(u, 0.0, 0.9), ff.p(u, zw + 0.27, 0.9), 0.06, 4, WOOD, (0.9, 0.9, 0.88))
        for k in range(16):
            u = -0.3 + (W + 0.6) * (k + 0.5) / 16
            sag = 0.25 * math.sin(math.pi * ((k + 0.5) / 16 * 2 % 1))
            fquad(mb, ff, u - 0.06, u + 0.06, zw - 0.05 - sag, zw + 0.07 - sag, 0.92, LIGHT,
                  (1.0, 0.8, 0.45) if k % 3 else (0.6, 0.85, 1.0))
        for u in (1.4, 2.6, 3.8, 5.0):
            p = ff.p(u, 0.0, 0.95)
            cyl(mb, (p.x, p.y, 0.0), (p.x, p.y, 0.72), 0.035, 4, METAL, WHITE)
            cyl(mb, (p.x, p.y, 0.72), (p.x, p.y, 0.78), 0.2, 8 if lod == 0 else 6, WOOD, (0.6, 0.45, 0.3), cap_a=True)
    if lod == 0:
        for frm, L in ((ff, W), (fr_r, D), (fb, W), (fl, D)):
            for k in range(1, int(L / 0.45)):
                u = k * 0.45
                if frm is ff and 0.7 < u < 5.3:
                    continue
                if frm is fl and 1.4 < u < 2.5:
                    continue
                fbox(mb, frm, u - 0.025, u + 0.025, 0.05, zw - 0.05, 0.0, 0.025, WOOD, col, skip=("back", "top", "bottom"))


def groyne(mb, *, L=12.0, seed=59):
    """Timber groyne running down the beach (along -y from the pivot), posts and planks, weathered."""
    lod = mb.lod
    wt = (0.42, 0.36, 0.3)
    fr = Frame((0.0, 0.0, 0.0), (0.0, -1.0))
    n = int(L / 1.5)
    for k in range(n + 1):
        u = L * k / n
        h = 1.3 - 0.6 * (k / n)
        fbox(mb, fr, u - 0.12, u + 0.12, -0.3, h, -0.12, 0.12, WOOD, wt)
    if lod < 2:
        for k in range(n):
            u0, u1 = L * k / n, L * (k + 1) / n
            h = 1.1 - 0.6 * ((k + 0.5) / n)
            fbox(mb, fr, u0, u1, -0.3, h, 0.12, 0.2, WOOD, (0.5, 0.44, 0.36), skip=("left", "right"))
