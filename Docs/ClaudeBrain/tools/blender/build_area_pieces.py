"""24 Dec: the unique pieces the A5-A8 areas still miss (see Docs/Recovery/New_City/A5_A8_Missing_Models.md).

Reuses the building kit (Tools/Blender/NewCity/buildings/kitlib.py) and the WP4d helpers (areas_a5_a8/a58_modules.py):
same 20 shared material slots, metric UV0, vertex tint + baked AO, LOD0/1/2 children, < 2k tris LOD0 per module.
Freestanding pieces: pivot bottom centre, front faces -y (= -Z in Unity, doc convention).

  blender -b --factory-startup --python Docs/ClaudeBrain/tools/blender/build_area_pieces.py -- --area A6 [--only Name]

Output: Assets/NewCity/Art/Models/<Folder>/<Name>.fbx, report Artifacts/NewCity/Areas/<Area>/tri_report.json
"""
import json
import math
import os
import random
import sys
import time
import zlib

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
for p in (os.path.join(ROOT, "Tools", "Blender", "NewCity", "buildings"),
          os.path.join(ROOT, "Tools", "Blender", "NewCity", "areas_a5_a8")):
    if p not in sys.path:
        sys.path.insert(0, p)

import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

import kitlib  # noqa: E402
from kitlib import (BRICK, BRICK_BROWN, CONCRETE, FLAT, GALV, METAL, PAINTED, WOOD, ZUP, Frame, cyl,  # noqa: E402
                    fbox, fquad, wbox)
from a58_modules import CONC_T, TAG_COLS, rail_run, tag  # noqa: E402

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def arg(name, default=None):
    if name in ARGS:
        i = ARGS.index(name)
        return ARGS[i + 1] if i + 1 < len(ARGS) and not ARGS[i + 1].startswith("--") else True
    return default


AREA = arg("--area", "A6")
ONLY = [s for s in (arg("--only", "") or "").split(",") if s]
MODULE = (2000, 700, 150)      # manager 24 Dec: < 2k tris per module
WALL = (1200, 400, 60)
BRICK_T = (0.95, 0.9, 0.85)
REGISTRY = []


def reg(area, folder, name, fn, budget, **kw):
    REGISTRY.append(dict(area=area, folder=folder, name=name, fn=fn, budget=budget, kw=kw))


def piers(mb, x0, x1, y0, y1, h, step, mat, tint, w=0.45):
    n = max(1, int(round((x1 - x0) / step)))
    for k in range(n + 1):
        x = x0 + (x1 - x0) * k / n
        wbox(mb, x - w / 2, x + w / 2, y0 - 0.06, y1 + 0.06, 0.0, h, mat, tint, skip=("-z",))


# ================================================================ A6 North End

def graffiti_wall(mb, *, L=10.0, H=2.4, seed=1):
    """2.4 m estate boundary wall, brick piers every 2.5 m, concrete coping, big tags both faces."""
    rnd = random.Random(seed)
    t = 0.35
    x0, x1 = -L / 2, L / 2
    wbox(mb, x0, x1, -t / 2, t / 2, 0.0, H, BRICK, BRICK_T, skip=("-z",))
    if mb.lod < 2:
        piers(mb, x0 + 0.2, x1 - 0.2, -t / 2, t / 2, H + 0.12, 2.5, BRICK_BROWN, BRICK_T)
        wbox(mb, x0 - 0.05, x1 + 0.05, -t / 2 - 0.05, t / 2 + 0.05, H, H + 0.08, CONCRETE, CONC_T, skip=("-z",))
    front = Frame((x0, -t / 2, 0), (1, 0, 0))
    back = Frame((x1, t / 2, 0), (-1, 0, 0))
    for fr, n in ((front, 3), (back, 2)):
        for k in range(n):
            tag(mb, fr, L * (k + 0.5) / n, 1.15, L / n * 0.6, 1.6, rnd, d=0.07)   # blobs stay inside the wall ends


