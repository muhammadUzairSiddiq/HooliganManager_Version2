"""24 Dec UI kit: detailed 3D UI icons (Docs/Recovery/UI/UI_Style_Guide.md).
One render setup for every icon: soft key light top-left, cool rim back-right, warm bounce, soft shadow on a catcher,
real materials (steel, brass, leather, cloth, glass, paper), 3/4 view from above, 256 px, transparent.
Writes Assets/Resources/Wp15/wp15_icons3d.png (grid atlas) + wp15_icons3d_index.txt (line 1: "cols cell", then names).
Run: blender.exe -b --factory-startup -P Tools/Blender/ui_icons3d.py -- [--only id,id] [--samples 48]
"""
import bpy, bmesh, math, os, sys, tempfile
from mathutils import Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT_DIR = os.path.join(ROOT, "Assets", "Resources", "Wp15")
if "--out" in sys.argv: OUT_DIR = sys.argv[sys.argv.index("--out") + 1]
CELL, COLS = 256, 8
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
ONLY = set(argv[argv.index("--only") + 1].split(",")) if "--only" in argv else None
SAMPLES = int(argv[argv.index("--samples") + 1]) if "--samples" in argv else 48
TMP = os.path.join(tempfile.gettempdir(), "hm_icons3d"); os.makedirs(TMP, exist_ok=True)

