"""Review renders for the WP5 vehicles + props, made from the exported FBX files.

  blender.exe -b --factory-startup --python Tools/Blender/NewCity/props/render_review.py -- [--shots a,b]
      [--res 1672x941] [--samples 32]
Shots: vehicles_close, police_doors_open, lod_compare, props_close, props_police_close,
       street_game_day, street_game_dusk (default: all). Output: Artifacts/NewCity/Art/props/.
Preview materials only stand in for the Unity materials (same slot names); the livery uses the
real generated atlas.
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import plib as P  # noqa: E402

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def arg(name, default=None):
    if name in ARGS:
        i = ARGS.index(name)
        return ARGS[i + 1] if i + 1 < len(ARGS) else True
    return default


RES = [int(v) for v in arg("--res", "1672x941").split("x")]
SAMPLES = int(arg("--samples", "32"))
SHOTS = [s for s in (arg("--shots", "") or "").split(",") if s]
VEH = os.path.join(P.MODELS, "Vehicles")
PROPS = os.path.join(P.MODELS, "Props")
OUT = P.ART


# ---------------------------------------------------------------- materials

def _nodes(mat):
    mat.use_nodes = True
    nt = mat.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return nt, bsdf


def _mul(nt, a, b):
    m = nt.nodes.new("ShaderNodeMix")
    m.data_type = "RGBA"
    m.blend_type = "MULTIPLY"
    m.inputs["Factor"].default_value = 1.0
    if isinstance(a, (tuple, list)):
        m.inputs[6].default_value = (*a[:3], 1.0)
    else:
        nt.links.new(a, m.inputs[6])
    if isinstance(b, (tuple, list)):
        m.inputs[7].default_value = (*b[:3], 1.0)
    else:
        nt.links.new(b, m.inputs[7])
    return m.outputs[2]


def _vc_ao(nt, base):
    va = nt.nodes.new("ShaderNodeVertexColor")
    c = _mul(nt, base, va.outputs["Color"])
    comb = nt.nodes.new("ShaderNodeCombineColor")
    for k in range(3):
        nt.links.new(va.outputs["Alpha"], comb.inputs[k])
    return _mul(nt, c, comb.outputs[0])


def m_livery():
    mat = bpy.data.materials.new("PV_Livery")
    nt, bsdf = _nodes(mat)
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(os.path.join(P.TEXDIR, "T_Livery_Police_BaseColor.png"), check_existing=True)
    msk = nt.nodes.new("ShaderNodeTexImage")
    msk.image = bpy.data.images.load(os.path.join(P.TEXDIR, "T_Livery_Police_Mask.png"), check_existing=True)
    msk.image.colorspace_settings.name = "Non-Color"
    nt.links.new(_vc_ao(nt, tex.outputs["Color"]), bsdf.inputs["Base Color"])
    sep = nt.nodes.new("ShaderNodeSeparateColor")
    nt.links.new(msk.outputs["Color"], sep.inputs["Color"])
    inv = nt.nodes.new("ShaderNodeMath")
    inv.operation = "SUBTRACT"
    inv.inputs[0].default_value = 1.0
    nt.links.new(msk.outputs["Alpha"], inv.inputs[1])
    nt.links.new(inv.outputs[0], bsdf.inputs["Roughness"])
    nt.links.new(sep.outputs[0], bsdf.inputs["Metallic"])
    return mat


def m_plain(name, col, rough=0.7, metal=0.0):
    mat = bpy.data.materials.new(name)
    nt, bsdf = _nodes(mat)
    nt.links.new(_vc_ao(nt, (*col, 1.0)), bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = metal
    return mat


def m_light(strength):
    mat = bpy.data.materials.new("PV_Light")
    nt, bsdf = _nodes(mat)
    va = nt.nodes.new("ShaderNodeVertexColor")
    nt.links.new(va.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(va.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = strength
    return mat


def m_glass():
    mat = bpy.data.materials.new("PV_Glass")
    nt, bsdf = _nodes(mat)
    bsdf.inputs["Base Color"].default_value = (0.03, 0.045, 0.06, 1)
    bsdf.inputs["Roughness"].default_value = 0.06
    return mat


def make_mats(dusk):
    for m in list(bpy.data.materials):
        bpy.data.materials.remove(m)
    return {
        "M_Livery_Police": m_livery(),
        "M_Emissive_Lights": m_light(12.0 if dusk else 3.0),
        "M_Window_Glass": m_glass(),
        "M_Metal_Dark": m_plain("PV_MetalDark", (0.055, 0.058, 0.06), 0.45, 0.6),
        "M_Metal_Galvanised": m_plain("PV_Galv", (0.56, 0.58, 0.6), 0.38, 0.85),
        "M_Wood_Paint": m_plain("PV_Wood", (0.9, 0.9, 0.9), 0.5),
        "M_Concrete": m_plain("PV_Concrete", (0.55, 0.54, 0.52), 0.9),
        "M_Fabric_Awning": m_plain("PV_Fabric", (0.95, 0.95, 0.95), 0.85),
        "M_Signage": m_plain("PV_Sign", (0.95, 0.95, 0.95), 0.5),
        "M_Stone_Trim": m_plain("PV_Stone", (0.78, 0.74, 0.66), 0.75),
        "M_Grass": m_plain("PV_Grass", (0.2, 0.36, 0.1), 0.9),
        "ASPHALT": m_plain("PV_Asphalt", (0.06, 0.06, 0.065), 0.55 if dusk else 0.85),
        "PAVE": m_plain("PV_Pave", (0.42, 0.41, 0.39), 0.8),
        "LINE": m_plain("PV_Line", (0.8, 0.8, 0.75), 0.7),
    }


# ---------------------------------------------------------------- scene

def clear():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for coll in (bpy.data.meshes, bpy.data.lights, bpy.data.cameras):
        for d in list(coll):
            coll.remove(d)


def place(path, mats, x, y, yaw=0.0, lod=0, doors=0.0, show=True):
    """Import one FBX under a placer empty. lod: which LOD mesh to show (shared children follow
    LOD0/1). doors: open fraction (0..1) for Door_* children."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path, axis_forward="-Z", axis_up="Y", use_custom_normals=True)
    new = [o for o in bpy.data.objects if o not in before]
    roots = [o for o in new if o.parent is None]
    placer = bpy.data.objects.new("placer", None)
    bpy.context.scene.collection.objects.link(placer)
    for r in roots:
        r.parent = placer
    placer.location = (x, y, 0)
    placer.rotation_euler = (0, 0, math.radians(yaw))
    bpy.context.view_layer.update()
    for o in new:
        for slot in getattr(o, "material_slots", []):
            if slot.material:
                base = slot.material.name.split(".")[0]
                if base in mats:
                    slot.material = mats[base]
        nm = o.name.split(".")[0]
        if "_LOD" in nm:
            o.hide_render = int(nm.split("_LOD")[-1][0]) != lod
        elif o.type == "MESH":
            o.hide_render = lod == 2
    if doors:
        for o in new:
            nm = o.name.split(".")[0]
            ang = None
            if nm in ("Door_FrontLeft", "Door_RearLeft") and nm != "Door_RearLeft":
                ang = -70
            elif nm == "Door_FrontRight":
                ang = 70
            elif nm == "Door_RearLeft":
                ang = -100 if is_van(path) else -70
            elif nm == "Door_RearRight":
                ang = 100 if is_van(path) else 70
            if ang is not None:
                if "Taxi" in path and nm in ("Door_RearLeft", "Door_RearRight"):
                    ang = -ang
                rotate_about(o, Vector((0, 0, 1)), ang * doors)
            if nm == "Door_SlideLeft":
                rear = placer.matrix_world.to_3x3() @ Vector((0, 1, 0))  # vehicle rear = Blender +Y
                left = placer.matrix_world.to_3x3() @ Vector((1, 0, 0))  # vehicle left = Blender +X
                o.matrix_world = Matrix.Translation(rear * 0.95 * doors + left * 0.07 * doors) @ o.matrix_world
            if nm == "Door_Tailgate":
                left = placer.matrix_world.to_3x3() @ Vector((1, 0, 0))
                rotate_about(o, left, 95 * doors)
            bpy.context.view_layer.update()
    return placer, new


