"""Builds low-poly Matchday police props and exports them as FBX for Unity.

Run headless (no MCP needed):
  blender.exe --background --factory-startup --python Tools/Blender/build_matchday_props.py -- <project root>

Output: Assets/Resources/HooliganProps/<Name>.fbx
Conventions: metres, origin at ground centre, width along X, faces +Z in Unity.
Material names match runtime lookups in CordonBarrier.cs (Steel, PoliceBlue,
ReflectiveWhite, RubberBase, LampAmber) so Unity can swap in shared URP materials.
"""
import math
import os
import sys

import bpy

ROOT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else os.getcwd()
OUT = os.path.join(ROOT, "Assets", "Resources", "HooliganProps")
os.makedirs(OUT, exist_ok=True)

COLORS = {
    "Steel": (0.62, 0.65, 0.68, 1),
    "PoliceBlue": (0.05, 0.18, 0.62, 1),
    "ReflectiveWhite": (0.95, 0.95, 0.93, 1),
    "RubberBase": (0.08, 0.08, 0.09, 1),
    "LampAmber": (1.0, 0.55, 0.05, 1),
    # Matchday dressing palette (same names are tinted at runtime by MatchdayDressing.cs).
    "SafetyOrange": (1.0, 0.36, 0.04, 1),
    "ClubGreen": (0.10, 0.48, 0.20, 1),
    "ClubWhite": (0.92, 0.93, 0.90, 1),
    "RivalRed": (0.72, 0.08, 0.08, 1),
    "VanCream": (0.93, 0.86, 0.66, 1),
    "Glass": (0.20, 0.28, 0.34, 1),
    "DarkPlastic": (0.13, 0.15, 0.14, 1),
    "Wood": (0.45, 0.30, 0.17, 1),
    "Canvas": (0.95, 0.80, 0.18, 1),
}


def reset():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete()
    for block in (bpy.data.meshes, bpy.data.materials):
        for item in list(block):
            block.remove(item)


def material(name):
    mat = bpy.data.materials.get(name)
    if mat:
        return mat
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = COLORS[name]
    bsdf.inputs["Metallic"].default_value = 0.6 if name == "Steel" else 0.0
    bsdf.inputs["Roughness"].default_value = 0.45
    mat.diffuse_color = COLORS[name]
    return mat


def box(name, location, size, mat):
    bpy.ops.mesh.primitive_cube_add(size=1, location=location)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = size
    obj.data.materials.append(material(mat))
    return obj


def bar(name, a, b, radius, mat, vertices=6):
    """Cylinder between two points (Blender coordinates, Z up)."""
    ax, ay, az = a
    bx, by, bz = b
    dx, dy, dz = bx - ax, by - ay, bz - az
    length = math.sqrt(dx * dx + dy * dy + dz * dz)
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices, radius=radius, depth=length,
                                        location=((ax + bx) / 2, (ay + by) / 2, (az + bz) / 2))
    obj = bpy.context.active_object
    obj.name = name
    obj.rotation_euler = (math.acos(dz / length), 0, math.atan2(dy, dx) + math.pi / 2) if length else (0, 0, 0)
    # acos tilt around X then yaw: re-orient precisely using a track constraint-free approach
    obj.rotation_mode = "QUATERNION"
    from mathutils import Vector
    obj.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(Vector((dx, dy, dz)).normalized())
    obj.data.materials.append(material(mat))
    return obj


def join_and_export(name):
    bpy.ops.object.select_all(action="SELECT")
    bpy.context.view_layer.objects.active = bpy.context.selected_objects[0]
    bpy.ops.object.join()
    obj = bpy.context.active_object
    obj.name = name
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    bpy.ops.object.shade_flat()
    path = os.path.join(OUT, name + ".fbx")
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_unit_scale=True,
                             apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=True,
                             axis_forward="-Z", axis_up="Y", object_types={"MESH"},
                             mesh_smooth_type="FACE", add_leaf_bones=False)
    tris = sum(len(p.vertices) - 2 for p in obj.data.polygons)
    print(f"EXPORTED {name}: {path} ({tris} tris)")
    log = os.path.join(ROOT, "Artifacts", "Props", "prop-triangles.txt")
    os.makedirs(os.path.dirname(log), exist_ok=True)
    with open(log, "a", encoding="utf-8") as f:
        f.write(f"{name}\t{tris} tris\t{len(obj.data.materials)} materials\n")


