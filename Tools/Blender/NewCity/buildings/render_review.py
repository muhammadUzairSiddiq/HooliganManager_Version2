"""Review renders for the Harbourne building kit (WP4), made from the exported FBX files.

Run headless from the project root:
  "D:/Tools/Blender/blender-5.3.1-windows-x64/blender.exe" -b --factory-startup \
      --python Tools/Blender/NewCity/buildings/render_review.py -- [--shots a,b] [--engine EEVEE|CYCLES]
      [--fbx DIR] [--out DIR] [--res 1672x941] [--samples 64]

Shots: street_game_day, street_game_dusk, street_close, pub_close, hq_close, corner_close,
sheet_terraces, sheet_shops, sheet_landmarks, lod_compare (default: all).
Materials here are preview stand-ins with the contract names (procedural brick, slate,
paint...) so the renders read like the game; Unity uses the real shared materials.
"""
import math
import os
import sys

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def arg(name, default=None):
    if name in ARGS:
        i = ARGS.index(name)
        return ARGS[i + 1] if i + 1 < len(ARGS) else True
    return default


FBX = arg("--fbx", os.path.join(ROOT, "Assets", "NewCity", "Art", "Models", "Buildings"))
OUT = arg("--out", os.path.join(ROOT, "Artifacts", "NewCity", "Art", "buildings"))
ENGINE = arg("--engine", "EEVEE")
RES = [int(v) for v in arg("--res", "1672x941").split("x")]
SAMPLES = int(arg("--samples", "64"))
EXTRA_FBX = []  # further folders searched by load() (used by the stadium review)
SHOTS = [s for s in (arg("--shots", "") or "").split(",") if s]


# ---------------------------------------------------------------- preview materials

def _nodes(mat):
    mat.use_nodes = True
    nt = mat.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return nt, bsdf


def _vcol(nt):
    va = nt.nodes.new("ShaderNodeVertexColor")
    va.layer_name = ""
    return va


def _mul(nt, a, b):
    m = nt.nodes.new("ShaderNodeMix")
    m.data_type = "RGBA"
    m.blend_type = "MULTIPLY"
    m.inputs["Factor"].default_value = 1.0
    nt.links.new(a, m.inputs[6])
    if isinstance(b, (tuple, list)):
        m.inputs[7].default_value = (*b[:3], 1.0)
    else:
        nt.links.new(b, m.inputs[7])
    return m.outputs[2]


def _uv(nt):
    tc = nt.nodes.new("ShaderNodeTexCoord")
    return tc.outputs["UV"]


def _finish(nt, bsdf, base, ao_strength=1.0, rough=0.8, metal=0.0, normal=None):
    va = _vcol(nt)
    c = _mul(nt, base, va.outputs["Color"])
    # AO in alpha
    ao = nt.nodes.new("ShaderNodeMath")
    ao.operation = "POWER"
    nt.links.new(va.outputs["Alpha"], ao.inputs[0])
    ao.inputs[1].default_value = ao_strength
    comb = nt.nodes.new("ShaderNodeCombineColor")
    for k in range(3):
        nt.links.new(ao.outputs[0], comb.inputs[k])
    c = _mul(nt, c, comb.outputs[0])
    nt.links.new(c, bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = metal
    if normal is not None:
        nt.links.new(normal, bsdf.inputs["Normal"])


def _noise_mix(nt, uv, c1, c2, scale=3.0, detail=4.0):
    nz = nt.nodes.new("ShaderNodeTexNoise")
    nz.inputs["Scale"].default_value = scale
    nz.inputs["Detail"].default_value = detail
    nt.links.new(uv, nz.inputs["Vector"])
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].color = (*c1, 1)
    ramp.color_ramp.elements[1].color = (*c2, 1)
    nt.links.new(nz.outputs["Fac"], ramp.inputs["Fac"])
    return ramp.outputs["Color"]


def _brick(name, c1, c2, mortar, bw=0.215, rh=0.075, mortar_w=0.009, rough=0.85, bump=0.5):
    mat = bpy.data.materials.new(name)
    nt, bsdf = _nodes(mat)
    uv = _uv(nt)
    br = nt.nodes.new("ShaderNodeTexBrick")
    br.offset = 0.5
    br.inputs["Scale"].default_value = 1.0
    br.inputs["Brick Width"].default_value = bw
    br.inputs["Row Height"].default_value = rh
    br.inputs["Mortar Size"].default_value = mortar_w
    br.inputs["Bias"].default_value = 0.0
    br.inputs["Color1"].default_value = (*c1, 1)
    br.inputs["Color2"].default_value = (*c2, 1)
    br.inputs["Mortar"].default_value = (*mortar, 1)
    nt.links.new(uv, br.inputs["Vector"])
    grime = _noise_mix(nt, uv, (0.78, 0.76, 0.74), (1.0, 1.0, 1.0), scale=0.8)
    base = _mul(nt, br.outputs["Color"], grime)
    bm = nt.nodes.new("ShaderNodeBump")
    bm.inputs["Strength"].default_value = bump
    bm.inputs["Distance"].default_value = 0.01
    nt.links.new(br.outputs["Fac"], bm.inputs["Height"])
    _finish(nt, bsdf, base, rough=rough, normal=bm.outputs["Normal"])
    return mat


