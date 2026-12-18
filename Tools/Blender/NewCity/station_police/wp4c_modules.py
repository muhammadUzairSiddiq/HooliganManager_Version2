"""Harbourne railway station and police station kits (WP4c) geometry.

Same build frame and conventions as the building kit (see buildings/modules.py): x along the
front (viewer's right), y into the building, z up; the front faces -y and becomes -Z in Unity.
Rail pieces: pivot on the track centreline at the start, the track runs along +x (Unity +X),
rail top 0.18 m above the ground plane (the ballast is flush with the ground).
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

from kitlib import (BRICK, BRICK_BROWN, CONCRETE, FABRIC, GALV, GLASS, LIGHT, METAL, PAINTED, PAVEMENT,  # noqa
                    SIGN, SLATE, STONE, WOOD, WHITE, ZUP, Frame, cyl, fbox, fquad, prism_along, wbox)
from parts import (FRAME_CREAM, FRAME_WHITE, RIDGE_GREY, STONE_T, chimney, downpipe, fband,  # noqa
                   garden_wall, hip_roof, lantern, pier, quoins, ring_band, roof_height_fn, roof_z, wall_grid)
from modules import Facade, _poly_frames, parapet_ring, pediment  # noqa
from parts import flat_roof, helipad, rooftop_kit  # noqa: E402  (WP4e civic roof)

ASPHALT = "M_Asphalt"
GRAVEL = (0.62, 0.58, 0.52)
SLEEPER = (0.72, 0.72, 0.7)
CREAM = (0.93, 0.88, 0.72)
RAIL_GREEN = (0.13, 0.32, 0.22)
NAVY = (0.04, 0.1, 0.32)
BLUE_LAMP = (0.2, 0.42, 1.0)
RED_LAMP = (1.0, 0.12, 0.06)
AMBER = (1.0, 0.55, 0.06)
YELLOW = (0.95, 0.78, 0.1)
STRAW = (0.88, 0.74, 0.4)
LEATHER = (0.36, 0.2, 0.1)
STABLE_GREEN = (0.14, 0.3, 0.2)
BRICK_T = (0.95, 0.9, 0.88)
CAST_IRON = (1.0, 1.0, 1.0)  # on M_Metal_Dark
ROOF_GLAZING = (0.78, 0.86, 0.95)  # patent glazing on M_Metal_Galvanised: opaque, never "lit"


# ---------------------------------------------------------------- shared bits

def quoins_lite(mb, frA, LA, frB, z0, z1, mat=STONE, tint=STONE_T, course=0.3, long=0.44, short=0.24,
                proud=0.025):
    """parts.quoins() without the 2.5 cm top/bottom faces of each block, which no camera can see:
    10 instead of 18 triangles per course at LOD0 (LOD1/LOD2 unchanged)."""
    if mb.lod != 0:
        return quoins(mb, frA, LA, frB, z0, z1, mat, tint, course, long, short, proud)
    n = max(1, int(round((z1 - z0) / course)))
    h = (z1 - z0) / n
    for k in range(n):
        za = z0 + k * h + 0.01
        zb = z0 + (k + 1) * h - 0.01
        la, lb = (long, short) if k % 2 == 0 else (short, long)
        fbox(mb, frA, LA - la, LA + proud, za, zb, 0.0, proud, mat, tint, skip=("back", "top", "bottom"))
        fbox(mb, frB, 0.0, lb, za, zb, 0.0, proud, mat, tint, skip=("back", "left", "top", "bottom"))


def valance(mb, a, b, z_top, n_out, lod, tint=CREAM, h=0.28, tooth=0.25, depth=0.22):
    """Victorian saw-tooth valance board along a->b (plan), hanging from z_top, two-sided."""
    if lod == 2:
        return
    a, b = Vector((a[0], a[1], 0.0)), Vector((b[0], b[1], 0.0))
    n = Vector((n_out[0], n_out[1], 0.0))
    L = (b - a).length
    U = (b - a) / L

    def P(u, z):
        return a + U * u + ZUP * z
    zb = z_top - h
    for s in (1, -1):
        mb.face([P(0, zb), P(L, zb), P(L, z_top), P(0, z_top)], WOOD, tint, n * s)
    if lod == 1:
        for s in (1, -1):
            mb.face([P(0, zb - depth * 0.5), P(L, zb - depth * 0.5), P(L, zb), P(0, zb)], WOOD, tint, n * s)
        return
    k = max(1, int(L / tooth))
    w = L / k
    for i in range(k):
        tri = [P(i * w, zb), P((i + 1) * w, zb), P((i + 0.5) * w, zb - depth)]
        mb.face(tri, WOOD, tint, n)
        mb.face(tri, WOOD, tint, -n)


def iron_column(mb, x, y, z0, z1, lod, tint=CAST_IRON, r=0.11):
    segs = (6, 5, 4)[lod]
    cyl(mb, (x, y, z0), (x, y, z0 + 0.5), r * 1.9, segs, METAL, tint, cap_b=True, smooth=False)
    cyl(mb, (x, y, z0 + 0.5), (x, y, z1 - 0.25), r, segs, METAL, tint, cap_b=False, smooth=lod == 0)
    cyl(mb, (x, y, z1 - 0.25), (x, y, z1), r * 1.7, segs, METAL, tint, r2=r * 2.2, cap_b=True, smooth=False)


def spandrel(mb, x, y, z, dx, dy, lod, size=0.75):
    """Flat triangular cast-iron bracket from a column top towards dx/dy, two-sided."""
    if lod != 0:
        return
    o = Vector((x, y, z))
    d = Vector((dx, dy, 0.0)) * size
    tri = [o, o + d, o - ZUP * size]
    n = Vector((-dy, dx, 0.0))
    mb.face(tri, METAL, CAST_IRON, n)
    mb.face(tri, METAL, CAST_IRON, -n)


def clock_face(mb, fr, uc, zc, r, lod, d=0.06):
    seg = 12 if lod == 0 else 8
    pts = [fr.p(uc + r * math.cos(2 * math.pi * k / seg), zc + r * math.sin(2 * math.pi * k / seg), d)
           for k in range(seg)]
    if lod < 2:
        ring = [fr.p(uc + (r + 0.12) * math.cos(2 * math.pi * k / seg),
                     zc + (r + 0.12) * math.sin(2 * math.pi * k / seg), d - 0.02) for k in range(seg)]
        mb.face(ring, STONE, STONE_T, fr.N)
    mb.face(pts, SIGN, (0.97, 0.95, 0.88), fr.N, uv="u")
    if lod == 0:
        # hands at ten past ten
        for ang, ln in ((math.radians(30), r * 0.8), (math.radians(150), r * 0.55)):
            c, s = math.cos(ang), math.sin(ang)
            w = 0.03
            mb.face([fr.p(uc - s * w, zc + c * w, d + 0.02), fr.p(uc + s * w, zc - c * w, d + 0.02),
                     fr.p(uc + c * ln + s * w, zc + s * ln - c * w, d + 0.02),
                     fr.p(uc + c * ln - s * w, zc + s * ln + c * w, d + 0.02)], METAL, WHITE, fr.N)


# ---------------------------------------------------------------- rail track

GH = 0.7525  # rail centre from the track centreline (1435 mm gauge)
RAIL_TOP = 0.18
PROF0 = [(-0.07, 0.03), (-0.07, 0.045), (-0.012, 0.055), (-0.012, 0.14), (-0.035, 0.15), (-0.035, 0.18),
         (0.035, 0.18), (0.035, 0.15), (0.012, 0.14), (0.012, 0.055), (0.07, 0.045), (0.07, 0.03)]
PROF1 = [(-0.035, 0.03), (-0.035, 0.18), (0.035, 0.18), (0.035, 0.03)]
PROF2 = [(-0.035, 0.1), (-0.035, 0.18), (0.035, 0.18), (0.035, 0.1)]


def _rail(mb, pts, lod):
    prof = (PROF0, PROF1, PROF2)[lod]
    for a, b in zip(pts[:-1], pts[1:]):
        prism_along(mb, a, b, prof, METAL, (0.85, 0.85, 0.88))


def _sleeper(mb, c, along, lod, half=1.3, w=0.13):
    side = Vector((-along.y, along.x, 0.0))
    fr = Frame(c - side * half, side)
    fbox(mb, fr, 0.0, 2 * half, 0.01, 0.045, -w, w, CONCRETE, SLEEPER,
         skip=("bottom", "left", "right") if lod == 0 else ("bottom", "left", "right", "front", "back"))


def rail_straight(mb, *, L=10.0, seed=1):
    lod = mb.lod
    mb.face([Vector((0, -1.7, 0.01)), Vector((L, -1.7, 0.01)), Vector((L, 1.7, 0.01)), Vector((0, 1.7, 0.01))],
            CONCRETE, GRAVEL, ZUP)
    if lod < 2:
        n = int(L / 0.65)
        for k in range(n):
            _sleeper(mb, Vector(((k + 0.5) * L / n, 0.0, 0.0)), Vector((1, 0, 0)), lod)
    for s in (-GH, GH):
        _rail(mb, [Vector((0, s, 0)), Vector((L, s, 0))], lod)


def rail_curve(mb, *, R=60.0, deg=15.0, seed=2):
    """Curve turning left (towards +y) from the pivot; run it backwards for a right turn."""
    lod = mb.lod
    C = Vector((0.0, R, 0.0))
    th = math.radians(deg)
    nseg = (12, 6, 3)[lod]

    def P(phi, r):
        return C + Vector((math.cos(phi), math.sin(phi), 0.0)) * r
    phis = [-math.pi / 2 + th * k / nseg for k in range(nseg + 1)]
    for p0, p1 in zip(phis[:-1], phis[1:]):
        mb.face([P(p0, R + 1.7) + ZUP * 0.01, P(p1, R + 1.7) + ZUP * 0.01, P(p1, R - 1.7) + ZUP * 0.01,
                 P(p0, R - 1.7) + ZUP * 0.01], CONCRETE, GRAVEL, ZUP)
    if lod < 2:
        n = int(R * th / 0.65)
        for k in range(n):
            phi = -math.pi / 2 + th * (k + 0.5) / n
            along = Vector((-math.sin(phi), math.cos(phi), 0.0))
            _sleeper(mb, P(phi, R), along, lod)
    for s in (-GH, GH):
        _rail(mb, [P(p, R - s) for p in phis], lod)


def buffer_stop(mb, *, seed=3):
    """Buffer stop. Pivot on the track centreline at the end of the rails; 4 m of track runs
    along +x and trains arrive from +x. Red beam with two buffers facing +x, struts behind."""
    lod = mb.lod
    rail_straight(mb, L=4.0)
    mb.face([Vector((-1.0, -1.7, 0.01)), Vector((0.0, -1.7, 0.01)), Vector((0.0, 1.7, 0.01)),
             Vector((-1.0, 1.7, 0.01))], CONCRETE, GRAVEL, ZUP)
    red = (0.78, 0.1, 0.08)
    fr = Frame((0.85, -1.05), (0, 1))  # front faces +x
    fbox(mb, fr, 0.0, 2.1, 0.75, 1.2, -0.35, 0.0, PAINTED, red, skip=("bottom",))
    if lod < 2:
        fbox(mb, fr, 0.95, 1.15, 0.75, 1.2, 0.0, 0.01, PAINTED, (0.95, 0.95, 0.95), skip=("back",))
    for y in (-0.875, 0.875):
        cyl(mb, (0.85, y, 1.0), (1.3, y, 1.0), 0.1, (8, 6, 4)[lod], METAL, WHITE, cap_b=False, smooth=lod == 0)
        cyl(mb, (1.25, y, 1.0), (1.4, y, 1.0), 0.22, (10, 6, 4)[lod], METAL, WHITE, cap_a=True, smooth=False)
        if lod < 2:
            for x0, z0, x1, z1 in ((0.55, 1.15, -0.8, 0.02), (0.55, 0.78, 0.55, RAIL_TOP)):
                cyl(mb, (x0, y * 0.86, z0), (x1, y * 0.86, z1), 0.07, 4, METAL, WHITE, cap_b=False, smooth=False,
                    phase=math.pi / 4)
    wbox(mb, 0.55, 0.8, -0.12, 0.12, 1.2, 1.48, METAL, WHITE, skip=("-z",))
    mb.face([Vector((0.801, -0.1, 1.23)), Vector((0.801, 0.1, 1.23)), Vector((0.801, 0.1, 1.45)),
             Vector((0.801, -0.1, 1.45))], LIGHT, RED_LAMP, (1, 0, 0), uv="u")


# ---------------------------------------------------------------- platforms

PLAT_H = 0.9
PLAT_W = 5.0


def platform(mb, *, L=10.0, seed=4):
    """Platform 0.9 m high along x; the track edge is at y = 5 (track centre at y = 6.45)."""
    lod = mb.lod
    mb.face([Vector((0, 0, PLAT_H)), Vector((L, 0, PLAT_H)), Vector((L, 4.4, PLAT_H)), Vector((0, 4.4, PLAT_H))],
            PAVEMENT, WHITE, ZUP)
    wbox(mb, 0.0, L, 4.4, 5.0, 0.76, PLAT_H, STONE, STONE_T, skip=("-x", "+x", "-y") if lod < 2 else
         ("-x", "+x", "-y", "-z"))
    mb.face([Vector((0, 4.8, 0)), Vector((L, 4.8, 0)), Vector((L, 4.8, 0.76)), Vector((0, 4.8, 0.76))], BRICK,
            BRICK_T, (0, 1, 0))
    mb.face([Vector((0, 0, 0)), Vector((L, 0, 0)), Vector((L, 0, PLAT_H)), Vector((0, 0, PLAT_H))], BRICK, BRICK_T,
            (0, -1, 0))
    if lod < 2:
        mb.face([Vector((0, 3.95, PLAT_H + 0.004)), Vector((L, 3.95, PLAT_H + 0.004)),
                 Vector((L, 4.05, PLAT_H + 0.004)), Vector((0, 4.05, PLAT_H + 0.004))], PAINTED, YELLOW, ZUP)


def platform_ramp(mb, *, L=6.0, seed=5):
    """Ramp down from the platform end (x=0, 0.9 m) to the ground (x=L)."""
    lod = mb.lod
    top = [Vector((0, 0, PLAT_H)), Vector((L, 0, 0.0)), Vector((L, PLAT_W, 0.0)), Vector((0, PLAT_W, PLAT_H))]
    mb.face(top, PAVEMENT, WHITE, ZUP)
    for y, n in ((0.0, (0, -1, 0)), (PLAT_W, (0, 1, 0))):
        mb.face([Vector((0, y, 0)), Vector((L, y, 0)), Vector((0, y, PLAT_H))], BRICK, BRICK_T, n)
    if lod < 2:
        mb.face([Vector((0, 3.95, PLAT_H + 0.004)), Vector((L, 3.95, 0.004)), Vector((L, 4.05, 0.004)),
                 Vector((0, 4.05, PLAT_H + 0.004))], PAINTED, YELLOW, ZUP)
        # handrail on the back edge
        for k in range(4):
            x = k * L / 3
            z = PLAT_H * (1 - x / L)
            cyl(mb, (x, 0.15, z), (x, 0.15, z + 1.0), 0.03, 4, METAL, RAIL_GREEN, cap_b=False, smooth=False)
        cyl(mb, (0, 0.15, PLAT_H + 1.0), (L, 0.15, 1.0), 0.035, 4, METAL, RAIL_GREEN, cap_b=False, smooth=False)


def platform_canopy(mb, *, L=10.0, seed=6):
    """Victorian platform canopy bay: cast-iron columns, ridged roof (slate + glazing),
    saw-tooth valances. Place it on the platform top (0.9 m) at the platform's pivot."""
    lod = mb.lod
    yc, half = 2.7, 2.6
    z_col, z_e, z_r = 3.5, 3.8, 4.6
    for x in (L * 0.25, L * 0.75):
        iron_column(mb, x, yc, 0.0, z_col, lod)
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            spandrel(mb, x, yc, z_col, dx, dy, lod)
        if lod < 2:
            # cross beam
            wbox(mb, x - 0.1, x + 0.1, yc - half, yc + half, z_col, z_col + 0.22, METAL, CAST_IRON)
    wbox(mb, 0.0, L, yc - 0.12, yc + 0.12, z_col, z_col + 0.3, METAL, CAST_IRON, skip=("-x", "+x"))
    # roof: slate low, glass high, both slopes; boarded soffit underneath
    for s in (-1, 1):
        ye = yc + s * half
        ym = yc + s * half * 0.45
        ze_m = z_e + (z_r - z_e) * (1 - 0.45)
        n = Vector((0, s * 0.3, 1.0))
        mb.face([Vector((0, ye, z_e)), Vector((L, ye, z_e)), Vector((L, ym, ze_m)), Vector((0, ym, ze_m))], SLATE,
                (0.9, 0.9, 0.95), n)
        mb.face([Vector((0, ym, ze_m)), Vector((L, ym, ze_m)), Vector((L, yc, z_r)), Vector((0, yc, z_r))], GALV,
                ROOF_GLAZING, n)
        if lod < 2:
            mb.face([Vector((0, ye, z_e - 0.02)), Vector((L, ye, z_e - 0.02)), Vector((L, yc, z_r - 0.02)),
                     Vector((0, yc, z_r - 0.02))], WOOD, CREAM, -n)
        valance(mb, (0.0, ye), (L, ye), z_e + 0.05, (0, s), lod)
    if lod < 2:
        wbox(mb, 0.0, L, yc - 0.08, yc + 0.08, z_r - 0.02, z_r + 0.1, METAL, CAST_IRON, skip=("-x", "+x", "-z"))
        # hanging lamps
        for x in (L * 0.5 - 2.0, L * 0.5 + 2.0):
            wbox(mb, x - 0.15, x + 0.15, yc - 0.15, yc + 0.15, 2.9, 3.2, METAL, WHITE, skip=())
            for (yy, n) in ((yc - 0.151, (0, -1, 0)), (yc + 0.151, (0, 1, 0))):
                mb.face([Vector((x - 0.12, yy, 2.93)), Vector((x + 0.12, yy, 2.93)), Vector((x + 0.12, yy, 3.17)),
                         Vector((x - 0.12, yy, 3.17))], LIGHT, (1.0, 0.85, 0.6), n)
            cyl(mb, (x, yc, 3.2), (x, yc, z_col), 0.02, 3, METAL, WHITE, cap_b=False, smooth=False)