def crowd_barrier():
    """Steel 'bike-rack' crowd-control barrier with a POLICE panel, 2.4 m x 1.1 m."""
    reset()
    w, h = 2.4, 1.1
    for side in (-1, 1):
        x = side * (w / 2 - 0.05)
        bar("Post", (x, 0, 0.12), (x, 0, h), 0.03, "Steel")
        box("Foot", (x, 0, 0.02), (0.08, 0.7, 0.04), "Steel")
        bar("FootBrace", (x, -0.3, 0.04), (x, 0, 0.35), 0.015, "Steel")
        bar("FootBrace", (x, 0.3, 0.04), (x, 0, 0.35), 0.015, "Steel")
    bar("TopRail", (-w / 2, 0, h), (w / 2, 0, h), 0.03, "Steel")
    bar("BottomRail", (-w / 2, 0, 0.2), (w / 2, 0, 0.2), 0.025, "Steel")
    for i in range(1, 14):
        x = -w / 2 + i * w / 14
        bar("Picket", (x, 0, 0.2), (x, 0, h), 0.012, "Steel", vertices=4)
    box("PolicePanel", (0, 0.025, 0.72), (1.3, 0.02, 0.32), "PoliceBlue")
    for i in range(6):
        box("ReflectiveCheck", (-0.55 + i * 0.22, 0.04, 0.72 + (0.08 if i % 2 else -0.08)), (0.2, 0.01, 0.15), "ReflectiveWhite")
    join_and_export("PoliceCrowdBarrier")


def roadblock():
    """Police A-frame road block with blue/white boards and an amber lamp, 3 m wide."""
    reset()
    w = 3.0
    for side in (-1, 1):
        x = side * (w / 2 - 0.2)
        bar("LegFront", (x, -0.35, 0), (x, 0, 1.0), 0.035, "RubberBase")
        bar("LegBack", (x, 0.35, 0), (x, 0, 1.0), 0.035, "RubberBase")
        box("Weight", (x, 0, 0.06), (0.35, 0.8, 0.12), "RubberBase")
    for row, z in enumerate((0.55, 0.88)):
        stripes = 8
        for i in range(stripes):
            x = -w / 2 + (i + 0.5) * w / stripes
            box("Board", (x, -0.04, z), (w / stripes, 0.03, 0.22), "PoliceBlue" if (i + row) % 2 == 0 else "ReflectiveWhite")
    box("LampBase", (w / 2 - 0.25, 0, 1.05), (0.14, 0.14, 0.08), "RubberBase")
    bpy.ops.mesh.primitive_uv_sphere_add(segments=8, ring_count=5, radius=0.09, location=(w / 2 - 0.25, 0, 1.16))
    bpy.context.active_object.data.materials.append(material("LampAmber"))
    join_and_export("PoliceRoadblock")


def barrier_stack():
    """Four crowd barriers lying flat: the load a van crew unloads at a closure."""
    reset()
    for layer in range(4):
        z = 0.06 + layer * 0.09
        box("StackedRail", (0, 0, z), (2.4, 0.06, 0.05), "Steel")
        box("StackedRail", (0, 0.9, z), (2.4, 0.06, 0.05), "Steel")
        for i in range(8):
            x = -1.1 + i * 0.31
            box("StackedPicket", (x, 0.45, z), (0.03, 0.9, 0.03), "Steel")
        box("StackedPanel", (0, 0.5, z + 0.03), (1.2, 0.3, 0.015), "PoliceBlue")
    join_and_export("PoliceBarrierStack")


