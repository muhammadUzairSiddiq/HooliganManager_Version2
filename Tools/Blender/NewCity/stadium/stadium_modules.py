"""Riverside Stadium kit (WP4b) geometry.

Same build frame as the building kit: x along the street facade (viewer's right), y into the
building, z up; the street facade is at y=0 and faces -y. kitlib.make_object turns the mesh so
that facade faces -Z in Unity and modules snap along +X.

A stand is described by a section in (s, z): s is the distance from the pitch-side face of the
pitch wall (s=0) back to the street facade (s=D). A path maps (t, s) to plan positions: a bay
runs straight along x, the corner sweeps a quarter circle round the pitch corner.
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

from kitlib import (CONCRETE, FABRIC, FLAT, GALV, GLASS, LIGHT, METAL, PAINTED, SIGN, WOOD,  # noqa: E402
                    WHITE, ZUP, FRONT, Frame, cyl, fbox, fquad, wbox)
from parts import wall_grid  # noqa: E402

CLUB_RED = (0.74, 0.07, 0.09)
SEAT_REDS = [(0.80, 0.08, 0.09), (0.74, 0.07, 0.08), (0.84, 0.10, 0.10)]
CONC_L = (1.0, 1.0, 0.97)
CONC_M = (0.84, 0.84, 0.83)
CONC_D = (0.64, 0.64, 0.64)
STEEL = (1.0, 1.0, 1.0)
MAST = (0.86, 0.87, 0.9)
ROOF_T = (0.74, 0.76, 0.8)
SIGN_DARK = (0.09, 0.1, 0.12)
GOLD = (0.86, 0.66, 0.24)
BOARD_TINTS = [CLUB_RED, (0.95, 0.95, 0.95), (0.08, 0.14, 0.42), (0.95, 0.72, 0.1)]

# ---- stand section (metres)
D = 24.0          # pitch wall face (s=0) to street facade (s=D)
T = 0.8           # row depth
R = 0.42          # row rise
N_ROWS = 24
S0 = 0.3          # pitch wall thickness
Z0 = 0.4
WALL_H = 1.2
FT = 0.4          # facade wall thickness
RS_IN, RZ_IN = 2.5, 17.5      # roof leading edge over the pitch
RS_OUT, RZ_OUT = D + 1.2, 16.2  # roof overhang over the street
RTH = 0.35
AISLE = 1.1


def zrow(i):
    return Z0 + (i + 1) * R


def sf(i):
    return S0 + i * T


def sb(i):
    return S0 + (i + 1) * T


Z_TOP = zrow(N_ROWS - 1)


def roof_z(s):
    return RZ_OUT + (RS_OUT - s) / (RS_OUT - RS_IN) * (RZ_IN - RZ_OUT)


Z_FACADE = roof_z(D)


class BayPath:
    def pos(self, t, s):
        return Vector((t, D - s, 0.0))

    def sdir(self, t):
        return Vector((0.0, -1.0, 0.0))


class CornerPath:
    C = Vector((D, D, 0.0))

    def pos(self, t, s):
        return self.C + Vector((math.cos(t), math.sin(t), 0.0)) * s

    def sdir(self, t):
        return Vector((math.cos(t), math.sin(t), 0.0))


def section(lod):
    P = [(0.0, 0.0), (0.0, WALL_H), (S0, WALL_H), (S0, zrow(0))]
    if lod == 2:
        P += [(sb(N_ROWS - 2), Z_TOP)]
    else:
        for i in range(N_ROWS - 1):
            P += [(sb(i), zrow(i)), (sb(i), zrow(i + 1))]
    P += [(D - FT, Z_TOP), (D - FT, roof_z(D - FT))]
    return P


def sweep(mb, path, ts, prof, lod):
    last = len(prof) - 2
    for k in range(len(prof) - 1):
        (sa, za), (sb_, zb) = prof[k], prof[k + 1]
        if k == last:
            mat, tint = CONCRETE, CONC_L
        elif lod == 2 and k == 3:
            mat, tint = WOOD, SEAT_REDS[0]  # the seated rake as one red slope
        elif abs(zb - za) < 1e-6:
            mat, tint = CONCRETE, CONC_M
        else:
            mat, tint = CONCRETE, CONC_D
        for t0, t1 in zip(ts[:-1], ts[1:]):
            tm = 0.5 * (t0 + t1)
            n = path.sdir(tm) * (-(zb - za)) + ZUP * (sb_ - sa)
            mb.face([path.pos(t0, sa) + ZUP * za, path.pos(t1, sa) + ZUP * za,
                     path.pos(t1, sb_) + ZUP * zb, path.pos(t0, sb_) + ZUP * zb], mat, tint, n)


def seat(mb, o, fwd, z, tint):
    """One tip-up seat: pan, two-sided back. o = back edge centre on the tread."""
    lat = Vector((-fwd.y, fwd.x, 0.0)) * 0.21
    zp = z + 0.42
    a = o + ZUP * zp
    b = o + fwd * 0.42 + ZUP * zp
    top = o - fwd * 0.07 + ZUP * (zp + 0.44)
    mb.face([a - lat, a + lat, b + lat, b - lat], WOOD, tint, ZUP)
    mb.face([a - lat, a + lat, top + lat, top - lat], WOOD, tint, fwd)
    mb.face([a - lat, a + lat, top + lat, top - lat], WOOD, tint, -fwd)


def seat_strip(mb, path, t0, t1, i, tint):
    """LOD1 seats: a row of seats as one pan and a two-sided back."""
    s_back = sb(i) - 0.1
    z = zrow(i)
    zp = z + 0.42
    p0, p1 = path.pos(t0, s_back), path.pos(t1, s_back)
    q0, q1 = path.pos(t0, s_back - 0.42), path.pos(t1, s_back - 0.42)
    r0, r1 = path.pos(t0, s_back + 0.07), path.pos(t1, s_back + 0.07)
    fwd = -path.sdir(0.5 * (t0 + t1))
    mb.face([p0 + ZUP * zp, p1 + ZUP * zp, q1 + ZUP * zp, q0 + ZUP * zp], WOOD, tint, ZUP)
    back = [p0 + ZUP * zp, p1 + ZUP * zp, r1 + ZUP * (zp + 0.44), r0 + ZUP * (zp + 0.44)]
    mb.face(back, WOOD, tint, fwd)
    mb.face(back, WOOD, tint, -fwd)


def aisle_steps(mb, path, trange):
    """Half steps up an aisle; trange(i) gives the aisle's (t0, t1) on row i."""
    for i in range(N_ROWS - 1):
        t0, t1 = trange(i)
        s_a, s_b = sb(i) - T / 2, sb(i)
        z0, z1 = zrow(i), zrow(i) + R / 2
        fwd = -path.sdir(0.5 * (t0 + t1))
        mb.face([path.pos(t0, s_a) + ZUP * z1, path.pos(t1, s_a) + ZUP * z1,
                 path.pos(t1, s_b) + ZUP * z1, path.pos(t0, s_b) + ZUP * z1], CONCRETE, CONC_L, ZUP)
        mb.face([path.pos(t0, s_a) + ZUP * z0, path.pos(t1, s_a) + ZUP * z0,
                 path.pos(t1, s_a) + ZUP * z1, path.pos(t0, s_a) + ZUP * z1], CONCRETE, (0.95, 0.8, 0.2), fwd)


