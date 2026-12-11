"""Shared helpers for the Harbourne vehicles + street props kit (WP5).

Geometry goes into an MB (mesh builder) as separate faces with a material slot name
(the contract in Docs/Recovery/New_City/Art_Kit_Spec.md), a tint, and a UV rule:
  uv="m"   metric planar (1 UV unit = 1 m), for tiling city materials
  uv="u"   0..1 across the face
  uv=[...] explicit per-corner UVs (livery atlas)
make_object() bakes AO into vertex colour alpha, merges coincident vertices, marks edges
sharp by angle, and converts the build frame to Blender:
  vehicles: build frame x = forward, y = left, z = up  ->  Unity forward +Z
  props:    build frame x = right,  y = back,  z = up (front faces -y)  ->  front faces Unity -Z
Vertex colour "Col" (corner, sRGB): RGB = tint (white = none), A = baked AO.
"""
import math
import os

import bmesh
import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
MODELS = os.path.join(ROOT, "Assets", "NewCity", "Art", "Models")
TEXDIR = os.path.join(ROOT, "Assets", "NewCity", "Art", "Textures", "Livery")
ART = os.path.join(ROOT, "Artifacts", "NewCity", "Art", "props")

ZUP = Vector((0.0, 0.0, 1.0))
WHITE = (1.0, 1.0, 1.0)

LIVERY = "M_Livery_Police"
GLASS = "M_Window_Glass"
LIGHT = "M_Emissive_Lights"
METAL = "M_Metal_Dark"
GALV = "M_Metal_Galvanised"
WOOD = "M_Wood_Paint"
CONCRETE = "M_Concrete"
FABRIC = "M_Fabric_Awning"
SIGN = "M_Signage"
STONE = "M_Stone_Trim"
GRASS = "M_Grass"

FALLBACK = {
    LIVERY: (0.9, 0.9, 0.9), GLASS: (0.12, 0.16, 0.2), LIGHT: (1.0, 0.8, 0.5),
    METAL: (0.1, 0.1, 0.11), GALV: (0.6, 0.62, 0.64), WOOD: (0.9, 0.9, 0.88),
    CONCRETE: (0.6, 0.6, 0.58), FABRIC: (0.8, 0.15, 0.12), SIGN: (0.1, 0.12, 0.1),
    STONE: (0.85, 0.8, 0.7), GRASS: (0.25, 0.4, 0.15),
}

# light colours (vertex colour of M_Emissive_Lights meshes)
L_BLUE = (0.12, 0.35, 1.0)
L_RED = (1.0, 0.08, 0.05)
L_WARM = (1.0, 0.9, 0.72)
L_AMBER = (1.0, 0.55, 0.06)
L_LAMP = (1.0, 0.74, 0.42)
L_GREEN = (0.25, 1.0, 0.55)


def newell(pts):
    n = Vector((0.0, 0.0, 0.0))
    m = len(pts)
    for i in range(m):
        a = pts[i]
        b = pts[(i + 1) % m]
        n.x += (a.y - b.y) * (a.z + b.z)
        n.y += (a.z - b.z) * (a.x + b.x)
        n.z += (a.x - b.x) * (a.y + b.y)
    return n


class MB:
    def __init__(self):
        self.f = []  # (pts, mat, tint, uv)

    def face(self, pts, mat, tint=WHITE, n=None, uv="m"):
        pts = [Vector(p) for p in pts]
        uvs = uv if isinstance(uv, list) else None
        clean, cuv = [], []
        for i, p in enumerate(pts):
            if not clean or (p - clean[-1]).length > 1e-6:
                clean.append(p)
                if uvs:
                    cuv.append(uvs[i])
        if len(clean) > 2 and (clean[0] - clean[-1]).length < 1e-6:
            clean.pop()
            if uvs:
                cuv.pop()
        if len(clean) < 3:
            return
        nn = newell(clean)
        if nn.length < 1e-7:
            return
        if n is not None and nn.dot(Vector(n)) < 0:
            clean.reverse()
            if uvs:
                cuv.reverse()
        self.f.append((clean, mat, tuple(tint[:3]), cuv if uvs else uv))

    def extend(self, other, offset=(0, 0, 0)):
        o = Vector(offset)
        for pts, mat, tint, uv in other.f:
            self.f.append(([p + o for p in pts], mat, tint, uv))

    def tris(self):
        return sum(len(f[0]) - 2 for f in self.f)

    def transformed(self, fn):
        out = MB()
        for pts, mat, tint, uv in self.f:
            out.f.append(([Vector(fn(p)) for p in pts], mat, tint, uv))
        return out


