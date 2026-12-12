"""WP6 police horse: Quaternius "Farm Animals Animated" horse (CC0), rescaled, bay colour, police tack.

  blender.exe -b --factory-startup --python horse.py
Output: Assets/NewCity/Art/Characters/Police_Horse.fbx — Generic rig, LOD0/1/2, takes
Horse_Idle / Horse_WalkSlow / Horse_Walk / Horse_Gallop / Horse_Jump (30 fps), child empty
Point_RiderSeat on the Torso bone: parent the Police_Mounted rider root there and play Ride_Idle.
"""
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import clib as C  # noqa: E402

S = 0.36  # source units -> metres: withers ~1.5 m, nose to tail ~3.1 m
NAME = "Police_Horse"
OUT = os.path.join(C.CHAR_OUT, NAME + ".fbx")
CLIPS = {"Idle": ("Horse_Idle", True), "WalkSlow": ("Horse_WalkSlow", True), "Walk": ("Horse_Walk", True),
         "Run": ("Horse_Gallop", True), "Jump": ("Horse_Jump", False)}
BAY, DARK, LEATHER, HIVIS, SILVER = (104, 56, 32), (26, 22, 20), (52, 34, 22), (214, 230, 26), (186, 188, 190)
RIDE_PELVIS = (0.33, 0.54)  # Ride_Idle hip joint offset from the rider root (back, up), printed by anims.py


def fcurves(act):
    for layer in act.layers:
        for strip in layer.strips:
            for cb in strip.channelbags:
                yield from cb.fcurves