def roof(mb, path, ts, lod, rib_ts=()):
    for t0, t1 in zip(ts[:-1], ts[1:]):
        tm = 0.5 * (t0 + t1)
        sd = path.sdir(tm)

        def P(t, s, dz=0.0):
            return path.pos(t, s) + ZUP * (roof_z(s) + dz)
        mb.face([P(t0, RS_IN, RTH), P(t1, RS_IN, RTH), P(t1, RS_OUT, RTH), P(t0, RS_OUT, RTH)],
                GALV, ROOF_T, ZUP)
        if lod < 2:
            mb.face([P(t0, RS_IN), P(t1, RS_IN), P(t1, RS_OUT), P(t0, RS_OUT)], GALV, (0.95, 0.95, 0.95), -ZUP)
        # deep fascia on the pitch edge
        fa, fb = RS_IN - 0.15, RS_IN
        mb.face([P(t0, fa, -0.7), P(t1, fa, -0.7), P(t1, fa, RTH + 0.15), P(t0, fa, RTH + 0.15)],
                GALV, STEEL, -sd)
        if lod < 2:
            mb.face([P(t0, fa, -0.7), P(t1, fa, -0.7), P(t1, fb, -0.7), P(t0, fb, -0.7)], GALV, STEEL, -ZUP)
            mb.face([P(t0, fa, RTH + 0.15), P(t1, fa, RTH + 0.15), P(t1, fb, RTH + 0.15), P(t0, fb, RTH + 0.15)],
                    GALV, STEEL, ZUP)
        mb.face([P(t0, RS_OUT), P(t1, RS_OUT), P(t1, RS_OUT, RTH), P(t0, RS_OUT, RTH)], GALV, STEEL, sd)
    if lod == 0:
        for t in rib_ts:
            _rib(mb, path, t)


def _rib(mb, path, t):
    lat = Vector((-path.sdir(t).y, path.sdir(t).x, 0.0)) * 0.07
    def P(s, dz):
        return path.pos(t, s) + ZUP * (roof_z(s) + RTH + dz)
    a0, a1 = P(RS_IN + 0.2, 0.0), P(RS_OUT - 0.1, 0.0)
    b0, b1 = P(RS_IN + 0.2, 0.12), P(RS_OUT - 0.1, 0.12)
    mb.face([b0 - lat, b0 + lat, b1 + lat, b1 - lat], GALV, STEEL, ZUP)
    mb.face([a0 - lat, a1 - lat, b1 - lat, b0 - lat], GALV, STEEL, -lat)
    mb.face([a0 + lat, a1 + lat, b1 + lat, b0 + lat], GALV, STEEL, lat)


def member(mb, a, b, r, lod, mat=GALV, tint=STEEL):
    cyl(mb, a, b, r, 4 if lod < 2 else 3, mat, tint, cap_b=False, smooth=False, phase=math.pi / 4)


def truss(mb, path, t, lod):
    """Cantilever roof truss standing on the deck, white steel."""
    if lod == 2:
        return
    n = 7
    s_back, s_front = D - 0.3, RS_IN + 0.4

    def bot(s):
        return path.pos(t, s) + ZUP * (roof_z(s) + RTH + 0.14)

    def top(s):
        k = (s_back - s) / (s_back - s_front)
        return bot(s) + ZUP * (4.2 - 3.6 * k)
    ss = [s_back + (s_front - s_back) * k / n for k in range(n + 1)]
    member(mb, top(ss[0]), top(ss[-1]), 0.16, lod)
    member(mb, bot(ss[0]), bot(ss[-1]), 0.13, lod)
    for k in range(n + 1):
        if lod == 0 or k % 2 == 0:
            member(mb, bot(ss[k]), top(ss[k]), 0.09, lod)
    if lod == 0:
        for k in range(n):
            member(mb, bot(ss[k]), top(ss[k + 1]), 0.08, lod)
    # backstay down to the street-side roof edge
    member(mb, top(ss[0]), path.pos(t, RS_OUT - 0.3) + ZUP * (roof_z(RS_OUT - 0.3) + RTH), 0.1, lod)