# ------------------------------------------------------------------ scene
def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"; sc.cycles.samples = SAMPLES; sc.cycles.use_denoising = True; sc.cycles.device = "CPU"
    sc.render.resolution_x = sc.render.resolution_y = CELL; sc.render.film_transparent = True
    sc.render.image_settings.file_format = "PNG"; sc.render.image_settings.color_mode = "RGBA"
    try: sc.view_settings.view_transform = "Standard"
    except Exception: pass
    w = bpy.data.worlds.new("W"); sc.world = w; w.use_nodes = True
    bg = w.node_tree.nodes["Background"]; bg.inputs[0].default_value = (.32, .36, .42, 1); bg.inputs[1].default_value = .3
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); sc.collection.objects.link(cam); sc.camera = cam
    cam.data.type = "ORTHO"; cam.data.ortho_scale = 2.45
    cam.location = (-2.6, -6.0, 3.4); cam.rotation_euler = (Vector((0, 0, 0)) - Vector(cam.location)).to_track_quat("-Z", "Y").to_euler()
    def light(name, kind, loc, power, color, size=2.0):
        l = bpy.data.objects.new(name, bpy.data.lights.new(name, kind)); sc.collection.objects.link(l)
        l.location = loc; l.data.energy = power; l.data.color = color
        if kind == "AREA": l.data.size = size
        l.rotation_euler = (Vector((0, 0, 0)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    light("Key", "AREA", (-3.5, -3.5, 5.5), 380, (1, .95, .88), 3.5)
    light("Rim", "AREA", (3.5, 3.5, 3.0), 320, (.7, .82, 1), 2.0)
    light("Bounce", "AREA", (0, -3, -2.5), 40, (1, .85, .65), 4)
    bpy.ops.mesh.primitive_plane_add(size=20, location=(0, 0, -1.0))
    p = bpy.context.object; p.name = "Catcher"; p.is_shadow_catcher = True
    return sc

# ------------------------------------------------------------------ materials
MATS = {}
def mat(name, color, metal=0.0, rough=.45, emit=None, glass=False, stripes=None, noise=True):
    key = name
    if key in MATS: return MATS[key]
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; b = nt.nodes["Principled BSDF"]
    b.inputs["Metallic"].default_value = metal; b.inputs["Roughness"].default_value = rough
    if stripes:   # cloth / barrier bands: wave texture between two colours
        wave = nt.nodes.new("ShaderNodeTexWave"); wave.inputs["Scale"].default_value = stripes[2]
        wave.wave_profile = "SAW" if False else "SIN"
        ramp = nt.nodes.new("ShaderNodeValToRGB"); ramp.color_ramp.interpolation = "CONSTANT"
        ramp.color_ramp.elements[0].color = (*stripes[0], 1); ramp.color_ramp.elements[1].position = .5; ramp.color_ramp.elements[1].color = (*stripes[1], 1)
        tc = nt.nodes.new("ShaderNodeTexCoord"); nt.links.new(tc.outputs["Object"], wave.inputs["Vector"])
        nt.links.new(wave.outputs["Fac"], ramp.inputs["Fac"]); nt.links.new(ramp.outputs["Color"], b.inputs["Base Color"])
    else:
        b.inputs["Base Color"].default_value = (*color, 1)
    if noise and not glass:   # painted finish: slight roughness break-up
        n = nt.nodes.new("ShaderNodeTexNoise"); n.inputs["Scale"].default_value = 18
        mr = nt.nodes.new("ShaderNodeMapRange"); mr.inputs["To Min"].default_value = rough * .75; mr.inputs["To Max"].default_value = min(1, rough * 1.25)
        nt.links.new(n.outputs["Fac"], mr.inputs["Value"]); nt.links.new(mr.outputs["Result"], b.inputs["Roughness"])
    if glass:
        b.inputs["Transmission Weight"].default_value = .85; b.inputs["IOR"].default_value = 1.7; b.inputs["Roughness"].default_value = .05
        b.inputs["Base Color"].default_value = (*color, 1)
    if emit:
        b.inputs["Emission Color"].default_value = (*emit[0], 1); b.inputs["Emission Strength"].default_value = emit[1]
    MATS[key] = m; return m

def M():
    return dict(
        steel=mat("steel", (.62, .66, .72), 1, .32), dsteel=mat("dsteel", (.22, .25, .3), 1, .4),
        brass=mat("brass", (.95, .68, .22), 1, .28), gold=mat("gold", (1.0, .76, .2), 1, .2),
        silver=mat("silver", (.85, .88, .92), 1, .22), leather=mat("leather", (.32, .18, .1), 0, .6),
        wood=mat("wood", (.55, .34, .16), 0, .7), paper=mat("paper", (.92, .88, .76), 0, .8),
        green=mat("green", (.12, .62, .28), 0, .4), dgreen=mat("dgreen", (.04, .3, .14), 0, .5),
        red=mat("red", (.85, .1, .12), 0, .35), blue=mat("blue", (.12, .36, .9), 0, .35), navy=mat("navy", (.05, .1, .28), 0, .45),
        white=mat("white", (.78, .8, .83), 0, .4), black=mat("black", (.05, .05, .06), 0, .45),
        skin=mat("skin", (.85, .6, .45), 0, .55), orange=mat("orange", (.95, .3, .03), 0, .4, emit=((1, .3, .02), .8)),
        yellow=mat("yellow", (1, .85, .15), 0, .35, emit=((1, .8, .1), 1.2)), flame=mat("flame", (1, .7, .15), 0, .4, emit=((1, .65, .1), 1.6)),
        screen=mat("screen", (.1, .35, .7), 0, .2, emit=((.15, .45, .9), .9)), blueLight=mat("blueLight", (.2, .4, 1), 0, .2, emit=((.2, .45, 1), 3)),
        redLight=mat("redLight", (1, .1, .1), 0, .2, emit=((1, .1, .1), 3)),
        gem=mat("gem", (.2, .85, 1), 0, .05, glass=True), cloth=mat("cloth", (.6, .45, .25), 0, .85),
        scarf=mat("scarf", None, 0, .8, stripes=((.03, .38, .14), (1, .72, .1), 1.6)),
        policeBar=mat("policeBar", None, 0, .45, stripes=((.1, .3, .9), (.95, .95, .95), 1.8)),
        redBar=mat("redBar", None, 0, .45, stripes=((.85, .1, .1), (.95, .95, .95), 1.8)),
        yellowBar=mat("yellowBar", None, 0, .45, stripes=((1, .8, .1), (.06, .06, .06), 1.8)),
        cash=mat("cash", (.42, .7, .38), 0, .7), felt=mat("felt", (.08, .08, .1), 0, .9),
    )

# ------------------------------------------------------------------ primitives
def _fin(o, m, bevel=0.0, smooth=True, sub=0):
    if m is not None: o.data.materials.append(m)
    if bevel > 0:
        b = o.modifiers.new("b", "BEVEL"); b.width = bevel; b.segments = 3; b.limit_method = "ANGLE"
    if sub: s = o.modifiers.new("s", "SUBSURF"); s.levels = s.render_levels = sub
    if smooth:
        try: bpy.ops.object.shade_auto_smooth()
        except Exception:
            try: bpy.ops.object.shade_smooth()
            except Exception: pass
    return o

def box(s, loc=(0, 0, 0), rot=(0, 0, 0), m=None, bevel=.04):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc, rotation=[math.radians(a) for a in rot]); o = bpy.context.object
    o.scale = s; bpy.ops.object.transform_apply(scale=True); return _fin(o, m, bevel)

def cyl(r, d, loc=(0, 0, 0), rot=(0, 0, 0), m=None, v=48, bevel=.03):
    bpy.ops.mesh.primitive_cylinder_add(radius=r, depth=d, vertices=v, location=loc, rotation=[math.radians(a) for a in rot]); return _fin(bpy.context.object, m, bevel)

def cone(r1, r2, d, loc=(0, 0, 0), rot=(0, 0, 0), m=None, v=48, bevel=.02):
    bpy.ops.mesh.primitive_cone_add(radius1=r1, radius2=r2, depth=d, vertices=v, location=loc, rotation=[math.radians(a) for a in rot]); return _fin(bpy.context.object, m, bevel)

def sph(r, loc=(0, 0, 0), scale=(1, 1, 1), m=None):
    bpy.ops.mesh.primitive_uv_sphere_add(radius=r, location=loc, segments=48, ring_count=24); o = bpy.context.object
    o.scale = scale; bpy.ops.object.transform_apply(scale=True); return _fin(o, m)

def tor(R, r, loc=(0, 0, 0), rot=(0, 0, 0), m=None, scale=(1, 1, 1)):
    bpy.ops.mesh.primitive_torus_add(major_radius=R, minor_radius=r, location=loc, rotation=[math.radians(a) for a in rot], major_segments=64, minor_segments=20)
    o = bpy.context.object; o.scale = scale; bpy.ops.object.transform_apply(scale=True); return _fin(o, m)

def prism(pts, depth, loc=(0, 0, 0), rot=(0, 0, 0), m=None, bevel=.03):
    """Extruded 2D outline (x, z) facing the camera (y = depth)."""
    me = bpy.data.meshes.new("p"); bm = bmesh.new()
    vs = [bm.verts.new((x, 0, z)) for x, z in pts]; f = bm.faces.new(vs)
    r = bmesh.ops.extrude_face_region(bm, geom=[f]); bmesh.ops.translate(bm, vec=(0, depth, 0), verts=[e for e in r["geom"] if isinstance(e, bmesh.types.BMVert)])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new("p", me); bpy.context.collection.objects.link(o)
    o.location = Vector(loc) - Vector((0, depth / 2, 0)); o.rotation_euler = [math.radians(a) for a in rot]
    bpy.context.view_layer.objects.active = o; o.select_set(True)
    return _fin(o, m, bevel, smooth=False)

def star(R, r, n=5):
    return [((R if i % 2 == 0 else r) * math.sin(math.pi * i / n), (R if i % 2 == 0 else r) * math.cos(math.pi * i / n)) for i in range(2 * n)]

def fist(m, at, k):
    x, y, z = at
    box((.9 * k, .7 * k, .8 * k), (x, y, z - .1 * k), m=m["skin"], bevel=.18 * k)
    for i in range(4): cyl(.12 * k, .5 * k, (x - .33 * k + i * .22 * k, y - .36 * k, z + .08 * k), (0, 0, 0), m["skin"], 24, .06 * k)   # knuckle bars facing the camera
    for i in range(4): sph(.12 * k, (x - .33 * k + i * .22 * k, y - .36 * k, z + .33 * k), m=m["skin"])
    cyl(.13 * k, .7 * k, (x - .05 * k, y - .46 * k, z - .3 * k), (0, 90, 0), m["skin"], 24, .05 * k)   # thumb across

def medallion(m, face):
    """Round metal-rimmed button medallion facing the camera; symbols sit at y = -.2."""
    cyl(.95, .3, rot=(90, 0, 0), m=m["brass"]); cyl(.8, .34, rot=(90, 0, 0), m=face)

# ------------------------------------------------------------------ icons
def build(id, m):
    up = (90, 0, 0)   # faces the camera
    if id == "crew":
        for s in (-1, 1):
            box((1.25, .16, .42), (s * .55, .05 * s, -.45 + .0), (0, -22 * s, 0), m["scarf"], .06)
        fist(m, (0, -.15, .35), .8)
    elif id == "flag":
        cyl(.05, 2.1, (-.7, 0, 0), m=m["brass"]); sph(.09, (-.7, 0, 1.08), m=m["gold"])
        box((1.3, .05, .8), (0, 0, .55), (0, 0, 0), m["scarf"], .02)
    elif id in ("cart", "shop"):
        box((1.1, .9, .7), (.35, .2, -.55), (0, 0, 15), m["wood"], .05)
        for z in (-.4, -.7): box((1.12, .92, .06), (.35, .2, z), (0, 0, 15), m["dsteel"], .01)
        sph(.62, (-.35, -.1, -.05), (1, .9, 1.05), m["cloth"]); cone(.22, .32, .3, (-.35, -.1, .62), m=m["cloth"]); tor(.25, .05, (-.35, -.1, .5), m=m["gold"])
        prism([(-.12, -.2), (.12, -.2), (.12, .2), (-.12, .2)], .05, (-.35, -.68, 0), m=m["gold"])
    elif id == "trophy":
        cone(.28, .78, .95, (0, 0, .35), m=m["gold"]); cyl(.7, .04, (0, 0, .8), m=mat("goldIn", (.45, .3, .05), 1, .35)); cyl(.12, .45, (0, 0, -.35), m=m["gold"])
        for s in (-1, 1): tor(.3, .06, (s * .78, 0, .45), (90, 0, 0), m["gold"])
        box((.9, .7, .35), (0, 0, -.75), m=m["wood"], bevel=.05); box((.5, .02, .16), (0, -.36, -.75), m=m["brass"], bevel=.01)
    elif id == "gear":
        cyl(.68, .3, rot=up, m=m["steel"]); cyl(.24, .36, rot=up, m=m["dsteel"])
        for k in range(10):
            a = 2 * math.pi * k / 10; box((.26, .3, .3), (math.cos(a) * .78, 0, math.sin(a) * .78), (0, -math.degrees(a), 0), m["steel"], .04)
    elif id == "play":
        medallion(m, m["green"]); prism([(-.25, -.38), (.42, 0), (-.25, .38)], .1, (.05, -.22, 0), m=m["white"])
    elif id == "back":
        medallion(m, m["blue"]); prism([(.4, -.12), (-.05, -.12), (-.05, -.35), (-.45, 0), (-.05, .35), (-.05, .12), (.4, .12)], .1, (0, -.22, 0), m=m["white"])
    elif id == "close":
        medallion(m, m["red"])
        for a in (45, -45): box((.85, .1, .2), (0, -.22, 0), (0, a, 0), m["white"])
    elif id == "check":
        medallion(m, m["green"]); box((.36, .1, .16), (-.22, -.22, -.02), (0, 45, 0), m["white"]); box((.7, .1, .16), (.12, -.22, .08), (0, -50, 0), m["white"])
    elif id == "plus":
        medallion(m, m["green"]); box((.75, .1, .2), (0, -.22, 0), m=m["white"]); box((.2, .1, .75), (0, -.22, 0), m=m["white"])
    elif id == "menu":
        medallion(m, m["dsteel"])
        for z in (-.25, 0, .25): box((.75, .1, .13), (0, -.22, z), m=m["white"])
    elif id == "user":
        prism([(-.75, .8), (.75, .8), (.75, .1), (0, -.9), (-.75, .1)], .25, m=m["gold"])
        prism([(-.6, .66), (.6, .66), (.6, .1), (0, -.7), (-.6, .1)], .1, (0, -.15, 0), m=m["dgreen"])
        prism(star(.32, .14), .06, (0, -.22, .1), m=m["gold"])
    elif id == "rep":
        prism(star(.95, .42), .3, m=m["gold"], bevel=.06)
    elif id == "heat":
        sph(.6, (0, 0, -.25), (1, .8, 1), m["orange"]); cone(.55, .0, 1.1, (0, 0, .5), m=m["orange"])
        sph(.35, (0, -.25, -.3), (1, .8, 1), m["flame"]); cone(.3, 0, .6, (0, -.25, .1), m=m["flame"])
    elif id == "bell":
        cone(.85, .38, 1.1, (0, 0, -.05), m=m["brass"]); sph(.38, (0, 0, .5), (1, 1, .6), m["brass"]); tor(.15, .05, (0, 0, .82), (90, 0, 0), m["brass"])
        tor(.85, .06, (0, 0, -.6), m=m["gold"]); sph(.15, (0, 0, -.72), m=m["dsteel"])
    elif id == "clock":
        cyl(.85, .25, rot=up, m=m["brass"]); cyl(.72, .28, rot=up, m=m["white"]); cyl(.12, .25, (0, 0, .95), m=m["brass"]); tor(.14, .04, (0, 0, 1.12), up, m["brass"])
        box((.05, .05, .45), (0, -.17, .18), m=m["black"], bevel=.01); box((.35, .05, .05), (.16, -.17, 0), m=m["black"], bevel=.01)
        for k in range(12): a = 2 * math.pi * k / 12; box((.04, .04, .1), (math.sin(a) * .6, -.16, math.cos(a) * .6), (0, math.degrees(a), 0), m["black"], 0)
    elif id == "globe":
        sph(.75, (0, 0, .15), m=m["blue"]); tor(.84, .04, (0, 0, .15), (90, 0, 25), m["brass"])
        cyl(.06, .3, (0, 0, -.72), m=m["brass"]); cyl(.45, .12, (0, 0, -.9), m=m["wood"])
        for k in range(3): sph(.25, (math.cos(k * 2.1) * .5, -.45, .15 + math.sin(k * 2.1) * .4), (1, .5, .8), m["green"])
    elif id == "link":
        tor(.45, .12, (-.35, 0, .2), (90, 0, 40), m["steel"]); tor(.45, .12, (.35, 0, -.2), (0, 0, 40), m["steel"])
    elif id == "medkit":
        box((1.6, .9, 1.1), (0, 0, -.15), m=m["white"], bevel=.12); box((.55, .1, .18), (0, -.47, -.15), m=m["red"]); box((.18, .1, .55), (0, -.47, -.15), m=m["red"])
        tor(.3, .07, (0, 0, .45), up, m["dsteel"], (1, 1, .6))
    elif id == "sound":
        box((.4, .5, .6), (-.5, 0, 0), m=m["dsteel"], bevel=.05); cone(.25, .65, .6, (-.05, 0, 0), (0, 90, 0), m["dsteel"])
        for R in (.45, .75): tor(R, .05, (.25, 0, 0), up, m["white"], (1, 1, 1))
    elif id == "vibrate":
        box((.75, .14, 1.4), m=m["black"], bevel=.1); box((.6, .02, 1.15), (0, -.08, 0), m=m["screen"], bevel=.02)
        for s in (-1, 1):
            for k in (0, 1): box((.05, .05, .5 - k * .15), (s * (.55 + k * .15), 0, 0), m=m["white"], bevel=.02)
    elif id == "speed":
        prism([(.2, 1), (-.55, -.05), (-.05, -.05), (-.25, -1), (.55, .15), (.05, .15)], .25, m=m["yellow"], bevel=.04)
    elif id == "token":
        cyl(.85, .22, rot=up, m=m["brass"]); cyl(.68, .26, rot=up, m=m["gold"]); prism(star(.45, .2), .06, (0, -.15, 0), m=m["brass"])
    elif id == "ad":
        box((1.5, .2, 1.0), (0, 0, -.2), m=m["black"], bevel=.04); box((1.5, .2, .28), (-.08, 0, .52), (0, -12, 0), m["redBar"], .03)
        prism([(-.2, -.25), (.3, 0), (-.2, .25)], .05, (0, -.12, -.2), m=m["white"])
    elif id == "move":
        prism([(-.8, -.25), (.2, -.25), (.2, -.6), (.85, 0), (.2, .6), (.2, .25), (-.8, .25)], .3, m=m["green"], bevel=.06)
    elif id == "attack":
        fist(m, (0, 0, .1), 1.0); box((.95, .75, .35), (0, 0, -.62), m=m["red"], bevel=.06)
    elif id == "guard":
        cyl(.9, .18, rot=up, m=m["wood"]); tor(.9, .06, rot=up, m=m["steel"]); sph(.28, (0, -.12, 0), (1, .6, 1), m["steel"])
        for a in range(0, 360, 60): sph(.06, (math.cos(math.radians(a)) * .7, -.1, math.sin(math.radians(a)) * .7), m=m["steel"])
    elif id == "patrol":
        sph(.55, (0, 0, .3), m=m["blue"]); cone(.48, 0, .9, (0, 0, -.35), (180, 0, 0), m["blue"]); sph(.22, (0, -.42, .35), m=m["white"])
        cyl(.6, .06, (0, 0, -.88), m=m["dsteel"])
    elif id == "retreat":
        cyl(.05, 2.1, (-.6, 0, 0), m=m["wood"]); box((1.1, .04, .7), (0, 0, .6), (0, 0, 0), m["white"], .02)
    elif id == "regroup":
        cone(.15, .55, 1.5, (0, 0, 0), (0, 70, 0), m["brass"]); tor(.55, .04, (.7, 0, .25), (0, 70, 0), m["gold"]); tor(.28, .05, (-.1, 0, -.35), up, m["brass"])
    elif id == "special":
        cyl(.14, 1.4, (0, 0, -.15), (0, 25, 0), m["red"]); sph(.35, (.3, 0, .62), m=m["flame"])
        for k in range(5): sph(.1, (.3 + math.cos(k) * .45, -.1, .7 + math.sin(k) * .4), m=m["orange"])
    elif id == "stop":
        cyl(.9, .2, rot=(90, 22.5, 0), m=m["white"], v=8); cyl(.8, .24, rot=(90, 22.5, 0), m=m["red"], v=8)
        box((.95, .1, .22), (0, -.15, 0), m=m["white"])
    elif id in ("arrest", "cell"):
        tor(.42, .09, (-.45, 0, -.1), up, m["steel"]); tor(.42, .09, (.45, 0, -.1), (90, 0, 25), m["steel"])
        for k in range(3): tor(.08, .03, (-.1 + k * .1, 0, .35 + (k % 2) * .03), (0, 90 * (k % 2), 0), m["steel"])
        if id == "cell":
            for x in (-.8, -.4, 0, .4, .8): cyl(.05, 1.9, (x, .3, 0), m=m["dsteel"])
    elif id == "intervene":
        cyl(.11, 1.9, (0, 0, 0), (0, 40, 0), m["black"]); cyl(.13, .5, (-.48, 0, -.4), (0, 40, 0), m["leather"]); cyl(.04, .7, (.05, 0, -.4), (0, -50, 0), m["black"])
    elif id in ("separate", "contain", "block"):
        bar = {"separate": m["policeBar"], "contain": m["yellowBar"], "block": m["redBar"]}[id]
        box((1.9, .12, .32), (0, 0, .25), m=bar, bevel=.03)
        for s in (-1, 1): box((.08, .5, 1.2), (s * .75, 0, -.25), (12 * s, 0, 0), m["dsteel"], .02)
        if id == "contain": box((1.9, .12, .32), (0, 0, -.25), m=bar, bevel=.03)
    elif id == "disperse":
        cone(.65, .2, 1.2, (.2, 0, .1), (0, 90, 0), m["white"]); tor(.62, .05, (.8, 0, .1), (0, 90, 0), m["red"])
        box((.2, .2, .55), (-.2, 0, -.4), m=m["black"], bevel=.05); cyl(.2, .2, (-.5, 0, .1), (0, 90, 0), m["dsteel"])
    elif id in ("support", "backup"):
        box((.7, .4, 1.3), (0, 0, -.2), m=m["black"], bevel=.08); box((.5, .02, .4), (0, -.21, .15), m=m["screen"], bevel=.02)
        for k in range(4): box((.4, .02, .04), (0, -.21, -.25 - k * .1), m=m["dsteel"], bevel=0)
        cyl(.05, .8, (.22, 0, .8), m=m["dsteel"]); sph(.09, (.22, 0, 1.2), m=m["blueLight"] if id == "backup" else m["redLight"])
    elif id == "escort":
        sph(.75, (0, 0, -.05), (1, 1.1, 1.15), m["navy"]); tor(.82, .08, (0, 0, -.5), m=m["navy"], scale=(1, 1.15, 1))
        prism(star(.28, .2, 8), .06, (0, -.83, .15), m=m["silver"]); sph(.1, (0, 0, .85), m=m["silver"])
    elif id == "van":
        box((1.9, .95, .85), (-.05, 0, .05), m=m["white"], bevel=.1); box((1.92, .97, .22), (-.05, 0, -.15), m=m["policeBar"], bevel=.02)
        box((.5, .96, .35), (-.65, 0, .3), m=m["screen"], bevel=.05)
        for x in (-.6, .6):
            for y in (-.48, .48): cyl(.22, .14, (x, y, -.4), up, m["black"])
        box((.25, .2, .1), (-.15, 0, .53), m=m["blueLight"]); box((.25, .2, .1), (.12, 0, .53), m=m["redLight"])
    elif id == "scout":   # binoculars
        for s in (-1, 1):
            cyl(.32, 1.0, (s * .38, 0, 0), (90, 0, 0), m["black"]); cyl(.36, .25, (s * .38, -.45, 0), (90, 0, 0), m["leather"])
            cyl(.26, .04, (s * .38, -.58, 0), (90, 0, 0), m["gem"]); cyl(.22, .3, (s * .38, .55, 0), (90, 0, 0), m["dsteel"])
        box((.3, .5, .18), (0, 0, .05), m=m["dsteel"], bevel=.04); cyl(.08, .35, (0, -.1, .2), (0, 90, 0), m["brass"])
    elif id == "split":   # two arrows parting from one stem
        box((.28, .2, .7), (0, 0, -.5), m=m["green"], bevel=.05)
        for s in (-1, 1):
            box((.26, .2, .75), (s * .3, 0, .05), (0, s * 35, 0), m["green"], .05)
            cone(.24, 0, .42, (s * .63, 0, .55), (0, s * 35, 0), m["green"], 32, .02)
    elif id == "settle":   # handshake over a cash bundle
        for k in range(3): box((1.4, .7, .08), (0, .1, -.55 + k * .09), (0, 0, k * 4 - 4), m["cash"], .01)
        box((.28, .72, .3), (0, .1, -.46), m=m["gold"], bevel=.01)
        box((.9, .32, .3), (-.35, -.1, .15), (0, 15, 0), m["skin"], .12); box((.9, .32, .3), (.35, -.2, .2), (0, -15, 0), mat("skin2", (.62, .42, .3), 0, .55), .12)
        box((.35, .36, .38), (-.85, -.1, .02), m=m["navy"], bevel=.06); box((.35, .36, .38), (.85, -.2, .1), m=m["dgreen"], bevel=.06)
    elif id == "run":   # running shoe
        box((1.5, .55, .22), (0, 0, -.45), m=m["white"], bevel=.09); box((1.1, .52, .5), (-.12, 0, -.12), m=m["red"], bevel=.18)
        cyl(.25, .5, (.48, 0, -.2), (90, 0, 0), m["red"], 32, .08); box((.35, .5, .55), (-.6, 0, .05), m=m["red"], bevel=.12)
        for k in range(3): box((.05, .56, .04), (-.1 + k * .18, 0, .15 - k * .06), (0, 30, 0), m["white"], .01)
        for k in range(3): box((.5 - k * .1, .04, .05), (-1.05, -.2, -.3 + k * .18), m=m["white"], bevel=.01)
    elif id == "leader":   # captain armband
        cyl(.62, .6, (0, 0, 0), m=m["scarf"], bevel=.05); cyl(.54, .64, (0, 0, 0), m=m["black"], bevel=0)
        prism([(-.22, .3), (.22, .3), (.22, .18), (-.08, .18), (-.08, -.18), (.22, -.18), (.22, -.3), (-.22, -.3)], .06, (0, -.62, 0), m=m["gold"], bevel=.015)
    elif id == "crest":   # 24 Dec: crew crest (gold-rimmed green shield, firm scarf across, gold star)
        prism([(-.8, .85), (.8, .85), (.8, .05), (0, -.95), (-.8, .05)], .28, m=m["gold"], bevel=.04)
        prism([(-.66, .72), (.66, .72), (.66, .08), (0, -.76), (-.66, .08)], .1, (0, -.16, 0), m=m["dgreen"])
        box((1.75, .12, .32), (0, -.27, -.05), (0, -28, 0), m["scarf"], .05)
        prism(star(.3, .13), .06, (0, -.3, .42), m=m["gold"])
    elif id == "coach":   # 24 Dec: supporters' away-day coach (window band with pillars, club stripe, wheel arches, door, lights)
        glass = mat("coachGlass", (.05, .08, .14), 0, .08); body = mat("coachBody", (.86, .88, .9), 0, .25)
        box((2.4, .95, .92), (0, 0, .06), m=body, bevel=.16); box((2.25, .86, .12), (-.02, 0, .55), m=body, bevel=.06)
        box((2.02, .965, .34), (-.1, 0, .3), m=glass, bevel=.05)
        for k in range(6): box((.06, .975, .34), (-1.0 + k * .38, 0, .3), m=body, bevel=.01)
        box((2.42, .975, .12), (0, 0, .0), m=m["dgreen"], bevel=.02); box((2.42, .975, .045), (0, 0, -.1), m=m["gold"], bevel=.01)
        box((.07, .87, .46), (1.19, 0, .26), m=glass, bevel=.03); box((.04, .5, .12), (1.21, 0, -.24), m=m["dsteel"], bevel=.01)
        for s in (-1, 1): sph(.075, (1.19, s * .32, -.22), m=m["yellow"])
        box((.3, .03, .6), (.82, -.48, -.02), m=glass, bevel=.02); box((.05, .14, .22), (1.25, -.52, .2), m=m["black"], bevel=.01)
        for x in (-.78, .78):
            cyl(.28, .99, (x, 0, -.36), up, m["black"], 48, .02)
            for y in (-.47, .47): cyl(.21, .16, (x, y, -.38), up, m["black"], 48, .04); cyl(.1, .18, (x, y, -.38), up, m["silver"], 32, .02)
    elif id == "helmet":   # 24 Dec: UK custodian helmet (tall glossy dome, rose boss, big star badge with crown, chin strap)
        gloss = mat("helmetGloss", (.06, .12, .38), .15, .14)
        sph(.6, (0, 0, -.05), (1, .95, 1.42), gloss); cyl(.6, .32, (0, 0, -.72), m=gloss, bevel=.05)
        tor(.66, .075, (0, 0, -.88), (0, 0, 0), mat("brimGloss", (.02, .02, .03), .1, .12))
        cyl(.13, .14, (0, 0, .82), m=m["silver"], bevel=.03); sph(.1, (0, 0, .92), m=m["silver"])
        box((.05, .04, 1.1), (0, -.0, .25), (0, 0, 0), gloss, .02)
        def front(r, z): return (-.397 * r, -.918 * r, z)   # on the side of the dome that faces the camera (camera yaw ~23 deg left)
        yaw = -23.4
        prism(star(.46, .3, 8), .08, front(.6, -.12), (0, 0, yaw), m["silver"], bevel=.02)
        prism(star(.3, .2, 8), .05, front(.66, -.12), (0, 0, yaw), mat("badgeIn", (.92, .94, .97), 1, .12), bevel=.01)
        cyl(.13, .06, front(.7, -.12), (90, 0, yaw), m["blue"], 32, .01)
        box((.2, .05, .12), front(.6, .42), (0, 0, yaw), m["gold"], .03); sph(.05, front(.62, .52), m=m["gold"])
        tor(.56, .028, (0, -.04, -.97), (28, 0, 0), m["dsteel"])
        for s in (-1, 1): sph(.07, (s * .6, -.08, -.74), m=m["silver"])
    elif id == "radio":   # 24 Dec: police radio handset
        box((.8, .45, 1.3), (0, 0, -.15), m=m["black"], bevel=.1); box((.82, .47, .12), (0, 0, -.7), m=m["policeBar"], bevel=.02)
        box((.56, .05, .34), (0, -.23, .17), m=m["screen"], bevel=.03)
        for r in range(2):
            for c in range(3): box((.13, .05, .1), (-.18 + c * .18, -.23, -.17 - r * .16), m=m["dsteel"], bevel=.02)
        cyl(.07, .75, (.24, 0, .85), m=m["black"]); sph(.1, (.24, 0, 1.22), m=m["black"])
        cyl(.1, .16, (-.2, 0, .58), m=m["dsteel"]); sph(.06, (-.02, -.2, .46), m=m["blueLight"])
    elif id == "flag_broken":   # 24 Dec: defeat (snapped pole, torn red flag)
        cyl(.05, 1.1, (-.55, 0, -.5), (0, -6, 0), m["brass"]); cyl(.05, .9, (.05, 0, .1), (0, 64, 0), m["brass"]); sph(.09, (.45, 0, .3), m=m["gold"])
        box((.9, .05, .55), (.0, -.02, -.25), (0, 20, 0), m["red"], .02); box((.35, .05, .3), (.42, -.02, -.5), (0, 35, 0), m["red"], .02)
    elif id == "monitor":   # 24 Dec: settings Graphics tab (screen on a stand, sliders on the screen)
        box((1.75, .16, 1.1), (0, 0, .25), m=m["black"], bevel=.08); box((1.55, .05, .9), (0, -.08, .25), m=m["screen"], bevel=.02)
        for k, x in enumerate((-.25, .2, -.05)):
            box((1.1, .03, .05), (0, -.12, .5 - k * .25), m=m["white"], bevel=0); cyl(.08, .06, (x, -.14, .5 - k * .25), (90, 0, 0), m["gold"], 24, .01)
        cyl(.1, .45, (0, .02, -.5), m=m["dsteel"]); box((.95, .55, .09), (0, .02, -.75), m=m["dsteel"], bevel=.04)
    elif id == "shield":   # 24 Dec: settings Privacy tab (blue shield, gold padlock)
        sh = [(-.8, .8), (.8, .8), (.8, .1), (.45, -.5), (0, -.9), (-.45, -.5), (-.8, .1)]
        prism(sh, .22, (0, .05, 0), m=m["silver"], bevel=.05)
        prism([(x * .82, z * .82 + .01) for x, z in sh], .1, (0, -.12, 0), m=m["blue"], bevel=.03)
        tor(.2, .055, (0, -.2, .23), (90, 0, 0), m["silver"]); box((.56, .14, .42), (0, -.22, -.08), m=m["gold"], bevel=.05)
        cyl(.06, .06, (0, -.3, -.02), (90, 0, 0), m["black"], 24, .01); box((.05, .06, .14), (0, -.3, -.13), m=m["black"], bevel=0)
    elif id == "info":   # 24 Dec: settings About tab (blue medallion with a white "i")
        medallion(m, m["blue"]); sph(.13, (0, -.22, .4), m=m["white"]); box((.2, .1, .62), (0, -.22, -.15), m=m["white"], bevel=.04)
    elif id == "cur_cash":
        for k in range(5): box((1.5, .8, .08), (0, 0, -.45 + k * .1), (0, 0, k * 3 - 6), m["cash"], .01)
        box((.3, .82, .54), (0, 0, -.25), m=m["gold"], bevel=.01); box((1.5, .8, .08), (.1, -.1, .2), (0, 0, 8), m["cash"], .01)
    elif id == "cur_gems":
        cyl(.85, .3, (0, 0, .25), m=m["gem"], v=8, bevel=0); cone(.85, 0, .95, (0, 0, -.38), (180, 0, 0), m["gem"], 8, 0); cone(.85, .5, .25, (0, 0, .52), m=m["gem"], v=8, bevel=0)
    elif id == "cur_supplies":
        box((1.4, 1.1, 1.1), m=m["wood"], bevel=.06)
        for z in (-.35, .35): box((1.44, 1.14, .14), (0, 0, z), m=m["leather"], bevel=.02)
        box((.14, 1.12, 1.12), (0, 0, 0), (0, 45, 0), m["wood"], .02)
    elif id == "cur_intel":
        box((1.5, .08, 1.15), (0, .1, 0), (0, 0, 0), m["leather"], .03); box((1.35, .04, 1.0), (.05, -.02, .03), (0, 4, 0), m["paper"], .01)
        for k in range(3): box((.5 - k * .1, .02, .05), (-.25, -.06, .3 - k * .15), m=m["dsteel"], bevel=0)
        sph(.12, (.35, -.06, -.1), (1, .3, 1), m["red"])
    else:
        return False
    return True

ICONS = ["crew", "flag", "cart", "trophy", "gear", "play", "back", "close", "check", "plus", "menu", "user", "rep", "heat", "bell", "clock",
         "globe", "link", "medkit", "sound", "vibrate", "speed", "token", "ad", "move", "attack", "guard", "patrol", "retreat", "regroup",
         "special", "stop", "arrest", "cell", "intervene", "separate", "contain", "block", "disperse", "support", "backup", "escort", "van", "lock",
         "cur_cash", "cur_gems", "cur_supplies", "cur_intel", "scout", "split", "settle", "run", "leader",
         "crest", "coach", "helmet", "radio", "flag_broken", "monitor", "shield", "info"]   # 24 Dec: emblems replace every UI portrait

def build_lock(m):
    tor(.45, .11, (0, 0, .35), (90, 0, 0), m["steel"]); box((1.3, .55, 1.0), (0, 0, -.35), m=m["brass"], bevel=.1)
    cyl(.12, .1, (0, -.28, -.25), (90, 0, 0), m["black"]); box((.1, .1, .3), (0, -.28, -.45), m=m["black"], bevel=0)

def fit():
    objs = [o for o in bpy.context.scene.objects if o.type == "MESH" and o.name != "Catcher"]
    bpy.context.view_layer.update()
    lo = Vector((1e9,) * 3); hi = Vector((-1e9,) * 3)
    for o in objs:
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c); lo = Vector(map(min, lo, w)); hi = Vector(map(max, hi, w))
    size = max(hi - lo); k = 1.75 / max(size, 1e-3); center = (lo + hi) / 2
    for o in objs:
        o.location = (o.location - center) * k; o.scale = o.scale * k
    bpy.data.objects["Catcher"].location.z = -(hi.z - lo.z) / 2 * k - .02

