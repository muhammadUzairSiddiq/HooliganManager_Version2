# WP15 portrait render (24 Dec): posed from a real Mixamo clip frame, transparent 512x512, Eevee, ortho camera at yaw -22.
# blender -b --factory-startup -P Tools/Blender/wp15_portrait.py -- <char.fbx> <texture.png> <out.png> bust|waist <mixamo_anim.fbx> <frame>
# Used: leader = WP6b_Josh + T_WP6b_Josh_Home, MX_Look_Around f10 bust; commander = WP6b_Police_Foot + Patrol, MX_Look_Around f10 bust;
# leader_victory = Josh, MX_Cheer f45 waist. Output goes to Assets/Resources/Wp15/Portraits.
import bpy, sys, math
from mathutils import Vector, Euler
a = sys.argv[sys.argv.index("--")+1:]
fbx, tex, out, mode = a[0], a[1], a[2], a[3]   # mode: bust | waist
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=fbx)
img = bpy.data.images.load(tex)
for o in list(bpy.data.objects):
    if o.type=='MESH' and ('LOD1' in o.name or 'LOD2' in o.name):
        bpy.data.objects.remove(o)
for m in bpy.data.materials:
    m.use_nodes=True; nt=m.node_tree; bs=nt.nodes.get("Principled BSDF") or nt.nodes.new("ShaderNodeBsdfPrincipled")
    t=nt.nodes.new("ShaderNodeTexImage"); t.image=img
    nt.links.new(t.outputs[0], bs.inputs["Base Color"]); bs.inputs["Roughness"].default_value=.7
    out_n=[n for n in nt.nodes if n.type=='OUTPUT_MATERIAL'][0]; nt.links.new(bs.outputs[0], out_n.inputs[0])
anim_fbx, frame = a[4], int(a[5])
arm=[o for o in bpy.data.objects if o.type=='ARMATURE'][0]
before=set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=anim_fbx)
new=[o for o in bpy.data.objects if o not in before]
act=None
for o in new:
    if o.animation_data and o.animation_data.action: act=o.animation_data.action
for o in new: bpy.data.objects.remove(o, do_unlink=True)
import re
for lay in act.layers:
    for st in lay.strips:
        for cb in st.channelbags:
            for fc in cb.fcurves: fc.data_path=re.sub(r"mixamorig\d+:","mixamorig:",fc.data_path)
arm.animation_data_create(); arm.animation_data.action=act
try:
    if hasattr(arm.animation_data,'action_slot') and len(act.slots): arm.animation_data.action_slot=act.slots[0]
except Exception as e: print("SLOT", e)
print("ACT", act and act.name, act and [s.identifier for s in act.slots], arm.animation_data.action_slot)
bpy.context.scene.frame_set(frame); bpy.context.view_layer.update()
pb=arm.pose.bones
mesh=[o for o in bpy.data.objects if o.type=='MESH'][0]
dg=bpy.context.evaluated_depsgraph_get(); ev=mesh.evaluated_get(dg)
pts=[mesh.matrix_world@v.co for v in ev.data.vertices]; zs=[p.z for p in pts]; top=max(zs); bot=min(zs); h=top-bot
up=[p for p in pts if p.z>top-0.35*h]; cx=sum(p.x for p in up)/len(up); cy=sum(p.y for p in up)/len(up)
sc=bpy.context.scene; sc.render.engine='BLENDER_EEVEE'; sc.render.film_transparent=True
sc.render.resolution_x=512; sc.render.resolution_y=512; sc.render.image_settings.file_format='PNG'; sc.render.image_settings.color_mode='RGBA'
sc.view_settings.view_transform='Standard'
if mode=="bust": cz=top-0.19*h; ortho=0.46*h
else: cz=top-0.30*h; ortho=0.72*h
cam_d=bpy.data.cameras.new("c"); cam_d.type='ORTHO'; cam_d.ortho_scale=ortho
cam=bpy.data.objects.new("c",cam_d); sc.collection.objects.link(cam); sc.camera=cam
yaw=math.radians(-22)
# figure faces -Y in Blender after fbx import (front = -Y)
cam.location=Vector((cx+math.sin(-yaw)*6, cy-6*math.cos(yaw), cz+0.25))
d=Vector((cx,cy,cz))-cam.location; cam.rotation_euler=d.to_track_quat('-Z','Y').to_euler()
def light(n,e,loc,col=(1,1,1),s=3):
    L=bpy.data.lights.new(n,'AREA'); L.energy=e; L.color=col; L.size=s; o=bpy.data.objects.new(n,L); o.location=loc; sc.collection.objects.link(o)
    o.rotation_euler=(Vector((cx,cy,cz))-Vector(loc)).to_track_quat('-Z','Y').to_euler()
light("key",420,(cx-3,cy-4,cz+2)); light("fill",180,(cx+4,cy-3,cz),(0.75,0.85,1)); light("rim",700,(cx+2,cy+4,cz+2),(1,0.9,0.7),2)
w=bpy.data.worlds.new("w"); sc.world=w; w.use_nodes=True; w.node_tree.nodes["Background"].inputs[1].default_value=0.35
sc.render.filepath=out; bpy.ops.render.render(write_still=True)
