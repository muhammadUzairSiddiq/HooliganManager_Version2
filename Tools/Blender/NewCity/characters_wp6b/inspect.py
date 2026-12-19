"""WP6b: list meshes, materials, textures, bones and tris of the Mixamo downloads; render a front thumbnail."""
import os, sys, bpy, math
SRC = "D:/Tools/Mixamo_Downloads/WP6b"
OUT = sys.argv[sys.argv.index("--") + 1]
os.makedirs(OUT, exist_ok=True)
for name in ("Remy", "Swat", "Ch01_nonPBR", "Ch22_nonPBR", "Ch23_nonPBR"):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=f"{SRC}/{name}.fbx")
    arm = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    print(f"\n### {name}: armature {[a.name for a in arm]} bones {len(arm[0].data.bones) if arm else 0} scale {tuple(round(v,3) for v in arm[0].scale) if arm else None}")
    tot = 0
    for o in meshes:
        dg = bpy.context.evaluated_depsgraph_get()
        tris = sum(len(p.vertices) - 2 for p in o.data.polygons)
        tot += tris
        mats = [s.material.name if s.material else None for s in o.material_slots]
        print(f"  mesh {o.name}: tris {tris} verts {len(o.data.vertices)} uvs {[u.name for u in o.data.uv_layers]} mats {mats} groups {len(o.vertex_groups)}")
    print(f"  TOTAL tris {tot}")
    for m in bpy.data.materials:
        imgs = [n.image for n in (m.node_tree.nodes if m.use_nodes else []) if n.type == "TEX_IMAGE" and n.image]
        print(f"  mat {m.name}: " + ", ".join(f"{i.name} {tuple(i.size)}" for i in imgs))
    if arm:
        print("  bones:", " ".join(b.name.replace("mixamorig:", "") for b in arm[0].data.bones))
    # bounding height
    zs = [(o.matrix_world @ v.co).z for o in meshes for v in o.data.vertices]
    print(f"  height {max(zs)-min(zs):.3f} min z {min(zs):.3f}")
    # thumbnail
    sc = bpy.context.scene
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam)
    h = max(zs) - min(zs)
    cam.data.type = "ORTHO"; cam.data.ortho_scale = h * 1.1
    cam.location = (0, -10 * h, min(zs) + h / 2); cam.rotation_euler = (math.radians(90), 0, 0)
    sc.camera = cam
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN")); sc.collection.objects.link(sun); sun.rotation_euler = (math.radians(50), 0, math.radians(20))
    sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items.keys() else "BLENDER_EEVEE"
    sc.render.resolution_x, sc.render.resolution_y = 320, 480
    sc.world = bpy.data.worlds.new("w"); sc.world.color = (0.5, 0.5, 0.5)
    sc.render.filepath = f"{OUT}/{name}.png"
    bpy.ops.render.render(write_still=True)
