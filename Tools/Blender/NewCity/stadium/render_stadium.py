"""Review renders for the Riverside Stadium kit (WP4b), made from the exported FBX files.

Run headless from the project root:
  "D:/Tools/Blender/blender-5.3.1-windows-x64/blender.exe" -b --factory-startup \
      --python Tools/Blender/NewCity/stadium/render_stadium.py -- [--shots a,b] [--res 1672x941] [--samples 64]
      [--fbx DIR] [--out DIR]

Shots: stadium_game_day, stadium_game_dusk, stadium_overview, stand_inside, gates_close, sheet_stadium,
lod_compare_stadium (default: all). Reuses the building kit's review helpers and preview materials.
Layout (Blender axes): one quadrant of the ground - a corner at the origin, a run of five bays going -x
(Main Stand, main gate in front), a run of four bays going -y (East Stand), end caps, a floodlight in the
corner, fences, banners, crests, terraces across the street.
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
rr.FBX = rr.arg("--fbx", os.path.join(ROOT, "Assets", "NewCity", "Art", "Models", "Stadium"))
rr.OUT = rr.arg("--out", os.path.join(ROOT, "Artifacts", "NewCity", "Art", "stadium"))
rr.EXTRA_FBX.append(os.path.join(ROOT, "Assets", "NewCity", "Art", "Models", "Buildings"))
SHOTS = rr.SHOTS

D, W = 24.0, 10.0
NF, NS = 5, 4  # bays in the front (-x) and side (-y) runs


def pitch(mats):
    g1 = rr._plain("PitchA", (0.12, 0.32, 0.07), rough=0.9, noise=(0.9, 1.05), scale=6)
    g2 = rr._plain("PitchB", (0.1, 0.27, 0.06), rough=0.9, noise=(0.9, 1.05), scale=6)
    x0, y0 = -D - NF * W - 10, -D - NS * W - 10
    rr.box(mats["M_Grass"], x0, -D, y0, -D, -0.02, 0.0)
    k = 0
    x = -D - 3.0
    while x > x0:
        rr.box(g1 if k % 2 == 0 else g2, x - 6.0, x, y0, -D - 3.0, 0.0, 0.005)
        x -= 6.0
        k += 1
    for (a, b, c, d) in ((-D - 3.0 - 0.06, -D - 3.0 + 0.06, y0, -D - 3.0), (x0, -D - 3.0, -D - 3.06, -D - 2.94)):
        rr.box(mats["LineWhite"], a, b, c, d, 0.0, 0.012)


def stadium(mats, lod):
    rr.streets(mats, [], [(-D - NF * W - 20, 16, 0, 16), (0, 16, -D - NS * W - 20, 0)])
    pitch(mats)
    rr.place("Stadium_StandCorner", mats, 0, 0, 0, lod)
    for k in range(NF):
        rr.place("Stadium_StandBay_W10", mats, -(D + k * W), 0, 0, lod)
    rr.place("Stadium_StandEndCap_R", mats, -(D + NF * W), 0, 0, lod)
    for k in range(NS):
        rr.place("Stadium_StandBay_W10", mats, 0, -(D + (k + 1) * W), -90, lod)
    rr.place("Stadium_StandEndCap_L", mats, 0, -(D + NS * W), -90, lod)
    rr.place("Stadium_Floodlight", mats, -4.0, -4.0, -45, lod)
    # Main gate in front of front-run bays 2-3, north-style turnstiles at bay 5, east gate on the side run
    rr.place("Stadium_Gate_Main", mats, -(D + 1 * W), 5.0, 0, lod)
    rr.place("Stadium_Gate_North", mats, -(D + 4 * W), 4.5, 0, lod)
    rr.place("Stadium_Gate_East", mats, 4.5, -(D + 2 * W), -90, lod)
    rr.place("Stadium_ConcourseWall_W10", mats, -(D + 3 * W), 3.5, 0, lod)
    for k in range(NF + 2):
        rr.place("Stadium_PerimeterFence_W10", mats, -k * W + 4, 13.0, 0, min(lod, 1))
    for k in range(NS + 2):
        rr.place("Stadium_PerimeterFence_W10", mats, 13.0, -k * W - 6, -90, min(lod, 1))
    for u in (2.6, 7.4):
        rr.place("Stadium_BannerHanger", mats, -(D + u), 0.0, 0, min(lod, 1), z=4.9)
        for k in (0, 2, 3):
            rr.place("Stadium_BannerHanger", mats, 0.0, -(D + k * W + u), -90, min(lod, 1), z=4.9)
    for x in (-(D + 1 * W) - 2.0, -(D + 3 * W) + 2.0):
        rr.place("Stadium_CrestPanel", mats, x, 0.0, 0, min(lod, 1), z=12.45)
    for k in range(12):
        rr.place(["Terrace_2S_W5_Plain", "Terrace_2S_W5_Bay", "Terrace_2S_W5_Render"][k % 3], mats,
                 -60 + k * 5.0, 22.0, 180, 1)


def flood_lamp(dusk):
    if not dusk:
        return
    ld = bpy.data.lights.new("flood", "SPOT")
    ld.energy = 1.2e5
    ld.spot_size = math.radians(70)
    ld.color = (1.0, 0.97, 0.9)
    o = bpy.data.objects.new("flood", ld)
    o.location = (-4.0 - 1.0, -4.0 - 1.0, 37.0)
    o.rotation_euler = (math.radians(55), 0, math.radians(135))
    bpy.context.scene.collection.objects.link(o)


def shot(name, focus, pitch_deg, yaw, dist, dusk=False, lod=0):
    rr.clear()
    mats = rr.make_materials(dusk)
    stadium(mats, lod)
    rr.lights(dusk, sun_az=210.0)
    flood_lamp(dusk)
    rr.camera(focus, pitch=pitch_deg, yaw=yaw, dist=dist, fov=35.0)
    rr.setup_render(dusk)
    rr.render(name)


SHEET = [["Stadium_StandBay_W10", "Stadium_StandBay_W5", "Stadium_StandEndCap_L", "Stadium_ConcourseWall_W10",
          "Stadium_PerimeterFence_W10"],
         ["Stadium_Gate_Main", "Stadium_Gate_North", "Stadium_Gate_East", "Stadium_CrestPanel",
          "Stadium_BannerHanger"],
         ["Stadium_StandCorner", "Stadium_Floodlight"]]


def sheet():
    rr.clear()
    mats = rr.make_materials(False)
    rr.box(mats["M_Pavement"], -200, 200, -200, 200, -0.02, 0.0)
    y = 0.0
    for row in SHEET:
        x = 0.0
        for name in row:
            lods = rr.load(name, mats)
            me = lods[0]
            xs = [v.co.x for v in me.vertices]
            w = max(xs) - min(xs)
            rr.place(name, mats, x - min(xs) + 0.0, y, 0, 0)
            rr.label(name, x + w / 2, y + 3.0, 0.05, mats, size=1.2, rot=(0, 0, 0))
            x += w + 6.0
        y -= 34.0
    rr.lights(False, sun_az=200.0)
    rr.camera((45.0, -32.0, 4.0), pitch=42.0, yaw=200.0, dist=135.0, fov=35.0)
    rr.setup_render(False)
    rr.render("sheet_stadium")


def lod_compare():
    rr.clear()
    mats = rr.make_materials(False)
    rr.box(mats["M_Pavement"], -200, 200, -200, 200, -0.02, 0.0)
    for k in range(3):
        rr.place("Stadium_StandBay_W10", mats, k * 16.0, 0.0, 180, k)
        rr.place("Stadium_Floodlight", mats, k * 16.0 + 5.0, -14.0, 180, k)
        rr.label(f"LOD{k}", k * 16.0 + 5.0, 4.0, 0.05, mats, size=1.6, rot=(0, 0, 0))
    rr.lights(False, sun_az=200.0)
    rr.camera((24.0, 2.0, 9.0), pitch=35.0, yaw=200.0, dist=85.0, fov=35.0)
    rr.setup_render(False)
    rr.render("lod_compare_stadium")


ALL = {
    # game camera: 50 degree pitch, 35 degree FOV, 60 m, looking at the Main Stand and gates from the street
    "stadium_game_day": lambda: shot("stadium_game_day", (-38.0, 6.0, 6.0), 50.0, 200.0, 60.0),
    "stadium_game_dusk": lambda: shot("stadium_game_dusk", (-38.0, 6.0, 6.0), 50.0, 200.0, 60.0, dusk=True),
    "stadium_overview": lambda: shot("stadium_overview", (-30.0, -30.0, 5.0), 45.0, 135.0, 150.0, lod=1),
    "stand_inside": lambda: shot("stand_inside", (-34.0, -12.0, 7.0), 10.0, 25.0, 48.0),
    "gates_close": lambda: shot("gates_close", (-36.0, 7.0, 4.0), 28.0, 205.0, 34.0),
    "sheet_stadium": sheet,
    "lod_compare_stadium": lod_compare,
}

os.makedirs(rr.OUT, exist_ok=True)
for key, fn in ALL.items():
    if SHOTS and key not in SHOTS:
        continue
    fn()