def estate_wall(mb, *, L=10.0, seed=2):
    """Low 1.1 m brick wall with galvanised railing on top (estate frontage), one tag each face."""
    rnd = random.Random(seed)
    t, H = 0.3, 1.1
    x0, x1 = -L / 2, L / 2
    wbox(mb, x0, x1, -t / 2, t / 2, 0.0, H, BRICK, BRICK_T, skip=("-z",))
    if mb.lod < 2:
        wbox(mb, x0 - 0.04, x1 + 0.04, -t / 2 - 0.04, t / 2 + 0.04, H, H + 0.07, CONCRETE, CONC_T, skip=("-z",))
        piers(mb, x0 + 0.2, x1 - 0.2, -t / 2, t / 2, H + 0.15, 5.0, BRICK_BROWN, BRICK_T, w=0.4)
    rail_run(mb, (x0 + 0.2, 0, 0), (x1 - 0.2, 0, 0), H + 0.07, 0.9, GALV, (0.35, 0.45, 0.4), spacing=2.5)
    tag(mb, Frame((x0, -t / 2, 0), (1, 0, 0)), L * 0.35, 0.55, 3.0, 0.8, rnd, d=0.05)
    tag(mb, Frame((x1, t / 2, 0), (-1, 0, 0)), L * 0.6, 0.55, 2.6, 0.8, rnd, d=0.05)


def bin_store(mb, *, seed=3):
    """6 x 3 x 2.1 m brick bin store: open-slatted galvanised doors at the front, felt roof, 4 wheelie bins,
    graffiti on the end walls."""
    rnd = random.Random(seed)
    W, D, H, t = 6.0, 3.0, 2.1, 0.25
    x0, x1, y0, y1 = -W / 2, W / 2, -D / 2, D / 2
    wbox(mb, x0, x1, y1 - t, y1, 0.0, H, BRICK, BRICK_T, skip=("-z",))                 # back
    wbox(mb, x0, x0 + t, y0, y1 - t, 0.0, H, BRICK, BRICK_T, skip=("-z", "+y"))      # ends
    wbox(mb, x1 - t, x1, y0, y1 - t, 0.0, H, BRICK, BRICK_T, skip=("-z", "+y"))
    wbox(mb, -0.15, 0.15, y0, y0 + t, 0.0, H, BRICK, BRICK_T, skip=("-z",))          # centre pier
    wbox(mb, x0 - 0.1, x1 + 0.1, y0 - 0.15, y1 + 0.1, H, H + 0.12, FLAT, (0.35, 0.35, 0.37))
    front = Frame((x0, y0, 0), (1, 0, 0))
    if mb.lod == 0:
        for u0, u1 in ((t, W / 2 - 0.15), (W / 2 + 0.15, W - t)):
            fbox(mb, front, u0, u1, 1.75, 1.85, -0.08, -0.02, GALV, (0.55, 0.6, 0.6))
            fbox(mb, front, u0, u1, 0.15, 0.25, -0.08, -0.02, GALV, (0.55, 0.6, 0.6))
            n = 7
            for k in range(n):
                u = u0 + (u1 - u0) * (k + 0.5) / n
                fbox(mb, front, u - 0.05, u + 0.05, 0.15, 1.85, -0.07, -0.03, GALV, (0.55, 0.6, 0.6),
                     skip=("top", "bottom", "back"))
    else:
        fquad(mb, front, t, W - t, 0.15, 1.85, -0.05, GALV, (0.5, 0.55, 0.55))
    if mb.lod < 2:
        cols = [(0.15, 0.2, 0.15), (0.12, 0.12, 0.13), (0.15, 0.25, 0.45), (0.12, 0.12, 0.13)]
        for k in range(4):
            cx = x0 + t + 0.15 + 0.6 + k * 1.3
            wbox(mb, cx - 0.3, cx + 0.3, -0.2, 0.55, 0.0, 1.05, METAL, cols[k], skip=("-z",))
            wbox(mb, cx - 0.33, cx + 0.33, -0.24, 0.58, 1.05, 1.1, METAL, cols[k], skip=("-z",))
    tag(mb, Frame((x0, y1, 0), (0, -1, 0)), D / 2, 1.1, 2.0, 1.2, rnd)
    tag(mb, Frame((x1, y0, 0), (0, 1, 0)), D / 2, 1.1, 2.0, 1.2, rnd)


