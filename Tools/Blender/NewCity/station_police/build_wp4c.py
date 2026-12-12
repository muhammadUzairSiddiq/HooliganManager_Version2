"""Build and export the Harbourne railway station and police station kits (WP4c) as FBX with
LOD children.

Run headless from the project root:
  "D:/Tools/Blender/blender-5.3.1-windows-x64/blender.exe" -b --factory-startup \
      --python Tools/Blender/NewCity/station_police/build_wp4c.py -- [--only a,b] [--out DIR] [--no-ao]

Uses the building kit's library (Tools/Blender/NewCity/buildings/kitlib.py, parts.py, modules.py).
Writes tri_report.json into Artifacts/NewCity/Art/station/ and .../policestation/.
"""
import json
import os
import sys
import time
import zlib

HERE = os.path.dirname(os.path.abspath(__file__))
for p in (HERE, os.path.join(HERE, "..", "buildings")):
    p = os.path.abspath(p)
    if p not in sys.path:
        sys.path.insert(0, p)

import bpy  # noqa: E402

import kitlib  # noqa: E402
import wp4c_modules as M  # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def arg(name, default=None):
    if name in ARGS:
        i = ARGS.index(name)
        if i + 1 < len(ARGS) and not ARGS[i + 1].startswith("--"):
            return ARGS[i + 1]
        return True
    return default


MODELS = os.path.join(ROOT, "Assets", "NewCity", "Art", "Models")
OUT = arg("--out", None)
ONLY = [s for s in (arg("--only", "") or "").split(",") if s]
AO = not arg("--no-ao", False)
ART = os.path.join(ROOT, "Artifacts", "NewCity", "Art")


CORNER = (8000, 2500, 600)      # spec row "Corner / pub building"
MEDIUM = (3000, 1000, 250)      # like a terrace module
TRACK = (1500, 500, 120)        # no spec row: long runs, never culled
PROP = (600, 200)               # spec row "Street prop": LOD0/LOD1, culled after

REGISTRY = []


def reg(kit, name, fn, budget, mirror_w=None, **kw):
    REGISTRY.append(dict(kit=kit, name=name, fn=fn, kw=kw, budget=budget, mirror_w=mirror_w))


reg("Station", "Station_Building", M.station_building, CORNER)
reg("Station", "Station_Platform_W10", M.platform, TRACK, L=10.0)
reg("Station", "Station_PlatformRamp", M.platform_ramp, TRACK)
reg("Station", "Station_PlatformRamp_R", M.platform_ramp, TRACK, mirror_w=0.0)
reg("Station", "Station_PlatformCanopy_W10", M.platform_canopy, MEDIUM, L=10.0)
reg("Station", "Station_NameBoard", M.name_board, PROP)
reg("Station", "Station_RailStraight_10m", M.rail_straight, TRACK, L=10.0)
reg("Station", "Station_RailCurve_R60_15deg", M.rail_curve, TRACK, R=60.0, deg=15.0)
reg("Station", "Station_BufferStop", M.buffer_stop, TRACK)
reg("Station", "Station_LevelCrossing", M.level_crossing, MEDIUM)
reg("Station", "Station_CrossingBarrierArm", M.barrier_arm, PROP)
reg("PoliceStation", "PoliceStation_Main", M.police_station, CORNER)
reg("PoliceStation", "PoliceStation_YardWall_W10", M.yard_wall, TRACK, W=10.0)
reg("PoliceStation", "PoliceStation_YardGate", M.yard_gate, MEDIUM)
reg("PoliceStation", "PoliceStation_VanBays", M.van_bays, MEDIUM)
reg("PoliceStation", "PoliceStation_Stables", M.stables, CORNER)


def build_one(entry, out_dir):
    name = entry["name"]
    kw = dict(entry["kw"])
    kw.setdefault("seed", zlib.crc32(name.encode("utf-8")) & 0xFFFF)
    objs, tris = [], []
    for lod in range(len(entry["budget"])):
        mb = kitlib.MB(lod)
        entry["fn"](mb, **kw)
        obj = kitlib.make_object(mb, f"{name}_LOD{lod}", mirror_w=entry["mirror_w"], ao=AO,
                                 rays=20 if lod == 0 else 12)
        objs.append(obj)
        tris.append(kitlib.tri_count(obj))
    root = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(root)
    for o in objs:
        o.parent = root
    kitlib.export_fbx(root, objs, os.path.join(out_dir, name + ".fbx"))
    d = objs[0].dimensions
    nmat = [len([m for m in o.data.materials if m]) for o in objs]  # one draw call per slot
    return tris, (round(d.x, 2), round(d.y, 2), round(d.z, 2)), nmat


def main():
    t0 = time.time()
    reports = {}
    for kit in ("Station", "PoliceStation"):
        path = os.path.join(ART, kit.lower(), "tri_report.json")
        reports[kit] = {}
        if os.path.exists(path) and ONLY:
            with open(path, "r", encoding="utf-8") as fh:
                reports[kit] = json.load(fh)
    n = 0
    for entry in REGISTRY:
        if ONLY and not any(s in entry["name"] for s in ONLY):
            continue
        out_dir = OUT or os.path.join(MODELS, entry["kit"])
        os.makedirs(out_dir, exist_ok=True)
        kitlib.clear_scene()
        t = time.time()
        tris, dims, nmat = build_one(entry, out_dir)
        ok = all(a <= b for a, b in zip(tris, entry["budget"]))
        reports[entry["kit"]][entry["name"]] = dict(lods=tris, budget=list(entry["budget"]), within=ok, size_m=dims,
                                                    materials=nmat)
        n += 1
        print(f"{entry['name']:30s} LODs {tris}  budget {list(entry['budget'])}  {'OK' if ok else 'OVER'}  "
              f"mats {nmat}  {dims}  {time.time() - t:.1f}s", flush=True)
    for kit, rep in reports.items():
        path = os.path.join(ART, kit.lower(), "tri_report.json")
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "w", encoding="utf-8") as fh:
            json.dump(rep, fh, indent=1, sort_keys=True)
    print(f"done {n} modules in {time.time() - t0:.0f}s")


main()
