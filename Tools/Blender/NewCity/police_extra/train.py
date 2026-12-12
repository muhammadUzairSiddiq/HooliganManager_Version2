"""Regional 2-car diesel unit for the A4 platforms (WP10 open item).

  blender.exe -b --factory-startup --python Tools/Blender/NewCity/police_extra/train.py
Output: Assets/NewCity/Art/Models/PoliceExtra/Train_Regional_2Car.fbx (LOD0/1/2 children).

Two identical driving cars back to back, 23 m bodies, 2.74 m wide, 3.97 m tall over the rail. Generic
regional livery (maroon, cream stripe and doors, black window band, yellow cab fronts): no real
operator's colours or marks. All paint comes from the plain swatches of the shared vehicle atlas
(M_Livery_Police; vertex tint is off on that material, so colour = swatch), lamps on M_Emissive_Lights.

Build frame = prop frame (x along the track, z up) with plib.PROP_ROT, so the unit runs along Unity +X
like Station_RailStraight_10m. Pivot: track centreline at ground level, at the coupling between the
cars; wheels stand on the 0.18 m rail top. Track 1: (X, 0, 17.45), track 2: (X, 0, 21.45).
"""
import json
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "props"))
import livery as LV  # noqa: E402
import plib as P  # noqa: E402
from mathutils import Vector  # noqa: E402

NAME = "Train_Regional_2Car"
OUT = os.path.join(P.MODELS, "PoliceExtra")
ART = os.path.join(P.ROOT, "Artifacts", "NewCity", "Art", "police_extra")
BUDGET = (12000, 4000, 1000)   # two vehicles (Art_Kit_Spec: 6000 / 2000 / 500 each)
L = 23.0                       # body length per car (inner end x 0, cab end x L)
GAP = 0.3                      # half gap between the coupled cars
RAIL = 0.18
GH = 0.7525                    # rail centre from the track centreline
LIV, LIGHT = P.LIVERY, P.LIGHT

# body levels: z, half width, cab set-back from x = L, plan corner radius at the cab end
LEVELS = {
    0: [(1.23, 1.33, 0.00, 0.35), (1.36, 1.37, 0.00, 0.35), (2.15, 1.37, 0.01, 0.36), (2.25, 1.37, 0.02, 0.36),
        (3.05, 1.325, 0.31, 0.39), (3.25, 1.31, 0.38, 0.40), (3.62, 1.18, 0.70, 0.45), (3.85, 0.85, 0.95, 0.50),
        (3.97, 0.35, 1.10, 0.30)],
    1: [(1.23, 1.33, 0.00, 0.35), (2.15, 1.37, 0.01, 0.36), (2.25, 1.37, 0.02, 0.36), (3.05, 1.325, 0.31, 0.39),
        (3.25, 1.31, 0.38, 0.40), (3.62, 1.18, 0.70, 0.45), (3.97, 0.45, 1.10, 0.35)],
    2: [(1.23, 1.35, 0.00, 0.35), (2.25, 1.37, 0.02, 0.36), (3.05, 1.325, 0.31, 0.39), (3.62, 1.18, 0.70, 0.45),
        (3.97, 0.45, 1.10, 0.35)],
}
ARC = {0: 4, 1: 2, 2: 1}
DOORS = [(1.2, 2.3), (L - 3.9, L - 2.8)]
PANES = [(3.425 + i * 1.85, 3.425 + i * 1.85 + 1.6) for i in range(8)]
CABWIN = (L - 2.5, L - 1.75)


def sw(name):
    return LV.sw(name)


def U(name):
    s = LV.sw(name)
    return lambda p: s


def face(mb, pts, name, n=None, mat=LIV, tint=P.WHITE):
    if mat == LIV:
        mb.face(pts, mat, tint, n, [sw(name)] * len(pts))
    else:
        mb.face(pts, mat, tint, n, "u")


def xbreaks(lod):
    if lod == 0:
        xs = [x for d in DOORS for x in (d[0], d[0] + 0.18, d[1] - 0.18, d[1])]
        xs += [x for p in PANES for x in p] + list(CABWIN)
    elif lod == 1:
        xs = [x for d in DOORS for x in d] + [PANES[0][0], PANES[-1][1]] + list(CABWIN)
    else:
        xs = [x for d in DOORS for x in d]
    return sorted(xs)


def ring(lv, xs, na):
    """Plan outline at one level, with a tag per point for the segment that starts there."""
    z, w, sb, r = lv
    xf = L - sb
    pts, tags = [(0.0, -w)], ["side"]
    for x in xs:
        pts.append((x, -w))
        tags.append("side")
    cx = xf - r
    for k in range(na + 1):           # right corner, -90 -> 0 deg
        a = -math.pi / 2 + (math.pi / 2) * k / na
        pts.append((cx + r * math.cos(a), -w + r + r * math.sin(a)))
        tags.append("arc" if k < na else "front")
    for k in range(na + 1):           # left corner, 0 -> 90 deg
        a = (math.pi / 2) * k / na
        pts.append((cx + r * math.cos(a), w - r + r * math.sin(a)))
        tags.append("arc")
    tags[-1] = "side"
    for x in reversed(xs):
        pts.append((x, w))
        tags.append("side")
    pts.append((0.0, w))
    tags.append("end")
    return [Vector((x, y, z)) for x, y in pts], tags