def back_boxes(mb, path, ts, lod):
    """Executive boxes on the inner back wall: glazing band, balcony slab."""
    s = D - FT
    for t0, t1 in zip(ts[:-1], ts[1:]):
        fwd = -path.sdir(0.5 * (t0 + t1))

        def P(t, z, ds=0.0):
            return path.pos(t, s - ds) + ZUP * z
        mb.face([P(t0, 11.4, 0.03), P(t1, 11.4, 0.03), P(t1, 13.6, 0.03), P(t0, 13.6, 0.03)], GLASS, WHITE, fwd,
                uv="u")
        if lod < 2:
            mb.face([P(t0, 11.3, 1.0), P(t1, 11.3, 1.0), P(t1, 11.3, 0.0), P(t0, 11.3, 0.0)], CONCRETE, CONC_L, ZUP)
            mb.face([P(t0, 11.1, 1.0), P(t1, 11.1, 1.0), P(t1, 11.3, 1.0), P(t0, 11.3, 1.0)], CONCRETE, CONC_L, fwd)
            mb.face([P(t0, 14.0, 0.03), P(t1, 14.0, 0.03), P(t1, 14.6, 0.03), P(t0, 14.6, 0.03)], PAINTED,
                    CLUB_RED, fwd)


def pitch_boards(mb, path, ts, rnd):
    for t0, t1 in zip(ts[:-1], ts[1:]):
        fwd = -path.sdir(0.5 * (t0 + t1))
        tint = rnd.choice(BOARD_TINTS)
        mb.face([path.pos(t0, -0.04) + ZUP * 0.1, path.pos(t1, -0.04) + ZUP * 0.1,
                 path.pos(t1, -0.04) + ZUP * 1.0, path.pos(t0, -0.04) + ZUP * 1.0], SIGN, tint, fwd, uv="u")


# ---------------------------------------------------------------- outer facade

def facade_seg(mb, fr, L, lod, upper="stand"):
    """One structural bay of the outer wall (half piers at both ends). Returns the top z."""
    lod0 = lod == 0
    P0, P1 = 0.45, L - 0.45
    fbox(mb, fr, 0.0, L, 0.0, 0.45, -FT, 0.08, CONCRETE, CONC_D, skip=("back", "left", "right", "bottom"))
    # concourse glazing between piers
    if lod == 2:
        fquad(mb, fr, 0.0, L, 0.45, 4.2, 0.0, GLASS, WHITE, uv="u")
    else:
        fbox(mb, fr, 0.0, P0, 0.45, 4.2, -FT, 0.22, CONCRETE, CONC_L, skip=("back", "left", "bottom", "top"))
        fbox(mb, fr, P1, L, 0.45, 4.2, -FT, 0.22, CONCRETE, CONC_L, skip=("back", "right", "bottom", "top"))
        npn = max(1, round((P1 - P0) / 1.5))
        w = (P1 - P0) / npn
        for k in range(npn):
            fquad(mb, fr, P0 + k * w, P0 + (k + 1) * w, 0.45, 4.2, -0.2, GLASS, WHITE, uv="u")
            if lod0 and k:
                u = P0 + k * w
                fbox(mb, fr, u - 0.04, u + 0.04, 0.45, 4.2, -0.2, -0.12, METAL, WHITE, skip=("back", "top", "bottom"))
        if lod0:
            fbox(mb, fr, P0, P1, 3.15, 3.23, -0.2, -0.12, METAL, WHITE, skip=("back", "left", "right"))
        mb.face([fr.p(P0, 4.2, -0.2), fr.p(P1, 4.2, -0.2), fr.p(P1, 4.2, 0.22), fr.p(P0, 4.2, 0.22)],
                CONCRETE, CONC_L, -ZUP)
    # transom band
    if lod == 2:
        fquad(mb, fr, 0.0, L, 4.2, 5.0, 0.0, CONCRETE, CONC_L)
    else:
        fbox(mb, fr, 0.0, L, 4.2, 5.0, -FT, 0.3, CONCRETE, CONC_L, skip=("back", "left", "right"))
    # upper wall with lit windows
    if upper == "stand":
        zw0, zw1, wz0, wz1 = 5.0, 11.0, 6.0, 10.0
        cs, ww = (L / 3, 2 * L / 3), 0.9
    else:
        zw0, zw1, wz0, wz1 = 5.0, 7.9, 5.6, 7.3
        n = 3 if L >= 4.5 else 2
        cs, ww = tuple((k + 0.5) * L / n for k in range(n)), 1.1
    wins = [(c - ww / 2, c + ww / 2) for c in cs]
    if lod == 2:
        fquad(mb, fr, 0.0, L, zw0, zw1, 0.0, CONCRETE, CONC_L)
        for a, b in wins:
            fquad(mb, fr, a, b, wz0, wz1, 0.02, GLASS, WHITE, uv="u")
    else:
        wall_grid(mb, fr, 0.0, L, zw0, zw1, [(a, wz0, b, wz1) for a, b in wins], CONCRETE, CONC_L)
        rec = 0.22
        for a, b in wins:
            mb.face([fr.p(a, wz0, 0), fr.p(a, wz1, 0), fr.p(a, wz1, -rec), fr.p(a, wz0, -rec)], CONCRETE, CONC_L,
                    fr.U)
            mb.face([fr.p(b, wz0, 0), fr.p(b, wz1, 0), fr.p(b, wz1, -rec), fr.p(b, wz0, -rec)], CONCRETE, CONC_L,
                    -fr.U)
            if lod0:
                mb.face([fr.p(a, wz1, 0), fr.p(b, wz1, 0), fr.p(b, wz1, -rec), fr.p(a, wz1, -rec)], CONCRETE,
                        CONC_L, -ZUP)
            fbox(mb, fr, a - 0.06, b + 0.06, wz0 - 0.12, wz0, -rec, 0.06, CONCRETE, CONC_M,
                 skip=("back",) if lod0 else ("back", "left", "right", "bottom"))
            fquad(mb, fr, a, b, wz0, wz1, -rec, GLASS, WHITE, uv="u")
        for (u0, u1, sk) in ((0.0, 0.22, "left"), (L - 0.22, L, "right")):
            fbox(mb, fr, u0, u1, zw0, zw1, 0.0, 0.3, CONCRETE, CONC_M, skip=("back", "bottom", sk))
    # club-colour band
    zb1 = zw1 + 1.6 if upper == "stand" else zw1 + 0.9
    if lod == 2:
        fquad(mb, fr, 0.0, L, zw1, zb1, 0.0, PAINTED, CLUB_RED)
    else:
        fbox(mb, fr, 0.0, L, zw1, zb1, -FT, 0.2, PAINTED, CLUB_RED, skip=("back", "left", "right"))
    if upper == "stand":
        fquad(mb, fr, 0.0, L, zb1, Z_FACADE, 0.0, METAL, (0.85, 0.85, 0.88))
        return Z_FACADE
    fbox(mb, fr, 0.0, L, zb1, zb1 + 0.25, -FT, 0.25, CONCRETE, CONC_M,
         skip=("back", "left", "right", "bottom") if lod else ("back", "left", "right"))
    return zb1