def _plain(name, col, rough=0.7, metal=0.0, noise=(0.88, 1.0), scale=4.0):
    mat = bpy.data.materials.new(name)
    nt, bsdf = _nodes(mat)
    uv = _uv(nt)
    base = _noise_mix(nt, uv, tuple(c * noise[0] for c in col), tuple(min(1, c * noise[1]) for c in col), scale=scale)
    _finish(nt, bsdf, base, rough=rough, metal=metal)
    return mat


def _glass(name, dusk):
    mat = bpy.data.materials.new(name)
    nt, bsdf = _nodes(mat)
    va = _vcol(nt)
    bsdf.inputs["Base Color"].default_value = (0.03, 0.045, 0.06, 1)
    bsdf.inputs["Roughness"].default_value = 0.06
    bsdf.inputs["Specular IOR Level"].default_value = 0.9
    # per-window warm interior: noise on a coarse position grid decides which windows are lit
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    sc = nt.nodes.new("ShaderNodeVectorMath")
    sc.operation = "SCALE"
    sc.inputs[3].default_value = 0.7
    nt.links.new(geo.outputs["Position"], sc.inputs[0])
    fl = nt.nodes.new("ShaderNodeVectorMath")
    fl.operation = "FLOOR"
    nt.links.new(sc.outputs[0], fl.inputs[0])
    wn = nt.nodes.new("ShaderNodeTexWhiteNoise")
    wn.noise_dimensions = "3D"
    nt.links.new(fl.outputs[0], wn.inputs["Vector"])
    gt = nt.nodes.new("ShaderNodeMath")
    gt.operation = "GREATER_THAN"
    gt.inputs[1].default_value = 0.55 if dusk else 0.7
    nt.links.new(wn.outputs["Value"], gt.inputs[0])
    st = nt.nodes.new("ShaderNodeMath")
    st.operation = "MULTIPLY"
    st.inputs[1].default_value = 1.6 if dusk else 0.25
    nt.links.new(gt.outputs[0], st.inputs[0])
    aom = nt.nodes.new("ShaderNodeMath")
    aom.operation = "MULTIPLY"
    nt.links.new(st.outputs[0], aom.inputs[0])
    nt.links.new(va.outputs["Alpha"], aom.inputs[1])
    bsdf.inputs["Emission Color"].default_value = (1.0, 0.62, 0.32, 1)
    nt.links.new(aom.outputs[0], bsdf.inputs["Emission Strength"])
    return mat


def _emissive(name, strength):
    mat = bpy.data.materials.new(name)
    nt, bsdf = _nodes(mat)
    bsdf.inputs["Base Color"].default_value = (1.0, 0.85, 0.6, 1)
    bsdf.inputs["Emission Color"].default_value = (1.0, 0.72, 0.42, 1)
    bsdf.inputs["Emission Strength"].default_value = strength
    return mat