def name_board(mb, *, seed=7):
    """Station name board on two posts (HARBOURNE), 3 m wide; pivot bottom centre, faces -y."""
    lod = mb.lod
    fr = Frame((-1.6, 0.0), (1, 0))
    for u in (0.15, 3.05):
        fbox(mb, fr, u - 0.06, u + 0.06, 0.0, 2.6, -0.06, 0.06, WOOD, RAIL_GREEN, skip=("bottom",))
    fbox(mb, fr, 0.0, 3.2, 1.6, 2.4, -0.05, 0.05, WOOD, RAIL_GREEN, skip=("bottom",) if lod < 2 else ("bottom", "top"))
    fquad(mb, fr, 0.1, 3.1, 1.7, 2.3, 0.055, SIGN, CREAM, uv="u")
    fquad(mb, fr, 0.1, 3.1, 1.7, 2.3, -0.055, SIGN, CREAM, uv="u", facing=-1)


# ---------------------------------------------------------------- level crossing

def level_crossing(mb, *, seed=8):
    """Two tracks (y=0 and y=4) along x 0..10 with a road deck across them (road along y,
    10 m wide), barrier posts and wig-wag warning lights. Barrier arms are a separate module
    (Station_CrossingBarrierArm) so Unity can raise them."""
    lod = mb.lod
    L = 10.0
    for yt in (0.0, 4.0):
        for s in (-GH, GH):
            _rail(mb, [Vector((0, yt + s, 0)), Vector((L, yt + s, 0))], lod)
    # deck panels level with the rail top, flangeways left open
    zt = RAIL_TOP
    strips = [(-2.0, -GH - 0.07), (-GH + 0.07, GH - 0.07), (GH + 0.07, 4 - GH - 0.07),
              (4 - GH + 0.07, 4 + GH - 0.07), (4 + GH + 0.07, 6.0)]
    for y0, y1 in strips:
        mb.face([Vector((0, y0, zt)), Vector((L, y0, zt)), Vector((L, y1, zt)), Vector((0, y1, zt))], CONCRETE,
                (0.55, 0.55, 0.56), ZUP)
    for y0, y1, z0, z1 in ((-3.6, -2.0, 0.0, zt), (6.0, 7.6, zt, 0.0)):
        mb.face([Vector((0, y0, z0)), Vector((L, y0, z0)), Vector((L, y1, z1)), Vector((0, y1, z1))], ASPHALT, WHITE,
                ZUP)
    # stop lines and yellow box edge
    if lod < 2:
        for y0, xa, xb in ((-4.4, 0.2, 5.0), (8.1, 5.0, 9.8)):
            mb.face([Vector((xa, y0, 0.006)), Vector((xb, y0, 0.006)), Vector((xb, y0 + 0.3, 0.006)),
                     Vector((xa, y0 + 0.3, 0.006))], PAINTED, WHITE, ZUP)
    # barrier posts (UK half barriers on the left of each approach)
    for (x, y) in ((-0.7, -3.0), (L + 0.7, 7.0)):
        wbox(mb, x - 0.3, x + 0.3, y - 0.3, y + 0.3, 0.0, 1.25, METAL, (0.92, 0.92, 0.92), skip=("-z",))
        if lod < 2:
            wbox(mb, x - 0.32, x + 0.32, y - 0.32, y + 0.32, 1.25, 1.33, METAL, WHITE, skip=("-z",) if lod else ())
    # wig-wag lights facing the approaching traffic
    for (x, y, f) in ((-1.3, -3.7, -1), (L + 1.3, -3.7, -1), (L + 1.3, 7.7, 1), (-1.3, 7.7, 1)):
        _wigwag(mb, x, y, f, lod)


