"""Harbourne street props + crowd-control props (WP5).

Prop frame: x = right (seen from the front), y = back, z = up; the front faces -y, which the
export turns to Unity -Z (same as the building facades). Pivot = bottom centre.
Each prop function returns (MB, children) for a LOD; children (lamps, rotors) are built at LOD0
and shared by LOD0 + LOD1. Props have LOD0 + LOD1 only (spec: LOD2 = cull).
Colour comes from vertex colour tints on the shared city materials (WP4 convention);
graphics (cone bands, POLICE plates, tape) use the M_Livery_Police atlas.
"""
import math

import bmesh
from mathutils import Vector

import livery as LV
import plib as P
from plib import (CONCRETE, FABRIC, GALV, GLASS, GRASS, LIGHT, LIVERY, METAL, MB, SIGN, WOOD, cbox, box, cyl, lathe,
                  lathe_uv, obox, tube)

IRON = (1.0, 1.0, 1.0)            # M_Metal_Dark untinted = black cast iron
IRON_GREEN = (0.55, 0.9, 0.7)
GOLD = (0.86, 0.66, 0.24)
RED = (0.78, 0.07, 0.06)
WOODC = (0.6, 0.4, 0.24)
WOOD_DARK = (0.42, 0.28, 0.18)
CREAM = (0.93, 0.89, 0.76)
PBLUE_FAB = (0.12, 0.22, 0.58)
GREY = (0.5, 0.52, 0.55)
DGREEN = (0.16, 0.3, 0.22)
BLACKP = (0.12, 0.12, 0.13)
WHITEP = (0.95, 0.95, 0.93)


def S(name):
    uv = LV.sw(name)
    return [uv]


def seg(lod, a, b):
    return a if lod == 0 else b


# ---------------------------------------------------------------- crowd control

def barrier(lod, police=False):
    mb = MB()
    hx, h = 1.1, 1.1
    s6 = seg(lod, 6, 4)
    for x in (-hx, hx):
        cyl(mb, (x, 0, 0.05), (x, 0, h), 0.022, s6, GALV)
        # flat foot + strut
        box(mb, x - 0.03, x + 0.03, -0.32, 0.32, 0.0, 0.025, GALV, skip=("-z",))
        if lod == 0:
            cyl(mb, (x, -0.28, 0.025), (x, 0, 0.32), 0.012, 4, GALV, cap_b=False)
            cyl(mb, (x, 0.28, 0.025), (x, 0, 0.32), 0.012, 4, GALV, cap_b=False)
    for z in (0.2, h):
        cyl(mb, (-hx, 0, z), (hx, 0, z), 0.022, s6, GALV, cap_b=False)
    n = seg(lod, 14, 6)
    for i in range(n):
        x = -hx + (2 * hx) * (i + 1) / (n + 1)
        if lod == 0:
            cyl(mb, (x, 0, 0.2), (x, 0, h), 0.009, 3, GALV, cap_b=False)
        else:
            mb.face([(x - 0.012, -0.005, 0.2), (x + 0.012, -0.005, 0.2), (x + 0.012, -0.005, h), (x - 0.012, -0.005, h)],
                    GALV, n=(0, -1, 0))
            mb.face([(x - 0.012, 0.005, 0.2), (x + 0.012, 0.005, 0.2), (x + 0.012, 0.005, h), (x - 0.012, 0.005, h)],
                    GALV, n=(0, 1, 0))
    if lod == 0:
        # interlock: hooks on the left end, eyes on the right (2.3 m pitch)
        for z in (0.32, 0.95):
            cyl(mb, (-hx, 0, z), (-hx - 0.07, 0, z), 0.01, 4, GALV)
            cyl(mb, (-hx - 0.07, 0, z), (-hx - 0.07, 0, z - 0.06), 0.01, 4, GALV)
            box(mb, hx, hx + 0.06, -0.012, 0.012, z - 0.02, z + 0.02, GALV)
    if police:
        def plate(face):
            def f(p):
                fu = (p.x + 0.36) / 0.72
                fu = 1 - fu if face == "+y" else fu
                return LV.ruv("police_navy", fu, (p.z - 0.58) / 0.12)
            return f
        uv = {"-y": plate("-y"), "+y": plate("+y"), "-x": lambda p: LV.sw("navy"), "+x": lambda p: LV.sw("navy"),
              "+z": lambda p: LV.sw("navy"), "-z": lambda p: LV.sw("navy")}
        box(mb, -0.36, 0.36, -0.018, 0.018, 0.58, 0.70, LIVERY, uv=uv)
    return mb, []


def cone(lod):
    mb = MB()
    s = seg(lod, 14, 8)
    box(mb, -0.19, 0.19, -0.19, 0.19, 0.0, 0.035, LIVERY, uv=lambda p: LV.sw("rubber"), skip=("-z",))
    o, w = LV.sw("orange"), LV.sw("refl_white")
    prof = [(0.165, 0.035), (0.15, 0.2), (0.125, 0.33), (0.115, 0.4), (0.095, 0.52), (0.085, 0.58),
            (0.06, 0.7), (0.03, 0.75)]
    uvs = [o, o, w, o, w, o, o]
    if lod == 1:
        prof = [(0.165, 0.035), (0.125, 0.33), (0.095, 0.52), (0.03, 0.75)]
        uvs = [o, w, o]
    lathe_uv(mb, prof, s, LIVERY, uvs + [o])
    return mb, []


def cordon_post(lod):
    mb = MB()
    s = seg(lod, 12, 6)
    lathe_uv(mb, [(0.17, 0.0), (0.17, 0.03), (0.06, 0.06), (0.035, 0.07)], s, LIVERY,
             [LV.sw("rubber")] * 3 + [LV.sw("rubber")])
    yel, blk = LV.sw("yellow"), LV.sw("black")
    lathe_uv(mb, [(0.028, 0.07), (0.028, 0.35), (0.028, 0.55), (0.028, 0.75), (0.028, 0.9)], seg(lod, 8, 6), LIVERY,
             [yel, blk, yel, blk, blk], top_cap=False)
    lathe_uv(mb, [(0.045, 0.88), (0.045, 1.0), (0.035, 1.02)], seg(lod, 10, 6), LIVERY,
             [LV.sw("black"), LV.sw("black"), LV.sw("black")])
    return mb, []


def cordon_tape(lod):
    """1 m of police tape at 0.95 m, pivot at its start (x = 0). Scale X to the post distance."""
    mb = MB()
    n = seg(lod, 6, 2)
    h = 0.075
    for i in range(n):
        x0, x1 = i / n, (i + 1) / n
        sag0 = -0.06 * math.sin(math.pi * x0)
        sag1 = -0.06 * math.sin(math.pi * x1)
        pts = [Vector((x0, 0, 0.95 + sag0)), Vector((x1, 0, 0.95 + sag1)), Vector((x1, 0, 0.95 + sag1 + h)),
               Vector((x0, 0, 0.95 + sag0 + h))]
        uv = [LV.ruv("tape", x0, 0), LV.ruv("tape", x1, 0), LV.ruv("tape", x1, 1), LV.ruv("tape", x0, 1)]
        P.quad2(mb, pts, LIVERY, uv=uv, n=(0, -1, 0))
    return mb, []