def make_materials(dusk):
    for m in list(bpy.data.materials):
        bpy.data.materials.remove(m)
    mats = {
        "M_Brick_Red": _brick("M_Brick_Red", (0.36, 0.11, 0.07), (0.46, 0.16, 0.1), (0.55, 0.52, 0.47)),
        "M_Brick_Brown": _brick("M_Brick_Brown", (0.2, 0.09, 0.06), (0.26, 0.12, 0.08), (0.45, 0.42, 0.38)),
        "M_Brick_Painted": _plain("M_Brick_Painted", (0.86, 0.85, 0.82), rough=0.85, noise=(0.9, 1.0), scale=2),
        "M_Stone_Trim": _plain("M_Stone_Trim", (0.78, 0.74, 0.66), rough=0.75, noise=(0.85, 1.0), scale=6),
        "M_Roof_Slate": _brick("M_Roof_Slate", (0.085, 0.095, 0.115), (0.11, 0.12, 0.14), (0.05, 0.05, 0.06),
                               bw=0.3, rh=0.16, mortar_w=0.006, rough=0.55, bump=0.3),
        "M_Roof_Flat": _plain("M_Roof_Flat", (0.16, 0.16, 0.17), rough=0.9, noise=(0.8, 1.0), scale=1.5),
        "M_Window_Glass": _glass("M_Window_Glass", dusk),
        "M_Wood_Paint": _plain("M_Wood_Paint", (0.9, 0.9, 0.9), rough=0.45, noise=(0.95, 1.0)),
        "M_Metal_Dark": _plain("M_Metal_Dark", (0.06, 0.06, 0.065), rough=0.45, metal=0.6),
        "M_Metal_Galvanised": _plain("M_Metal_Galvanised", (0.55, 0.57, 0.6), rough=0.4, metal=0.8),
        "M_Concrete": _plain("M_Concrete", (0.52, 0.51, 0.49), rough=0.9, noise=(0.85, 1.0), scale=2),
        "M_Asphalt": _plain("M_Asphalt", (0.07, 0.07, 0.075), rough=0.6 if dusk else 0.85, noise=(0.8, 1.1), scale=8),
        "M_Pavement": _brick("M_Pavement", (0.42, 0.41, 0.39), (0.47, 0.46, 0.44), (0.3, 0.3, 0.29), bw=0.6,
                             rh=0.6, mortar_w=0.01, rough=0.8, bump=0.2),
        "M_Grass": _plain("M_Grass", (0.14, 0.3, 0.07), rough=0.9, noise=(0.7, 1.1), scale=10),
        "M_Fabric_Awning": _plain("M_Fabric_Awning", (0.95, 0.95, 0.95), rough=0.85),
        "M_Signage": _plain("M_Signage", (0.95, 0.95, 0.95), rough=0.5),
        "M_Emissive_Lights": _emissive("M_Emissive_Lights", 6.0 if dusk else 0.8),
        "LineWhite": _plain("LineWhite", (0.8, 0.8, 0.75), rough=0.7),
        "LabelWhite": _emissive("LabelWhite", 1.0),
    }
    return mats


# ---------------------------------------------------------------- scene helpers

LIB = {}
CHECKED = set()


def clear():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for coll in (bpy.data.meshes, bpy.data.lights, bpy.data.cameras, bpy.data.curves):
        for d in list(coll):
            coll.remove(d)
    LIB.clear()


def load(name, mats):
    """Import one FBX once; returns {lod: mesh data} for instancing."""
    if name in LIB:
        return LIB[name]
    path = next((os.path.join(d, name + ".fbx") for d in [FBX] + EXTRA_FBX
                 if os.path.exists(os.path.join(d, name + ".fbx"))), os.path.join(FBX, name + ".fbx"))
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path, axis_forward="-Z", axis_up="Y", use_custom_normals=True)
    new = [o for o in bpy.data.objects if o not in before]
    bpy.context.view_layer.update()
    lods = {}
    for o in new:
        if o.type == "MESH":
            # the importer converts the file's Y-up axes with object rotations; bake them in
            o.data.transform(o.matrix_world)
            if name not in CHECKED:
                xs = [v.co.x for v in o.data.vertices]
                ys = [v.co.y for v in o.data.vertices]
                zs = [v.co.z for v in o.data.vertices]
                print(f"bounds {o.name}: x {min(xs):.2f}..{max(xs):.2f} y {min(ys):.2f}..{max(ys):.2f} "
                      f"z {min(zs):.2f}..{max(zs):.2f}", flush=True)
                CHECKED.add(name)
            for slot in o.material_slots:
                if slot.material:
                    base = slot.material.name.split(".")[0]
                    if base in mats:
                        slot.material = mats[base]
            lod = int(o.name.split("_LOD")[-1][0])
            o.data.name = o.name
            lods[lod] = o.data
    for o in new:
        bpy.data.objects.remove(o, do_unlink=True)
    LIB[name] = lods
    return lods


def place(name, mats, x, y, rot_deg=0.0, lod=0, z=0.0):
    lods = load(name, mats)
    me = lods.get(lod) or lods[0]
    o = bpy.data.objects.new(f"{name}@{x:.0f},{y:.0f}", me)
    o.location = (x, y, z)
    o.rotation_euler = (0, 0, math.radians(rot_deg))
    bpy.context.scene.collection.objects.link(o)
    return o


def box(mat, x0, x1, y0, y1, z0, z1):
    me = bpy.data.meshes.new("box")
    v = [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0), (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]
    f = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
    me.from_pydata(v, [], f)
    uv = me.uv_layers.new()
    for poly in me.polygons:
        n = poly.normal
        for li in poly.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            if abs(n.z) > 0.5:
                uv.data[li].uv = (co.x, co.y)
            elif abs(n.x) > 0.5:
                uv.data[li].uv = (co.y, co.z)
            else:
                uv.data[li].uv = (co.x, co.z)
    col = me.color_attributes.new("Col", "BYTE_COLOR", "CORNER")
    for c in col.data:
        c.color_srgb = (1, 1, 1, 1)
    me.materials.append(mat)
    o = bpy.data.objects.new("ground", me)
    bpy.context.scene.collection.objects.link(o)
    return o


