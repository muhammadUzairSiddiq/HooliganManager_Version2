"""WP6b characters: Mixamo downloads -> mobile LOD0/1/2, one atlas + one material each, team kit variants.

    blender -b --factory-startup --python Tools/Blender/NewCity/characters_wp6b/wp6b_chars.py [-- Brian Police_Riot ...]

Sources: D:/Tools/Mixamo_Downloads/WP6b (the developer's Mixamo account, 19 Dec 2026; see Asset_Sources.md).
Output:  Assets/NewCity/Art/Characters/WP6b/Characters/WP6b_<Name>.fbx (+ .meta, Humanoid)
         .../Characters/Textures/T_WP6b_<Name>_<Kit>.png (+ .meta), .../Characters/Materials/M_WP6b_<Name>_<Kit>.mat
         Artifacts/NewCity/Art/characters_wp6b/wp6b_chars.json (tris, bones, kits)
Mixamo frame in Blender after import + apply: z up, the character faces -Y, its left hand is at +X.
"""
import json
import math
import os
import re
import sys
import uuid

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "characters"))
import clib as C  # noqa: E402

SRC = "D:/Tools/Mixamo_Downloads/WP6b"
OUT = os.path.join(C.ROOT, "Assets", "NewCity", "Art", "Characters", "WP6b", "Characters")
TEX = os.path.join(OUT, "Textures")
MATS = os.path.join(OUT, "Materials")
ART = os.path.join(C.ROOT, "Artifacts", "NewCity", "Art", "characters_wp6b")
LIT_GUID = "16d46f25270e3214b9edc56162b2fb0f"     # HooliganCity/Lit
TEX_META = os.path.join(C.ROOT, "Assets", "NewCity", "Art", "Textures", "Livery", "T_Livery_Police_BaseColor.png.meta")
A = 1024                                         # atlas size
TARGET = (7000, 3000, 1000)                      # LOD0 / LOD1 / LOD2 tris

# Kit colours (sRGB): WorldUIStyle team colours (home red, rival blue) darkened to cloth; UK police kit.
HOME, RIVAL = (0.66, 0.08, 0.07), (0.10, 0.27, 0.74)
HIVIS, NAVY, BLACK = (0.84, 0.93, 0.10), (0.07, 0.09, 0.18), (0.05, 0.055, 0.065)
STEWARD = (0.88, 0.46, 0.09)                     # WorldUIStyle steward orange (1, .55, .12) darkened to cloth
SWATCH = (0.5, 0.0, 0.5, 0.25)                   # x, y, w, h of the swatch strip (8 x 4 cells of 64 px)
SW = {"black": (0, 0), "white": (1, 0), "chequer": (2, 0), "silver": (3, 0), "visor": (4, 0), "shield": (5, 0),
      "hivis": (6, 0), "navy": (7, 0), "grey": (0, 1), "lead": (1, 1), "rim": (2, 1)}
SWC = {"black": (.04, .04, .045), "white": (.92, .92, .90), "silver": (.72, .74, .77), "visor": (.16, .19, .24),
       "shield": (.64, .70, .74), "hivis": HIVIS, "navy": NAVY, "grey": (.36, .37, .39), "lead": (.45, .10, .07),
       "rim": (.10, .10, .11)}

LAYOUTS = {1: [(0, .25, 1, .75)],
           2: [(0, .25, 1, .75), (0, 0, .5, .25)],
           5: [(0, .5, .5, .5), (.5, .5, .5, .5), (0, 0, .5, .5), (.5, .25, .25, .25), (.75, .25, .25, .25)]}

FAN_KITS = ("Neutral", "Home", "Rival")
SPECS = {
    "Remy": dict(src="Remy.fbx", height=1.78, body="Body", cover=["Tops", "Bottoms", "Shoes"], drop=["Eyelashes"],
                 hair="Hair", kit="Tops", kits=FAN_KITS,
                 order=["Remy_Body", "Remy_Top", "Remy_Bottom", "Remy_Shoes", "Remy_Hair"]),
    "Brian": dict(src="Ch01_nonPBR.fbx", body="Ch01_Body", cover=["Ch01_Shirt", "Ch01_Pants", "Ch01_Sneakers"],
                  drop=["Ch01_Eyelashes"], kit="Ch01_Shirt", kits=FAN_KITS + ("Steward",)),
    "Megan": dict(src="Ch22_nonPBR.fbx", body="Ch22_Body", cover=["Ch22_Shirt", "Ch22_Pants", "Ch22_Sneakers"],
                  drop=["Ch22_Eyelashes"], hair="Ch22_Hair", hair_thr=.28, kit="Ch22_Shirt", kits=FAN_KITS,
                  order=["Ch22_1001", "Ch22_1002"]),
    "Josh": dict(src="Ch23_nonPBR.fbx", body="Ch23_Body",
                 cover=["Ch23_Suit", "Ch23_Shirt", "Ch23_Pants", "Ch23_Shoes", "Ch23_Belt"],
                 drop=["Ch23_Eyelashes"], hair="Ch23_Hair", kit="Ch23_Suit", kits=FAN_KITS,
                 order=["Ch23_1001", "Ch23_1002"]),
    "Police_Foot": dict(src="Swat.fbx", police=True, helmet=False, cap="peaked", kits=("Patrol",),
                        order=["Soldier_Body", "Soldier_head"]),
    "Police_Riot": dict(src="Swat.fbx", police=True, helmet=True, visor=True, shield=True, baton=True,
                        kits=("Riot",), order=["Soldier_Body", "Soldier_head"]),
    "Police_Handler": dict(src="Swat.fbx", police=True, helmet=False, cap="baseball", lead=True,
                           kits=("Handler",), order=["Soldier_Body", "Soldier_head"]),
    # mounted officer: riding helmet (the Swat helmet, navy, with a short peak), hi-vis vest, black uniform
    "Police_Mounted": dict(src="Swat.fbx", police=True, helmet=True, peak=True, kits=("Mounted",),
                           order=["Soldier_Body", "Soldier_head"]),
}
DROP_BONE = re.compile(r"(HeadTop_End|Toe_End|Eye|Jaw|Neck1|Hand(Thumb|Index|Middle|Ring|Pinky)4)$")


