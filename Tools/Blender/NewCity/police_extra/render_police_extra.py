"""Review renders for the police dog and the regional train, made from the exported FBX files.

  blender.exe -b --factory-startup --python Tools/Blender/NewCity/police_extra/render_police_extra.py -- [--shots a,b]
Shots: train_game_day, train_close, train_lods, dog_poses, dog_gait. Output: Artifacts/NewCity/Art/police_extra/.
Unity (X, Z) maps to Blender (-X, -Y) here, so the A4 layout from WP4c_Station_Police.md is used as is.
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
BLD = os.path.abspath(os.path.join(HERE, "..", "buildings"))
for p in (HERE, BLD):
    if p not in sys.path:
        sys.path.insert(0, p)

import bpy  # noqa: E402

import render_review as rr  # noqa: E402

ROOT = rr.ROOT
ART = os.path.join(ROOT, "Assets", "NewCity", "Art")
MODELS = os.path.join(ART, "Models")
rr.FBX = os.path.join(MODELS, "PoliceExtra")
rr.EXTRA_FBX += [os.path.join(MODELS, "Station")]
rr.OUT = os.path.join(ROOT, "Artifacts", "NewCity", "Art", "police_extra")
DOG = os.path.join(ART, "Characters", "Police_Dog.fbx")
LIVERY_TEX = os.path.join(ART, "Textures", "Livery", "T_Livery_Police_BaseColor.png")
TRAIN = "Train_Regional_2Car"


def materials(dusk=False):
    mats = rr.make_materials(dusk)
    mat = mats["M_Emissive_Lights"]
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    va = nt.nodes.new("ShaderNodeVertexColor")
    nt.links.new(va.outputs["Color"], bsdf.inputs["Emission Color"])
    nt.links.new(va.outputs["Color"], bsdf.inputs["Base Color"])
    liv = bpy.data.materials.new("PV_Livery")
    liv.use_nodes = True
    nt = liv.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(LIVERY_TEX, check_existing=True)
    tex.interpolation = "Closest"
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.35
    mats["M_Livery_Police"] = liv
    ch = bpy.data.materials.new("PV_Character")
    ch.use_nodes = True
    nt = ch.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    va = nt.nodes.new("ShaderNodeVertexColor")
    va.layer_name = "Col"
    nt.links.new(va.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.8
    mats["M_Character"] = ch
    return mats


def station(mats, lod):
    rr.place("Station_Building", mats, 0.0, 0.0, 0, lod)
    for X in (-10, 0, 10, 20, 30):
        rr.place("Station_Platform_W10", mats, -X, -11.0, 0, lod)
        rr.place("Station_PlatformCanopy_W10", mats, -X, -11.0, 0, lod, z=0.9)
    for X in (0, 10, 20, 30, 40):
        rr.place("Station_Platform_W10", mats, -X, -27.9, 180, lod)
    for X in range(-30, 60, 10):
        rr.place("Station_RailStraight_10m", mats, -X, -17.45, 0, lod)
        rr.place("Station_RailStraight_10m", mats, -X, -21.45, 0, lod)
    rr.box(mats["M_Pavement"], -70, 40, -40, 12, -0.02, 0.0)


def shot_train_game_day():
    rr.clear()
    mats = materials()
    station(mats, 1)
    rr.place(TRAIN, mats, -15.0, -17.45, 0, 1)
    rr.lights(False)
    rr.camera((-15.0, -16.0, 1.0), pitch=50, yaw=20, dist=62)
    rr.setup_render(False)
    rr.render("train_game_day")


def shot_train_close():
    rr.clear()
    mats = materials()
    station(mats, 0)
    rr.place(TRAIN, mats, -15.0, -17.45, 0, 0)
    rr.lights(False)
    rr.camera((4.0, -17.45, 2.2), pitch=12, yaw=127, dist=24)
    rr.setup_render(False)
    rr.render("train_close")


def shot_train_lods():
    rr.clear()
    mats = materials()
    rr.box(mats["M_Pavement"], -60, 60, -30, 30, -0.02, 0.0)
    for k, lod in enumerate((0, 1, 2)):
        y = -8.0 * k
        rr.place(TRAIN, mats, 0.0, y, 0, lod)
        rr.place("Station_RailStraight_10m", mats, 25.0, y, 0, 1)
        rr.label(f"LOD{lod}", 28.0, y, 5.0, mats, size=1.4)
    rr.lights(False)
    rr.camera((8.0, -8.0, 1.5), pitch=22, yaw=115, dist=46)
    rr.setup_render(False)
    rr.render("train_lods")


def dog(mats, x, y, clip=None, frame=0.0, lod=0, yaw=0.0):
    before, acts = set(bpy.data.objects), set(bpy.data.actions)
    bpy.ops.import_scene.fbx(filepath=DOG, axis_forward="-Z", axis_up="Y", use_custom_normals=True)
    new = [o for o in bpy.data.objects if o not in before]
    new_acts = [a for a in bpy.data.actions if a not in acts]
    placer = bpy.data.objects.new("dog", None)
    bpy.context.scene.collection.objects.link(placer)
    for o in new:
        if o.parent is None:
            o.parent = placer
        if o.type == "MESH":
            for s in o.material_slots:
                s.material = mats["M_Character"]
            o.hide_render = int(o.name.split("_LOD")[-1][0]) != lod
    placer.location = (x, y, 0)
    placer.rotation_euler = (0, 0, math.radians(yaw))
    arm = next(o for o in new if o.type == "ARMATURE")
    if arm.animation_data:
        arm.animation_data.action = None
    if clip:
        act = next(a for a in new_acts if a.name.split("|")[-1].split(".")[0] == clip)
        try:
            arm.pose.apply_pose_from_action(act, evaluation_time=frame)
        except TypeError:
            arm.pose.apply_pose_from_action(act, action_slot=act.slots[0], evaluation_time=frame)
    bpy.context.view_layer.update()
    return arm


def shot_dog_poses():
    rr.clear()
    mats = materials()
    rr.box(mats["M_Pavement"], -10, 10, -10, 10, -0.02, 0.0)
    poses = [("Dog_Idle", 8), ("Dog_Alert", 10), ("Dog_Walk", 4), ("Dog_Trot", 3), ("Dog_Run", 3), ("Dog_Bark", 2)]
    for k, (clip, f) in enumerate(poses):
        x = 1.7 * k - 4.25
        dog(mats, x, 0.0, clip, f, 0)
        rr.label(clip.replace("Dog_", ""), x, -1.0, 0.02, mats, size=0.24, rot=(0, 0, 180))
    for k, lod in enumerate((0, 1, 2)):
        x = 1.7 * k - 1.7
        dog(mats, x, 2.4, "Dog_Idle", 8, lod)
        rr.label(f"LOD{lod}", x, 1.5, 0.02, mats, size=0.24, rot=(0, 0, 180))
    rr.lights(False)
    rr.camera((0.0, 0.9, 0.4), pitch=28, yaw=160, dist=11.5)
    rr.setup_render(False)
    rr.render("dog_poses")


def shot_dog_gait():
    rr.clear()
    mats = materials()
    rr.box(mats["M_Pavement"], -10, 10, -12, 12, -0.02, 0.0)
    rows = [("Dog_Walk", [0, 3, 6, 9, 12, 15]), ("Dog_Run", [0, 2, 4, 6, 8, 10]), ("Dog_Bark", [0, 2, 5, 13])]
    for r, (clip, frames) in enumerate(rows):
        for k, f in enumerate(frames):
            dog(mats, -2.2 * r, -1.75 * k + 4.4, clip, f, 0)
        rr.label(clip.replace("Dog_", ""), -2.2 * r, 5.6, 0.4, mats, size=0.3, rot=(90, 0, 90))
    rr.lights(False)
    rr.camera((-2.2, 0.4, 0.2), pitch=24, yaw=90, dist=14.0)
    rr.setup_render(False)
    rr.render("dog_gait")


ALL = {"train_game_day": shot_train_game_day, "train_close": shot_train_close, "train_lods": shot_train_lods,
       "dog_poses": shot_dog_poses, "dog_gait": shot_dog_gait}

if __name__ == "__main__":
    os.makedirs(rr.OUT, exist_ok=True)
    for key, fn in ALL.items():
        if rr.SHOTS and key not in rr.SHOTS:
            continue
        fn()