def label(text, x, y, z, mats, size=0.9, rot=(60, 0, 0)):
    cu = bpy.data.curves.new("lbl", "FONT")
    cu.body = text
    cu.size = size
    cu.align_x = "CENTER"
    o = bpy.data.objects.new("lbl", cu)
    o.location = (x, y, z)
    o.rotation_euler = tuple(math.radians(a) for a in rot)
    cu.materials.append(mats["LabelWhite"])
    bpy.context.scene.collection.objects.link(o)


def streets(mats, roads, pavements):
    box(mats["M_Asphalt"], -200, 200, -200, 200, -0.05, 0.0)
    for (x0, x1, y0, y1) in pavements:
        box(mats["M_Pavement"], x0, x1, y0, y1, 0.0, 0.15)
    for (x0, x1, y0, y1, along_x) in roads:
        # dashed centre line
        if along_x:
            yc = (y0 + y1) / 2
            x = x0
            while x < x1:
                box(mats["LineWhite"], x, min(x + 3, x1), yc - 0.07, yc + 0.07, 0.0, 0.01)
                x += 6
        else:
            xc = (x0 + x1) / 2
            y = y0
            while y < y1:
                box(mats["LineWhite"], xc - 0.07, xc + 0.07, y, min(y + 3, y1), 0.0, 0.01)
                y += 6


def lights(dusk, sun_az=225.0):
    scn = bpy.context.scene
    world = bpy.data.worlds.get("World") or bpy.data.worlds.new("World")
    scn.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if dusk:
        bg.inputs[0].default_value = (0.11, 0.12, 0.22, 1)
        bg.inputs[1].default_value = 0.9
    else:
        bg.inputs[0].default_value = (0.5, 0.62, 0.82, 1)
        bg.inputs[1].default_value = 0.9
    ld = bpy.data.lights.new("sun", "SUN")
    ld.energy = 3.2 if dusk else 4.2
    ld.color = (1.0, 0.58, 0.33) if dusk else (1.0, 0.9, 0.76)
    ld.angle = math.radians(2.5)
    sun = bpy.data.objects.new("sun", ld)
    elev = 12.0 if dusk else 34.0
    sun.rotation_euler = (math.radians(90 - elev), 0, math.radians(sun_az))
    scn.collection.objects.link(sun)


def camera(focus, pitch=50.0, yaw=45.0, dist=60.0, fov=35.0, name="cam"):
    scn = bpy.context.scene
    cd = bpy.data.cameras.new(name)
    cd.sensor_fit = "VERTICAL"
    cd.sensor_height = 24.0
    cd.lens = 24.0 / (2.0 * math.tan(math.radians(fov) / 2.0))
    cd.clip_end = 1000
    cam = bpy.data.objects.new(name, cd)
    p, y = math.radians(pitch), math.radians(yaw)
    d = Vector((-math.sin(y) * math.cos(p), math.cos(y) * math.cos(p), -math.sin(p)))
    cam.location = Vector(focus) - d * dist
    cam.rotation_euler = (math.radians(90 - pitch), 0, y)
    scn.collection.objects.link(cam)
    scn.camera = cam
    return cam


def setup_render(dusk):
    scn = bpy.context.scene
    scn.render.resolution_x, scn.render.resolution_y = RES
    scn.render.resolution_percentage = 100
    scn.render.image_settings.file_format = "PNG"
    try:
        scn.view_settings.view_transform = "AgX"
        scn.view_settings.look = "AgX - Medium High Contrast"
    except Exception:
        pass
    scn.view_settings.exposure = 0.3 if dusk else 0.0
    if ENGINE.upper() == "CYCLES":
        scn.render.engine = "CYCLES"
        scn.cycles.samples = SAMPLES
        scn.cycles.use_denoising = True
        scn.cycles.device = "CPU"
    else:
        scn.render.engine = "BLENDER_EEVEE"
        ee = scn.eevee
        for attr, val in (("taa_render_samples", SAMPLES), ("use_shadows", True), ("use_gtao", True),
                          ("gtao_distance", 1.5), ("use_raytracing", True), ("shadow_ray_count", 2),
                          ("shadow_step_count", 8), ("use_soft_shadows", True), ("fast_gi_method", "GLOBAL_ILLUMINATION")):
            if hasattr(ee, attr):
                try:
                    setattr(ee, attr, val)
                except Exception:
                    pass


def render(name):
    path = os.path.join(OUT, name + ".png")
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("rendered", path, flush=True)


# ---------------------------------------------------------------- the review street

