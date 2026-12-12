"""Build and export the Riverside Stadium kit (WP4b) as FBX with LOD children.

Run headless from the project root:
  "D:/Tools/Blender/blender-5.3.1-windows-x64/blender.exe" -b --factory-startup \
      --python Tools/Blender/NewCity/stadium/build_stadium.py -- [--only a,b] [--out DIR] [--no-ao]

Uses the building kit's library (Tools/Blender/NewCity/buildings/kitlib.py, parts.py).
Writes Artifacts/NewCity/Art/stadium/tri_report.json and prints a budget table.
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
import stadium_modules as S  # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def arg(name, default=None):
    if name in ARGS:
        i = ARGS.index(name)
        if i + 1 < len(ARGS) and not ARGS[i + 1].startswith("--"):
            return ARGS[i + 1]
        return True
    return default


OUT = arg("--out", os.path.join(ROOT, "Assets", "NewCity", "Art", "Models", "Stadium"))
ONLY = [s for s in (arg("--only", "") or "").split(",") if s]
AO = not arg("--no-ao", False)
REPORT = os.path.join(ROOT, "Artifacts", "NewCity", "Art", "stadium", "tri_report.json")

STAND = (8000, 2500, 800)   # spec row "Stadium stand bay"
GATE = (8000, 2500, 600)    # spec row "Corner / pub building"
TOWER = (3000, 1000, 300)   # no spec row: chosen for a 38 m landmark mast
WALL = (3000, 1000, 250)    # like a terrace module
CAP = (600, 200, 60)
PROP = (600, 200)           # spec row "Street prop": LOD0/LOD1, culled after
FENCE = (600, 250)

REGISTRY = []


def reg(name, fn, budget, mirror_w=None, **kw):
    REGISTRY.append(dict(name=name, fn=fn, kw=kw, budget=budget, mirror_w=mirror_w))


reg("Stadium_StandBay_W10", S.stand_bay, STAND, W=10.0)
reg("Stadium_StandBay_W5", S.stand_bay, STAND, W=5.0)
reg("Stadium_StandCorner", S.stand_corner, STAND)
reg("Stadium_StandEndCap_L", S.stand_endcap, CAP)
reg("Stadium_StandEndCap_R", S.stand_endcap, CAP, mirror_w=0.0)
reg("Stadium_Floodlight", S.floodlight, TOWER)
reg("Stadium_Gate_Main", S.gate, GATE, kind="main")
reg("Stadium_Gate_North", S.gate, GATE, kind="north")
reg("Stadium_Gate_East", S.gate, GATE, kind="east")
reg("Stadium_ConcourseWall_W10", S.concourse_wall, WALL, W=10.0)
reg("Stadium_CrestPanel", S.crest_panel, PROP)
reg("Stadium_BannerHanger", S.banner_hanger, PROP)
reg("Stadium_PerimeterFence_W10", S.perimeter_fence, FENCE, W=10.0)


def build_one(entry):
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
    kitlib.export_fbx(root, objs, os.path.join(OUT, name + ".fbx"))
    d = objs[0].dimensions
    return tris, (round(d.x, 2), round(d.y, 2), round(d.z, 2))


def main():
    t0 = time.time()
    os.makedirs(OUT, exist_ok=True)
    report = {}
    if os.path.exists(REPORT) and ONLY:
        with open(REPORT, "r", encoding="utf-8") as fh:
            report = json.load(fh)
    for entry in REGISTRY:
        if ONLY and not any(s in entry["name"] for s in ONLY):
            continue
        kitlib.clear_scene()
        t = time.time()
        tris, dims = build_one(entry)
        ok = all(a <= b for a, b in zip(tris, entry["budget"]))
        report[entry["name"]] = dict(lods=tris, budget=list(entry["budget"]), within=ok, size_m=dims)
        print(f"{entry['name']:30s} LODs {tris}  budget {list(entry['budget'])}  {'OK' if ok else 'OVER'}  "
              f"{dims}  {time.time() - t:.1f}s", flush=True)
    os.makedirs(os.path.dirname(REPORT), exist_ok=True)
    with open(REPORT, "w", encoding="utf-8") as fh:
        json.dump(report, fh, indent=1, sort_keys=True)
    print(f"done {len(report)} modules in {time.time() - t0:.0f}s -> {OUT}")


main()
