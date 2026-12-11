"""Harbourne (new city) texture library: CC0 raw sets -> Unity-ready textures.

Run headless:
  blender.exe -b --factory-startup --python process_textures.py -- <raw_root> <out_textures_root>

raw_root  = D:/HooliganAssets/raw            (polyhaven/<id>/..., ambientcg/<id>/...)
out_root  = <UnityProject>/Assets/NewCity/Art/Textures

Per set it writes T_<Set>_BaseColor.png (sRGB), T_<Set>_Normal.png (OpenGL +Y) and
T_<Set>_Mask.png (URP mask: R metallic, G AO, B cavity/puddle mask, A smoothness).
Own-made set Window_Glass is generated here too (M_Livery_Police uses the WP5 atlas from
Tools/Blender/NewCity/props/livery.py).
Re-runnable; overwrites outputs. Sources are listed in Docs/Recovery/New_City/Asset_Sources.md.
"""
import os
import sys

import bpy
import numpy as np

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
RAW = argv[0] if len(argv) > 0 else "D:/HooliganAssets/raw"
OUT = argv[1] if len(argv) > 1 else "Assets/NewCity/Art/Textures"

# set, source, id, size, neutral (greyscale albedo for vertex/BaseColor tint), neutral target
SETS = [
    ("Brick_Red", "ph", "brick_wall_09", 2048, None),
    ("Brick_Painted", "acg", "PaintedPlaster017", 1024, 0.82),
    ("Roof_Slate", "ph", "grey_roof_tiles_02", 1024, None),
    ("Roof_Flat", "acg", "Gravel022", 1024, None),
    ("Wood_Paint", "acg", "PaintedWood009C", 1024, 0.80),
    ("Metal_Dark", "acg", "PaintedMetal004", 1024, 0.55),
    ("Metal_Galvanised", "acg", "Metal032", 1024, None),
    ("Concrete", "acg", "Concrete034", 1024, None),
    ("Asphalt", "ph", "asphalt_pit_lane", 2048, None),
    ("Pavement", "ph", "concrete_tiles_02", 2048, None),
    ("Cobble", "ph", "cobblestone_floor_08", 1024, None),
    ("Grass", "acg", "Grass004", 1024, None),
    ("Sand", "acg", "Ground054", 1024, None),
    ("Fabric_Awning", "acg", "Fabric036", 1024, 0.85),
]


def load(path, size):
    """Load an image as raw (non-colour-managed) float RGBA array of shape (size, size, 4)."""
    img = bpy.data.images.load(path, check_existing=False)
    img.colorspace_settings.name = "Non-Color"
    if img.size[0] != size or img.size[1] != size:
        img.scale(size, size)
    arr = np.empty(size * size * 4, dtype=np.float32)
    img.pixels.foreach_get(arr)
    bpy.data.images.remove(img)
    return arr.reshape(size, size, 4)


def save(arr, path, alpha):
    h, w = arr.shape[:2]
    rgba = np.ones((h, w, 4), dtype=np.float32)
    rgba[..., : arr.shape[2]] = arr
    img = bpy.data.images.new(os.path.basename(path), w, h, alpha=alpha)
    img.colorspace_settings.name = "Non-Color"
    img.alpha_mode = "STRAIGHT"
    img.pixels.foreach_set(np.clip(rgba, 0, 1).ravel())
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)
    print("wrote", path)


def find(folder, *suffixes):
    for f in sorted(os.listdir(folder)):
        for s in suffixes:
            if f.endswith(s):
                return os.path.join(folder, f)
    return None


