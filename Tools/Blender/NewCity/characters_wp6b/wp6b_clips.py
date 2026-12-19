"""WP6b clips: the developer's Mixamo downloads -> renamed, de-duplicated, separate Humanoid FBX + .meta;
the Surrender fallback authored here; a contact sheet of every clip on the Swat body.

    blender -b --factory-startup --python Tools/Blender/NewCity/characters_wp6b/wp6b_clips.py

Output: Assets/NewCity/Art/Characters/WP6b/Anims/MX_<Clip>.fbx (Mixamo, bytes unchanged), BL_<Clip>.fbx (Blender),
        Artifacts/NewCity/Art/characters_wp6b/clips.json, clips_contact.png, dupes_*.png
"""
import json
import math
import os
import re
import shutil
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "characters"))
import clib as C  # noqa: E402

SRC = "D:/Tools/Mixamo_Downloads/WP6b"
OUT = os.path.join(C.ROOT, "Assets", "NewCity", "Art", "Characters", "WP6b", "Anims")
ART = os.path.join(C.ROOT, "Artifacts", "NewCity", "Art", "characters_wp6b")

# Mixamo file -> (clip name, loop). Every one is one gameplay action; see WP6b_Characters_Anims.md.
CLIPS = {
    "Carrying": ("Carry_Walk", True), "Defeated": ("Defeated", False),
    "Dismissing Gesture": ("Dismiss", False), "Drinking": ("Drink", True),
    "Entering Car": ("Car_Enter", False), "Exiting Car": ("Car_Exit", False),
    "Injured Hurting Idle": ("Injured_Idle", True), "Injured Walk": ("Injured_Walk", True),
    "Kneeling Down": ("Kneel_Down", False), "Kneeling": ("Kneel_Idle", True),
    "Looking Around": ("Look_Around", False), "Picking Up": ("Pick_Up", False),
    "Pull Heavy Object": ("Pull_Heavy", True), "Putting Down": ("Put_Down", False),
    "Run Look Back": ("Run_LookBack", True), "Salute": ("Salute", False),
    "Soccer Tackle": ("Tackle", False), "Sword And Shield Walk": ("Shield_Walk", True),
    "Talking": ("Talk", True), "Taunt": ("Taunt", False), "Throw Object": ("Throw_Object", False),
    "Walking Backwards": ("Walk_Back", True), "Waving": ("Wave", False), "Writhing In Pain": ("Writhe_Ground", True),
}
DUPES = {"Waving": ["Waving", "Waving (1)"], "Soccer Tackle": ["Soccer Tackle", "Soccer Tackle (1)"]}


def log(*a):
    print("WP6BCLIP", *a, flush=True)


def import_clip(fname):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(SRC, f"Swat@{fname}.fbx"))
    new = [o for o in bpy.data.objects if o not in before]
    arm = next(o for o in new if o.type == "ARMATURE")
    act = arm.animation_data.action
    return new, arm, act


def hips_track(arm, f0, f1):
    pb = next(p for p in arm.pose.bones if p.name.endswith("Hips"))
    pts = []
    for f in range(int(f0), int(f1) + 1):
        bpy.context.scene.frame_set(f)
        pts.append(arm.matrix_world @ pb.head)
    pts = np.array([tuple(p) for p in pts])
    return pts


def clip_meta(fbx, name, last, loop):
    C.write_model_meta(fbx, 3, [(name, "mixamo.com", 0, last, loop)])
    meta = fbx + ".meta"
    t = open(meta, encoding="utf-8").read()
    # in-place clips: bake rotation, height and XZ into the pose (no root motion). Rotation is based on the body
    # orientation: based on Original the Mixamo takes face 180 deg backwards (isolated check, 19 Dec).
    t = t.replace("      loopBlendPositionXZ: 0\n      keepOriginalOrientation: 0\n      keepOriginalPositionY: 1\n"
                  "      keepOriginalPositionXZ: 0\n",
                  "      loopBlendPositionXZ: 1\n      keepOriginalOrientation: 0\n      keepOriginalPositionY: 1\n"
                  "      keepOriginalPositionXZ: 1\n")
    t = re.sub(r"  externalObjects:\n  - first:\n(?:      .*\n)+    second: .*\n", "  externalObjects: {}\n", t)
    open(meta, "w", encoding="utf-8", newline="\n").write(t)


# ---------------------------------------------------------------- render helpers (Swat body as the mannequin)

