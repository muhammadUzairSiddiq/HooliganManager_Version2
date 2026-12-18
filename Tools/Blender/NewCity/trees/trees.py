"""WP6c street trees, bushes, hedges and planters with leaf-card crowns (replaces characters/nature.py output).

  blender.exe -b --factory-startup --python trees.py -- <out folder>
One material slot M_Foliage (atlas from atlas.py); planters add the library box materials.
Vertex colour `Col`, raw bytes: R = sway weight (0 ground, 1 crown top), G = leaf flutter,
B = tint (0.5 neutral, below = deeper green, above = yellower), A = ambient occlusion.
Normals are volume normals (puff + crown direction), not card normals, so the crown shades softly.
LOD2 is made of clump billboards cut to octagons: NewCityCombine shows LOD2 at RTS zoom from above
and reuses it as an opaque shadow caster, where one upright billboard would fail.
"""
import json
import math
import os
import random
import sys

import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "props"))
sys.path.insert(0, os.path.join(HERE, "..", "characters"))
import clib as C  # noqa: E402
import plib as P  # noqa: E402

OUT = sys.argv[sys.argv.index("--") + 1]
REPORT = os.path.join(C.ROOT, "Artifacts", "NewCity", "Art", "trees", "tri_report.json")
FOL = "M_Foliage"
TILE = {"A": (0, .5, .5, 1), "B": (.5, .5, 1, 1), "C": (0, 0, .5, .5), "D": (.65, .012, .988, .36), "bark": (.505, .01, .62, .49)}
UP = Vector((0, 0, 1))
# height, crown radius, crown bottom, trunk radius, puffs, leaf tile, tint centre
TREES = {
    "Tree_Street_Plane": (8.8, 3.1, 2.3, .25, 24, "A", .50),
    "Tree_Street_Lime": (7.4, 2.6, 2.0, .20, 21, "B", .60),
    "Tree_Street_Tall": (10.4, 3.0, 2.7, .27, 27, "A", .40),
    "Tree_Young": (4.9, 1.65, 1.45, .11, 13, "B", .66),
}
BUDGET = {"tree": (2500, 900, 300), "small": (900, 400, 150)}


def clamp(x, a=0.0, b=1.0):
    return max(a, min(b, x))


class Geo:
    def __init__(self):
        self.v, self.f, self.uv, self.col, self.nrm, self.mat = [], [], [], [], [], []

    def poly(self, pts, uvs, cols, nrms, mat=FOL):
        n0 = len(self.v)
        self.v += [tuple(p) for p in pts]
        self.f.append(tuple(range(n0, n0 + len(pts))))
        self.uv += uvs
        self.col += cols
        self.nrm += [tuple(Vector(n).normalized()) for n in nrms]
        self.mat.append(mat)

    def build(self, name):
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.v, [], self.f)
        uv = me.uv_layers.new(name="UVMap")
        col = me.color_attributes.new("Col", "BYTE_COLOR", "CORNER")
        slots = []
        for m in self.mat:
            if m not in slots:
                slots.append(m)
                me.materials.append(bpy.data.materials.get(m) or bpy.data.materials.new(m))
        for p in me.polygons:
            p.use_smooth = True
            p.material_index = slots.index(self.mat[p.index])
        for li, loop in enumerate(me.loops):           # every corner has its own vertex, in order
            uv.data[li].uv = self.uv[loop.vertex_index]
            col.data[li].color_srgb = [clamp(c) for c in self.col[loop.vertex_index]]
        me.normals_split_custom_set([self.nrm[l.vertex_index] for l in me.loops])
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        return ob


def tile_uv(tile, u, v):
    a, b, c, d = TILE[tile]
    return (a + (c - a) * u, b + (d - b) * v)


