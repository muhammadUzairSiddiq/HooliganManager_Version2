"""WP6 animation clips: Quaternius Universal Animation Library 1 + 2 (CC0), in place, 30 fps, no skin.

  blender.exe -b --factory-startup --python anims.py
Output: Assets/NewCity/Art/Characters/Animations/HM_Anims.fbx (armature `HM_Anims`, one take per clip,
take names `HM_Anims|<Clip>`), imported as Humanoid with the clip list below (loop flags in the .meta).
Same 65-bone rig as the characters, so the clips also play on them as Generic if Humanoid is not wanted.
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import clib as C  # noqa: E402

# Unity clip name: (source action, loops)
CLIPS = {
    "Idle": ("Idle_Loop", True),
    "Idle_Talk": ("Idle_Talking_Loop", True),
    "Idle_FoldArms": ("Idle_FoldArms_Loop", True),
    "Idle_Phone": ("Idle_TalkingPhone_Loop", True),
    "Idle_No": ("Idle_No_Loop", True),
    "Walk": ("Walk_Loop", True),
    "Walk_Patrol": ("Walk_Formal_Loop", True),
    "Run": ("Jog_Fwd_Loop", True),
    "Sprint": ("Sprint_Loop", True),
    "Cheer": ("Yes", False),
    "Chant": ("Idle_Rail_Call", True),
    "Celebrate": ("Dance_Loop", True),
    "Punch_Jab": ("Punch_Jab", False),
    "Punch_Cross": ("Punch_Cross", False),
    "Punch_Hook": ("Melee_Hook", False),
    "Hit_Chest": ("Hit_Chest", False),
    "Hit_Head": ("Hit_Head", False),
    "Hit_Knockback": ("Hit_Knockback", False),
    "Fall": ("Death01", False),
    "GetUp": ("LayToIdle", False),
    "Throw": ("OverhandThrow", False),
    "Push": ("Push_Loop", True),
    "Baton_Strike": ("Sword_Regular_A", False),
    "Baton_Swing": ("Sword_Attack", False),
    "Shield_Idle": ("Idle_Shield_Loop", True),
    "Shield_Bash": ("Shield_OneShot", False),
    "Shield_Charge": ("Shield_Dash", False),
    "Point": ("Spell_Simple_Shoot", False),
    "Arrest_Kneel": ("Fixing_Kneeling", True),
    "Interact": ("Interact", False),
    "Crouch_Idle": ("Crouch_Idle_Loop", True),
    "Sit_Idle": ("Sitting_Idle_Loop", True),
}
RIG = "HM_Anims"
OUT = os.path.join(C.CHAR_OUT, "Animations", "HM_Anims.fbx")


def load():
    C.reset(30)
    objs = C.import_gltf(C.UAL1)
    arm = next(o for o in objs if o.type == "ARMATURE")
    for o in objs:
        if o is not arm:
            bpy.data.objects.remove(o, do_unlink=True)
    objs2 = C.import_gltf(C.UAL2)
    for o in objs2:
        bpy.data.objects.remove(o, do_unlink=True)
    arm.name = RIG
    arm.data.name = RIG
    return arm


def find_action(src):
    for a in bpy.data.actions:
        if a.name == src or a.name.split(".")[0] == src:
            return a
    raise KeyError(src)


def ride_idle(arm, base):
    """Static mounted pose: the sitting pose with thighs dropped and spread to straddle a horse,
    reins hands low in front. Two keys (0 and 30) so it loops as an idle."""
    ad = arm.animation_data or arm.animation_data_create()
    ad.action = base
    if base.slots and ad.action_slot is None:
        ad.action_slot = base.slots[0]
    bpy.context.scene.frame_set(int(base.frame_range[0]))
    bpy.context.view_layer.update()
    pb = arm.pose.bones

    def turn(name, rot):
        b = pb[name]
        m = b.matrix.copy()
        loc = m.translation.copy()
        r = rot.to_4x4() @ Matrix(m.to_3x3()).to_4x4()
        r.translation = loc
        b.matrix = r
        bpy.context.view_layer.update()

    for side, s in (("l", 1), ("r", -1)):
        turn(f"thigh_{side}", Matrix.Rotation(math.radians(s * 22), 3, "Z") @ Matrix.Rotation(math.radians(22), 3, "X"))
        turn(f"calf_{side}", Matrix.Rotation(math.radians(-6), 3, "X"))
        turn(f"upperarm_{side}", Matrix.Rotation(math.radians(s * 10), 3, "Y"))
    hip = arm.matrix_world @ pb["pelvis"].head
    print("RIDE_PELVIS", round(hip.z, 3), "RIDE_PELVIS_Y", round(hip.y, 3), flush=True)
    snap = {b.name: (b.location.copy(), b.rotation_quaternion.copy(), b.scale.copy()) for b in pb}
    act = bpy.data.actions.new("Ride_Idle")
    ad.action = act
    for fr in (0, 30):
        for b in pb:
            b.rotation_mode = "QUATERNION"
            b.location, b.rotation_quaternion, b.scale = snap[b.name]
            b.keyframe_insert("location", frame=fr)
            b.keyframe_insert("rotation_quaternion", frame=fr)
    ad.action = None
    return act


def main():
    arm = load()
    keep = {}
    for clip, (src, loop) in CLIPS.items():
        keep[clip] = (find_action(src), loop)
    ride = ride_idle(arm, keep["Sit_Idle"][0])
    keep["Ride_Idle"] = (ride, True)
    wanted = set(a for a, _ in keep.values())
    for a in list(bpy.data.actions):
        if a not in wanted:
            bpy.data.actions.remove(a)
    clips = []
    for clip, (act, loop) in keep.items():
        act.name = clip
        act.use_fake_user = True
        fr = act.frame_range
        clips.append((clip, f"{RIG}|{clip}", int(fr[0]), int(fr[1]), loop))
    ad = arm.animation_data or arm.animation_data_create()
    ad.action = None
    # Without a skinned mesh the FBX stores no bind pose: node transforms = current pose, so reset to
    # the T-pose rest, which Unity uses to build the Humanoid avatar.
    for b in arm.pose.bones:
        b.rotation_mode = "QUATERNION"
        b.location = (0, 0, 0)
        b.rotation_quaternion = (1, 0, 0, 0)
        b.scale = (1, 1, 1)
    bpy.context.scene.frame_set(0)
    bpy.context.view_layer.update()
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    print("BONES", C.strip_leaf_bones(arm), flush=True)
    C.write_model_meta(OUT, 3, clips)
    C.export_fbx([arm], OUT, anim=True, actions_all=True)
    for c in clips:
        print("CLIP", *c, flush=True)


main()
