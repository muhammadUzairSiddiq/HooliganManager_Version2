"""Build and export the Harbourne A5-A8 area pieces (WP4d) as FBX with LOD children.

Run headless from the project root:
  "D:/Tools/Blender/blender-5.3.1-windows-x64/blender.exe" -b --factory-startup \
      --python Tools/Blender/NewCity/areas_a5_a8/build_a5_a8.py -- [--only a,b] [--out DIR] [--no-ao]

Uses the building kit's library (Tools/Blender/NewCity/buildings/kitlib.py, parts.py, modules.py).
FBX go to Assets/NewCity/Art/Models/Areas_A5_A8/, tri_report.json to Artifacts/NewCity/Art/areas_a5_a8/.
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
import a58_modules as M  # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def arg(name, default=None):
    if name in ARGS:
        i = ARGS.index(name)
        if i + 1 < len(ARGS) and not ARGS[i + 1].startswith("--"):
            return ARGS[i + 1]
        return True
    return default


OUT = arg("--out", None) or os.path.join(ROOT, "Assets", "NewCity", "Art", "Models", "Areas_A5_A8")
ONLY = [s for s in (arg("--only", "") or "").split(",") if s]
AO = not arg("--no-ao", False)
REPORT = os.path.join(ROOT, "Artifacts", "NewCity", "Art", "areas_a5_a8", "tri_report.json")

CORNER = (8000, 2500, 600)      # spec row "Corner / pub building" (landmarks use it too)
MEDIUM = (3000, 1000, 250)      # spec row "Terrace module"
TRACK = (1500, 500, 120)        # long runs (quay, sea wall), never culled; as in WP4c
PROP = (600, 200)               # spec row "Street prop": LOD0/LOD1, culled after
BIGPROP = (600, 200, 24)        # containers: prop budget but kept as a box when far (they stack in rows)
GONDOLA = (600, 200, 60)        # prop budget, but a far LOD instead of culling: the wheel must keep its cars

REGISTRY = []


def reg(area, name, fn, budget, **kw):
    REGISTRY.append(dict(area=area, name=name, fn=fn, kw=kw, budget=budget))


# A6 North End
reg("A6", "NorthEnd_EstateBlock_4S", M.estate_block, CORNER)
reg("A6", "NorthEnd_TowerBlock_12S", M.tower_block, CORNER)
reg("A6", "NorthEnd_Garages_W15", M.garages, MEDIUM)
reg("A6", "Pub_NorthEnd", M.corner_pub, CORNER, style="north")
# A7 East Docks
reg("A7", "Docks_Warehouse_Brick", M.warehouse, CORNER)
reg("A7", "Docks_Shed_Steel", M.steel_shed, CORNER)
reg("A7", "Docks_Crane", M.dock_crane, CORNER)
reg("A7", "Docks_QuayEdge_W10", M.quay_edge, TRACK, W=10.0)
reg("A7", "Pub_Docks", M.corner_pub, CORNER, style="docks")
for nm, length, tint in (("Container_20ft_Red", 6.06, (0.62, 0.14, 0.1)), ("Container_20ft_Blue", 6.06, (0.12, 0.28, 0.55)),
                         ("Container_20ft_Green", 6.06, (0.18, 0.42, 0.28)), ("Container_40ft_Blue", 12.19, (0.15, 0.32, 0.6)),
                         ("Container_40ft_Grey", 12.19, (0.6, 0.62, 0.62)), ("Container_40ft_Orange", 12.19, (0.85, 0.4, 0.08))):
    reg("A7", nm, M.container, BIGPROP, length=length, tint=tint)
# A8 Old Town
reg("A8", "OldTown_House_Timber_W5_Gable", M.timber_house, MEDIUM, W=5.0, gable=True, paint=0)
reg("A8", "OldTown_House_Timber_W6_Eaves", M.timber_house, MEDIUM, W=6.0, gable=False, paint=1)
reg("A8", "OldTown_House_Timber_W4_Gable", M.timber_house, MEDIUM, W=4.0, gable=True, paint=3)
reg("A8", "OldTown_House_Timber_W5_Eaves", M.timber_house, MEDIUM, W=5.0, gable=False, paint=2)
reg("A8", "OldTown_Archway_W6", M.timber_house, MEDIUM, W=6.0, gable=False, paint=4, arch=True)
reg("A8", "OldTown_MarketCross", M.market_cross, CORNER)
# A5 Seafront
reg("A5", "Seafront_BigWheel_Frame", M.wheel_frame, CORNER)
reg("A5", "Seafront_BigWheel_Rotor", M.wheel_rotor, CORNER)
for i in range(4):
    reg("A5", f"Seafront_BigWheel_Gondola_{'ABCD'[i]}", M.wheel_gondola, GONDOLA, seed=i)
reg("A5", "Seafront_Arcade_W16", M.arcade, CORNER)
reg("A5", "Seafront_BeachHuts_Row5", M.beach_huts, MEDIUM)
reg("A5", "Seafront_LifeguardHut", M.lifeguard_hut, MEDIUM)
reg("A5", "Seafront_BeachBar", M.beach_bar, MEDIUM)
reg("A5", "Seafront_Promenade_W10", M.promenade, TRACK, W=10.0)
reg("A5", "Seafront_Promenade_Steps_W10", M.promenade, TRACK, W=10.0, steps=True)
reg("A5", "Seafront_Groyne_12m", M.groyne, TRACK, L=12.0)


def build_one(entry):
    name = entry["name"]
    kw = dict(entry["kw"])
    kw.setdefault("seed", zlib.crc32(name.encode("utf-8")) & 0xFFFF)
    objs, tris = [], []
    for lod in range(len(entry["budget"])):
        mb = kitlib.MB(lod)
        entry["fn"](mb, **kw)
        obj = kitlib.make_object(mb, f"{name}_LOD{lod}", ao=AO, rays=20 if lod == 0 else 12)
        objs.append(obj)
        tris.append(kitlib.tri_count(obj))
    root = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(root)
    for o in objs:
        o.parent = root
    kitlib.export_fbx(root, objs, os.path.join(OUT, name + ".fbx"))
    d = objs[0].dimensions
    nmat = [len([m for m in o.data.materials if m]) for o in objs]
    return tris, (round(d.x, 2), round(d.y, 2), round(d.z, 2)), nmat


def main():
    t0 = time.time()
    rep = {}
    if os.path.exists(REPORT) and ONLY:
        with open(REPORT, "r", encoding="utf-8") as fh:
            rep = json.load(fh)
    os.makedirs(OUT, exist_ok=True)
    n = 0
    for entry in REGISTRY:
        if ONLY and not any(s in entry["name"] for s in ONLY):
            continue
        kitlib.clear_scene()
        t = time.time()
        tris, dims, nmat = build_one(entry)
        ok = all(a <= b for a, b in zip(tris, entry["budget"]))
        rep[entry["name"]] = dict(area=entry["area"], lods=tris, budget=list(entry["budget"]), within=ok, size_m=dims,
                                  materials=nmat)
        n += 1
        print(f"{entry['name']:34s} LODs {tris}  budget {list(entry['budget'])}  {'OK' if ok else 'OVER'}  "
              f"mats {nmat}  {dims}  {time.time() - t:.1f}s", flush=True)
    os.makedirs(os.path.dirname(REPORT), exist_ok=True)
    with open(REPORT, "w", encoding="utf-8") as fh:
        json.dump(rep, fh, indent=1, sort_keys=True)
    print(f"done {n} modules in {time.time() - t0:.0f}s")


main()
