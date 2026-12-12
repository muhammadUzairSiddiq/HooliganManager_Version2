"""Review renders for the A5-A8 area pieces (WP4d), made from the exported FBX files.

Run headless from the project root:
  "D:/Tools/Blender/blender-5.3.1-windows-x64/blender.exe" -b --factory-startup \
      --python Tools/Blender/NewCity/areas_a5_a8/render_a5_a8.py -- [--shots a,b] [--res 1672x941]
      [--samples 64] [--fbx DIR] [--out DIR]

Output: Artifacts/NewCity/Art/areas_a5_a8/. Blender axes: a building's front faces +y and it extends to
-x/-y from its pivot; freestanding pieces are centred on theirs (see buildings/render_review.py).
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
BLD = os.path.abspath(os.path.join(HERE, "..", "buildings"))
for p in (HERE, BLD):
    if p not in sys.path:
        sys.path.insert(0, p)

import bpy  # noqa: E402

import render_review as rr  # noqa: E402

ROOT = rr.ROOT
MODELS = os.path.join(ROOT, "Assets", "NewCity", "Art", "Models")
rr.FBX = rr.arg("--fbx", os.path.join(MODELS, "Areas_A5_A8"))
rr.EXTRA_FBX += [os.path.join(MODELS, k) for k in ("Buildings", "Station", "Props", "Nature", "Vehicles")]
rr.OUT = rr.arg("--out", os.path.join(ROOT, "Artifacts", "NewCity", "Art", "areas_a5_a8"))
SHOTS = rr.SHOTS


def materials(dusk):
    mats = rr.make_materials(dusk)
    mats["M_Cobble"] = rr._brick("M_Cobble", (0.25, 0.24, 0.22), (0.33, 0.31, 0.28), (0.18, 0.17, 0.16), bw=0.14,
                                 rh=0.11, mortar_w=0.012, rough=0.8, bump=0.6)
    mats["M_Sand"] = rr._plain("M_Sand", (0.62, 0.52, 0.36), rough=0.95, noise=(0.85, 1.0), scale=6)
    mats["Water"] = rr._plain("Water", (0.02, 0.06, 0.08), rough=0.08, noise=(0.9, 1.0), scale=0.5)
    # the shared preview emissive ignores vertex colour; tint it (lamp colours live in vertex RGB)
    mat = mats["M_Emissive_Lights"]
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    va = nt.nodes.new("ShaderNodeVertexColor")
    nt.links.new(va.outputs["Color"], bsdf.inputs["Emission Color"])
    nt.links.new(va.outputs["Color"], bsdf.inputs["Base Color"])
    return mats


def row(mats, names, x0, y, step, rot=0, lod=1, z=0.0):
    x = x0
    for nm, w in names:
        rr.place(nm, mats, x + (w if rot == 0 else 0.0), y, rot, lod, z)
        x += w + step


# ---------------------------------------------------------------- area scenes (lod 1 = what the game camera shows)

def north_end(mats, lod):
    rr.streets(mats, [(-60.0, 60.0, 2.0, 10.0, True), (-36.0, -28.0, -60.0, 2.0, False)],
               [(-60.0, -36.0, -3.0, 2.0), (-28.0, 60.0, -3.0, 2.0), (-60.0, 60.0, 10.0, 13.0)])
    rr.box(mats["M_Grass"], -27.5, 30.0, -24.0, -3.0, 0.0, 0.03)
    rr.place("NorthEnd_EstateBlock_4S", mats, 24.0, -4.6, 0, lod)
    rr.place("NorthEnd_Garages_W15", mats, -38.0, -3.0, 0, lod)
    rr.place("NorthEnd_TowerBlock_12S", mats, 12.0, -30.0, 0, lod)
    rr.place("Pub_NorthEnd", mats, -40.0, 13.0, 180, lod)
    terr = ["Terrace_2S_W5_Plain", "Terrace_2S_W5_Render", "Terrace_2S_W5_Plain", "Terrace_2S_W5_Render"]
    for k in range(18):
        rr.place(terr[k % 4], mats, -28.0 + k * 5.0, 13.0, 180, lod)
    rr.place("CornerShop_Chippy_L", mats, -50.0, -3.0, 0, lod)


def east_docks(mats, lod):
    rr.box(mats["M_Asphalt"], -120, 120, -120, 0.0, -0.05, 0.0)
    rr.box(mats["Water"], -120, 120, 0.0, 120, -2.6, -2.5)
    for k in range(-6, 7):
        rr.place("Docks_QuayEdge_W10", mats, k * 10.0, 0.0, 0, lod)
    rr.place("Docks_Crane", mats, -6.0, -6.0, 0, lod)
    rr.place("Docks_Crane", mats, 30.0, -6.0, 0, lod)
    for k in range(-5, 6):
        rr.place("Station_RailStraight_10m", mats, k * 10.0, -16.0, 0, 1)
    rr.place("Docks_Warehouse_Brick", mats, 52.0, -24.0, 0, lod)
    rr.place("Docks_Shed_Steel", mats, -14.0, -26.0, 0, lod)
    rr.place("Pub_Docks", mats, -48.0, -24.0, 0, lod)
    cols = ["Container_40ft_Blue", "Container_40ft_Grey", "Container_40ft_Orange", "Container_20ft_Red",
            "Container_20ft_Green", "Container_20ft_Blue"]
    k = 0
    for r in range(3):
        for c in range(2):
            for s in range(3 - r % 2 - c):
                nm = cols[(k * 7 + r + s) % len(cols)]
                k += 1
                x = 4.0 + c * 13.0 + (3.0 if "20ft" in nm else 0.0)
                rr.place(nm, mats, x, -24.0 - r * 3.0, 0, lod, z=s * 2.6)


def old_town(mats, lod):
    rr.box(mats["M_Cobble"], -120, 120, -120, 120, -0.05, 0.0)
    rr.place("OldTown_MarketCross", mats, 0.0, 0.0, 0, lod)
    north = [("OldTown_House_Timber_W5_Gable", 5.0), ("OldTown_House_Timber_W6_Eaves", 6.0),
             ("OldTown_Archway_W6", 6.0), ("OldTown_House_Timber_W4_Gable", 4.0),
             ("OldTown_House_Timber_W5_Eaves", 5.0), ("OldTown_House_Timber_W5_Gable", 5.0),
             ("OldTown_House_Timber_W4_Gable", 4.0), ("OldTown_House_Timber_W6_Eaves", 6.0)]
    row(mats, north, -22.0, -13.0, 0.0, 0, lod)
    south = [("OldTown_House_Timber_W6_Eaves", 6.0), ("OldTown_House_Timber_W4_Gable", 4.0),
             ("OldTown_House_Timber_W5_Eaves", 5.0), ("OldTown_House_Timber_W5_Gable", 5.0),
             ("OldTown_House_Timber_W6_Eaves", 6.0), ("OldTown_House_Timber_W4_Gable", 4.0)]
    row(mats, south, -18.0, 14.0, 0.0, 180, lod)
    rr.place("Church_StMarys", mats, 58.0, -12.0, 0, lod)


WHEEL_X, WHEEL_Y = -26.0, -6.0


def seafront(mats, lod):
    rr.box(mats["M_Pavement"], -120, 120, -12.0, 0.0, -0.05, 0.0)
    rr.box(mats["M_Asphalt"], -120, 120, -22.0, -12.0, -0.05, 0.0)
    rr.box(mats["M_Pavement"], -120, 120, -120.0, -22.0, -0.05, 0.15)
    rr.box(mats["M_Sand"], -120, 120, 0.0, 120.0, -3.1, -3.0)
    rr.box(mats["Water"], -120, 120, 34.0, 120.0, -3.2, -2.96)
    for k in range(-6, 7):
        rr.place("Seafront_Promenade_Steps_W10" if k == 1 else "Seafront_Promenade_W10", mats, k * 10.0, 0.0, 0, lod)
    rr.place("Seafront_BigWheel_Frame", mats, WHEEL_X, WHEEL_Y, 0, lod)
    rot = rr.place("Seafront_BigWheel_Rotor", mats, WHEEL_X, WHEEL_Y, 0, lod, z=19.0)
    rot.rotation_euler = (0.0, math.radians(7.0), 0.0)
    for k in range(16):
        a = math.radians(7.0) + 2 * math.pi * k / 16
        rr.place(f"Seafront_BigWheel_Gondola_{'ABCD'[k % 4]}", mats, WHEEL_X + 15.0 * math.cos(a), WHEEL_Y, 0,
                 min(lod, 1), z=19.0 + 15.0 * math.sin(a))
    rr.place("Seafront_Arcade_W16", mats, 22.0, -24.0, 0, lod)
    rr.place("CornerShop_Chippy_L", mats, 4.0, -24.0, 0, lod)
    for k, nm in enumerate(["Terrace_3S_W5_Render", "Terrace_3S_W5_Bay", "Terrace_3S_W5_Render", "Terrace_3S_W6_Bay"]):
        rr.place(nm, mats, -9.0 - k * 5.5, -24.0, 0, lod)
    rr.place("Seafront_BeachBar", mats, 6.0, -3.0, 0, lod)
    rr.place("Seafront_BeachHuts_Row5", mats, 52.0, 6.0, 0, lod, z=-3.0)
    rr.place("Seafront_LifeguardHut", mats, 14.0, 18.0, 0, lod, z=-3.0)
    for x in (-8.0, 30.0):
        rr.place("Seafront_Groyne_12m", mats, x, 1.5, 0, lod, z=-3.0)


SCENES = {"north_end": north_end, "east_docks": east_docks, "old_town": old_town, "seafront": seafront}


def shot(scene, name, focus, pitch, yaw, dist, dusk=False, lod=1, sun_az=210.0):
    rr.clear()
    mats = materials(dusk)
    SCENES[scene](mats, lod)
    rr.lights(dusk, sun_az=sun_az)
    rr.camera(focus, pitch=pitch, yaw=yaw, dist=dist, fov=35.0)
    rr.setup_render(dusk)
    rr.render(name)


def _extent(name, mats):
    me = rr.load(name, mats)[0]
    xs = [v.co.x for v in me.vertices]
    ys = [v.co.y for v in me.vertices]
    return min(xs), max(xs), min(ys), max(ys), min(v.co.z for v in me.vertices)


def sheet(name, rows, yaw=180.0, pitch=45.0):
    rr.clear()
    mats = materials(False)
    rr.box(mats["M_Pavement"], -400, 400, -400, 400, -0.02, 0.0)
    y = 0.0
    xs_all, ys_all = [], []
    for r in rows:
        x = 0.0
        depth = 0.0
        for nm in r:
            x0, x1, y0, y1, z0 = _extent(nm, mats)
            rr.place(nm, mats, x - x0, y - y1, 0, 0, z=-z0)
            xs_all += [x, x + (x1 - x0)]
            ys_all += [y, y - (y1 - y0)]
            rr.label(nm, x + (x1 - x0) / 2, y + 2.5, 0.05, mats, size=1.1, rot=(0, 0, 180))
            x += max((x1 - x0) + 6.0, len(nm) * 0.68 + 2.0)
            depth = max(depth, y1 - y0)
        y -= depth + 9.0
    cx, cy = (min(xs_all) + max(xs_all)) / 2, (min(ys_all) + max(ys_all)) / 2
    span = max(max(xs_all) - min(xs_all), max(ys_all) - min(ys_all))
    rr.lights(False, sun_az=200.0)
    rr.camera((cx, cy - 3.0, 4.0), pitch=pitch, yaw=yaw, dist=span * 1.15 + 20.0, fov=35.0)
    rr.setup_render(False)
    rr.render(name)


SHEETS = {
    "sheet_a6_north_end": [["NorthEnd_EstateBlock_4S", "NorthEnd_TowerBlock_12S"], ["Pub_NorthEnd", "NorthEnd_Garages_W15"]],
    "sheet_a7_east_docks": [["Docks_Warehouse_Brick", "Docks_Crane", "Pub_Docks"],
                            ["Docks_Shed_Steel", "Docks_QuayEdge_W10"],
                            ["Container_40ft_Blue", "Container_40ft_Grey", "Container_40ft_Orange", "Container_20ft_Red",
                             "Container_20ft_Green", "Container_20ft_Blue"]],
    "sheet_a8_old_town": [["OldTown_House_Timber_W5_Gable", "OldTown_House_Timber_W6_Eaves", "OldTown_Archway_W6",
                           "OldTown_House_Timber_W4_Gable", "OldTown_House_Timber_W5_Eaves"], ["OldTown_MarketCross"]],
    "sheet_a5_seafront": [["Seafront_Arcade_W16", "Seafront_BigWheel_Frame", "Seafront_BigWheel_Rotor"],
                          ["Seafront_BeachHuts_Row5", "Seafront_LifeguardHut", "Seafront_BeachBar",
                           "Seafront_BigWheel_Gondola_A", "Seafront_BigWheel_Gondola_B"],
                          ["Seafront_Promenade_W10", "Seafront_Promenade_Steps_W10", "Seafront_Groyne_12m"]],
}

ALL = {k: (lambda k=k, v=v: sheet(k, v)) for k, v in SHEETS.items()}
ALL.update({
    # game camera: 50 degree pitch, 35 degree FOV, 60 m (LOD1, as the game shows it)
    "a6_game_day": lambda: shot("north_end", "a6_game_day", (-2.0, -4.0, 3.0), 50.0, 200.0, 62.0),
    "a7_game_day": lambda: shot("east_docks", "a7_game_day", (6.0, -14.0, 3.0), 50.0, 200.0, 66.0),
    "a8_game_day": lambda: shot("old_town", "a8_game_day", (0.0, -2.0, 3.0), 50.0, 200.0, 62.0),
    "a5_game_day": lambda: shot("seafront", "a5_game_day", (-4.0, -6.0, 3.0), 50.0, 195.0, 66.0),
    "a5_game_dusk": lambda: shot("seafront", "a5_game_dusk", (-4.0, -6.0, 3.0), 50.0, 195.0, 66.0, dusk=True),
    "a7_game_dusk": lambda: shot("east_docks", "a7_game_dusk", (6.0, -14.0, 3.0), 50.0, 200.0, 66.0, dusk=True),
    # wide views with the landmark (overview from further out)
    "a6_overview": lambda: shot("north_end", "a6_overview", (-2.0, -12.0, 8.0), 35.0, 205.0, 105.0),
    "a7_overview": lambda: shot("east_docks", "a7_overview", (6.0, -10.0, 8.0), 30.0, 200.0, 115.0),
    "a5_overview": lambda: shot("seafront", "a5_overview", (-6.0, -8.0, 8.0), 22.0, 190.0, 105.0),
    # close 3/4 views (LOD0)
    "a8_close": lambda: shot("old_town", "a8_close", (-6.0, -10.0, 4.0), 16.0, 205.0, 34.0, lod=0),
    "a6_close": lambda: shot("north_end", "a6_close", (6.0, -6.0, 4.0), 18.0, 215.0, 38.0, lod=0),
    "a5_close": lambda: shot("seafront", "a5_close", (8.0, -12.0, 4.0), 20.0, 200.0, 40.0, lod=0),
    "a7_close": lambda: shot("east_docks", "a7_close", (-26.0, -24.0, 5.0), 18.0, 200.0, 48.0, lod=0),
})

os.makedirs(rr.OUT, exist_ok=True)
for key, fn in ALL.items():
    if SHOTS and key not in SHOTS:
        continue
    fn()