# ---------------------------------------------------------------- modules

def stand_bay(mb, *, W=10.0, seed=1):
    lod = mb.lod
    rnd = random.Random(seed)
    path = BayPath()
    ts = [0.0, W]
    sweep(mb, path, ts, section(lod), lod)
    # seats: aisle on the left of every bay
    x0, x1 = AISLE + 0.2, W - 0.15
    if lod == 0:
        n = int((x1 - x0) / 0.5)
        xs = [x0 + 0.25 + k * 0.5 for k in range(n)]
        aisle_steps(mb, path, lambda i: (0.05, AISLE - 0.05))
        for i in range(N_ROWS):
            for x in xs:
                seat(mb, path.pos(x, sb(i) - 0.1), -path.sdir(x), zrow(i), rnd.choice(SEAT_REDS))
    elif lod == 1:
        for i in range(N_ROWS):
            seat_strip(mb, path, x0, x1, i, SEAT_REDS[0])
    nseg = max(1, round(W / 5.0))
    seg = W / nseg
    for k in range(nseg):
        facade_seg(mb, Frame((k * seg, 0.0), (1, 0)), seg, lod)
    back_boxes(mb, path, [0.0, W / 2, W] if lod < 2 else ts, lod)
    pitch_boards(mb, path, [k * seg for k in range(nseg + 1)], rnd)
    roof(mb, path, ts, lod, rib_ts=[k + 1.0 for k in range(0, int(W) - 1, 2)])
    truss(mb, path, W / 2, lod)


def stand_corner(mb, *, seed=2):
    lod = mb.lod
    rnd = random.Random(seed)
    path = CornerPath()
    nseg = (8, 6, 4)[lod]
    a0, a1 = math.pi, 1.5 * math.pi
    ts = [a0 + (a1 - a0) * k / nseg for k in range(nseg + 1)]
    sweep(mb, path, ts, section(lod), lod)
    ac = 1.25 * math.pi
    for i in range(N_ROWS):
        rho = sb(i) - 0.31
        if rho < 1.2:
            continue
        g = 0.6 / rho
        halves = ((a0 + 0.12 / rho, ac - g), (ac + g, a1 - 0.12 / rho))
        if lod == 0:
            for (ha, hb) in halves:
                n = int((hb - ha) * rho / 0.5)
                if n < 1:
                    continue
                pad = ((hb - ha) - n * 0.5 / rho) / 2
                for k in range(n):
                    t = ha + pad + (k + 0.5) * 0.5 / rho
                    seat(mb, path.pos(t, sb(i) - 0.1), -path.sdir(t), zrow(i), rnd.choice(SEAT_REDS))
        elif lod == 1:
            for (ha, hb) in halves:
                cuts = [t for t in ts if ha < t < hb]
                pts = [ha] + cuts + [hb]
                for p0, p1 in zip(pts[:-1], pts[1:]):
                    seat_strip(mb, path, p0, p1, i, SEAT_REDS[0])
    if lod == 0:
        aisle_steps(mb, path, lambda i: (ac - 0.5 / max(sb(i), 1.0), ac + 0.5 / max(sb(i), 1.0)))
    # outer facade on the arc chords
    for t0, t1 in zip(ts[:-1], ts[1:]):
        a, b = path.pos(t0, D), path.pos(t1, D)
        fr, L = Frame.edge(a, b)
        facade_seg(mb, fr, L, lod)
    back_boxes(mb, path, ts, lod)
    roof(mb, path, ts, lod, rib_ts=[a0 + (a1 - a0) * (k + 0.5) / 6 for k in range(6)])
    truss(mb, path, ac, lod)


