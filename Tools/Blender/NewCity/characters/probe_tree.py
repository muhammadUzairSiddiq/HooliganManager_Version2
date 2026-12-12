"""Probe: how a downloaded tree's leaves are built (alpha cards or solid clumps)."""
import sys

import bpy

path = sys.argv[sys.argv.index("--") + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=path)
for m in bpy.data.materials:
    bsdf = m.node_tree.nodes.get("Principled BSDF") if m.use_nodes else None
    alpha = bsdf.inputs["Alpha"].is_linked if bsdf else None
    print("MAT", m.name, "alpha_linked=", alpha, "blend=", getattr(m, "surface_render_method", "?"))
for o in bpy.data.objects:
    if o.type != "MESH":
        continue
    me = o.data
    for mi, m in enumerate(me.materials):
        polys = [p for p in me.polygons if p.material_index == mi]
        area = sum(p.area for p in polys)
        isl = len(polys)
        print("PART", o.name, m.name if m else None, "faces", isl, "area", round(area, 2),
              "avg", round(area / max(1, isl), 4))
    a = me.color_attributes[0] if me.color_attributes else None
    if a:
        vals = sorted(set(tuple(round(v, 1) for v in d.color) for d in a.data))
        print("VCOL", a.name, a.domain, len(vals), vals[:6])
