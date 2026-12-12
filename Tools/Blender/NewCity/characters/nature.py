"""WP6 street trees, bushes and planters from Quaternius "Stylized Nature MegaKit" (CC0).

  blender.exe -b --factory-startup --python nature.py
Trunks and branches come from the downloaded trees (decimated per LOD). The alpha-card leaves are
replaced by solid leaf clumps placed on k-means clusters of the cards: no alpha test (cheap on mobile,
matches the flat city style) and one library material each: bark M_Concrete, leaves M_Grass, planters
M_Concrete / M_Wood_Paint, soil M_Sand — all vertex tinted (`Col`, A = AO).
Output: Assets/NewCity/Art/Models/Nature/<Name>.fbx with <Name>_LOD0/1/2 (WP5 static conventions).
"""
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "..", "props"))
import clib as C  # noqa: E402
import plib as P  # noqa: E402

LOG = os.path.join(C.ART, "tri_counts_nature.txt")
BARK, LEAF, BOX, WOOD, SOIL = "M_Concrete", "M_Grass", "M_Concrete", "M_Wood_Paint", "M_Sand"
# name: (source, target height m, clumps per LOD, bark ratio per LOD, leaf greens)
TREES = {
    "Tree_Street_Plane": ("CommonTree_1", 10.5, (16, 7, 4), (0.2, 0.09, 0.02), ((74, 104, 46), (92, 122, 56))),
    "Tree_Street_Lime": ("CommonTree_3", 9.0, (14, 7, 4), (0.5, 0.15, 0.04), ((86, 120, 52), (104, 136, 60))),
    "Tree_Street_Tall": ("CommonTree_2", 12.0, (16, 7, 4), (0.24, 0.12, 0.03), ((70, 98, 44), (88, 116, 52))),
    "Tree_Young": ("CommonTree_5", 5.5, (9, 5, 3), (0.4, 0.12, 0.04), ((92, 128, 58), (110, 142, 66))),
}
BUDGET = {"tree": (2500, 900, 300), "small": (900, 300, 100)}


def kmeans(points, k, iters=12, seed=3):
    rnd = random.Random(seed)
    cent = rnd.sample(points, min(k, len(points)))
    for _ in range(iters):
        groups = [[] for _ in cent]
        for p in points:
            i = min(range(len(cent)), key=lambda j: (p - cent[j]).length_squared)
            groups[i].append(p)
        cent = [sum(g, Vector()) / len(g) if g else cent[i] for i, g in enumerate(groups)]
    return [(c, g) for c, g in zip(cent, groups) if g]


def metric_uv(me):
    uv = me.uv_layers.new(name="UVMap")
    for p in me.polygons:
        n = p.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        for li in p.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            a, b = [(co.y, co.z), (co.x, co.z), (co.x, co.y)][ax]
            uv.data[li].uv = (a * 0.5, b * 0.5)


def shade(me, rgb_of_face):
    """Vertex colour: tint per face, A = cheap AO from facing (down-facing darker) and height."""
    col = me.color_attributes.new("Col", "BYTE_COLOR", "CORNER")
    for p in me.polygons:
        r, g, b = rgb_of_face(p)
        a = 0.55 + 0.45 * (p.normal.z + 1) / 2
        for li in p.loop_indices:
            col.data[li].color_srgb = (r / 255, g / 255, b / 255, a)


def finish(obj, mat_of_face, mats):
    me = obj.data
    me.materials.clear()
    for m in mats:
        me.materials.append(C.get_mat(m))
    for p in me.polygons:
        p.material_index = mats.index(mat_of_face(p))
    metric_uv(me)


def leaf_clumps(bm, clusters, card_r, sub, rnd, squash=0.8):
    for c, g in clusters:
        spread = math.sqrt(sum((p - c).length_squared for p in g) / len(g))
        r = max(0.5, spread * 0.85 + card_r)
        start = len(bm.verts)
        C.bm_ico(bm, c, r, sub=sub, scale=(1.0, 1.0, squash))
        for v in bm.verts[start:] if hasattr(bm.verts, "__getitem__") else []:
            pass
    bm.verts.ensure_lookup_table()
    for v in bm.verts:
        v.co += Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-1, 1))) * 0.08 * (1 + sub)