def setup_stage():
    C.reset(30)
    bpy.ops.import_scene.fbx(filepath=os.path.join(SRC, "Swat.fbx"), use_anim=False)
    body = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_EEVEE"
    sc.render.resolution_x, sc.render.resolution_y = 220, 300
    sc.world = bpy.data.worlds.new("w")
    sc.world.color = (.42, .44, .47)
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy = 3.5
    sc.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(50), 0, math.radians(-30))
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    sc.collection.objects.link(cam)
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = 2.5
    rot = (math.radians(80), 0, math.radians(-28))
    cam.rotation_euler = rot
    cam.location = Vector((0, 0, .95)) + Matrix.Rotation(rot[2], 3, "Z") @ Matrix.Rotation(rot[0], 3, "X") @ Vector((0, 0, 8))
    sc.camera = cam
    return body


def render_pose(body, act, frame, path, mute_root=True):
    body.animation_data_create()
    body.animation_data.action = act
    if hasattr(body.animation_data, "action_slot") and act.slots:
        body.animation_data.action_slot = act.slots[0]
    bpy.context.scene.frame_set(int(frame))
    hips = next(p for p in body.pose.bones if p.name.endswith("Hips"))
    if mute_root:
        hips.location = (hips.location[0] * 0, hips.location[1], hips.location[2] * 0)
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def montage(paths, cols, out):
    ims = []
    for p in paths:
        im = bpy.data.images.load(p)
        w, h = im.size
        a = np.empty(w * h * 4, np.float32)
        im.pixels.foreach_get(a)
        ims.append(a.reshape(h, w, 4))
        bpy.data.images.remove(im)
    h, w = ims[0].shape[:2]
    rows = math.ceil(len(ims) / cols)
    sheet = np.full((rows * h, cols * w, 4), .1, np.float32)
    sheet[..., 3] = 1
    for i, a in enumerate(ims):
        r, c = rows - 1 - i // cols, i % cols
        sheet[r * h:(r + 1) * h, c * w:(c + 1) * w] = a
    img = bpy.data.images.new("m", sheet.shape[1], sheet.shape[0])
    img.pixels.foreach_set(sheet.ravel())
    img.file_format = "PNG"
    img.filepath_raw = out
    img.save()


# ---------------------------------------------------------------- Surrender (Blender fallback, S15)

def frame_rot(b_rest, p_rest, b, p):
    """Rotation taking the rest (bone dir, palm normal) frame to the wanted one."""
    def basis(x, y):
        x = x.normalized()
        z = x.cross(y).normalized()
        y = z.cross(x).normalized()
        return Matrix((x, y, z)).transposed()
    return basis(b, p) @ basis(b_rest, p_rest).inverted()