def _wigwag(mb, x, y, f, lod):
    segs = (6, 4, 3)[lod]
    cyl(mb, (x, y, 0.0), (x, y, 3.2), 0.07, segs, METAL, (0.85, 0.85, 0.85), smooth=False)
    fr = Frame((x + 0.75 * f, y + 0.08 * f), (-f, 0))  # board faces the approaching road user
    fbox(mb, fr, 0.0, 1.5, 2.35, 2.95, -0.04, 0.0, METAL, WHITE, skip=("back", "bottom") if lod < 2 else
         ("back", "bottom", "top", "left", "right"))
    for u in (0.32, 1.18):
        c = fr.p(u, 2.65, 0.0)
        cyl(mb, c, c + fr.N * 0.06, 0.16, (10, 6, 4)[lod], LIGHT, RED_LAMP, smooth=False)
        if lod == 0:
            fbox(mb, fr, u - 0.2, u + 0.2, 2.82, 2.86, 0.0, 0.2, METAL, WHITE, skip=("back",))
    c = fr.p(0.75, 2.2, 0.0)
    cyl(mb, c, c + fr.N * 0.05, 0.11, (8, 6, 4)[lod], LIGHT, AMBER, smooth=False)
    if lod < 2:
        fbox(mb, fr, 0.25, 1.25, 1.45, 1.95, -0.02, 0.0, SIGN, WHITE, skip=("back", "bottom", "top", "left", "right"),
             uv="u")