# ---------------------------------------------------------------- primitives

def box(mb, x0, x1, y0, y1, z0, z1, mat, tint=WHITE, uv="m", skip=()):
    V = Vector
    if x1 - x0 < 1e-5 or y1 - y0 < 1e-5 or z1 - z0 < 1e-5:
        return
    F = [("-y", [V((x0, y0, z0)), V((x1, y0, z0)), V((x1, y0, z1)), V((x0, y0, z1))], (0, -1, 0)),
         ("+y", [V((x0, y1, z0)), V((x1, y1, z0)), V((x1, y1, z1)), V((x0, y1, z1))], (0, 1, 0)),
         ("-x", [V((x0, y0, z0)), V((x0, y1, z0)), V((x0, y1, z1)), V((x0, y0, z1))], (-1, 0, 0)),
         ("+x", [V((x1, y0, z0)), V((x1, y1, z0)), V((x1, y1, z1)), V((x1, y0, z1))], (1, 0, 0)),
         ("+z", [V((x0, y0, z1)), V((x1, y0, z1)), V((x1, y1, z1)), V((x0, y1, z1))], (0, 0, 1)),
         ("-z", [V((x0, y0, z0)), V((x1, y0, z0)), V((x1, y1, z0)), V((x0, y1, z0))], (0, 0, -1))]
    for key, pts, n in F:
        if key in skip:
            continue
        u = uv[key] if isinstance(uv, dict) else uv
        if callable(u):
            u = [u(p) for p in pts]
        mb.face(pts, mat, tint, n, u)


def cbox(mb, c, s, mat, tint=WHITE, uv="m", skip=()):
    box(mb, c[0] - s[0] / 2, c[0] + s[0] / 2, c[1] - s[1] / 2, c[1] + s[1] / 2,
        c[2] - s[2] / 2, c[2] + s[2] / 2, mat, tint, uv, skip)


def bbox(mb, x0, x1, y0, y1, z0, z1, mat, tint=WHITE, b=0.02, uv="m", bottom=False):
    """Bevelled (chamfered) box: 26 faces, reads well under weighted normals."""
    b = min(b, (x1 - x0) / 3, (y1 - y0) / 3, (z1 - z0) / 3)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector(((x0 + x1) / 2 + v.co.x * (x1 - x0), (y0 + y1) / 2 + v.co.y * (y1 - y0),
                       (z0 + z1) / 2 + v.co.z * (z1 - z0)))
    bmesh.ops.bevel(bm, geom=bm.edges[:], offset=b, offset_type="OFFSET", segments=1,
                    profile=0.5, affect="EDGES", clamp_overlap=True)
    for f in bm.faces:
        if not bottom and f.normal.z < -0.99 and abs(f.calc_center_median().z - z0) < 1e-4:
            continue
        pts = [v.co.copy() for v in f.verts]
        u = [uv(p) for p in pts] if callable(uv) else uv
        mb.face(pts, mat, tint, f.normal.copy(), u)
    bm.free()


def _uvn(uv, n):
    """A list uv given to a primitive means one constant atlas point for every corner."""
    return [uv[0]] * n if isinstance(uv, list) else uv


def _frame(a, b):
    ax = (b - a)
    ax.normalize()
    t1 = Vector((1.0, 0.0, 0.0)) if abs(ax.z) > 0.99 else ZUP.cross(ax).normalized()
    t2 = ax.cross(t1).normalized()
    return ax, t1, t2


def cyl(mb, a, b, r, segs, mat, tint=WHITE, r2=None, cap_a=False, cap_b=True, uv="m", phase=None,
        cap_uv=None):
    a, b = Vector(a), Vector(b)
    if (b - a).length < 1e-6:
        return
    ax, t1, t2 = _frame(a, b)
    r2 = r if r2 is None else r2
    ph = (math.pi / segs) if phase is None else phase
    ra, rb, dirs = [], [], []
    for i in range(segs):
        ang = ph + 2 * math.pi * i / segs
        d = t1 * math.cos(ang) + t2 * math.sin(ang)
        dirs.append(d)
        ra.append(a + d * r)
        rb.append(b + d * r2)
    for i in range(segs):
        j = (i + 1) % segs
        mb.face([ra[i], ra[j], rb[j], rb[i]], mat, tint, dirs[i] + dirs[j], _uvn(uv, 4))
    if cap_b and r2 > 1e-5:
        mb.face(list(rb), mat, tint, ax, [cap_uv(p) for p in rb] if cap_uv else _uvn(uv, segs))
    if cap_a and r > 1e-5:
        mb.face(list(ra), mat, tint, -ax, [cap_uv(p) for p in ra] if cap_uv else _uvn(uv, segs))


