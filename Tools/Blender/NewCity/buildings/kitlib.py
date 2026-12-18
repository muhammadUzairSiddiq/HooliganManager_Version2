"""Core helpers for the Harbourne building kit (WP4).

Geometry is accumulated in a MeshBuilder (MB) in a "build frame":
  x = along the street facade, left to right as seen from the street,
  y = depth into the building (front wall at y = 0, building at y > 0),
  z = up, metres.
The front facade therefore faces -Y while building. make_object() turns the mesh
180 degrees about Z so the facade faces +Y in Blender (= -Z in Unity after the FBX
axis conversion) and the module spans x in [-W, 0], y in [-D, 0]. The pivot (origin)
is then the front-left bottom corner at pavement level as seen from the street, and
modules snap side by side along +X in Unity, as Art_Kit_Spec.md asks.

UV0 is metric (1 UV unit = 1 m) planar per face, u horizontal and v up the face, so
tiling materials (brick, slate, stone, paint) stay continuous across modules that sit
on the 1 m grid. Faces flagged uv='u' (glass panes, sign boards) get 0..1 instead.

Vertex colour "Col" (face corner, 8 bit): RGB = sRGB tint (white = no tint),
A = baked ambient occlusion (1 = open, ~0.3 = deep corner).
"""
import math
import os

import bmesh
import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

ZUP = Vector((0.0, 0.0, 1.0))
WHITE = (1.0, 1.0, 1.0)

# Material slot names: the contract in Docs/Recovery/New_City/Art_Kit_Spec.md.
MAT_NAMES = [
    "M_Brick_Red", "M_Brick_Brown", "M_Brick_Painted", "M_Stone_Trim", "M_Roof_Slate",
    "M_Roof_Flat", "M_Window_Glass", "M_Wood_Paint", "M_Metal_Dark", "M_Metal_Galvanised",
    "M_Concrete", "M_Asphalt", "M_Pavement", "M_Cobble", "M_Grass", "M_Sand",
    "M_Fabric_Awning", "M_Signage", "M_Livery_Police", "M_Emissive_Lights",
]
BRICK = "M_Brick_Red"
BRICK_BROWN = "M_Brick_Brown"
PAINTED = "M_Brick_Painted"
STONE = "M_Stone_Trim"
SLATE = "M_Roof_Slate"
FLAT = "M_Roof_Flat"
GLASS = "M_Window_Glass"
WOOD = "M_Wood_Paint"
METAL = "M_Metal_Dark"
GALV = "M_Metal_Galvanised"
CONCRETE = "M_Concrete"
PAVEMENT = "M_Pavement"
FABRIC = "M_Fabric_Awning"
SIGN = "M_Signage"
LIGHT = "M_Emissive_Lights"

# Fallback base colours written into the FBX (Unity remaps by name, so these only
# show if a material is missing).
FALLBACK = {
    "M_Brick_Red": (0.55, 0.22, 0.16), "M_Brick_Brown": (0.38, 0.2, 0.14),
    "M_Brick_Painted": (0.9, 0.87, 0.8), "M_Stone_Trim": (0.85, 0.8, 0.7),
    "M_Roof_Slate": (0.22, 0.24, 0.28), "M_Roof_Flat": (0.2, 0.2, 0.2),
    "M_Window_Glass": (0.12, 0.16, 0.2), "M_Wood_Paint": (0.9, 0.9, 0.88),
    "M_Metal_Dark": (0.1, 0.1, 0.11), "M_Metal_Galvanised": (0.6, 0.62, 0.64),
    "M_Concrete": (0.6, 0.6, 0.58), "M_Asphalt": (0.15, 0.15, 0.16),
    "M_Pavement": (0.55, 0.54, 0.52), "M_Cobble": (0.45, 0.43, 0.4),
    "M_Grass": (0.25, 0.4, 0.15), "M_Sand": (0.8, 0.72, 0.55),
    "M_Fabric_Awning": (0.8, 0.15, 0.12), "M_Signage": (0.1, 0.12, 0.1),
    "M_Livery_Police": (0.9, 0.85, 0.1), "M_Emissive_Lights": (1.0, 0.8, 0.5),
}