def tube(g, rings, sides, sway, ao=(.75, 1), v0=0.0, v1=1.0):
    """Bark tube through (centre, radius) rings."""
    n = len(rings)
    frames = []
    for i, (c, r) in enumerate(rings):
        d = (rings[min(i + 1, n - 1)][0] - rings[max(i - 1, 0)][0]).normalized()
        x = d.cross(Vector((.3, 1, .1))).normalized()
        frames.append((c, r, x, d.cross(x).normalized()))
    for i in range(n - 1):
        for k in range(sides):
            pts, uvs, cols, ns = [], [], [], []
            for (j, kk) in ((i, k), (i, k + 1), (i + 1, k + 1), (i + 1, k)):
                c, r, x, y = frames[j]
                a = kk / sides * math.tau
                o = x * math.cos(a) + y * math.sin(a)
                t = j / (n - 1)
                pts.append(c + o * r)
                uvs.append(tile_uv("bark", abs((kk / sides * 2) % 2 - 1), v0 + (v1 - v0) * t))
                cols.append((sway(c.z + o.z * r), 0, .5, ao[0] + (ao[1] - ao[0]) * t))
                ns.append(o)
            g.poly(pts, uvs, cols, ns)


def ico(sub):
    import bmesh
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1)
    out = [[v.co.copy() for v in f.verts] for f in bm.faces]
    bm.free()
    return out


def core(g, c, rad, sub, shade, sway, tint):
    """Dark leafy solid inside the crown, so no sky shows through the cards."""
    for k, tri in enumerate(ico(sub)):
        rnd = random.Random(k)
        u, v, s = rnd.uniform(0, .6), rnd.uniform(0, .6), .4
        pts = [c + Vector((p.x * rad.x, p.y * rad.y, p.z * rad.z)) for p in tri]
        g.poly(pts, [tile_uv("D", u, v), tile_uv("D", u + s, v), tile_uv("D", u + s / 2, v + s)],
               [(sway(p.z), 0, tint, shade * (.75 + .25 * t.z)) for p, t in zip(pts, tri)], tri)


def fib(n, seed=0.0):
    for i in range(n):
        z = 1 - 2 * (i + .5) / n
        a = (i + seed) * 2.39996
        r = math.sqrt(1 - z * z)
        yield Vector((r * math.cos(a), r * math.sin(a), z))


def card(g, p, n, half, tile, rnd, shade, flutter, cut=0.0):
    """Square (cut = 0) or octagon card at p facing n; shade(q) -> (normal, sway, tint, ao)."""
    x = n.cross(UP if abs(n.z) < .95 else Vector((1, 0, 0))).normalized()
    y = n.cross(x).normalized()
    a = rnd.uniform(0, math.tau)
    x, y = x * math.cos(a) + y * math.sin(a), y * math.cos(a) - x * math.sin(a)
    k = 1 - cut
    cs = [(-1, -1), (1, -1), (1, 1), (-1, 1)] if not cut else \
        [(-k, -1), (k, -1), (1, -k), (1, k), (k, 1), (-k, 1), (-1, k), (-1, -k)]
    pts = [p + (x * i + y * j) * half for i, j in cs]
    sh = [shade(q) for q in pts]
    g.poly(pts, [tile_uv(tile, .5 + .5 * i, .5 + .5 * j) for i, j in cs],
           [(s[1], flutter * rnd.uniform(.5, 1), s[2], s[3]) for s in sh], [s[0] for s in sh])


def crown_puffs(rnd, c, rad, n):
    """Overlapping puffs on an egg: fuller low down, one cap on top."""
    puffs = [(c + Vector((rad.x * .1, 0, rad.z * .64)), rad.x * .40)]
    for i, d in enumerate(fib(n - 1, rnd.random())):
        taper = 1 - .22 * max(0, d.z)
        pr = rad.x * rnd.uniform(.30, .43)
        q = Vector((d.x * rad.x * taper, d.y * rad.y * taper, d.z * rad.z))
        puffs.append((c + q * (1 - pr / rad.x * rnd.uniform(.62, 1.12)), pr))
    return puffs