def is_van(path):
    return "Van" in os.path.basename(path)


def rotate_about(o, axis_world, deg):
    bpy.context.view_layer.update()
    p = o.matrix_world.translation.copy()
    R = Matrix.Rotation(math.radians(deg), 4, axis_world)
    o.matrix_world = Matrix.Translation(p) @ R @ Matrix.Translation(-p) @ o.matrix_world


def box(mat, x0, x1, y0, y1, z0, z1):
    me = bpy.data.meshes.new("box")
    v = [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0), (x0, y0, z1), (x1, y0, z1), (x1, y1, z1),
         (x0, y1, z1)]
    f = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
    me.from_pydata(v, [], f)
    col = me.color_attributes.new("Col", "BYTE_COLOR", "CORNER")
    for c in col.data:
        c.color_srgb = (1, 1, 1, 1)
    me.materials.append(mat)
    o = bpy.data.objects.new("ground", me)
    bpy.context.scene.collection.objects.link(o)
    return o


def ground(mats, roads=True):
    box(mats["ASPHALT"], -200, 200, -200, 200, -0.05, 0.0)
    if roads:
        for (x0, x1, y0, y1) in ((-60, 60, 7.5, 11.5), (-60, 60, -11.5, -7.5)):
            box(mats["PAVE"], x0, x1, y0, y1, 0.0, 0.15)
        x = -60
        while x < 60:
            box(mats["LINE"], x, x + 3, -0.07, 0.07, 0.0, 0.01)
            x += 6