def lerp(a, b, t):
    return a + (b - a) * t


def mix(c1, c2, t):
    return tuple(lerp(a, b, t) for a, b in zip(c1, c2))


def scale_col(c, k):
    return tuple(min(1.0, x * k) for x in c)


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
    """Mesh builder: vertices + faces with material, tint, smooth flag and UV mode."""

    def __init__(self, lod=0):
        self.lod = lod
        # WP4e quality pass (opt-in, so the other kits that share these parts are unchanged
        # until they ask for it): hq = deeper windows and LOD1 trims, weather = seed of the
        # vertex-colour weathering pass in make_object (None = off).
        self.hq = False
        self.weather = None
        self.v = []
        self.f = []
        self.fm = []
        self.fc = []
        self.fs = []
        self.fu = []

    def vert(self, p):
        self.v.append(Vector(p))
        return len(self.v) - 1

    def face_idx(self, idx, mat, tint=WHITE, smooth=False, uv="m"):
        self.f.append(tuple(idx))
        self.fm.append(mat)
        self.fc.append(tuple(tint[:3]))
        self.fs.append(bool(smooth))
        self.fu.append(uv)

    def face(self, pts, mat, tint=WHITE, n=None, smooth=False, uv="m"):
        pts = [Vector(p) for p in pts]
        # drop consecutive duplicates
        clean = []
        for p in pts:
            if not clean or (p - clean[-1]).length > 1e-6:
                clean.append(p)
        if len(clean) > 2 and (clean[0] - clean[-1]).length < 1e-6:
            clean.pop()
        if len(clean) < 3:
            return
        nn = newell(clean)
        if nn.length < 1e-9:
            return
        if n is not None and nn.dot(Vector(n)) < 0:
            clean.reverse()
        self.face_idx([self.vert(p) for p in clean], mat, tint, smooth, uv)

    def tris(self):
        return sum(len(f) - 2 for f in self.f)


class Frame:
    """Local facade frame: u along the wall (viewer's right), z up, d outward (towards viewer)."""

    def __init__(self, o, U):
        self.o = Vector(o)
        if len(self.o) == 2:
            self.o = Vector((self.o.x, self.o.y, 0.0))
        U = Vector((U[0], U[1], 0.0))
        self.U = U.normalized()
        self.N = Vector((self.U.y, -self.U.x, 0.0))

    def p(self, u, z, d=0.0):
        return self.o + self.U * u + ZUP * z + self.N * d

    @staticmethod
    def edge(a, b):
        a3 = Vector((a[0], a[1], 0.0))
        b3 = Vector((b[0], b[1], 0.0))
        return Frame(a3, b3 - a3), (b3 - a3).length

    def shifted(self, du):
        return Frame(self.p(du, 0, 0), self.U)


FRONT = Frame((0, 0, 0), (1, 0, 0))


# ---------------------------------------------------------------- primitives

def fbox(mb, fr, u0, u1, z0, z1, d0, d1, mat, tint=WHITE, skip=(), uv="m"):
    """Box aligned to a frame. skip: front back left right top bottom."""
    if u1 - u0 < 1e-5 or z1 - z0 < 1e-5 or d1 - d0 < 1e-5:
        return
    P = fr.p
    U, N = fr.U, fr.N
    if "front" not in skip:
        mb.face([P(u0, z0, d1), P(u1, z0, d1), P(u1, z1, d1), P(u0, z1, d1)], mat, tint, N, uv=uv)
    if "back" not in skip:
        mb.face([P(u0, z0, d0), P(u1, z0, d0), P(u1, z1, d0), P(u0, z1, d0)], mat, tint, -N, uv=uv)
    if "left" not in skip:
        mb.face([P(u0, z0, d0), P(u0, z0, d1), P(u0, z1, d1), P(u0, z1, d0)], mat, tint, -U)
    if "right" not in skip:
        mb.face([P(u1, z0, d0), P(u1, z0, d1), P(u1, z1, d1), P(u1, z1, d0)], mat, tint, U)
    if "top" not in skip:
        mb.face([P(u0, z1, d0), P(u1, z1, d0), P(u1, z1, d1), P(u0, z1, d1)], mat, tint, ZUP)
    if "bottom" not in skip:
        mb.face([P(u0, z0, d0), P(u1, z0, d0), P(u1, z0, d1), P(u0, z0, d1)], mat, tint, -ZUP)


