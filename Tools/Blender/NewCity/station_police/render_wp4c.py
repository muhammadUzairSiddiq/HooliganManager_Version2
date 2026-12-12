"""Review renders for the station and police station kits (WP4c), made from the exported FBX files.

Run headless from the project root:
  "D:/Tools/Blender/blender-5.3.1-windows-x64/blender.exe" -b --factory-startup \
      --python Tools/Blender/NewCity/station_police/render_wp4c.py -- [--shots a,b] [--res 1672x941]
      [--samples 64] [--fbx DIR] [--out DIR]

Station shots go to Artifacts/NewCity/Art/station/, police shots to .../policestation/.
Blender axes: a module's front faces +y and it extends to -x/-y from its pivot (see render_review.py).
Station yard: building on the forecourt (y > 0), platform 1 against its back wall, tracks 1 and 2
(y = -17.45 / -21.45), platform 2, level crossing on Station Road (x 20..30), buffer stop on track 2.
Police: station facing the Civic Square (y > 0), walled yard behind with van bays, stables, gate.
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
ART = os.path.join(ROOT, "Artifacts", "NewCity", "Art")
rr.FBX = rr.arg("--fbx", os.path.join(MODELS, "Station"))
rr.EXTRA_FBX += [os.path.join(MODELS, "Station"), os.path.join(MODELS, "PoliceStation"),
                 os.path.join(MODELS, "Buildings")]
SHOTS = rr.SHOTS
OUT_OVERRIDE = rr.arg("--out", None)


def outdir(kit):
    rr.OUT = OUT_OVERRIDE or os.path.join(ART, kit)
    os.makedirs(rr.OUT, exist_ok=True)
TERR = ["Terrace_2S_W5_Plain", "Terrace_2S_W5_Bay", "Terrace_2S_W5_Render"]

T1, T2 = -17.45, -21.45   # track centrelines
P1, P2 = -11.0, -27.9     # platform 1 back edge, platform 2 back edge
XC = 30.0                 # level crossing pivot (road x 20..30)


def station(mats, lod):
    rr.streets(mats, [(20.0, 30.0, -70.0, 40.0, False), (-90.0, 60.0, 15.0, 22.0, True)],
               [(-50.0, 20.0, 0.0, 15.0), (-90.0, 60.0, 22.0, 26.0), (30.0, 33.0, -12.0, 15.0)])
    rr.box(mats["M_Grass"], -90.0, 20.0, -60.0, -28.0, -0.02, 0.01)
    p = min(lod, 1)
    rr.place("Station_Building", mats, 0.0, 0.0, 0, lod)
    for x in (10.0, 0.0, -10.0, -20.0, -30.0):
        rr.place("Station_Platform_W10", mats, x, P1, 0, lod)
    for x in (-40.0, -30.0, -20.0, -10.0, 0.0):
        rr.place("Station_Platform_W10", mats, x, P2, 180, lod)
    rr.place("Station_PlatformRamp", mats, -40.0, P1, 0, lod)
    rr.place("Station_PlatformRamp_R", mats, 10.0, P1, 0, lod)
    rr.place("Station_PlatformRamp", mats, 10.0, P2, 180, lod)
    rr.place("Station_PlatformRamp_R", mats, -40.0, P2, 180, lod)
    for x in (0.0, -10.0, -20.0):
        rr.place("Station_PlatformCanopy_W10", mats, x, P1, 0, lod, z=0.9)
    for x in (-30.0, -20.0):
        rr.place("Station_PlatformCanopy_W10", mats, x, P2, 180, lod, z=0.9)
    rr.place("Station_NameBoard", mats, -34.0, -14.6, 180, p, z=0.9)
    rr.place("Station_NameBoard", mats, -6.0, -24.3, 0, p, z=0.9)
    rr.place("Station_LevelCrossing", mats, XC, T1, 0, lod)
    rr.place("Station_CrossingBarrierArm", mats, XC + 0.7, T1 + 3.0, 0, p, z=1.0)
    rr.place("Station_CrossingBarrierArm", mats, XC - 10.7, T1 - 7.0, 180, p, z=1.0)
    for x in range(20, -60, -10):
        rr.place("Station_RailStraight_10m", mats, float(x), T1, 0, lod)
    for x in range(20, -50, -10):
        rr.place("Station_RailStraight_10m", mats, float(x), T2, 0, lod)
    for x in (50.0, 40.0):
        for t in (T1, T2):
            rr.place("Station_RailStraight_10m", mats, x, t, 0, lod)
    rr.place("Station_RailCurve_R60_15deg", mats, -60.0, T1, 0, lod)
    rr.place("Station_BufferStop", mats, -54.0, T2, 180, lod)
    for k in range(18):
        rr.place(TERR[k % 3], mats, -85.0 + k * 5.0, 26.0, 180, 1)


def police(mats, lod):
    rr.streets(mats, [(-60.0, 50.0, 4.0, 12.0, True), (12.0, 20.0, -60.0, 4.0, False)],
               [(-60.0, 50.0, 0.0, 4.0), (-60.0, 50.0, 12.0, 40.0), (10.0, 12.0, -60.0, 0.0)])
    rr.box(mats["M_Concrete"], -30.0, 10.0, -42.0, -12.0, -0.02, 0.005)
    p = min(lod, 1)
    rr.place("PoliceStation_Main", mats, 0.0, 0.0, 0, lod)
    rr.place("PoliceStation_YardWall_W10", mats, -24.0, -12.0, 0, lod)
    rr.place("PoliceStation_YardGate", mats, 10.0, -12.0, 0, lod)
    for y in (-12.0, -22.0, -32.0):
        rr.place("PoliceStation_YardWall_W10", mats, -30.0, y, 90, lod)
    for x in (-30.0, -20.0, -10.0, 0.0):
        rr.place("PoliceStation_YardWall_W10", mats, x, -42.0, 180, lod)
    for y in (-42.0, -32.0, -22.0):
        rr.place("PoliceStation_YardWall_W10", mats, 10.0, y, -90, lod)
    rr.place("PoliceStation_VanBays", mats, 1.8, -33.3, 0, lod)
    rr.place("PoliceStation_Stables", mats, -22.9, -31.0, -90, lod)
    for k in range(20):
        rr.place(TERR[k % 3], mats, -55.0 + k * 5.0, 40.0, 180, 1)
    del p


def tint_lights(mats):
    """The shared preview emissive ignores vertex colour; tint it here so the blue police lamp and
    the red crossing lamps read in these renders (the kit stores lamp colours in vertex RGB)."""
    mat = mats["M_Emissive_Lights"]
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    va = nt.nodes.new("ShaderNodeVertexColor")
    mul = nt.nodes.new("ShaderNodeVectorMath")
    mul.operation = "MULTIPLY"
    mul.inputs[1].default_value = (1.0, 0.86, 0.66)
    nt.links.new(va.outputs["Color"], mul.inputs[0])
    nt.links.new(mul.outputs["Vector"], bsdf.inputs["Emission Color"])
    nt.links.new(mul.outputs["Vector"], bsdf.inputs["Base Color"])
    return mats


def shot(kit, name, focus, pitch_deg, yaw, dist, dusk=False, lod=0):
    rr.clear()
    mats = tint_lights(rr.make_materials(dusk))
    (station if kit == "station" else police)(mats, lod)
    rr.lights(dusk, sun_az=210.0)
    rr.camera(focus, pitch=pitch_deg, yaw=yaw, dist=dist, fov=35.0)
    rr.setup_render(dusk)
    outdir("station" if kit == "station" else "policestation")
    rr.render(name)


def _extent(name, mats):
    me = rr.load(name, mats)[0]
    xs = [v.co.x for v in me.vertices]
    ys = [v.co.y for v in me.vertices]
    return min(xs), max(xs), min(ys), max(ys)


def sheet(kit, rows, yaw=180.0, pitch=52.0):
    rr.clear()
    mats = tint_lights(rr.make_materials(False))
    rr.box(mats["M_Pavement"], -300, 300, -300, 300, -0.02, 0.0)
    y = 0.0
    xmax = 0.0
    xs_all, ys_all = [], []
    for row in rows:
        x = 0.0
        depth = 0.0
        for name in row:
            x0, x1, y0, y1 = _extent(name, mats)
            rr.place(name, mats, x - x0, y - y1, 0, 0)
            xs_all += [x, x + (x1 - x0)]
            ys_all += [y, y - (y1 - y0)]
            rr.label(name, x + (x1 - x0) / 2, y + 2.5, 0.05, mats, size=1.1, rot=(0, 0, 180))
            x += (x1 - x0) + 6.0
            depth = max(depth, y1 - y0)
        xmax = max(xmax, x)
        y -= depth + 9.0
    cx, cy = (min(xs_all) + max(xs_all)) / 2, (min(ys_all) + max(ys_all)) / 2
    span = max(max(xs_all) - min(xs_all), max(ys_all) - min(ys_all))
    rr.lights(False, sun_az=200.0)
    rr.camera((cx, cy - 3.0, 3.0), pitch=pitch, yaw=yaw, dist=span * 1.2 + 16.0, fov=35.0)
    rr.setup_render(False)
    outdir(kit)
    rr.render("sheet_" + kit)


def lod_compare():
    rr.clear()
    mats = tint_lights(rr.make_materials(False))
    rr.box(mats["M_Pavement"], -300, 300, -300, 300, -0.02, 0.0)
    for k in range(3):
        rr.place("Station_Building", mats, k * 40.0, 0.0, 0, k)
        rr.place("PoliceStation_Main", mats, k * 40.0 - 3.0, -26.0, 0, k)
        rr.place("PoliceStation_Stables", mats, k * 40.0 - 4.0, -46.0, 0, k)
        rr.label(f"LOD{k}", k * 40.0 - 15.0, 6.0, 0.05, mats, size=2.0, rot=(0, 0, 180))
    rr.lights(False, sun_az=200.0)
    rr.camera((25.0, -19.0, 4.0), pitch=40.0, yaw=200.0, dist=128.0, fov=35.0)
    rr.setup_render(False)
    for kit in ("station", "policestation"):
        outdir(kit)
        rr.render("lod_compare_" + kit)


SHEET_STATION = [["Station_Building", "Station_LevelCrossing"],
                 ["Station_Platform_W10", "Station_PlatformRamp", "Station_PlatformCanopy_W10", "Station_NameBoard",
                  "Station_CrossingBarrierArm"],
                 ["Station_RailStraight_10m", "Station_RailCurve_R60_15deg", "Station_BufferStop"]]
SHEET_POLICE = [["PoliceStation_Main", "PoliceStation_Stables"],
                ["PoliceStation_VanBays", "PoliceStation_YardGate", "PoliceStation_YardWall_W10"]]

ALL = {
    # game camera: 50 degree pitch, 35 degree FOV, 60 m
    "station_game_day": lambda: shot("station", "station_game_day", (-12.0, -8.0, 4.0), 50.0, 200.0, 62.0),
    "station_game_dusk": lambda: shot("station", "station_game_dusk", (-12.0, -8.0, 4.0), 50.0, 200.0, 62.0,
                                      dusk=True),
    "station_overview": lambda: shot("station", "station_overview", (-10.0, -14.0, 2.0), 45.0, 150.0, 125.0, lod=1),
    "platforms_close": lambda: shot("station", "platforms_close", (-14.0, -18.0, 2.5), 14.0, 70.0, 42.0),
    "crossing_close": lambda: shot("station", "crossing_close", (24.0, -19.0, 1.5), 24.0, 205.0, 30.0),
    "tower_close": lambda: shot("station", "tower_close", (-15.0, 0.0, 8.0), 14.0, 190.0, 42.0),
    "police_game_day": lambda: shot("police", "police_game_day", (-10.0, -18.0, 3.0), 50.0, 210.0, 70.0),
    "police_game_dusk": lambda: shot("police", "police_game_dusk", (-10.0, -18.0, 3.0), 50.0, 210.0, 70.0,
                                     dusk=True),
    "police_front_close": lambda: shot("police", "police_front_close", (-12.0, 0.0, 6.0), 12.0, 195.0, 40.0),
    "police_rear": lambda: shot("police", "police_rear", (-12.0, -12.0, 4.0), 15.0, 15.0, 34.0),
    "police_yard_close": lambda: shot("police", "police_yard_close", (-12.0, -28.0, 2.0), 30.0, 120.0, 42.0),
    "sheet_station": lambda: sheet("station", SHEET_STATION),
    "sheet_policestation": lambda: sheet("policestation", SHEET_POLICE),
    "lod_compare": lod_compare,
}

for key, fn in ALL.items():
    if SHOTS and key not in SHOTS:
        continue
    fn()