def lathe(mb, prof, segs, mat, tint=WHITE, center=(0, 0, 0), uv="m", top_cap=True, tints=None, mats=None):
    """Revolve [(r, z), ...] (bottom to top) about the vertical axis through center."""
    c = Vector(center)
    rings = []
    for r, z in prof:
        ring = []
        for i in range(segs):
            ang = math.pi / segs + 2 * math.pi * i / segs
            ring.append(c + Vector((math.cos(ang) * r, math.sin(ang) * r, z)))
        rings.append(ring)
    for k in range(len(prof) - 1):
        (r0, z0), (r1, z1) = prof[k], prof[k + 1]
        dr, dz = r1 - r0, z1 - z0
        for i in range(segs):
            j = (i + 1) % segs
            mid = (rings[k][i] + rings[k][j]) * 0.5 - c
            radial = Vector((mid.x, mid.y, 0.0)).normalized()
            n = radial * dz - ZUP * dr  # outward of the profile
            mb.face([rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]],
                    mats[k] if mats else mat, tints[k] if tints else tint, n, _uvn(uv, 4))
    if top_cap and prof[-1][0] > 1e-5:
        mb.face(list(rings[-1]), mats[-1] if mats else mat, tints[-1] if tints else tint, ZUP, _uvn(uv, segs))


def prism(mb, poly, a, b, mat, tint=WHITE, caps=True, uv="m", cap_uv=None):
    """Extrude a 2D polygon [(s, t), ...] from point a to b. s = horizontal side axis, t = up-ish."""
    a, b = Vector(a), Vector(b)
    ax, t1, t2 = _frame(a, b)
    pa = [a + t1 * s + t2 * t for s, t in poly]
    pb = [b + t1 * s + t2 * t for s, t in poly]
    cen = sum(pa, Vector()) / len(pa)
    m = len(poly)
    for i in range(m):
        j = (i + 1) % m
        mid = (pa[i] + pa[j]) * 0.5 - cen
        mb.face([pa[i], pa[j], pb[j], pb[i]], mat, tint, mid, _uvn(uv, 4))
    if caps:
        mb.face(pb, mat, tint, ax, [cap_uv(p) for p in pb] if cap_uv else _uvn(uv, m))
        mb.face(pa, mat, tint, -ax, [cap_uv(p) for p in pa] if cap_uv else _uvn(uv, m))


def quad2(mb, pts, mat, tint=WHITE, uv="u", n=None):
    """Double-sided quad (thin sheets: tape, mesh panels)."""
    mb.face(pts, mat, tint, n, uv)
    mb.face(list(reversed(pts)), mat, tint, (-Vector(n)) if n is not None else None,
            list(reversed(uv)) if isinstance(uv, list) else uv)


# ---------------------------------------------------------------- AO + objects

def _hemi(n):
    out = []
    ga = math.pi * (3.0 - math.sqrt(5.0))
    for i in range(n):
        r = math.sqrt((i + 0.5) / n)
        out.append((r * math.cos(i * ga), r * math.sin(i * ga), math.sqrt(max(0.0, 1 - r * r))))
    return out