def fquad(mb, fr, u0, u1, z0, z1, d, mat, tint=WHITE, uv="m", facing=1):
    """Flat quad in the facade plane at offset d (facing out by default)."""
    P = fr.p
    mb.face([P(u0, z0, d), P(u1, z0, d), P(u1, z1, d), P(u0, z1, d)], mat, tint,
            fr.N * facing, uv=uv)


def wbox(mb, x0, x1, y0, y1, z0, z1, mat, tint=WHITE, skip=()):
    """World-axis box. skip: -x +x -y +y -z +z."""
    if x1 - x0 < 1e-5 or y1 - y0 < 1e-5 or z1 - z0 < 1e-5:
        return
    V = Vector
    if "-y" not in skip:
        mb.face([V((x0, y0, z0)), V((x1, y0, z0)), V((x1, y0, z1)), V((x0, y0, z1))], mat, tint, (0, -1, 0))
    if "+y" not in skip:
        mb.face([V((x0, y1, z0)), V((x1, y1, z0)), V((x1, y1, z1)), V((x0, y1, z1))], mat, tint, (0, 1, 0))
    if "-x" not in skip:
        mb.face([V((x0, y0, z0)), V((x0, y1, z0)), V((x0, y1, z1)), V((x0, y0, z1))], mat, tint, (-1, 0, 0))
    if "+x" not in skip:
        mb.face([V((x1, y0, z0)), V((x1, y1, z0)), V((x1, y1, z1)), V((x1, y0, z1))], mat, tint, (1, 0, 0))
    if "+z" not in skip:
        mb.face([V((x0, y0, z1)), V((x1, y0, z1)), V((x1, y1, z1)), V((x0, y1, z1))], mat, tint, (0, 0, 1))
    if "-z" not in skip:
        mb.face([V((x0, y0, z0)), V((x1, y0, z0)), V((x1, y1, z0)), V((x0, y1, z0))], mat, tint, (0, 0, -1))


def add_bmesh(mb, bm, mat, tint=WHITE, smooth=True, skip=None):
    """Copy a bmesh into the builder with shared vertices (for smooth/weighted normals)."""
    bm.normal_update()
    vmap = {}
    for f in bm.faces:
        if skip is not None and skip(f):
            continue
        idx = []
        for v in f.verts:
            if v.index not in vmap:
                vmap[v.index] = mb.vert(v.co.copy())
            idx.append(vmap[v.index])
        mb.face_idx(idx, mat, tint, smooth)