def foliage(g, rnd, c, rad, puffs, lod, tile, tint, sway, per, size, floor=-9):
    zlo, zhi = c.z - rad.z, c.z + rad.z
    tints = [clamp(tint + rnd.uniform(-.22, .22)) for _ in puffs]
    count = 0
    for k, (pc, pr) in enumerate(puffs):
        def shade(q, pc=pc, pr=pr, k=k):
            e = Vector(((q.x - c.x) / rad.x, (q.y - c.y) / rad.y, (q.z - c.z) / rad.z))
            pn, en = (q - pc) / pr, e
            n = (pn * .90 + en * .35 + UP * .20)
            gap = min([(q - oc).length / orr for j, (oc, orr) in enumerate(puffs) if j != k] or [2])
            h = clamp((q.z - zlo) / (zhi - zlo))
            ao = clamp(.12 + .88 * clamp((e.length - .45) / .50)) * (.50 + .50 * h) * (.50 + .50 * clamp(pn.z * .75 + .55))
            ao *= .40 + .60 * clamp((gap - .70) / .55)                     # dark gaps between puffs
            return n, sway(q.z), clamp(tints[k] + .16 * (h - .5)), ao ** 1.35
        if lod == 2:
            d = (pc - c)
            d = Vector((d.x / rad.x, d.y / rad.y, d.z / rad.z * 1.0))
            d = (d.normalized() if d.length > .05 else UP)
            if d.z > -.75 and k < 20:                                      # sides lean back: the game looks down on them
                card(g, pc + d * pr * .25, (d + UP * .75).normalized(), pr * 1.5, "C", rnd, shade, .3, cut=.42)
            continue
        for i, d in enumerate(fib(per, k * .37)):
            q = pc + d * pr * .80
            e = Vector(((q.x - c.x) / rad.x, (q.y - c.y) / rad.y, (q.z - c.z) / rad.z)).length
            if e < .50 or q.z - size * pr * .9 < floor or any(j != k and (q - oc).length < orr * .72 for j, (oc, orr) in enumerate(puffs)):
                continue                                                   # buried in the crown
            jitter = Vector((rnd.gauss(0, 1), rnd.gauss(0, 1), rnd.gauss(0, 1))) * .30
            n = (d + jitter).normalized()
            if i % 4 == 3:                                                 # spiky silhouette
                n = d.cross(jitter + Vector((.1, .2, .3))).normalized()
                q = q + d * pr * .16
            card(g, q, n, size * pr * rnd.uniform(.88, 1.12), tile, rnd, shade, 1.0)
            count += 1
    return count


def finish(root, name, lods, kind, report):
    tris = []
    for lod, g in enumerate(lods):
        o = g.build(f"{name}_LOD{lod}")
        P.parent_keep(o, root)
        tris.append(C.tri_count(o))
    P.export_fbx(root, os.path.join(OUT, name + ".fbx"))
    report[name] = tris
    print("TREE", name, tris, "OVER" if any(t > b for t, b in zip(tris, BUDGET[kind])) else "ok", flush=True)