def keep_islands(obj, n):
    """Keeps the n largest connected face islands (trunk and main limbs), drops twigs."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    seen, islands = set(), []
    for f in bm.faces:
        if f.index in seen:
            continue
        stack, isl = [f], []
        seen.add(f.index)
        while stack:
            g = stack.pop()
            isl.append(g)
            for e in g.edges:
                for h in e.link_faces:
                    if h.index not in seen:
                        seen.add(h.index)
                        stack.append(h)
        islands.append(isl)
    islands.sort(key=lambda isl: -sum(f.calc_area() for f in isl))
    drop = [f for isl in islands[n:] for f in isl]
    bmesh.ops.delete(bm, geom=drop, context="FACES")
    bm.to_mesh(obj.data)
    bm.free()


def build_tree(name, src, height, clumps, ratios, greens):
    C.reset(30)
    objs = C.import_gltf(os.path.join(C.SNM, src + ".gltf"))
    tree = next(o for o in objs if o.type == "MESH")
    for o in objs:
        if o is not tree:
            bpy.data.objects.remove(o, do_unlink=True)
    with C.override(tree):
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    me = tree.data
    zmin = min(v.co.z for v in me.vertices)
    s = height / (max(v.co.z for v in me.vertices) - zmin)
    me.transform(Matrix.Translation((0, 0, -zmin * s)) @ Matrix.Diagonal((s, s, s, 1)))
    leaf_idx = next(i for i, m in enumerate(me.materials) if m and "Leaves" in m.name)
    cards = [p.center.copy() for p in me.polygons if p.material_index == leaf_idx]
    card_r = math.sqrt(sum(p.area for p in me.polygons if p.material_index == leaf_idx) / max(1, len(cards))) * 0.45
    # bark only
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.material_index == leaf_idx], context="FACES")
    bm.to_mesh(me)
    bm.free()
    C.clean_mesh(tree, keep_uv=False)
    root = P.make_empty(name, Matrix.Identity(3))
    tris = []
    rnd = random.Random(len(name))
    base = [v.co for v in tree.data.vertices if v.co.z < 0.6]
    trunk_r = max(0.12, max(math.hypot(v.x, v.y) for v in base) * 0.8) if base else 0.2
    crown = min(p.z for p in cards)
    for lod in range(3):
        cl = kmeans(cards, clumps[lod])
        bm = bmesh.new()
        top = crown * 0.9
        C.bm_cyl(bm, (0, 0, top / 2), trunk_r, top, (8, 6, 5)[lod], r2=trunk_r * 0.65, cap=lod == 0)
        if lod < 2:
            fork = Vector((0, 0, top * 0.92))
            for c, _ in cl:
                d = c - fork
                if d.length < 0.4:
                    continue
                rot = Vector((0, 0, 1)).rotation_difference(d).to_matrix()
                C.bm_cyl(bm, fork + d * 0.4, trunk_r * 0.45, d.length * 0.8, (5, 4)[lod], r2=trunk_r * 0.2,
                         rot=rot, cap=False)
        bark = C.mesh_from_bmesh(bm, f"{name}_bark{lod}")
        bm = bmesh.new()
        leaf_clumps(bm, cl, card_r, (2, 2, 1)[lod], rnd)
        leaves = C.mesh_from_bmesh(bm, f"{name}_leaf{lod}")
        g0, g1 = greens
        shade(leaves.data, lambda p: g0 if (int(p.center.x * 3 + p.center.y * 5 + p.center.z * 7) % 3) else g1)
        shade(bark.data, lambda p: (112, 106, 92))
        finish(leaves, lambda p: LEAF, [BARK, LEAF])
        finish(bark, lambda p: BARK, [BARK, LEAF])
        m = C.join([bark, leaves], f"{name}_LOD{lod}")
        for p in m.data.polygons:
            p.use_smooth = False
        P.parent_keep(m, root)
        tris.append(C.tri_count(m))
    bpy.data.objects.remove(tree, do_unlink=True)
    P.export_fbx(root, os.path.join(C.NATURE_OUT, name + ".fbx"))
    over = any(t > b for t, b in zip(tris, BUDGET["tree"]))
    C.log_line(LOG, f"{name}\tLOD0 {tris[0]}\tLOD1 {tris[1]}\tLOD2 {tris[2]}\theight {height} m"
                    + ("\tOVER BUDGET" if over else ""))


def bush_parts(bm, c, size, sub, rnd, n):
    cl = []
    for i in range(n):
        a = i / n * math.tau + rnd.uniform(-0.3, 0.3)
        off = Vector((math.cos(a), math.sin(a), 0)) * size * 0.28 if n > 1 else Vector()
        cl.append((c + off + Vector((0, 0, size * (0.45 + rnd.uniform(-0.05, 0.1)))), [c]))
    for cc, _ in cl:
        C.bm_ico(bm, cc, size * (0.42 if n > 1 else 0.55), sub=sub, scale=(1, 1, 0.85))
    bm.verts.ensure_lookup_table()
    for v in bm.verts:
        v.co += Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-1, 1))) * 0.03


def build_small(name, parts_fn):
    """parts_fn(lod, rnd) -> list of (bmesh, material, rgb)."""
    C.reset(30)
    root = P.make_empty(name, Matrix.Identity(3))
    tris = []
    for lod in range(3):
        rnd = random.Random(len(name))
        pieces = []
        for k, (bm, mat, rgb) in enumerate(parts_fn(lod, rnd)):
            o = C.mesh_from_bmesh(bm, f"{name}_{lod}_{k}")
            shade(o.data, lambda p, rgb=rgb: rgb)
            mats = [BOX, LEAF, WOOD, SOIL]
            finish(o, lambda p, mat=mat: mat, mats)
            pieces.append(o)
        m = C.join(pieces, f"{name}_LOD{lod}")
        # drop unused slots so Unity gets only the materials in use
        used = sorted(set(p.material_index for p in m.data.polygons))
        names = [m.data.materials[i].name for i in used]
        remap = {i: names.index(m.data.materials[i].name) for i in used}
        idx = [remap[p.material_index] for p in m.data.polygons]
        m.data.materials.clear()   # clear() resets every face to slot 0, so reassign after
        for nm in names:
            m.data.materials.append(C.get_mat(nm))
        for p, i in zip(m.data.polygons, idx):
            p.material_index = i
        for p in m.data.polygons:
            p.use_smooth = False
        P.parent_keep(m, root)
        tris.append(C.tri_count(m))
    P.export_fbx(root, os.path.join(C.NATURE_OUT, name + ".fbx"))
    over = any(t > b for t, b in zip(tris, BUDGET["small"]))
    C.log_line(LOG, f"{name}\tLOD0 {tris[0]}\tLOD1 {tris[1]}\tLOD2 {tris[2]}" + ("\tOVER BUDGET" if over else ""))


def bush(lod, rnd):
    bm = bmesh.new()
    bush_parts(bm, Vector((0, 0, 0)), 1.2, (2, 2, 1)[lod], rnd, (4, 2, 1)[lod])
    return [(bm, LEAF, (78, 112, 50))]


def hedge(lod, rnd):
    bm = bmesh.new()
    C.bm_box(bm, (0, 0, 0.5), (2.0, 0.8, 1.0))
    if lod < 2:
        bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=(2, 1)[lod], use_grid_fill=True)
        bm.verts.ensure_lookup_table()
        for v in bm.verts:
            if v.co.z > 0.01:
                v.co += Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-1, 1))) * 0.05
    return [(bm, LEAF, (64, 96, 42))]


def planter_box(lod, w, d, h, mat, rgb):
    bm = bmesh.new()
    t = 0.08
    for cx, cy, sx, sy in ((0, -d / 2 + t / 2, w, t), (0, d / 2 - t / 2, w, t), (-w / 2 + t / 2, 0, t, d - 2 * t),
                           (w / 2 - t / 2, 0, t, d - 2 * t)):
        C.bm_box(bm, (cx, cy, h / 2), (sx, sy, h))
    soil = bmesh.new()
    C.bm_box(soil, (0, 0, h - 0.06), (w - 2 * t, d - 2 * t, 0.04))
    return [(bm, mat, rgb), (soil, SOIL, (74, 58, 42))]


def planter_tree(lod, rnd):
    parts = planter_box(lod, 1.4, 1.4, 0.6, BOX, (176, 172, 164))
    bm = bmesh.new()
    C.bm_cyl(bm, (0, 0, 1.6), 0.07, 2.2, (8, 6, 4)[lod], r2=0.05)
    parts.append((bm, BOX, (112, 106, 92)))
    bm = bmesh.new()
    bush_parts(bm, Vector((0, 0, 2.2)), 1.7, (2, 1, 1)[lod], rnd, (5, 3, 1)[lod])
    parts.append((bm, LEAF, (86, 120, 52)))
    return parts


def planter_bush(lod, rnd):
    parts = planter_box(lod, 2.4, 0.8, 0.55, WOOD, (120, 84, 52))
    for x in (-0.6, 0.6):
        bm = bmesh.new()
        bush_parts(bm, Vector((x, 0, 0.45)), 0.85, (2, 1, 1)[lod], rnd, (3, 2, 1)[lod])
        parts.append((bm, LEAF, (78, 112, 50)))
    return parts


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if not args and os.path.exists(LOG):
        os.remove(LOG)
    for name, spec in TREES.items():
        if not args or name in args:
            build_tree(name, *spec)
    for name, fn in (("Bush_Round", bush), ("Hedge_Block", hedge), ("Planter_Tree", planter_tree),
                     ("Planter_Bush", planter_bush)):
        if not args or name in args:
            build_small(name, fn)
    print("DONE", flush=True)


main()