def barrier_arm(mb, *, L=5.6, seed=9):
    """Half-barrier boom, pivot at the hinge, extends along +x (lowered). Red/white bands,
    three red lamps. Rotate about the pivot to raise it."""
    lod = mb.lod
    n = 8 if lod < 2 else 1
    w = L / n
    fr = Frame((0.0, 0.0), (1, 0))
    for k in range(n):
        tint = (0.82, 0.08, 0.06) if k % 2 == 0 else (0.95, 0.95, 0.95)
        fbox(mb, fr, k * w, (k + 1) * w, -0.06, 0.06, -0.05, 0.05, PAINTED, tint,
             skip=("left", "right") if lod < 2 else ("left", "right", "back", "bottom"))
    if lod < 2:
        for u in (1.2, 3.2, L - 0.15):
            wbox(mb, u - 0.06, u + 0.06, -0.06, 0.06, 0.06, 0.16, LIGHT, RED_LAMP, skip=("-z",))
    # counterweight behind the hinge
    fbox(mb, fr, -0.7, -0.1, -0.15, 0.12, -0.1, 0.1, METAL, WHITE, skip=())


# ---------------------------------------------------------------- station building

def station_building(mb, *, seed=10):
    """Victorian brick station, 30 x 11 m: 2-storey centre with a clock tower over the entrance,
    single-storey wings, glass entrance canopy on the forecourt (-y), platform side at y=11."""
    lod = mb.lod
    r = random.Random(seed)
    st = STONE_T
    fr_t = FRAME_CREAM
    door_t = RAIL_GREEN
    # ---- centre block
    cpoly = [(10.0, 0.0), (20.0, 0.0), (20.0, 11.0), (10.0, 11.0)]
    zg, ze = 4.2, 7.6
    cf = [Facade(mb, fr, L, 0.0, ze, BRICK, BRICK_T, stone_tint=st, frame_tint=fr_t, extra_z=(0.5, zg))
          for fr, L in _poly_frames(cpoly)]
    cfront, cright, cback, cleft = cf
    for uc in (1.6, 8.4):
        cfront.win(uc, 1.3, 1.0, 3.5, bars="2over2", lintel="keystone")
        cfront.win(uc, 1.15, zg + 0.9, zg + 2.7, bars="2over2", lintel="keystone")
    for side in (cright, cleft):
        for uc in (3.0, 8.0):
            side.win(uc, 1.1, zg + 1.0, zg + 2.7, bars="2over2", lintel="stone")
    # platform side: platform 1 (top 0.9 m) butts against this wall, so its doors are glazed
    # openings starting at platform level
    cback.win(5.0, 1.6, PLAT_H + 0.02, 3.6, bars="fixed", sill=False, lintel="keystone")
    for uc in (2.0, 8.0):
        cback.win(uc, 1.2, 1.5, 3.4, bars="2over2", lintel="keystone")
    for uc in (2.0, 5.0, 8.0):
        cback.win(uc, 1.1, zg + 1.0, zg + 2.6, bars="2over2", lintel="stone")
    for f in cf:
        f.build()
    ring_band(mb, cpoly, 0.0, 0.5, 0.04, [True] * 4, STONE, (0.8, 0.78, 0.74))
    ring_band(mb, cpoly, zg - 0.1, zg + 0.1, 0.05, [True] * 4, STONE, st)
    zr = roof_z(ze, 0.4, 0.2, 35.0)
    hip_roof(mb, cpoly, zr, 35.0, wall_top=ze, offsets=[0.4] * 4, sloped=[True] * 4, fascia_tint=fr_t,
             ridge_tint=RIDGE_GREY)
    rh = roof_height_fn(cpoly, zr, 35.0, [True] * 4)
    for cx in (11.2, 18.8):
        chimney(mb, cx - 0.4, cx + 0.4, 7.0, 7.8, rh(cx, 7.0) - 0.3, rh(15.0, 5.5) + 0.9, brick_tint=BRICK_T, pots=2)
    quoins_lite(mb, cleft.fr, 11.0, cfront.fr, 0.5, ze - 0.2)
    quoins_lite(mb, cfront.fr, 10.0, cright.fr, 0.5, ze - 0.2)
    # ---- wings
    for side, x0 in (("L", 0.0), ("R", 20.0)):
        wpoly = [(x0, 1.0), (x0 + 10.0, 1.0), (x0 + 10.0, 11.0), (x0, 11.0)]
        wz = 4.5
        wf = [Facade(mb, fr, L, 0.0, wz, BRICK, BRICK_T, stone_tint=st, frame_tint=fr_t, extra_z=(0.5,))
              for fr, L in _poly_frames(wpoly)]
        wfront, wright, wback, wleft = wf
        for uc in (1.6, 3.8, 6.2, 8.4):
            wfront.win(uc, 1.2, 1.0, 3.4, bars="2over2", lintel="keystone")
        end = wleft if side == "L" else wright
        for uc in (3.0, 7.0):
            end.win(uc, 1.1, 1.0, 3.3, bars="2over2", lintel="keystone")
        for uc in (2.0, 8.0):
            wback.win(uc, 1.2, 1.5, 3.4, simple=True, bars="2over2", lintel="keystone")
        wback.win(5.0, 1.4, PLAT_H + 0.02, 3.4, bars="fixed", sill=False, lintel="keystone")
        for f in wf:
            if (side == "L" and f is wright) or (side == "R" and f is wleft):
                continue  # against the centre block
            f.build()
        mask = [True, side == "L", True, side == "R"]
        ring_band(mb, wpoly, 0.0, 0.5, 0.04, mask, STONE, (0.8, 0.78, 0.74))
        sloped = [True, side != "L", True, side != "R"]
        offs = [0.35 if s else 0.0 for s in sloped]
        wzr = roof_z(wz, 0.35, 0.18, 30.0)
        hip_roof(mb, wpoly, wzr, 30.0, wall_top=wz, offsets=offs, sloped=sloped, fascia_tint=fr_t,
                 ridge_tint=RIDGE_GREY, gable_mat=None)
        wrh = roof_height_fn(wpoly, wzr, 30.0, sloped)
        cx = x0 + (3.0 if side == "L" else 7.0)
        chimney(mb, cx - 0.35, cx + 0.35, 5.6, 6.3, wrh(cx, 5.6) - 0.3, wrh(cx, 6.0) + 1.0, brick_tint=BRICK_T, pots=2)
        if side == "L":
            quoins_lite(mb, wleft.fr, 10.0, wfront.fr, 0.5, wz - 0.2)
        else:
            quoins_lite(mb, wfront.fr, 10.0, wright.fr, 0.5, wz - 0.2)
        downpipe(mb, wfront.fr, 0.3 if side == "L" else 9.7, wz + 0.13, gutter_out=0.38)
    # ---- clock tower over the entrance
    tpoly = [(13.0, -0.3), (17.0, -0.3), (17.0, 3.7), (13.0, 3.7)]
    tfr = _poly_frames(tpoly)  # front, right, back, left
    zt = 15.0
    kw = dict(stone_tint=st, frame_tint=fr_t)
    # below the centre block's eaves the tower's sides and back are inside the centre block: only
    # the front and the 0.3 m projecting side strips go down to the ground
    tfront = Facade(mb, tfr[0][0], 4.0, 0.0, zt, BRICK, BRICK_T, extra_z=(0.5, zg, 12.0), **kw)
    ups = [Facade(mb, fr, L, ze, zt, BRICK, BRICK_T, extra_z=(12.0,), **kw) for fr, L in tfr[1:]]
    strips = [Facade(mb, tfr[1][0], 0.3, 0.0, ze, BRICK, BRICK_T, extra_z=(0.5, zg), **kw),
              Facade(mb, tfr[3][0].shifted(3.7), 0.3, 0.0, ze, BRICK, BRICK_T, extra_z=(0.5, zg), **kw)]
    tfront.door(1.1, 2.9, 3.4, door_tint=door_t, glazed=True, fan_h=0.7, surround="pilaster", lintel="keystone")
    tfront.win(2.0, 0.9, 5.4, 7.6, bars="2over2", lintel="keystone")
    for f in (tfront, ups[0], ups[2]):
        f.win(2.0, 0.8, 9.8, 11.3, bars="2over2", lintel="stone")
    for f in [tfront] + ups + strips:
        f.build()
    for fr, L in tfr:
        clock_face(mb, fr, 2.0, 13.4, 0.9, lod)
    ring_band(mb, tpoly, 0.0, 0.5, 0.05, [True, False, False, False], STONE, (0.8, 0.78, 0.74))
    ring_band(mb, tpoly, 11.8, 12.1, 0.08, [True] * 4, STONE, st)
    ring_band(mb, tpoly, zt - 0.1, zt + 0.35, 0.22, [True] * 4, STONE, st)
    for i in range(4):
        frA, LA = tfr[i]
        quoins_lite(mb, frA, LA, tfr[(i + 1) % 4][0], 0.5 if i in (0, 3) else 11.0, zt - 0.1)
    tz = roof_z(zt + 0.35, 0.25, 0.15, 58.0)
    hip_roof(mb, tpoly, tz, 58.0, wall_top=zt + 0.35, offsets=[0.25] * 4, sloped=[True] * 4, fascia_tint=fr_t,
             ridge_tint=RIDGE_GREY, gutter=False)
    apex = tz + math.tan(math.radians(58.0)) * 2.25
    cyl(mb, (15.0, 1.7, apex - 0.2), (15.0, 1.7, apex + 1.8), 0.05, 4 if lod < 2 else 3, METAL, WHITE, cap_b=True,
        smooth=False)
    if lod < 2:
        cyl(mb, (15.0, 1.7, apex + 0.3), (15.0, 1.7, apex + 0.6), 0.16, 6, METAL, (0.85, 0.7, 0.3), smooth=False)
    # ---- glass entrance canopy on the forecourt, name board on its fascia
    x0, x1, yf = 10.0, 20.0, -4.0
    zw, zf = 4.3, 3.8
    mb.face([Vector((x0, yf, zf)), Vector((x1, yf, zf)), Vector((x1, 0.0, zw)), Vector((x0, 0.0, zw))], GALV,
            ROOF_GLAZING, (0, -0.15, 1))
    if lod < 2:
        mb.face([Vector((x0, yf, zf - 0.02)), Vector((x1, yf, zf - 0.02)), Vector((x1, 0.0, zw - 0.02)),
                 Vector((x0, 0.0, zw - 0.02))], GALV, ROOF_GLAZING, (0, 0.15, -1))
        for k in range(7):
            x = x0 + (x1 - x0) * k / 6
            wbox(mb, x - 0.05, x + 0.05, yf, 0.0, zf - 0.12, zf + 0.02, METAL, CAST_IRON, skip=("-y", "+y"))
    fr_c = Frame((x0, yf), (1, 0))
    fbox(mb, fr_c, 0.0, x1 - x0, zf - 0.15, zf + 0.25, 0.0, 0.15, WOOD, RAIL_GREEN, skip=("back",))
    fbox(mb, fr_c, 2.5, 9.5, zf + 0.25, zf + 0.95, 0.02, 0.12, WOOD, RAIL_GREEN, skip=("back", "bottom"))
    fquad(mb, fr_c, 2.6, 9.4, zf + 0.33, zf + 0.87, 0.125, SIGN, CREAM, uv="u")
    valance(mb, (x0, yf - 0.16), (x1, yf - 0.16), zf - 0.15, (0, -1), lod)
    for x in (x0 + 0.3, 12.5, 17.5, x1 - 0.3):
        iron_column(mb, x, yf + 0.25, 0.0, zf - 0.15, lod)
    if lod < 2:
        for u in (12.2, 17.8):
            lantern(mb, Frame((10.0, 0.0), (1, 0)), u - 10.0, 3.0, out=0.3)


