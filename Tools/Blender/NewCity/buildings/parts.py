"""Architectural parts for the Harbourne building kit: walls with openings, sash windows,
panelled doors, bays, hipped/gabled roofs, chimneys, gutters, shopfronts, awnings,
garden walls with railings, quoins, lamps and signs. Every part takes the mesh
builder (mb.lod decides the detail level: 0 full, 1 game-view, 2 far)."""
import math

from mathutils import Vector

from kitlib import (BRICK, FABRIC, FLAT, Frame, GALV, GLASS, LIGHT, METAL, PAVEMENT, SIGN, SLATE,
                    STONE, WHITE, WOOD, ZUP, bevel_fbox, bevel_wbox, clip_poly, cyl, fbox, fquad,
                    mix, offset_poly, poly_edges, prism_along, scale_col, v2, wbox)

# ---------------------------------------------------------------- palette (sRGB tints)
FRAME_WHITE = (0.95, 0.94, 0.9)
FRAME_CREAM = (0.92, 0.88, 0.76)
STONE_T = (1.0, 0.97, 0.92)
STONE_PAINT = (1.0, 1.0, 0.98)
TERRACOTTA = (0.78, 0.42, 0.28)
RIDGE_RED = (0.66, 0.36, 0.27)
RIDGE_GREY = (0.62, 0.64, 0.68)
DARK = (0.16, 0.16, 0.17)
GUTTER_IN = (0.25, 0.25, 0.25)
DOOR_COLS = [(0.42, 0.07, 0.08), (0.08, 0.13, 0.28), (0.09, 0.26, 0.17), (0.07, 0.07, 0.07),
             (0.62, 0.47, 0.1), (0.22, 0.38, 0.47), (0.45, 0.16, 0.28), (0.85, 0.84, 0.8)]
RENDER_COLS = [(0.93, 0.87, 0.72), (0.66, 0.77, 0.84), (0.7, 0.77, 0.63), (0.92, 0.77, 0.74),
               (0.95, 0.94, 0.9), (0.94, 0.85, 0.58)]
BRICK_TINTS = [(1.0, 1.0, 1.0), (0.94, 0.9, 0.88), (1.0, 0.95, 0.9), (0.9, 0.86, 0.84),
               (0.97, 0.92, 0.95)]
SHOP_COLS = [(0.08, 0.24, 0.16), (0.08, 0.12, 0.27), (0.36, 0.06, 0.08), (0.08, 0.08, 0.08),
             (0.55, 0.42, 0.12), (0.16, 0.33, 0.38), (0.88, 0.86, 0.8)]
AWNING_STRIPES = [((0.78, 0.1, 0.1), (0.96, 0.94, 0.9)), ((0.1, 0.4, 0.2), (0.96, 0.94, 0.9)),
                  ((0.1, 0.2, 0.5), (0.96, 0.94, 0.9)), ((0.75, 0.55, 0.1), (0.3, 0.12, 0.08))]

# ---- WP4e palettes (police_ref_1: warm red and brown brick, cream render, dark grey and
# blue-grey slate, a few weathered brown roofs, white joinery, colourful shop signs)
BRICK_RED_TINTS = [(1.0, 0.96, 0.93), (1.0, 0.9, 0.82), (0.9, 0.78, 0.74), (0.96, 0.86, 0.84),
                   (0.84, 0.74, 0.72)]
BRICK_BROWN_TINTS = [(1.0, 1.0, 1.0), (1.0, 0.92, 0.86), (0.9, 0.86, 0.84), (1.0, 0.96, 0.84)]
ROOF_TINTS = [(0.74, 0.76, 0.8), (0.62, 0.66, 0.74), (0.56, 0.57, 0.6), (0.82, 0.8, 0.8),
              (0.78, 0.64, 0.56), (0.66, 0.68, 0.72)]
RENDER_COLS_E = RENDER_COLS + [(0.96, 0.91, 0.8), (0.86, 0.81, 0.72), (0.78, 0.84, 0.87), (0.97, 0.95, 0.88)]
FRAME_DARK = (0.12, 0.2, 0.16)
POT_TINTS = [TERRACOTTA, (0.84, 0.66, 0.48), (0.36, 0.34, 0.33), (0.72, 0.36, 0.24)]
SHOP_COLS_E = SHOP_COLS + [(0.6, 0.08, 0.06), (0.86, 0.66, 0.12), (0.08, 0.36, 0.34), (0.3, 0.12, 0.3)]
AWNING_STRIPES_E = AWNING_STRIPES + [((0.92, 0.72, 0.12), (0.96, 0.94, 0.9)), ((0.14, 0.32, 0.18), (0.14, 0.32, 0.18)),
                                     ((0.6, 0.08, 0.08), (0.6, 0.08, 0.08)), ((0.12, 0.42, 0.52), (0.96, 0.94, 0.9))]
SIGN_COLS = [(0.08, 0.08, 0.08), (0.06, 0.14, 0.32), (0.5, 0.06, 0.06), (0.06, 0.24, 0.12), (0.92, 0.88, 0.76),
             (0.85, 0.62, 0.1)]


# ---------------------------------------------------------------- walls

def _uniq(vals, lo, hi):
    vals = sorted(v for v in vals if lo - 1e-6 <= v <= hi + 1e-6)
    out = []
    for v in vals:
        if not out or v - out[-1] > 1e-4:
            out.append(v)
    return out


def wall_grid(mb, fr, u0, u1, z0, z1, holes, mat, tint=WHITE, extra_z=(), extra_u=(), d=0.0):
    """Planar wall with rectangular holes [(u0,z0,u1,z1)], conforming quad grid."""
    us = {u0, u1, *extra_u}
    zs = {z0, z1, *extra_z}
    hh = []
    for (a, b, c, e) in holes:
        a, c = max(a, u0), min(c, u1)
        b, e = max(b, z0), min(e, z1)
        if c - a > 1e-4 and e - b > 1e-4:
            hh.append((a, b, c, e))
            us |= {a, c}
            zs |= {b, e}
    us = _uniq(us, u0, u1)
    zs = _uniq(zs, z0, z1)
    grid = {}

    def gv(i, j):
        k = (i, j)
        if k not in grid:
            grid[k] = mb.vert(fr.p(us[i], zs[j], d))
        return grid[k]

    merge = mb.lod > 0
    for j in range(len(zs) - 1):
        zc = (zs[j] + zs[j + 1]) * 0.5
        run = None
        for i in range(len(us)):
            solid = False
            if i < len(us) - 1:
                uc = (us[i] + us[i + 1]) * 0.5
                solid = not any(a < uc < c and b < zc < e for a, b, c, e in hh)
            if solid and not merge:
                mb.face_idx([gv(i, j), gv(i + 1, j), gv(i + 1, j + 1), gv(i, j + 1)], mat, tint)
            elif solid and run is None:
                run = i
            elif not solid and run is not None:
                # LOD1/2: one quad per horizontal run (T-junctions are acceptable at distance)
                mb.face_idx([gv(run, j), gv(i, j), gv(i, j + 1), gv(run, j + 1)], mat, tint)
                run = None


def reveals(mb, fr, u0, z0, u1, z1, depth, mat, tint=WHITE, sides="lrt", bottom_mat=None,
            bottom_tint=None):
    P = fr.p
    if "l" in sides:
        mb.face([P(u0, z0, 0), P(u0, z0, -depth), P(u0, z1, -depth), P(u0, z1, 0)], mat, tint, fr.U)
    if "r" in sides:
        mb.face([P(u1, z0, 0), P(u1, z0, -depth), P(u1, z1, -depth), P(u1, z1, 0)], mat, tint, -fr.U)
    if "t" in sides:
        mb.face([P(u0, z1, 0), P(u1, z1, 0), P(u1, z1, -depth), P(u0, z1, -depth)], mat, tint, -ZUP)
    if "b" in sides:
        mb.face([P(u0, z0, 0), P(u1, z0, 0), P(u1, z0, -depth), P(u0, z0, -depth)],
                bottom_mat or mat, bottom_tint or tint, ZUP)


def fband(mb, fr, u0, u1, z0, z1, proud, mat, tint=WHITE, ends=False, bevel=False):
    """Horizontal band (string course, plinth) proud of the wall."""
    if mb.lod == 2:
        return
    if bevel and mb.lod == 0:
        bevel_fbox(mb, fr, u0, u1, z0, z1, 0.0, proud, mat, tint, b=min(0.012, proud * 0.4))
        return
    skip = ["back"] if ends else ["back", "left", "right"]
    if mb.lod == 1:
        skip.append("bottom")
    fbox(mb, fr, u0, u1, z0, z1, 0.0, proud, mat, tint, skip=tuple(skip))


def dentils(mb, fr, u0, u1, z_top, mat, tint=WHITE, step=0.26, w=0.1, h=0.12, proud=0.07):
    """Brick/stone dentil course under the eaves (LOD0 only)."""
    if mb.lod != 0:
        return
    n = max(1, int((u1 - u0) / step))
    s = (u1 - u0) / n
    for k in range(n):
        uc = u0 + s * (k + 0.5)
        fbox(mb, fr, uc - w / 2, uc + w / 2, z_top - h, z_top, 0.0, proud, mat, tint,
             skip=("back", "top"))


def corner_chamfer(mb, frA, uA, frB, uB, z0, z1, mat, tint=WHITE):
    """Small vertical bevel strip between two walls meeting at a convex corner."""
    if mb.lod != 0:
        return
    pa0 = frA.p(uA, z0)
    pb0 = frB.p(uB, z0)
    n = (frA.N + frB.N).normalized()
    mb.face([pa0, pb0, frB.p(uB, z1), frA.p(uA, z1)], mat, tint, n)


def quoins(mb, frA, LA, frB, z0, z1, mat=STONE, tint=STONE_T, course=0.3, long=0.44, short=0.24,
           proud=0.025):
    """Alternating quoin blocks at the convex corner where wall A (ending at u=LA) meets
    wall B (starting at u=0)."""
    if mb.lod == 2:
        return
    if mb.lod == 1:
        fbox(mb, frA, LA - 0.32, LA + proud, z0, z1, 0.0, proud, mat, tint, skip=("back", "top", "bottom", "right"))
        fbox(mb, frB, 0.0, 0.32, z0, z1, 0.0, proud, mat, tint, skip=("back", "top", "bottom", "left"))
        return
    n = max(1, int(round((z1 - z0) / course)))
    h = (z1 - z0) / n
    for k in range(n):
        za = z0 + k * h + 0.01
        zb = z0 + (k + 1) * h - 0.01
        la, lb = (long, short) if k % 2 == 0 else (short, long)
        fbox(mb, frA, LA - la, LA + proud, za, zb, 0.0, proud, mat, tint, skip=("back",))
        fbox(mb, frB, 0.0, lb, za, zb, 0.0, proud, mat, tint, skip=("back", "left"))