def compute_ao(faces, rays=16, dist=1.2, strength=0.9, floor=0.35, extra=None, ground=True):
    verts, polys = [], []
    for pts in faces:
        base = len(verts)
        verts += pts
        polys.append(tuple(range(base, base + len(pts))))
    for pts in (extra or []):
        base = len(verts)
        verts += pts
        polys.append(tuple(range(base, base + len(pts))))
    if ground:
        g = len(verts)
        s = 50.0
        verts += [Vector((-s, -s, -0.002)), Vector((s, -s, -0.002)), Vector((s, s, -0.002)), Vector((-s, s, -0.002))]
        polys.append((g, g + 1, g + 2, g + 3))
    bvh = BVHTree.FromPolygons(verts, polys, all_triangles=False, epsilon=0.0)
    dirs = _hemi(rays)
    cache = {}
    out = []
    for pts in faces:
        n = newell(pts)
        if n.length < 1e-12:
            out.append([1.0] * len(pts))
            continue
        n.normalize()
        c = sum(pts, Vector()) / len(pts)
        t = n.orthogonal().normalized()
        bt = n.cross(t)
        wd = None
        vals = []
        for p in pts:
            key = (round(p.x, 3), round(p.y, 3), round(p.z, 3), round(n.x, 1), round(n.y, 1), round(n.z, 1))
            if key in cache:
                vals.append(cache[key])
                continue
            if wd is None:
                wd = [t * dx + bt * dy + n * dz for dx, dy, dz in dirs]
            tc = c - p
            ln = tc.length
            o = p + (tc / ln) * min(0.02, 0.3 * ln) + n * 0.003 if ln > 1e-9 else p + n * 0.003
            occ = 0.0
            for d in wd:
                hit = bvh.ray_cast(o, d, dist)
                if hit[0] is not None:
                    occ += 1.0 - 0.6 * (hit[3] / dist)
            ao = max(floor, min(1.0, 1.0 - strength * occ / len(wd)))
            cache[key] = ao
            vals.append(ao)
        out.append(vals)
    return out


def face_uv(pts, mode):
    n = newell(pts)
    n.normalize()
    if abs(n.z) > 0.999:
        t = Vector((1.0, 0.0, 0.0))
        b = Vector((0.0, 1.0 if n.z > 0 else -1.0, 0.0))
    else:
        t = ZUP.cross(n).normalized()
        b = n.cross(t)
    uvs = [(p.dot(t), p.dot(b)) for p in pts]
    if mode == "u":
        us = [u for u, _ in uvs]
        vs = [v for _, v in uvs]
        du = (max(us) - min(us)) or 1.0
        dv = (max(vs) - min(vs)) or 1.0
        uvs = [((u - min(us)) / du, (v - min(vs)) / dv) for u, v in uvs]
    return uvs


def get_mat(name):
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name)
        col = FALLBACK.get(name, (0.7, 0.7, 0.7))
        mat.diffuse_color = (*col, 1.0)
    return mat


VEHICLE_ROT = Matrix.Rotation(-math.pi / 2, 4, "Z")  # (x fwd, y left) -> Blender (y, -x)
PROP_ROT = Matrix.Rotation(math.pi, 4, "Z")          # (x right, y back) -> Blender (-x, -y)


def make_object(mb, name, rot, origin=(0, 0, 0), ao=True, ao_extra=None, rays=16, sharp_deg=40.0,
                ao_dist=1.2, collection=None):
    """Build a Blender object from the builder. origin (build frame) becomes the object pivot."""
    faces = [f[0] for f in mb.f]
    aov = compute_ao(faces, rays=rays, dist=ao_dist, extra=ao_extra) if ao else [[1.0] * len(p) for p in faces]
    org = Vector(origin)
    verts, polys = [], []
    for pts in faces:
        base = len(verts)
        verts += [tuple(p - org) for p in pts]
        polys.append(tuple(range(base, base + len(pts))))
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], polys)
    mats = []
    for f in mb.f:
        if f[1] not in mats:
            mats.append(f[1])
    for m in mats:
        me.materials.append(get_mat(m))
    me.polygons.foreach_set("material_index", [mats.index(f[1]) for f in mb.f])
    uvl = me.uv_layers.new(name="UVMap")
    col = me.color_attributes.new(name="Col", type="BYTE_COLOR", domain="CORNER")
    uvf, colf = [], []
    for fi, (pts, mat, tint, uv) in enumerate(mb.f):
        uvs = uv if isinstance(uv, list) else face_uv(pts, uv)
        for (u, v) in uvs:
            uvf += (u, v)
        for a in aov[fi]:
            colf += (tint[0], tint[1], tint[2], a)
    uvl.data.foreach_set("uv", uvf)
    col.data.foreach_set("color_srgb", colf)
    me.transform(rot)
    # merge coincident vertices, sharp edges by angle, smooth the rest
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-4)
    lim = math.radians(sharp_deg)
    for f in bm.faces:
        f.smooth = True
    for e in bm.edges:
        if len(e.link_faces) != 2:
            e.smooth = False
            continue
        f1, f2 = e.link_faces
        e.smooth = f1.normal.angle(f2.normal, 0.0) < lim and f1.material_index == f2.material_index
    bm.to_mesh(me)
    bm.free()
    me.update()
    try:
        me.color_attributes.active_color = me.color_attributes["Col"]
    except Exception:
        pass
    obj = bpy.data.objects.new(name, me)
    obj.location = rot @ org
    (collection or bpy.context.scene.collection).objects.link(obj)
    return obj