# ---------------------------------------------------------------- police station

def blue_lamp(mb, fr, u, z, lod, out=0.45, a=0.2):
    """Traditional blue police lamp on a wall bracket; glass panes on M_Emissive_Lights (blue)."""
    if lod < 2:
        cyl(mb, fr.p(u, z + 0.7, 0.0), fr.p(u, z + 0.7, out), 0.03, 4, METAL, WHITE, cap_b=False, smooth=False)
        fbox(mb, fr, u - a - 0.03, u + a + 0.03, z - 0.06, z, out - a - 0.03, out + a + 0.03, METAL, WHITE)
    fbox(mb, fr, u - a, u + a, z, z + 0.48, out - a, out + a, LIGHT, BLUE_LAMP,
         skip=("top", "bottom") if lod < 2 else ("bottom",), uv="u")
    if lod < 2:
        e = a + 0.04
        c = [fr.p(u - e, z + 0.48, out - e), fr.p(u + e, z + 0.48, out - e), fr.p(u + e, z + 0.48, out + e),
             fr.p(u - e, z + 0.48, out + e)]
        apex, mid = fr.p(u, z + 0.75, out), fr.p(u, z + 0.48, out)
        for i in range(4):
            mb.face([c[i], c[(i + 1) % 4], apex], METAL, WHITE, (c[i] + c[(i + 1) % 4]) * 0.5 - mid + ZUP * 0.3)
        mb.face(c, METAL, WHITE, -ZUP)


