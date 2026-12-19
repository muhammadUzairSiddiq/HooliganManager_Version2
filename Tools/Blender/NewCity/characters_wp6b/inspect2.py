"""WP6b: which image feeds Base Color / Alpha per material, UV ranges per mesh and material, armature details."""
import bpy, numpy as np
SRC = "D:/Tools/Mixamo_Downloads/WP6b"
def feed(node, sock, depth=0):
    s = node.inputs.get(sock)
    if not s or not s.is_linked or depth > 6: return None
    n = s.links[0].from_node
    if n.type == "TEX_IMAGE": return (n.image.name if n.image else None, n.image.filepath if n.image else None, n.inputs["Vector"].links[0].from_node.uv_map if n.inputs["Vector"].is_linked and n.inputs["Vector"].links[0].from_node.type == "UVMAP" else "-")
    for k in ("Color", "Color1", "A", "Image", "Fac"):
        if k in n.inputs:
            r = feed(n, k, depth + 1)
            if r: return r
    return n.type
for name in ("Remy", "Swat", "Ch01_nonPBR", "Ch22_nonPBR", "Ch23_nonPBR"):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=f"{SRC}/{name}.fbx")
    print("\n###", name)
    for m in bpy.data.materials:
        if not m.node_tree: continue
        b = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
        if b: print(f"  mat {m.name}: base {feed(b, 'Base Color')} alpha {feed(b, 'Alpha')} blend {m.blend_method if hasattr(m,'blend_method') else ''}")
    for o in bpy.data.objects:
        if o.type != "MESH": continue
        me = o.data
        for li, uvl in enumerate(me.uv_layers):
            uv = np.empty(len(uvl.data) * 2); uvl.data.foreach_get("uv", uv); uv = uv.reshape(-1, 2)
            mats = np.empty(len(me.polygons), int); me.polygons.foreach_get("material_index", mats)
            print(f"  {o.name} uv[{uvl.name}{'*' if uvl.active_render else ''}] u {uv[:,0].min():.2f}..{uv[:,0].max():.2f} v {uv[:,1].min():.2f}..{uv[:,1].max():.2f}  matidx {sorted(set(mats.tolist()))} parent {o.parent.name if o.parent else None} scale {tuple(round(s,3) for s in o.scale)}")
            if o.name == "Soldier_head" and li == 0:
                for mi in sorted(set(mats.tolist())):
                    sel = [p for p in me.polygons if p.material_index == mi]
                    zs = [ (o.matrix_world @ me.vertices[v].co).z for p in sel for v in p.vertices]
                    print(f"     head mat {mi} ({o.material_slots[mi].name}): {len(sel)} faces, z {min(zs):.2f}..{max(zs):.2f}")
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    print("  armature children:", [c.name for c in arm.children], "rest", arm.data.pose_position, "anim", bool(arm.animation_data and arm.animation_data.action))
    hips = next(b for b in arm.data.bones if b.name.endswith("Hips"))
    print("  hips head (local)", tuple(round(v, 2) for v in hips.head_local), "world z", round((arm.matrix_world @ hips.head_local).z, 3))