ROW_A_WEST = [("CornerFlats_4S_L", 10, None), ("Shop_Classic_W5", 5, "Upper_2F_W5_Plainx"),
              ("Shop_Takeaway_W6", 6, "Upper_2F_W6_Render"), ("Shop_Pentice_W5", 5, "Upper_2F_W5_Parapet"),
              ("Shop_TwinDoor_W6", 6, "Upper_1F_W6_Brick"), ("Shop_Classic_W6", 6, "Upper_2F_W6_Parapet"),
              ("Terrace_3S_W5_End_R", 5, None)]
ROW_B_WEST = [("CornerShop_Chippy_R", 11, None), ("Terrace_2S_W5_Plain", 5, None), ("Terrace_2S_W5_Bay", 5, None),
              ("Terrace_2S_W5_Render", 5, None), ("Terrace_2S_W6_Bay", 6, None), ("Terrace_2S_W4_Plain", 4, None),
              ("Terrace_2S_W5_Bay", 5, None), ("Terrace_2S_W6_Render", 6, None), ("Terrace_2S_W5_Plain", 5, None)]
ROW_A_EAST = [("Terrace_2S_W5_End_R", 5, None), ("Terrace_2S_W5_Plain", 5, None), ("Terrace_2S_W5_Bay", 5, None),
              ("Terrace_2S_W4_Render", 4, None), ("Terrace_2S_W6_Plain", 6, None), ("Terrace_2S_W5_Bay", 5, None),
              ("Terrace_2S_W5_Render", 5, None)]
ROW_B_EAST = [("Terrace_3S_W5_Corner_L", 5, None), ("Terrace_3S_W5_Bay", 5, None), ("Terrace_3S_W6_Plain", 6, None),
              ("Terrace_3S_W5_Render", 5, None), ("Terrace_3S_W4_Bay", 4, None), ("Terrace_3S_W6_Render", 6, None),
              ("Terrace_3S_W5_Plain", 5, None)]


def build_street(mats, lod):
    """Junction: main road along X (y 3-15), side road along Y (x 0-12).
    Row A faces +Y at y=0, row B faces -Y at y=18. Pub on the east corner of row A,
    HQ on the east corner of row B; corner flats and the chippy on the west corners."""
    streets(mats, roads=[(-120, 140, 3, 15, True), (0, 12, -60, 80, False)],
            pavements=[(-120, -3, 0, 3), (15, 140, 0, 3), (-120, -3, 15, 18), (15, 140, 15, 18),
                       (-3, 0, -60, 0), (12, 15, -60, 0), (-3, 0, 18, 80), (12, 15, 18, 80),
                       (-3, 0, 0, 3), (12, 15, 0, 3), (-3, 0, 15, 18), (12, 15, 15, 18)])
    # row A west: facing +Y, runs towards -X from the junction (pivot = right-hand end in world x)
    x = -3.0
    for name, w, upper in ROW_A_WEST:
        place(name, mats, x, 0.0, 0, lod)
        if upper:
            place(upper.replace("Plainx", "Brick"), mats, x, 0.0, 0, lod)
        x -= w
    # row A east: pub plot (20 m) then terraces running +X
    place("Pub_TheCrown", mats, 35.0, 0.0, 0, lod)
    x = 35.0
    for name, w, upper in ROW_A_EAST:
        x += w
        place(name, mats, x, 0.0, 0, lod)
    # row B west: facing -Y at y=18, rot 180: module spans [x, x+w]
    x = -3.0
    for name, w, upper in ROW_B_WEST:
        x -= w
        place(name, mats, x, 18.0, 180, lod)
    # row B east: HQ (14 m) at the junction, then terraces
    place("HQ_SupportersClub", mats, 15.0, 18.0, 180, lod)
    x = 29.0
    for name, w, upper in ROW_B_EAST:
        place(name, mats, x, 18.0, 180, lod)
        x += w
    # side street, south-west block: corner flats' side continues with a terrace running -Y
    # (faces +X at x=-3 is the corner flats' side; add back-to-back terrace facing the side road)
    y = -10.0
    for name, w in (("Terrace_2S_W5_Bay", 5), ("Terrace_2S_W5_Plain", 5), ("Terrace_2S_W5_Render", 5)):
        place(name, mats, -3.0, y, -90, lod)
        y -= w


def shot_street(dusk, lod=1, yaw=45.0, name="street_game_day"):
    clear()
    mats = make_materials(dusk)
    build_street(mats, lod)
    lights(dusk, sun_az=200.0 if not dusk else 250.0)
    camera((6.0, 9.0, 0.0), pitch=50.0, yaw=yaw, dist=60.0, fov=35.0)
    setup_render(dusk)
    render(name)