def police_station(mb, *, seed=11):
    """Harbourne Police Station: 3-storey civic block 24 x 12 m, stone ground floor, brick
    above, cornice and parapet with a pediment, blue lamps and POLICE board over the entrance.
    Rear (yard, y=12): custody door with a canopy, long briefing-room window.
    WP4e: flat civic roof behind the parapet (as the HQ in police_ref_1) with a painted
    helipad, a plant room, condenser units and vents; deeper windows and weathering."""
    lod = mb.lod
    mb.hq = True
    mb.weather = seed
    W, D = 24.0, 12.0
    poly = [(0.0, 0.0), (W, 0.0), (W, D), (0.0, D)]
    frames = _poly_frames(poly)
    zg, z1, ze = 4.0, 7.4, 10.8
    st = (0.86, 0.84, 0.8)
    fr_t = FRAME_WHITE
    low = [Facade(mb, fr, L, 0.0, zg, STONE, st, stone_tint=STONE_T, frame_tint=fr_t, extra_z=(0.6,))
           for fr, L in frames]
    up = [Facade(mb, fr, L, zg, ze, BRICK, BRICK_T, stone_tint=STONE_T, frame_tint=fr_t, extra_z=(z1,))
          for fr, L in frames]
    lf, lr, lb, ll = low
    uf, ur, ub, ul = up
    lf.door(11.0, 13.0, 3.0, door_tint=NAVY, glazed=True, fan_h=0.55, surround="pilaster", lintel="keystone",
            step_h=0.32, step_out=0.6)
    for uc in (2.0, 5.0, 8.0, 16.0, 19.0, 22.0):
        lf.win(uc, 1.3, 1.0, 3.2, bars="2over2", lintel="keystone", sill_mat=STONE, wall_mat=STONE)
    for uc in (2.0, 5.0, 8.0, 12.0, 16.0, 19.0, 22.0):
        uf.win(uc, 1.2, zg + 0.9, zg + 2.8, bars="2over2", lintel="stone")
        uf.win(uc, 1.2, z1 + 0.8, z1 + 2.6, bars="2over2", lintel="stone")
    for f_low, f_up in ((lr, ur), (ll, ul)):
        for uc in (2.5, 6.0, 9.5):
            f_low.win(uc, 1.2, 1.0, 3.2, bars="2over2", lintel="keystone", wall_mat=STONE)
            f_up.win(uc, 1.1, zg + 0.9, zg + 2.7, bars="2over2", lintel="stone")
            f_up.win(uc, 1.1, z1 + 0.8, z1 + 2.5, bars="2over2", lintel="stone")
    # rear: custody door, briefing room window band, offices above
    lb.door(19.6, 21.0, 2.6, door_tint=(0.25, 0.27, 0.3), fan_h=0.0001, step_h=0.0, recess=0.3, lintel="stone",
            wall_mat=STONE)
    for uc in (4.0, 5.55, 7.1, 8.65):
        lb.win(uc, 1.35, 0.9, 3.1, simple=lod > 0, bars="fixed", lintel="stone", wall_mat=STONE)
    lb.win(14.5, 1.0, 1.4, 2.8, bars="1over1", lintel="stone", wall_mat=STONE)
    for uc in (2.0, 5.0, 8.0, 12.0, 16.0, 19.0, 22.0):
        ub.win(uc, 1.1, zg + 1.0, zg + 2.6, simple=True, bars="1over1", lintel="stone")
        ub.win(uc, 1.1, z1 + 0.9, z1 + 2.4, simple=True, bars="1over1", lintel="stone")
    for f in low + up:
        f.build()
    mask = [True] * 4
    ring_band(mb, poly, 0.0, 0.6, 0.05, mask, STONE, (0.7, 0.68, 0.64))
    ring_band(mb, poly, zg - 0.05, zg + 0.25, 0.08, mask, STONE, STONE_T)
    ring_band(mb, poly, z1 - 0.05, z1 + 0.08, 0.04, mask, STONE, STONE_T)
    for i in range(4):
        frA, LA = frames[i]
        quoins_lite(mb, frA, LA, frames[(i + 1) % 4][0], zg + 0.25, ze - 0.36)
    ph = 1.0
    parapet_ring(mb, poly, mask, ze, ph, BRICK, BRICK_T, STONE_T)
    pediment(mb, lf.fr, 9.0, 15.0, ze + ph + 0.1, 1.5, BRICK, BRICK_T, STONE_T)
    # POLICE board, blue lamps
    P = lf.fr
    fbox(mb, P, 10.0, 14.0, 3.38, 3.93, 0.0, 0.14, STONE, STONE_T, skip=("back",))
    fquad(mb, P, 10.12, 13.88, 3.45, 3.86, 0.145, SIGN, NAVY, uv="u")
    # LOD2 (under 12 % of the screen) drops the lamps, the custody canopy and the flag: fewer slots
    if lod < 2:
        for u in (10.4, 13.6):
            blue_lamp(mb, P, u, 2.55, lod)
        # custody canopy and sign at the rear
        fbox(mb, lb.fr, 19.1, 21.5, 2.85, 3.0, 0.0, 1.4, METAL, WHITE, skip=("back",))
        fbox(mb, lb.fr, 19.4, 21.2, 3.05, 3.45, 0.0, 0.05, SIGN, NAVY, skip=("back",), uv="u")
    # WP4e: flat roof behind the parapet with a helipad and rooftop plant, flagpole
    zr = ze + 0.03
    flat_roof(mb, [(0.25, 0.25), (W - 0.25, 0.25), (W - 0.25, D - 0.25), (0.25, D - 0.25)], zr,
              tint=(0.66, 0.66, 0.68))
    helipad(mb, 6.6, 6.2, zr, r=3.6)
    rooftop_kit(mb, 13.0, W - 0.6, 0.9, D - 0.6, zr, seed, plant=True, units=3, vents=2, hatch=True,
                light=GALV, light_tint=(0.86, 0.87, 0.88), dark=METAL, dark_tint=(0.25, 0.26, 0.28))
    if lod < 2:
        fz = ze + ph + 1.6
        cyl(mb, (12.0, 1.2, ze + ph), (12.0, 1.2, fz + 5.0), 0.05, 4 if lod < 2 else 3, GALV, WHITE, cap_b=True,
            smooth=False)
        flag = [Vector((12.05, 1.2, fz + 3.8)), Vector((13.9, 1.2, fz + 3.8)), Vector((13.9, 1.2, fz + 4.9)),
                Vector((12.05, 1.2, fz + 4.9))]
        mb.face(flag, FABRIC, NAVY, (0, -1, 0), uv="u")
        mb.face(flag, FABRIC, NAVY, (0, 1, 0), uv="u")
    if lod < 2:
        for u in (6.0, 18.0):
            lantern(mb, P, u, 2.9, out=0.3)
    downpipe(mb, ur.fr, D - 0.3, ze, gutter_out=0.3)
    downpipe(mb, ul.fr, 0.3, ze, gutter_out=0.3)


def yard_wall(mb, *, W=10.0, seed=12):
    """Custody yard wall: 2.6 m brick with stone coping, piers, anti-climb roller; faces -y."""
    lod = mb.lod
    garden_wall(mb, (0.0, 0.0), (W, 0.0), h=2.6, t=0.33, railing=False, brick_tint=BRICK_T, end_a=False,
                end_b=False)
    for x in (0.0, W / 2):
        pier(mb, x + 0.3, 0.0, w=0.62, h=2.8, brick_tint=BRICK_T)
    if lod < 2:
        cyl(mb, (0.0, 0.0, 2.82), (W, 0.0, 2.82), 0.09, 6 if lod == 0 else 4, METAL, WHITE, cap_a=True, smooth=lod == 0)


def yard_gate(mb, *, seed=13):
    """Yard entrance, 10 m: brick piers with lamps, 6.2 m sliding steel vehicle gate, pedestrian
    gate, wall stub. Faces -y."""
    lod = mb.lod
    for x, w in ((0.35, 0.7), (7.25, 0.62), (8.95, 0.62)):
        pier(mb, x, 0.0, w=w, h=3.0, brick_tint=BRICK_T)
        if lod < 2:
            cyl(mb, (x, 0.0, 3.08), (x, 0.0, 3.4), 0.14, 6, LIGHT, (1.0, 0.92, 0.78), smooth=False)
    garden_wall(mb, (9.26, 0.0), (10.0, 0.0), h=2.6, t=0.33, railing=False, brick_tint=BRICK_T, end_a=False,
                end_b=False)
    fr = Frame((0.0, 0.0), (1, 0))
    for (u0, u1, h) in ((0.7, 6.94, 2.4), (7.56, 8.64, 2.2)):
        for z in (0.12, h - 0.1):
            fbox(mb, fr, u0, u1, z, z + 0.1, -0.05, 0.05, GALV, WHITE, skip=("left", "right"))
        sp = 0.13 if lod == 0 else (0.35 if lod == 1 else 0.0)
        if sp:
            n = int((u1 - u0) / sp)
            for k in range(n):
                u = u0 + (k + 0.5) * (u1 - u0) / n
                fbox(mb, fr, u - 0.025, u + 0.025, 0.05, h + 0.12, -0.03, 0.03, GALV, WHITE,
                     skip=("bottom",) if lod == 0 else ("bottom", "back", "top"))
        else:
            fquad(mb, fr, u0, u1, 0.05, h, 0.0, GALV, WHITE)
            fquad(mb, fr, u0, u1, 0.05, h, 0.0, GALV, WHITE, facing=-1)
    if lod < 2:
        mb.face([Vector((0.7, -0.1, 0.005)), Vector((6.94, -0.1, 0.005)), Vector((6.94, 0.1, 0.005)),
                 Vector((0.7, 0.1, 0.005))], METAL, WHITE, ZUP)
        fbox(mb, fr, 0.05, 0.65, 1.6, 2.2, 0.35, 0.37, SIGN, WHITE, skip=("back",), uv="u")