def main():
    C.reset(30)
    objs = C.import_fbx(C.HORSE)
    arm = next(o for o in objs if o.type == "ARMATURE")
    body = next(o for o in objs if o.type == "MESH")
    arm.name, arm.data.name = NAME, NAME + "_Rig"
    # scale: bone rest by transform_apply, location keys by hand
    if arm.animation_data:
        arm.animation_data.action = None
    for act in bpy.data.actions:
        for fc in fcurves(act):
            if fc.data_path.endswith(".location") or fc.data_path == "location":
                for k in fc.keyframe_points:
                    k.co.y *= S
                    k.handle_left.y *= S
                    k.handle_right.y *= S
    body.parent = None
    body.matrix_world = Matrix.Identity(4)
    arm.scale = (S, S, S)
    with C.override(arm):
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    body.data.transform(Matrix.Diagonal((S, S, S, 1.0)))
    C.bind_modifier(body, arm)
    C.clean_mesh(body)
    mats = [m.name for m in body.data.materials]
    C.paint_faces(body, lambda p: BAY if mats[p.material_index] == "Material.003" else DARK)

    vs = [arm.matrix_world.inverted() @ (body.matrix_world @ v.co) for v in body.data.vertices]
    back = [v for v in vs if -0.35 < v.y < 0.35]
    top = max(v.z for v in back)
    half_w = max(abs(v.x) for v in back if v.z > top - 0.35)
    bones = {b.name: b.head_local for b in arm.data.bones}

    def tack(lod):
        parts = []
        bm = bmesh.new()
        # hi-vis saddle cloth: half tube over the back, then the saddle on top
        segs = (20, 12, 6)[lod]
        C.bm_cyl(bm, (0, 0.05, top - 0.22), half_w + 0.04, 0.95, segs, rot=C.rot_x(90), cap=False)
        cut = [v for v in bm.verts if v.co.z < top - 0.42]
        bmesh.ops.delete(bm, geom=cut, context="VERTS")
        cloth = C.mesh_from_bmesh(bm, "cloth")
        C.paint_faces(cloth, lambda p: SILVER if abs(p.center.z - (top - 0.36)) < 0.03 else HIVIS)
        parts.append((cloth, "Torso"))
        bm = bmesh.new()
        C.bm_box(bm, (0, 0.05, top + 0.05), (0.42, 0.62, 0.12))
        if lod < 2:
            C.bm_box(bm, (0, -0.22, top + 0.13), (0.30, 0.08, 0.10))
        saddle = C.mesh_from_bmesh(bm, "saddle")
        C.paint_faces(saddle, lambda p: LEATHER)
        parts.append((saddle, "Torso"))
        if lod < 2:
            for side in ("L", "R"):
                for leg in ("FrontLowLeg", "BackLowLeg"):
                    bn = f"{leg}.{side}"
                    h = bones[bn]
                    t = bones[bn + "_end"] if bn + "_end" in bones else h
                    c = h.lerp(t, 0.72)
                    bm = bmesh.new()
                    C.bm_cyl(bm, c, 0.075, 0.12, (12, 8)[lod])
                    band = C.mesh_from_bmesh(bm, "band")
                    C.paint_faces(band, lambda p: HIVIS)
                    parts.append((band, bn))
        return parts

    lods = []
    for lod in range(3):
        b = C.copy_obj(body, f"{NAME}_LOD{lod}")
        if lod < 2:
            # source horse is 690 tris: Catmull-Clark x2 (weights and material slots carry over),
            # then collapse to ~5.5k / ~2k so it matches the 6-8k characters standing next to it
            sub = b.modifiers.new("sub", "SUBSURF")
            sub.levels = sub.render_levels = 2
            with C.override(b):
                bpy.ops.object.modifier_move_to_index(modifier=sub.name, index=0)
                bpy.ops.object.modifier_apply(modifier=sub.name)
            C.decimate(b, (0.46, 0.15)[lod])
            C.paint_faces(b, lambda p: BAY if mats[p.material_index] == "Material.003" else DARK)
            for p in b.data.polygons:
                p.use_smooth = True
        parts = [b]
        for o, bone in tack(lod):
            C.bind_rigid(o, arm, bone)
            parts.append(o)
        for o in parts:
            C.single_material(o, C.MAT_CHAR)
        m = C.join(parts, f"{NAME}_LOD{lod}")
        C.limit_weights(m, 4)
        C.bind_modifier(m, arm)
        lods.append(m)
    bpy.data.objects.remove(body, do_unlink=True)

    seat = bpy.data.objects.new("Point_RiderSeat", None)
    bpy.context.scene.collection.objects.link(seat)
    seat.empty_display_size = 0.2
    seat.parent = arm
    seat.parent_type = "BONE"
    seat.parent_bone = "Torso"
    seat_world = arm.matrix_world @ Vector((0, 0.05 - RIDE_PELVIS[0], top + 0.20 - RIDE_PELVIS[1]))
    seat.matrix_world = Matrix.Translation(seat_world)

    keep = {}
    for act in list(bpy.data.actions):
        src = act.name.split("|")[-1]
        if src in CLIPS:
            act.name = CLIPS[src][0]
            act.use_fake_user = True
            keep[act.name] = (act, CLIPS[src][1])
        else:
            bpy.data.actions.remove(act)
    if arm.animation_data:
        arm.animation_data.action = None
    for b in arm.pose.bones:
        b.location = (0, 0, 0)
        b.rotation_quaternion = (1, 0, 0, 0)
        b.rotation_euler = (0, 0, 0)
        b.scale = (1, 1, 1)
    clips = []
    for nm, (act, loop) in keep.items():
        fr = act.frame_range
        clips.append((nm, f"{NAME}|{nm}", int(fr[0]), int(fr[1]), loop))
    # Turn the whole rig 180 deg so the horse faces +Z in Unity (its source faces Blender -Y, which exports
    # as -Z). The source clips key the armature object itself, so the turn goes on a parent pivot empty;
    # the Unity importer uses Preserve Hierarchy so the pivot is not collapsed into the prefab root.
    pivot = bpy.data.objects.new(NAME + "_Pivot", None)
    bpy.context.scene.collection.objects.link(pivot)
    pivot.rotation_euler = (0.0, 0.0, 3.141592653589793)
    arm.parent = pivot
    arm.matrix_parent_inverse = Matrix.Identity(4)
    C.write_model_meta(OUT, 2, clips)
    C.export_fbx([pivot, arm] + lods + [seat], OUT, anim=True, actions_all=True)
    C.log_line(os.path.join(C.ART, "tri_counts.txt"),
               f"{NAME}\tLOD0 {C.tri_count(lods[0])}\tLOD1 {C.tri_count(lods[1])}\tLOD2 {C.tri_count(lods[2])}"
               f"\tsaddle top {top:.2f} m\tclips {', '.join(keep)}")


main()