def heras(lod):
    mb = MB()
    hx, h = 1.72, 2.0
    s6 = seg(lod, 6, 4)
    for x in (-hx, hx):
        cyl(mb, (x, 0, 0.1), (x, 0, h), 0.02, s6, GALV)
    for z in (0.12, h - 0.02):
        cyl(mb, (-hx, 0, z), (hx, 0, z), 0.02, s6, GALV, cap_b=False)
    nv = seg(lod, 14, 6)
    for i in range(nv):
        x = -hx + 2 * hx * (i + 1) / (nv + 1)
        box(mb, x - 0.004, x + 0.004, -0.004, 0.004, 0.12, h - 0.02, GALV, skip=("-z", "+z", "-x", "+x") if lod else
            ("-z", "+z"))
    nh = seg(lod, 6, 2)
    for i in range(nh):
        z = 0.12 + (h - 0.14) * (i + 1) / (nh + 1)
        box(mb, -hx, hx, -0.004, 0.004, z - 0.004, z + 0.004, GALV, skip=("-x", "+x"))
    for x in (-hx, hx):
        if lod == 0:
            P.bbox(mb, x - 0.32, x + 0.32, -0.11, 0.11, 0.0, 0.14, CONCRETE, GREY, b=0.02)
        else:
            box(mb, x - 0.32, x + 0.32, -0.11, 0.11, 0.0, 0.14, CONCRETE, GREY, skip=("-z",))
    return mb, []


def turnstile(lod):
    mb = MB()
    h = 2.3
    for x in (-0.68, 0.68):
        box(mb, x - 0.05, x + 0.05, -0.55, 0.55, 0.0, h, GALV, skip=("-z",))
    box(mb, -0.75, 0.75, -0.6, 0.6, h, h + 0.12, GALV)
    # fixed comb on the left post
    for k in range(seg(lod, 7, 3)):
        z = 0.25 + k * (1.8 / max(1, seg(lod, 6, 2)))
        box(mb, -0.63, -0.38, -0.012, 0.012, z - 0.012, z + 0.012, GALV)
    box(mb, -0.8, 0.8, -0.65, 0.65, -0.02, 0.0, CONCRETE, GREY, skip=("-z",)) if lod == 0 else None
    rotor = MB()
    if lod == 0:
        cyl(rotor, (0.15, 0, 0.05), (0.15, 0, 2.2), 0.04, 6, GALV)
        for w in range(3):
            a = math.radians(90 + 120 * w)
            d = Vector((math.cos(a), math.sin(a), 0))
            for k in range(6):
                z = 0.3 + k * 0.32
                P.prism(rotor, [(-0.012, -0.012), (0.012, -0.012), (0, 0.012)],
                        Vector((0.15, 0, z)) + d * 0.04, Vector((0.15, 0, z)) + d * 0.56, GALV, caps=False)
        return mb, [("Turnstile_Rotor", rotor, Vector((0.15, 0, 0)))]
    return mb, []


def police_tent(lod):
    mb = MB()
    hw, eave, peak = 1.5, 2.1, 2.95
    for x in (-hw, hw):
        for y in (-hw, hw):
            box(mb, x - 0.025, x + 0.025, y - 0.025, y + 0.025, 0.0, eave, GALV, skip=("-z",))
    tip = Vector((0, 0, peak))
    c = [Vector((-hw - 0.05, -hw - 0.05, eave)), Vector((hw + 0.05, -hw - 0.05, eave)),
         Vector((hw + 0.05, hw + 0.05, eave)), Vector((-hw - 0.05, hw + 0.05, eave))]
    for i in range(4):
        a, b = c[i], c[(i + 1) % 4]
        mb.face([a, b, tip], FABRIC, PBLUE_FAB, n=((a + b) / 2 - Vector((0, 0, eave - 1))).normalized())
        mb.face([b, a, tip], FABRIC, PBLUE_FAB, n=-((a + b) / 2 - Vector((0, 0, eave - 1))).normalized())
    # valance with POLICE on the outside
    vh = 0.3
    for i in range(4):
        a, b = c[i], c[(i + 1) % 4]
        out = ((a + b) / 2).copy()
        out.z = 0
        out.normalize()
        pts = [a - Vector((0, 0, vh)), b - Vector((0, 0, vh)), b, a]
        uv = [LV.ruv("police_navy", 0, 0), LV.ruv("police_navy", 1, 0), LV.ruv("police_navy", 1, 1),
              LV.ruv("police_navy", 0, 1)]
        mb.face(pts, LIVERY, P.WHITE, out, uv)
        mb.face(list(reversed(pts)), LIVERY, P.WHITE, -out, [LV.sw("navy")] * 4)
    if lod == 0:
        # folding table + two chairs inside
        box(mb, -0.8, 0.8, 0.2, 0.75, 0.72, 0.75, WOOD, WHITEP)
        for x in (-0.75, 0.75):
            box(mb, x - 0.02, x + 0.02, 0.45, 0.5, 0.0, 0.72, GALV, skip=("-z",))
        for x in (-0.4, 0.4):
            box(mb, x - 0.2, x + 0.2, -0.3, 0.05, 0.44, 0.47, METAL)
            box(mb, x - 0.2, x + 0.2, -0.33, -0.3, 0.47, 0.85, METAL)
            for dx in (-0.18, 0.18):
                box(mb, x + dx - 0.012, x + dx + 0.012, -0.3, -0.27, 0.0, 0.44, METAL, skip=("-z",))
    return mb, []


# ---------------------------------------------------------------- lighting