def bevel_hex(mb, corners, mat, tint=WHITE, b=0.015, drop=None):
    """Bevelled box from 8 corners indexed [iu][iz][id] (0/1 each).
    drop: optional outward normal of a face to leave out (e.g. the face against a wall)."""
    bm = bmesh.new()
    vs = {}
    for iu in (0, 1):
        for iz in (0, 1):
            for idd in (0, 1):
                vs[(iu, iz, idd)] = bm.verts.new(corners[(iu, iz, idd)])
    quads = [((0, 0, 1), (1, 0, 1), (1, 1, 1), (0, 1, 1)),
             ((1, 0, 0), (0, 0, 0), (0, 1, 0), (1, 1, 0)),
             ((0, 0, 0), (0, 0, 1), (0, 1, 1), (0, 1, 0)),
             ((1, 0, 1), (1, 0, 0), (1, 1, 0), (1, 1, 1)),
             ((0, 1, 1), (1, 1, 1), (1, 1, 0), (0, 1, 0)),
             ((0, 0, 0), (1, 0, 0), (1, 0, 1), (0, 0, 1))]
    for q in quads:
        bm.faces.new([vs[k] for k in q])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.verts.ensure_lookup_table()
    drop_face_centre = None
    if drop is not None:
        dv = Vector(drop).normalized()
        best = max(bm.faces, key=lambda f: f.normal.dot(dv))
        drop_face_centre = best.calc_center_median()
    try:
        bmesh.ops.bevel(bm, geom=bm.edges[:], offset=b, offset_type="OFFSET", segments=1,
                        profile=0.5, affect="EDGES", clamp_overlap=True)
    except TypeError:
        bmesh.ops.bevel(bm, geom=bm.edges[:], offset=b, segments=1, affect="EDGES")
    bm.verts.index_update()

    def skip(f):
        if drop_face_centre is None:
            return False
        dv = Vector(drop).normalized()
        return f.normal.dot(dv) > 0.999 and abs((f.calc_center_median() - drop_face_centre).dot(dv)) < 1e-4

    add_bmesh(mb, bm, mat, tint, smooth=True, skip=skip)
    bm.free()


def bevel_fbox(mb, fr, u0, u1, z0, z1, d0, d1, mat, tint=WHITE, b=0.015, drop_back=True,
               slope=0.0):
    """Bevelled frame box; slope lowers the front-top edge (weathered sills)."""
    c = {}
    for iu, u in enumerate((u0, u1)):
        for iz, z in enumerate((z0, z1)):
            for idd, d in enumerate((d0, d1)):
                zz = z - slope if (iz == 1 and idd == 1) else z
                c[(iu, iz, idd)] = fr.p(u, zz, d)
    bevel_hex(mb, c, mat, tint, b, drop=(-fr.N if drop_back else None))


def bevel_wbox(mb, x0, x1, y0, y1, z0, z1, mat, tint=WHITE, b=0.015, drop_bottom=True):
    c = {}
    for iu, x in enumerate((x0, x1)):
        for iz, z in enumerate((z0, z1)):
            for idd, y in enumerate((y1, y0)):
                c[(iu, iz, idd)] = Vector((x, y, z))
    bevel_hex(mb, c, mat, tint, b, drop=((0, 0, -1) if drop_bottom else None))


def cyl(mb, a, b, r, segs, mat, tint=WHITE, r2=None, cap_a=False, cap_b=True, smooth=True,
        cap_tint=None, phase=0.0):
    a = Vector(a)
    b = Vector(b)
    ax = (b - a)
    if ax.length < 1e-6:
        return
    ax.normalize()
    t1 = ax.orthogonal().normalized()
    if abs(ax.z) > 0.99:
        t1 = Vector((1.0, 0.0, 0.0))
    t2 = ax.cross(t1).normalized()
    r2 = r if r2 is None else r2
    ra, rb, dirs = [], [], []
    for i in range(segs):
        ang = phase + 2.0 * math.pi * i / segs
        dv = t1 * math.cos(ang) + t2 * math.sin(ang)
        dirs.append(dv)
        ra.append(mb.vert(a + dv * r))
        rb.append(mb.vert(b + dv * r2))
    for i in range(segs):
        j = (i + 1) % segs
        idx = [ra[i], ra[j], rb[j], rb[i]]
        pts = [mb.v[k] for k in idx]
        out = (dirs[i] + dirs[j])
        if newell(pts).dot(out) < 0:
            idx.reverse()
        mb.face_idx(idx, mat, tint, smooth)
    ct = tint if cap_tint is None else cap_tint
    if cap_b:
        idx = list(rb)
        if newell([mb.v[k] for k in idx]).dot(ax) < 0:
            idx.reverse()
        mb.face_idx(idx, mat, ct, False)
    if cap_a:
        idx = list(ra)
        if newell([mb.v[k] for k in idx]).dot(-ax) < 0:
            idx.reverse()
        mb.face_idx(idx, mat, ct, False)