def van_bays(mb, *, seed=14):
    """Canopy over 6 police van bays (3.6 m each, 8 m deep), open to -y, steel frame,
    mono-pitch roof with a navy fascia, bay lines, wheel stops, lights."""
    lod = mb.lod
    n, bw, D = 6, 3.6, 8.0
    W = n * bw
    zf, zb = 4.3, 4.8
    for k in range(n + 1):
        x = min(max(k * bw, 0.1), W - 0.1)
        for y in (0.15, D - 0.15):
            z = zf if y < 1 else zb
            wbox(mb, x - 0.1, x + 0.1, y - 0.1, y + 0.1, 0.0, z - 0.3, GALV, (0.8, 0.82, 0.86), skip=("-z", "+z"))
    for y, z in ((0.15, zf), (D - 0.15, zb)):
        wbox(mb, 0.0, W, y - 0.12, y + 0.12, z - 0.35, z - 0.05, GALV, (0.8, 0.82, 0.86),
             skip=("-x", "+x") if lod < 2 else ("-x", "+x", "-z"))
    top = [Vector((-0.2, -0.5, zf)), Vector((W + 0.2, -0.5, zf)), Vector((W + 0.2, D + 0.3, zb)),
           Vector((-0.2, D + 0.3, zb))]
    mb.face(top, GALV, (0.72, 0.74, 0.78), ZUP)
    if lod < 2:
        mb.face([p - ZUP * 0.06 for p in top], GALV, (0.9, 0.9, 0.92), -ZUP)
    fr = Frame((-0.2, -0.5), (1, 0))
    fbox(mb, fr, 0.0, W + 0.4, zf - 0.45, zf + 0.02, 0.0, 0.08, PAINTED, NAVY, skip=("back",))
    if lod < 2:
        fbox(mb, fr, 0.0, W + 0.4, zf - 0.45, zf - 0.35, 0.08, 0.09, PAINTED, YELLOW, skip=("back",))
    # floor slab, bay lines, wheel stops, lights
    mb.face([Vector((0, 0, 0.01)), Vector((W, 0, 0.01)), Vector((W, D, 0.01)), Vector((0, D, 0.01))], CONCRETE,
            (0.8, 0.8, 0.8), ZUP)
    if lod < 2:
        for k in range(n + 1):
            x = k * bw
            mb.face([Vector((x - 0.05, 0.4, 0.014)), Vector((x + 0.05, 0.4, 0.014)), Vector((x + 0.05, D - 0.4, 0.014)),
                     Vector((x - 0.05, D - 0.4, 0.014))], PAINTED, YELLOW, ZUP)
        for k in range(n):
            xc = (k + 0.5) * bw
            if lod == 0:
                for dx in (-0.8, 0.8):
                    wbox(mb, xc + dx - 0.35, xc + dx + 0.35, D - 1.2, D - 1.0, 0.0, 0.12, CONCRETE, YELLOW, skip=("-z",))
            z = zf + (zb - zf) * 0.5 - 0.1
            mb.face([Vector((xc - 0.6, D / 2 - 0.12, z)), Vector((xc + 0.6, D / 2 - 0.12, z)),
                     Vector((xc + 0.6, D / 2 + 0.12, z)), Vector((xc - 0.6, D / 2 + 0.12, z))], LIGHT, WHITE, -ZUP)