def in_any(x, ranges, pad=0.0):
    return any(a - 1e-4 + pad <= x <= b + 1e-4 - pad for a, b in ranges)


def side_cell(lod, xm, z0):
    door = in_any(xm, DOORS)
    if z0 < 2.14:
        return "cream" if door else "maroon"
    if z0 < 2.24:
        return "cream"
    if z0 < 3.04:
        if door:
            return "glass" if (lod > 0 or in_any(xm, DOORS, 0.18)) else "cream"
        if lod == 2:
            return "glass" if DOORS[0][1] < xm < DOORS[1][0] else "black"
        if in_any(xm, PANES) or in_any(xm, [CABWIN]) or (lod == 1 and PANES[0][0] < xm < PANES[-1][1]):
            return "glass"
        return "black"
    if z0 < 3.24:
        return "cream" if door else "maroon"
    return "grey"


def front_cell(tag, z0, z1):
    if z1 < 1.4:
        return "black"
    if z0 < 2.24:
        return "yellow"
    if z0 < 3.04:
        return "glass" if tag == "front" else "black"
    if z0 < 3.24:
        return "black"
    return "grey"


def body(mb, lod):
    xs = xbreaks(lod)
    rings = [ring(lv, xs, ARC[lod]) for lv in LEVELS[lod]]
    for i in range(len(rings) - 1):
        (ra, tags), (rb, _) = rings[i], rings[i + 1]
        z0, z1 = LEVELS[lod][i][0], LEVELS[lod][i + 1][0]
        n = len(ra)
        for k in range(n):
            j = (k + 1) % n
            quad = [ra[k], ra[j], rb[j], rb[k]]
            tag = tags[k]
            if tag == "end":
                name = "black"
            elif tag == "side":
                name = side_cell(lod, (ra[k].x + ra[j].x) / 2, z0)
            else:
                name = front_cell(tag, z0, z1)
            mid = (ra[k] + ra[j]) / 2
            out = Vector((mid.x - L / 2, mid.y, 0)) if tag != "end" else Vector((-1, 0, 0))
            face(mb, quad, name, n=out)
    face(mb, list(rings[-1][0]), "grey", n=(0, 0, 1))
    face(mb, list(rings[0][0]), "under", n=(0, 0, -1))
    # destination display over the windscreen (bus blind strip of the atlas)
    if lod < 2:
        (z0, _, s0, _), (z1, _, s1, _) = [lv for lv in LEVELS[lod] if lv[0] in (3.05, 3.25)]
        u0, v0, u1, v1 = LV.REG["dest"]
        q = [Vector((L - s0 + 0.012, -0.55, z0 + 0.03)), Vector((L - s0 + 0.012, 0.55, z0 + 0.03)),
             Vector((L - s1 + 0.012, 0.55, z1 - 0.03)), Vector((L - s1 + 0.012, -0.55, z1 - 0.03))]
        mb.face(q, LIV, P.WHITE, (1, 0, 0.3), [(u0, v0), (u1, v0), (u1, v1), (u0, v1)])


def front_gear(mb, lod):
    xf = L
    P.box(mb, xf - 0.4, xf - 0.02, -1.15, 1.15, 0.78, 1.23, LIV, uv=U("black"), skip=("+z",))
    if lod < 2:
        P.box(mb, xf - 0.02, xf + 0.42, -0.18, 0.18, 0.86, 1.06, LIV, uv=U("darkgrey"))
        P.box(mb, xf + 0.42, xf + 0.5, -0.24, 0.24, 0.82, 1.10, LIV, uv=U("black"))
    for s in (-1, 1):
        # lamp clusters: housing, headlight (white), tail light (red)
        if lod < 2:
            y0, y1 = sorted((s * 0.70, s * 1.16))
            P.box(mb, xf - 0.02, xf + 0.02, y0, y1, 1.46, 1.72, LIV, uv=U("black"), skip=("-x",))
        y0, y1 = sorted((s * 0.76, s * 0.98))
        face(mb, [Vector((xf + 0.025, y0, 1.52)), Vector((xf + 0.025, y1, 1.52)), Vector((xf + 0.025, y1, 1.66)),
                  Vector((xf + 0.025, y0, 1.66))], None, n=(1, 0, 0), mat=LIGHT, tint=P.L_WARM)
        y0, y1 = sorted((s * 1.02, s * 1.12))
        face(mb, [Vector((xf + 0.025, y0, 1.54)), Vector((xf + 0.025, y1, 1.54)), Vector((xf + 0.025, y1, 1.64)),
                  Vector((xf + 0.025, y0, 1.64))], None, n=(1, 0, 0), mat=LIGHT, tint=P.L_RED)