# ---------------------------------------------------------------- windows

def sash_window(mb, fr, u0, u1, z0, z1, *, wall_mat, wall_tint=WHITE, frame_tint=FRAME_WHITE,
                stone_tint=STONE_T, recess=0.14, lights=1, bars="2over2", sill=True,
                lintel="stone", reveal=True, simple=False, sill_mat=STONE, lintel_mat=STONE,
                surround=None, surround_tint=None):
    lod = mb.lod
    hq = getattr(mb, "hq", False)
    if hq:
        # WP4e: deeper reveals (spec 0.12-0.2 m), chunkier frames and sills, top reveal at LOD1
        recess = 0.18 if recess >= 0.12 else 0.12
    if surround == "architrave":
        architrave(mb, fr, u0, u1, z0, z1, wall_mat, surround_tint or stone_tint, sill_mat)
        lintel = None
    if lod == 2:
        fquad(mb, fr, u0, u1, z0, z1, 0.012, GLASS, WHITE, uv="u")
        if sill:
            fquad(mb, fr, u0 - 0.06, u1 + 0.06, z0 - 0.08, z0, 0.03, sill_mat, stone_tint)
        return
    if reveal:
        top = "t" if (lod == 0 or hq) else ""
        reveals(mb, fr, u0, z0, u1, z1, recess, wall_mat, wall_tint,
                sides=("lr" + top + ("" if sill else "b")), bottom_mat=sill_mat, bottom_tint=stone_tint)
    ff = -recess
    fw = 0.09 if hq else 0.075
    if lod == 0 and not simple:
        fbox(mb, fr, u0, u0 + fw, z0, z1, ff - 0.06, ff, WOOD, frame_tint, skip=("back", "left", "top", "bottom"))
        fbox(mb, fr, u1 - fw, u1, z0, z1, ff - 0.06, ff, WOOD, frame_tint, skip=("back", "right", "top", "bottom"))
        fbox(mb, fr, u0 + fw, u1 - fw, z1 - fw, z1, ff - 0.06, ff, WOOD, frame_tint, skip=("back", "left", "right", "top"))
        fbox(mb, fr, u0 + fw, u1 - fw, z0, z0 + 0.06, ff - 0.06, ff, WOOD, frame_tint, skip=("back", "left", "right", "bottom"))
    else:
        fquad(mb, fr, u0, u0 + fw, z0, z1, ff, WOOD, frame_tint)
        fquad(mb, fr, u1 - fw, u1, z0, z1, ff, WOOD, frame_tint)
        fquad(mb, fr, u0 + fw, u1 - fw, z1 - fw, z1, ff, WOOD, frame_tint)
        fquad(mb, fr, u0 + fw, u1 - fw, z0, z0 + 0.06, ff, WOOD, frame_tint)
    a0, a1 = u0 + fw, u1 - fw
    zi0, zi1 = z0 + 0.06, z1 - fw
    mw = 0.09
    uw = (a1 - a0 - (lights - 1) * mw) / lights
    for k in range(lights):
        ua = a0 + k * (uw + mw)
        ub = ua + uw
        if k > 0:
            if lod == 0 and not simple:
                fbox(mb, fr, ua - mw, ua, zi0, zi1, ff - 0.07, ff, WOOD, frame_tint, skip=("back", "top", "bottom"))
            else:
                fquad(mb, fr, ua - mw, ua, zi0, zi1, ff, WOOD, frame_tint)
        _sash_pair(mb, fr, ua, ub, zi0, zi1, ff, frame_tint, bars, simple)
    if sill:
        se, sp, sh = (0.1, 0.09, 0.12) if hq else (0.07, 0.06, 0.1)
        if lod == 0:
            chamfer_sill(mb, fr, u0 - se, u1 + se, z0, sh, -recess, sp, sill_mat, stone_tint)
        else:
            fbox(mb, fr, u0 - se, u1 + se, z0 - sh, z0, -recess, sp, sill_mat, stone_tint,
                 skip=("back", "bottom", "left", "right"))
    _lintel(mb, fr, u0, u1, z1, lintel, wall_mat, wall_tint, stone_tint, lintel_mat)


def architrave(mb, fr, u0, u1, z0, z1, wall_mat, tint, mat=STONE, w=0.13, proud=0.035):
    """WP4e: painted stucco / stone surround framing a window opening (jambs + a deeper
    head with a small cornice), the white window surrounds of police_ref_1. LOD1 keeps the
    front and outer faces only (12-16 tris); LOD2 a single head band quad."""
    lod = mb.lod
    if lod == 2:
        fquad(mb, fr, u0 - w, u1 + w, z1, z1 + 0.2, 0.02, mat, tint)
        return
    hz = 0.24
    if lod == 0:
        fbox(mb, fr, u0 - w, u0, z0 - 0.02, z1, 0.0, proud, mat, tint, skip=("back", "bottom", "top"))
        fbox(mb, fr, u1, u1 + w, z0 - 0.02, z1, 0.0, proud, mat, tint, skip=("back", "bottom", "top"))
        fbox(mb, fr, u0 - w, u1 + w, z1, z1 + hz, 0.0, proud, mat, tint, skip=("back",))
        fbox(mb, fr, u0 - w - 0.05, u1 + w + 0.05, z1 + hz, z1 + hz + 0.07, 0.0, proud + 0.05, mat, tint,
             skip=("back",))
        return
    fbox(mb, fr, u0 - w, u0, z0 - 0.02, z1, 0.0, proud, mat, tint, skip=("back", "bottom", "top", "right"))
    fbox(mb, fr, u1, u1 + w, z0 - 0.02, z1, 0.0, proud, mat, tint, skip=("back", "bottom", "top", "left"))
    fbox(mb, fr, u0 - w - 0.04, u1 + w + 0.04, z1, z1 + hz + 0.06, 0.0, proud + 0.03, mat, tint,
         skip=("back", "bottom"))


def _sash_pair(mb, fr, ua, ub, zi0, zi1, ff, tint, bars, simple):
    lod = mb.lod
    zm = (zi0 + zi1) * 0.5
    if lod == 1 or simple:
        fquad(mb, fr, ua, ub, zi0, zi1, ff - 0.035, GLASS, WHITE, uv="u")
        if bars != "fixed":
            fquad(mb, fr, ua, ub, zm - 0.03, zm + 0.03, ff - 0.012, WOOD, tint)
        if bars in ("2over2", "6over6") and lod == 1 and not simple:
            um = (ua + ub) * 0.5
            fquad(mb, fr, um - 0.02, um + 0.02, zi0, zi1, ff - 0.02, WOOD, tint)
        return
    sw = 0.048
    if bars == "fixed":
        _sash(mb, fr, ua, ub, zi0, zi1, ff - 0.012, tint, 0.0, "1", sw)
        return
    _sash(mb, fr, ua, ub, zm - 0.02, zi1, ff - 0.012, tint, 0.045, bars, sw, upper=True)
    _sash(mb, fr, ua, ub, zi0, zm + 0.02, ff - 0.052, tint, 0.045, bars, sw, upper=False)


def _sash(mb, fr, ua, ub, za, zb, front, tint, meet, bars, sw, upper=True):
    dep = 0.04
    d0, d1 = front - dep, front
    top_h = meet if not upper else sw
    bot_h = meet if upper else 0.075
    if meet == 0.0:
        top_h = sw
        bot_h = sw
    fbox(mb, fr, ua, ua + sw, za, zb, d0, d1, WOOD, tint, skip=("back", "left", "top", "bottom"))
    fbox(mb, fr, ub - sw, ub, za, zb, d0, d1, WOOD, tint, skip=("back", "right", "top", "bottom"))
    fbox(mb, fr, ua + sw, ub - sw, zb - top_h, zb, d0, d1, WOOD, tint, skip=("back", "left", "right", "top"))
    fbox(mb, fr, ua + sw, ub - sw, za, za + bot_h, d0, d1, WOOD, tint, skip=("back", "left", "right", "bottom"))
    ga, gb = ua + sw, ub - sw
    gz0, gz1 = za + bot_h, zb - top_h
    fquad(mb, fr, ga, gb, gz0, gz1, front - 0.022, GLASS, WHITE, uv="u")
    bw = 0.022
    if bars in ("2over2", "6over6"):
        cols = 1 if bars == "2over2" else 2
        for c in range(cols):
            um = ga + (gb - ga) * (c + 1) / (cols + 1)
            fbox(mb, fr, um - bw / 2, um + bw / 2, gz0, gz1, front - 0.022, front - 0.004, WOOD, tint,
                 skip=("back", "top", "bottom"))
        if bars == "6over6":
            zmid = (gz0 + gz1) * 0.5
            fbox(mb, fr, ga, gb, zmid - bw / 2, zmid + bw / 2, front - 0.022, front - 0.005, WOOD, tint,
                 skip=("back", "left", "right"))


def _lintel(mb, fr, u0, u1, z1, kind, wall_mat, wall_tint, stone_tint, lintel_mat=STONE):
    lod = mb.lod
    if kind is None:
        return
    if kind == "soldier":
        fbox(mb, fr, u0 - 0.04, u1 + 0.04, z1, z1 + 0.23, 0.0, 0.012, wall_mat,
             scale_col(wall_tint, 0.8), skip=("back", "bottom") if lod else ("back",))
        return
    ext = 0.11
    h = 0.22
    fbox(mb, fr, u0 - ext, u1 + ext, z1, z1 + h, 0.0, 0.03, lintel_mat, stone_tint,
         skip=("back",) if lod == 0 else ("back", "bottom", "left", "right"))
    if kind == "keystone":
        uc = (u0 + u1) * 0.5
        fbox(mb, fr, uc - 0.085, uc + 0.085, z1 - 0.04, z1 + h + 0.08, 0.0, 0.055, lintel_mat, stone_tint,
             skip=("back",) if lod == 0 else ("back", "bottom", "left", "right"))