def cyl(name, location, radius, depth, mat, vertices=8, radius2=None):
    if radius2 is None:
        bpy.ops.mesh.primitive_cylinder_add(vertices=vertices, radius=radius, depth=depth, location=location)
    else:
        bpy.ops.mesh.primitive_cone_add(vertices=vertices, radius1=radius, radius2=radius2, depth=depth, location=location)
    obj = bpy.context.active_object
    obj.name = name
    obj.data.materials.append(material(mat))
    return obj


def traffic_cone():
    """Road cone, 0.75 m. ~60 tris."""
    reset()
    box("ConeBase", (0, 0, 0.02), (0.42, 0.42, 0.04), "DarkPlastic")
    cyl("ConeLow", (0, 0, 0.24), 0.17, 0.40, "SafetyOrange", 8, 0.09)
    cyl("ConeBand", (0, 0, 0.50), 0.09, 0.12, "ReflectiveWhite", 8, 0.07)
    cyl("ConeTop", (0, 0, 0.65), 0.07, 0.18, "SafetyOrange", 8, 0.02)
    join_and_export("MatchdayTrafficCone")


def water_barrier():
    """Red/white plastic water-filled road barrier, 1.5 m. ~40 tris."""
    reset()
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0, 0.4))
    obj = bpy.context.active_object
    obj.name = "WaterBody"
    obj.scale = (1.5, 0.5, 0.8)
    bpy.ops.object.transform_apply(scale=True)
    for v in obj.data.vertices:  # taper the top like a Jersey barrier
        if v.co.z > 0.5:
            v.co.y *= 0.45
    obj.data.materials.append(material("RivalRed"))
    box("WhiteStripe", (0, 0, 0.58), (1.52, 0.30, 0.12), "ReflectiveWhite")
    join_and_export("MatchdayWaterBarrier")


def bunting():
    """Two poles with a sagging line of club pennants, 6 m span. ~200 tris."""
    reset()
    span, height = 6.0, 3.6
    for side in (-1, 1):
        cyl("Pole", (side * span / 2, 0, height / 2), 0.05, height, "Steel", 6)
        box("PoleFoot", (side * span / 2, 0, 0.05), (0.4, 0.4, 0.1), "DarkPlastic")
    flags = 12
    for i in range(flags):
        t = (i + 0.5) / flags
        x = -span / 2 + t * span
        sag = 0.55 * (1 - (2 * t - 1) ** 2)
        z = height - 0.15 - sag
        bpy.ops.mesh.primitive_cone_add(vertices=3, radius1=0.22, radius2=0, depth=0.42, location=(x, 0, z - 0.21))
        flag = bpy.context.active_object
        flag.name = "Pennant"
        flag.rotation_euler = (math.pi, 0, 0)
        flag.scale = (1, 0.08, 1)
        flag.data.materials.append(material("ClubGreen" if i % 2 == 0 else "ClubWhite"))
    for i in range(6):
        a = -span / 2 + i * span / 6
        b = a + span / 6
        ta, tb = (a + span / 2) / span, (b + span / 2) / span
        bar("Rope", (a, 0, height - 0.15 - 0.55 * (1 - (2 * ta - 1) ** 2)),
            (b, 0, height - 0.15 - 0.55 * (1 - (2 * tb - 1) ** 2)), 0.012, "DarkPlastic", 4)
    join_and_export("MatchdayBunting")