def process(name, src, sid, size, neutral):
    if src == "ph":
        d = os.path.join(RAW, "polyhaven", sid)
        albedo = load(os.path.join(d, f"{sid}_diff_2k.jpg"), size)[..., :3]
        normal = load(os.path.join(d, f"{sid}_nor_gl_2k.jpg"), size)[..., :3]
        arm = load(os.path.join(d, f"{sid}_arm_2k.jpg"), size)
        ao, rough, metal = arm[..., 0], arm[..., 1], arm[..., 2]
        disp = load(os.path.join(d, f"{sid}_disp_2k.jpg"), size)[..., 0]
    else:
        d = os.path.join(RAW, "ambientcg", sid)
        albedo = load(find(d, "_Color.jpg"), size)[..., :3]
        normal = load(find(d, "_NormalGL.jpg"), size)[..., :3]
        rough = load(find(d, "_Roughness.jpg"), size)[..., 0]
        p = find(d, "_AmbientOcclusion.jpg")
        ao = load(p, size)[..., 0] if p else np.ones((size, size), np.float32)
        p = find(d, "_Metalness.jpg")
        metal = load(p, size)[..., 0] if p else np.zeros((size, size), np.float32)
        disp = load(find(d, "_Displacement.jpg"), size)[..., 0]

    if neutral is not None:
        # Greyscale with soft contrast so vertex colour / BaseColor decide the hue.
        lum = albedo[..., 0] * 0.2126 + albedo[..., 1] * 0.7152 + albedo[..., 2] * 0.0722
        lum = neutral + (lum - lum.mean()) * 0.6
        albedo = np.repeat(lum[..., None], 3, axis=2)

    lo, hi = np.percentile(disp, 2), np.percentile(disp, 98)
    dn = np.clip((disp - lo) / max(hi - lo, 1e-4), 0, 1)
    cavity = np.clip(((1.0 - dn) - 0.45) / 0.55, 0, 1)  # low spots -> 1 (puddles, grime)

    mask = np.stack([metal, ao, cavity, 1.0 - rough], axis=2)
    od = os.path.join(OUT, name)
    os.makedirs(od, exist_ok=True)
    save(albedo, os.path.join(od, f"T_{name}_BaseColor.png"), False)
    save(normal, os.path.join(od, f"T_{name}_Normal.png"), False)
    save(mask, os.path.join(od, f"T_{name}_Mask.png"), True)


# ---------------------------------------------------------------- own-made textures
def srgb(c):
    return np.array(c, dtype=np.float32)


def window_glass():
    """4x4 atlas of window interiors (emission). The shader picks one cell per window by a
    world-position hash, so panes keep plain 0-1 UVs."""
    n, cell = 1024, 256
    rng = np.random.default_rng(7)
    img = np.zeros((n, n, 3), np.float32)
    y = np.linspace(1, 0, cell)[:, None]  # 1 at top of the cell
    x = np.linspace(0, 1, cell)[None, :]
    warm, cool, tv = srgb((1.0, 0.72, 0.42)), srgb((0.75, 0.82, 1.0)), srgb((0.45, 0.6, 1.0))
    kinds = ["warm", "warm", "warm", "dark", "warm", "cool", "dark", "warm",
             "tv", "warm", "dark", "warm", "cool", "warm", "dark", "warm"]
    for i, kind in enumerate(kinds):
        r, c = divmod(i, 4)
        if kind == "dark":
            col, level = srgb((0.25, 0.25, 0.3)), 0.06
        else:
            col = {"warm": warm, "cool": cool, "tv": tv}[kind]
            level = rng.uniform(0.55, 1.0)
        glow = 0.55 + 0.45 * np.exp(-((x - rng.uniform(0.3, 0.7)) ** 2) / 0.08) * (0.6 + 0.4 * y)
        furniture = np.where(y < rng.uniform(0.18, 0.35), 0.35, 1.0)  # sofa/desk silhouette
        cw = rng.uniform(0.08, 0.22)
        curtains = np.where((x < cw) | (x > 1 - cw * rng.uniform(0.6, 1.2)), 0.3, 1.0)
        v = (glow * furniture * curtains * level)[..., None] * col[None, None, :]
        v[:3, :] = v[-3:, :] = v[:, :3] = v[:, -3:] = 0  # thin dark frame between cells
        img[r * cell:(r + 1) * cell, c * cell:(c + 1) * cell] = v
    od = os.path.join(OUT, "Window_Glass")
    os.makedirs(od, exist_ok=True)
    save(np.flipud(img), os.path.join(od, "T_Window_Glass_Emission.png"), False)


only = set(argv[2].split(",")) if len(argv) > 2 else None
for entry in SETS:
    if only is None or entry[0] in only:
        process(*entry)
if only is None or "Window_Glass" in only:
    window_glass()
print("DONE")
