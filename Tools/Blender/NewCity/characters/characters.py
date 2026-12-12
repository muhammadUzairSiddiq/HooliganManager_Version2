"""WP6 characters: Quaternius Universal Base Characters (CC0) reskinned into Harbourne looks.

  blender.exe -b --factory-startup --python characters.py -- [Look ...]
Output: Assets/NewCity/Art/Characters/<Look>.fbx (armature + <Look>_LOD0/1/2 skinned meshes, one slot
M_Character, colour in vertex colour `Col`). Rig = Quaternius/UE-mannequin 65 bones, T-pose, imported
as Humanoid through the .meta written next to the FBX. Tri log: Artifacts/NewCity/Art/characters/tri_counts.txt
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import clib as C  # noqa: E402

LOG = os.path.join(C.ART, "tri_counts.txt")

SKIN = [(226, 178, 144), (196, 142, 106), (140, 94, 66), (88, 58, 42)]
HAIR = {"brown": (64, 44, 30), "black": (26, 24, 24), "blonde": (196, 160, 98), "ginger": (150, 72, 34),
        "grey": (140, 138, 134)}
RED, WHITE, BLUE = (196, 22, 30), (236, 236, 232), (28, 70, 172)
JEANS, JEANS_D, BLACK = (54, 74, 112), (38, 46, 66), (30, 30, 34)
HIVIS, SILVER, ORANGE = (214, 230, 26), (186, 188, 190), (240, 110, 20)
NAVY, JACKET, TRAINER = (30, 34, 46), (44, 48, 54), (232, 232, 228)

# body = M/F, skin index, hair style + colour, torso, sleeves (None = same as torso), sleeve "short"/"long",
# legs, shoes, hands (None = skin), bands (hi-vis stripes), accessories
LOOKS = {
    "Fan_Home_A": dict(body="M", skin=0, hair=("Buzzed", "brown"), torso=RED, sleeve="short", legs=JEANS,
                       shoes=TRAINER, acc=["scarf_home"]),
    "Fan_Home_B": dict(body="M", skin=2, hair=("SimpleParted", "black"), torso=WHITE, trim=RED, sleeve="short",
                       legs=JEANS_D, shoes=BLACK, acc=["scarf_home"]),
    "Fan_Home_C": dict(body="M", skin=1, hair=("Buzzed", "ginger"), beard=True, torso=JACKET, sleeve="long",
                       legs=JEANS, shoes=TRAINER, acc=["scarf_home"]),
    "Fan_Home_F": dict(body="F", skin=0, hair=("Long", "blonde"), torso=RED, sleeve="short", legs=JEANS,
                       shoes=TRAINER, acc=["scarf_home"]),
    "Fan_Rival_A": dict(body="M", skin=0, hair=("Buzzed", "black"), torso=BLUE, sleeve="short", legs=JEANS,
                        shoes=TRAINER, acc=["scarf_rival"]),
    "Fan_Rival_B": dict(body="M", skin=3, hair=("Buzzed", "black"), beard=True, torso=JACKET, sleeve="long",
                        legs=BLACK, shoes=TRAINER, acc=["scarf_rival"]),
    "Police_Patrol": dict(body="M", skin=1, hair=("Buzzed", "brown"), torso=HIVIS, sleeve="long", legs=BLACK,
                          shoes=BLACK, belt=BLACK, bands=True, acc=["cap"]),
    "Police_Patrol_F": dict(body="F", skin=2, hair=("Buns", "black"), torso=HIVIS, sleeve="long", legs=BLACK,
                            shoes=BLACK, belt=BLACK, bands=True, acc=["cap"]),
    "Police_Riot": dict(body="M", skin=0, hair=("Buzzed", "brown"), torso=NAVY, vest=HIVIS, sleeve="long",
                        legs=NAVY, shoes=BLACK, hands=BLACK, belt=BLACK,
                        acc=["helmet", "pads", "shield", "baton"]),
    "Police_Mounted": dict(body="M", skin=0, hair=("Buzzed", "brown"), torso=HIVIS, sleeve="long", legs=BLACK,
                           shoes=BLACK, boots_high=True, hands=BLACK, bands=True, acc=["riding_helmet"]),
    "Steward": dict(body="M", skin=2, hair=("SimpleParted", "black"), torso=ORANGE, sleeves_col=JACKET,
                    sleeve="long", legs=BLACK, shoes=BLACK, acc=[]),
}

# body decimation ratio per LOD (12.5k source tris) and hair ratio
BODY_RATIO = (0.42, 0.15, 0.05)
HAIR_RATIO = (0.6, 0.25, 0.08)


class Frame:
    """Body landmarks from the rest-pose armature (T-pose, facing -Y, z up)."""

    def __init__(self, arm, body):
        b = {bn.name: arm.matrix_world @ bn.head_local for bn in arm.data.bones}
        self.b = b
        self.belt = b["pelvis"].z + 0.01
        self.shoe = b["foot_l"].z + 0.07
        self.knee = b["calf_l"].z
        self.collar = b["neck_01"].z - 0.005
        self.wrist = b["hand_l"].x - 0.015
        self.elbow = b["lowerarm_l"].x
        self.short = b["upperarm_l"].x + 0.45 * (b["lowerarm_l"].x - b["upperarm_l"].x)
        self.arm_z = b["upperarm_l"].z - 0.13
        self.arm_x = b["upperarm_l"].x - 0.03
        vs = [body.matrix_world @ v.co for v in body.data.vertices]
        head = [v for v in vs if v.z > self.collar + 0.06]
        self.head_top = max(v.z for v in head)
        self.head_c = Vector((sum(v.x for v in head) / len(head), sum(v.y for v in head) / len(head),
                              (self.head_top + min(v.z for v in head)) / 2))
        self.head_r = max(max(abs(v.x - self.head_c.x) for v in head), max(abs(v.y - self.head_c.y) for v in head))
        chest = [v for v in vs if abs(v.z - (b["spine_03"].z - 0.03)) < 0.03 and abs(v.x) < 0.12]
        self.chest_front = min(v.y for v in chest)
        self.chest_back = max(v.y for v in chest)
        self.height = max(v.z for v in vs)


def region_colour(f, look, p):
    """Colour of a face by its rest-pose centre p."""
    skin = SKIN[look["skin"]]
    x = abs(p.x)
    torso = look["torso"]
    sleeves = look.get("sleeves_col") or torso
    if x > f.arm_x and p.z > f.arm_z:  # arm (T-pose: horizontal)
        if x > f.wrist:
            return look.get("hands") or skin
        bare = look["sleeve"] == "short" and x > f.short
        if bare:
            return skin
        if look.get("trim") and look["sleeve"] == "short" and x > f.short - 0.03:
            return look["trim"]
        if look.get("bands") and abs(x - (f.elbow - 0.06)) < 0.025:
            return SILVER
        return sleeves
    if p.z > f.collar:
        return skin
    if p.z < f.shoe or (look.get("boots_high") and p.z < f.knee - 0.02):
        return look["shoes"]
    if look.get("belt") and abs(p.z - f.belt) < 0.03:
        return look["belt"]
    if p.z < f.belt:
        return look["legs"]
    if look.get("bands"):
        span = f.collar - f.belt
        for t in (0.18, 0.40):
            if abs(p.z - (f.belt + span * t)) < 0.022:
                return SILVER
    if look.get("vest") and f.belt + 0.06 < p.z < f.collar - 0.05:
        return look["vest"]
    if look.get("trim") and p.z > f.collar - 0.03:
        return look["trim"]
    return torso


def region_planes(f, look):
    """Cut lines along the colour borders, so regions end on straight edges."""
    zs = [f.shoe, f.collar]
    if look.get("belt"):
        zs += [f.belt - 0.03, f.belt + 0.03]
    else:
        zs.append(f.belt)
    if look.get("boots_high"):
        zs.append(f.knee - 0.02)
    if look.get("bands"):
        span = f.collar - f.belt
        zs += [f.belt + span * t + d for t in (0.18, 0.40) for d in (-0.022, 0.022)]
    if look.get("vest"):
        zs += [f.belt + 0.06, f.collar - 0.05]
    if look.get("trim"):
        zs.append(f.collar - 0.03)
    xs = [f.wrist]
    if look["sleeve"] == "short":
        xs.append(f.short)
        if look.get("trim"):
            xs.append(f.short - 0.03)
    if look.get("bands"):
        xs += [f.elbow - 0.085, f.elbow - 0.035]
    planes = [((0, 0, z), (0, 0, 1)) for z in zs]
    planes += [((s * x, 0, 0), (1, 0, 0)) for x in xs for s in (1, -1)]
    return planes


def load_body(look):
    objs = C.import_gltf(C.BODY[look["body"]])
    arm = next(o for o in objs if o.type == "ARMATURE")
    body = None
    for o in objs:
        if o.type == "MESH" and o.name.lower().startswith("superhero"):
            body = o
        elif o.type != "ARMATURE":
            bpy.data.objects.remove(o, do_unlink=True)
    C.clean_mesh(body)
    return arm, body


def load_hair(name, arm):
    objs = C.import_gltf(os.path.join(C.HAIR_DIR, f"Hair_{name}.gltf"))
    meshes = [o for o in objs if o.type == "MESH" and o.name.startswith(("Hair", "Eyebrows"))]
    out = []
    for o in meshes:
        mw = o.matrix_world.copy()
        o.parent = None
        o.matrix_world = mw
        with C.override(o):
            bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        for m in list(o.modifiers):
            o.modifiers.remove(m)
        C.clean_mesh(o)
        C.bind_rigid(o, arm, "Head")
        out.append(o)
    for o in objs:
        if o not in out:
            bpy.data.objects.remove(o, do_unlink=True)
    return out


# ---------------------------------------------------------------- accessories (rest pose)

def scarf(f, colours, lod):
    """Knitted bar scarf: ring round the neck + two tails on the chest. Stripes alternate."""
    bm = bmesh.new()
    nz = f.collar - 0.035
    ring_r = 0.083 if f.height > 1.75 else 0.075
    segs = (12, 8, 6)[lod]
    bmesh.ops.create_cone(bm, cap_ends=False, segments=segs, radius1=ring_r + 0.012, radius2=ring_r - 0.004,
                          depth=0.06, matrix=Matrix.Translation((0, f.head_c.y + 0.01, nz)))
    if lod < 2:
        # two tails hanging over the chest, cut into bars so the stripes follow the faces
        for sx, tilt in ((-0.04, 5), (0.045, -4)):
            for k in range(5 if lod == 0 else 2):
                n = 5 if lod == 0 else 2
                h = 0.30 / n
                C.bm_box(bm, (sx, f.chest_front - 0.016, nz - 0.07 - h * (k + 0.5)), (0.055, 0.012, h * 0.98),
                         C.rot_y(tilt))
    o = C.mesh_from_bmesh(bm, "scarf")
    a, b = colours

    def col(p):
        if p.center.z > nz - 0.04:
            return a  # ring: team colour
        k = int((nz - 0.07 - p.center.z) / 0.06)
        return b if k % 3 == 1 else a
    C.paint_faces(o, col)
    return [(o, "spine_03")]


def cap(f, lod):
    """UK police peaked cap: black crown, Sillitoe chequered band, black peak."""
    bm = bmesh.new()
    segs = (14, 10, 6)[lod]
    top = f.head_top
    r = f.head_r + 0.012
    C.bm_cyl(bm, (f.head_c.x, f.head_c.y, top - 0.045), r, 0.06, segs)
    C.bm_cyl(bm, (f.head_c.x, f.head_c.y, top + 0.005), r + 0.025, 0.04, segs, r2=r + 0.03)
    C.bm_box(bm, (f.head_c.x, f.head_c.y - r - 0.02, top - 0.07), (r * 1.4, 0.07, 0.012), C.rot_x(-12))
    o = C.mesh_from_bmesh(bm, "cap")
    c0 = f.head_c

    def col(p):
        if p.center.z < top - 0.02 and p.center.y > c0.y - r - 0.005 and lod < 2:
            k = int((math.atan2(p.center.y - c0.y, p.center.x - c0.x) + 4) * 4)
            return WHITE if k % 2 else BLACK
        return BLACK
    C.paint_faces(o, col)
    return [(o, "Head")]


def helmet(f, lod, riding=False):
    bm = bmesh.new()
    segs = (14, 10, 6)[lod]
    r = f.head_r + 0.03
    c = Vector((f.head_c.x, f.head_c.y, f.head_top - r * 0.85))
    C.bm_sphere(bm, c, r, segs, (8, 6, 4)[lod], scale=(1.0, 1.1, 1.0))
    cut = [v for v in bm.verts if v.co.z < c.z - 0.03]
    bmesh.ops.delete(bm, geom=cut, context="VERTS")
    if riding:
        C.bm_box(bm, (c.x, c.y - r * 1.05, c.z - 0.01), (r * 1.2, 0.08, 0.012), C.rot_x(-10))
    else:
        # visor (raised) and neck guard
        C.bm_box(bm, (c.x, c.y - r * 0.92, c.z + 0.03), (r * 1.55, 0.012, 0.13), C.rot_x(28))
        C.bm_box(bm, (c.x, c.y + r * 0.85, c.z - 0.08), (r * 1.4, 0.014, 0.12), C.rot_x(-12))
    o = C.mesh_from_bmesh(bm, "helmet")

    def col(p):
        if not riding and p.center.y < c.y - r * 0.7 and p.center.z > c.z - 0.06 and abs(p.normal.z) < 0.9:
            return (70, 84, 96)
        return (24, 24, 28) if not riding else (20, 20, 22)
    C.paint_faces(o, col)
    return [(o, "Head")]


def pads(f, lod):
    out = []
    bm = bmesh.new()
    for s in (-1, 1):
        C.bm_box(bm, (s * (f.b["upperarm_l"].x + 0.07), f.b["upperarm_l"].y, f.b["upperarm_l"].z + 0.06),
                 (0.17, 0.15, 0.05))
    o = C.mesh_from_bmesh(bm, "pads_sh")
    C.paint_faces(o, lambda p: (22, 24, 30))
    # split shoulder pads per side so each follows its upper arm
    for s, bone in ((1, "upperarm_l"), (-1, "upperarm_r")):
        bm2 = bmesh.new()
        C.bm_box(bm2, (s * (f.b["upperarm_l"].x + 0.07), f.b["upperarm_l"].y, f.b["upperarm_l"].z + 0.06),
                 (0.17, 0.15, 0.05))
        p = C.mesh_from_bmesh(bm2, "pad")
        C.paint_faces(p, lambda q: (22, 24, 30))
        out.append((p, bone))
    bpy.data.objects.remove(o, do_unlink=True)
    if lod < 2:
        for s, bone in ((1, "calf_l"), (-1, "calf_r")):
            bm3 = bmesh.new()
            k = f.b[bone]
            C.bm_box(bm3, (k.x, k.y - 0.075, k.z - 0.08), (0.11, 0.03, 0.26))
            p = C.mesh_from_bmesh(bm3, "knee")
            C.paint_faces(p, lambda q: (22, 24, 30))
            out.append((p, bone))
    return out


def shield(f, lod):
    """Short riot shield strapped to the left forearm. T-pose: forearm along +X, back of hand up (+Z)."""
    bm = bmesh.new()
    h = f.b["hand_l"]
    lo = f.b["lowerarm_l"]
    cx = (h.x + lo.x) / 2
    C.bm_box(bm, (cx, h.y, h.z + 0.07), (0.56, 0.92, 0.02))
    if lod < 2:
        C.bm_box(bm, (cx, h.y, h.z + 0.085), (0.6, 0.96, 0.008))
    o = C.mesh_from_bmesh(bm, "shield")
    C.paint_faces(o, lambda p: (150, 168, 184) if p.center.z < h.z + 0.08 else (24, 24, 28))
    return [(o, "lowerarm_l")]


def baton(f, lod):
    """Side-handle-free straight baton in the right fist, pointing forward (-Y) in the T-pose."""
    bm = bmesh.new()
    h = f.b["hand_r"]
    C.bm_cyl(bm, (h.x - 0.08, h.y - 0.22, h.z - 0.01), 0.016, 0.62, (8, 6, 4)[lod], rot=C.rot_x(90))
    o = C.mesh_from_bmesh(bm, "baton")
    C.paint_faces(o, lambda p: (20, 20, 22))
    return [(o, "hand_r")]


def accessories(name, look, f, lod):
    out = []
    for a in look["acc"]:
        if a == "scarf_home":
            out += scarf(f, (RED, WHITE), lod)
        elif a == "scarf_rival":
            out += scarf(f, (BLUE, WHITE), lod)
        elif a == "cap":
            out += cap(f, lod)
        elif a == "helmet":
            out += helmet(f, lod)
        elif a == "riding_helmet":
            out += helmet(f, lod, riding=True)
        elif a == "pads":
            out += pads(f, lod)
        elif a == "shield":
            out += shield(f, lod)
        elif a == "baton":
            out += baton(f, lod)
    return out


# ---------------------------------------------------------------- build

def build(name, look):
    C.reset()
    arm, body = load_body(look)
    arm.name = name
    arm.data.name = name + "_Rig"
    f = Frame(arm, body)
    hair_style, hair_col = look["hair"]
    hide_hair = any(a in look["acc"] for a in ("helmet", "riding_helmet"))
    hairs = [] if hide_hair else load_hair(hair_style, arm)
    if look.get("beard"):
        hairs += load_hair("Beard", arm)
    lods = []
    for lod in range(3):
        b = C.copy_obj(body, f"{name}_b{lod}")
        keep = C.cut_planes(b, region_planes(f, look))
        C.paint_faces(b, lambda p: region_colour(f, look, p.center))
        C.decimate(b, BODY_RATIO[lod] * (0.9 if look["body"] == "F" else 1.0), keep=keep if lod < 2 else None)
        parts = [b]
        for i, hobj in enumerate(hairs):
            h = C.decimate(C.copy_obj(hobj, f"{name}_h{lod}_{i}"), HAIR_RATIO[lod])
            hc = HAIR[hair_col] if "Beard" not in hobj.name else HAIR[hair_col]
            C.paint_faces(h, lambda p, hc=hc: hc)
            parts.append(h)
        for o, bone in accessories(name, look, f, lod):
            C.bind_rigid(o, arm, bone)
            parts.append(o)
        for o in parts:
            C.single_material(o, C.MAT_CHAR)
            for uv in list(o.data.uv_layers):
                o.data.uv_layers.remove(uv)
            o.data.uv_layers.new(name="UVMap")
        m = C.join(parts, f"{name}_LOD{lod}")
        C.limit_weights(m, 4)
        lods.append(m)
    bpy.data.objects.remove(body, do_unlink=True)
    for h in hairs:
        bpy.data.objects.remove(h, do_unlink=True)
    nb = C.strip_leaf_bones(arm, lods)
    for m in lods:
        C.bind_modifier(m, arm)
    path = os.path.join(C.CHAR_OUT, name + ".fbx")
    C.write_model_meta(path, 3)
    C.export_fbx([arm] + lods, path)
    tris = [C.tri_count(m) for m in lods]
    C.log_line(LOG, f"{name}\tLOD0 {tris[0]}\tLOD1 {tris[1]}\tLOD2 {tris[2]}\theight {f.height:.2f} m"
                    + f"\tbones {nb}" + ("\tOVER BUDGET 8000" if tris[0] > 8000 else ""))


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    want = [a for a in args if not a.startswith("--")]
    if not want and os.path.exists(LOG):
        os.remove(LOG)
    for name, look in LOOKS.items():
        if want and name not in want:
            continue
        build(name, look)
    print("DONE", flush=True)


main()