def merch_stall():
    """Scarf and shirt stall with a striped awning, 2.6 m. ~300 tris."""
    reset()
    box("Counter", (0, 0, 0.5), (2.6, 1.0, 1.0), "Wood")
    box("CounterTop", (0, -0.05, 1.02), (2.7, 1.1, 0.05), "DarkPlastic")
    for side in (-1, 1):
        for depth in (-0.5, 0.5):
            cyl("StallPost", (side * 1.25, depth, 1.25), 0.04, 2.5, "Steel", 6)
    for i in range(6):  # striped awning, pitched to the front
        x = -1.25 + (i + 0.5) * 2.6 / 6
        bpy.ops.mesh.primitive_cube_add(size=1, location=(x, -0.15, 2.45))
        s = bpy.context.active_object
        s.name = "Awning"
        s.scale = (2.6 / 6, 1.6, 0.05)
        s.rotation_euler = (math.radians(-14), 0, 0)
        s.data.materials.append(material("ClubGreen" if i % 2 == 0 else "ClubWhite"))
    box("ScarfRail", (0, -0.52, 2.05), (2.5, 0.04, 0.04), "Steel")
    for i in range(9):
        x = -1.1 + i * 0.275
        box("Scarf", (x, -0.53, 1.62), (0.16, 0.02, 0.8), "ClubGreen" if i % 2 == 0 else "ClubWhite")
        box("ScarfBand", (x, -0.545, 1.62), (0.165, 0.02, 0.12), "ClubWhite" if i % 2 == 0 else "ClubGreen")
    box("SignBoard", (0, 0.5, 2.95), (1.6, 0.05, 0.35), "ClubGreen")
    for x in (-0.7, 0.7):
        cyl("SignPost", (x, 0.5, 2.6), 0.025, 0.45, "Steel", 4)
    join_and_export("MatchdayMerchStall")


def burger_van():
    """Cream catering van with open serving hatch, 4.2 m. ~350 tris."""
    reset()
    box("VanBody", (0, 0, 1.45), (4.2, 2.0, 2.1), "VanCream")
    box("Cab", (1.75, 0, 0.95), (0.9, 1.9, 1.1), "VanCream")
    box("Windscreen", (2.21, 0, 1.15), (0.02, 1.6, 0.55), "Glass")
    box("Hatch", (-0.3, -1.01, 1.65), (2.4, 0.02, 0.9), "DarkPlastic")
    bpy.ops.mesh.primitive_cube_add(size=1, location=(-0.3, -1.35, 2.25))
    flap = bpy.context.active_object
    flap.name = "HatchFlap"
    flap.scale = (2.5, 0.75, 0.05)
    flap.rotation_euler = (math.radians(-20), 0, 0)
    flap.data.materials.append(material("RivalRed"))
    box("ServingShelf", (-0.3, -1.12, 1.18), (2.4, 0.25, 0.05), "Steel")
    box("Skirt", (0, 0, 0.3), (4.2, 2.0, 0.2), "DarkPlastic")
    box("MenuBoard", (1.0, -1.02, 1.75), (0.6, 0.02, 0.7), "DarkPlastic")
    box("Chimney", (-1.6, 0.4, 2.7), (0.18, 0.18, 0.4), "Steel")
    for x in (-1.3, 1.4):
        for y in (-0.95, 0.95):
            bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=0.36, depth=0.22, location=(x, y, 0.36))
            w = bpy.context.active_object
            w.name = "Wheel"
            w.rotation_euler = (math.pi / 2, 0, 0)
            w.data.materials.append(material("RubberBase"))
    join_and_export("MatchdayBurgerVan")


def programme_kiosk():
    """Small programme / ticket kiosk with a roof, 1.6 m. ~150 tris."""
    reset()
    box("KioskBody", (0, 0, 1.0), (1.6, 1.4, 2.0), "ClubGreen")
    box("Window", (0, -0.71, 1.35), (1.2, 0.02, 0.6), "Glass")
    box("Ledge", (0, -0.8, 1.02), (1.3, 0.2, 0.05), "Wood")
    bpy.ops.mesh.primitive_cone_add(vertices=4, radius1=1.25, radius2=0, depth=0.6, location=(0, 0, 2.3))
    roof = bpy.context.active_object
    roof.name = "Roof"
    roof.rotation_euler = (0, 0, math.pi / 4)
    roof.data.materials.append(material("ClubWhite"))
    box("Sign", (0, -0.72, 1.82), (1.3, 0.03, 0.25), "ClubWhite")
    join_and_export("MatchdayProgrammeKiosk")


