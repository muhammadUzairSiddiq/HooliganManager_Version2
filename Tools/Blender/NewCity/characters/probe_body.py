"""Probe: vertex colour regions and bone heights of a Quaternius base body (glTF)."""
import sys
from collections import Counter

import bpy

path = sys.argv[sys.argv.index("--") + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=path)
for o in bpy.data.objects:
    if o.type != "MESH":
        continue
    me = o.data
    print("MESH", o.name, len(me.vertices), [a.name + ":" + a.domain + ":" + a.data_type for a in me.color_attributes])
    for a in me.color_attributes:
        c = Counter()
        for d in a.data:
            col = d.color
            c[tuple(round(v, 1) for v in col)] += 1
        print("  ", a.name, c.most_common(8))
arm = [o for o in bpy.data.objects if o.type == "ARMATURE"][0]
for b in arm.data.bones:
    if b.name in ("pelvis", "spine_03", "neck_01", "Head", "upperarm_l", "lowerarm_l", "hand_l", "thigh_l", "calf_l",
                  "foot_l", "ball_l", "root"):
        hl = arm.matrix_world @ b.head_local
        print("BONE", b.name, tuple(round(v, 3) for v in hl))
print("ARM", arm.name, tuple(arm.rotation_euler), tuple(arm.scale))