def stand_endcap(mb, *, seed=3):
    """Closes the open end of a stand run (gable screen seen from -x). Place it at the same
    pivot as the first bay of a run (L) or mirrored at the last bay's right end (R)."""
    nx = Vector((-1.0, 0.0, 0.0))

    def strip(s0, s1, z0a, z0b, z1a, z1b, mat=CONCRETE, tint=CONC_M):
        mb.face([Vector((0.0, D - s0, z0a)), Vector((0.0, D - s1, z0b)), Vector((0.0, D - s1, z1b)),
                 Vector((0.0, D - s0, z1a))], mat, tint, nx)
    strip(0.0, S0, 0.0, 0.0, WALL_H, WALL_H)
    for i in range(N_ROWS):
        s0, s1 = sf(i), (sb(i) if i < N_ROWS - 1 else D - FT)
        if i >= N_ROWS - 8:
            strip(s0, s1, 0.0, 0.0, roof_z(s0), roof_z(s1))
        else:
            strip(s0, s1, 0.0, 0.0, zrow(i), zrow(i))
    strip(D - FT, D + 0.3, 0.0, 0.0, roof_z(D - FT), roof_z(D + 0.3), CONCRETE, CONC_L)
    strip(RS_IN, RS_OUT, roof_z(RS_IN), roof_z(RS_OUT), roof_z(RS_IN) + RTH, roof_z(RS_OUT) + RTH, GALV, STEEL)


def concourse_wall(mb, *, W=10.0, seed=4):
    lod = mb.lod
    DP = 3.5
    nseg = max(1, round(W / 5.0))
    seg = W / nseg
    ztop = 0.0
    for k in range(nseg):
        ztop = facade_seg(mb, Frame((k * seg, 0.0), (1, 0)), seg, lod, upper="concourse")
    mb.face([Vector((0, 0, ztop)), Vector((W, 0, ztop)), Vector((W, DP, ztop)), Vector((0, DP, ztop))], FLAT, WHITE,
            ZUP)
    for x, n in ((0.0, (-1, 0, 0)), (W, (1, 0, 0))):
        mb.face([Vector((x, -0.3, 0)), Vector((x, DP, 0)), Vector((x, DP, ztop + 0.25)), Vector((x, -0.3, ztop + 0.25))],
                CONCRETE, CONC_L, n)
    mb.face([Vector((0, DP, 0)), Vector((W, DP, 0)), Vector((W, DP, ztop)), Vector((0, DP, ztop))], CONCRETE, CONC_M,
            (0, 1, 0))


def obox(mb, c, ax, ay, az, hx, hy, hz, mats, tint=WHITE, skip=()):
    """Oriented box: centre c, unit axes ax/ay/az, half sizes. mats: dict face->(mat, tint) or one mat.
    Faces: '+y' is the front."""
    corners = {}
    for sx in (-1, 1):
        for sy in (-1, 1):
            for sz in (-1, 1):
                corners[(sx, sy, sz)] = c + ax * (sx * hx) + ay * (sy * hy) + az * (sz * hz)
    faces = {
        "+x": [(1, -1, -1), (1, 1, -1), (1, 1, 1), (1, -1, 1)], "-x": [(-1, -1, -1), (-1, 1, -1), (-1, 1, 1), (-1, -1, 1)],
        "+y": [(-1, 1, -1), (1, 1, -1), (1, 1, 1), (-1, 1, 1)], "-y": [(-1, -1, -1), (1, -1, -1), (1, -1, 1), (-1, -1, 1)],
        "+z": [(-1, -1, 1), (1, -1, 1), (1, 1, 1), (-1, 1, 1)], "-z": [(-1, -1, -1), (1, -1, -1), (1, 1, -1), (-1, 1, -1)],
    }
    nrm = {"+x": ax, "-x": -ax, "+y": ay, "-y": -ay, "+z": az, "-z": -az}
    for key, ids in faces.items():
        if key in skip:
            continue
        m = mats.get(key, mats["*"]) if isinstance(mats, dict) else (mats, tint)
        mb.face([corners[i] for i in ids], m[0], m[1], nrm[key], uv="u" if m[0] == LIGHT else "m")