def lights(dusk, sun_az=225.0):
    scn = bpy.context.scene
    world = bpy.data.worlds.get("World") or bpy.data.worlds.new("World")
    scn.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    bg.inputs[0].default_value = (0.11, 0.12, 0.22, 1) if dusk else (0.5, 0.62, 0.82, 1)
    bg.inputs[1].default_value = 0.9
    ld = bpy.data.lights.new("sun", "SUN")
    ld.energy = 3.0 if dusk else 4.2
    ld.color = (1.0, 0.58, 0.33) if dusk else (1.0, 0.9, 0.76)
    ld.angle = math.radians(2.5)
    sun = bpy.data.objects.new("sun", ld)
    elev = 12.0 if dusk else 34.0
    sun.rotation_euler = (math.radians(90 - elev), 0, math.radians(sun_az))
    scn.collection.objects.link(sun)


def camera(focus, pitch=50.0, yaw=45.0, dist=60.0, fov=35.0):
    scn = bpy.context.scene
    cd = bpy.data.cameras.new("cam")
    cd.sensor_fit = "VERTICAL"
    cd.sensor_height = 24.0
    cd.lens = 24.0 / (2.0 * math.tan(math.radians(fov) / 2.0))
    cd.clip_end = 1000
    cam = bpy.data.objects.new("cam", cd)
    p, y = math.radians(pitch), math.radians(yaw)
    d = Vector((-math.sin(y) * math.cos(p), math.cos(y) * math.cos(p), -math.sin(p)))
    cam.location = Vector(focus) - d * dist
    cam.rotation_euler = (math.radians(90 - pitch), 0, y)
    scn.collection.objects.link(cam)
    scn.camera = cam


def setup(dusk):
    scn = bpy.context.scene
    scn.render.resolution_x, scn.render.resolution_y = RES
    scn.render.resolution_percentage = 100
    scn.render.image_settings.file_format = "PNG"
    scn.render.film_transparent = False
    try:
        scn.view_settings.view_transform = "AgX"
        scn.view_settings.look = "AgX - Medium High Contrast"
    except Exception:
        pass
    scn.view_settings.exposure = 0.3 if dusk else 0.0
    scn.render.engine = "BLENDER_EEVEE"
    ee = scn.eevee
    for attr, val in (("taa_render_samples", SAMPLES), ("use_shadows", True), ("use_gtao", True),
                      ("use_raytracing", True), ("shadow_ray_count", 2), ("shadow_step_count", 8),
                      ("fast_gi_method", "GLOBAL_ILLUMINATION")):
        if hasattr(ee, attr):
            try:
                setattr(ee, attr, val)
            except Exception:
                pass


def render(name):
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, name + ".png")
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("rendered", path, flush=True)


def person(mats, x, y, h=1.8):
    """1.8 m hi-vis stand-in figure for scale checks."""
    bpy.ops.mesh.primitive_cylinder_add(vertices=12, radius=0.24, depth=h - 0.25, location=(x, y, (h - 0.25) / 2))
    body = bpy.context.active_object
    bpy.ops.mesh.primitive_uv_sphere_add(segments=12, ring_count=8, radius=0.12, location=(x, y, h - 0.12))
    head = bpy.context.active_object
    m = mats.get("PERSON") or m_plain("PV_Person", (0.75, 0.85, 0.05), 0.6)
    mats["PERSON"] = m
    for o in (body, head):
        o.data.materials.append(m)
        col = o.data.color_attributes.new("Col", "BYTE_COLOR", "CORNER")
        for c in col.data:
            c.color_srgb = (1, 1, 1, 1)