def lamp_victorian(lod):
    mb = MB()
    s = seg(lod, 10, 6)
    if lod == 0:
        prof = [(0.2, 0.0), (0.2, 0.1), (0.15, 0.16), (0.15, 0.55), (0.1, 0.64), (0.08, 0.78), (0.065, 0.85),
                (0.055, 3.25), (0.07, 3.3), (0.07, 3.38), (0.1, 3.44), (0.1, 3.48)]
        tints = [IRON_GREEN] * 11
        mats = [METAL] * 11
        mats[8] = WOOD
        tints[8] = GOLD
    else:
        prof = [(0.2, 0.0), (0.15, 0.16), (0.15, 0.55), (0.065, 0.85), (0.055, 3.3), (0.1, 3.48)]
        tints = [IRON_GREEN] * 5
        mats = [METAL] * 5
    lathe(mb, prof, s, METAL, tints=tints, mats=mats, top_cap=True)
    # cross arm (ladder rest)
    box(mb, -0.32, 0.32, -0.02, 0.02, 3.05, 3.09, METAL, IRON_GREEN)
    # lantern: tapered 4-sided glass box, frame, roof pyramid, finial
    zb, zt = 3.5, 4.05
    rb, rt = 0.14, 0.2
    cnr_b = [Vector((sx * rb, sy * rb, zb)) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    cnr_t = [Vector((sx * rt, sy * rt, zt)) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    if lod == 0:
        for p, q in zip(cnr_b, cnr_t):
            cyl(mb, p, q, 0.012, 4, METAL, IRON_GREEN, cap_b=False)
    roof_c = [Vector((sx * 0.25, sy * 0.25, zt + 0.02)) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    apex = Vector((0, 0, zt + 0.28))
    for i in range(4):
        mb.face([roof_c[i], roof_c[(i + 1) % 4], apex], METAL, IRON_GREEN,
                n=((roof_c[i] + roof_c[(i + 1) % 4]) / 2 - Vector((0, 0, zt))))
    mb.face(list(reversed(roof_c)), METAL, IRON_GREEN, n=(0, 0, -1))
    if lod == 0:
        cyl(mb, (0, 0, zt + 0.26), (0, 0, zt + 0.4), 0.02, 6, METAL, GOLD)
        lathe(mb, [(0.06, zb - 0.06), (0.14, zb)], 8, METAL, IRON_GREEN, top_cap=False)
    lamp = MB()
    for i in range(4):
        a, b = cnr_b[i], cnr_b[(i + 1) % 4]
        c2, d = cnr_t[(i + 1) % 4], cnr_t[i]
        hz = (a + b) / 2
        hz.z = 0.0
        lamp.face([a, b, c2, d], LIGHT, P.L_LAMP, n=hz, uv="u")
    lamp.face(list(reversed(cnr_b)), LIGHT, P.L_LAMP, n=(0, 0, -1), uv="u")
    return mb, [("Light_Lamp", lamp, Vector((0, 0, (zb + zt) / 2)))] if lod == 0 else []


def lamp_modern(lod):
    mb = MB()
    s = seg(lod, 8, 6)
    cyl(mb, (0, 0, 0), (0, 0, 6.0), 0.085, s, GALV, GREY, r2=0.055)
    if lod == 0:
        box(mb, -0.06, 0.06, -0.095, -0.07, 0.6, 1.1, GALV, GREY)
    # outreach arm to the front (-y) and the LED head
    P.tube(mb, [(0, 0, 5.95), (0, -0.4, 6.15), (0, -1.1, 6.25)], 0.035, seg(lod, 6, 4), GALV, GREY)
    P.bbox(mb, -0.14, 0.14, -1.6, -0.98, 6.18, 6.3, GALV, (0.3, 0.31, 0.33), b=0.03, bottom=True) if lod == 0 else \
        box(mb, -0.14, 0.14, -1.6, -0.98, 6.18, 6.3, GALV, (0.3, 0.31, 0.33))
    lamp = MB()
    lamp.face([(-0.11, -1.56, 6.175), (0.11, -1.56, 6.175), (0.11, -1.02, 6.175), (-0.11, -1.02, 6.175)], LIGHT,
              P.L_WARM, n=(0, 0, -1), uv="u")
    return mb, [("Light_Lamp", lamp, Vector((0, -1.29, 6.17)))] if lod == 0 else []


def traffic_light(lod):
    mb = MB()
    s = seg(lod, 8, 6)
    cyl(mb, (0, 0, 0), (0, 0, 3.3), 0.06, s, METAL, GREY)
    if lod == 0:
        lathe(mb, [(0.1, 0.0), (0.1, 0.3), (0.065, 0.36)], s, METAL, GREY, top_cap=False)
        box(mb, -0.08, 0.08, -0.14, -0.06, 1.0, 1.25, METAL, (0.75, 0.75, 0.2))  # push-button box
    # signal head with backboard (white border)
    zc = 2.85
    box(mb, -0.15, 0.15, -0.2, -0.06, zc - 0.45, zc + 0.45, METAL, BLACKP)
    box(mb, -0.27, 0.27, -0.06, -0.035, zc - 0.55, zc + 0.55, METAL, BLACKP)
    if lod == 0:
        for (x0, x1, z0, z1) in ((-0.27, 0.27, zc + 0.51, zc + 0.55), (-0.27, 0.27, zc - 0.55, zc - 0.51),
                                 (-0.27, -0.23, zc - 0.55, zc + 0.55), (0.23, 0.27, zc - 0.55, zc + 0.55)):
            box(mb, x0, x1, -0.066, -0.06, z0, z1, WOOD, WHITEP, skip=("+y",))
    lights = []
    for k, (nm, col) in enumerate((("Light_Red", P.L_RED), ("Light_Amber", P.L_AMBER), ("Light_Green", P.L_GREEN))):
        z = zc + 0.28 - k * 0.28
        if lod == 0:
            # hood
            box(mb, -0.12, 0.12, -0.32, -0.2, z + 0.1, z + 0.115, METAL, BLACKP)
            lm = MB()
            cyl(lm, (0, -0.205, z), (0, -0.21, z), 0.1, 10, LIGHT, col, cap_b=True, uv="u")
            lights.append((nm, lm, Vector((0, -0.21, z))))
    return mb, lights


def belisha(lod):
    mb = MB()
    s = seg(lod, 8, 6)
    zs = [0.0] + [0.3 + 0.3 * k for k in range(8)] + [2.6]
    prof = [(0.055, z) for z in zs]
    tints = [BLACKP if k % 2 == 0 else WHITEP for k in range(len(zs) - 1)]
    if lod == 1:
        prof = [(0.055, 0.0), (0.055, 2.6)]
        tints = [GREY]
    lathe(mb, prof, s, WOOD, tints=tints, top_cap=False)
    lathe(mb, [(0.1, 2.58), (0.06, 2.64)], s, METAL, BLACKP, top_cap=False)
    glob = MB()
    rs = 0.15
    pr = [(rs * math.sin(math.pi * t / 6), 2.79 - rs * math.cos(math.pi * t / 6)) for t in range(1, 6)]
    lathe(glob, [(0.06, 2.64)] + pr + [(0.0001, 2.79 + rs)], 10, LIGHT, P.L_AMBER, top_cap=False, uv="u")
    return mb, [("Light_Beacon", glob, Vector((0, 0, 2.79)))] if lod == 0 else []


# ---------------------------------------------------------------- street furniture

def bin_(lod):
    mb = MB()
    s = seg(lod, 12, 6)
    if lod == 0:
        prof = [(0.26, 0.0), (0.27, 0.06), (0.27, 0.62), (0.28, 0.66), (0.28, 0.74), (0.27, 0.76), (0.27, 0.92),
                (0.29, 0.94), (0.24, 1.02), (0.12, 1.06)]
        tints = [IRON] * 9
        mats = [METAL] * 9
        mats[3], tints[3] = WOOD, GOLD
    else:
        prof = [(0.26, 0.0), (0.27, 0.92), (0.29, 0.94), (0.12, 1.06)]
        tints = [IRON] * 3
        mats = [METAL] * 3
    lathe(mb, prof, s, METAL, tints=tints, mats=mats)
    if lod == 0:
        # front slot + label plate
        box(mb, -0.14, 0.14, -0.29, -0.26, 0.8, 0.88, METAL, (0.2, 0.2, 0.2))
        box(mb, -0.1, 0.1, -0.285, -0.27, 0.45, 0.55, SIGN, WHITEP, uv="u")
    return mb, []


def bench(lod):
    mb = MB()
    L = 1.8
    for x in (-L / 2 + 0.06, L / 2 - 0.06):
        # cast iron end: front leg, rear leg, seat rail, arm, back upright
        box(mb, x - 0.025, x + 0.025, -0.25, -0.2, 0.0, 0.62, METAL, IRON, skip=("-z",))
        obox(mb, (x, 0.2, 0.42), (1, 0, 0), (0, 1, 0.25), (0, -0.25, 1), 0.05, 0.05, 0.86, METAL, IRON)
        box(mb, x - 0.025, x + 0.025, -0.28, 0.2, 0.40, 0.44, METAL, IRON)
        box(mb, x - 0.03, x + 0.03, -0.3, 0.05, 0.62, 0.66, METAL, IRON)
    ns = seg(lod, 4, 2)
    for k in range(ns):
        y0 = -0.27 + k * (0.42 / ns)
        box(mb, -L / 2, L / 2, y0, y0 + 0.42 / ns - 0.015, 0.44, 0.475, WOOD, WOODC)
    nb = seg(lod, 3, 1)
    for k in range(nb):
        z = 0.55 + k * 0.13 if lod == 0 else 0.68
        hh = 0.09 if lod == 0 else 0.3
        y = 0.2 + (z - 0.42) * 0.25
        obox(mb, (0, y + 0.03, z + hh / 2), (1, 0, 0), (0, 1, 0.25), (0, -0.25, 1), L, 0.03, hh, WOOD, WOODC)
    return mb, []


def bollard(lod):
    mb = MB()
    s = seg(lod, 10, 6)
    if lod == 0:
        prof = [(0.12, 0.0), (0.11, 0.08), (0.09, 0.12), (0.085, 0.7), (0.1, 0.74), (0.1, 0.8), (0.085, 0.84),
                (0.085, 0.9), (0.06, 0.97), (0.02, 1.0)]
        tints = [IRON] * 9
        mats = [METAL] * 9
        mats[4], tints[4] = WOOD, GOLD
    else:
        prof = [(0.12, 0.0), (0.09, 0.12), (0.085, 0.9), (0.02, 1.0)]
        tints, mats = [IRON] * 3, [METAL] * 3
    lathe(mb, prof, s, METAL, tints=tints, mats=mats)
    return mb, []


def bollard_steel(lod):
    """WP5b: modern brushed-steel pedestrian-zone bollard with two reflective bands (police_ref_1/3 kerbs)."""
    mb = MB()
    s = seg(lod, 10, 6)
    if lod == 0:
        prof = [(0.07, 0.0), (0.07, 0.62), (0.07, 0.68), (0.07, 0.74), (0.07, 0.8), (0.07, 0.86), (0.07, 0.9), (0.05, 0.93),
                (0.01, 0.94)]
        tints = [P.WHITE, P.WHITE, (0.12, 0.12, 0.13), P.WHITE, (0.12, 0.12, 0.13), P.WHITE, P.WHITE, P.WHITE]
        mats = [GALV, WOOD, GALV, WOOD, GALV, GALV, GALV, GALV]
        tints[1] = tints[3] = WHITEP
    else:
        prof = [(0.07, 0.0), (0.07, 0.9), (0.01, 0.94)]
        tints, mats = [P.WHITE] * 2, [GALV] * 2
    lathe(mb, prof, s, GALV, tints=tints, mats=mats)
    return mb, []


def post_box(lod):
    mb = MB()
    s = seg(lod, 12, 8)
    if lod == 0:
        prof = [(0.27, 0.0), (0.27, 0.12), (0.23, 0.16), (0.23, 1.28), (0.27, 1.32), (0.27, 1.38), (0.22, 1.47),
                (0.12, 1.53), (0.03, 1.55)]
        tints = [BLACKP, BLACKP] + [RED] * 6
    else:
        prof = [(0.27, 0.0), (0.27, 0.12), (0.23, 0.16), (0.23, 1.3), (0.27, 1.36), (0.03, 1.55)]
        tints = [BLACKP, BLACKP] + [RED] * 3
    lathe(mb, prof, s, WOOD, tints=tints)
    if lod == 0:
        box(mb, -0.12, 0.12, -0.25, -0.22, 1.1, 1.15, METAL, BLACKP)           # posting slot
        box(mb, -0.08, 0.08, -0.245, -0.225, 0.75, 0.95, SIGN, WHITEP, uv="u")  # collection plate
        box(mb, -0.05, 0.05, -0.245, -0.225, 1.18, 1.26, WOOD, GOLD)            # cipher
    return mb, []


def phone_box(lod):
    """K6-style kiosk: red cast frame, glazed sides with bars, TELEPHONE headers, domed roof."""
    mb = MB()
    hw, h = 0.46, 2.35
    box(mb, -hw - 0.03, hw + 0.03, -hw - 0.03, hw + 0.03, 0.0, 0.12, WOOD, RED, skip=("-z",))
    for sx in (-1, 1):
        for sy in (-1, 1):
            box(mb, sx * hw - 0.06, sx * hw + 0.06, sy * hw - 0.06, sy * hw + 0.06, 0.12, h, WOOD, RED)
    gz0, gz1 = 0.5, 1.95
    for side in range(4):
        ang = side * math.pi / 2
        U = Vector((math.cos(ang), math.sin(ang), 0))
        N = Vector((math.sin(ang), -math.cos(ang), 0))
        o = N * (hw - 0.03)
        # lower panel, glazing, header box
        pts = lambda u0, u1, z0, z1, d: [o + N * d + U * u0 + Vector((0, 0, z0)), o + N * d + U * u1 + Vector((0, 0, z0)),
                                         o + N * d + U * u1 + Vector((0, 0, z1)), o + N * d + U * u0 + Vector((0, 0, z1))]
        mb.face(pts(-hw + 0.06, hw - 0.06, 0.12, gz0, 0.02), WOOD, RED, n=N)
        mb.face(pts(-hw + 0.06, hw - 0.06, gz0, gz1, -0.01), GLASS, P.WHITE, n=N, uv="u")
        mb.face(pts(-hw + 0.06, hw - 0.06, gz1, 2.1, 0.02), WOOD, RED, n=N)
        mb.face(pts(-hw + 0.1, hw - 0.1, 2.12, 2.24, 0.05), SIGN, P.WHITE, n=N, uv="u")
        mb.face(pts(-hw + 0.06, hw - 0.06, 2.1, h, 0.02), WOOD, RED, n=N)
        if lod == 0:
            for u in (-0.13, 0.13):
                c = o + N * 0.0 + U * u
                obox(mb, c + Vector((0, 0, (gz0 + gz1) / 2)), U, N, (0, 0, 1), 0.025, 0.03, gz1 - gz0, WOOD, RED,
                     skip=("-y",))
            for k in range(1, 8):
                z = gz0 + (gz1 - gz0) * k / 8
                obox(mb, o + Vector((0, 0, z)), U, N, (0, 0, 1), 2 * hw - 0.12, 0.03, 0.02, WOOD, RED, skip=("-y",))
            obox(mb, o + N * 0.035 + Vector((0, 0, 2.18)), U, N, (0, 0, 1), 2 * hw - 0.16, 0.05, 0.16, WOOD, RED,
                 skip=("-y", "+y"))
    # domed roof
    k2 = math.sqrt(2.0)  # 4-sided lathe: radius to the corners
    rp = [((hw + 0.05) * k2, h), ((hw + 0.05) * k2, h + 0.06), ((hw - 0.05) * k2, h + 0.16), (0.25 * k2, h + 0.25),
          (0.05 * k2, h + 0.29)]
    lathe(mb, rp if lod == 0 else [rp[0], rp[1], rp[-1]], 4, WOOD, RED)
    if lod == 0:
        box(mb, -0.05, 0.05, -0.01, 0.01, h + 0.29, h + 0.38, WOOD, GOLD)
    return mb, []


def bus_stop(lod):
    mb = MB()
    L, D, H = 3.0, 1.3, 2.5
    # frame posts
    for x in (-L / 2, 0.0, L / 2):
        box(mb, x - 0.04, x + 0.04, D - 0.04, D + 0.04, 0.0, H, METAL, (0.35, 0.37, 0.4), skip=("-z",))
    for x in (-L / 2, L / 2):
        box(mb, x - 0.04, x + 0.04, 0.0, 0.08, 0.0, H, METAL, (0.35, 0.37, 0.4), skip=("-z",))
    # roof (slight slope back)
    box(mb, -L / 2 - 0.08, L / 2 + 0.08, -0.12, D + 0.1, H, H + 0.08, GALV, GREY)
    # glazing: back + two sides (double-sided)
    P.quad2(mb, [(-L / 2 + 0.04, D, 0.15), (L / 2 - 0.04, D, 0.15), (L / 2 - 0.04, D, H - 0.05),
                 (-L / 2 + 0.04, D, H - 0.05)], GLASS, uv="u", n=(0, -1, 0))
    for x in (-L / 2, L / 2):
        P.quad2(mb, [(x, 0.08, 0.15), (x, D - 0.04, 0.15), (x, D - 0.04, H - 0.05), (x, 0.08, H - 0.05)], GLASS, uv="u",
                n=(1, 0, 0))
    # advert panel at the right end, timetable on the back glass
    box(mb, L / 2 - 0.06, L / 2 + 0.06, 0.15, 1.2, 0.5, 2.2, METAL, (0.3, 0.3, 0.32))
    box(mb, L / 2 - 0.07, L / 2 + 0.07, 0.2, 1.15, 0.55, 2.15, SIGN, P.WHITE, uv="u", skip=("-z", "+z", "-y", "+y"))
    box(mb, -0.6, -0.1, D - 0.03, D - 0.01, 1.2, 1.8, SIGN, P.WHITE, uv="u")
    # bench
    box(mb, -1.0, 0.6, D - 0.38, D - 0.06, 0.45, 0.5, GALV, GREY)
    for x in (-0.95, 0.55):
        box(mb, x - 0.02, x + 0.02, D - 0.3, D - 0.2, 0.0, 0.45, METAL, skip=("-z",))
    # bus stop flag on its own pole at the kerb side (front)
    cyl(mb, (-L / 2 - 0.4, -0.2, 0), (-L / 2 - 0.4, -0.2, 2.9), 0.04, seg(lod, 8, 4), METAL, (0.3, 0.3, 0.32))
    box(mb, -L / 2 - 0.37, -L / 2 + 0.05, -0.22, -0.18, 2.35, 2.85, SIGN, P.WHITE, uv="u")
    # WP5b: operator-red roof fascia front + sides (reads from the RTS camera), kerb plinth
    box(mb, -L / 2 - 0.09, L / 2 + 0.09, -0.15, -0.11, H - 0.1, H + 0.12, METAL, RED, skip=("+y",))
    for x in (-L / 2 - 0.09, L / 2 + 0.05):
        box(mb, x, x + 0.04, -0.15, D + 0.1, H - 0.1, H + 0.12, METAL, RED, skip=("-x",) if x > 0 else ("+x",))
    if lod == 0:
        box(mb, -L / 2, L / 2, D - 0.06, D + 0.06, 0.0, 0.15, GALV, (0.55, 0.56, 0.57), skip=("-z",))
    return mb, []


def railings(lod):
    """2.0 m section of spear-top railings, 1.1 m; sections chain along X every 2.0 m."""
    mb = MB()
    L = 2.0
    for z in (0.12, 0.95):
        box(mb, -L / 2, L / 2, -0.012, 0.012, z, z + 0.03, METAL, IRON)
    box(mb, -L / 2, -L / 2 + 0.06, -0.04, 0.04, 0.0, 1.2, METAL, IRON, skip=("-z",))
    n = seg(lod, 14, 7)
    for i in range(n):
        x = -L / 2 + 0.06 + (L - 0.06) * (i + 0.5) / n
        if lod == 0:
            P.prism(mb, [(-0.01, -0.01), (0.01, -0.01), (0.01, 0.01), (-0.01, 0.01)], (x, 0, 0.0), (x, 0, 1.02), METAL,
                    IRON, caps=False)
            tip = Vector((x, 0, 1.12))
            q = [Vector((x - 0.022, -0.012, 1.02)), Vector((x + 0.022, -0.012, 1.02)),
                 Vector((x + 0.022, 0.012, 1.02)), Vector((x - 0.022, 0.012, 1.02))]
            for k in range(4):
                mb.face([q[k], q[(k + 1) % 4], tip], METAL, GOLD if False else IRON,
                        n=(q[k] + q[(k + 1) % 4]) / 2 - Vector((x, 0, 1.02)))
        else:
            mb.face([(x - 0.012, -0.01, 0.0), (x + 0.012, -0.01, 0.0), (x + 0.012, -0.01, 1.08), (x, -0.01, 1.12),
                     (x - 0.012, -0.01, 1.08)], METAL, IRON, n=(0, -1, 0))
            mb.face([(x - 0.012, 0.01, 0.0), (x + 0.012, 0.01, 0.0), (x + 0.012, 0.01, 1.08), (x, 0.01, 1.12),
                     (x - 0.012, 0.01, 1.08)], METAL, IRON, n=(0, 1, 0))
    return mb, []


def _blob(mb, c, r, subdiv, tint, squash=0.8):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=r)
    for v in bm.verts:
        n = v.co.normalized()
        jitter = 1.0 + 0.12 * math.sin(n.x * 7.1 + n.y * 3.3) * math.cos(n.z * 5.7)
        v.co = Vector((v.co.x * jitter, v.co.y * jitter, v.co.z * squash * jitter)) + Vector(c)
    bm.normal_update()
    for f in bm.faces:
        mb.face([v.co.copy() for v in f.verts], GRASS, tint, f.normal.copy())
    bm.free()


def planter(lod):
    mb = MB()
    if lod == 0:
        P.bbox(mb, -0.6, 0.6, -0.3, 0.3, 0.0, 0.55, WOOD, DGREEN, b=0.03)
        box(mb, -0.56, 0.56, -0.26, 0.26, 0.5, 0.52, CONCRETE, (0.35, 0.26, 0.18))
        _blob(mb, (-0.3, 0, 0.72), 0.3, 1, (0.85, 1.0, 0.8))
        _blob(mb, (0.25, 0.02, 0.7), 0.28, 1, (1.0, 1.0, 0.85))
        _blob(mb, (0.0, -0.05, 0.85), 0.22, 1, (0.9, 1.05, 0.9))
    else:
        box(mb, -0.6, 0.6, -0.3, 0.3, 0.0, 0.55, WOOD, DGREEN, skip=("-z",))
        _blob(mb, (0, 0, 0.75), 0.45, 0, (0.9, 1.0, 0.85), squash=0.6)
    return mb, []


def cafe_set(lod):
    mb = MB()
    s = seg(lod, 12, 6)
    lathe(mb, [(0.25, 0.0), (0.22, 0.03), (0.03, 0.06), (0.025, 0.7), (0.08, 0.72)], s, METAL, IRON, top_cap=False)
    lathe(mb, [(0.36, 0.72), (0.36, 0.75)], s, WOOD, WOODC)
    for x, face in ((-0.62, 1), (0.62, -1)):
        # bistro chair facing the table
        lathe(mb, [(0.2, 0.44), (0.2, 0.47)], seg(lod, 10, 6), WOOD, WOODC, center=(x, 0, 0))
        for k in range(seg(lod, 4, 2)):
            a = math.pi / 4 + k * math.pi / 2
            cyl(mb, (x + math.cos(a) * 0.15, math.sin(a) * 0.15, 0.0), (x + math.cos(a) * 0.12, math.sin(a) * 0.12, 0.44),
                0.012, seg(lod, 4, 3), METAL, IRON)
        xb = x - face * 0.17
        obox(mb, (xb - face * 0.02, 0, 0.72), (0, 1, 0), (face * 0.97, 0, 0.25), (-face * 0.25, 0, 0.97), 0.34, 0.025,
             0.26, WOOD, WOODC)
        for y in (-0.15, 0.15):
            cyl(mb, (xb, y, 0.45), (xb - face * 0.06, y, 0.85), 0.012, seg(lod, 4, 3), METAL, IRON)
    return mb, []


def parasol(lod):
    mb = MB()
    s = 8
    box(mb, -0.25, 0.25, -0.25, 0.25, 0.0, 0.08, CONCRETE, GREY, skip=("-z",))
    cyl(mb, (0, 0, 0.08), (0, 0, 2.55), 0.025, seg(lod, 6, 4), METAL, (0.9, 0.9, 0.88))
    R, ze, zt = 1.35, 2.05, 2.5
    ring = [Vector((math.cos(2 * math.pi * i / s) * R, math.sin(2 * math.pi * i / s) * R, ze)) for i in range(s)]
    mid = [Vector((math.cos(2 * math.pi * (i + 0.5) / s) * R * 0.98, math.sin(2 * math.pi * (i + 0.5) / s) * R * 0.98,
                   ze + 0.02)) for i in range(s)]
    tip = Vector((0, 0, zt))
    for i in range(s):
        a, b = ring[i], ring[(i + 1) % s]
        t = CREAM if i % 2 == 0 else (0.18, 0.4, 0.26)
        n = ((a + b) / 2 - Vector((0, 0, ze - 2))).normalized()
        mb.face([a, b, tip], FABRIC, t, n)
        mb.face([b, a, tip], FABRIC, t, -n)
        if lod == 0:
            v = [a, mid[i], b]
            for j in range(2):
                q = [v[j], v[j + 1], v[j + 1] - Vector((0, 0, 0.14)), v[j] - Vector((0, 0, 0.14))]
                P.quad2(mb, q, FABRIC, t, uv="m", n=((v[j] + v[j + 1]) / 2 - Vector((0, 0, ze))))
    return mb, []


def picnic_bench(lod):
    mb = MB()
    L = 1.8
    ns = seg(lod, 4, 1)
    for k in range(ns):
        w = 0.7 / ns
        box(mb, -L / 2, L / 2, -0.35 + k * w + 0.005, -0.35 + (k + 1) * w - 0.005, 0.72, 0.76, WOOD, WOODC)
    for y in (-0.62, 0.62):
        box(mb, -L / 2, L / 2, y - 0.14, y + 0.14, 0.43, 0.47, WOOD, WOODC)
    for x in (-L / 2 + 0.25, L / 2 - 0.25):
        for sgn in (-1, 1):
            obox(mb, (x, sgn * 0.2, 0.37), (1, 0, 0), (0, 1, sgn * -0.55), (0, sgn * 0.55, 1), 0.05, 0.09, 0.86, WOOD,
                 WOOD_DARK)
        box(mb, x - 0.025, x + 0.025, -0.78, 0.78, 0.38, 0.43, WOOD, WOOD_DARK)
    return mb, []


def market_stall(lod):
    mb = MB()
    L, D = 2.6, 1.6
    for x in (-L / 2, L / 2):
        cyl(mb, (x, 0, 0), (x, 0, 2.05), 0.025, seg(lod, 6, 4), GALV)
        cyl(mb, (x, D, 0), (x, D, 2.4), 0.025, seg(lod, 6, 4), GALV)
    # table + skirt
    box(mb, -L / 2 + 0.05, L / 2 - 0.05, 0.05, 0.95, 0.85, 0.9, WOOD, WOODC)
    box(mb, -L / 2 + 0.05, L / 2 - 0.05, 0.04, 0.06, 0.25, 0.85, FABRIC, (0.2, 0.42, 0.25))
    # striped sloping canopy + front valance
    n = 8
    for i in range(n):
        x0 = -L / 2 - 0.1 + (L + 0.2) * i / n
        x1 = -L / 2 - 0.1 + (L + 0.2) * (i + 1) / n
        t = (0.86, 0.12, 0.1) if i % 2 == 0 else WHITEP
        pts = [(x0, -0.2, 2.05), (x1, -0.2, 2.05), (x1, D + 0.1, 2.42), (x0, D + 0.1, 2.42)]
        P.quad2(mb, pts, FABRIC, t, uv="m", n=(0, -0.2, 1))
        P.quad2(mb, [(x0, -0.2, 1.82), (x1, -0.2, 1.82), (x1, -0.2, 2.05), (x0, -0.2, 2.05)], FABRIC, t, uv="m",
                n=(0, -1, 0))
    # produce crates
    crates = [(-0.9, 0.3), (-0.3, 0.3), (0.3, 0.3), (0.9, 0.3), (-0.6, 0.7), (0.6, 0.7)][:seg(lod, 6, 4)]
    fruit = [(1.0, 0.45, 0.05), (0.85, 0.1, 0.08), (0.95, 0.85, 0.15), (0.35, 0.65, 0.15), (1.0, 0.45, 0.05),
             (0.55, 0.15, 0.35)]
    for k, (x, y) in enumerate(crates):
        box(mb, x - 0.25, x + 0.25, y - 0.17, y + 0.17, 0.9, 1.02, WOOD, WOOD_DARK, skip=("-z",))
        if lod == 0:
            _blob(mb, (x, y, 1.03), 0.2, 0, fruit[k], squash=0.35)
            mb.f[-20:] = [(pts, FABRIC, tint, uv) for pts, _m, tint, uv in mb.f[-20:]]
        else:
            box(mb, x - 0.22, x + 0.22, y - 0.14, y + 0.14, 1.02, 1.05, FABRIC, fruit[k])
    # name board on the canopy front (text in Unity)
    box(mb, -0.7, 0.7, -0.24, -0.21, 2.06, 2.3, SIGN, P.WHITE, uv="u")
    return mb, []


def a_board(lod):
    mb = MB()
    h, w = 0.95, 0.6
    a = 0.17
    for sgn in (-1, 1):
        c = Vector((0, sgn * a * 0.5, h / 2))
        az = Vector((0, -sgn * a, h)).normalized()
        ay = Vector((0, 1, 0)).cross(Vector((1, 0, 0))) if False else Vector((0, az.z, -az.y)) * sgn
        obox(mb, c, (1, 0, 0), ay, az, w, 0.03, math.hypot(h, a), WOOD, BLACKP)
        obox(mb, c + ay * 0.017, (1, 0, 0), ay, az, w - 0.08, 0.004, math.hypot(h, a) - 0.12, SIGN, P.WHITE,
             uv="u", skip=("-y",))
    return mb, []


def bike_rack(lod):
    mb = MB()
    s = seg(lod, 6, 4)
    for x in (-1.0, 0.0, 1.0):
        pts = [(x, -0.38, 0.0), (x, -0.38, 0.68), (x, -0.3, 0.8), (x, 0.3, 0.8), (x, 0.38, 0.68), (x, 0.38, 0.0)]
        if lod == 1:
            pts = [(x, -0.38, 0.0), (x, -0.38, 0.75), (x, 0.38, 0.75), (x, 0.38, 0.0)]
        tube(mb, pts, 0.025, s, GALV, caps=False)
    return mb, []


# ---------------------------------------------------------------- WP5b: banner barrier, signs, wheelie bin
# All on M_Livery_Police swatches (one atlas with the cones, tape and vehicles), galvanised poles excepted.

def barrier_banner(lod):
    """Barrier_Crowd with a red/white sponsor-style stripe panel on both faces (police_ref_1 stadium apron)."""
    mb, ch = barrier(lod)
    n = seg(lod, 6, 4)
    x0, x1, z0, z1 = -1.02, 1.02, 0.34, 0.9
    for i in range(n):
        a = x0 + (x1 - x0) * i / n
        b = x0 + (x1 - x0) * (i + 1) / n
        uv = [LV.sw("red" if i % 2 == 0 else "white")] * 4
        mb.face([(a, -0.026, z0), (b, -0.026, z0), (b, -0.026, z1), (a, -0.026, z1)], LIVERY, n=(0, -1, 0), uv=uv)
        mb.face([(b, 0.026, z0), (a, 0.026, z0), (a, 0.026, z1), (b, 0.026, z1)], LIVERY, n=(0, 1, 0), uv=uv)
    return mb, ch


def _pole(mb, lod, h, x=0.0):
    cyl(mb, (x, 0, 0), (x, 0, h), 0.035, seg(lod, 8, 4), GALV, (0.62, 0.64, 0.66))


def _disc(mb, lod, c, r, t, front, back="grey"):
    """Round sign plate facing -y, centre c, thickness t."""
    c = Vector(c)
    s = seg(lod, 16, 8)
    cyl(mb, c + Vector((0, t / 2, 0)), c - Vector((0, t / 2, 0)), r, s, LIVERY, uv=[LV.sw(back)],
        cap_a=True, cap_uv=lambda p: LV.sw(back))
    # the -y cap carries the face colour
    cyl(mb, c - Vector((0, t / 2, 0)), c - Vector((0, t / 2 + 0.004, 0)), r * 0.98, s, LIVERY, uv=[LV.sw(front)],
        cap_b=True, cap_uv=lambda p: LV.sw(front))


def sign_no_entry(lod):
    mb = MB()
    _pole(mb, lod, 2.45)
    _disc(mb, lod, (0, -0.05, 2.15), 0.32, 0.02, "red")
    # white bar, proud of the face
    box(mb, -0.22, 0.22, -0.071, -0.064, 2.105, 2.195, LIVERY, uv=lambda p: LV.sw("refl_white"), skip=("+y",))
    return mb, []


def sign_warning(lod):
    """Red-bordered triangle with a black '!' (crowd / pedestrians ahead), pole-mounted."""
    mb = MB()
    _pole(mb, lod, 2.45)
    cz, R = 2.05, 0.42
    tri = [(math.cos(math.radians(a)) * R, math.sin(math.radians(a)) * R) for a in (90, 210, 330)]
    inner = [(x * 0.72, z * 0.72 - 0.0) for x, z in tri]

    def face(pts2, y, col, nrm=(0, -1, 0)):
        pts = [(x, y, cz + z) for x, z in pts2]
        if nrm[1] > 0:
            pts = list(reversed(pts))
        mb.face(pts, LIVERY, n=nrm, uv=[LV.sw(col)] * len(pts))
    face(tri, -0.05, "red")
    face(tri, -0.03, "grey", (0, 1, 0))
    for i in range(3):                      # rim
        a, b = tri[i], tri[(i + 1) % 3]
        pts = [(a[0], -0.05, cz + a[1]), (b[0], -0.05, cz + b[1]), (b[0], -0.03, cz + b[1]), (a[0], -0.03, cz + a[1])]
        mb.face(pts, LIVERY, uv=[LV.sw("grey")] * 4)
    face(inner, -0.054, "refl_white")
    box(mb, -0.025, 0.025, -0.058, -0.054, cz - 0.04, cz + 0.16, LIVERY, uv=lambda p: LV.sw("black"), skip=("+y",))
    box(mb, -0.025, 0.025, -0.058, -0.054, cz - 0.13, cz - 0.08, LIVERY, uv=lambda p: LV.sw("black"), skip=("+y",))
    return mb, []


def sign_street_name(lod):
    """Low two-post street name plate: white face, black border, dark band (no lettering)."""
    mb = MB()
    L, z0, z1 = 1.3, 0.55, 0.85
    for x in (-L / 2 + 0.06, L / 2 - 0.06):
        box(mb, x - 0.03, x + 0.03, 0.0, 0.06, 0.0, z1 + 0.04, LIVERY, uv=lambda p: LV.sw("black"), skip=("-z",))
    box(mb, -L / 2, L / 2, -0.02, 0.0, z0, z1, LIVERY, uv=lambda p: LV.sw("black"))
    box(mb, -L / 2 + 0.03, L / 2 - 0.03, -0.024, -0.02, z0 + 0.03, z1 - 0.03, LIVERY, uv=lambda p: LV.sw("refl_white"),
        skip=("+y",))
    box(mb, -L / 2 + 0.12, L / 2 - 0.12, -0.027, -0.024, z0 + 0.12, z0 + 0.19, LIVERY, uv=lambda p: LV.sw("darkgrey"),
        skip=("+y",))
    return mb, []


def sign_police_notice(lod):
    """Free-standing A-frame POLICE incident board: navy POLICE header, hi-vis body with a black band."""
    mb = MB()
    W2, H2, lean = 0.45, 1.1, 0.22
    for sgn in (-1, 1):                     # front (-y) and back (+y) boards
        yb, yt = sgn * lean, sgn * 0.02
        nrm = Vector((0, sgn, lean / H2)).normalized()

        def pts(z0, z1, d=0.0):
            f0, f1 = z0 / H2, z1 / H2
            y0, y1 = yb + (yt - yb) * f0 + sgn * d, yb + (yt - yb) * f1 + sgn * d
            q = [(-W2, y0, z0), (W2, y0, z0), (W2, y1, z1), (-W2, y1, z1)]
            return q if sgn < 0 else list(reversed(q))
        mb.face(pts(0.0, H2), LIVERY, n=nrm, uv=[LV.sw("rubber")] * 4)
        hdr = pts(H2 - 0.24, H2 - 0.04, 0.008)
        u = [LV.ruv("police_navy", 0.12, 0), LV.ruv("police_navy", 0.88, 0), LV.ruv("police_navy", 0.88, 1),
             LV.ruv("police_navy", 0.12, 1)]
        mb.face(hdr, LIVERY, n=nrm, uv=u if sgn < 0 else list(reversed(u)))
        mb.face(pts(0.25, H2 - 0.28, 0.008), LIVERY, n=nrm, uv=[LV.sw("hivis")] * 4)
        mb.face(pts(0.55, 0.65, 0.012), LIVERY, n=nrm, uv=[LV.sw("black")] * 4)
    # inner faces (seen through the open sides)
    for sgn in (-1, 1):
        q = [(-W2, sgn * lean, 0.0), (W2, sgn * lean, 0.0), (W2, sgn * 0.02, H2), (-W2, sgn * 0.02, H2)]
        mb.face(q if sgn > 0 else list(reversed(q)), LIVERY, uv=[LV.sw("rubber")] * 4)
    box(mb, -W2, W2, -0.03, 0.03, H2 - 0.02, H2 + 0.03, LIVERY, uv=lambda p: LV.sw("rubber"))
    return mb, []


def bin_wheelie(lod):
    """240 l wheelie bin (council green body, black lid), handle + wheels at the back."""
    mb = MB()
    body, lid = LV.sw("green"), LV.sw("black")
    hw0, hw1, d0, d1, h = 0.27, 0.30, 0.3, 0.36, 1.0
    # tapered body, front at -y
    bot = [(-hw0, -d0, 0.04), (hw0, -d0, 0.04), (hw0, d0 * 0.8, 0.04), (-hw0, d0 * 0.8, 0.04)]
    top = [(-hw1, -d1, h), (hw1, -d1, h), (hw1, d1 * 0.85, h), (-hw1, d1 * 0.85, h)]
    for i in range(4):
        j = (i + 1) % 4
        mb.face([bot[i], bot[j], top[j], top[i]], LIVERY, uv=[body] * 4)
    mb.face(list(reversed(bot)), LIVERY, uv=[body] * 4)
    # lid with overhang
    box(mb, -hw1 - 0.02, hw1 + 0.02, -d1 - 0.03, d1 * 0.85 + 0.05, h, h + 0.05, LIVERY, uv=lambda p: lid)
    # rear handle bar + wheels
    cyl(mb, (-hw1, d1 * 0.85 + 0.06, h - 0.02), (hw1, d1 * 0.85 + 0.06, h - 0.02), 0.02, seg(lod, 6, 4), LIVERY,
        uv=[lid], cap_a=True)
    for x in (-hw0 + 0.03, hw0 - 0.03):
        sx = 1 if x > 0 else -1
        cyl(mb, (x, d0 * 0.8 + 0.02, 0.1), (x + sx * 0.06, d0 * 0.8 + 0.02, 0.1), 0.1, seg(lod, 10, 6), LIVERY,
            uv=[LV.sw("rubber")], cap_a=lod == 0)
    if lod == 0:
        box(mb, -0.08, 0.08, -d1 - 0.004, -d1 + 0.002, 0.7, 0.8, LIVERY, uv=lambda p: LV.sw("refl_white"), skip=("+y",))
    return mb, []


PROPS = [
    ("Barrier_Crowd", lambda lod: barrier(lod), "crowd"),
    ("Barrier_Crowd_Banner", barrier_banner, "crowd"),
    ("Sign_NoEntry", sign_no_entry, "prop"),
    ("Sign_Warning", sign_warning, "prop"),
    ("Sign_StreetName", sign_street_name, "prop"),
    ("Sign_Police_Notice", sign_police_notice, "prop"),
    ("Bin_Wheelie", bin_wheelie, "prop"),
    ("Barrier_Crowd_Police", lambda lod: barrier(lod, True), "crowd"),
    ("Cone", cone, "prop"),
    ("Cordon_Post", cordon_post, "prop"),
    ("Cordon_Tape", cordon_tape, "prop"),
    ("Fence_Heras", heras, "crowd"),
    ("Turnstile", turnstile, "big"),
    ("Police_Tent", police_tent, "big"),
    ("Lamp_Victorian", lamp_victorian, "prop"),
    ("Lamp_Modern", lamp_modern, "prop"),
    ("Bin", bin_, "prop"),
    ("Bench", bench, "prop"),
    ("Bollard", bollard, "prop"),
    ("Bollard_Steel", bollard_steel, "prop"),
    ("Bus_Stop", bus_stop, "big"),
    ("Phone_Box", phone_box, "prop"),
    ("Post_Box", post_box, "prop"),
    ("Traffic_Light", traffic_light, "prop"),
    ("Belisha_Beacon", belisha, "prop"),
    ("Railings", railings, "prop"),
    ("Planter", planter, "prop"),
    ("Cafe_TableSet", cafe_set, "prop"),
    ("Cafe_Parasol", parasol, "prop"),
    ("Picnic_Bench", picnic_bench, "prop"),
    ("Market_Stall", market_stall, "big"),
    ("A_Board", a_board, "prop"),
    ("Bike_Rack", bike_rack, "prop"),
]

BUDGET = {"prop": (600, 200), "crowd": (300, 100), "big": (1200, 400)}


def build(name, fn, kind, outdir, log):
    P.clear_scene()
    rot = P.PROP_ROT
    root = P.make_empty(name, rot)
    tris = []
    children = []
    for lod in (0, 1):
        mb, ch = fn(lod)
        o = P.make_object(mb, "%s_LOD%d" % (name, lod), rot, rays=12, ao_dist=0.6)
        P.parent_keep(o, root)
        tris.append(P.tri_count(o))
        if lod == 0:
            children = ch
    shared = 0
    names = []
    for nm, mb, piv in children:
        o = P.make_object(mb, nm, rot, origin=piv, ao=nm.startswith("Turnstile"), rays=8, ao_dist=0.6)
        P.parent_keep(o, root)
        shared += P.tri_count(o)
        names.append(nm)
    path = "%s/%s.fbx" % (outdir, name)
    P.export_fbx(root, path)
    b0, b1 = BUDGET[kind]
    t0, t1 = tris[0] + shared, tris[1] + shared
    flag = "" if t0 <= b0 and t1 <= b1 else "  OVER BUDGET (%d/%d)" % (b0, b1)
    line = "%s\tLOD0 %d\tLOD1 %d\t(children %d: %s)%s" % (name, t0, t1, shared, ", ".join(names) or "-", flag)
    print("EXPORTED", line, flush=True)
    P.log_line(log, line)