def shot_close(name, focus, yaw, dist=26.0, pitch=32.0, dusk=False, lod=0):
    clear()
    mats = make_materials(dusk)
    build_street(mats, lod)
    lights(dusk, sun_az=200.0 if not dusk else 250.0)
    camera(focus, pitch=pitch, yaw=yaw, dist=dist, fov=35.0)
    setup_render(dusk)
    render(name)


SHEETS = {
    "sheet_terraces": [n for n in [
        "Terrace_2S_W4_Plain", "Terrace_2S_W4_Bay", "Terrace_2S_W4_Render",
        "Terrace_2S_W5_Plain", "Terrace_2S_W5_Bay", "Terrace_2S_W5_Render",
        "Terrace_2S_W6_Plain", "Terrace_2S_W6_Bay", "Terrace_2S_W6_Render",
        "Terrace_3S_W4_Plain", "Terrace_3S_W4_Bay", "Terrace_3S_W4_Render",
        "Terrace_3S_W5_Plain", "Terrace_3S_W5_Bay", "Terrace_3S_W5_Render",
        "Terrace_3S_W6_Plain", "Terrace_3S_W6_Bay", "Terrace_3S_W6_Render",
        "Terrace_2S_W5_End_L", "Terrace_2S_W5_End_R", "Terrace_2S_W5_Corner_L", "Terrace_2S_W5_Corner_R",
        "Terrace_2S_W5_Corner_Bay_R", "Terrace_3S_W5_End_L", "Terrace_3S_W5_End_R", "Terrace_3S_W5_Corner_L",
        "Terrace_3S_W5_Corner_R", "Terrace_3S_W5_Corner_Bay_L"]],
    "sheet_shops": [("Shop_Classic_W5", "Upper_1F_W5_Brick"), ("Shop_Classic_W6", "Upper_2F_W6_Brick"),
                    ("Shop_TwinDoor_W5", "Upper_2F_W5_Render"), ("Shop_TwinDoor_W6", "Upper_1F_W6_Render"),
                    ("Shop_Takeaway_W5", "Upper_1F_W5_Parapet"), ("Shop_Takeaway_W6", "Upper_2F_W6_Parapet"),
                    ("Shop_Pentice_W5", "Upper_2F_W5_Brick"), ("Shop_Pentice_W6", "Upper_1F_W6_Brick"),
                    ("Shop_Classic_W5", "Upper_2F_W5_Parapet"), ("Shop_Pentice_W6", "Upper_2F_W6_Render"),
                    ("Shop_TwinDoor_W5", "Upper_1F_W5_Render"), ("Shop_Takeaway_W6", "Upper_1F_W6_Parapet")],
    "sheet_landmarks": ["Pub_TheCrown", "HQ_SupportersClub", "CornerShop_Chippy_R", "CornerShop_Chippy_L",
                        "CornerFlats_3S_R", "CornerFlats_4S_R", "CornerFlats_4S_L", "CornerFlats_3S_L"],
}


def shot_sheet(name):
    clear()
    mats = make_materials(False)
    box(mats["M_Pavement"], -300, 300, -300, 300, -0.02, 0.0)
    items = SHEETS[name]
    gap = 3.0 if name != "sheet_landmarks" else 6.0
    per_row = 6 if name == "sheet_terraces" else (6 if name == "sheet_shops" else 4)
    row_depth = 18.0 if name != "sheet_landmarks" else 34.0
    x = 0.0
    xs = []
    for i, it in enumerate(items):
        col = i % per_row
        row = i // per_row
        if col == 0:
            x = 0.0
        names = it if isinstance(it, tuple) else (it,)
        lods = load(names[0], mats)
        w = max(lods[0].vertices[k].co.x for k in range(len(lods[0].vertices)))
        mn = min(lods[0].vertices[k].co.x for k in range(len(lods[0].vertices)))
        width = max(w - mn, 4.0)
        px = x + width
        y = -row * row_depth
        for n in names:
            place(n, mats, px, y, 0, 0)
        label(" + ".join(n for n in names), px - width / 2, y + 4.5, 0.05, mats, size=0.55, rot=(0, 0, 0))
        xs.append(px)
        x = px + gap
    rows = (len(items) + per_row - 1) // per_row
    cx = max(xs) / 2
    cy = -(rows - 1) * row_depth / 2
    lights(False, sun_az=200.0)
    span = max(max(xs), rows * row_depth)
    camera((cx, cy, 2.0), pitch=38.0, yaw=200.0, dist=span * 1.25 + 10, fov=35.0)
    setup_render(False)
    render(name)