def wheelie_bin():
    """Street wheelie bin, 1.05 m. ~80 tris."""
    reset()
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0, 0.52))
    body = bpy.context.active_object
    body.name = "BinBody"
    body.scale = (0.58, 0.72, 0.95)
    bpy.ops.object.transform_apply(scale=True)
    for v in body.data.vertices:
        if v.co.z < 0.3:
            v.co.x *= 0.85
            v.co.y *= 0.85
    body.data.materials.append(material("DarkPlastic"))
    box("Lid", (0, -0.02, 1.02), (0.62, 0.8, 0.06), "ClubGreen")
    for x in (-0.22, 0.22):
        bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=0.1, depth=0.06, location=(x, 0.36, 0.1))
        w = bpy.context.active_object
        w.rotation_euler = (0, math.pi / 2, 0)
        w.data.materials.append(material("RubberBase"))
    join_and_export("MatchdayWheelieBin")


def police_tape():
    """Three posts joined by police tape, 4 m. ~120 tris."""
    reset()
    for i, x in enumerate((-2.0, 0.0, 2.0)):
        cyl("TapePost", (x, 0, 0.5), 0.03, 1.0, "Steel", 6)
        cyl("TapeFoot", (x, 0, 0.03), 0.18, 0.06, "DarkPlastic", 8)
    for a, b in ((-2.0, 0.0), (0.0, 2.0)):
        segs = 4
        for s in range(segs):
            x = a + (s + 0.5) * (b - a) / segs
            box("Tape", (x, 0, 0.92 - 0.04 * math.sin(math.pi * (s + 0.5) / segs)), ((b - a) / segs, 0.01, 0.07),
                "PoliceBlue" if s % 2 == 0 else "ReflectiveWhite")
    join_and_export("MatchdayPoliceTape")


def stadium_sign():
    """Fingerpost sign pointing fans to the ground. ~60 tris."""
    reset()
    cyl("SignPost", (0, 0, 1.4), 0.05, 2.8, "Steel", 6)
    box("SignArrowA", (0.55, 0, 2.5), (1.1, 0.04, 0.32), "ClubGreen")
    bpy.ops.mesh.primitive_cone_add(vertices=3, radius1=0.26, radius2=0, depth=0.04, location=(1.2, 0, 2.5))
    tip = bpy.context.active_object
    tip.rotation_euler = (math.pi / 2, math.pi / 2, 0)
    tip.data.materials.append(material("ClubGreen"))
    box("SignArrowB", (-0.5, 0, 2.05), (1.0, 0.04, 0.28), "ClubWhite")
    join_and_export("MatchdayStadiumSign")


def floodlight():
    """Portable police/event floodlight tower, 4.5 m. ~120 tris."""
    reset()
    box("Trailer", (0, 0, 0.45), (1.6, 1.0, 0.5), "SafetyOrange")
    for y in (-0.55, 0.55):
        bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=0.25, depth=0.15, location=(0, y, 0.25))
        w = bpy.context.active_object
        w.rotation_euler = (math.pi / 2, 0, 0)
        w.data.materials.append(material("RubberBase"))
    cyl("Mast", (0, 0, 2.6), 0.06, 4.0, "Steel", 6)
    box("LampBar", (0, 0, 4.55), (1.2, 0.12, 0.12), "Steel")
    for x in (-0.4, 0.4):
        box("Lamp", (x, -0.1, 4.45), (0.35, 0.12, 0.3), "DarkPlastic")
        box("LampFace", (x, -0.17, 4.45), (0.3, 0.01, 0.25), "LampAmber")
    join_and_export("MatchdayFloodlight")


crowd_barrier()
roadblock()
barrier_stack()
traffic_cone()
water_barrier()
bunting()
merch_stall()
burger_van()
programme_kiosk()
wheelie_bin()
police_tape()
stadium_sign()
floodlight()
print("DONE")