def render(id):
    reset(); MATS.clear(); m = M()
    if id == "lock": build_lock(m)
    elif not build(id, m): print("no builder", id); return None
    fit()
    path = os.path.join(TMP, id + ".png"); bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True); return path

def main():
    names = [i for i in ICONS if not ONLY or i in ONLY]
    done = {}
    for id in names:
        p = render(id)
        if p: done[id] = p; print("[icons3d] rendered", id, flush=True)
    # pack the atlas (existing cells are kept when --only re-renders a few)
    rows = (len(ICONS) + COLS - 1) // COLS; W, H = COLS * CELL, rows * CELL
    out = os.path.join(OUT_DIR, "wp15_icons3d.png")
    atlas = [0.0] * (W * H * 4)
    if ONLY and os.path.exists(out):
        old = bpy.data.images.load(out)
        if tuple(old.size) == (W, H): atlas = list(old.pixels)
        elif old.size[0] == W:   # the atlas grew a row: copy every old cell to its (same index) new place
            OH = old.size[1]; op = list(old.pixels); orows = OH // CELL
            for i in range(min(len(ICONS), orows * COLS)):
                ox, oy = (i % COLS) * CELL, OH - ((i // COLS) + 1) * CELL; nx, ny = (i % COLS) * CELL, H - ((i // COLS) + 1) * CELL
                for y in range(CELL):
                    a = ((ny + y) * W + nx) * 4; b = ((oy + y) * W + ox) * 4
                    atlas[a:a + CELL * 4] = op[b:b + CELL * 4]
    for i, id in enumerate(ICONS):
        if id not in done: continue
        img = bpy.data.images.load(done[id]); px = list(img.pixels)
        cx, cy = (i % COLS) * CELL, H - ((i // COLS) + 1) * CELL   # row 0 at the top of the image
        for y in range(CELL):
            a = ((cy + y) * W + cx) * 4; b = y * CELL * 4
            atlas[a:a + CELL * 4] = px[b:b + CELL * 4]
    im = bpy.data.images.new("atlas", W, H, alpha=True); im.pixels = atlas
    im.filepath_raw = out; im.file_format = "PNG"; im.save()
    with open(os.path.join(OUT_DIR, "wp15_icons3d_index.txt"), "w") as f:
        f.write(f"{COLS} {CELL}\n" + "\n".join(("" if n.startswith("cur_") else "icon_") + n for n in ICONS) + "\n")
    print("[icons3d] atlas", out, len(done), "icons", flush=True)

if "--panel" not in argv: main()

# ------------------------------------------------------------------ 9-slice panel frame (dark leather fill, brass trim, inner shadow)
def render_panel():
    sc = reset(); MATS.clear(); m = M()
    bpy.data.objects["Catcher"].hide_render = True
    cam = sc.camera; cam.location = (0, 0, 10); cam.rotation_euler = (0, 0, 0); cam.data.ortho_scale = 2.0
    for n, loc in (("Key", (-3, 3, 6)), ("Rim", (3, -3, 4)), ("Bounce", (0, 0, 8))):
        l = bpy.data.objects[n]; l.location = loc; l.rotation_euler = (Vector((0, 0, 0)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    leather = mat("panelLeather", (.012, .016, .028), 0, .62)
    trim = mat("panelTrim", (.5, .52, .56), 1, .34)
    box((1.98, 1.98, .12), (0, 0, 0), m=trim, bevel=.12)         # metal trim plate
    box((1.74, 1.74, .12), (0, 0, .04), m=leather, bevel=.06)    # inset dark leather fill, its bevel reads as the inner shadow
    for x in (-.84, .84):
        for y in (-.84, .84): sph(.035, (x, y, .08), m=mat("rivet", (.8, .7, .45), 1, .25))
    sc.render.film_transparent = True
    path = os.path.join(OUT_DIR, "wp15_panel3d.png"); sc.render.filepath = path
    bpy.ops.render.render(write_still=True); print("[icons3d] panel", path, flush=True)

if "--panel" in argv: render_panel()