def chamfer_sill(mb, fr, u0, u1, z_top, h, d_back, d_front, mat, tint, ch=0.015, slope=0.018):
    """Stone sill / step: weathered (sloping) top and a chamfered front edge, shared vertices
    and smooth flags so the weighted normals give a soft highlight (14 tris)."""
    prof = [(d_back, z_top), (d_front - ch, z_top - slope), (d_front, z_top - slope - ch),
            (d_front, z_top - h), (d_back, z_top - h)]
    ia = [mb.vert(fr.p(u0, z, d)) for d, z in prof]
    ib = [mb.vert(fr.p(u1, z, d)) for d, z in prof]
    outs = [ZUP, ZUP + fr.N, fr.N, -ZUP]
    for k in range(4):
        idx = [ia[k], ib[k], ib[k + 1], ia[k + 1]]
        if newell_idx(mb, idx).dot(outs[k]) < 0:
            idx.reverse()
        mb.face_idx(idx, mat, tint, k != 3)
    for ring, n in ((ia, -fr.U), (ib, fr.U)):
        idx = list(ring)
        if newell_idx(mb, idx).dot(n) < 0:
            idx.reverse()
        mb.face_idx(idx, mat, tint, False)


def newell_idx(mb, idx):
    from kitlib import newell
    return newell([mb.v[i] for i in idx])


# ---------------------------------------------------------------- doors

def panel_door(mb, fr, u0, u1, z1, *, wall_mat, wall_tint=WHITE, door_tint=DOOR_COLS[0],
               frame_tint=FRAME_WHITE, stone_tint=STONE_T, recess=0.24, fan_h=0.42,
               surround=None, glazed=False, step_h=0.16, step_out=0.26, lintel="stone"):
    """Victorian four-panel door in a recessed opening with a fanlight and a stone step."""
    lod = mb.lod
    fw = 0.08
    z_leaf = z1 - fw - fan_h - 0.07
    if lod == 2:
        fquad(mb, fr, u0, u1, step_h, z_leaf, 0.012, WOOD, door_tint)
        fquad(mb, fr, u0, u1, z_leaf, z1, 0.012, GLASS, WHITE, uv="u")
        return
    reveals(mb, fr, u0, 0.0, u1, z1, recess, wall_mat, wall_tint, sides="lrt" if lod == 0 else "lr")
    ff = -recess
    # frame
    if lod == 0:
        fbox(mb, fr, u0, u0 + fw, step_h, z1, ff - 0.06, ff, WOOD, frame_tint, skip=("back", "left", "top", "bottom"))
        fbox(mb, fr, u1 - fw, u1, step_h, z1, ff - 0.06, ff, WOOD, frame_tint, skip=("back", "right", "top", "bottom"))
        fbox(mb, fr, u0 + fw, u1 - fw, z1 - fw, z1, ff - 0.06, ff, WOOD, frame_tint, skip=("back", "left", "right", "top"))
        fbox(mb, fr, u0 + fw, u1 - fw, z_leaf, z_leaf + 0.07, ff - 0.06, ff + 0.01, WOOD, frame_tint,
             skip=("back", "left", "right"))
    else:
        fquad(mb, fr, u0, u0 + fw, step_h, z1, ff, WOOD, frame_tint)
        fquad(mb, fr, u1 - fw, u1, step_h, z1, ff, WOOD, frame_tint)
        fquad(mb, fr, u0 + fw, u1 - fw, z1 - fw, z1, ff, WOOD, frame_tint)
        fquad(mb, fr, u0 + fw, u1 - fw, z_leaf, z_leaf + 0.07, ff, WOOD, frame_tint)
    # fanlight
    fquad(mb, fr, u0 + fw, u1 - fw, z_leaf + 0.07, z1 - fw, ff - 0.03, GLASS, WHITE, uv="u")
    if lod == 0:
        for k in (1, 2):
            um = u0 + fw + (u1 - u0 - 2 * fw) * k / 3
            fbox(mb, fr, um - 0.012, um + 0.012, z_leaf + 0.07, z1 - fw, ff - 0.03, ff - 0.01, WOOD, frame_tint,
                 skip=("back", "top", "bottom"))
    # leaf
    la, lb = u0 + fw, u1 - fw
    lf = ff - 0.035
    fquad(mb, fr, la, lb, step_h, z_leaf, lf, WOOD, door_tint)
    if lod == 0:
        st = 0.11
        mu = 0.09
        lock0 = step_h + 0.88
        lock1 = lock0 + 0.2
        cw = (lb - la - 2 * st - mu) / 2
        for c in range(2):
            pa = la + st + c * (cw + mu)
            pb = pa + cw
            fbox(mb, fr, pa, pb, step_h + 0.2, lock0, lf, lf + 0.014, WOOD, door_tint, skip=("back",))
            if glazed:
                fquad(mb, fr, pa, pb, lock1, z_leaf - 0.11, lf - 0.01, GLASS, WHITE, uv="u")
            else:
                fbox(mb, fr, pa, pb, lock1, z_leaf - 0.11, lf, lf + 0.014, WOOD, door_tint, skip=("back",))
        um = (la + lb) * 0.5
        fbox(mb, fr, um - 0.13, um + 0.13, lock0 + 0.07, lock0 + 0.13, lf, lf + 0.012, METAL, WHITE, skip=("back",))
        fbox(mb, fr, lb - 0.11, lb - 0.07, step_h + 0.98, step_h + 1.02, lf, lf + 0.04, METAL, WHITE, skip=("back",))
    elif glazed:
        fquad(mb, fr, la + 0.1, lb - 0.1, step_h + 1.1, z_leaf - 0.11, lf + 0.002, GLASS, WHITE, uv="u")
    # step
    if step_h > 0:
        if lod == 0:
            chamfer_sill(mb, fr, u0 - 0.05, u1 + 0.05, step_h, step_h, ff, step_out, STONE, stone_tint, slope=0.008)
        else:
            fbox(mb, fr, u0 - 0.05, u1 + 0.05, 0.0, step_h, ff, step_out, STONE, stone_tint, skip=("back", "bottom"))
    # surround
    if surround == "hood":
        if lod == 0:
            fbox(mb, fr, u0 - 0.3, u1 + 0.3, z1 + 0.1, z1 + 0.28, 0.0, 0.34, STONE, stone_tint, skip=("back",))
            for ub in (u0 - 0.26, u1 + 0.12):
                fbox(mb, fr, ub, ub + 0.14, z1 - 0.38, z1 + 0.1, 0.0, 0.26, STONE, stone_tint, skip=("back", "top"))
        else:
            fbox(mb, fr, u0 - 0.3, u1 + 0.3, z1 + 0.1, z1 + 0.28, 0.0, 0.34, STONE, stone_tint, skip=("back",))
    elif surround == "pilaster":
        for (pa, pb) in ((u0 - 0.24, u0 - 0.04), (u1 + 0.04, u1 + 0.24)):
            fbox(mb, fr, pa, pb, 0.0, z1 + 0.06, 0.0, 0.06, STONE, stone_tint, skip=("back", "top", "bottom"))
        fbox(mb, fr, u0 - 0.32, u1 + 0.32, z1 + 0.06, z1 + 0.34, 0.0, 0.1, STONE, stone_tint, skip=("back",))
    elif lintel:
        _lintel(mb, fr, u0, u1, z1, lintel, wall_mat, wall_tint, stone_tint)


# ---------------------------------------------------------------- bay window

def bay_window(mb, fr, uc, wf, proj, z_win_top, *, wall_mat, wall_tint=WHITE, frame_tint=FRAME_WHITE,
               stone_tint=STONE_T, sill_z=0.78, pitch=32.0, roof_tint=WHITE, lights_front=2,
               lintel_band=True):
    """Canted ground-floor bay window with stone bands and a small slate roof."""
    lod = mb.lod
    A = fr.p(uc - wf / 2 - proj, 0, 0)
    B = fr.p(uc - wf / 2, 0, proj)
    C = fr.p(uc + wf / 2, 0, proj)
    D = fr.p(uc + wf / 2 + proj, 0, 0)
    z_band = z_win_top + (0.26 if lintel_band else 0.08)
    poly = [(A.x, A.y), (B.x, B.y), (C.x, C.y), (D.x, D.y)]
    sides = [(A, B), (B, C), (C, D)]
    for si, (pa, pb) in enumerate(sides):
        sf, L = Frame.edge((pa.x, pa.y), (pb.x, pb.y))
        m = 0.1 if si != 1 else 0.12
        if lod == 2:
            fquad(mb, sf, 0, L, 0, z_band, 0.0, wall_mat, wall_tint)
            fquad(mb, sf, m, L - m, sill_z, z_win_top, 0.012, GLASS, WHITE, uv="u")
            continue
        wall_grid(mb, sf, 0, L, 0, z_band, [(m, sill_z, L - m, z_win_top)], wall_mat, wall_tint)
        sash_window(mb, sf, m, L - m, sill_z, z_win_top, wall_mat=wall_mat, wall_tint=wall_tint,
                    frame_tint=frame_tint, stone_tint=stone_tint, recess=0.11 if getattr(mb, "hq", False) else 0.09,
                    lights=(lights_front if si == 1 else 1), sill=False, lintel=None)
    if lod != 2:
        # stone sill band + lintel band around the bay (mitred through ring bands)
        ring_band(mb, poly, sill_z - 0.1, sill_z, 0.05, [True, True, True, False], STONE, stone_tint)
        if lintel_band:
            ring_band(mb, poly, z_win_top, z_band, 0.04, [True, True, True, False], STONE, stone_tint)
    hip_roof(mb, poly, roof_z(z_band, 0.12, 0.12, pitch), pitch, offsets=[0.12, 0.12, 0.12, 0.0],
             sloped=[True, True, True, False], tint=roof_tint, fascia_h=0.12, gutter=(lod == 0),
             ridge=(lod == 0), soffit=(lod != 2), fascia_tint=frame_tint)


def roof_z(z_wall, overhang, fascia_h, pitch_deg):
    """Eaves height for hip_roof() so the soffit sits exactly on the wall top."""
    return z_wall + overhang * math.tan(math.radians(pitch_deg)) + fascia_h


# ---------------------------------------------------------------- bands around footprints