def prism_along(mb, a, b, profile, mat, tint=WHITE, smooth=False, caps=False, tints=None):
    """Extrude a 2D profile [(side, up), ...] along segment a->b. side axis is the
    horizontal perpendicular (right of travel), up is Z. Faces face outward of the profile."""
    a = Vector(a)
    b = Vector(b)
    d = b - a
    d.z = 0
    if d.length < 1e-6:
        return
    d.normalize()
    side = Vector((d.y, -d.x, 0.0))
    ia = [mb.vert(a + side * s + ZUP * u) for s, u in profile]
    ib = [mb.vert(b + side * s + ZUP * u) for s, u in profile]
    cs = sum((Vector((s, u)) for s, u in profile), Vector((0.0, 0.0))) / len(profile)
    m = len(profile)
    for i in range(m - 1 if not caps else m):
        j = (i + 1) % m
        if not caps and j == 0:
            break
        idx = [ia[i], ia[j], ib[j], ib[i]]
        pa = Vector(profile[i])
        pb = Vector(profile[j])
        mid = (pa + pb) * 0.5 - cs
        out = side * mid.x + ZUP * mid.y
        if newell([mb.v[k] for k in idx]).dot(out) < 0:
            idx.reverse()
        mb.face_idx(idx, mat, tints[i] if tints else tint, smooth)


# ---------------------------------------------------------------- 2D polygon helpers

def v2(p):
    return Vector((p[0], p[1]))


def line_intersect(p1, d1, p2, d2):
    den = d1.x * d2.y - d1.y * d2.x
    if abs(den) < 1e-9:
        return (p1 + p2) * 0.5
    t = ((p2.x - p1.x) * d2.y - (p2.y - p1.y) * d2.x) / den
    return p1 + d1 * t


def poly_edges(poly):
    out = []
    n = len(poly)
    for i in range(n):
        a = v2(poly[i])
        b = v2(poly[(i + 1) % n])
        U = (b - a).normalized()
        N = Vector((U.y, -U.x))
        out.append((a, b, U, N))
    return out


def offset_poly(poly, offsets):
    """Offset each edge line outward by offsets[i] (CCW polygon, outward = right of travel)."""
    E = poly_edges(poly)
    n = len(poly)
    out = []
    for i in range(n):
        j = (i - 1) % n
        p1 = E[j][0] + E[j][3] * offsets[j]
        p2 = E[i][0] + E[i][3] * offsets[i]
        out.append(line_intersect(p1, E[j][2], p2, E[i][2]))
    return out


def clip_poly(poly, f):
    out = []
    m = len(poly)
    eps = 1e-9
    for k in range(m):
        a = poly[k]
        b = poly[(k + 1) % m]
        fa = f(a)
        fb = f(b)
        if fa <= eps:
            out.append(a)
        if (fa < -eps and fb > eps) or (fa > eps and fb < -eps):
            s = fa / (fa - fb)
            out.append(a + (b - a) * s)
    clean = []
    for p in out:
        if not clean or (p - clean[-1]).length > 1e-6:
            clean.append(p)
    if len(clean) > 1 and (clean[0] - clean[-1]).length < 1e-6:
        clean.pop()
    return clean


# ---------------------------------------------------------------- AO, UV, objects

def _hemi_dirs(n):
    out = []
    ga = math.pi * (3.0 - math.sqrt(5.0))
    for i in range(n):
        r = math.sqrt((i + 0.5) / n)
        phi = i * ga
        out.append((r * math.cos(phi), r * math.sin(phi), math.sqrt(max(0.0, 1.0 - r * r))))
    return out