def tree(name, report):
    height, cr, bottom, tr, n, tile, tint = TREES[name]
    C.reset(30)
    root = P.make_empty(name, Matrix.Identity(3))
    c = Vector((0, 0, (height + bottom) / 2))
    rad = Vector((cr, cr, (height - bottom) / 2))

    def sway(z):
        return clamp((z - .5) / height) ** 1.3
    lods = []
    for lod in range(3):
        rnd = random.Random(name)
        puffs = crown_puffs(rnd, c, rad, n)
        g = Geo()
        fork = Vector((.05, -.04, bottom + rad.z * .25))
        rings = [(Vector((0, 0, 0)), tr * 1.5), (Vector((0, 0, .35)), tr * 1.05), (Vector((.04, .03, bottom * .6)), tr * .9), (fork, tr * .62)]
        tube(g, rings if lod == 0 else [rings[0], rings[1], rings[3]] if lod == 1 else [rings[0], rings[3]], (9, 6, 4)[lod], sway)
        if lod < 2:
            low = sorted(puffs[1:], key=lambda p: abs(p[0].z - (c.z - rad.z * .15)))[:(7, 4)[lod]]
            for pc, _ in low:
                s = Vector((0, 0, bottom * .82))
                m = s.lerp(pc, .5) + UP * .12 * cr
                tube(g, [(s, tr * .42), (m, tr * .28), (pc, tr * .12)] if lod == 0 else [(s, tr * .42), (pc, tr * .15)], (5, 3)[lod], sway, (.6, .35), .2, .9)
        core(g, c + UP * rad.z * .04, rad * (.64, .66, .78)[lod], (2, 2, 1)[lod], (.16, .16, .30)[lod], sway, clamp(tint - .2))
        foliage(g, rnd, c, rad, puffs, lod, tile, tint, sway, (52, 18, 0)[lod], (.74, 1.10, 0)[lod])
        lods.append(g)
    finish(root, name, lods, "tree", report)


def blob(g, rnd, c, rad, lod, n, tile, tint, per, size, sway):
    """Small round shrub or lollipop crown."""
    puffs = crown_puffs(rnd, c, rad, n)
    core(g, c, rad * (.70, .70, .80)[lod], 1, .28, sway, clamp(tint - .15))
    foliage(g, rnd, c, rad, puffs, lod, tile, tint, sway, per, size, floor=0)


