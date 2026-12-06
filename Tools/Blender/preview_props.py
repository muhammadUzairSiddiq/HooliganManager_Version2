"""Renders exported HooliganProps FBX files in a row to a PNG for review.
blender --background --factory-startup --python Tools/Blender/preview_props.py -- <project root> <out.png> Name1,Name2,...
"""
import math
import os
import sys

import bpy

args = sys.argv[sys.argv.index("--") + 1:]
root, out = args[0], args[1]
names = args[2].split(",") if len(args) > 2 else ["PoliceCrowdBarrier", "PoliceRoadblock", "PoliceBarrierStack"]
folder = os.path.join(root, "Assets", "Resources", "HooliganProps")
bpy.ops.object.select_all(action="SELECT")
bpy.ops.object.delete()

cols = len(names) if len(names) <= 5 else (len(names) + 1) // 2
spacing = 6.0
for index, name in enumerate(names):
    bpy.ops.import_scene.fbx(filepath=os.path.join(folder, name + ".fbx"))
    col, row = index % cols, index // cols
    for obj in bpy.context.selected_objects:
        obj.location.x += (col - (cols - 1) / 2) * spacing
        obj.location.y -= row * spacing
    bpy.ops.object.text_add(location=((col - (cols - 1) / 2) * spacing, -row * spacing - 2.3, 0.01))
    label = bpy.context.active_object
    label.data.body = name.replace("Matchday", "").replace("Police", "Police ")
    label.data.size = 0.5
    label.data.align_x = "CENTER"

rows = (len(names) + cols - 1) // cols
bpy.ops.mesh.primitive_plane_add(size=80, location=(0, 0, -0.001))
ground = bpy.context.active_object
gmat = bpy.data.materials.new("Ground")
gmat.diffuse_color = (0.33, 0.35, 0.36, 1)
ground.data.materials.append(gmat)
centre_y = -(rows - 1) * spacing / 2
tilt = math.radians(62)
distance = 40
bpy.ops.object.camera_add(location=(0, centre_y - distance * math.sin(tilt), 1.2 + distance * math.cos(tilt)),
                          rotation=(tilt, 0, 0))
cam = bpy.context.active_object
cam.data.type = "ORTHO"
cam.data.ortho_scale = cols * spacing + 1.5
bpy.context.scene.camera = cam
scene = bpy.context.scene
scene.render.engine = "BLENDER_WORKBENCH"
shading = scene.display.shading
shading.color_type = "MATERIAL"
shading.light = "STUDIO"
shading.show_shadows = True
shading.show_cavity = True
shading.cavity_type = "BOTH"
scene.render.resolution_x, scene.render.resolution_y = 1600, 900 if rows > 1 else 560
scene.render.filepath = out
bpy.ops.render.render(write_still=True)
print("RENDERED", out)