def bogies(mb, lod):
    for bx in (3.4, L - 3.4):
        if lod == 2:
            P.box(mb, bx - 1.5, bx + 1.5, -1.0, 1.0, 0.3, 0.9, LIV, uv=U("under"), skip=("-z",))
            continue
        segs = (12, 8)[lod]
        for ax in (bx - 1.3, bx + 1.3):
            for s in (-1, 1):
                P.cyl(mb, (ax, s * (GH - 0.07), RAIL + 0.42), (ax, s * (GH + 0.06), RAIL + 0.42), 0.42, segs, LIV,
                      uv=[sw("darkgrey")], cap_b=True)
            if lod == 0:
                P.cyl(mb, (ax, -(GH - 0.07), RAIL + 0.42), (ax, GH - 0.07, RAIL + 0.42), 0.07, 6, LIV,
                      uv=[sw("under")], cap_b=False)
        for s in (-1, 1):
            y0, y1 = sorted((s * 0.86, s * 0.98))
            P.box(mb, bx - 1.65, bx + 1.65, y0, y1, 0.48, 0.84, LIV, uv=U("under"), skip=("-z",))
            if lod == 0:
                for ax in (bx - 1.3, bx + 1.3):
                    y2, y3 = sorted((s * 0.98, s * 1.06))
                    P.box(mb, ax - 0.16, ax + 0.16, y2, y3, 0.46, 0.74, LIV, uv=U("black"), skip=("-z",))
                P.cyl(mb, (bx, s * 0.92, 0.84), (bx, s * 0.92, 1.23), 0.11, 6, LIV, uv=[sw("darkgrey")],
                      cap_b=False)
        P.box(mb, bx - 0.3, bx + 0.3, -0.86, 0.86, 0.6, 0.84, LIV, uv=U("under"), skip=("-z",))


def underframe(mb, lod):
    if lod == 2:
        P.box(mb, 5.4, L - 5.4, -1.1, 1.1, 0.7, 1.23, LIV, uv=U("under"), skip=("+z",))
        return
    for x0, x1, y0, y1, z0, nm in ((5.4, 9.2, -1.15, 1.15, 0.66, "under"), (9.6, 13.8, -1.05, 1.05, 0.74, "darkgrey"),
                                   (14.2, 17.6, -1.15, 1.15, 0.62, "under")):
        P.box(mb, x0, x1, y0, y1, z0, 1.23, LIV, uv=U(nm), skip=("+z",))
    if lod == 0:  # fuel tank and step boards under the doors
        P.cyl(mb, (10.0, 0, 0.82), (13.4, 0, 0.82), 0.3, 8, LIV, uv=[sw("black")], cap_a=True)
        for d0, d1 in DOORS:
            for s in (-1, 1):
                y0, y1 = sorted((s * 1.2, s * 1.42))
                P.box(mb, d0 + 0.05, d1 - 0.05, y0, y1, 1.08, 1.13, LIV, uv=U("darkgrey"))


def roof(mb, lod):
    if lod == 2:
        return
    P.cyl(mb, (3.0, 0.45, 3.85), (3.0, 0.45, 4.22), 0.09, 8 if lod == 0 else 6, LIV, uv=[sw("black")])
    for x in ((6.5, 10.5, 14.5) if lod == 0 else (10.5,)):
        P.box(mb, x - 0.6, x + 0.6, -0.32, 0.32, 3.9, 4.04, LIV, uv=U("grey"), skip=("-z",))


def car(lod):
    mb = P.MB()
    body(mb, lod)
    front_gear(mb, lod)
    bogies(mb, lod)
    underframe(mb, lod)
    roof(mb, lod)
    return mb


def unit(lod):
    a = car(lod)
    mb = a.transformed(lambda p: (p.x + GAP, p.y, p.z))
    mb.extend(a.transformed(lambda p: (-(p.x + GAP), -p.y, p.z)))   # second car turned 180 deg
    if lod < 2:  # gangway bellows and coupler between the cars
        P.box(mb, -GAP - 0.02, GAP + 0.02, -0.55, 0.55, 1.4, 3.3, LIV, uv=U("rubber"), skip=("-z",))
        P.box(mb, -GAP - 0.02, GAP + 0.02, -0.15, 0.15, 0.86, 1.06, LIV, uv=U("darkgrey"))
    return mb


def main():
    P.clear_scene()
    rot = P.PROP_ROT
    root = P.make_empty(NAME, rot)
    tris = []
    for lod in (0, 1, 2):
        o = P.make_object(unit(lod), "%s_LOD%d" % (NAME, lod), rot, rays=(10, 8, 6)[lod], ao_dist=1.5)
        P.parent_keep(o, root)
        tris.append(P.tri_count(o))
    P.export_fbx(root, os.path.join(OUT, NAME + ".fbx"))
    os.makedirs(ART, exist_ok=True)
    rep = os.path.join(ART, "tri_report.json")
    data = json.load(open(rep)) if os.path.exists(rep) else {}
    data[NAME] = {"lods": tris, "budget": BUDGET, "within": all(t <= b for t, b in zip(tris, BUDGET)),
                  "size_m": [round(2 * (L + GAP), 2), 2.74, 3.97 + RAIL], "materials": [LIV, LIGHT]}
    json.dump(data, open(rep, "w"), indent=1)
    print("TRAIN", NAME, tris, "budget", BUDGET, flush=True)


main()