def ring_band(mb, poly, z0, z1, proj, mask, mat, tint=WHITE, top=True, bottom=True, inner=0.0,
              back=False):
    """Band around a footprint polygon (CCW). mask[i] marks the edges that get it.
    proj = outward projection, inner = inward extent (for copings, negative offsets)."""
    lod = mb.lod
    if lod == 2:
        return
    n = len(poly)
    E = poly_edges(poly)
    outer = offset_poly(poly, [proj if mask[i] else 0.0 for i in range(n)])
    inn = offset_poly(poly, [-inner if mask[i] else 0.0 for i in range(n)]) if inner else [v2(p) for p in poly]
    for i in range(n):
        if not mask[i]:
            continue
        j = (i + 1) % n
        oa, ob = outer[i], outer[j]
        ia, ib = inn[i], inn[j]
        N3 = Vector((E[i][3].x, E[i][3].y, 0.0))
        mb.face([Vector((oa.x, oa.y, z0)), Vector((ob.x, ob.y, z0)), Vector((ob.x, ob.y, z1)),
                 Vector((oa.x, oa.y, z1))], mat, tint, N3)
        if top:
            mb.face([Vector((ia.x, ia.y, z1)), Vector((ib.x, ib.y, z1)), Vector((ob.x, ob.y, z1)),
                     Vector((oa.x, oa.y, z1))], mat, tint, ZUP)
        if bottom and lod == 0:
            mb.face([Vector((ia.x, ia.y, z0)), Vector((ib.x, ib.y, z0)), Vector((ob.x, ob.y, z0)),
                     Vector((oa.x, oa.y, z0))], mat, tint, -ZUP)
        if back:
            mb.face([Vector((ia.x, ia.y, z0)), Vector((ib.x, ib.y, z0)), Vector((ib.x, ib.y, z1)),
                     Vector((ia.x, ia.y, z1))], mat, tint, -N3)
        # close ends where the neighbouring edge has no band
        for (k, pv, other) in ((i, i, (i - 1) % n), (i, j, j)):
            if not mask[other]:
                po = outer[pv]
                pi_ = inn[pv]
                endn = -Vector((E[i][2].x, E[i][2].y, 0)) if pv == i else Vector((E[i][2].x, E[i][2].y, 0))
                mb.face([Vector((pi_.x, pi_.y, z0)), Vector((po.x, po.y, z0)), Vector((po.x, po.y, z1)),
                         Vector((pi_.x, pi_.y, z1))], mat, tint, endn)


# ---------------------------------------------------------------- roofs

def hip_roof(mb, poly, z_eave, pitch_deg, *, offsets, sloped, mat=SLATE, tint=WHITE,
             gable_mat=None, gable_tint=WHITE, fascia_h=0.18, fascia_tint=FRAME_WHITE,
             fascia_mat=WOOD, gutter=True, ridge=True, soffit=True, ridge_tint=RIDGE_GREY,
             verge_mat=None, verge_tint=STONE_T, gable_edges_draw=None, wall_top=None):
    """Hipped/gabled roof over a convex CCW footprint. Each sloped edge carries a roof plane
    rising inward at pitch; unsloped edges are gables (vertical walls). The roof surface is
    the lower envelope of the planes, so ridges and hips fall out of the clipping."""
    lod = mb.lod
    t = math.tan(math.radians(pitch_deg))
    n = len(poly)
    E = poly_edges(poly)
    outer = offset_poly(poly, offsets)
    S = [i for i in range(n) if sloped[i]]
    wt = z_eave if wall_top is None else wall_top

    def dist_in(i, q):
        return -(q - E[i][0]).dot(E[i][3])

    def h(i, q):
        return z_eave + t * dist_in(i, q)

    regions = {}
    for i in S:
        reg = list(outer)
        for j in S:
            if j == i:
                continue
            reg = clip_poly(reg, lambda q, i=i, j=j: dist_in(i, q) - dist_in(j, q))
            if len(reg) < 3:
                break
        if len(reg) >= 3:
            regions[i] = reg
            mb.face([Vector((q.x, q.y, h(i, q))) for q in reg], mat, tint, ZUP)

    def zmin(q):
        return min(h(j, q) for j in S) if S else z_eave

    # gables (vertical walls under the roof profile)
    for i in range(n):
        if sloped[i] or gable_mat is None:
            continue
        if gable_edges_draw is not None and not gable_edges_draw[i]:
            continue
        a, b, U, N = E[i]
        L = (b - a).length
        cand = {0.0, L}
        for x in range(len(S)):
            for y in range(x + 1, len(S)):
                j, k = S[x], S[y]
                f0 = dist_in(j, a) - dist_in(k, a)
                f1 = dist_in(j, b) - dist_in(k, b)
                if abs(f1 - f0) > 1e-9:
                    s = -f0 / (f1 - f0) * L
                    if 0.0 < s < L:
                        cand.add(s)
        prof = []
        for s in sorted(cand, reverse=True):
            q = a + U * s
            z = zmin(q)
            if z > wt + 1e-4:
                prof.append(Vector((q.x, q.y, z)))
        pts = [Vector((a.x, a.y, wt)), Vector((b.x, b.y, wt))] + prof
        mb.face(pts, gable_mat, gable_tint, Vector((N.x, N.y, 0.0)))

    if lod == 2:
        return
    # fascia, soffit and gutter along each eaves edge
    for i in S:
        j = (i + 1) % n
        oa, ob = outer[i], outer[j]
        ze = z_eave - offsets[i] * t
        N3 = Vector((E[i][3].x, E[i][3].y, 0.0))
        fb = ze - fascia_h
        mb.face([Vector((oa.x, oa.y, fb)), Vector((ob.x, ob.y, fb)), Vector((ob.x, ob.y, ze)),
                 Vector((oa.x, oa.y, ze))], fascia_mat, fascia_tint, N3)
        if soffit and offsets[i] > 0.02:
            pa, pb = v2(poly[i]), v2(poly[j])
            mb.face([Vector((pa.x, pa.y, fb)), Vector((pb.x, pb.y, fb)), Vector((ob.x, ob.y, fb)),
                     Vector((oa.x, oa.y, fb))], fascia_mat, fascia_tint, -ZUP)
        if gutter is True or (isinstance(gutter, (list, tuple)) and gutter[i]):
            _gutter(mb, oa, ob, ze, E[i][3])
    # verges on gable edges with an overhang: board under the sloping roof edge
    if verge_mat:
        for i in range(n):
            if sloped[i] or offsets[i] < 0.01:
                continue
            j = (i + 1) % n
            oa, ob = outer[i], outer[j]
            U = (ob - oa).normalized()
            L = (ob - oa).length
            cand = {0.0, L}
            for x in range(len(S)):
                for y in range(x + 1, len(S)):
                    jj, kk = S[x], S[y]
                    f0 = dist_in(jj, oa) - dist_in(kk, oa)
                    f1 = dist_in(jj, ob) - dist_in(kk, ob)
                    if abs(f1 - f0) > 1e-9:
                        s = -f0 / (f1 - f0) * L
                        if 0.0 < s < L:
                            cand.add(s)
            ss = sorted(cand)
            N3 = Vector((E[i][3].x, E[i][3].y, 0.0))
            for s0, s1 in zip(ss[:-1], ss[1:]):
                q0 = oa + U * s0
                q1 = oa + U * s1
                z0 = zmin(q0)
                z1 = zmin(q1)
                mb.face([Vector((q0.x, q0.y, z0 - 0.16)), Vector((q1.x, q1.y, z1 - 0.16)),
                         Vector((q1.x, q1.y, z1 + 0.02)), Vector((q0.x, q0.y, z0 + 0.02))],
                        verge_mat, verge_tint, N3)
    # ridge and hip caps
    if ridge:
        keys = sorted(regions)
        for x in range(len(keys)):
            for y in range(x + 1, len(keys)):
                i, j = keys[x], keys[y]
                pts = [q for q in regions[i] if abs(dist_in(i, q) - dist_in(j, q)) < 1e-5]
                if len(pts) < 2:
                    continue
                pts.sort(key=lambda q: (q.x, q.y))
                p, q = pts[0], pts[-1]
                if (q - p).length < 0.05:
                    continue
                P3 = Vector((p.x, p.y, h(i, p)))
                Q3 = Vector((q.x, q.y, h(i, q)))
                _ridge_cap(mb, P3, Q3, E[i][3], E[j][3], t, ridge_tint)


def _ridge_cap(mb, P, Q, Ni, Nj, t, tint):
    w = 0.13 if mb.lod == 0 else 0.11
    up = Vector((0, 0, 0.07))
    Pi = P + Vector((Ni.x * w, Ni.y * w, -t * w))
    Qi = Q + Vector((Ni.x * w, Ni.y * w, -t * w))
    Pj = P + Vector((Nj.x * w, Nj.y * w, -t * w))
    Qj = Q + Vector((Nj.x * w, Nj.y * w, -t * w))
    mb.face([Pi, Qi, Q + up, P + up], STONE, tint, Vector((Ni.x, Ni.y, 1.0)))
    mb.face([Pj, Qj, Q + up, P + up], STONE, tint, Vector((Nj.x, Nj.y, 1.0)))


def _gutter(mb, oa, ob, ze, N2):
    """Half-round cast-iron gutter along an eaves edge (oa->ob 2D, outward N2)."""
    N3 = Vector((N2.x, N2.y, 0.0))
    a = Vector((oa.x, oa.y, 0.0))
    b = Vector((ob.x, ob.y, 0.0))
    zt = ze - 0.05
    r = 0.065
    if mb.lod == 1:
        prof = [(0.0, zt), (0.0, zt - 0.08), (2 * r, zt - 0.08), (2 * r, zt)]
        # outward side axis of prism_along is right of travel = N for CCW edges
        prism_along(mb, a, b, [(s, u) for s, u in prof], METAL, WHITE)
        _top_strip(mb, a, b, N3, zt, 0.0, 2 * r, GUTTER_IN)
        return
    prof = []
    for k in range(6):
        ang = math.pi + math.pi * k / 5.0
        prof.append((r + r * math.cos(ang), zt + r * math.sin(ang)))
    prism_along(mb, a, b, prof, METAL, WHITE, smooth=True)
    _top_strip(mb, a, b, N3, zt, 0.0, 2 * r, GUTTER_IN)


def _top_strip(mb, a, b, N3, z, s0, s1, tint):
    mb.face([a + N3 * s0 + ZUP * z, b + N3 * s0 + ZUP * z, b + N3 * s1 + ZUP * z, a + N3 * s1 + ZUP * z],
            METAL, tint, ZUP)


def roof_height_fn(poly, z_eave, pitch_deg, sloped):
    """Return f(x, y) giving the roof surface height of hip_roof() (for placing chimneys)."""
    t = math.tan(math.radians(pitch_deg))
    E = poly_edges(poly)
    S = [i for i in range(len(poly)) if sloped[i]]

    def f(x, y):
        q = Vector((x, y))
        return min(z_eave + t * (-(q - E[i][0]).dot(E[i][3])) for i in S)
    return f


def flat_roof(mb, poly, z, tint=WHITE, mat=FLAT):
    mb.face([Vector((p[0], p[1], z)) for p in poly], mat, tint, ZUP)


# ---------------------------------------------------------------- chimneys, pipes