def compute_ao(verts, faces, rays=20, dist=1.4, strength=0.95, floor=0.32):
    vs = list(verts)
    polys = [tuple(f) for f in faces]
    g = len(vs)
    s = 400.0
    vs += [Vector((-s, -s, -0.003)), Vector((s, -s, -0.003)), Vector((s, s, -0.003)), Vector((-s, s, -0.003))]
    polys.append((g, g + 1, g + 2, g + 3))
    bvh = BVHTree.FromPolygons(vs, polys, all_triangles=False, epsilon=0.0)
    dirs = _hemi_dirs(rays)
    cache = {}
    out = []
    for f in faces:
        pts = [verts[i] for i in f]
        n = newell(pts)
        if n.length < 1e-12:
            out.append([1.0] * len(f))
            continue
        n.normalize()
        c = sum(pts, Vector((0.0, 0.0, 0.0))) / len(pts)
        t = n.orthogonal().normalized()
        b = n.cross(t)
        world_dirs = None
        vals = []
        for p in pts:
            key = (round(p.x, 3), round(p.y, 3), round(p.z, 3), round(n.x, 2), round(n.y, 2), round(n.z, 2))
            if key in cache:
                vals.append(cache[key])
                continue
            if world_dirs is None:
                world_dirs = [t * dx + b * dy + n * dz for dx, dy, dz in dirs]
            tc = c - p
            ln = tc.length
            o = p + (tc / ln) * min(0.03, 0.3 * ln) + n * 0.004 if ln > 1e-9 else p + n * 0.004
            occ = 0.0
            for d in world_dirs:
                hit = bvh.ray_cast(o, d, dist)
                if hit[0] is not None:
                    occ += 1.0 - 0.6 * (hit[3] / dist)
            ao = 1.0 - strength * occ / len(world_dirs)
            ao = max(floor, min(1.0, ao))
            cache[key] = ao
            vals.append(ao)
        out.append(vals)
    return out


def face_uv(pts, mode):
    n = newell(pts)
    if n.length < 1e-12:
        return [(0.0, 0.0)] * len(pts)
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
        vv = [v for _, v in uvs]
        du = max(us) - min(us) or 1.0
        dv = max(vv) - min(vv) or 1.0
        uvs = [((u - min(us)) / du, (v - min(vv)) / dv) for u, v in uvs]
    return uvs


_MAT_CACHE = {}


def get_mat(name):
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name)
        col = FALLBACK.get(name, (0.7, 0.7, 0.7))
        mat.diffuse_color = (*col, 1.0)
        try:
            mat.use_nodes = True
            bsdf = mat.node_tree.nodes.get("Principled BSDF")
            if bsdf:
                bsdf.inputs["Base Color"].default_value = (*col, 1.0)
                bsdf.inputs["Roughness"].default_value = 0.7
        except Exception:
            pass
    return mat


WEATHER_WALL = {BRICK, BRICK_BROWN, PAINTED, STONE, CONCRETE}
WEATHER_ROOF = {SLATE, FLAT}


def _wnoise(p, seed):
    """Smooth, cheap low-frequency noise in 0..1 from a few seeded sines (metres scale)."""
    a = (seed * 0.6180339) % 1.0 * 6.283
    b = (seed * 0.4142135) % 1.0 * 6.283
    c = (seed * 0.7320508) % 1.0 * 6.283
    n = (math.sin(0.83 * p.x + a) * math.sin(0.61 * p.y + 0.37 * p.z + b) * 0.5
         + math.sin(0.29 * p.x + 0.47 * p.y + 1.13 * p.z + c) * 0.5)
    return 0.5 + 0.5 * n


def _smooth(e0, e1, x):
    t = max(0.0, min(1.0, (x - e0) / (e1 - e0)))
    return t * t * (3.0 - 2.0 * t)


