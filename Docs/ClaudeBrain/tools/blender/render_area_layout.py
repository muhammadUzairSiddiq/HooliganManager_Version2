"""Preview renders of a later city area (A6 first) laid out exactly as the Unity builder places it
(Assets/Scripts/Editor/NewCity/NewCityLayouts.cs, A5-A8 section), using the real kit FBX.

The Unity editor is busy, so this is the style check before the in-editor build. Same footprints, the same kit
modules, the same road widths and the same RTS camera (pitch 50, looking north-east, FOV 35).

Run headless from the project root (one Blender process at a time, 8 GB RAM):
  "D:/Tools/Blender/blender-5.3.1-windows-x64/blender.exe" -b --factory-startup \
      --python Docs/ClaudeBrain/tools/blender/render_area_layout.py -- --area A6 [--shots a,b] [--res 1920x1080] [--samples 32]

Output: Artifacts/NewCity/Areas/<area>/<shot>.png

Axes: Unity (x, z) maps to Blender (x, y). Unity's Dresser.Place adds 180 degrees to every kit model, and Unity yaw
is clockwise seen from above, so the Blender rotation is -(docYaw + 180).
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
BLD = os.path.join(ROOT, "Tools", "Blender", "NewCity", "buildings")
if BLD not in sys.path:
    sys.path.insert(0, BLD)

import bpy  # noqa: E402

import render_review as rr  # noqa: E402

AREA = rr.arg("--area", "A6")
MODELS = os.path.join(ROOT, "Assets", "NewCity", "Art", "Models")
rr.FBX = os.path.join(MODELS, "Areas_A5_A8")
rr.EXTRA_FBX += [os.path.join(MODELS, k) for k in ("Buildings", "Props", "Nature", "Vehicles", "Station", "NorthEnd")]
rr.OUT = rr.arg("--out", os.path.join(ROOT, "Artifacts", "NewCity", "Areas", AREA))
rr.RES = [int(v) for v in rr.arg("--res", "1920x1080").split("x")]
rr.SAMPLES = int(rr.arg("--samples", "32"))
SHOTS = rr.SHOTS
LOD = 1   # what the game camera shows


def _load(name, mats):
    """Like render_review.load, but tolerant: vehicle/prop FBX have several meshes per LOD or names without a LOD
    digit; all meshes of one LOD are joined into one mesh, and nothing imported stays in the scene."""
    if name in rr.LIB:
        return rr.LIB[name]
    path = next((os.path.join(d, name + ".fbx") for d in [rr.FBX] + rr.EXTRA_FBX
                 if os.path.exists(os.path.join(d, name + ".fbx"))), None)
    if not path:
        raise FileNotFoundError(name)
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path, axis_forward="-Z", axis_up="Y", use_custom_normals=True)
    new = [o for o in bpy.data.objects if o not in before]
    bpy.context.view_layer.update()
    groups = {}
    for o in new:
        if o.type != "MESH":
            continue
        o.data = o.data.copy()
        o.data.transform(o.matrix_world)
        for slot in o.material_slots:
            if slot.material:
                base = slot.material.name.split(".")[0]
                if base in mats:
                    slot.material = mats[base]
        tail = o.name.split("_LOD")[-1] if "_LOD" in o.name else ""
        lod = int(tail[0]) if tail[:1].isdigit() else 0
        groups.setdefault(lod, []).append(o)
    lods = {}
    for lod, objs in groups.items():
        if len(objs) > 1:
            with bpy.context.temp_override(active_object=objs[0], selected_editable_objects=objs, selected_objects=objs):
                for o in objs:
                    o.matrix_world = o.matrix_world.Identity(4)
                bpy.ops.object.join()
        me = objs[0].data
        me.name = f"{name}_LOD{lod}"
        lods[lod] = me
    for o in [o for o in bpy.data.objects if o not in before]:
        bpy.data.objects.remove(o, do_unlink=True)
    rr.LIB[name] = lods
    return lods


rr.load = _load


def materials(dusk):
    """render_review's library plus the vehicle livery atlas (T_Livery_Police_BaseColor x vertex colour)."""
    mats = rr.make_materials(dusk)
    m = bpy.data.materials.new("M_Livery_Police")
    m.use_nodes = True
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(os.path.join(ROOT, "Assets", "NewCity", "Art", "Textures", "Livery", "T_Livery_Police_BaseColor.png"),
                                     check_existing=True)
    vc = nt.nodes.new("ShaderNodeVertexColor")
    vc.layer_name = "Col"
    mul = nt.nodes.new("ShaderNodeMix")
    mul.data_type = "RGBA"
    mul.blend_type = "MULTIPLY"
    mul.inputs[0].default_value = 1.0
    nt.links.new(tex.outputs["Color"], mul.inputs[6])
    nt.links.new(vc.outputs["Color"], mul.inputs[7])
    nt.links.new(mul.outputs[2], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.45
    mats["M_Livery_Police"] = m
    # trees: the game uses the WP6c foliage atlas; a plain leaf green with vertex tint is enough for a preview
    mats["M_Foliage"] = rr._plain("M_Foliage", (0.16, 0.32, 0.09), rough=0.85, noise=(0.7, 1.1), scale=3)
    mats["M_Bark"] = rr._plain("M_Bark", (0.22, 0.16, 0.11), rough=0.9)
    return mats


# ---------------------------------------------------------------- Unity-space helpers

def kit(name, mats, x, z, yaw, lod=LOD, y=0.0):
    """Unity doc-convention placement (pivot at Unity (x, z), docYaw as in NewCityLayouts)."""
    try:
        return rr.place(name, mats, x, z, -(yaw + 180.0), lod, y)
    except Exception as e:  # missing model: keep going, report
        print("MISSING", name, e, flush=True)
        return None


def frame(facing, x1, z1, x2, z2):
    """Dresser.Row frame: front-left origin, run direction, docYaw, frontage length."""
    if facing == "S":
        return (x1, z1), (1, 0), 0.0, x2 - x1
    if facing == "N":
        return (x2, z2), (-1, 0), 180.0, x2 - x1
    if facing == "W":
        return (x1, z2), (0, -1), 90.0, z2 - z1
    return (x2, z1), (0, 1), -90.0, z2 - z1


VARIANTS = ["Plain", "Plain", "Bay", "Bay", "Render"]


def row(mats, name, x1, z1, x2, z2, storeys, facing, ends="E", shops=False):
    """Terrace row as Dresser.Row builds it: end/corner modules, 5 m middle modules stretched to fit."""
    (ox, oz), (dx, dz), yaw, length = frame(facing, x1, z1, x2, z2)
    s = "3S" if storeys >= 3 else "2S"
    h = abs(hash(name)) % 97
    start = end = None
    if shops and ends != "N" and length >= 32:
        start, end = "CornerShop_Chippy_L", ("CornerFlats_3S_R" if storeys < 3 else "CornerFlats_4S_R")
        sw, ew = 11.0, 10.0
    elif ends != "N" and length >= 14:
        kind = ("_W5_Corner_" if h % 2 == 0 else "_W5_Corner_Bay_") if ends == "C" else "_W5_End_"
        start, end = f"Terrace_{s}{kind}L", f"Terrace_{s}{kind}R"
        sw = ew = 5.0
    else:
        sw = ew = 0.0
    if start:
        kit(start, mats, ox, oz, yaw)
        kit(end, mats, ox + dx * (length - ew), oz + dz * (length - ew), yaw)
    mid = length - sw - ew
    if mid < 3.5:
        return
    n = max(1, round(mid / 5.0))
    w = mid / n
    for i in range(n):
        if shops:
            nm = ["Shop_Classic_W5", "Shop_TwinDoor_W5", "Shop_Takeaway_W5", "Shop_Pentice_W5"][(h + i) % 4]
        else:
            nm = f"Terrace_{s}_W5_{VARIANTS[(h + i) % len(VARIANTS)]}"
        at = sw + i * w
        o = kit(nm, mats, ox + dx * at, oz + dz * at, yaw)
        if o:
            o.scale = (w / 5.0, 1.0, 1.0)
        if shops and o:
            up = kit(f"Upper_1F_W5_{['Brick', 'Render', 'Brick', 'Parapet'][(h + i) % 4]}", mats, ox + dx * at, oz + dz * at, yaw,
                     y=3.6)
            if up:
                up.scale = (w / 5.0, 1.0, 1.0)


def perimeter(mats, name, x1, z1, x2, z2, depth=9.0):
    """Greybox.PerimeterBlock: S 3 storeys, N 2, W 3, E 2, corner ends on S/N."""
    if x2 - x1 < depth * 2 + 2 or z2 - z1 < depth * 2 + 2:
        row(mats, name + " infill", x1, z1, x2, z2, 2, "S")
        return
    row(mats, name + " S", x1, z1, x2, z1 + depth, 3, "S", "C")
    row(mats, name + " N", x1, z2 - depth, x2, z2, 2, "N", "C")
    row(mats, name + " W", x1, z1 + depth, x1 + depth, z2 - depth, 3, "W", "N")
    row(mats, name + " E", x2 - depth, z1 + depth, x2, z2 - depth, 2, "E", "N")
    rr.box(mats["M_Grass"], x1 + depth, x2 - depth, z1 + depth, z2 - depth, 0.15, 0.18)   # back gardens


def zone(mats, key, x1, z1, x2, z2, top=0.19):
    rr.box(mats[key], x1, x2, z1, z2, 0.15, top)


def ground(mats, pavements, roads):
    """Asphalt everywhere, pavement blocks 0.15 m up (kerbs), dashed centre lines on the roads."""
    rr.streets(mats, roads, [(x1, x2, z1, z2) for (x1, z1, x2, z2) in pavements])


def line(mats, prop, a, b, spacing):
    dx, dz = b[0] - a[0], b[1] - a[1]
    length = math.hypot(dx, dz)
    yaw = math.degrees(math.atan2(-dz, dx))
    n = max(1, int(length / spacing))
    for i in range(n + 1):
        t = i / n
        kit(prop, mats, a[0] + dx * t, a[1] + dz * t, yaw, lod=0)


# ---------------------------------------------------------------- A6 North End (NewCityLayouts.NorthEnd)

def a6(mats):
    roads = [(-64, -52, -100, 100, False), (94, 106, -100, 100, False), (-110, 110, -46, -34, True),
             (-110, 94, 19, 29, True), (15, 25, -100, 19, False)]
    pav = [(-110, -100, -64, -46), (-110, -34, -64, 19), (-110, 29, -64, 100),
           (-52, -100, 15, -46), (-52, -34, 15, 19), (-52, 29, 94, 100),
           (25, -100, 94, -46), (25, -34, 94, 19), (106, -100, 110, -46), (106, -34, 110, 100)]
    ground(mats, pav, roads)
    # south band
    perimeter(mats, "SW", -110, -100, -67, -49)
    perimeter(mats, "S mid", -49, -100, 12, -49)
    zone(mats, "M_Grass", 28, -88, 91, -49)
    for i in range(3):
        x = 31 + i * 16
        kit("NorthEnd_Garages_W15", mats, x + 15, -91, 180.0)
    # middle band
    perimeter(mats, "W mid", -110, -31, -67, 16)
    zone(mats, "M_Concrete", -49, -31, 12, 3)
    kit("NorthEnd_EstateBlock_4S", mats, -45, 3, 0.0)
    kit("Pub_NorthEnd", mats, 28, -31, 0.0)
    row(mats, "Pub row", 44, -31, 91, -22, 2, "S", shops=True)
    row(mats, "Bramley back row", 28, 7, 91, 16, 2, "N")
    zone(mats, "M_Concrete", 28, -20, 91, 7)
    # north band
    perimeter(mats, "NW", -110, 32, -67, 100)
    row(mats, "Bramley shops", -49, 32, 12, 41, 2, "S", shops=True)
    zone(mats, "M_Grass", -49, 44, 58, 80)
    kit("NorthEnd_EstateBlock_4S", mats, -45, 84, 0.0)
    row(mats, "North row", -5, 88, 58, 97, 2, "S")
    kit("NorthEnd_TowerBlock_12S", mats, 62, 72, 0.0)
    row(mats, "Tower row", 28, 32, 91, 41, 2, "S")

    # dressing (DressNorthEnd)
    for (nm, x, z, yaw) in (("PoliceRiotVan", -30, -37, 90), ("PoliceVan", -18, -37, 90), ("PoliceVan", 97, -10, 0),
                            ("PoliceCar", 97, 4, 0), ("PoliceCar", -55, -70, 0)):
        kit(nm, mats, x, z, yaw, lod=0)
    line(mats, "Barrier_Crowd_Police", (44, -33), (60, -33), 2.5)
    cars = ["Car_Hatchback_White", "Car_Saloon_Grey", "Car_Estate_Red", "Car_Hatchback_Yellow", "Van_Panel_White", "Car_Saloon_Blue"]
    k = 0
    x = -104.0
    while x < 90:
        if not (abs(x + 58) < 10 or abs(x - 20) < 10 or k % 4 == 3):
            kit(cars[k % len(cars)], mats, x, 27.4, 90 if k % 2 == 0 else -90, lod=0)
        x += 12
        k += 1
    x = -100.0
    while x < 100:
        if abs(x + 58) > 10 and abs(x - 20) > 10 and abs(x + 30) > 8 and k % 3 != 0:
            kit(cars[k % len(cars)], mats, x, -44.6, 90, lod=0)
        x += 14
        k += 1
    for (x, z) in ((4, 0), (10, -28)):
        kit("Bin_Wheelie", mats, x, z, 0, lod=0)
    for x in (-26, -19, -12):
        kit("Bollard", mats, x, -31.3, 0, lod=0)
    # 24 Dec A6 pieces (NorthEndPieces in NewCityLayouts.cs)
    for x in (-44, -34, -4, 6):
        kit("NorthEnd_EstateWall_W10", mats, x, -31.3, 0, lod=0)
    for z in (-80, -70, -60):
        kit("NorthEnd_GraffitiWall_W10", mats, 28.6, z, 90, lod=0)
    for x in (40, 80):
        kit("NorthEnd_GraffitiWall_W10", mats, x, -49.5, 180, lod=0)
    kit("NorthEnd_BinStore", mats, -38, -14, 0, lod=0)
    kit("NorthEnd_Playground", mats, -36, 70, 0, lod=0)
    for (x, z) in ((-30, 60), (-10, 70), (20, 56), (40, 66), (0, 48)):
        kit("Tree_Street_Lime", mats, x, z, (x * 37) % 360, lod=0)
    for (x, z) in ((-20, 50), (30, 50)):
        kit("Bench", mats, x, z, 0, lod=0)
    kit("Phone_Box", mats, 14, -32, 90, lod=0)
    # street lamps along the kerbs (Dresser.Finish puts one about every 26 m)
    for z in range(-90, 100, 26):
        kit("Lamp_Modern", mats, -50.6, z, 0, lod=0)
        kit("Lamp_Modern", mats, 107.4, z, 0, lod=0)
    for x in range(-100, 110, 26):
        kit("Lamp_Modern", mats, x, -32.6, 0, lod=0)
        kit("Lamp_Modern", mats, x, 30.4, 0, lod=0)


AREAS = {"A6": a6}

# shots: focus in Unity (x, z, height); camera yaw -45 = looking north-east like the game camera (CityCameraRig yaw 45)
SHOT_TABLE = {
    "A6": {
        "a6_game_estate": dict(focus=(-12, -26, 2), pitch=50, yaw=-45, dist=70),
        "a6_game_pub": dict(focus=(40, -36, 2), pitch=50, yaw=-45, dist=62),
        "a6_overview": dict(focus=(0, 0, 4), pitch=42, yaw=-45, dist=230),
        "a6_tower_green": dict(focus=(20, 62, 8), pitch=30, yaw=-35, dist=95),
        "a6_dusk_estate": dict(focus=(-12, -26, 2), pitch=50, yaw=-45, dist=70, dusk=True),
        "a6_rec_ground": dict(focus=(42, -62, 1), pitch=42, yaw=-45, dist=58),     # graffiti walls, garages
        "a6_playground": dict(focus=(-30, 66, 1), pitch=40, yaw=-45, dist=48),     # playground on the estate green
    },
}


def main():
    os.makedirs(rr.OUT, exist_ok=True)
    for key, s in SHOT_TABLE[AREA].items():
        if SHOTS and key not in SHOTS:
            continue
        rr.clear()
        dusk = s.get("dusk", False)
        mats = materials(dusk)
        AREAS[AREA](mats)
        rr.lights(dusk, sun_az=210.0)
        rr.camera(s["focus"], pitch=s["pitch"], yaw=s["yaw"], dist=s["dist"], fov=35.0)
        rr.setup_render(dusk)
        rr.render(key)


main()