def author_surrender(path, frames=60, render=None):
    """Hands up, palms forward, upper arms out and a little raised, forearms upright; a slow breathing sway.
    Authored on the Swat skeleton (the same Mixamo rig as the downloads), exported without skin."""
    C.reset(30)
    bpy.ops.import_scene.fbx(filepath=os.path.join(SRC, "Swat.fbx"), use_anim=False)
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    if arm.animation_data:
        arm.animation_data_clear()
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    for o in [arm] + meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    pb = {p.name.split(":")[-1]: p for p in arm.pose.bones}
    for p in arm.pose.bones:
        p.rotation_mode = "QUATERNION"
    down = Vector((0, 0, -1))
    fwd = Vector((0, -1, 0))

    def pose_at(t):
        for p in arm.pose.bones:
            p.rotation_quaternion = (1, 0, 0, 0)
            p.location = (0, 0, 0)
        bpy.context.view_layer.update()
        sway = math.sin(2 * math.pi * t / frames)
        for side, sx in (("Left", 1), ("Right", -1)):
            for bone, b, pr in (
                    ("Arm", Vector((sx * .93, .04, .36 + .03 * sway)), down),
                    ("ForeArm", Vector((sx * .10, -.06, 1.0)), fwd),
                    ("Hand", Vector((sx * .05, -.08, 1.0)), fwd)):
                p = pb[side + bone]
                rest = p.bone.matrix_local
                r = frame_rot(Vector((sx, 0, 0)), down if bone == "Arm" else down, b, pr)
                head = (arm.matrix_world.inverted() @ (arm.matrix_world @ p.head)) if False else p.head
                m = Matrix.Translation(head) @ (r @ rest.to_3x3()).to_4x4()
                p.matrix = m
                bpy.context.view_layer.update()
        sp = pb["Spine1"]
        sp.rotation_quaternion = Matrix.Rotation(math.radians(-3 + 1.5 * sway), 4, "X").to_quaternion()
        bpy.context.view_layer.update()
        for p in arm.pose.bones:
            p.keyframe_insert("rotation_quaternion", frame=t)
    for t in (0, frames // 4, frames // 2, 3 * frames // 4, frames):
        pose_at(t)
    bpy.context.scene.frame_start, bpy.context.scene.frame_end = 0, frames
    arm.animation_data.action.name = "Surrender"
    if render:   # check render on the skinned Swat before the body is removed for export
        sc = bpy.context.scene
        sc.frame_set(15)
        sc.render.engine = "BLENDER_EEVEE"
        sc.render.resolution_x, sc.render.resolution_y = 220, 300
        sc.world = bpy.data.worlds.new("w")
        sc.world.color = (.42, .44, .47)
        sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
        sun.data.energy = 3.5
        sc.collection.objects.link(sun)
        sun.rotation_euler = (math.radians(50), 0, math.radians(-30))
        cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
        sc.collection.objects.link(cam)
        cam.data.type = "ORTHO"
        cam.data.ortho_scale = 2.5
        rot = (math.radians(80), 0, math.radians(-28))
        cam.rotation_euler = rot
        cam.location = Vector((0, 0, .95)) + Matrix.Rotation(rot[2], 3, "Z") @ Matrix.Rotation(rot[0], 3, "X") @ Vector((0, 0, 8))
        sc.camera = cam
        sc.render.filepath = render
        bpy.ops.render.render(write_still=True)
    for o in meshes:
        bpy.data.objects.remove(o, do_unlink=True)
    C.export_fbx([arm], path, anim=True)
    return arm


def main():
    os.makedirs(OUT, exist_ok=True)
    os.makedirs(ART, exist_ok=True)
    rep = {}
    # 1) duplicates: render 5 frames of each candidate on the Swat body
    body = setup_stage()
    dupe_pick = {}
    for key, cands in DUPES.items():
        shots = []
        for cand in cands:
            new, carm, act = import_clip(cand)
            f0, f1 = act.frame_range
            for o in new:
                bpy.data.objects.remove(o, do_unlink=True)
            for k in range(5):
                f = f0 + (f1 - f0) * (k + .5) / 5
                p = os.path.join(ART, f"_d_{cand}_{k}.png")
                render_pose(body, act, f, p)
                shots.append(p)
            rep.setdefault("_dupes", {})[cand] = {"frames": int(f1 - f0)}
        montage(shots, 5, os.path.join(ART, f"dupes_{key.replace(' ', '_')}.png"))
    # 2) every clip: frames, in-place check, copy + meta, contact frame
    contact = []
    for fname, (name, loop) in CLIPS.items():
        src = fname if fname not in DUPES else PICK.get(fname, fname)
        new, carm, act = import_clip(src)
        f0, f1 = act.frame_range
        trk = hips_track(carm, f0, f1)
        travel = float(np.linalg.norm(trk[-1, :2] - trk[0, :2]))
        span = float(np.ptp(trk[:, :2], axis=0).max())
        zr = (float(trk[:, 2].min()), float(trk[:, 2].max()))
        for o in new:
            bpy.data.objects.remove(o, do_unlink=True)
        dst = os.path.join(OUT, f"MX_{name}.fbx")
        shutil.copyfile(os.path.join(SRC, f"Swat@{src}.fbx"), dst)
        clip_meta(dst, name, int(f1 - f0), loop)
        rep[name] = {"source": f"Swat@{src}.fbx", "frames": int(f1 - f0), "seconds": round((f1 - f0) / 30, 2),
                     "loop": loop, "hips_travel_m": round(travel, 3), "hips_xy_span_m": round(span, 3),
                     "hips_z_m": [round(z, 2) for z in zr], "in_place": span < .35}
        p = os.path.join(ART, f"_c_{name}.png")
        render_pose(body, act, f0 + (f1 - f0) * .45, p)
        contact.append(p)
        log(name, json.dumps(rep[name]))
    # 3) Surrender fallback
    sur = os.path.join(OUT, "BL_Surrender.fbx")
    p = os.path.join(ART, "_c_Surrender.png")
    author_surrender(sur, render=p)
    C.write_model_meta(sur, 3, [("Surrender", "Surrender", 0, 60, True)])
    t = open(sur + ".meta", encoding="utf-8").read()
    t = re.sub(r"  externalObjects:\n  - first:\n(?:      .*\n)+    second: .*\n", "  externalObjects: {}\n", t)
    open(sur + ".meta", "w", encoding="utf-8", newline="\n").write(t)
    rep["Surrender"] = {"source": "Blender (wp6b_clips.py author_surrender)", "frames": 60, "seconds": 2.0,
                        "loop": True, "in_place": True}
    contact.append(p)
    montage(contact, 9, os.path.join(ART, "clips_contact.png"))
    for f in os.listdir(ART):
        if f.startswith("_c_") or f.startswith("_d_"):
            os.remove(os.path.join(ART, f))
    json.dump(rep, open(os.path.join(ART, "clips.json"), "w"), indent=1)
    log("DONE", len(rep))


PICK = {}
if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for a in argv:   # --pick "Waving=Waving (1)"
        if "=" in a:
            k, v = a.split("=", 1)
            PICK[k] = v
    main()