# ---------------------------------------------------------------- helpers

def log(*a):
    print("WP6B", *a, flush=True)


def select_only(objs, active=None):
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = active or objs[0]


def feed_image(mat, socket):
    """The image that feeds a Principled BSDF socket (through mix/multiply nodes)."""
    if not mat or not mat.node_tree:
        return None
    bsdf = next((n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)

    def walk(node, sock, depth):
        s = node.inputs.get(sock)
        if not s or not s.is_linked or depth > 6:
            return None
        n = s.links[0].from_node
        if n.type == "TEX_IMAGE":
            return n.image
        for k in ("Color", "Color1", "A", "Image", "Fac"):
            if k in n.inputs:
                r = walk(n, k, depth + 1)
                if r:
                    return r
        return None
    return walk(bsdf, socket, 0) if bsdf else None


def base_name(img):
    return os.path.splitext(os.path.basename(img.filepath.replace("\\", "/")))[0] if img.filepath else img.name


def pixels(img):
    w, h = img.size
    a = np.empty(w * h * 4, np.float32)
    img.pixels.foreach_get(a)
    return a.reshape(h, w, 4)


def resample(a, tw, th):
    """Box-filter by the integer factor, then bilinear to (th, tw)."""
    h, w = a.shape[:2]
    k = max(1, min(w // tw, h // th))
    if k > 1:
        a = a[:h // k * k, :w // k * k].reshape(h // k, k, w // k, k, a.shape[2]).mean((1, 3))
    h, w = a.shape[:2]
    ys = np.clip((np.arange(th) + .5) * h / th - .5, 0, h - 1)
    xs = np.clip((np.arange(tw) + .5) * w / tw - .5, 0, w - 1)
    y0, x0 = np.floor(ys).astype(int), np.floor(xs).astype(int)
    y1, x1 = np.minimum(y0 + 1, h - 1), np.minimum(x0 + 1, w - 1)
    fy, fx = (ys - y0)[:, None, None], (xs - x0)[None, :, None]
    top = a[y0][:, x0] * (1 - fx) + a[y0][:, x1] * fx
    bot = a[y1][:, x0] * (1 - fx) + a[y1][:, x1] * fx
    return top * (1 - fy) + bot * fy


def raster(tris, size=A, grow=1):
    """Mask of atlas pixels covered by UV triangles (N, 3, 2 in 0-1)."""
    m = np.zeros((size, size), bool)
    for t in tris:
        p = np.asarray(t) * size
        x0, y0 = np.maximum(np.floor(p.min(0)).astype(int), 0)
        x1, y1 = np.minimum(np.ceil(p.max(0)).astype(int), size)
        if x1 <= x0 or y1 <= y0:
            continue
        xs, ys = np.meshgrid(np.arange(x0, x1) + .5, np.arange(y0, y1) + .5)
        a, b, c = p
        d = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
        if abs(d) < 1e-9:
            continue
        l1 = ((b[1] - c[1]) * (xs - c[0]) + (c[0] - b[0]) * (ys - c[1])) / d
        l2 = ((c[1] - a[1]) * (xs - c[0]) + (a[0] - c[0]) * (ys - c[1])) / d
        m[y0:y1, x0:x1] |= (l1 >= -.01) & (l2 >= -.01) & (1 - l1 - l2 >= -.01)
    for _ in range(grow):
        m = m | np.roll(m, 1, 0) | np.roll(m, -1, 0) | np.roll(m, 1, 1) | np.roll(m, -1, 1)
    return m


def recolour(atlas, mask, rgb, lo=.30, hi=1.7):
    """Paints the masked pixels in rgb, keeping their folds and shading (luma relative to the median)."""
    if not mask.any():
        return
    px = atlas[mask][:, :3]
    lum = px @ np.array([.299, .587, .114], np.float32)
    shade = np.clip(lum / max(float(np.median(lum)), 1e-3), lo, hi)
    atlas[mask, :3] = np.clip(np.asarray(rgb, np.float32)[None, :] * shade[:, None], 0, 1)


def hsv(a):
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    mx, mn = a[..., :3].max(-1), a[..., :3].min(-1)
    d = mx - mn + 1e-6
    h = np.where(mx == r, (g - b) / d % 6, np.where(mx == g, (b - r) / d + 2, (r - g) / d + 4)) * 60
    return h, d / (mx + 1e-6), mx


def sw_uv(name, fu=.5, fv=.5):
    cx, cy = SW[name]
    x, y, w, h = SWATCH
    return x + (cx + .1 + .8 * fu) * w / 8, y + (cy + .1 + .8 * fv) * h / 4


def height(objs):
    zs = [(o.matrix_world @ v.co).z for o in objs for v in o.data.vertices]
    return max(zs) - min(zs), min(zs)


# ---------------------------------------------------------------- load, scale, skeleton

def load(spec):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = 30
    bpy.ops.import_scene.fbx(filepath=os.path.join(SRC, spec["src"]), use_anim=False)
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    if arm.animation_data:
        arm.animation_data_clear()
    select_only([arm] + meshes, arm)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    h, z0 = height(meshes)
    if spec.get("height") and abs(h - spec["height"]) > .05:
        k = spec["height"] / h
        arm.scale = (k, k, k)
        select_only([arm] + meshes, arm)
        bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
        log("rescaled", spec["src"], f"{h:.3f} -> {height(meshes)[0]:.3f} m")
    return arm, {o.name: o for o in meshes}


def clean_bones(arm, meshes):
    """Drops end, eye, jaw, Neck1 and finger-tip bones (weights go to the kept parent); renames to mixamorig:."""
    bones = arm.data.bones
    drop = [b.name for b in bones if DROP_BONE.search(b.name.split(":")[-1])]
    parent = {n: bones[n].parent.name if bones[n].parent else None for n in drop}

    def kept(n):
        p = parent[n]
        while p in parent:
            p = parent[p]
        return p
    for m in meshes:
        for n in drop:
            g = m.vertex_groups.get(n)
            if not g:
                continue
            pn = kept(n)
            pg = m.vertex_groups.get(pn) or m.vertex_groups.new(name=pn)
            gi = g.index
            for v in m.data.vertices:
                for e in v.groups:
                    if e.group == gi and e.weight > 0:
                        pg.add([v.index], e.weight, "ADD")
            m.vertex_groups.remove(g)
    select_only([arm])
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm.data.edit_bones
    for n in drop:
        b = eb.get(n)
        if not b:
            continue
        for c in list(b.children):
            c.use_connect = False
            c.parent = b.parent
        eb.remove(b)
    bpy.ops.object.mode_set(mode="OBJECT")
    for b in arm.data.bones:
        b.name = "mixamorig:" + b.name.split(":")[-1]
    for m in meshes:   # bone renames rename the groups of skinned children; make sure
        for g in m.vertex_groups:
            if ":" in g.name and not g.name.startswith("mixamorig:"):
                g.name = "mixamorig:" + g.name.split(":")[-1]
    return len(arm.data.bones)


# ---------------------------------------------------------------- geometry clean-up

def delete_faces(obj, pred):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.faces.ensure_lookup_table()
    dead = [f for f in bm.faces if pred(f)]
    bmesh.ops.delete(bm, geom=dead, context="FACES")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bm.to_mesh(obj.data)
    bm.free()
    return len(dead)


def cull_hidden(body, covers, reach=0.045):
    """Removes body skin that every one of its vertices shows is under clothing (ray along the normal hits cloth)."""
    verts, polys = [], []
    for c in covers:
        base = len(verts)
        verts += [c.matrix_world @ v.co for v in c.data.vertices]
        polys += [[base + i for i in p.vertices] for p in c.data.polygons]
    bvh = BVHTree.FromPolygons(verts, polys)
    mw = body.matrix_world
    nm = mw.to_3x3()
    covered = set()
    for v in body.data.vertices:
        p, n = mw @ v.co, (nm @ v.normal).normalized()
        if bvh.ray_cast(p - n * 0.002, n, reach)[0] is not None:
            covered.add(v.index)
    return delete_faces(body, lambda f: all(v.index in covered for v in f.verts))


def filter_hair(obj, thr=0.45):
    """Keeps only the dense hair cards (opacity map >= thr at the face corners and centre): opaque, one material."""
    img = feed_image(obj.material_slots[0].material, "Alpha") if obj.material_slots else None
    if not img:
        return 0
    op = pixels(img)[..., 0]
    h, w = op.shape
    uvl = obj.data.uv_layers.active.data

    def a(u, v):
        return op[min(int((v % 1) * h), h - 1), min(int((u % 1) * w), w - 1)]
    keep = set()
    for p in obj.data.polygons:
        uvs = [uvl[i].uv for i in p.loop_indices]
        cu, cv = sum(u.x for u in uvs) / len(uvs), sum(u.y for u in uvs) / len(uvs)
        s = [a(u.x, u.y) for u in uvs] + [a(cu, cv)] * 2
        if sum(s) / len(s) >= thr:
            keep.add(p.index)
    return delete_faces(obj, lambda f: f.index not in keep)


# ---------------------------------------------------------------- atlas

def atlas_uv(objs, order):
    """Gives every kept mesh an 'Atlas' UV layer (each source image gets one tile); returns the tile map."""
    imgs = {}
    for o in objs:
        for s in o.material_slots:
            img = feed_image(s.material, "Base Color")
            if img:
                imgs[base_name(img)] = img

    def rank(n):
        for i, key in enumerate(order or []):
            if n.startswith(key):
                return i
        return 99
    names = sorted(imgs, key=lambda n: (rank(n), -imgs[n].size[0] * imgs[n].size[1], n))
    tiles = {n: LAYOUTS[len(names)][i] for i, n in enumerate(names)}
    for o in objs:
        me = o.data
        src = next((u for u in me.uv_layers if u.active_render), me.uv_layers.active)
        dst = me.uv_layers.new(name="Atlas")
        sd, dd = src.data, dst.data
        slot_tile = [tiles.get(base_name(feed_image(s.material, "Base Color")) if feed_image(s.material, "Base Color")
                               else "", (.5, 0, .0, .0)) for s in o.material_slots]
        for p in me.polygons:
            tx, ty, tw, th = slot_tile[p.material_index] if slot_tile else (0, 0, 1, 1)
            uvs = [sd[i].uv.copy() for i in p.loop_indices]
            fu = math.floor(sum(u.x for u in uvs) / len(uvs))
            fv = math.floor(sum(u.y for u in uvs) / len(uvs))
            for i, u in zip(p.loop_indices, uvs):
                dd[i].uv = (tx + min(max(u.x - fu, 0), 1) * tw, ty + min(max(u.y - fv, 0), 1) * th)
        for u in [u for u in me.uv_layers if u.name != "Atlas"]:
            me.uv_layers.remove(u)
        me.uv_layers.active = me.uv_layers["Atlas"]
        me.uv_layers["Atlas"].active_render = True
    return tiles, imgs


def uv_tris(objs, face_pred=lambda o, p: True):
    out = []
    for o in objs:
        uv = o.data.uv_layers["Atlas"].data
        for p in o.data.polygons:
            if not face_pred(o, p):
                continue
            li = list(p.loop_indices)
            for k in range(1, len(li) - 1):
                out.append([tuple(uv[li[0]].uv), tuple(uv[li[k]].uv), tuple(uv[li[k + 1]].uv)])
    return out


def base_atlas(tiles, imgs):
    at = np.zeros((A, A, 4), np.float32)
    at[..., 3] = 1
    for n, (tx, ty, tw, th) in tiles.items():
        x0, y0, w, h = int(tx * A), int(ty * A), int(tw * A), int(th * A)
        at[y0:y0 + h, x0:x0 + w, :3] = resample(pixels(imgs[n]), w, h)[..., :3]
    x, y, w, h = (int(v * A) for v in SWATCH)
    cw, chh = w // 8, h // 4
    for name, (cx, cy) in SW.items():
        cell = at[y + cy * chh:y + (cy + 1) * chh, x + cx * cw:x + (cx + 1) * cw, :3]
        if name == "chequer":
            yy, xx = np.mgrid[0:chh, 0:cw]
            ck = ((yy // (chh // 2)) + (xx // (cw // 2))) % 2
            cell[:] = np.where(ck[..., None] == 1, SWC["white"], SWC["black"])
        else:
            cell[:] = SWC[name]
    return at


def save_png(arr, path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    img = bpy.data.images.new(os.path.basename(path), arr.shape[1], arr.shape[0], alpha=False)
    img.pixels.foreach_set(np.clip(arr, 0, 1).astype(np.float32).ravel())
    img.file_format = "PNG"
    img.filepath_raw = path
    img.save()
    bpy.data.images.remove(img)


# ---------------------------------------------------------------- police kit pieces (rigid, one bone each)

def acc(name, arm, bone, build):
    """build(bm, uv_of) makes faces; uv_of(face, swatch, fus, fvs) maps a face to a swatch cell."""
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("Atlas")

    def uv_of(f, sw, fus=None, fvs=None):
        for k, l in enumerate(f.loops):
            fu = fus[k] if fus else .5
            fv = fvs[k] if fvs else .5
            l[uvl].uv = sw_uv(sw, fu, fv)
    build(bm, uv_of)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    o.parent = arm
    o.modifiers.new("Armature", "ARMATURE").object = arm
    o.vertex_groups.new(name=bone).add(list(range(len(me.vertices))), 1.0, "REPLACE")
    return o


def ellipse_ring(cx, cy, rx, ry, z, n, start=0.0, span=2 * math.pi, closed=True):
    k = n if closed else n + 1
    return [Vector((cx + rx * math.sin(start + span * i / n), cy - ry * math.cos(start + span * i / n), z))
            for i in range(k)]


def strip(bm, uv_of, lo, hi, sw, closed=True, both=False, chequer=False):
    n = len(lo)
    vl = [bm.verts.new(p) for p in lo]
    vh = [bm.verts.new(p) for p in hi]
    for i in range(n if closed else n - 1):
        j = (i + 1) % n
        f = bm.faces.new((vl[i], vl[j], vh[j], vh[i]))
        uv_of(f, sw, [0, 1, 1, 0] if chequer else None, [0, 0, 1, 1] if chequer else None)
    if both:   # back faces on their own vertices (bmesh refuses a second face on the same four)
        bl = [bm.verts.new(p) for p in lo]
        bh = [bm.verts.new(p) for p in hi]
        for i in range(n if closed else n - 1):
            j = (i + 1) % n
            uv_of(bm.faces.new((bh[i], bh[j], bl[j], bl[i])), sw)


def quad2(bm, uv_of, pts, sw, sw_back=None):
    """Double-sided quad: front and back on their own vertices."""
    uv_of(bm.faces.new([bm.verts.new(p) for p in pts]), sw)
    uv_of(bm.faces.new([bm.verts.new(p) for p in reversed(pts)]), sw_back or sw)


def cap_disc(bm, uv_of, ring, sw, up=True):
    vs = [bm.verts.new(p) for p in ring]
    f = bm.faces.new(vs if up else list(reversed(vs)))
    uv_of(f, sw)


def head_box(meshes):
    h = meshes["Soldier_head"]
    pts = [h.matrix_world @ h.data.vertices[i].co for p in h.data.polygons if p.material_index == 1
           for i in p.vertices]
    return (min(p.x for p in pts), max(p.x for p in pts), min(p.y for p in pts), max(p.y for p in pts),
            min(p.z for p in pts), max(p.z for p in pts))


def peaked_cap(arm, hb):
    x0, x1, y0, y1, z0, z1 = hb
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2 + .004
    rx, ry = (x1 - x0) / 2 + .016, (y1 - y0) / 2 + .016
    zb = z1 - .072

    def build(bm, uv_of):
        n = 16
        band = ellipse_ring(cx, cy, rx, ry, zb, n), ellipse_ring(cx, cy, rx, ry, zb + .036, n)
        strip(bm, uv_of, band[0], band[1], "chequer", chequer=True)
        crown_top = ellipse_ring(cx, cy - .006, rx + .012, ry + .014, z1 + .028, n)
        strip(bm, uv_of, band[1], crown_top, "black")
        cap_disc(bm, uv_of, crown_top, "black")
        peak = ellipse_ring(cx, cy, rx * .92, ry + .055, zb + .004, 8, -math.pi / 2, math.pi, closed=False)
        inner = ellipse_ring(cx, cy, rx * .92, ry, zb + .006, 8, -math.pi / 2, math.pi, closed=False)
        for i in range(8):
            quad2(bm, uv_of, [inner[i], inner[i + 1], peak[i + 1] - Vector((0, 0, .018)),
                              peak[i] - Vector((0, 0, .018))], "black")
        bx = [Vector((cx - .016, cy - ry - .001, zb + .040)), Vector((cx + .016, cy - ry - .001, zb + .040)),
              Vector((cx + .016, cy - ry - .001, zb + .066)), Vector((cx - .016, cy - ry - .001, zb + .066))]
        uv_of(bm.faces.new([bm.verts.new(p) for p in bx]), "silver")
    return acc("Cap", arm, "mixamorig:Head", build)


def baseball_cap(arm, hb):
    x0, x1, y0, y1, z0, z1 = hb
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2 + .004
    rx, ry = (x1 - x0) / 2 + .012, (y1 - y0) / 2 + .012
    zb = z1 - .060

    def build(bm, uv_of):
        n, rings = 14, []
        for k in range(5):
            t = k / 4 * math.pi / 2
            rings.append(ellipse_ring(cx, cy, rx * math.cos(t) + .001, ry * math.cos(t) + .001,
                                      zb + (z1 + .022 - zb) * math.sin(t), n))
        for k in range(4):
            strip(bm, uv_of, rings[k], rings[k + 1], "navy")
        peak = ellipse_ring(cx, cy, rx * .85, ry + .075, zb + .004, 8, -math.pi / 2, math.pi, closed=False)
        inner = ellipse_ring(cx, cy, rx * .85, ry, zb + .006, 8, -math.pi / 2, math.pi, closed=False)
        for i in range(8):
            quad2(bm, uv_of, [inner[i], inner[i + 1], peak[i + 1] - Vector((0, 0, .010)),
                              peak[i] - Vector((0, 0, .010))], "navy")
    return acc("Cap", arm, "mixamorig:Head", build)


def riot_visor(arm, hb):
    x0, x1, y0, y1, z0, z1 = hb
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    rx, ry = (x1 - x0) / 2 + .045, (y1 - y0) / 2 + .040

    def build(bm, uv_of):
        lo = ellipse_ring(cx, cy, rx, ry, z0 + .010, 10, -1.25, 2.5, closed=False)
        hi = ellipse_ring(cx, cy, rx + .004, ry + .008, z1 - .055, 10, -1.25, 2.5, closed=False)
        strip(bm, uv_of, lo, hi, "visor", closed=False, both=True)
    return acc("Visor", arm, "mixamorig:Head", build)


def helmet_peak(arm, hb):
    """Short riding-helmet peak over the brow, on the front half of the helmet rim."""
    x0, x1, y0, y1, z0, z1 = hb
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    rx, ry = (x1 - x0) / 2 + .040, (y1 - y0) / 2 + .036
    zb = z1 - .012

    def build(bm, uv_of):
        inner = ellipse_ring(cx, cy, rx, ry, zb, 8, -math.pi / 2, math.pi, closed=False)
        outer = ellipse_ring(cx, cy, rx * .96, ry + .058, zb - .016, 8, -math.pi / 2, math.pi, closed=False)
        for i in range(8):
            quad2(bm, uv_of, [inner[i], inner[i + 1], outer[i + 1], outer[i]], "black")
    return acc("Peak", arm, "mixamorig:Head", build)


def baton(arm):
    hand = arm.data.bones["mixamorig:RightHand"]
    fwd = (hand.tail_local - hand.head_local).normalized()
    c = hand.head_local + fwd * .085 + Vector((0, 0, -.025))

    def build(bm, uv_of):
        n = 6
        ring = lambda y, r: [c + Vector((r * math.cos(2 * math.pi * i / n), y, r * math.sin(2 * math.pi * i / n)))
                             for i in range(n)]  # noqa: E731
        a, b = ring(.10, .016), ring(-.46, .014)
        strip(bm, uv_of, b, a, "rim")
        cap_disc(bm, uv_of, list(reversed(a)), "rim")
        cap_disc(bm, uv_of, b, "rim")
    return acc("Baton", arm, "mixamorig:RightHand", build)


def shield(arm):
    """Long shield. Placed in the posed frame of Mixamo 'Sword And Shield Walk' (face to -Y, upright, in front of
    the left forearm), then mapped back to the T-pose through the forearm bone, so the clip holds it right."""
    ref = load_pose_reference("Swat@Sword And Shield Walk.fbx", "mixamorig:LeftForeArm", frame=10)
    rest_fa = arm.data.bones["mixamorig:LeftForeArm"]
    m_rest = Matrix.Translation(rest_fa.head_local) @ rest_fa.matrix_local.to_3x3().normalized().to_4x4()
    pose_m, wrist = ref
    w, h, bulge = .56, .95, .05
    centre = wrist + Vector((-.02, -.10, -.02))

    def to_rest(p):
        return m_rest @ (pose_m.inverted() @ p)

    def build(bm, uv_of):
        cols, rows = 6, 2
        grid = [[to_rest(centre + Vector(((k / cols - .5) * w, -bulge * (1 - (2 * (k / cols - .5)) ** 2),
                                         (r / rows - .5) * h))) for k in range(cols + 1)] for r in range(rows + 1)]
        for r in range(rows):
            for k in range(cols):
                quad2(bm, uv_of, [grid[r][k + 1], grid[r][k], grid[r + 1][k], grid[r + 1][k + 1]], "shield", "grey")
        band = [centre + Vector((s * w * .9, -bulge - .004, .18)) for s in (-.5, .5)]
        q = [band[0], band[1], band[1] + Vector((0, 0, .09)), band[0] + Vector((0, 0, .09))]
        uv_of(bm.faces.new([bm.verts.new(to_rest(p)) for p in reversed(q)]), "white")
    return acc("Shield", arm, "mixamorig:LeftForeArm", build)


_POSE_CACHE = {}


def load_pose_reference(clip, bone, frame):
    """World matrix (unit scale) of a bone in a Mixamo clip frame, and its tail (the wrist), in metres."""
    key = (clip, bone, frame)
    if key in _POSE_CACHE:
        return _POSE_CACHE[key]
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(SRC, clip))
    new = [o for o in bpy.data.objects if o not in before]
    carm = next(o for o in new if o.type == "ARMATURE")
    bpy.context.scene.frame_set(frame)
    bpy.context.view_layer.update()
    pb = next(p for p in carm.pose.bones if p.name.split(":")[-1] == bone.split(":")[-1])
    mw = carm.matrix_world @ pb.matrix
    m = Matrix.Translation(mw.translation) @ mw.to_3x3().normalized().to_4x4()
    tail = carm.matrix_world @ pb.tail
    # the clip has no root offset in place; put its feet on the floor like ours
    for o in new:
        bpy.data.objects.remove(o, do_unlink=True)
    for a in [a for a in bpy.data.actions if a.users == 0]:
        bpy.data.actions.remove(a)
    _POSE_CACHE[key] = (m, tail)
    return m, tail


def lead_coil(arm):
    hips = arm.data.bones["mixamorig:Hips"].head_local
    c = hips + Vector((.17, -.02, -.10))

    def build(bm, uv_of):
        for k in range(2):
            lo = [c + Vector((0, .045 * math.cos(t), .045 * math.sin(t) + k * .012)) for t in
                  (2 * math.pi * i / 8 for i in range(8))]
            hi = [p + Vector((.018, 0, 0)) for p in lo]
            strip(bm, uv_of, lo, hi, "lead", both=True)
    return acc("Lead", arm, "mixamorig:Hips", build)


# ---------------------------------------------------------------- unity files

def keep_guid(meta):
    if os.path.exists(meta):
        for line in open(meta, encoding="utf-8"):
            if line.startswith("guid:"):
                return line.split()[1]
    return uuid.uuid4().hex


def write_texture_meta(png):
    t = open(TEX_META, encoding="utf-8").read()
    t = re.sub(r"^guid: \w+", "guid: " + keep_guid(png + ".meta"), t, flags=re.M)
    t = re.sub(r"(  maxTextureSize: )\d+", r"\g<1>1024", t)
    t = re.sub(r"(buildTarget: (Android|iOS)\n    maxTextureSize: )\d+", r"\g<1>512", t)   # mobile: 512
    open(png + ".meta", "w", encoding="utf-8", newline="\n").write(t)
    return re.search(r"^guid: (\w+)", t, flags=re.M).group(1)


def write_material(name, tex_guid):
    path = os.path.join(MATS, name + ".mat")
    os.makedirs(MATS, exist_ok=True)
    guid = keep_guid(path + ".meta")
    mat = f"""%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!21 &2100000
Material:
  serializedVersion: 8
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name: {name}
  m_Shader: {{fileID: 4800000, guid: {LIT_GUID}, type: 3}}
  m_Parent: {{fileID: 0}}
  m_ModifiedSerializedProperties: 0
  m_ValidKeywords: []
  m_InvalidKeywords: []
  m_LightmapFlags: 4
  m_EnableInstancingVariants: 1
  m_DoubleSidedGI: 0
  m_CustomRenderQueue: -1
  stringTagMap: {{}}
  disabledShaderPasses: []
  m_LockedProperties:
  m_SavedProperties:
    serializedVersion: 3
    m_TexEnvs:
    - _BaseMap:
        m_Texture: {{fileID: 2800000, guid: {tex_guid}, type: 3}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _BumpMap:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _EmissionMap:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _MaskMap:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    m_Ints: []
    m_Floats:
    - _BumpScale: 1
    - _Cutoff: 0.5
    - _EmissionAtlasCells: 0
    - _EmissionVertexTint: 0
    - _Metallic: 0
    - _OcclusionStrength: 1
    - _Smoothness: 0.22
    - _UseEmission: 0
    - _UseMaskMap: 0
    - _UseNormalMap: 0
    - _VertexAO: 0
    - _VertexTint: 0
    - _WetResponse: 0
    m_Colors:
    - _BaseColor: {{r: 1, g: 1, b: 1, a: 1}}
    - _EmissionColor: {{r: 0, g: 0, b: 0, a: 1}}
  m_BuildTextureStacks: []
  m_AllowLocking: 1
"""
    open(path, "w", encoding="utf-8", newline="\n").write(mat)
    open(path + ".meta", "w", encoding="utf-8", newline="\n").write(
        f"fileFormatVersion: 2\nguid: {guid}\nNativeFormatImporter:\n  externalObjects: {{}}\n"
        f"  mainObjectFileID: 2100000\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n")
    return guid


def write_model_meta(fbx, slot, mat_guid):
    C.write_model_meta(fbx, 3)
    meta = fbx + ".meta"
    t = open(meta, encoding="utf-8").read()
    t = re.sub(r"(      name: )M_Character\n    second: \{fileID: 2100000, guid: \w+, type: 2\}",
               rf"\g<1>{slot}\n    second: {{fileID: 2100000, guid: {mat_guid}, type: 2}}", t)
    assert slot in t
    open(meta, "w", encoding="utf-8", newline="\n").write(t)


# ---------------------------------------------------------------- build one character

def build(name, only=None):
    """only: build just these kits' textures and materials and keep the FBX as it is."""
    spec = SPECS[name]
    arm, meshes = load(spec)
    nb = clean_bones(arm, list(meshes.values()))
    for d in spec.get("drop", []):
        bpy.data.objects.remove(meshes.pop(d), do_unlink=True)
    stats = {"bones": nb}
    if spec.get("body"):
        stats["body_hidden_faces_removed"] = cull_hidden(meshes[spec["body"]], [meshes[c] for c in spec["cover"]])
    if spec.get("hair"):
        stats["hair_cards_removed"] = filter_hair(meshes[spec["hair"]], spec.get("hair_thr", .45))
    helmet_tris = []
    if spec.get("police"):
        hb = head_box(meshes)
        head = meshes["Soldier_head"]
        if not spec.get("helmet"):
            delete_faces(head, lambda f: f.material_index == 0)
    tiles, imgs = atlas_uv(list(meshes.values()), spec.get("order"))
    kit_masks = {}
    if spec.get("kit"):
        kit_masks["shirt"] = raster(uv_tris([meshes[spec["kit"]]]))
    if spec.get("police"):
        body = meshes["Soldier_body"]
        mw = body.matrix_world
        torso = lambda o, p: 1.00 < (mw @ p.center).z < 1.50 and abs((mw @ p.center).x) < .24  # noqa: E731
        kit_masks["torso"] = raster(uv_tris([body], torso), grow=0)
        kit_masks["uniform_region"] = raster(uv_tris([body]), grow=0)
        if spec.get("helmet"):
            kit_masks["helmet"] = raster(uv_tris([head], lambda o, p: p.material_index == 0))
    stats["tiles"] = {k: v for k, v in tiles.items()}
    # police kit pieces (after the atlas, their UVs already point at the swatch strip)
    extra = []
    if spec.get("cap") == "peaked":
        extra.append(peaked_cap(arm, hb))
    if spec.get("cap") == "baseball":
        extra.append(baseball_cap(arm, hb))
    if spec.get("visor"):
        extra.append(riot_visor(arm, hb))
    if spec.get("peak"):
        extra.append(helmet_peak(arm, hb))
    if spec.get("baton"):
        extra.append(baton(arm))
    if spec.get("shield"):
        extra.append(shield(arm))
    if spec.get("lead"):
        extra.append(lead_coil(arm))
    # join into LOD0 and decimate
    parts = list(meshes.values()) + extra
    for p in parts:
        for m in [m for m in p.modifiers if m.type != "ARMATURE"]:
            p.modifiers.remove(m)
    select_only(parts, parts[0])
    bpy.ops.object.join()
    lod0 = bpy.context.view_layer.objects.active
    lod0.name = lod0.data.name = f"WP6b_{name}_LOD0"
    me = lod0.data
    for u in [u for u in me.uv_layers if u.name != "Atlas"]:
        me.uv_layers.remove(u)
    slot_name = f"M_WP6b_{name}"
    mat = bpy.data.materials.new(slot_name)
    me.materials.clear()
    me.materials.append(mat)
    for p in me.polygons:
        p.material_index = 0
        p.use_smooth = True
    if me.has_custom_normals:
        select_only([lod0])
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    raw = C.tri_count(lod0)
    stats["source_tris_after_cleanup"] = raw
    C.decimate(lod0, TARGET[0] / raw)
    lods = [lod0]
    for i, t in enumerate(TARGET[1:], 1):
        o = C.copy_obj(lod0, f"WP6b_{name}_LOD{i}")
        C.decimate(o, t / C.tri_count(o))
        lods.append(o)
    for o in lods:
        C.limit_weights(o, 4)
        o.parent = arm
        if not any(m.type == "ARMATURE" for m in o.modifiers):
            o.modifiers.new("Armature", "ARMATURE").object = arm
        for m in o.modifiers:
            if m.type == "ARMATURE":
                m.object = arm
    stats["lod_tris"] = [C.tri_count(o) for o in lods]
    arm.name = f"WP6b_{name}"
    # atlas textures and materials per kit
    at = base_atlas(tiles, imgs)
    kit_out = {}
    for kit in [k for k in spec["kits"] if not only or k in only]:
        a = at.copy()
        if kit == "Home":
            recolour(a, kit_masks["shirt"], HOME)
        elif kit == "Rival":
            recolour(a, kit_masks["shirt"], RIVAL)
        elif kit == "Steward":
            recolour(a, kit_masks["shirt"], STEWARD)
        elif spec.get("police"):
            hue, sat, val = hsv(a)
            region = kit_masks["uniform_region"]
            blue = region & (hue > 175) & (hue < 240) & (sat > .12) & (val > .12)
            vest = kit_masks["torso"] & (sat < .28) & (val < .40)
            recolour(a, blue, NAVY if kit == "Riot" else BLACK, lo=.45, hi=1.5)
            recolour(a, vest, HIVIS, lo=.55, hi=1.25)
            if "helmet" in kit_masks:
                recolour(a, kit_masks["helmet"], NAVY, lo=.5, hi=1.6)
        png = os.path.join(TEX, f"T_WP6b_{name}_{kit}.png")
        save_png(a, png)
        tg = write_texture_meta(png)
        kit_out[kit] = write_material(f"M_WP6b_{name}_{kit}", tg)
    fbx = os.path.join(OUT, f"WP6b_{name}.fbx")
    if not only:
        C.export_fbx([arm] + lods, fbx)
        write_model_meta(fbx, slot_name, kit_out[spec["kits"][0]])
    stats["kits"] = list(spec["kits"])
    stats["height_m"] = round(height([lod0])[0], 3)
    log(name, json.dumps(stats))
    return stats


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    names = [a for a in argv if a in SPECS] or list(SPECS)
    only = [a.split("=", 1)[1] for a in argv if a.startswith("--only-kit=")] or None
    os.makedirs(ART, exist_ok=True)
    rep = os.path.join(ART, "wp6b_chars.json")
    allstats = json.load(open(rep)) if os.path.exists(rep) else {}
    for n in names:
        allstats[n] = build(n, only)
        json.dump(allstats, open(rep, "w"), indent=1)
    log("DONE", ", ".join(names))


main()