def chimney(mb, x0, x1, y0, y1, z0, z1, *, brick_mat=BRICK, brick_tint=WHITE, pots=2,
            pot_tint=TERRACOTTA, cap_tint=STONE_T):
    lod = mb.lod
    if lod == 2:
        wbox(mb, x0, x1, y0, y1, z0, z1, brick_mat, brick_tint, skip=("-z",))
        return
    if lod == 0:
        bevel_wbox(mb, x0, x1, y0, y1, z0, z1 - 0.32, brick_mat, brick_tint, b=0.015)
        e = 0.05
        wbox(mb, x0 - e, x1 + e, y0 - e, y1 + e, z1 - 0.32, z1 - 0.2, brick_mat, brick_tint)
        wbox(mb, x0, x1, y0, y1, z1 - 0.2, z1 - 0.1, brick_mat, brick_tint, skip=("-z", "+z"))
        wbox(mb, x0 - 0.03, x1 + 0.03, y0 - 0.03, y1 + 0.03, z1 - 0.1, z1, STONE, cap_tint)
    elif getattr(mb, "hq", False):
        # WP4e: oversailing course + stone cap reads at the game camera
        wbox(mb, x0, x1, y0, y1, z0, z1 - 0.3, brick_mat, brick_tint, skip=("-z", "+z"))
        wbox(mb, x0 - 0.06, x1 + 0.06, y0 - 0.06, y1 + 0.06, z1 - 0.3, z1 - 0.12, brick_mat, brick_tint, skip=("+z",))
        wbox(mb, x0 - 0.03, x1 + 0.03, y0 - 0.03, y1 + 0.03, z1 - 0.12, z1, STONE, cap_tint, skip=("-z",))
    else:
        wbox(mb, x0, x1, y0, y1, z0, z1 - 0.3, brick_mat, brick_tint, skip=("-z",))
        wbox(mb, x0 - 0.05, x1 + 0.05, y0 - 0.05, y1 + 0.05, z1 - 0.3, z1, brick_mat, brick_tint, skip=())
    if pots <= 0:
        return
    along_x = (x1 - x0) >= (y1 - y0)
    for k in range(pots):
        f = (k + 0.5) / pots
        cx = x0 + (x1 - x0) * f if along_x else (x0 + x1) * 0.5
        cy = (y0 + y1) * 0.5 if along_x else y0 + (y1 - y0) * f
        hgt = 0.5 if k % 2 == 0 else 0.42
        base = Vector((cx, cy, z1))
        top = Vector((cx, cy, z1 + hgt))
        if lod == 0:
            cyl(mb, base, top, 0.105, 8, STONE, pot_tint, r2=0.09, cap_b=False)
            cyl(mb, top, top + Vector((0, 0, 0.07)), 0.12, 8, STONE, pot_tint, cap_b=True,
                cap_tint=DARK)
        else:
            cyl(mb, base, top, 0.1, 4, STONE, pot_tint, r2=0.09, cap_b=True, cap_tint=DARK,
                phase=math.pi / 4, smooth=False)


def downpipe(mb, fr, u, z_top, *, gutter_out=0.33, tint=WHITE):
    """Cast-iron downpipe with a hopper head; fr is the wall frame, u the position."""
    lod = mb.lod
    if lod == 2:
        return
    d = 0.08
    if lod == 0:
        cyl(mb, fr.p(u, 0.02, d), fr.p(u, z_top - 0.42, d), 0.04, 6, METAL, tint, cap_b=False)
        fbox(mb, fr, u - 0.1, u + 0.1, z_top - 0.42, z_top - 0.18, 0.02, 0.17, METAL, tint, skip=("back",))
        cyl(mb, fr.p(u, z_top - 0.2, d), fr.p(u, z_top - 0.08, gutter_out), 0.035, 6, METAL, tint)
        for zz in (0.9, z_top * 0.5, z_top - 0.8):
            fbox(mb, fr, u - 0.055, u + 0.055, zz, zz + 0.05, 0.0, 0.13, METAL, tint, skip=("back",))
    else:
        cyl(mb, fr.p(u, 0.02, d), fr.p(u, z_top - 0.4, d), 0.045, 4, METAL, tint, cap_b=False,
            smooth=False, phase=math.pi / 4)
        fbox(mb, fr, u - 0.1, u + 0.1, z_top - 0.4, z_top - 0.18, 0.02, 0.17, METAL, tint, skip=("back", "bottom"))


# ---------------------------------------------------------------- shopfronts

def shopfront(mb, fr, u0, u1, *, style="classic", paint=SHOP_COLS[0], sign_tint=(0.08, 0.08, 0.08),
              stripes=AWNING_STRIPES[0], z_top=3.6, riser="panel", awning="extended",
              door_at=None, flats_door=False, no_door=False, stone_tint=STONE_T, frame_tint=None):
    """Shopfront filling u0..u1 from the pavement to z_top, set into a wall hole.
    styles: classic (centre lobby door, mullioned glazing, panelled stall riser),
    twin_door (flats door + shop door), takeaway (aluminium full glazing, shutter box),
    pentice (small-pane glazing under a slate canopy)."""
    lod = mb.lod
    frame_tint = frame_tint or paint
    pilaster = style != "takeaway"
    pw = 0.3 if pilaster else 0.12
    fz0, fz1 = 2.92, 3.4
    gd = -0.12
    head = fz0 - 0.05
    riser_h = 0.55 if style != "takeaway" else 0.38
    tz0, tz1 = 2.4, 2.5
    fa, fb = (u0 + pw, u1 - pw) if pilaster else (u0, u1)
    if lod == 2:
        fquad(mb, fr, u0, u1, 0.0, fz0, 0.0, WOOD, paint)
        fquad(mb, fr, u0 + pw, u1 - pw, riser_h, tz0, 0.012, GLASS, WHITE, uv="u")
        fquad(mb, fr, u0, u1, fz0, z_top, 0.12, SIGN, sign_tint, uv="u")
        if awning == "extended":
            P = fr.p
            mb.face([P(fa, 2.85, 0.1), P(fb, 2.85, 0.1), P(fb, 2.3, 1.45), P(fa, 2.3, 1.45)],
                    FABRIC, stripes[0], ZUP)
        return
    # ---- pilasters (or slim metal side frames)
    if pilaster:
        for (pa, pb, side) in ((u0, u0 + pw, "left"), (u1 - pw, u1, "right")):
            fbox(mb, fr, pa, pb, 0.0, fz0, gd - 0.02, 0.08, WOOD, paint, skip=("back", "bottom", side))
            fbox(mb, fr, pa - 0.01, pb + 0.01, 0.0, 0.42, 0.08, 0.12, STONE if riser == "tile" else WOOD,
                 stone_tint if riser == "tile" else paint, skip=("back", "bottom"))
            if lod == 0:
                fbox(mb, fr, pa - 0.02, pb + 0.02, fz0 - 0.24, fz0 - 0.1, 0.08, 0.13, WOOD, paint, skip=("back",))
            fbox(mb, fr, pa + 0.03, pb - 0.03, fz0 - 0.1, z_top - 0.12, 0.08, 0.3, WOOD, paint,
                 skip=("back",) if lod == 0 else ("back", "bottom"))
    else:
        fbox(mb, fr, u0, u0 + pw, 0.0, fz0, gd - 0.02, 0.05, METAL, WHITE, skip=("back", "left"))
        fbox(mb, fr, u1 - pw, u1, 0.0, fz0, gd - 0.02, 0.05, METAL, WHITE, skip=("back", "right"))
    # ---- fascia (sign board, unit UVs on its face) + cornice
    fdep = 0.2 if style == "takeaway" else 0.15
    fquad(mb, fr, fa, fb, fz0, fz1, fdep, SIGN, sign_tint, uv="u")
    fbox(mb, fr, fa, fb, fz0, fz1, 0.0, fdep, WOOD, paint if style != "takeaway" else (0.15, 0.15, 0.15),
         skip=("back", "front", "top", "left", "right"))
    fbox(mb, fr, u0 - 0.02, u1 + 0.02, fz1, z_top, 0.0, 0.26 if pilaster else 0.24, WOOD,
         paint if style != "takeaway" else (0.15, 0.15, 0.15), skip=("back",))
    # soffit between the glazing head and the fascia
    P = fr.p
    mb.face([P(fa, fz0, gd), P(fb, fz0, gd), P(fb, fz0, 0.0), P(fa, fz0, 0.0)], WOOD, frame_tint, -ZUP)
    if style == "takeaway" and lod == 0:
        for k in range(3):
            uc = fa + (fb - fa) * (k + 0.5) / 3
            fbox(mb, fr, uc - 0.12, uc + 0.12, fz1 - 0.02, fz1 + 0.05, fdep, fdep + 0.18, LIGHT, WHITE, skip=("back",))
    ia, ib = u0 + pw, u1 - pw
    # head rail under the fascia across the whole opening
    fbox(mb, fr, ia, ib, head, fz0, gd - 0.03, gd + 0.05, WOOD if pilaster else METAL,
         frame_tint if pilaster else WHITE, skip=("back", "left", "right", "top"))
    doors = []
    if style == "classic":
        dc = (ia + ib) * 0.5 if door_at is None else door_at
        doors.append((dc - 0.55, dc + 0.55, 0.75, "shop"))
    elif style == "twin_door":
        doors.append((ia, ia + 0.95, 0.2, "flats"))
        doors.append((ib - 1.1, ib, 0.5, "shop"))
    elif style == "takeaway":
        doors.append((ia + 0.15, ia + 1.15, 0.1, "shop"))
    elif style == "pentice":
        dc = (ia + ib) * 0.5 if door_at is None else door_at
        doors.append((dc - 0.5, dc + 0.5, 0.45, "shop"))
    if flats_door and style != "twin_door":
        doors.append((ib - 0.95, ib, 0.2, "flats"))
    if no_door:
        doors = [d for d in doors if d[3] != "shop"]
    doors.sort()
    bays = []
    cur = ia
    for (a, b, r, kind) in doors:
        if a - cur > 0.3:
            bays.append((cur, a))
        elif a - cur > 1e-3:
            fquad(mb, fr, cur, a, 0.0, head, gd, WOOD, frame_tint)
        cur = b
    if ib - cur > 0.3:
        bays.append((cur, ib))
    elif ib - cur > 1e-3:
        fquad(mb, fr, cur, ib, 0.0, head, gd, WOOD, frame_tint)
    for (a, b) in bays:
        _shop_bay(mb, fr, a, b, riser_h, tz0, tz1, head, gd, style, paint, frame_tint, riser, stone_tint)
    for (a, b, r, kind) in doors:
        _shop_door(mb, fr, a, b, r, kind, tz0, tz1, head, gd, paint, frame_tint, style)
    if style == "takeaway":
        fbox(mb, fr, ia, ib, head - 0.16, head, gd + 0.05, gd + 0.2, METAL, (0.7, 0.7, 0.72), skip=("back", "top"))
    # ---- awning / canopy
    if awning == "extended":
        awning_extended(mb, fr, fa + 0.05, fb - 0.05, fz0 - 0.02, stripes)
    elif awning == "retracted":
        awning_retracted(mb, fr, fa + 0.05, fb - 0.05, fz0 - 0.02, stripes)
    elif awning == "canopy":
        canopy(mb, fr, fa, fb, fz0 - 0.05, stripes[0])
    elif awning == "pentice":
        pentice(mb, fr, u0, u1, fz0 - 0.02, paint)