def shot_lod_compare():
    clear()
    mats = make_materials(False)
    box(mats["M_Pavement"], -100, 100, -100, 100, -0.02, 0.0)
    for k in range(3):
        place("Terrace_2S_W5_Bay", mats, k * 9.0 + 5.0, 0.0, 0, k)
        place("Pub_TheCrown", mats, k * 24.0 + 20.0, -18.0, 0, k)
        label(f"LOD{k}", k * 9.0 + 2.5, 3.5, 0.05, mats, size=1.0, rot=(0, 0, 0))
        label(f"LOD{k}", k * 24.0 + 10.0, -14.0, 0.05, mats, size=1.4, rot=(0, 0, 0))
    lights(False, sun_az=200.0)
    camera((30.0, -8.0, 3.0), pitch=35.0, yaw=200.0, dist=62.0, fov=35.0)
    setup_render(False)
    render("lod_compare")


REF1_ROW_A_WEST = [("CornerFlats_4S_L", 10, None), ("Shop_Classic_W5", 5, "Upper_2F_W5_Brick"),
                   ("Shop_Takeaway_W6", 6, "Upper_1F_W6_Render"), ("Shop_Pentice_W5", 5, "Upper_2F_W5_Parapet"),
                   ("Shop_TwinDoor_W6", 6, "Upper_2F_W6_Brick"), ("Terrace_3S_W5_Plain", 5, None),
                   ("Terrace_3S_W6_Render", 6, None), ("Terrace_3S_W5_Bay", 5, None)]
REF1_ROW_A_EAST = [("Terrace_2S_W5_Bay", 5), ("Terrace_2S_W6_Plain", 6), ("Terrace_2S_W5_Render", 5),
                   ("Terrace_2S_W4_Plain", 4), ("Terrace_2S_W5_Plain", 5), ("Terrace_2S_W5_End_R", 5)]
REF1_ROW_B_WEST = [("CornerShop_Chippy_R", 11), ("Terrace_2S_W5_Plain", 5), ("Terrace_2S_W6_Bay", 6),
                   ("Terrace_2S_W5_Render", 5), ("Terrace_2S_W4_Bay", 4), ("Terrace_2S_W6_Render", 6),
                   ("Terrace_2S_W5_Bay", 5)]
REF1_ROW_B_EAST = [("Terrace_3S_W5_Corner_L", 5), ("Terrace_3S_W6_Plain", 6), ("Terrace_3S_W5_Render", 5),
                   ("Terrace_3S_W4_Bay", 4), ("Terrace_3S_W6_Bay", 6), ("Terrace_3S_W5_Plain", 5),
                   ("Terrace_3S_W4_Render", 4)]
REF1_SIDE = [("Terrace_2S_W5_Plain", 5), ("Terrace_2S_W5_Bay", 5), ("Terrace_2S_W6_Render", 6),
             ("Terrace_2S_W5_Plain", 5), ("Terrace_2S_W4_Bay", 4), ("Terrace_2S_W5_Render", 5)]


def build_ref1(mats, lod, station=True):
    """Denser block for the police_ref_1 comparison: shop parade + corner flats and the police
    station facing the main road (x), terraces behind and down the side road (y)."""
    streets(mats, roads=[(-120, 140, 3, 15, True), (0, 12, -80, 80, False)],
            pavements=[(-120, 0, 0, 3), (12, 140, 0, 3), (-120, 0, 15, 18), (12, 140, 15, 18),
                       (-3, 0, -80, 0), (12, 15, -80, 0), (-3, 0, 18, 80), (12, 15, 18, 80)])
    x = -3.0
    for name, w, upper in REF1_ROW_A_WEST:
        place(name, mats, x, 0.0, 0, lod)
        if upper:
            place(upper, mats, x, 0.0, 0, lod)
        x -= w
    x = 15.0
    if station and "PoliceStation_Main" in LIB_OK:
        place("PoliceStation_Main", mats, 39.0, 0.0, 0, lod)
        x = 39.0
    for name, w in REF1_ROW_A_EAST:
        x += w
        place(name, mats, x, 0.0, 0, lod)
    x = -3.0
    for name, w in REF1_ROW_B_WEST:
        x -= w
        place(name, mats, x, 18.0, 180, lod)
    x = 15.0
    for name, w in REF1_ROW_B_EAST:
        place(name, mats, x, 18.0, 180, lod)
        x += w
    # side road south of the junction: east side faces -X (rot 90), west side faces +X (rot -90)
    y = -14.0
    for name, w in REF1_SIDE:
        place(name, mats, 15.0, y, 90, lod)
        y -= w
    y = -14.0
    for name, w in REF1_SIDE[::-1]:
        y -= w
        place(name, mats, -3.0, y, -90, lod)


LIB_OK = set()