def label(text, x, y, z, size=0.5):
    cu = bpy.data.curves.new("lbl", "FONT")
    cu.body = text
    cu.size = size
    cu.align_x = "CENTER"
    o = bpy.data.objects.new("lbl", cu)
    o.location = (x, y, z)
    o.rotation_euler = (math.radians(60), 0, 0)
    m = bpy.data.materials.get("PV_Label") or m_light(1.0)
    m.name = "PV_Label"
    cu.materials.append(m)
    bpy.context.scene.collection.objects.link(o)


def blue_glow(objs, energy=60.0):
    """Point lights at blue light children so the dusk renders show the flash spill."""
    for o in objs:
        nm = o.name.split(".")[0]
        if nm.startswith("Light_Blue") and not o.hide_render:
            ld = bpy.data.lights.new("bl", "POINT")
            ld.energy = energy
            ld.color = (0.15, 0.35, 1.0)
            ld.shadow_soft_size = 0.3
            lo = bpy.data.objects.new("bl", ld)
            lo.location = o.matrix_world.translation + Vector((0, 0, 0.3))
            bpy.context.scene.collection.objects.link(lo)


# ---------------------------------------------------------------- shots

VEHICLES = ["PoliceVan", "PoliceRiotVan", "PoliceCar", "PoliceWaterCannon", "Car_Hatchback_Red", "Car_Saloon_Black",
            "Car_Estate_Silver", "Taxi_Cab", "Bus_SingleDeck"]


def vpath(n):
    return os.path.join(VEH, n + ".fbx")


def ppath(n):
    return os.path.join(PROPS, n + ".fbx")


def shot_vehicles_close():
    clear()
    mats = make_mats(False)
    ground(mats, roads=False)
    lights(False)
    x = 0.0
    names = [n for n in VEHICLES if os.path.exists(vpath(n))]
    for n in names:
        w = 3.0 if "Bus" not in n and "Water" not in n else 3.6
        place(vpath(n), mats, x, 0, yaw=0, lod=0)
        x += w
    person(mats, -2.0, -2.0)
    camera((x / 2 - 1.5, 0, 1.0), pitch=24, yaw=-35, dist=30, fov=35)
    setup(False)
    render("vehicles_close")


def shot_police_doors_open():
    clear()
    mats = make_mats(True)
    ground(mats, roads=False)
    lights(True, sun_az=150)
    objs = []
    for n, x, yaw in (("PoliceVan", 0, -60), ("PoliceCar", 6.5, -60), ("Taxi_Cab", 12.5, -60)):
        if os.path.exists(vpath(n)):
            objs += place(vpath(n), mats, x, 0, yaw=yaw, lod=0, doors=1.0)[1]
    blue_glow(objs)
    person(mats, 3.2, -3.0)
    camera((6.0, 0, 1.0), pitch=32, yaw=215, dist=20, fov=35)
    setup(True)
    render("police_doors_open")


def shot_lod_compare():
    clear()
    mats = make_mats(False)
    ground(mats, roads=False)
    lights(False)
    for lod in (0, 1, 2):
        for k, n in enumerate(("PoliceVan", "PoliceCar", "Car_Hatchback_Red")):
            if os.path.exists(vpath(n)):
                place(vpath(n), mats, k * 7.5, lod * 3.2, yaw=-90, lod=lod)
    camera((7.5, 3.2, 0.8), pitch=38, yaw=230, dist=24, fov=35)
    setup(False)
    render("lod_compare")