def _shop_bay(mb, fr, a, b, riser_h, tz0, tz1, head, gd, style, paint, frame_tint, riser, stone_tint):
    lod = mb.lod
    rmat, rt = (STONE, stone_tint) if riser == "tile" else (WOOD, paint)
    if style == "takeaway":
        rmat, rt = (STONE, (0.75, 0.73, 0.7))
    fbox(mb, fr, a, b, 0.0, riser_h, gd - 0.05, -0.06, rmat, rt, skip=("back", "bottom", "left", "right"))
    if lod == 0 and riser == "panel" and style != "takeaway":
        n = max(1, int((b - a) / 0.9))
        pwid = (b - a - 0.12 * (n + 1)) / n
        for k in range(n):
            pa = a + 0.12 + k * (pwid + 0.12)
            fbox(mb, fr, pa, pa + pwid, 0.12, riser_h - 0.12, -0.06, -0.045, WOOD, paint, skip=("back",))
    fbox(mb, fr, a, b, riser_h, riser_h + 0.05, gd - 0.02, -0.03, WOOD, frame_tint,
         skip=("back", "left", "right", "bottom"))
    gz0 = riser_h + 0.05
    metal = style == "takeaway"
    mat_m = METAL if metal else WOOD
    mt = WHITE if metal else frame_tint
    fquad(mb, fr, a, b, gz0, tz0, gd - 0.03, GLASS, WHITE, uv="u")
    width = b - a
    if style == "takeaway":
        nm = 1 if width > 2.6 else 0
    elif style == "pentice":
        nm = max(1, int(round(width / 0.62)) - 1)
    else:
        nm = max(0, int(round(width / 1.1)) - 1)
    seg = width / (nm + 1)
    mw = 0.06 if not metal else 0.05
    for k in range(1, nm + 1):
        um = a + seg * k
        if lod == 0:
            fbox(mb, fr, um - mw / 2, um + mw / 2, gz0, tz0, gd - 0.05, gd + 0.04, mat_m, mt,
                 skip=("back", "top", "bottom"))
        else:
            fquad(mb, fr, um - mw / 2, um + mw / 2, gz0, tz0, gd + 0.04, mat_m, mt)
    for (sa, sb) in ((a, a + 0.07), (b - 0.07, b)):
        fbox(mb, fr, sa, sb, gz0, head, gd - 0.03, gd + 0.05, mat_m, mt,
             skip=("back", "top", "bottom") if lod == 0 else ("back", "top", "bottom", "left", "right"))
    fbox(mb, fr, a, b, tz0, tz1, gd - 0.03, gd + 0.06, mat_m, mt, skip=("back", "left", "right"))
    fquad(mb, fr, a, b, tz1, head, gd - 0.03, GLASS, WHITE, uv="u")
    if style == "pentice":
        for f in (1.0 / 3.0, 2.0 / 3.0):
            zz = gz0 + (tz0 - gz0) * f
            if lod == 0:
                fbox(mb, fr, a, b, zz - 0.02, zz + 0.02, gd - 0.04, gd + 0.02, WOOD, frame_tint,
                     skip=("back", "left", "right"))
            else:
                fquad(mb, fr, a, b, zz - 0.02, zz + 0.02, gd + 0.02, WOOD, frame_tint)
    if lod == 0 and not metal:
        ntl = max(1, int(width / 0.55))
        for k in range(1, ntl):
            um = a + width * k / ntl
            fbox(mb, fr, um - 0.02, um + 0.02, tz1, head, gd - 0.03, gd + 0.02, WOOD, frame_tint,
                 skip=("back", "top", "bottom"))


def _shop_door(mb, fr, a, b, recess, kind, tz0, tz1, head, gd, paint, frame_tint, style):
    """Recessed shop entrance (lobby with glazed returns) or a flats door, under the
    continuous transom lights."""
    lod = mb.lod
    P = fr.p
    metal = style == "takeaway"
    mat_m = METAL if metal else WOOD
    mt = WHITE if metal else frame_tint
    ff = gd - recess
    zc = tz1 - 0.08
    # transom light + lintel rail over the entrance, in the glazing plane
    fquad(mb, fr, a, b, tz1, head, gd - 0.03, GLASS, WHITE, uv="u")
    fbox(mb, fr, a, b, zc, tz1, gd - 0.03, gd + 0.06, mat_m, mt, skip=("back", "left", "right"))
    if recess > 0.12:
        glazed_returns = kind == "shop" and style in ("classic", "pentice") and recess > 0.4
        for (u, n) in ((a, fr.U), (b, -fr.U)):
            if glazed_returns:
                mb.face([P(u, 0.0, gd), P(u, 0.0, ff), P(u, 0.55, ff), P(u, 0.55, gd)], WOOD, paint, n)
                mb.face([P(u, 0.55, gd), P(u, 0.55, ff), P(u, tz0, ff), P(u, tz0, gd)], GLASS, WHITE, n, uv="u")
                mb.face([P(u, tz0, gd), P(u, tz0, ff), P(u, zc, ff), P(u, zc, gd)], WOOD, frame_tint, n)
            else:
                mb.face([P(u, 0.0, gd), P(u, 0.0, ff), P(u, zc, ff), P(u, zc, gd)], WOOD,
                        paint if kind == "shop" else frame_tint, n)
        mb.face([P(a, zc, gd), P(b, zc, gd), P(b, zc, ff), P(a, zc, ff)], WOOD, frame_tint, -ZUP)
        mb.face([P(a, 0.02, gd + 0.06), P(b, 0.02, gd + 0.06), P(b, 0.02, ff), P(a, 0.02, ff)], STONE,
                (0.82, 0.76, 0.68), ZUP)
    # door, door transom and fanlight in the recess
    leaf_t = paint if kind == "shop" else DOOR_COLS[int(a * 7) % len(DOOR_COLS)]
    fbox(mb, fr, a, b, tz0 - 0.05, tz0 + 0.02, ff - 0.02, ff + 0.05, mat_m, mt, skip=("back", "left", "right"))
    fquad(mb, fr, a, b, tz0 + 0.02, zc, ff, GLASS, WHITE, uv="u")
    la, lb = a + 0.05, b - 0.05
    fquad(mb, fr, la, lb, 0.02, tz0 - 0.05, ff - 0.01, METAL if metal else WOOD, WHITE if metal else leaf_t)
    if kind == "shop":
        fquad(mb, fr, la + 0.12, lb - 0.12, 0.7, tz0 - 0.2, ff - 0.003, GLASS, WHITE, uv="u")
    elif lod == 0:
        for (pz0, pz1) in ((0.25, 0.95), (1.15, tz0 - 0.2)):
            fbox(mb, fr, la + 0.1, lb - 0.1, pz0, pz1, ff - 0.01, ff + 0.004, WOOD, leaf_t, skip=("back",))
    if lod == 0:
        fbox(mb, fr, lb - 0.12, lb - 0.08, 1.0, 1.05, ff - 0.01, ff + 0.03, METAL, WHITE, skip=("back",))