def stables(mb, *, seed=15):
    """Mounted unit stable block, 16 x 6.5 m, doors face -y: 4 stalls with Dutch doors (top leaf
    open onto the dark stall), tack room, lean-to canopy on timber posts, gabled slate roof with a
    ridge cupola and weathervane; hay bales, saddle racks, water trough, mounting block."""
    lod = mb.lod
    W, D, ze = 16.0, 6.5, 3.0
    poly = [(0.0, 0.0), (W, 0.0), (W, D), (0.0, D)]
    frames = _poly_frames(poly)
    fr = frames[0][0]
    doors = [1.7 + k * 3.4 for k in range(4)]
    dw = 1.3
    tack = 14.6
    holes = [(c - dw / 2, 0.0, c + dw / 2, 2.3) for c in doors] + [(tack - 0.475, 0.0, tack + 0.475, 2.15)]
    if lod == 2:
        fquad(mb, fr, 0.0, W, 0.0, ze, 0.0, BRICK, BRICK_T)
        for c in doors:
            fquad(mb, fr, c - dw / 2, c + dw / 2, 0.0, 2.3, 0.02, WOOD, STABLE_GREEN)
    else:
        wall_grid(mb, fr, 0.0, W, 0.0, ze, holes, BRICK, BRICK_T)
        rec = 0.25
        for (u0, z0, u1, z1) in holes:
            for u, n in ((u0, fr.U), (u1, -fr.U)):
                mb.face([fr.p(u, 0, 0), fr.p(u, z1, 0), fr.p(u, z1, -rec), fr.p(u, 0, -rec)], BRICK, BRICK_T, n)
            mb.face([fr.p(u0, z1, 0), fr.p(u1, z1, 0), fr.p(u1, z1, -rec), fr.p(u0, z1, -rec)], BRICK, BRICK_T, -ZUP)
            fbox(mb, fr, u0 - 0.1, u1 + 0.1, z1, z1 + 0.22, 0.0, 0.03, BRICK, (0.8, 0.72, 0.7), skip=("back",))
        dark = (0.25, 0.25, 0.25)
        for c in doors:
            u0, u1 = c - dw / 2, c + dw / 2
            fbox(mb, fr, u0, u1, 0.0, 1.25, -rec, -0.18, WOOD, STABLE_GREEN, skip=("back", "bottom"))
            # the dark stall behind the open top leaf: back, sides, ceiling, straw floor
            fquad(mb, fr, u0, u1, 1.25, 2.3, -0.9, METAL, dark)
            for u, n in ((u0, fr.U), (u1, -fr.U)):
                mb.face([fr.p(u, 1.25, -rec), fr.p(u, 2.3, -rec), fr.p(u, 2.3, -0.9), fr.p(u, 1.25, -0.9)], BRICK,
                        (0.6, 0.55, 0.52), n)
            mb.face([fr.p(u0, 2.3, -rec), fr.p(u1, 2.3, -rec), fr.p(u1, 2.3, -0.9), fr.p(u0, 2.3, -0.9)], METAL, dark,
                    -ZUP)
            mb.face([fr.p(u0, 1.25, -0.18), fr.p(u1, 1.25, -0.18), fr.p(u1, 1.25, -0.9), fr.p(u0, 1.25, -0.9)], FABRIC,
                    (0.5, 0.42, 0.25), ZUP)
            if lod == 0:
                fbox(mb, fr, u0 + 0.05, u1 - 0.05, 0.55, 0.65, -0.18, -0.16, WOOD, (0.9, 0.9, 0.9), skip=("back",))
                # top leaf swung open flat against the wall, hinged on the left jamb
                fbox(mb, Frame(fr.p(u0 - 0.06, 0, 0.0), fr.N), 0.0, dw * 0.95, 1.3, 2.25, -0.06, 0.0, WOOD,
                     STABLE_GREEN, skip=("bottom",))
        fbox(mb, fr, tack - 0.475, tack + 0.475, 0.0, 2.15, -rec, -0.2, WOOD, STABLE_GREEN, skip=("back", "bottom"))
    # side and back walls with small stable windows
    for (f, L), wins in zip(frames[1:], ([3.25], [4.0, 8.0, 12.0], [3.25])):
        wall_grid(mb, f, 0.0, L, 0.0, ze, [], BRICK, BRICK_T)
        for u in wins:
            fquad(mb, f, u - 0.4, u + 0.4, 1.6, 2.4, 0.02, GLASS, WHITE, uv="u")
            if lod < 2:
                fbox(mb, f, u - 0.47, u + 0.47, 1.5, 1.6, 0.0, 0.07, STONE, STONE_T, skip=("back",))
                fbox(mb, f, u - 0.47, u + 0.47, 2.4, 2.5, 0.0, 0.05, STONE, STONE_T, skip=("back",))
    ring_band(mb, poly, 0.0, 0.4, 0.04, [False, True, True, True], BRICK_BROWN, (0.8, 0.8, 0.82))
    # gabled slate roof
    pitch = 35.0
    t = math.tan(math.radians(pitch))
    zr = roof_z(ze, 0.3, 0.18, pitch)
    hip_roof(mb, poly, zr, pitch, wall_top=ze, offsets=[0.3] * 4, sloped=[True, False, True, False],
             gable_mat=BRICK, gable_tint=BRICK_T, fascia_tint=FRAME_WHITE, verge_mat=WOOD, verge_tint=FRAME_WHITE,
             ridge_tint=RIDGE_GREY)
    # lean-to canopy over the stall doors on timber posts
    zw, zo, yo = 2.95, 2.55, -1.45
    top = [Vector((-0.3, yo, zo)), Vector((W + 0.3, yo, zo)), Vector((W + 0.3, 0.0, zw)), Vector((-0.3, 0.0, zw))]
    mb.face(top, SLATE, (0.85, 0.88, 0.9), (0, -0.3, 1))
    if lod < 2:
        mb.face([p - ZUP * 0.04 for p in top], WOOD, FRAME_CREAM, (0, 0.3, -1))
    cfr = Frame((-0.3, yo), (1, 0))
    fbox(mb, cfr, 0.0, W + 0.6, zo - 0.18, zo + 0.02, 0.0, 0.04, WOOD, FRAME_WHITE,
         skip=("back",) if lod < 2 else ("back", "top", "bottom"))
    for x in (0.0, 4.0, 8.0, 12.0, W):
        xx = min(max(x, 0.1), W - 0.1)
        wbox(mb, xx - 0.08, xx + 0.08, yo + 0.12, yo + 0.28, 0.0, zo - 0.15, WOOD, (0.55, 0.4, 0.28),
             skip=("-z", "+z"))
    mb.face([Vector((-0.3, yo, 0.012)), Vector((W + 0.3, yo, 0.012)), Vector((W + 0.3, 0.0, 0.012)),
             Vector((-0.3, 0.0, 0.012))], CONCRETE, (0.85, 0.85, 0.83), ZUP)
    # ridge cupola with a weathervane
    rz = zr + t * (D / 2 + 0.3)
    cx, cy = W / 2, D / 2
    wbox(mb, cx - 0.5, cx + 0.5, cy - 0.5, cy + 0.5, rz - 0.4, rz + 0.8, WOOD, (0.95, 0.95, 0.95), skip=("-z", "+z"))
    if lod == 0:
        for k in range(4):
            z = rz + 0.05 + k * 0.17
            for (y, n) in ((cy - 0.52, (0, -1, 0)), (cy + 0.52, (0, 1, 0))):
                mb.face([Vector((cx - 0.4, y, z)), Vector((cx + 0.4, y, z)), Vector((cx + 0.4, y, z + 0.08)),
                         Vector((cx - 0.4, y, z + 0.08))], WOOD, (0.6, 0.6, 0.6), n)
    ap = Vector((cx, cy, rz + 1.5))
    c4 = [Vector((cx - 0.65, cy - 0.65, rz + 0.8)), Vector((cx + 0.65, cy - 0.65, rz + 0.8)),
          Vector((cx + 0.65, cy + 0.65, rz + 0.8)), Vector((cx - 0.65, cy + 0.65, rz + 0.8))]
    for i in range(4):
        mb.face([c4[i], c4[(i + 1) % 4], ap], SLATE, (0.8, 0.85, 0.85),
                (c4[i] + c4[(i + 1) % 4]) * 0.5 - Vector((cx, cy, rz)))
    if lod < 2:
        mb.face(c4, WOOD, FRAME_WHITE, -ZUP)
        cyl(mb, ap, ap + ZUP * 1.0, 0.02, 3, METAL, WHITE, cap_b=False, smooth=False)
        vane = [ap + Vector((-0.45, 0, 0.8)), ap + Vector((0.35, 0, 0.8)), ap + Vector((0.45, 0, 0.95)),
                ap + Vector((-0.35, 0, 0.95))]
        mb.face(vane, METAL, WHITE, (0, -1, 0))
        mb.face(vane, METAL, WHITE, (0, 1, 0))
    # hay bales stacked at the left end
    if lod == 2:
        wbox(mb, -1.6, -0.5, 0.4, 3.5, 0.0, 0.9, FABRIC, STRAW, skip=("-z",))
        return
    if lod == 1:
        wbox(mb, -1.6, -0.5, 0.4, 3.5, 0.0, 0.9, FABRIC, STRAW, skip=("-z",))
    else:
        for (y, z) in ((0.4, 0.0), (1.45, 0.0), (2.5, 0.0), (0.95, 0.46), (2.0, 0.46)):
            wbox(mb, -1.6, -0.55, y, y + 1.0, z, z + 0.45, FABRIC, STRAW, skip=("-z",))
        # saddle racks with saddles and bridles between the doors
        for k in range(3):
            u = 3.4 + k * 3.4
            fbox(mb, fr, u - 0.05, u + 0.05, 1.15, 1.25, 0.0, 0.55, METAL, WHITE, skip=("back",))
            fbox(mb, fr, u - 0.22, u + 0.22, 1.25, 1.42, 0.05, 0.55, WOOD, LEATHER, skip=("back",))
            fbox(mb, fr, u - 0.26, u + 0.26, 0.9, 1.25, 0.12, 0.16, WOOD, LEATHER, skip=("back",))
            fbox(mb, fr, u - 0.12, u + 0.12, 1.6, 2.1, 0.0, 0.04, WOOD, LEATHER, skip=("back",))
    # water trough (water surface just above the stone top) and mounting block
    tfr = Frame((W - 3.2, -0.8), (1, 0))
    fbox(mb, tfr, 0.0, 1.8, 0.0, 0.6, -0.55, 0.0, STONE, STONE_T, skip=("bottom",))
    mb.face([tfr.p(0.08, 0.605, -0.06), tfr.p(1.72, 0.605, -0.06), tfr.p(1.72, 0.605, -0.49),
             tfr.p(0.08, 0.605, -0.49)], GLASS, (0.35, 0.45, 0.5), ZUP)
    for k in range(3):
        fbox(mb, Frame((W + 0.4, -0.2), (0, 1)), 0.0, 1.0 - k * 0.3, 0.0, 0.25 * (k + 1), 0.0, 0.8, STONE,
             STONE_T, skip=("bottom",))
