"""WP6c review sheet: client ref 1 beside the Unity renders, the old trees and the LOD row; prints the green tones.

  blender.exe -b --factory-startup --python sheet.py
"""
import os

import bpy
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", ".."))
ART = os.path.join(ROOT, "Artifacts", "NewCity", "Art", "trees")


def load(path):
    im = bpy.data.images.load(path)
    w, h = im.size
    a = np.empty(w * h * 4, np.float32)
    im.pixels.foreach_get(a)
    return a.reshape(h, w, 4)[::-1, :, :3]


def crop(a, x0, y0, w, h, tw, th):
    """Crop, then nearest / box resample to tw x th."""
    c = a[y0:y0 + h, x0:x0 + w]
    k = 4
    yi = np.minimum(((np.arange(th * k) + .5) * h / (th * k)).astype(int), h - 1)
    xi = np.minimum(((np.arange(tw * k) + .5) * w / (tw * k)).astype(int), w - 1)
    return c[yi][:, xi].reshape(th, k, tw, k, 3).mean((1, 3))


def tones(name, c):
    c = c.reshape(-1, 3)
    g = c[(c[:, 1] > c[:, 0]) & (c[:, 1] > c[:, 2] * 1.15)]
    lum = g @ np.array([.2126, .7152, .0722])
    g = g[np.argsort(lum)]
    n = len(g)
    print("TONES", name, [tuple(int(v * 255) for v in g[int(n * q) - 30:int(n * q) + 30].mean(0)) for q in (.1, .3, .5, .7, .9)])


ref = load(os.path.join(ROOT, "Docs", "Recovery", "Sources", "December_09_References", "police_ref_1.jpg"))
old = load(os.path.join(ROOT, "Artifacts", "NewCity", "Captures", "A3_dressed_square_day_1672x941.png"))
game, mid, close, lods = (load(os.path.join(ART, f"unity_{n}.png")) for n in ("street_game", "street_mid", "close", "lods"))
tones("ref 1", ref[325:690, 500:660])
for n, a in (("game", game), ("mid", mid), ("close", close)):
    tones(n, a)
G, W, H = 8, 824, 464
sheet = np.full((3 * H + 4 * G, 2 * W + 3 * G, 3), .08, np.float32)
cells = [crop(ref, 330, 300, 836, 470, W, H), crop(game, 418, 235, 836, 470, W, H),
         crop(old, 836, 235, 836, 470, W, H), crop(mid, 0, 0, 1672, 941, W, H),
         crop(close, 0, 0, 1672, 941, W, H), crop(lods, 0, 0, 1672, 941, W, H)]
for i, c in enumerate(cells):
    y, x = G + (i // 2) * (H + G), G + (i % 2) * (W + G)
    sheet[y:y + H, x:x + W] = c
out = bpy.data.images.new("sheet", sheet.shape[1], sheet.shape[0])
out.pixels.foreach_set(np.dstack([sheet[::-1], np.ones(sheet.shape[:2], np.float32)]).astype(np.float32).ravel())
out.file_format = "PNG"
out.filepath_raw = os.path.join(ART, "review_sheet.png")
out.save()
