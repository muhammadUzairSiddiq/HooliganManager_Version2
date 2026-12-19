"""WP5b street-furniture review sheet: police_ref_1 / ref_3 crops beside the isolated Unity props renders.

  blender.exe -b --factory-startup --python props_sheet.py -- <folder with unity_props_*.png>
Writes Artifacts/NewCity/Art/props/props_review_sheet.png.
Rows: ref_1 overview | Unity game view;  ref_1 stadium barriers | Unity apron close;
      ref_3 barrier line | Unity north pavement;  Unity south pavement | Unity game view, LOD1 forced.
"""
import os
import sys

import bpy
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", ".."))
SRC = sys.argv[sys.argv.index("--") + 1]
OUT = os.path.join(ROOT, "Artifacts", "NewCity", "Art", "props")
REFS = os.path.join(ROOT, "Docs", "Recovery", "Sources", "December_09_References")


def load(path):
    im = bpy.data.images.load(path)
    w, h = im.size
    a = np.empty(w * h * 4, np.float32)
    im.pixels.foreach_get(a)
    return a.reshape(h, w, 4)[::-1, :, :3]


def crop(a, x0, y0, w, h, tw, th):
    c = a[y0:y0 + h, x0:x0 + w]
    k = 3
    yi = np.minimum(((np.arange(th * k) + .5) * h / (th * k)).astype(int), h - 1)
    xi = np.minimum(((np.arange(tw * k) + .5) * w / (tw * k)).astype(int), w - 1)
    return c[yi][:, xi].reshape(th, k, tw, k, 3).mean((1, 3))


ref1 = load(os.path.join(REFS, "police_ref_1.jpg"))
ref3 = load(os.path.join(REFS, "police_ref_3.jpg"))
u = {n: load(os.path.join(SRC, "unity_props_%s.png" % n))
     for n in ("game", "apron_close", "north_close", "south_close", "game_lod1")}
G, W, H = 8, 824, 464
full = (0, 0, 1672, 941)
cells = [crop(ref1, 380, 270, 836, 470, W, H), crop(u["game"], *full, W, H),
         crop(ref1, 1120, 440, 420, 236, W, H), crop(u["apron_close"], *full, W, H),
         crop(ref3, 880, 330, 420, 236, W, H), crop(u["north_close"], *full, W, H),
         crop(u["south_close"], *full, W, H), crop(u["game_lod1"], *full, W, H)]
rows = len(cells) // 2
sheet = np.full((rows * H + (rows + 1) * G, 2 * W + 3 * G, 3), .08, np.float32)
for i, c in enumerate(cells):
    y, x = G + (i // 2) * (H + G), G + (i % 2) * (W + G)
    sheet[y:y + H, x:x + W] = c
os.makedirs(OUT, exist_ok=True)
img = bpy.data.images.new("sheet", sheet.shape[1], sheet.shape[0])
img.pixels.foreach_set(np.dstack([sheet[::-1], np.ones(sheet.shape[:2], np.float32)]).astype(np.float32).ravel())
img.file_format = "PNG"
img.filepath_raw = os.path.join(OUT, "props_review_sheet.png")
img.save()
print("SHEET written")