def make_empty(name, rot, pos=(0, 0, 0), parent=None):
    e = bpy.data.objects.new(name, None)
    e.empty_display_type = "PLAIN_AXES"
    e.empty_display_size = 0.2
    e.location = rot @ Vector(pos)
    bpy.context.scene.collection.objects.link(e)
    if parent is not None:
        e.parent = parent
    return e


def tri_count(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


def clear_scene():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for coll in (bpy.data.meshes, bpy.data.curves, bpy.data.cameras, bpy.data.lights):
        for d in list(coll):
            coll.remove(d)


def parent_keep(child, parent):
    """Parent without moving: child.location is already in root space (root at origin)."""
    child.parent = parent
    child.matrix_parent_inverse = Matrix.Identity(4)


def export_fbx(root, path):
    objs = [root] + list(root.children_recursive)
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = root
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={"EMPTY", "MESH"},
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z", axis_up="Y", bake_space_transform=True,
        use_mesh_modifiers=True, mesh_smooth_type="OFF", colors_type="SRGB",
        use_tspace=False, use_custom_props=False, add_leaf_bones=False, bake_anim=False,
        path_mode="STRIP", embed_textures=False)


def log_line(path, text):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "a", encoding="utf-8") as f:
        f.write(text + "\n")


def obox(mb, c, ax, ay, az, sx, sy, sz, mat, tint=WHITE, uv="m", skip=()):
    """Oriented box: centre c, unit axes ax/ay/az, sizes along them."""
    c, ax, ay, az = Vector(c), Vector(ax).normalized(), Vector(ay).normalized(), Vector(az).normalized()
    hx, hy, hz = ax * sx / 2, ay * sy / 2, az * sz / 2

    def P(i, j, k):
        return c + hx * i + hy * j + hz * k
    F = [("-x", [P(-1, -1, -1), P(-1, 1, -1), P(-1, 1, 1), P(-1, -1, 1)], -ax),
         ("+x", [P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1)], ax),
         ("-y", [P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1)], -ay),
         ("+y", [P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1)], ay),
         ("-z", [P(-1, -1, -1), P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1)], -az),
         ("+z", [P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1)], az)]
    for key, pts, n in F:
        if key in skip:
            continue
        u = uv[key] if isinstance(uv, dict) else uv
        if callable(u):
            u = [u(p) for p in pts]
        mb.face(pts, mat, tint, n, _uvn(u, 4) if isinstance(u, list) and len(u) != 4 else u)


def tube(mb, pts, r, segs, mat, tint=WHITE, uv="m", caps=True):
    """Polyline of cylinders (bent tubes: bike stands, rails)."""
    for i in range(len(pts) - 1):
        cyl(mb, pts[i], pts[i + 1], r, segs, mat, tint, uv=uv, cap_a=caps and i == 0,
            cap_b=caps and i == len(pts) - 2)


def lathe_uv(mb, prof, segs, mat, uvs, tint=WHITE, center=(0, 0, 0), top_cap=True, tints=None, mats=None):
    """lathe() with one constant atlas uv per profile segment (cones, beacons on the livery)."""
    c = Vector(center)
    rings = []
    for r, z in prof:
        rings.append([c + Vector((math.cos(math.pi / segs + 2 * math.pi * i / segs) * r,
                                  math.sin(math.pi / segs + 2 * math.pi * i / segs) * r, z)) for i in range(segs)])
    for k in range(len(prof) - 1):
        (r0, z0), (r1, z1) = prof[k], prof[k + 1]
        for i in range(segs):
            j = (i + 1) % segs
            mid = (rings[k][i] + rings[k][j]) * 0.5 - c
            radial = Vector((mid.x, mid.y, 0.0)).normalized()
            n = radial * (z1 - z0) - ZUP * (r1 - r0)
            mb.face([rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]], mats[k] if mats else mat,
                    tints[k] if tints else tint, n, [uvs[k]] * 4 if isinstance(uvs[k], tuple) else uvs[k])
    if top_cap and prof[-1][0] > 1e-5:
        mb.face(list(rings[-1]), mats[-1] if mats else mat, tints[-1] if tints else tint, ZUP,
                [uvs[-1]] * segs if isinstance(uvs[-1], tuple) else uvs[-1])