def box(g, c, s, mat, rgb, uvscale=.5):
    col = (rgb[0] / 255, rgb[1] / 255, rgb[2] / 255)
    for ax in range(3):
        for sg in (-1, 1):
            if ax == 2 and sg < 0:
                continue
            n = Vector((0, 0, 0)); n[ax] = sg
            u, v = Vector((0, 0, 0)), Vector((0, 0, 0))
            u[(ax + 1) % 3], v[(ax + 2) % 3] = sg, 1
            q = [Vector(c) + Vector(((n[i] + u[i] * a + v[i] * b) * s[i] / 2 for i in range(3))) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
            uv = [((p[(ax + 1) % 3]) * uvscale, (p[(ax + 2) % 3]) * uvscale) for p in q]
            g.poly(q, uv, [(*col, .7 if p.z < .05 else 1) for p in q], [n] * 4, mat)


def small(name, fn, report):
    C.reset(30)
    root = P.make_empty(name, Matrix.Identity(3))
    lods = []
    for lod in range(3):
        g = Geo()
        fn(g, lod, random.Random(name))
        g.v = [(x, y, max(z, 0.0)) for x, y, z in g.v]                     # nothing sinks into the ground
        lods.append(g)
    finish(root, name, lods, "small", report)


def sway_low(top):
    return lambda z: .25 * clamp(z / top)


def bush(g, lod, rnd):
    blob(g, rnd, Vector((0, 0, .58)), Vector((.88, .88, .62)), lod, (9, 8, 8)[lod], "B", .48, (26, 13, 0)[lod], (.80, 1.1, 0)[lod], sway_low(1.2))


def hedge(g, lod, rnd):
    """2.0 x 0.8 x 1.0 m, tiles end to end along X (the cards stay inside the ends)."""
    sw = sway_low(1.6)
    hx, hy, h = 1.0, .34, .93
    for n, o, u, v, su, sv in ((Vector((0, -1, 0)), Vector((0, -hy, h / 2)), Vector((1, 0, 0)), UP, hx, h / 2),
                               (Vector((0, 1, 0)), Vector((0, hy, h / 2)), Vector((-1, 0, 0)), UP, hx, h / 2),
                               (UP, Vector((0, 0, h)), Vector((1, 0, 0)), Vector((0, 1, 0)), hx, hy),
                               (Vector((1, 0, 0)), Vector((hx, 0, h / 2)), Vector((0, 1, 0)), UP, hy, h / 2),
                               (Vector((-1, 0, 0)), Vector((-hx, 0, h / 2)), Vector((0, -1, 0)), UP, hy, h / 2)):
        q = [o + u * su * a + v * sv * b for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        asp = sv / su if su > sv else 1
        w = 1 if su > .5 else .4
        g.poly(q, [tile_uv("D", a * w, b * w * asp) for a, b in ((0, 0), (1, 0), (1, 1), (0, 1))],
               [(sw(p.z), 0, .42, .45 + .5 * p.z) for p in q], [n * .8 + UP * .35 + Vector((0, p.y, 0)) for p in q])
    if lod == 2:
        return

    def shade(q):
        return Vector((0, q.y * 1.6, (q.z - .45) * 1.2 + .25)), sw(q.z), clamp(.45 + .12 * q.z), clamp(.42 + .58 * q.z)
    nx = (9, 5)[lod]
    half = (.21, .30)[lod]
    for i in range(nx):
        x = -hx + half * .9 + (2 * hx - 1.8 * half) * i / (nx - 1)
        for y, z, n in [(s * hy, zz, Vector((0, s, .25))) for s in (-1, 1) for zz in ((.22, .5, .8) if lod == 0 else (.33, .72))] + \
                [(yy, h + .02, Vector((0, yy, 1))) for yy in ((-.22, 0, .22) if lod == 0 else (-.16, .16))]:
            j = Vector((rnd.gauss(0, .25), rnd.gauss(0, .25), rnd.gauss(0, .25)))
            card(g, Vector((x + rnd.uniform(-.04, .04), y, z)), (n + j).normalized(), half * rnd.uniform(.9, 1.1), "B", rnd, shade, .5)


def planter(g, w, d, h, mat, rgb, lod):
    t = .08
    if lod < 2:
        for cx, cy, sx, sy in ((0, -d / 2 + t / 2, w, t), (0, d / 2 - t / 2, w, t), (-w / 2 + t / 2, 0, t, d - 2 * t), (w / 2 - t / 2, 0, t, d - 2 * t)):
            box(g, (cx, cy, h / 2), (sx, sy, h), mat, rgb)
    else:
        box(g, (0, 0, h / 2), (w, d, h), mat, rgb)
    if lod < 2:
        box(g, (0, 0, h - .07), (w - 2 * t, d - 2 * t, .04), "M_Sand", (74, 58, 42))


def planter_tree(g, lod, rnd):
    planter(g, 1.4, 1.4, .6, "M_Concrete", (176, 172, 164), lod)
    sw = sway_low(3.8)
    tube(g, [(Vector((0, 0, .5)), .08), (Vector((.02, 0, 2.2)), .05)], (6, 4, 3)[lod], sw)
    blob(g, rnd, Vector((0, 0, 2.65)), Vector((1.0, 1.0, 1.05)), lod, (8, 7, 7)[lod], "B", .62, (22, 11, 0)[lod], (.76, 1.08, 0)[lod], sw)


def planter_bush(g, lod, rnd):
    planter(g, 2.4, .8, .55, "M_Wood_Paint", (120, 84, 52), lod)
    for x, t in ((-.62, .42), (.02, .6), (.64, .48)):
        blob(g, rnd, Vector((x, 0, .78)), Vector((.46, .42, .42)), lod, (5, 4, 3)[lod], "B", t, (12, 6, 0)[lod], (.9, 1.25, 0)[lod], sway_low(1.4))


os.makedirs(OUT, exist_ok=True)
rep = {}
for nm in TREES:
    tree(nm, rep)
for nm, f in (("Bush_Round", bush), ("Hedge_Block", hedge), ("Planter_Tree", planter_tree), ("Planter_Bush", planter_bush)):
    small(nm, f, rep)
with open(REPORT, "w", encoding="utf-8") as f:
    json.dump(rep, f, indent=1)