def playground(mb, *, seed=4):
    """12 x 10 m fenced play area: rubber surface, swings, slide, roundabout; gate gap on the front."""
    rnd = random.Random(seed)
    W, D = 12.0, 10.0
    x0, x1, y0, y1 = -W / 2, W / 2, -D / 2, D / 2
    # raised rubber pad on a 0.22 m concrete edging: clears grass zones and kerbed pavement in any dressing
    S = 0.22
    mb.face([Vector((x0, y0, S)), Vector((x1, y0, S)), Vector((x1, y1, S)), Vector((x0, y1, S))],
            PAINTED, (0.7, 0.3, 0.22), ZUP)
    e = 0.15
    for bx in ((x0 - e, x1 + e, y0 - e, y0), (x0 - e, x1 + e, y1, y1 + e), (x0 - e, x0, y0, y1), (x1, x1 + e, y0, y1)):
        wbox(mb, *bx, 0.0, S + 0.02, CONCRETE, CONC_T, skip=("-z",))
    fence = (0.15, 0.32, 0.22)
    for a, b in (((x0, y0), (-0.8, y0)), ((0.8, y0), (x1, y0)), ((x1, y0), (x1, y1)), ((x1, y1), (x0, y1)),
                 ((x0, y1), (x0, y0))):
        rail_run(mb, (a[0], a[1], 0), (b[0], b[1], 0), 0.0, 1.1, METAL, fence, spacing=2.4, rails=3 if mb.lod == 0 else 2)
    if mb.lod == 2:
        wbox(mb, -4.5, -0.5, 1.5, 3.5, 0.0, 2.2, METAL, (0.85, 0.3, 0.15), skip=("-z",))   # swing block
        wbox(mb, 2.0, 5.0, -1.0, 3.5, 0.0, 1.5, PAINTED, (0.2, 0.45, 0.85), skip=("-z",))  # slide block
        return
    segs = 6 if mb.lod == 0 else 4
    red = (0.85, 0.25, 0.12)
    # swings: A-frames at both ends, top bar, 2 seats on chains
    for x in (-4.5, -0.5):
        for dy in (-1.0, 1.0):
            cyl(mb, (x, 2.5 + dy, 0), (x, 2.5, 2.2), 0.05, segs, PAINTED, red, cap_b=False)
    cyl(mb, (-4.5, 2.5, 2.2), (-0.5, 2.5, 2.2), 0.06, segs, PAINTED, red)
    for sx in (-3.5, -1.5):
        for dx in (-0.22, 0.22):
            wbox(mb, sx + dx - 0.015, sx + dx + 0.015, 2.485, 2.515, 0.45, 2.2, GALV, (0.6, 0.6, 0.6),
                 skip=("-z", "+z"))
        wbox(mb, sx - 0.25, sx + 0.25, 2.35, 2.65, 0.42, 0.47, METAL, (0.1, 0.1, 0.1))
    # slide: platform on 4 legs, ladder, chute down to the front
    blue, yel = (0.2, 0.45, 0.85), (0.98, 0.8, 0.15)
    for px in (3.0, 4.0):
        for py in (2.5, 3.5):
            wbox(mb, px - 0.05, px + 0.05, py - 0.05, py + 0.05, 0.0, 1.5, METAL, blue, skip=("-z", "+z"))
    wbox(mb, 2.95, 4.05, 2.45, 3.55, 1.5, 1.58, PAINTED, yel)
    if mb.lod == 0:
        for k in range(5):
            z = 0.3 * (k + 1)
            wbox(mb, 3.05, 3.95, 3.55 + 0.25 * (5 - k) - 0.02, 3.55 + 0.25 * (5 - k) + 0.02, z - 0.03, z + 0.01,
                 METAL, blue)
    chute = Frame((3.1, 2.45, 1.55), (0, -1, 0))
    mb.face([Vector((3.1, 2.45, 1.55)), Vector((3.9, 2.45, 1.55)), Vector((3.9, -0.6, 0.25)), Vector((3.1, -0.6, 0.25))],
            PAINTED, yel, Vector((0, 0.39, 0.92)))
    for x in (3.05, 3.95):
        mb.face([Vector((x, 2.45, 1.55)), Vector((x, -0.6, 0.25)), Vector((x, -0.6, 0.45)), Vector((x, 2.45, 1.75))],
                PAINTED, blue, Vector((1 if x > 3.5 else -1, 0, 0)))
    # roundabout
    cyl(mb, (-2.0, -2.0, 0.22), (-2.0, -2.0, 0.4), 1.3, 10 if mb.lod == 0 else 6, PAINTED, (0.2, 0.4, 0.9),
        cap_b=True, smooth=False)
    if mb.lod == 0:
        cyl(mb, (-2.0, -2.0, 0.4), (-2.0, -2.0, 1.1), 0.05, 4, PAINTED, red)
        for k in range(3):
            a = 2 * math.pi * k / 3
            cyl(mb, (-2.0, -2.0, 1.05), (-2.0 + 1.1 * math.cos(a), -2.0 + 1.1 * math.sin(a), 0.95), 0.03, 4, PAINTED, red)
    # bench + bin by the gate
    wbox(mb, 1.4, 3.2, -4.6, -4.2, 0.42, 0.48, WOOD, (0.45, 0.3, 0.18))
    wbox(mb, 1.5, 1.6, -4.55, -4.25, 0.0, 0.42, METAL, (0.12, 0.12, 0.12), skip=("-z",))
    wbox(mb, 3.0, 3.1, -4.55, -4.25, 0.0, 0.42, METAL, (0.12, 0.12, 0.12), skip=("-z",))
    _ = (rnd, TAG_COLS, chute)