def awning_extended(mb, fr, u0, u1, z, stripes, proj=1.45, drop=0.5, val=0.24, stripe_w=0.3):
    """Retractable canvas awning, open: striped canvas, valance and side arms."""
    lod = mb.lod
    P = fr.p
    fbox(mb, fr, u0, u1, z - 0.12, z, 0.0, 0.16, WOOD, (0.2, 0.2, 0.2), skip=("back", "top"))
    n = max(2, int(round((u1 - u0) / stripe_w)))
    s = (u1 - u0) / n
    za, zb = z - 0.08, z - 0.08 - drop
    if lod == 1:
        n = max(2, n // 2)
        s = (u1 - u0) / n
    for k in range(n):
        a = u0 + k * s
        b = a + s
        c = stripes[k % 2]
        mb.face([P(a, za, 0.14), P(b, za, 0.14), P(b, zb, proj), P(a, zb, proj)], FABRIC, c,
                Vector((0, 0, 1)) + fr.N * 0.3)
        mb.face([P(a, zb, proj), P(b, zb, proj), P(b, zb - val, proj), P(a, zb - val, proj)], FABRIC, c, fr.N)
        if lod == 0:
            mb.face([P(a, za, 0.14), P(b, za, 0.14), P(b, zb, proj), P(a, zb, proj)], FABRIC,
                    scale_col(c, 0.8), -(Vector((0, 0, 1)) + fr.N * 0.3))
    if lod == 0:
        for u in (u0 + 0.05, u1 - 0.05):
            a = P(u, zb - 0.55, 0.02)
            b = P(u, zb + 0.02, proj - 0.03)
            cyl(mb, a, b, 0.018, 4, METAL, WHITE, cap_b=False, smooth=False)
        # side cheeks
        for (u, n) in ((u0, -fr.U), (u1, fr.U)):
            mb.face([P(u, za, 0.14), P(u, zb, proj), P(u, zb - val, proj)], FABRIC, stripes[0], n)


def awning_retracted(mb, fr, u0, u1, z, stripes):
    P = fr.p
    fbox(mb, fr, u0, u1, z - 0.16, z, 0.0, 0.18, WOOD, (0.2, 0.2, 0.2), skip=("back", "top"))
    n = max(2, int(round((u1 - u0) / 0.3)))
    s = (u1 - u0) / n
    for k in range(n):
        a = u0 + k * s
        fquad(mb, fr, a, a + s, z - 0.3, z - 0.16, 0.17, FABRIC, stripes[k % 2])


def canopy(mb, fr, u0, u1, z, col, proj=1.1):
    P = fr.p
    lod = mb.lod
    zt, zb = z, z - 0.35
    mb.face([P(u0, zt, 0.0), P(u1, zt, 0.0), P(u1, zt - 0.12, proj), P(u0, zt - 0.12, proj)], FABRIC, col,
            ZUP)
    mb.face([P(u0, zb, proj), P(u1, zb, proj), P(u1, zt - 0.12, proj), P(u0, zt - 0.12, proj)], FABRIC, col, fr.N)
    for (u, n) in ((u0, -fr.U), (u1, fr.U)):
        mb.face([P(u, zt, 0.0), P(u, zb + 0.1, 0.0), P(u, zb, proj), P(u, zt - 0.12, proj)], FABRIC, col, n)
    if lod == 0:
        mb.face([P(u0, zb + 0.1, 0.0), P(u1, zb + 0.1, 0.0), P(u1, zb, proj), P(u0, zb, proj)], FABRIC,
                scale_col(col, 0.7), -ZUP)


def pentice(mb, fr, u0, u1, z, paint, proj=0.95):
    """Slate pentice canopy on timber brackets over the whole shop front."""
    P = fr.p
    zt = z + 0.1
    zb = zt - 0.42
    mb.face([P(u0, zt, 0.0), P(u1, zt, 0.0), P(u1, zb, proj), P(u0, zb, proj)], SLATE, WHITE, ZUP)
    fbox(mb, fr, u0, u1, zb - 0.12, zb, 0.0, proj + 0.03, WOOD, paint, skip=("back", "top"))
    for (u, n) in ((u0, -fr.U), (u1, fr.U)):
        mb.face([P(u, zt, 0.0), P(u, zb, 0.0), P(u, zb, proj)], WOOD, paint, n)
    if mb.lod == 0:
        n = max(2, int((u1 - u0) / 1.6) + 1)
        for k in range(n):
            u = u0 + 0.15 + (u1 - u0 - 0.3) * k / (n - 1)
            prism_br = [P(u - 0.04, zb - 0.12, 0.0), P(u + 0.04, zb - 0.12, 0.0)]
            fbox(mb, fr, u - 0.04, u + 0.04, zb - 0.6, zb - 0.12, 0.0, 0.12, WOOD, paint, skip=("back", "top"))
            cyl(mb, P(u, zb - 0.55, 0.06), P(u, zb - 0.14, proj - 0.1), 0.03, 4, WOOD, paint, smooth=False)


# ---------------------------------------------------------------- walls, railings, lamps

def garden_wall(mb, a, b, *, h=0.85, t=0.23, brick_mat=BRICK, brick_tint=WHITE, coping_tint=STONE_T,
                railing=True, rail_h=0.85, spacing=0.16, end_a=True, end_b=True):
    """Low brick wall with stone coping and cast-iron railings, from a to b (2D).
    The outside face is on the right of travel a->b (CCW convention)."""
    fr, L = Frame.edge(a, b)
    lod = mb.lod
    skip = ["bottom"]
    if not end_a:
        skip.append("left")
    if not end_b:
        skip.append("right")
    fbox(mb, fr, 0.0, L, 0.0, h, -t, 0.0, brick_mat, brick_tint,
         skip=tuple(skip) + (("top",) if lod != 2 else ()))
    if lod == 2:
        return
    fbox(mb, fr, -0.03 if end_a else 0.0, L + (0.03 if end_b else 0.0), h, h + 0.08, -t - 0.04, 0.04, STONE,
         coping_tint, skip=("bottom",) if lod == 0 else ("bottom", "left", "right"))
    if not railing:
        return
    z0 = h + 0.08
    z1 = z0 + rail_h
    if lod == 0:
        n = max(2, int(L / spacing))
        for k in range(n + 1):
            u = 0.05 + (L - 0.1) * k / n
            fbox(mb, fr, u - 0.011, u + 0.011, z0, z1 - 0.02, -t / 2 - 0.011, -t / 2 + 0.011, METAL, WHITE,
                 skip=("bottom", "top"))
            # spear finial
            mb.face([fr.p(u - 0.016, z1 - 0.02, -t / 2), fr.p(u + 0.016, z1 - 0.02, -t / 2),
                     fr.p(u, z1 + 0.06, -t / 2)], METAL, WHITE, fr.N)
            mb.face([fr.p(u - 0.016, z1 - 0.02, -t / 2), fr.p(u + 0.016, z1 - 0.02, -t / 2),
                     fr.p(u, z1 + 0.06, -t / 2)], METAL, WHITE, -fr.N)
        for zz in (z0 + 0.1, z1 - 0.12):
            fbox(mb, fr, 0.03, L - 0.03, zz, zz + 0.035, -t / 2 - 0.016, -t / 2 + 0.016, METAL, WHITE,
                 skip=("left", "right"))
    else:
        n = max(2, int(L / 0.3))
        for k in range(n + 1):
            u = 0.05 + (L - 0.1) * k / n
            fquad(mb, fr, u - 0.015, u + 0.015, z0, z1, -t / 2, METAL, WHITE)
            fquad(mb, fr, u - 0.015, u + 0.015, z0, z1, -t / 2, METAL, WHITE, facing=-1)
        for zz in (z0 + 0.1, z1 - 0.12):
            fquad(mb, fr, 0.03, L - 0.03, zz, zz + 0.04, -t / 2 + 0.01, METAL, WHITE)
            fquad(mb, fr, 0.03, L - 0.03, zz, zz + 0.04, -t / 2 - 0.01, METAL, WHITE, facing=-1)


def pier(mb, x, y, *, w=0.46, h=1.5, brick_mat=BRICK, brick_tint=WHITE, cap_tint=STONE_T, ball=False):
    """Brick gate pier with a stone cap (x, y = centre)."""
    lod = mb.lod
    a = w / 2
    if lod == 0:
        bevel_wbox(mb, x - a, x + a, y - a, y + a, 0.0, h, brick_mat, brick_tint, b=0.012)
    else:
        wbox(mb, x - a, x + a, y - a, y + a, 0.0, h, brick_mat, brick_tint, skip=("-z", "+z"))
    if lod == 2:
        return
    c = a + 0.05
    wbox(mb, x - c, x + c, y - c, y + c, h, h + 0.1, STONE, cap_tint, skip=() if lod == 0 else ("-z",))
    apex = Vector((x, y, h + 0.32))
    corners = [Vector((x - c, y - c, h + 0.1)), Vector((x + c, y - c, h + 0.1)),
               Vector((x + c, y + c, h + 0.1)), Vector((x - c, y + c, h + 0.1))]
    for k in range(4):
        p, q = corners[k], corners[(k + 1) % 4]
        mid = (p + q) * 0.5
        out = Vector((mid.x - x, mid.y - y, 0.3))
        mb.face([p, q, apex], STONE, cap_tint, out)


def lantern(mb, fr, u, z, *, out=0.32, tint=(0.08, 0.08, 0.08)):
    """Wall lantern on a bracket (emissive panes)."""
    lod = mb.lod
    if lod == 2:
        return
    fbox(mb, fr, u - 0.03, u + 0.03, z + 0.18, z + 0.24, 0.0, out, METAL, tint, skip=("back",))
    c = fr.p(u, z, out)
    s = 0.11
    lfr = Frame((c.x - fr.U.x * s - fr.N.x * s, c.y - fr.U.y * s - fr.N.y * s, 0), fr.U)
    fbox(mb, lfr, 0, 2 * s, z - 0.2, z + 0.12, -2 * s * 0 + 0.0, 2 * s, LIGHT, WHITE, skip=("top", "bottom")
         if lod == 0 else ("top", "bottom", "back"))
    wbox(mb, c.x - s - 0.02, c.x + s + 0.02, c.y - s - 0.02, c.y + s + 0.02, z + 0.12, z + 0.18, METAL, tint)
    wbox(mb, c.x - s, c.x + s, c.y - s, c.y + s, z - 0.25, z - 0.2, METAL, tint, skip=("+z",))


def hanging_sign(mb, fr, u, z, *, out=1.1, w=0.8, h=1.0, sign_tint=(0.1, 0.1, 0.1), frame_tint=(0.08, 0.08, 0.08),
                 bracket_mat=METAL):
    """Pub sign hanging from a wall bracket, board perpendicular to the wall."""
    lod = mb.lod
    if lod == 2:
        return
    fbox(mb, fr, u - 0.03, u + 0.03, z, z + 0.07, 0.0, out + 0.1, bracket_mat, frame_tint, skip=("back",))
    if lod == 0:
        cyl(mb, fr.p(u, z - 0.55, 0.02), fr.p(u, z + 0.01, out * 0.65), 0.018, 4, METAL, frame_tint, smooth=False)
    c0 = (out + 0.1 - w) * 0.5 + 0.1
    sf = Frame(fr.p(u, 0, c0 + w), -fr.N)  # board plane: u axis along -N, faces +-U of wall
    # board faces (both sides), unit UV for sign art
    P = sf.p
    za, zb = z - 0.12 - h, z - 0.12
    side_n = sf.N
    mb.face([P(0, za, 0.025), P(w, za, 0.025), P(w, zb, 0.025), P(0, zb, 0.025)], SIGN, sign_tint, side_n, uv="u")
    mb.face([P(0, za, -0.025), P(w, za, -0.025), P(w, zb, -0.025), P(0, zb, -0.025)], SIGN, sign_tint, -side_n,
            uv="u")
    fbox(mb, sf, -0.03, w + 0.03, za - 0.04, za, -0.035, 0.035, WOOD, frame_tint, skip=())
    fbox(mb, sf, -0.03, w + 0.03, zb, zb + 0.04, -0.035, 0.035, WOOD, frame_tint, skip=())
    fbox(mb, sf, -0.03, 0.0, za, zb, -0.035, 0.035, WOOD, frame_tint, skip=("top", "bottom"))
    fbox(mb, sf, w, w + 0.03, za, zb, -0.035, 0.035, WOOD, frame_tint, skip=("top", "bottom"))
    for uu in (0.08, w - 0.08):
        fbox(mb, sf, uu - 0.01, uu + 0.01, zb + 0.04, z, -0.01, 0.01, bracket_mat, frame_tint, skip=("top", "bottom"))


def roof_vent(mb, x, y, z, s=0.5, h=0.45):
    if mb.lod == 2:
        return
    wbox(mb, x - s / 2, x + s / 2, y - s / 2, y + s / 2, z, z + h, GALV, WHITE, skip=("-z",))
    wbox(mb, x - s / 2 - 0.05, x + s / 2 + 0.05, y - s / 2 - 0.05, y + s / 2 + 0.05, z + h, z + h + 0.06, GALV,
         (0.8, 0.8, 0.8))


# ---------------------------------------------------------------- WP4e roof and street clutter

def dormer(mb, x0, x1, yf, rh, slope_t, *, frame_tint=FRAME_WHITE, cheek_tint=WHITE, lead_tint=None,
           height=1.45, bars="1over1", stone_tint=STONE_T):
    """Flat-roofed (lead) box dormer on a front roof slope that rises towards +y.
    x0..x1 = dormer width, yf = its front face line, rh(x, y) = main roof height,
    slope_t = tan(pitch). Painted timber front, tile-hung (slate) cheeks.
    LOD1 ~45 tris, LOD2 6 tris."""
    lod = mb.lod
    # the cap is slate (dark, matte) rather than M_Metal_Dark, which catches the sky as a
    # white top at the game camera; same slot as the main roof, so no extra draw call
    lead_tint = lead_tint or scale_col(cheek_tint, 0.78)
    xc = (x0 + x1) * 0.5
    zb = rh(xc, yf)
    zt = zb + height
    yb = yf + height / slope_t
    fr = Frame((0.0, yf, 0.0), (1, 0, 0))
    wa, wb = x0 + 0.14, x1 - 0.14
    sill, head = zb + 0.16, zt - 0.2
    if lod == 2:
        fquad(mb, fr, x0, x1, zb - 0.1, zt, 0.0, STONE, frame_tint)
        fquad(mb, fr, wa, wb, sill, head, 0.012, GLASS, WHITE, uv="u")
        wbox(mb, x0 - 0.06, x1 + 0.06, yf - 0.08, yb, zt, zt + 0.08, SLATE, lead_tint, skip=("-z", "+y", "-x", "+x"))
        return
    wall_grid(mb, fr, x0, x1, zb - 0.1, zt, [(wa, sill, wb, head)], WOOD, frame_tint)
    sash_window(mb, fr, wa, wb, sill, head, wall_mat=WOOD, wall_tint=frame_tint, frame_tint=frame_tint,
                stone_tint=stone_tint, recess=0.1, lights=1, bars=bars, sill=True, lintel=None,
                sill_mat=WOOD)
    for (x, n) in ((x0, Vector((-1, 0, 0))), (x1, Vector((1, 0, 0)))):
        mb.face([Vector((x, yf, zb - 0.1)), Vector((x, yf, zt)), Vector((x, yb, zt)),
                 Vector((x, yb, zt - 0.1))], SLATE, cheek_tint, n)
    # lead roof with a front fascia (box open at the back where it meets the slope)
    wbox(mb, x0 - 0.07, x1 + 0.07, yf - 0.1, yb, zt, zt + 0.1, SLATE, lead_tint, skip=("-z",))


def rooflight(mb, x0, x1, ya, yb, rh, *, lift=0.05, frame_tint=(0.3, 0.31, 0.33)):
    """Conservation rooflight lying on a roof slope (ya..yb across the slope)."""
    if mb.lod == 2:
        return
    pts = [Vector((x0, ya, rh(x0, ya) + lift)), Vector((x1, ya, rh(x1, ya) + lift)),
           Vector((x1, yb, rh(x1, yb) + lift)), Vector((x0, yb, rh(x0, yb) + lift))]
    mb.face(pts, METAL, frame_tint, ZUP)
    e = 0.07
    gl = [Vector((x0 + e, ya + e, rh(x0 + e, ya + e) + lift + 0.012)), Vector((x1 - e, ya + e, rh(x1 - e, ya + e) + lift + 0.012)),
          Vector((x1 - e, yb - e, rh(x1 - e, yb - e) + lift + 0.012)), Vector((x0 + e, yb - e, rh(x0 + e, yb - e) + lift + 0.012))]
    mb.face(gl, GLASS, WHITE, ZUP, uv="u")
    if mb.lod == 0:
        # upstand edges so the light has a visible thickness
        for (p, q) in ((pts[0], pts[1]), (pts[1], pts[2]), (pts[2], pts[3]), (pts[3], pts[0])):
            mb.face([p - Vector((0, 0, lift)), q - Vector((0, 0, lift)), q, p], METAL, frame_tint,
                    Vector((((p + q) * 0.5 - (pts[0] + pts[2]) * 0.5).x, ((p + q) * 0.5 - (pts[0] + pts[2]) * 0.5).y, 0)))


def sat_dish(mb, base, facing, *, r=0.3, tint=(0.9, 0.9, 0.88)):
    """Satellite dish on a short arm: base = wall/chimney fixing point, facing = view dir."""
    if mb.lod == 2:
        return
    f = Vector(facing).normalized()
    b = Vector(base)
    rim = b + f * 0.32
    segs = 8 if mb.lod == 0 else 6
    cyl(mb, rim - f * 0.09, rim, r * 0.25, segs, STONE, tint, r2=r, cap_a=False, cap_b=True, smooth=mb.lod == 0)
    cyl(mb, b, rim - f * 0.06, 0.025, 4, METAL, (0.5, 0.5, 0.5), cap_b=False, smooth=False)
    if mb.lod == 0:
        cyl(mb, rim, rim + f * 0.28 + Vector((0, 0, -0.06)), 0.012, 4, METAL, (0.5, 0.5, 0.5), smooth=False)


def tv_aerial(mb, x, y, z, *, h=1.3, boom=1.0, ang=0.0, tint=(0.9, 0.9, 0.9), mat=METAL):
    """Yagi TV aerial on a chimney: mast, boom and (LOD0) elements."""
    if mb.lod == 2:
        return
    cyl(mb, (x, y, z), (x, y, z + h), 0.02, 3, mat, tint, cap_b=False, smooth=False)
    d = Vector((math.cos(ang), math.sin(ang), 0.0))
    a = Vector((x, y, z + h - 0.12)) - d * (boom * 0.3)
    b = a + d * boom
    cyl(mb, a, b, 0.014, 3, mat, tint, cap_b=False, smooth=False)
    if mb.lod == 0:
        s = Vector((-d.y, d.x, 0.0))
        for k in range(5):
            c = a + d * (boom * (k + 0.5) / 5)
            ln = 0.42 - 0.05 * k
            cyl(mb, c - s * ln / 2, c + s * ln / 2, 0.006, 3, mat, tint, cap_b=False, smooth=False)


def rooftop_kit(mb, x0, x1, y0, y1, z, seed=1, *, plant=False, hatch=True, units=2, vents=2, light=STONE,
                light_tint=(0.86, 0.87, 0.88), dark=WOOD, dark_tint=(0.2, 0.21, 0.23)):
    """Flat-roof plant: condenser units (galvanised box, dark fan), vent stacks, a roof
    hatch and optionally a brick-free plant/stair housing. Items are laid out on a seeded
    grid inside x0..x1, y0..y1 so they never overhang the roof."""
    import random as _r
    lod = mb.lod
    r = _r.Random(seed)
    if lod == 2:
        if plant:
            wbox(mb, x0, x0 + 2.4, y1 - 2.0, y1, z, z + 2.4, STONE, (0.8, 0.79, 0.77), skip=("-z",))
        return
    slots = []
    W, D = x1 - x0, y1 - y0
    cols = max(1, int(W // 1.4))
    rows = max(1, int(D // 1.3))
    for i in range(cols):
        for j in range(rows):
            slots.append((x0 + (i + 0.5) * W / cols, y0 + (j + 0.5) * D / rows))
    r.shuffle(slots)
    if plant and W > 3.0 and D > 2.6:
        px0, py1 = x0 + 0.2, y1 - 0.2
        wbox(mb, px0, px0 + 2.4, py1 - 2.0, py1, z, z + 2.4, STONE, (0.8, 0.79, 0.77), skip=("-z",))
        wbox(mb, px0 - 0.06, px0 + 2.46, py1 - 2.06, py1 + 0.06, z + 2.4, z + 2.5, dark, scale_col(dark_tint, 1.6), skip=("-z",))
        pfr = Frame((px0 + 2.4, py1 - 2.0, 0.0), (0, 1))
        fquad(mb, pfr, 0.5, 1.4, z, z + 2.05, 0.01, dark, dark_tint)
        slots = [s for s in slots if not (s[0] < px0 + 3.0 and s[1] > py1 - 2.6)]
    for k in range(min(units, len(slots))):
        cx, cy = slots.pop()
        w, d, h = 0.95, 0.5, 0.75
        wbox(mb, cx - w / 2, cx + w / 2, cy - d / 2, cy + d / 2, z, z + h, light, light_tint, skip=("-z",))
        fquad(mb, Frame((cx - w / 2, cy - d / 2, 0.0), (1, 0)), 0.08, w * 0.62, z + 0.1, z + h - 0.1, 0.012,
              dark, dark_tint)
        if lod == 0:
            cyl(mb, (cx + w * 0.18, cy, z + h), (cx + w * 0.18, cy, z + h + 0.03), 0.17, 8, dark, dark_tint)
        wbox(mb, cx - 0.04, cx + 0.04, cy + d / 2, cy + d / 2 + 0.35, z, z + 0.08, dark, dark_tint,
             skip=("-z", "-y"))
    for k in range(min(vents, len(slots))):
        cx, cy = slots.pop()
        cyl(mb, (cx, cy, z), (cx, cy, z + 0.8), 0.07, 6 if lod == 0 else 4, light, scale_col(light_tint, 0.92),
            cap_b=False, smooth=lod == 0, phase=math.pi / 4)
        cyl(mb, (cx, cy, z + 0.8), (cx, cy, z + 0.9), 0.13, 6 if lod == 0 else 4, light, scale_col(light_tint, 0.8),
            cap_a=True, smooth=False, phase=math.pi / 4)
    if hatch and slots:
        cx, cy = slots.pop()
        wbox(mb, cx - 0.45, cx + 0.45, cy - 0.45, cy + 0.45, z, z + 0.28, light, scale_col(light_tint, 0.78), skip=("-z",))


def helipad(mb, cx, cy, z, *, r=3.2, ring_tint=(0.92, 0.9, 0.86), h_tint=(0.95, 0.78, 0.12)):
    """Painted helipad on a flat roof (police_ref_1 HQ): circle ring and an H, as thin
    M_Signage quads just above the roof (no extra slot over the sign already used)."""
    if mb.lod == 2:
        return
    segs = 16 if mb.lod == 0 else 12
    zz = z + 0.012
    w = 0.22
    for i in range(segs):
        a0 = 2 * math.pi * i / segs
        a1 = 2 * math.pi * (i + 1) / segs
        pa = Vector((math.cos(a0), math.sin(a0), 0))
        pb = Vector((math.cos(a1), math.sin(a1), 0))
        c = Vector((cx, cy, zz))
        mb.face([c + pa * (r - w), c + pb * (r - w), c + pb * r, c + pa * r], SIGN, ring_tint, ZUP)
    hw, hh, t = 0.9, 1.3, 0.24
    for (a, b, c_, d) in ((cx - hw, cx - hw + t, cy - hh, cy + hh), (cx + hw - t, cx + hw, cy - hh, cy + hh),
                          (cx - hw + t, cx + hw - t, cy - t / 2, cy + t / 2)):
        mb.face([Vector((a, c_, zz)), Vector((b, c_, zz)), Vector((b, d, zz)), Vector((a, d, zz))], SIGN, h_tint, ZUP)
