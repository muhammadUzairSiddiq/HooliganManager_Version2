"""WP6b review renders in Blender: every kit posed with a Mixamo clip (rotations only), close and RTS views.
    blender -b --factory-startup --python Tools/Blender/NewCity/characters_wp6b/wp6b_review.py
Writes Artifacts/NewCity/Art/characters_wp6b/blender_lineup_close.png and blender_lineup_rts.png."""
import math, os, sys
import bpy
from mathutils import Matrix, Vector
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
CH = os.path.join(ROOT, "Assets", "NewCity", "Art", "Characters", "WP6b", "Characters")
ART = os.path.join(ROOT, "Artifacts", "NewCity", "Art", "characters_wp6b")
SRC = "D:/Tools/Mixamo_Downloads/WP6b"
LINE = [("Remy", "Neutral"), ("Remy", "Home"), ("Remy", "Rival"), ("Brian", "Neutral"), ("Brian", "Home"), ("Brian", "Rival"),
        ("Josh", "Neutral"), ("Josh", "Home"), ("Josh", "Rival"), ("Megan", "Neutral"), ("Megan", "Home"), ("Megan", "Rival"),
        ("Police_Foot", "Patrol"), ("Police_Handler", "Handler"), ("Police_Riot", "Riot")]
POSE = {"Police_Riot": ("Sword And Shield Walk", 10), "Police_Foot": ("Looking Around", 40), "Police_Handler": ("Talking", 30)}
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
actions = {}
def clip(name):
    if name not in actions:
        before = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=f"{SRC}/Swat@{name}.fbx")
        new = [o for o in bpy.data.objects if o not in before]
        act = next(o for o in new if o.type == "ARMATURE").animation_data.action
        act.use_fake_user = True
        for o in new: bpy.data.objects.remove(o, do_unlink=True)
        for fc in [fc for l in act.layers for s in l.strips for cb in s.channelbags for fc in cb.fcurves if fc.data_path.endswith("location")]:
            fc.mute = True
        actions[name] = act
    return actions[name]
for i, (ch, kit) in enumerate(LINE):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=f"{CH}/WP6b_{ch}.fbx")
    new = [o for o in bpy.data.objects if o not in before]
    arm = next(o for o in new if o.type == "ARMATURE")
    for o in new:
        if o.type == "MESH" and "_LOD0" not in o.name:
            o.hide_render = True
        if o.type == "MESH":
            m = bpy.data.materials.new(f"{ch}_{kit}"); m.use_nodes = True
            t = m.node_tree.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(f"{CH}/Textures/T_WP6b_{ch}_{kit}.png")
            b = m.node_tree.nodes["Principled BSDF"]; b.inputs["Roughness"].default_value = .8
            m.node_tree.links.new(t.outputs["Color"], b.inputs["Base Color"])
            o.data.materials.clear(); o.data.materials.append(m)
    arm.location.x = (i - (len(LINE) - 1) / 2) * 0.95
    nm, fr = POSE.get(ch, ("Talking", 30 + i * 7))
    arm.animation_data_create(); act = clip(nm); arm.animation_data.action = act
    if act.slots: arm.animation_data.action_slot = act.slots[0]
    arm["frame"] = fr
sc.render.engine = "BLENDER_EEVEE"
sc.world = bpy.data.worlds.new("w"); sc.world.color = (.55, .58, .62)
sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN")); sun.data.energy = 3.2; sc.collection.objects.link(sun)
sun.rotation_euler = (math.radians(42), 0, math.radians(-35))
bpy.ops.mesh.primitive_plane_add(size=40); bpy.context.active_object.data.materials.append(bpy.data.materials.new("g"))
bpy.context.active_object.data.materials[0].diffuse_color = (.30, .30, .30, 1)
# NLA-free per-armature frame: bake by setting each armature's action frame through frame offset
for o in bpy.data.objects:
    if o.type == "ARMATURE" and "frame" in o:
        tr = o.animation_data
        tr.action_extrapolation = "HOLD"
        tr.action_blend_type = "REPLACE"
        o.animation_data.action_influence = 1
sc.frame_set(1)
for o in bpy.data.objects:   # pose each at its own frame: evaluate the action directly
    if o.type == "ARMATURE" and "frame" in o:
        act, f = o.animation_data.action, o["frame"]
        o.animation_data.action = None
        for pb in o.pose.bones:
            for k in range(4):
                fc = next((fc for l in act.layers for s in l.strips for cb in s.channelbags for fc in cb.fcurves
                           if fc.data_path == f'pose.bones["{pb.name}"].rotation_quaternion' and fc.array_index == k), None)
                if fc: pb.rotation_quaternion[k] = fc.evaluate(f)
def shot(path, rx, rz, scale, z, w, h):
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam)
    cam.data.type = "ORTHO"; cam.data.ortho_scale = scale
    rot = (math.radians(rx), 0, math.radians(rz)); cam.rotation_euler = rot
    cam.location = Vector((0, 0, z)) + Matrix.Rotation(rot[2], 3, "Z") @ Matrix.Rotation(rot[0], 3, "X") @ Vector((0, 0, 30))
    sc.camera = cam; sc.render.resolution_x, sc.render.resolution_y = w, h
    sc.render.filepath = path; bpy.ops.render.render(write_still=True)
os.makedirs(ART, exist_ok=True)
shot(f"{ART}/blender_lineup_close.png", 84, -8, 14.8, .95, 2000, 520)
shot(f"{ART}/blender_lineup_rts.png", 38, -20, 16, .9, 1600, 700)
shot(f"{ART}/blender_heads.png", 88, 0, 6.2, 1.55, 2000, 300)
print("REVIEW done")