def floodlight(mb, *, seed=5):
    """Lattice floodlight mast, pivot at the base centre; lamp head faces +y (towards the pitch)."""
    lod = mb.lod
    H = 34.0
    b0, b1 = 1.3, 0.65
    sgn = ((-1, -1), (1, -1), (1, 1), (-1, 1))

    def leg(k, z):
        h = b0 + (b1 - b0) * z / H
        return Vector((sgn[k][0] * h, sgn[k][1] * h, z))
    wbox(mb, -1.9, 1.9, -1.9, 1.9, 0.0, 0.4, CONCRETE, CONC_M, skip=("-z",))
    for k in range(4):
        cyl(mb, leg(k, 0.4), leg(k, H), 0.17, (6, 4, 3)[lod], GALV, MAST, cap_b=False, smooth=lod == 0)
    if lod < 2:
        zs = [0.4 + 3.0 * j for j in range(1, 12)] + [H]
        prev = 0.4
        for j, z in enumerate(zs):
            for k in range(4):
                kk = (k + 1) % 4
                member(mb, leg(k, z), leg(kk, z), 0.07, lod, tint=MAST)
                if lod == 0:
                    member(mb, leg(k, prev), leg(kk, z), 0.06, lod, tint=MAST)
                    member(mb, leg(kk, prev), leg(k, z), 0.06, lod, tint=MAST)
                elif j % 2 == 0:
                    member(mb, leg(k, prev), leg(kk, z), 0.07, lod, tint=MAST)
            prev = z
        # platform with a rail
        wbox(mb, -1.7, 1.7, -0.6, 2.2, H - 0.15, H, GALV, MAST)
        if lod == 0:
            for (a, b) in (((-1.7, 2.2), (1.7, 2.2)), ((-1.7, -0.6), (-1.7, 2.2)), ((1.7, -0.6), (1.7, 2.2))):
                member(mb, Vector((a[0], a[1], H + 1.0)), Vector((b[0], b[1], H + 1.0)), 0.04, lod, tint=MAST)
    # tilted lamp head
    tilt = math.radians(25.0)
    f = Vector((0.0, math.cos(tilt), -math.sin(tilt)))
    rx = Vector((1.0, 0.0, 0.0))
    up = rx.cross(f)
    hc = Vector((0.0, 1.4, H + 2.6))
    obox(mb, hc - f * 0.15, rx, f, up, 3.2, 0.15, 2.1, {"*": (METAL, WHITE), "+y": (METAL, (0.5, 0.5, 0.5))})
    if lod == 0:
        for c in range(6):
            for r in range(4):
                lc = hc + rx * (-2.6 + c * 1.04) + up * (-1.5 + r * 1.0) + f * 0.2
                obox(mb, lc, rx, f, up, 0.4, 0.2, 0.38, {"*": (METAL, (0.7, 0.7, 0.72)), "+y": (LIGHT, WHITE)},
                     skip=("-y",))
    else:
        p = [hc + rx * sx * 3.0 + up * sz * 1.95 + f * 0.02 for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        mb.face(p, LIGHT, WHITE, f, uv="u")
    if lod < 2:
        for sx in (-1, 1):
            member(mb, Vector((sx * 1.4, 0.9, H)), hc + rx * sx * 2.4 - up * 2.0 - f * 0.3, 0.09, lod, tint=MAST)
            member(mb, Vector((sx * 0.6, -0.5, H)), hc + rx * sx * 2.4 + up * 1.8 - f * 0.3, 0.07, lod, tint=MAST)


# ---- gates

def _turnstile(mb, fr, u0, u1, z1, lod):
    rec = 0.9
    uc = 0.5 * (u0 + u1)
    if lod == 2:
        fquad(mb, fr, u0, u1, 0.0, z1, -0.05, METAL, (0.5, 0.5, 0.5))
        return
    mb.face([fr.p(u0, 0, 0), fr.p(u0, z1, 0), fr.p(u0, z1, -rec), fr.p(u0, 0, -rec)], CONCRETE, CONC_L, fr.U)
    mb.face([fr.p(u1, 0, 0), fr.p(u1, z1, 0), fr.p(u1, z1, -rec), fr.p(u1, 0, -rec)], CONCRETE, CONC_L, -fr.U)
    mb.face([fr.p(u0, z1, 0), fr.p(u1, z1, 0), fr.p(u1, z1, -rec), fr.p(u0, z1, -rec)], CONCRETE, CONC_D, -ZUP)
    fquad(mb, fr, u0, u1, 0.0, z1, -rec, METAL, (0.55, 0.55, 0.58))
    mb.face([fr.p(u0, 0.01, 0), fr.p(u1, 0.01, 0), fr.p(u1, 0.01, -rec), fr.p(u0, 0.01, -rec)], CONCRETE, CONC_D, ZUP)
    # full-height turnstile: rotor post and a comb of bars
    nb = 8 if lod == 0 else 3
    for k in range(nb):
        u = u0 + 0.1 + (u1 - u0 - 0.2) * (k + 0.5) / nb
        fbox(mb, fr, u - 0.025, u + 0.025, 0.05, z1 - 0.05, -0.42, -0.37, GALV, STEEL,
             skip=("back", "top", "bottom"))
    if lod == 0:
        fbox(mb, fr, u0, u1, z1 - 0.12, z1 - 0.05, -0.45, -0.35, GALV, STEEL, skip=("back", "left", "right"))
        cyl(mb, fr.p(uc, 0.0, -0.65), fr.p(uc, z1 - 0.05, -0.65), 0.05, 4, GALV, STEEL, cap_b=False, smooth=False)
        mb.face([fr.p(uc - 0.2, z1 - 0.01, -0.2), fr.p(uc + 0.2, z1 - 0.01, -0.2), fr.p(uc + 0.2, z1 - 0.01, -0.5),
                 fr.p(uc - 0.2, z1 - 0.01, -0.5)], LIGHT, WHITE, -ZUP)


def _doors(mb, fr, u0, u1, z0, z1, lod, rec=0.25, transom=None):
    if lod == 2:
        fquad(mb, fr, u0, u1, z0, z1, -0.02, GLASS, WHITE, uv="u")
        return
    mb.face([fr.p(u0, z0, 0), fr.p(u0, z1, 0), fr.p(u0, z1, -rec), fr.p(u0, z0, -rec)], CONCRETE, CONC_L, fr.U)
    mb.face([fr.p(u1, z0, 0), fr.p(u1, z1, 0), fr.p(u1, z1, -rec), fr.p(u1, z0, -rec)], CONCRETE, CONC_L, -fr.U)
    mb.face([fr.p(u0, z1, 0), fr.p(u1, z1, 0), fr.p(u1, z1, -rec), fr.p(u0, z1, -rec)], CONCRETE, CONC_L, -ZUP)
    n = max(2, round((u1 - u0) / 1.4))
    w = (u1 - u0) / n
    for k in range(n):
        fquad(mb, fr, u0 + k * w, u0 + (k + 1) * w, z0, z1, -rec, GLASS, WHITE, uv="u")
        if k and lod == 0:
            fbox(mb, fr, u0 + k * w - 0.04, u0 + k * w + 0.04, z0, z1, -rec, -rec + 0.08, METAL, WHITE,
                 skip=("back", "top", "bottom"))
    if transom and lod == 0:
        fbox(mb, fr, u0, u1, transom, transom + 0.08, -rec, -rec + 0.08, METAL, WHITE, skip=("back", "left", "right"))


def _exit_gate(mb, fr, u0, u1, z1, lod):
    rec = 0.3
    if lod == 2:
        fquad(mb, fr, u0, u1, 0.0, z1, -0.05, GALV, STEEL)
        return
    mb.face([fr.p(u0, 0, 0), fr.p(u0, z1, 0), fr.p(u0, z1, -rec - 0.6), fr.p(u0, 0, -rec - 0.6)], CONCRETE, CONC_L,
            fr.U)
    mb.face([fr.p(u1, 0, 0), fr.p(u1, z1, 0), fr.p(u1, z1, -rec - 0.6), fr.p(u1, 0, -rec - 0.6)], CONCRETE, CONC_L,
            -fr.U)
    mb.face([fr.p(u0, z1, 0), fr.p(u1, z1, 0), fr.p(u1, z1, -rec - 0.6), fr.p(u0, z1, -rec - 0.6)], CONCRETE,
            CONC_D, -ZUP)
    fquad(mb, fr, u0, u1, 0.0, z1, -rec - 0.6, METAL, (0.5, 0.5, 0.52))
    n = int((u1 - u0) / (0.16 if lod == 0 else 0.4))
    for k in range(n):
        u = u0 + (u1 - u0) * (k + 0.5) / n
        fbox(mb, fr, u - 0.03, u + 0.03, 0.05, z1 - 0.15, -rec - 0.05, -rec, GALV, STEEL,
             skip=("back", "top", "bottom") if lod == 0 else ("back", "top", "bottom", "left", "right"))
    for z in (0.4, z1 - 0.5):
        fbox(mb, fr, u0, u1, z, z + 0.08, -rec - 0.12, -rec - 0.05, GALV, STEEL, skip=("back", "left", "right"))


def gate(mb, *, kind="north", seed=6):
    lod = mb.lod
    fr = FRONT
    if kind == "main":
        W, H, DP = 20.0, 8.4, 5.0
        turn = [0.8 + k * 1.5 for k in range(3)] + [15.1 + k * 1.5 for k in range(3)]
        glaze = (7.0, 0.3, 13.0, 4.4)
        exit_ = None
        sign = (0.5, 19.5, 5.0, 7.3)
    elif kind == "east":
        W, H, DP = 10.0, 5.4, 4.5
        turn = [0.7 + k * 1.5 for k in range(3)]
        glaze = (5.6, 0.0, 8.2, 2.8)
        exit_ = None
        sign = (0.4, 9.6, 3.9, 5.0)
    else:
        W, H, DP = 10.0, 5.4, 4.5
        turn = [0.7 + k * 1.5 for k in range(4)]
        glaze = None
        exit_ = (6.9, 9.4, 3.0)
        sign = (0.4, 9.6, 3.9, 5.0)
    tz = 2.5
    holes = [(u, 0.0, u + 1.1, tz) for u in turn]
    if glaze:
        holes.append(glaze)
    if exit_:
        holes.append((exit_[0], 0.0, exit_[1], exit_[2]))
    wall_grid(mb, fr, 0.0, W, 0.0, H, holes, CONCRETE, CONC_L, extra_z=(0.45,))
    for u in turn:
        _turnstile(mb, fr, u, u + 1.1, tz, lod)
    if glaze:
        _doors(mb, fr, glaze[0], glaze[2], glaze[1], glaze[3], lod, transom=3.1 if kind == "main" else None)
    if exit_:
        _exit_gate(mb, fr, exit_[0], exit_[1], exit_[2], lod)
    # plinth band between openings
    if lod < 2:
        cuts = sorted((h[0], h[2]) for h in holes if h[1] < 0.45)
        u = 0.0
        for a, b in cuts + [(W, W)]:
            if a - u > 0.05:
                fbox(mb, fr, u, a, 0.0, 0.45, 0.0, 0.06, CONCRETE, CONC_D, skip=("back", "bottom"))
            u = b
    # canopies over the turnstile runs, letter panels
    groups = []
    for u in turn:
        if groups and u - groups[-1][1] < 0.5:
            groups[-1][1] = u + 1.1
        else:
            groups.append([u, u + 1.1])
    for a, b in groups:
        fbox(mb, fr, a - 0.3, b + 0.3, 2.75, 2.9, 0.0, 1.1, METAL, WHITE, skip=("back",))
        if lod < 2:
            mb.face([fr.p(a - 0.2, 2.74, 0.45), fr.p(b + 0.2, 2.74, 0.45), fr.p(b + 0.2, 2.74, 0.75),
                     fr.p(a - 0.2, 2.74, 0.75)], LIGHT, WHITE, -ZUP)
    if lod < 2:
        for u in turn:
            fbox(mb, fr, u + 0.25, u + 0.85, 3.0, 3.6, 0.0, 0.06, SIGN, CLUB_RED, skip=("back",), uv="u")
    if glaze and kind == "main":
        fbox(mb, fr, glaze[0] - 0.4, glaze[2] + 0.4, glaze[3] + 0.1, glaze[3] + 0.3, 0.0, 2.4, METAL, WHITE,
             skip=("back",))
    # fascia sign board with metal trims
    a, b, z0, z1 = sign
    fbox(mb, fr, a, b, z0, z1, 0.0, 0.25, SIGN, SIGN_DARK, skip=("back",), uv="u")
    if lod == 0:
        for z in (z0 - 0.08, z1):
            fbox(mb, fr, a - 0.05, b + 0.05, z, z + 0.08, 0.0, 0.3, METAL, WHITE, skip=("back",))
    # club band, parapet, roof, ends, back
    if kind == "main" and lod < 2:
        fbox(mb, fr, 0.0, W, 7.6, 8.0, 0.0, 0.08, PAINTED, CLUB_RED, skip=("back",))
    fbox(mb, fr, -0.05, W + 0.05, H, H + 0.3, -0.3, 0.12, CONCRETE, CONC_M, skip=("back", "bottom"))
    mb.face([Vector((0, 0, H)), Vector((W, 0, H)), Vector((W, DP, H)), Vector((0, DP, H))], FLAT, WHITE, ZUP)
    for x, n in ((0.0, (-1, 0, 0)), (W, (1, 0, 0))):
        mb.face([Vector((x, 0, 0)), Vector((x, DP, 0)), Vector((x, DP, H)), Vector((x, 0, H))], CONCRETE, CONC_L, n)
    mb.face([Vector((0, DP, 0)), Vector((W, DP, 0)), Vector((W, DP, H)), Vector((0, DP, H))], CONCRETE, CONC_M,
            (0, 1, 0))


# ---- props on walls

SHIELD = [(-1.3, 3.5), (1.3, 3.5), (1.3, 1.7), (1.0, 0.8), (0.0, 0.0), (-1.0, 0.8), (-1.3, 1.7)]


def crest_panel(mb, *, seed=7):
    """Shield crest board on a gold-edged plate. Pivot: bottom centre on the wall plane."""
    lod = mb.lod
    cz = 1.75
    outer = [(x * 1.12, cz + (z - cz) * 1.1 + 0.175) for x, z in SHIELD]
    inner = [(x, z + 0.345) for x, z in SHIELD]
    fr = FRONT
    mb.face([fr.p(u, z, 0.18) for u, z in outer], WOOD, GOLD, fr.N)
    mb.face([fr.p(u, z, 0.26) for u, z in inner], SIGN, WHITE, fr.N, uv="u")
    for poly, d0, d1, tint in ((outer, 0.0, 0.18, GOLD), (inner, 0.18, 0.26, GOLD)):
        if lod == 1 and poly is inner:
            continue
        for k in range(len(poly)):
            (u0, z0), (u1, z1) = poly[k], poly[(k + 1) % len(poly)]
            n = Vector(fr.U * (z1 - z0) - ZUP * (u1 - u0))
            mb.face([fr.p(u0, z0, d0), fr.p(u1, z1, d0), fr.p(u1, z1, d1), fr.p(u0, z0, d1)], WOOD, tint, -n)


def banner_hanger(mb, *, seed=8):
    """Vertical club banner on two bracket arms. Pivot: bottom centre on the wall plane."""
    lod = mb.lod
    fr = FRONT
    d, w, z0, z1 = 0.7, 1.1, 0.35, 7.1
    for z in (z0, z1):
        cyl(mb, fr.p(0.0, z, 0.0), fr.p(0.0, z, d), 0.05, 4 if lod == 0 else 3, METAL, WHITE, cap_b=False,
            smooth=False)
        cyl(mb, fr.p(-w - 0.12, z, d), fr.p(w + 0.12, z, d), 0.04, 4 if lod == 0 else 3, METAL, WHITE,
            cap_a=lod == 0, smooth=False)
    q = [fr.p(-w, z0 + 0.05, d), fr.p(w, z0 + 0.05, d), fr.p(w, z1 - 0.05, d), fr.p(-w, z1 - 0.05, d)]
    mb.face(q, FABRIC, CLUB_RED, fr.N, uv="u")
    mb.face(q, FABRIC, CLUB_RED, -fr.N, uv="u")


def perimeter_fence(mb, *, W=10.0, seed=9):
    """Low railing on a concrete plinth along x, 1.5 m. Faces -y (the street)."""
    lod = mb.lod
    fr = FRONT
    fbox(mb, fr, 0.0, W, 0.0, 0.3, -0.15, 0.15, CONCRETE, CONC_M, skip=("bottom", "left", "right"))
    for k in range(int(W / 2.5) + (1 if lod == 0 else 0)):
        u = k * 2.5 + (0.05 if k == 0 else 0.0)
        fbox(mb, fr, u - 0.05, u + 0.05, 0.3, 1.55, -0.05, 0.05, METAL, WHITE, skip=("bottom",))
    for z in (0.45, 1.4):
        fbox(mb, fr, 0.0, W, z, z + 0.05, -0.03, 0.03, METAL, WHITE, skip=("left", "right"))
    sp = 0.2 if lod == 0 else 0.5
    n = int(W / sp)
    for k in range(n):
        u = (k + 0.5) * W / n
        fbox(mb, fr, u - 0.015, u + 0.015, 0.3, 1.5, -0.015, 0.015, METAL, WHITE,
             skip=("top", "bottom") if lod == 0 else ("top", "bottom", "back"))
