"""WP6 review renders from the exported FBX (what Unity receives).
  blender.exe -b --factory-startup --python review.py -- --shots looks,clips,horse,nature,game_day,game_dusk
Output: Artifacts/NewCity/Art/characters/<shot>.png
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import clib as C  # noqa: E402

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
SHOTS = ARGS[ARGS.index("--shots") + 1].split(",") if "--shots" in ARGS else []
ANIMS = os.path.join(C.CHAR_OUT, "Animations", "HM_Anims.fbx")
LOOKS = ["Fan_Home_A", "Fan_Home_B", "Fan_Home_C", "Fan_Home_F", "Fan_Rival_A", "Fan_Rival_B", "Steward",
         "Police_Patrol", "Police_Patrol_F", "Police_Riot", "Police_Mounted"]
PROPS = os.path.join(C.ROOT, "Assets", "NewCity", "Art", "Models", "Props")


# ---------------------------------------------------------------- scene

def setup(dusk=False, res=(1920, 1080)):
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_EEVEE"
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.view_settings.view_transform = "AgX"
    sc.view_settings.look = "AgX - Medium High Contrast" if not dusk else "AgX - Base Contrast"
    w = bpy.data.worlds.new("w")
    sc.world = w
    w.use_nodes = True
    bg = w.node_tree.nodes["Background"]
    bg.inputs[0].default_value = (0.55, 0.62, 0.72, 1) if not dusk else (0.05, 0.05, 0.09, 1)
    bg.inputs[1].default_value = 0.9 if not dusk else 0.35
    sd = bpy.data.lights.new("sun", "SUN")
    sd.energy = 3.4 if not dusk else 0.5
    sd.color = (1.0, 0.96, 0.9) if not dusk else (1.0, 0.62, 0.4)
    sd.angle = math.radians(2)
    so = bpy.data.objects.new("sun", sd)
    so.rotation_euler = (math.radians(48 if not dusk else 78), 0, math.radians(35))
    sc.collection.objects.link(so)


def ground(size=200, colour=(0.22, 0.23, 0.25)):
    me = bpy.data.meshes.new("ground")
    s = size / 2
    me.from_pydata([(-s, -s, 0), (s, -s, 0), (s, s, 0), (-s, s, 0)], [], [(0, 1, 2, 3)])
    o = bpy.data.objects.new("ground", me)
    m = bpy.data.materials.new("g")
    m.use_nodes = True
    m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (*colour, 1)
    m.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.9
    me.materials.append(m)
    bpy.context.scene.collection.objects.link(o)


def vc_material(name, emission=False):
    m = bpy.data.materials.get("PV_" + name)
    if m:
        return m
    m = bpy.data.materials.new("PV_" + name)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    attr = nt.nodes.new("ShaderNodeVertexColor")
    attr.layer_name = "Col"
    if emission:
        nt.links.new(attr.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = 4.0
    nt.links.new(attr.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.7
    return m


def apply_vc(objs):
    for o in objs:
        if o.type == "MESH":
            for i, slot in enumerate(o.material_slots):
                nm = slot.material.name if slot.material else "x"
                o.material_slots[i].material = vc_material(nm, emission=nm.startswith("M_Emissive"))


def camera(target, pitch, yaw, dist, fov=35):
    cam = bpy.data.cameras.new("cam")
    cam.angle = math.radians(fov)
    cam.clip_end = 1000
    o = bpy.data.objects.new("cam", cam)
    p, y = math.radians(pitch), math.radians(yaw)
    t = Vector(target)
    o.location = t + Vector((math.sin(y) * math.cos(p), -math.cos(y) * math.cos(p), math.sin(p))) * dist
    o.rotation_euler = (math.radians(90) - p, 0, y)
    bpy.context.scene.collection.objects.link(o)
    bpy.context.scene.camera = o


def label(text, x, y, z=0.02, size=0.28):
    cu = bpy.data.curves.new("lbl", "FONT")
    cu.body = text
    cu.size = size
    cu.align_x = "CENTER"
    o = bpy.data.objects.new("lbl", cu)
    o.location = (x, y, z)
    m = bpy.data.materials.get("PV_Label") or bpy.data.materials.new("PV_Label")
    cu.materials.append(m)
    bpy.context.scene.collection.objects.link(o)


def render(name):
    os.makedirs(C.ART, exist_ok=True)
    path = os.path.join(C.ART, name + ".png")
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("rendered", path, flush=True)


# ---------------------------------------------------------------- assets

_lib = {}


def lib(path):
    """Imports an FBX once, hides it far away, returns its objects."""
    if path in _lib:
        return _lib[path]
    objs = C.import_fbx(path)
    apply_vc(objs)
    for o in objs:
        if o.animation_data:
            o.animation_data.action = None
    for o in objs:
        if o.parent is None:
            o.location.z -= 500
    _lib[path] = objs
    return objs


def actions():
    lib(ANIMS)
    return {a.name.split("|")[-1]: a for a in bpy.data.actions}


def instance(path, loc, yaw=0.0, lod=0, act=None, t=0.5, frame=1):
    """Copies the imported rig + one LOD mesh, poses it at fraction t of action act."""
    src = lib(path)
    arm = next((o for o in src if o.type == "ARMATURE"), None)
    roots = [o for o in src if o.parent is None]
    lod_tag = f"_LOD{lod}"
    if arm is None:
        out = []
        for r in roots:
            n = r.copy()
            bpy.context.scene.collection.objects.link(n)
            n.location = (loc[0], loc[1], loc[2] if len(loc) > 2 else 0)
            n.rotation_euler.z = math.radians(yaw)
            for c in r.children_recursive:
                if "_LOD" in c.name and lod_tag not in c.name:
                    continue
                cc = c.copy()
                bpy.context.scene.collection.objects.link(cc)
                cc.parent = n if c.parent is r else cc.parent
                out.append(cc)
            out.append(n)
        return out
    a = arm.copy()
    bpy.context.scene.collection.objects.link(a)
    # placer empty: the clips key the armature object transform, so place the parent instead
    p = bpy.data.objects.new("placer", None)
    bpy.context.scene.collection.objects.link(p)
    p.location = (loc[0], loc[1], loc[2] if len(loc) > 2 else 0)
    p.rotation_euler.z = math.radians(yaw)
    a.location = (0, 0, 0)
    a.parent = p
    out = [a, p]
    for c in arm.children:
        if c.type != "MESH" or ("_LOD" in c.name and lod_tag not in c.name):
            if c.type == "EMPTY":
                e = c.copy()
                bpy.context.scene.collection.objects.link(e)
                e.parent = a
                out.append(e)
            continue
        m = c.copy()
        bpy.context.scene.collection.objects.link(m)
        m.parent = a
        for md in m.modifiers:
            if md.type == "ARMATURE":
                md.object = a
        out.append(m)
    if act is not None:
        ad = a.animation_data_create()
        ad.action = None
        tr = ad.nla_tracks.new()
        f0, f1 = act.frame_range
        start = int(round(frame - (f0 + (f1 - f0) * t)))
        st = tr.strips.new(act.name, start, act)
        if getattr(st, "action_slot", None) is None and getattr(act, "slots", None):
            st.action_slot = act.slots[0]
    return out


def char(name):
    return os.path.join(C.CHAR_OUT, name + ".fbx")


# ---------------------------------------------------------------- shots

def shot_looks():
    """Each look in its own slot, front 3/4 view, LOD0 (fans front row, staff back row)."""
    C.reset(30)
    _lib.clear()
    setup()
    ground()
    A = actions()
    rows = [[n for n in LOOKS if n.startswith("Fan")], [n for n in LOOKS if not n.startswith("Fan")]]
    for r, names in enumerate(rows):
        for i, n in enumerate(names):
            x, y = (i - (len(names) - 1) / 2) * 1.6 + r * 0.8, r * 3.0
            clip = "Shield_Idle" if n == "Police_Riot" else "Idle"
            instance(char(n), (x, y, 0), yaw=28, act=A.get(clip), t=0.3)
            label(n.replace("_", " "), x - 0.55, y - 0.75, size=0.13)
    camera((0.0, 1.5, 0.9), pitch=13, yaw=0, dist=18, fov=35)
    bpy.context.scene.frame_set(1)
    render("looks_close")


def shot_lods():
    C.reset(30)
    _lib.clear()
    setup()
    ground()
    A = actions()
    for k, n in enumerate(("Fan_Home_A", "Police_Patrol", "Police_Riot")):
        for lod in range(3):
            x = (k * 3 + lod - 4) * 1.3
            instance(char(n), (x, 0, 0), yaw=28, lod=lod, act=A.get("Shield_Idle" if n == "Police_Riot" else "Idle"), t=0.3)
            label(f"LOD{lod}", x - 0.25, -0.75, size=0.13)
    camera((0, 0, 0.9), pitch=10, yaw=0, dist=12, fov=35)
    bpy.context.scene.frame_set(1)
    render("looks_lods")


def shot_clips():
    C.reset(30)
    _lib.clear()
    setup()
    ground()
    A = actions()
    names = [k for k in A if k not in ("A_TPose",)]
    cols = 9
    for i, k in enumerate(sorted(names)):
        x, y = (i % cols) * 1.7, -(i // cols) * 2.6
        who = "Police_Riot" if k.startswith(("Shield", "Baton")) else (
            "Police_Mounted" if k.startswith("Ride") else ("Police_Patrol" if k.startswith(("Arrest", "Point", "Walk_P")) else "Fan_Home_A"))
        instance(char(who), (x, y, 0), yaw=25, act=A[k], t=0.45)
        label(k, x, y - 0.95, size=0.2)
    rows = (len(names) + cols - 1) // cols
    camera(((cols - 1) * 0.85, -(rows - 1) * 1.3, 0.6), pitch=22, yaw=0, dist=20, fov=35)
    bpy.context.scene.frame_set(1)
    render("clips_sheet")


def nat(name):
    return os.path.join(C.NATURE_OUT, name + ".fbx")


def prop(name):
    return os.path.join(PROPS, name + ".fbx")


def mounted(loc, yaw, A, horse_clip="Horse_Walk", t=0.3):
    hobjs = instance(char("Police_Horse"), loc, yaw=yaw, act=A.get(horse_clip), t=t)
    seat = next(o for o in hobjs if o.type == "EMPTY" and o.name.startswith("Point_RiderSeat"))
    robjs = instance(char("Police_Mounted"), (0, 0, 0), act=A.get("Ride_Idle"), t=0.5)
    placer = next(o for o in robjs if o.type == "EMPTY" and o.name.startswith("placer"))
    placer.parent = seat
    placer.location = (0, 0, 0)
    placer.rotation_euler = (0, 0, 0)
    bpy.context.view_layer.update()
    placer.matrix_world = Matrix.Translation(seat.matrix_world.translation) @ Matrix.Rotation(
        math.radians(yaw), 4, "Z")
    return hobjs, robjs


def shot_horse():
    C.reset(30)
    _lib.clear()
    setup()
    ground()
    A = actions()
    for k, (clip, x) in enumerate((("Horse_Idle", -4.6), ("Horse_Walk", 0.0), ("Horse_Gallop", 4.6))):
        h, r = mounted((x, 0, 0), -90 + 0 * k, A, clip)
        label(clip, x, -2.4, size=0.22)
    instance(char("Police_Horse"), (9.2, 0, 0), yaw=-90, act=A.get("Horse_Walk"), lod=1)
    instance(char("Police_Horse"), (13.8, 0, 0), yaw=-90, act=A.get("Horse_Walk"), lod=2)
    label("LOD1 / LOD2", 10.5, -2.4, size=0.3)
    bpy.context.scene.frame_set(1)
    camera((4.6, 0, 1.2), pitch=14, yaw=-8, dist=25, fov=35)
    render("horse_mounted")


def shot_nature():
    C.reset(30)
    _lib.clear()
    setup()
    ground()
    items = [("Tree_Street_Plane", 0), ("Tree_Street_Lime", 7), ("Tree_Street_Tall", 14), ("Tree_Young", 20),
             ("Planter_Tree", 24), ("Planter_Bush", 27.5), ("Bush_Round", 31), ("Hedge_Block", 34)]
    for n, x in items:
        instance(nat(n), (x, 0, 0), lod=0)
        label(n.replace("_", " "), x, -3.5, size=0.45)
    for k, n in enumerate(("Tree_Street_Plane", "Tree_Street_Lime")):
        for lod in (1, 2):
            instance(nat(n), (k * 7, 9 * lod, 0), lod=lod)
    person_ref = instance(char("Fan_Home_A"), (3.0, -1.5, 0), act=actions().get("Idle"))
    camera((17, 4, 3.5), pitch=20, yaw=0, dist=46, fov=35)
    render("nature_close")


def shot_game(dusk):
    """Game camera (50 deg pitch, 35 deg FOV, 60 m): a matchday street scene with all groups."""
    C.reset(30)
    _lib.clear()
    setup(dusk)
    ground(colour=(0.16, 0.16, 0.17))
    A = actions()
    rnd = __import__("random").Random(7)
    # pavements
    for y in (-9, 9):
        me = bpy.data.meshes.new("pv")
        me.from_pydata([(-40, y - 3, 0.01), (40, y - 3, 0.01), (40, y + 3, 0.01), (-40, y + 3, 0.01)], [], [(0, 1, 2, 3)])
        o = bpy.data.objects.new("pv", me)
        m = bpy.data.materials.new("pvm")
        m.use_nodes = True
        m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.42, 0.42, 0.42, 1)
        me.materials.append(m)
        bpy.context.scene.collection.objects.link(o)
    home = ["Fan_Home_A", "Fan_Home_B", "Fan_Home_C", "Fan_Home_F"]
    rival = ["Fan_Rival_A", "Fan_Rival_B"]
    fan_clips = ["Idle", "Chant", "Cheer", "Celebrate", "Idle_Talk", "Punch_Jab", "Throw", "Walk"]
    for i in range(28):
        x, y = rnd.uniform(-22, -6), rnd.uniform(-5, 5)
        instance(char(rnd.choice(home)), (x, y, 0), yaw=rnd.uniform(-130, -50), lod=1 if i % 3 else 2,
                 act=A.get(rnd.choice(fan_clips)), t=rnd.random())
    for i in range(18):
        x, y = rnd.uniform(8, 20), rnd.uniform(-5, 5)
        instance(char(rnd.choice(rival)), (x, y, 0), yaw=rnd.uniform(50, 130), lod=1 if i % 3 else 2,
                 act=A.get(rnd.choice(fan_clips)), t=rnd.random())
    # riot line facing the rivals, patrol officers facing the home fans, stewards on the pavement
    for k in range(8):
        instance(char("Police_Riot"), (4.0, -4.9 + k * 1.4, 0), yaw=90, lod=1, act=A.get("Shield_Idle"), t=k / 8)
    for k in range(5):
        instance(char("Police_Patrol" if k % 2 else "Police_Patrol_F"), (-3.0, -4 + k * 2.0, 0), yaw=-90, lod=1,
                 act=A.get("Idle" if k != 2 else "Point"), t=0.5)
    for k in range(4):
        instance(char("Steward"), (-12 + k * 8, 8.2, 0), yaw=180, lod=1, act=A.get("Idle_FoldArms"), t=k / 4)
    mounted((0.5, -1.0, 0), 90, A, "Horse_Idle")
    for x in range(-30, 34, 9):
        for y in (-10.5, 10.5):
            instance(nat("Tree_Street_Plane" if (x // 9) % 2 else "Tree_Street_Lime"), (x, y, 0), lod=1,
                     yaw=rnd.uniform(0, 360))
    for k in range(10):
        if os.path.exists(prop("Barrier_Crowd")):
            instance(prop("Barrier_Crowd"), (5.6, -6.9 + k * 2.3 * 0 + k * 1.45, 0), yaw=90, lod=1)
    if os.path.exists(os.path.join(C.ROOT, "Assets", "NewCity", "Art", "Models", "Vehicles", "PoliceVan.fbx")):
        instance(os.path.join(C.ROOT, "Assets", "NewCity", "Art", "Models", "Vehicles", "PoliceVan.fbx"),
                 (-1.0, 7.0, 0), yaw=180, lod=1)
    bpy.context.scene.frame_set(1)
    camera((0, 0, 0), pitch=50, yaw=35, dist=60, fov=35)
    render("game_dusk" if dusk else "game_day")


SHOT_FNS = {"looks": shot_looks, "lods": shot_lods, "clips": shot_clips, "horse": shot_horse, "nature": shot_nature,
            "game_day": lambda: shot_game(False), "game_dusk": lambda: shot_game(True)}


def main():
    for k, fn in SHOT_FNS.items():
        if SHOTS and k not in SHOTS:
            continue
        fn()


if __name__ == "__main__":
    main()