def weather_rgb(mat, p, seed):
    """WP4e weathering multiply for one corner (sRGB, applied to the face tint):
    walls get ground grime (warm grey, strongest at the pavement, gone by ~1.4 m) and a
    soft large-scale patchiness; roofs get weathered patches with a slight lichen shift.
    Frames, glass, metal and signs stay clean so the white joinery keeps reading."""
    if mat in WEATHER_WALL:
        n = _wnoise(p, seed)
        g = 1.0 - 0.15 * (1.0 - _smooth(0.0, 1.4, p.z))
        k = g * (0.93 + 0.07 * n)
        # grime is browner than the brick: pull blue a little more at the base
        return (k, k * (0.995 - 0.01 * (1.0 - g) * 4), k * (0.985 - 0.02 * (1.0 - g) * 4))
    if mat == SLATE:
        n = _wnoise(p * 1.7, seed + 11)
        k = 0.86 + 0.14 * n
        lich = (1.0 - n) * 0.05
        return (k * (1.0 + lich * 0.3), k * (1.0 + lich * 0.6), k * (1.0 - lich))
    if mat == FLAT:
        n = _wnoise(p * 2.3, seed + 23)
        k = 0.8 + 0.2 * n
        return (k, k, k * 0.98)
    return None


def make_object(mb, name, mirror_w=None, ao=True, rays=20, collection=None):
    verts = [v.copy() for v in mb.v]
    faces = [list(f) for f in mb.f]
    if mirror_w is not None:
        for v in verts:
            v.x = mirror_w - v.x
        faces = [list(reversed(f)) for f in faces]
    if ao:
        ao_vals = compute_ao(verts, faces, rays=rays)
    else:
        ao_vals = [[1.0] * len(f) for f in faces]

    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in verts], [], [tuple(f) for f in faces])
    mats = []
    for m in mb.fm:
        if m not in mats:
            mats.append(m)
    for m in mats:
        me.materials.append(get_mat(m))
    me.polygons.foreach_set("material_index", [mats.index(m) for m in mb.fm])
    me.polygons.foreach_set("use_smooth", [bool(s) for s in mb.fs])

    uvl = me.uv_layers.new(name="UVMap")
    col = me.color_attributes.new(name="Col", type="BYTE_COLOR", domain="CORNER")
    uv_flat = []
    col_flat = []
    for fi, f in enumerate(faces):
        pts = [verts[i] for i in f]
        for (u, v) in face_uv(pts, mb.fu[fi]):
            uv_flat += (u, v)
        tint = mb.fc[fi]
        wmat = mb.weather is not None and (mb.fm[fi] in WEATHER_WALL or mb.fm[fi] in WEATHER_ROOF)
        for ci, a in enumerate(ao_vals[fi]):
            if wmat:
                w = weather_rgb(mb.fm[fi], pts[ci], mb.weather)
                col_flat += (min(1.0, tint[0] * w[0]), min(1.0, tint[1] * w[1]), min(1.0, tint[2] * w[2]), a)
            else:
                col_flat += (tint[0], tint[1], tint[2], a)
    uvl.data.foreach_set("uv", uv_flat)
    col.data.foreach_set("color_srgb", col_flat)
    try:
        me.color_attributes.active_color = col
        me.color_attributes.render_color_index = 0
    except Exception:
        pass

    me.transform(Matrix.Rotation(math.pi, 4, "Z"))
    me.update()
    obj = bpy.data.objects.new(name, me)
    (collection or bpy.context.scene.collection).objects.link(obj)
    if any(mb.fs):
        mod = obj.modifiers.new("WeightedNormal", "WEIGHTED_NORMAL")
        mod.keep_sharp = True
        mod.weight = 50
        try:
            mod.mode = "FACE_AREA"
        except Exception:
            pass
    return obj


def tri_count(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


def clear_scene():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for m in list(bpy.data.meshes):
        bpy.data.meshes.remove(m)


def export_fbx(root, objs, path):
    bpy.ops.object.select_all(action="DESELECT")
    for o in [root] + list(objs):
        o.select_set(True)
    bpy.context.view_layer.objects.active = root
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=path,
        use_selection=True,
        object_types={"EMPTY", "MESH"},
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=True,
        use_mesh_modifiers=True,
        mesh_smooth_type="OFF",
        colors_type="SRGB",
        use_tspace=False,
        use_custom_props=False,
        add_leaf_bones=False,
        bake_anim=False,
        path_mode="STRIP",
        embed_textures=False,
    )
