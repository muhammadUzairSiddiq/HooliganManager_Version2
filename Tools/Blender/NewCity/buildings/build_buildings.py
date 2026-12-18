"""Build and export the Harbourne building kit (WP4) as FBX with LOD0/1/2 children.

Run headless from the project root:
  "D:/Tools/Blender/blender-5.3.1-windows-x64/blender.exe" -b --factory-startup \
      --python Tools/Blender/NewCity/buildings/build_buildings.py -- [--only a,b] [--out DIR] [--no-ao]

--only   comma-separated substrings of module names (default: all)
--out    output folder (default: Assets/NewCity/Art/Models/Buildings)
--no-ao  skip the vertex AO bake (fast preview)
Writes Artifacts/NewCity/Art/buildings/tri_report.json and prints a budget table.
"""
import json
import os
import sys
import time
import zlib

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)

import bpy  # noqa: E402

import kitlib  # noqa: E402
import modules as M  # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def arg(name, default=None):
    if name in ARGS:
        i = ARGS.index(name)
        if i + 1 < len(ARGS) and not ARGS[i + 1].startswith("--"):
            return ARGS[i + 1]
        return True
    return default


OUT = arg("--out", os.path.join(ROOT, "Assets", "NewCity", "Art", "Models", "Buildings"))
ONLY = [s for s in (arg("--only", "") or "").split(",") if s]
AO = not arg("--no-ao", False)
HQ = not arg("--legacy", False)
REPORT = os.path.join(ROOT, "Artifacts", "NewCity", "Art", "buildings", "tri_report.json")

HOUSE = (3000, 1000, 250)
CORNER = (8000, 2500, 600)  # spec row "Corner / pub building"
BIG = (8000, 2500, 600)

REGISTRY = []


def reg(name, fn, budget, mirror_w=None, **kw):
    REGISTRY.append(dict(name=name, fn=fn, kw=kw, budget=budget, mirror_w=mirror_w))


def seed_of(name):
    return zlib.crc32(name.encode("utf-8")) & 0xFFFF


# ---- terrace houses: 2/3 storeys x 4/5/6 m x plain/bay/render
for s in (2, 3):
    for w in (4, 5, 6):
        for v in ("plain", "bay", "render"):
            reg(f"Terrace_{s}S_W{w}_{v.capitalize()}", M.terrace, HOUSE, W=w, storeys=s, variant=v)
    for side in ("end", "corner"):
        for v in ("plain", "bay"):
            if side == "end" and v == "bay":
                continue
            base = f"Terrace_{s}S_W5_{side.capitalize()}"
            nm = base if v == "plain" else f"{base}_{v.capitalize()}"
            bud = CORNER if side == "corner" else HOUSE
            reg(f"{nm}_R", M.terrace, bud, W=5, storeys=s, variant=v, side=side)
            reg(f"{nm}_L", M.terrace, bud, mirror_w=5.0, W=5, storeys=s, variant=v, side=side)

# ---- shop ground floors (sit under an Upper_* module at the same pivot)
for st in ("classic", "twin_door", "takeaway", "pentice"):
    for w in (5, 6):
        label = "".join(p.capitalize() for p in st.split("_"))
        reg(f"Shop_{label}_W{w}", M.shop_unit, HOUSE, W=w, style=st)

# ---- floors over shops
for n in (1, 2):
    for w in (5, 6):
        for v in ("plain", "render", "parapet"):
            label = {"plain": "Brick", "render": "Render", "parapet": "Parapet"}[v]
            reg(f"Upper_{n}F_W{w}_{label}", M.terrace, HOUSE, W=w, storeys=n, variant=v, upper=True,
                base_z=M.SHOP_H)

# ---- landmarks
for s in (3, 4):
    reg(f"CornerFlats_{s}S_R", M.corner_flats, BIG, storeys=s)
    reg(f"CornerFlats_{s}S_L", M.corner_flats, BIG, mirror_w=10.0, storeys=s)
reg("Pub_TheCrown", M.crown_pub, BIG)
reg("HQ_SupportersClub", M.firm_hq, BIG)
reg("Church_StMarys", M.st_marys_church, (12000, 4000, 1000))
reg("CornerShop_Chippy_R", M.chippy_block, BIG)
reg("CornerShop_Chippy_L", M.chippy_block, BIG, mirror_w=11.0)


def build_one(entry):
    name = entry["name"]
    kw = dict(entry["kw"])
    kw.setdefault("seed", seed_of(name.replace("_L", "_R")))
    objs = []
    tris = []
    for lod in (0, 1, 2):
        mb = kitlib.MB(lod)
        # WP4e quality pass: deeper windows, LOD1 trims and vertex-colour weathering
        # (--legacy rebuilds the pre-WP4e look)
        mb.hq = HQ
        mb.weather = kw["seed"] if HQ else None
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
    dims = objs[0].dimensions
    return tris, (round(dims.x, 2), round(dims.y, 2), round(dims.z, 2))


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
        report[entry["name"]] = dict(lod0=tris[0], lod1=tris[1], lod2=tris[2], budget=list(entry["budget"]),
                                     within=ok, size_m=dims)
        print(f"{entry['name']:34s} LOD0 {tris[0]:5d}  LOD1 {tris[1]:5d}  LOD2 {tris[2]:4d}  "
              f"{'OK' if ok else 'OVER'}  {dims}  {time.time() - t:.1f}s", flush=True)
    os.makedirs(os.path.dirname(REPORT), exist_ok=True)
    with open(REPORT, "w", encoding="utf-8") as fh:
        json.dump(report, fh, indent=1, sort_keys=True)
    print(f"done {len(report)} modules in {time.time() - t0:.0f}s -> {OUT}")


main()
