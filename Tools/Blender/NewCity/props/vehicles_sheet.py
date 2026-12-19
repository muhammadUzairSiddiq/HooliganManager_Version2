"""WP5b vehicle review sheet: police_ref_1 crops beside the isolated Unity renders.

  blender.exe -b --factory-startup --python vehicles_sheet.py -- <folder with unity_*.png>
Writes Artifacts/NewCity/Art/vehicles/review_sheet.png.
"""
import os
import sys

import bpy
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", ".."))
SRC = sys.argv[sys.argv.index("--") + 1]
OUT = os.path.join(ROOT, "Artifacts", "NewCity", "Art", "vehicles")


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


ref = load(os.path.join(ROOT, "Docs", "Recovery", "Sources", "December_09_References", "police_ref_1.jpg"))
game, close, air, cars = (load(os.path.join(SRC, f"unity_{n}.png")) for n in ("street_game", "close", "air_roofids", "cars_close"))
G, W, H = 8, 824, 464
sheet = np.full((3 * H + 4 * G, 2 * W + 3 * G, 3), .08, np.float32)
def fit(a):
    h, w = a.shape[:2]
    if w * H > h * W:
        cw = h * W // H
        return crop(a, (w - cw) // 2, 0, cw, h, W, H)
    ch = w * H // W
    return crop(a, 0, (h - ch) // 2, w, ch, W, H)


ref2 = load(os.path.join(ROOT, "Docs", "Recovery", "Sources", "December_09_References", "police_ref_2.jpg"))
cells = [fit(ref), crop(game, 0, 0, 1672, 941, W, H),
         fit(ref2), crop(close, 0, 0, 1672, 941, W, H),
         crop(air, 0, 0, 1672, 941, W, H), crop(cars, 0, 0, 1672, 941, W, H)]
for i, c in enumerate(cells):
    y, x = G + (i // 2) * (H + G), G + (i % 2) * (W + G)
    sheet[y:y + H, x:x + W] = c
os.makedirs(OUT, exist_ok=True)
img = bpy.data.images.new("sheet", sheet.shape[1], sheet.shape[0])
img.pixels.foreach_set(np.dstack([sheet[::-1], np.ones(sheet.shape[:2], np.float32)]).astype(np.float32).ravel())
img.file_format = "PNG"
img.filepath_raw = os.path.join(OUT, "review_sheet.png")
img.save()
print("SHEET written")