reg("A6", "NorthEnd", "NorthEnd_GraffitiWall_W10", graffiti_wall, WALL)
reg("A6", "NorthEnd", "NorthEnd_EstateWall_W10", estate_wall, WALL)
reg("A6", "NorthEnd", "NorthEnd_BinStore", bin_store, MODULE)
reg("A6", "NorthEnd", "NorthEnd_Playground", playground, MODULE)


# ================================================================ build

def build_one(entry, out):
    name = entry["name"]
    kw = dict(entry["kw"])
    kw.setdefault("seed", zlib.crc32(name.encode("utf-8")) & 0xFFFF)
    objs, tris = [], []
    for lod in range(len(entry["budget"])):
        mb = kitlib.MB(lod)
        entry["fn"](mb, **kw)
        obj = kitlib.make_object(mb, f"{name}_LOD{lod}", ao=True, rays=20 if lod == 0 else 12)
        objs.append(obj)
        tris.append(kitlib.tri_count(obj))
    root = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(root)
    for o in objs:
        o.parent = root
    kitlib.export_fbx(root, objs, os.path.join(out, name + ".fbx"))
    d = objs[0].dimensions
    return tris, (round(d.x, 2), round(d.y, 2), round(d.z, 2))


def main():
    t0 = time.time()
    report_path = os.path.join(ROOT, "Artifacts", "NewCity", "Areas", AREA, "tri_report.json")
    rep = {}
    if os.path.exists(report_path):
        with open(report_path, "r", encoding="utf-8") as fh:
            rep = json.load(fh)
    n = 0
    for entry in REGISTRY:
        if entry["area"] != AREA or (ONLY and not any(s in entry["name"] for s in ONLY)):
            continue
        out = os.path.join(ROOT, "Assets", "NewCity", "Art", "Models", entry["folder"])
        os.makedirs(out, exist_ok=True)
        kitlib.clear_scene()
        tris, dims = build_one(entry, out)
        ok = all(a <= b for a, b in zip(tris, entry["budget"]))
        rep[entry["name"]] = dict(lods=tris, budget=list(entry["budget"]), within=ok, size_m=dims)
        n += 1
        print(f"{entry['name']:30s} LODs {tris} budget {list(entry['budget'])} {'OK' if ok else 'OVER'} {dims}", flush=True)
    os.makedirs(os.path.dirname(report_path), exist_ok=True)
    with open(report_path, "w", encoding="utf-8") as fh:
        json.dump(rep, fh, indent=1, sort_keys=True)
    print(f"done {n} modules in {time.time() - t0:.0f}s")


main()
