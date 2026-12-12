"""Lists what a downloaded model holds: objects, armatures, bones, actions, tri counts, materials.
  blender.exe -b --factory-startup --python inspect.py -- <file.fbx|.glb|.gltf|.blend> [--bones]
"""
import sys

import bpy

args = sys.argv[sys.argv.index("--") + 1:]
path = args[0]
bpy.ops.wm.read_factory_settings(use_empty=True)
low = path.lower()
if low.endswith(".fbx"):
    bpy.ops.import_scene.fbx(filepath=path)
elif low.endswith((".glb", ".gltf")):
    bpy.ops.import_scene.gltf(filepath=path)
elif low.endswith(".blend"):
    bpy.ops.wm.open_mainfile(filepath=path)

print("== FILE", path)
for o in bpy.data.objects:
    extra = ""
    if o.type == "MESH":
        tris = sum(len(p.vertices) - 2 for p in o.data.polygons)
        extra = f"tris={tris} mats={[m.name for m in o.data.materials if m]} vcols={[a.name for a in o.data.color_attributes]}"
        extra += f" uv={[u.name for u in o.data.uv_layers]} groups={len(o.vertex_groups)}"
    if o.type == "ARMATURE":
        extra = f"bones={len(o.data.bones)}"
    print("OBJ", o.type, o.name, "parent=", o.parent.name if o.parent else "-", tuple(round(v, 3) for v in o.dimensions), extra)
if "--bones" in args:
    for a in [o for o in bpy.data.objects if o.type == "ARMATURE"][:1]:
        print("BONES", ", ".join(b.name for b in a.data.bones))
for act in bpy.data.actions:
    fr = act.frame_range
    print("ACT", act.name, int(fr[0]), int(fr[1]))
for img in bpy.data.images:
    print("IMG", img.name, tuple(img.size))
print("FPS", bpy.context.scene.render.fps)