def shot_ref1(name="wp4e_ref1_match", lod=1, dusk=False):
    """WP4e review frame composed like police_ref_1, at the game LOD (LOD1): shop parade,
    corner flats and the WP4c police station facing the camera, terraces around."""
    clear()
    mats = make_materials(dusk)
    ps = os.path.join(os.path.dirname(FBX), "PoliceStation")
    if ps not in EXTRA_FBX:
        EXTRA_FBX.append(ps)
    if os.path.exists(os.path.join(ps, "PoliceStation_Main.fbx")):
        LIB_OK.add("PoliceStation_Main")
    build_ref1(mats, lod)
    lights(dusk, sun_az=200.0 if not dusk else 250.0)
    camera((4.0, -2.0, 3.0), pitch=44.0, yaw=225.0, dist=80.0, fov=35.0)
    setup_render(dusk)
    render(name)


def compose_sheet(left_path, right_path, out_path, height=941, gap=12):
    """Side-by-side review sheet (numpy only: Blender's Python has no PIL)."""
    import numpy as np

    def load_px(p):
        img = bpy.data.images.load(p, check_existing=False)
        w, h = img.size
        a = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
        bpy.data.images.remove(img)
        # nearest-neighbour resample to the sheet height (bottom-up rows, as Blender stores them)
        nw = int(round(w * height / h))
        ys = (np.arange(height) * h / height).astype(int)
        xs = (np.arange(nw) * w / nw).astype(int)
        return a[ys][:, xs]

    L = load_px(left_path)
    R = load_px(right_path)
    W = L.shape[1] + gap + R.shape[1]
    sheet = np.ones((height, W, 4), dtype=np.float32) * np.array([0.08, 0.08, 0.09, 1.0], dtype=np.float32)
    sheet[:, :L.shape[1]] = L
    sheet[:, L.shape[1] + gap:] = R
    out = bpy.data.images.new("sheet", W, height, alpha=False)
    out.pixels[:] = sheet.ravel()
    out.filepath_raw = out_path
    out.file_format = "PNG"
    out.save()
    bpy.data.images.remove(out)
    print("sheet", out_path, flush=True)


def shot_ref1_sheet():
    ref = os.path.join(ROOT, "Docs", "Recovery", "Sources", "December_09_References", "police_ref_1.jpg")
    shot_ref1("wp4e_ref1_match")
    compose_sheet(ref, os.path.join(OUT, "wp4e_ref1_match.png"), os.path.join(OUT, "wp4e_review_vs_ref1.png"))


ALL = {
    "wp4e_ref1_before": lambda: shot_ref1("wp4e_ref1_before"),
    "wp4e_ref1_sheet": shot_ref1_sheet,
    # before/after pair: render wp4e_ref1_before with --fbx <pre-WP4e copy> first
    "wp4e_before_after": lambda: compose_sheet(os.path.join(OUT, "wp4e_ref1_before.png"),
                                               os.path.join(OUT, "wp4e_ref1_match.png"),
                                               os.path.join(OUT, "wp4e_before_after.png")),
    "wp4e_close_shops": lambda: shot_close("wp4e_close_shops", (-16.0, 2.0, 4.0), yaw=210.0, dist=30.0),
    "wp4e_close_terraces": lambda: shot_close("wp4e_close_terraces", (-28.0, 18.0, 3.5), yaw=20.0, dist=26.0),
    "street_game_day": lambda: shot_street(False, lod=1, yaw=225.0, name="street_game_day"),
    "street_game_dusk": lambda: shot_street(True, lod=1, yaw=45.0, name="street_game_dusk"),
    "street_game_day_b": lambda: shot_street(False, lod=1, yaw=45.0, name="street_game_day_b"),
    "street_close": lambda: shot_close("street_close", (-16.0, 2.0, 4.0), yaw=210.0, dist=30.0),
    "pub_close": lambda: shot_close("pub_close", (22.0, 3.0, 3.5), yaw=230.0, dist=30.0, dusk=True),
    "hq_close": lambda: shot_close("hq_close", (22.0, 18.0, 3.0), yaw=30.0, dist=32.0),
    "corner_close": lambda: shot_close("corner_close", (-6.0, 9.0, 4.0), yaw=135.0, dist=36.0, pitch=36.0),
    "terrace_close": lambda: shot_close("terrace_close", (-28.0, 18.0, 3.5), yaw=20.0, dist=26.0),
    "sheet_terraces": lambda: shot_sheet("sheet_terraces"),
    "sheet_shops": lambda: shot_sheet("sheet_shops"),
    "sheet_landmarks": lambda: shot_sheet("sheet_landmarks"),
    "lod_compare": shot_lod_compare,
}

if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    for key, fn in ALL.items():
        if SHOTS and key not in SHOTS:
            continue
        fn()