def street(mats, dusk, props=True):
    ground(mats)
    objs = []
    # parked and moving vehicles along the street
    layout = [("PoliceVan", -18, -5.3, 0), ("PoliceVan", -10.5, -5.3, 0), ("PoliceCar", -3, -5.3, 0),
              ("PoliceRiotVan", 6, -5.3, 0), ("PoliceWaterCannon", 16, -3.0, 180),
              ("Car_Hatchback_Red", -16, 5.4, 180), ("Car_Saloon_Black", -10, 5.4, 180),
              ("Car_Estate_Silver", -4, 5.4, 180), ("Taxi_Cab", 2.5, 5.4, 180), ("Bus_SingleDeck", 12, 3.2, 180),
              ("Car_Hatchback_Blue", 24, 5.4, 180), ("Car_Saloon_Grey", 26, -5.3, 0)]
    for n, x, y, yaw in layout:
        if os.path.exists(vpath(n)):
            # LOD the 60 m game camera picks: police keep LOD1 to 0.05, a 4.3 m car is ~0.11 -> LOD2
            lod = 1 if n.startswith(("Police", "Bus")) else 2
            objs += place(vpath(n), mats, x, y, yaw=yaw - 90, lod=lod)[1]
    if props:
        # barrier line on the south pavement, cones, lamps, furniture on the north pavement
        for k in range(14):
            if os.path.exists(ppath("Barrier_Crowd")):
                place(ppath("Barrier_Crowd"), mats, -22 + k * 2.3, -7.9, yaw=0, lod=1)
        for k, n in enumerate(["Cone"] * 6):
            if os.path.exists(ppath(n)):
                place(ppath(n), mats, 0 + k * 1.2, -2.0, lod=1)
        x = -28
        for n in ("Lamp_Victorian", "Bench", "Bin", "Bollard", "Post_Box", "Phone_Box", "Lamp_Modern",
                  "Bus_Stop", "Cafe_TableSet", "Cafe_Parasol", "A_Board", "Bike_Rack", "Planter",
                  "Lamp_Victorian", "Market_Stall", "Traffic_Light", "Belisha_Beacon", "Railings"):
            if os.path.exists(ppath(n)):
                place(ppath(n), mats, x, 9.0, yaw=180, lod=1)
            x += 3.4
        for n, x, y in (("Police_Tent", 20, -14), ("Fence_Heras", 26, -12), ("Fence_Heras", 29.5, -12),
                        ("Turnstile", 14, -14), ("Cordon_Post", 8, -12.5), ("Cordon_Post", 11, -12.5),
                        ("Cordon_Tape", 9.5, -12.5)):
            if os.path.exists(ppath(n)):
                place(ppath(n), mats, x, y, lod=1)
    if dusk:
        blue_glow(objs, 120.0)
    return objs


def shot_street(dusk):
    clear()
    mats = make_mats(dusk)
    street(mats, dusk)
    lights(dusk)
    camera((0, 0, 0), pitch=50, yaw=45, dist=60, fov=35)
    setup(dusk)
    render("street_game_dusk" if dusk else "street_game_day")


def shot_props_close(names, name):
    clear()
    mats = make_mats(False)
    ground(mats, roads=False)
    lights(False)
    names = [n for n in names if os.path.exists(ppath(n))]
    cols = 6
    for i, n in enumerate(names):
        x, y = (i % cols) * 3.2, -(i // cols) * 3.6
        place(ppath(n), mats, x, y, yaw=180, lod=0)
    rows = (len(names) + cols - 1) // cols
    camera(((cols - 1) * 1.6, -(rows - 1) * 1.8, 0.8), pitch=30, yaw=180 + 20, dist=10 + 7 * rows, fov=35)
    setup(False)
    render(name)


PROPS_STREET = ["Lamp_Victorian", "Lamp_Modern", "Bin", "Bench", "Bollard", "Bus_Stop", "Phone_Box", "Post_Box",
                "Traffic_Light", "Belisha_Beacon", "Railings", "Planter", "Cafe_TableSet", "Cafe_Parasol",
                "Picnic_Bench", "Market_Stall", "A_Board", "Bike_Rack"]
PROPS_POLICE = ["Barrier_Crowd", "Barrier_Crowd_Police", "Cone", "Cordon_Post", "Cordon_Tape", "Fence_Heras",
                "Turnstile", "Police_Tent"]


def main():
    shots = {
        "vehicles_close": shot_vehicles_close,
        "police_doors_open": shot_police_doors_open,
        "lod_compare": shot_lod_compare,
        "props_close": lambda: shot_props_close(PROPS_STREET, "props_close"),
        "props_police_close": lambda: shot_props_close(PROPS_POLICE, "props_police_close"),
        "street_game_day": lambda: shot_street(False),
        "street_game_dusk": lambda: shot_street(True),
    }
    for k, fn in shots.items():
        if SHOTS and k not in SHOTS:
            continue
        fn()


main()
