"""M_Livery_Police atlas (2048 x 1024): Battenburg checks, POLICE text, chevrons, tape, plates,
grille, wheel rims and solid paint/plastic/rubber swatches for every vehicle and the police props.

Layout in 128 px cells, (col, row) with row 0 at the bottom (v = 0):
  rows 6-7    Battenburg strip, 16 checks x 2 rows (row 7 starts blue, row 6 starts yellow)
  row 5       POLICE blue on white (cols 0-7) | mirrored, for bonnets (cols 8-15)
  row 4       POLICE white on navy (cols 0-7) | police cordon tape (cols 8-15)
  rows 2-3    chevrons cols 0-3 | TAXI 4-5 (row 3) | grille 4-5 (row 2) | alloy rim 6-7 |
              steel rim 8-9 | bus destination 10-15 (row 3) | front plate 10-13 (row 2)
  row 1       rear plate cols 10-13, swatches cols 0-9
  row 0       solid swatches (paint, plastics, rubber, lenses, chrome)
Writes T_Livery_Police_BaseColor.png and T_Livery_Police_Mask.png (URP mask map:
R metallic, G AO, B detail mask, A smoothness).
"""
import math
import os

import bpy
import numpy as np

W = 2048
H = 1024
N = W
C = 128


def _r(c0, r0, cw, rh):
    return (c0 * C / W, r0 * C / H, (c0 + cw) * C / W, (r0 + rh) * C / H)


REG = {
    "batt2": _r(0, 6, 16, 2), "batt1": _r(0, 7, 16, 1),
    "police": _r(0, 5, 8, 1), "police_mir": _r(8, 5, 8, 1),
    "police_navy": _r(0, 4, 8, 1), "tape": _r(8, 4, 4, 1),
    "roofid_a": _r(12, 4, 2, 1), "roofid_b": _r(14, 4, 2, 1), "glass_grad": _r(14, 1, 1, 1),
    "chevron": _r(0, 2, 4, 2), "taxi": _r(4, 3, 2, 1), "grille": _r(4, 2, 2, 1),
    "rim": _r(6, 2, 2, 2), "rim_steel": _r(8, 2, 2, 2), "dest": _r(10, 3, 6, 1),
    "plate_f": _r(10, 2, 4, 1), "plate_r": _r(10, 1, 4, 1),
}

# name: ((col, row), sRGB 0-255, smoothness, metallic)
SW = {
    "white": ((0, 0), (238, 238, 234), 0.8, 0), "silver": ((1, 0), (168, 172, 176), 0.8, 0.3),
    "black": ((2, 0), (18, 19, 21), 0.82, 0), "red": ((3, 0), (150, 18, 20), 0.8, 0),
    "blue": ((4, 0), (24, 58, 128), 0.8, 0), "green": ((5, 0), (24, 62, 40), 0.8, 0),
    "grey": ((6, 0), (88, 92, 96), 0.78, 0.1), "navy": ((7, 0), (24, 30, 50), 0.7, 0),
    "yellow": ((8, 0), (224, 228, 10), 0.45, 0), "pblue": ((9, 0), (16, 48, 140), 0.45, 0),
    "cream": ((10, 0), (226, 214, 176), 0.7, 0), "busred": ((11, 0), (168, 22, 26), 0.75, 0),
    "orange": ((12, 0), (240, 92, 14), 0.5, 0), "interior": ((13, 0), (28, 29, 31), 0.15, 0),
    "rubber": ((14, 0), (24, 24, 26), 0.1, 0), "plastic": ((15, 0), (36, 37, 40), 0.35, 0),
    "chrome": ((0, 1), (200, 204, 208), 0.88, 1.0), "lens_red": ((1, 1), (120, 12, 14), 0.9, 0),
    "lens_clear": ((2, 1), (190, 196, 200), 0.92, 0.2), "lens_blue": ((3, 1), (20, 40, 120), 0.9, 0),
    "lens_amber": ((4, 1), (200, 110, 10), 0.9, 0), "hivis": ((5, 1), (210, 230, 20), 0.4, 0),
    "under": ((6, 1), (20, 20, 21), 0.1, 0), "refl_white": ((7, 1), (245, 245, 245), 0.5, 0),
    "darkgrey": ((8, 1), (52, 54, 58), 0.4, 0.2), "maroon": ((9, 1), (92, 20, 30), 0.8, 0),
    # WP5b: 64 px quarter swatches (col, row, quarter) in the two free cells (15,1) and (14,2)/(15,2);
    # the old glass cells (10,1)/(11,1) lay under the rear plate and are gone.
    "glass": ((15, 1, 0), (30, 40, 56), 0.95, 0), "glass_light": ((15, 1, 1), (70, 84, 96), 0.95, 0),
    "yellowp": ((15, 1, 2), (232, 186, 30), 0.8, 0), "skyblue": ((15, 1, 3), (84, 140, 196), 0.8, 0),
    "orangep": ((14, 2, 0), (214, 96, 30), 0.8, 0), "teal": ((14, 2, 1), (26, 110, 112), 0.8, 0),
    "beige": ((14, 2, 2), (196, 180, 150), 0.75, 0), "purple": ((14, 2, 3), (78, 40, 98), 0.8, 0),
    "darkblue": ((15, 2, 0), (20, 30, 74), 0.82, 0), "vanwhite": ((15, 2, 1), (228, 230, 228), 0.7, 0),
    "lime": ((15, 2, 2), (150, 180, 40), 0.8, 0), "arch": ((15, 2, 3), (30, 31, 34), 0.25, 0),
}

BLUE = (16, 48, 140)
YELLOW = (224, 228, 10)
WHITE = (240, 240, 236)
NAVY = (24, 30, 50)
RED = (200, 22, 26)


def _cell(pos):
    """(x0, y0, size) in px of a swatch: whole cell (c, r) or quarter (c, r, q)."""
    if len(pos) == 2:
        return pos[0] * C, pos[1] * C, C
    c, r, q = pos
    return c * C + (q % 2) * C // 2, r * C + (q // 2) * C // 2, C // 2


def sw(name):
    x0, y0, n = _cell(SW[name][0])
    return ((x0 + n / 2) / W, (y0 + n / 2) / H)


def ruv(region, fu, fv, inset=0.004):
    u0, v0, u1, v1 = REG[region]
    fu = min(1.0, max(0.0, fu))
    fv = min(1.0, max(0.0, fv))
    iu, iv = 1.5 / W, 1.5 / H
    return (u0 + iu + (u1 - u0 - 2 * iu) * fu, v0 + iv + (v1 - v0 - 2 * iv) * fv)


def batt_uv(k, fz, rows):
    """k = check index along the side (float), fz = 0..1 up the band."""
    if rows == 2:
        return (k * C / W, (6 * C + 2 * C * fz) / H)
    return (k * C / W, (7 * C + C * fz) / H)


# ---------------------------------------------------------------- text masks (Workbench render)

def text_masks(items):
    """items: {key: (text, w, h, fill)} -> {key: float array (h, w) coverage 0..1, row 0 = bottom}."""
    scn = bpy.context.scene
    scn.render.engine = "BLENDER_WORKBENCH"
    scn.display.shading.light = "FLAT"
    scn.display.shading.color_type = "SINGLE"
    scn.display.shading.single_color = (1, 1, 1)
    scn.display.render_aa = "16"
    scn.render.film_transparent = True
    scn.view_settings.view_transform = "Standard"
    scn.render.image_settings.file_format = "PNG"
    scn.render.image_settings.color_mode = "RGBA"
    scn.render.resolution_percentage = 100
    cd = bpy.data.cameras.new("txtcam")
    cd.type = "ORTHO"
    cam = bpy.data.objects.new("txtcam", cd)
    scn.collection.objects.link(cam)
    scn.camera = cam
    # Blender's built-in font only (free licence, no system fonts baked into game art);
    # the curve offset makes it bold.
    out = {}
    tmp = os.path.join(bpy.app.tempdir or os.environ.get("TEMP", "."), "wp5_txt.png")
    for key, (text, w, h, fill) in items.items():
        cu = bpy.data.curves.new("t", "FONT")
        cu.body = text
        cu.align_x = "CENTER"
        cu.align_y = "CENTER"
        cu.size = 1.0
        cu.offset = 0.03
        ob = bpy.data.objects.new("t", cu)
        scn.collection.objects.link(ob)
        bpy.context.view_layer.update()
        bb = [ob.matrix_world @ __import__("mathutils").Vector(c) for c in ob.bound_box]
        x0, x1 = min(p.x for p in bb), max(p.x for p in bb)
        y0, y1 = min(p.y for p in bb), max(p.y for p in bb)
        dx, dy = (x1 - x0), (y1 - y0)
        scale = max(dx / fill[0], dy / fill[1] * (w / h))
        if w < h:
            scale = max(dx / fill[0] * (h / w), dy / fill[1])
        cd.ortho_scale = scale
        cam.location = ((x0 + x1) / 2, (y0 + y1) / 2, 10)
        cam.rotation_euler = (0, 0, 0)
        scn.render.resolution_x, scn.render.resolution_y = w, h
        scn.render.filepath = tmp
        bpy.ops.render.render(write_still=True)
        img = bpy.data.images.load(tmp, check_existing=False)
        arr = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)[:, :, 3].copy()
        bpy.data.images.remove(img)
        bpy.data.objects.remove(ob, do_unlink=True)
        bpy.data.curves.remove(cu)
        out[key] = arr
    bpy.data.objects.remove(cam, do_unlink=True)
    bpy.data.cameras.remove(cd)
    return out


# ---------------------------------------------------------------- painting

def _px(region):
    u0, v0, u1, v1 = REG[region]
    return int(round(u0 * W)), int(round(v0 * H)), int(round(u1 * W)), int(round(v1 * H))


def build(outdir):
    col = np.zeros((H, W, 3), dtype=np.float32)
    msk = np.zeros((H, W, 4), dtype=np.float32)
    msk[:, :, 1] = 1.0
    msk[:, :, 3] = 0.5
    col[:, :] = np.array((120, 120, 120)) / 255.0

    def fill(x0, y0, x1, y1, rgb, smooth=0.5, metal=0.0):
        col[y0:y1, x0:x1] = np.array(rgb[:3]) / 255.0
        msk[y0:y1, x0:x1, 0] = metal
        msk[y0:y1, x0:x1, 3] = smooth

    def blend(x0, y0, mask, rgb):
        h, w = mask.shape
        m = mask[:, :, None]
        col[y0:y0 + h, x0:x0 + w] = col[y0:y0 + h, x0:x0 + w] * (1 - m) + (np.array(rgb) / 255.0) * m

    # swatches
    for name, (pos, rgb, sm, me) in SW.items():
        x0, y0, n = _cell(pos)
        fill(x0, y0, x0 + n, y0 + n, rgb, sm, me)

    # Battenburg 16 x 2
    for k in range(16):
        top = BLUE if k % 2 == 0 else YELLOW
        bot = YELLOW if k % 2 == 0 else BLUE
        fill(k * C, 7 * C, (k + 1) * C, 8 * C, top, 0.45)
        fill(k * C, 6 * C, (k + 1) * C, 7 * C, bot, 0.45)
    # faint retro-reflective sheet texture on the checks
    rng = np.random.default_rng(7)
    noise = rng.normal(0.0, 0.012, (2 * C, W, 1)).astype(np.float32)
    col[6 * C:8 * C, :] = np.clip(col[6 * C:8 * C, :] + noise, 0, 1)

    masks = text_masks({
        "police": ("POLICE", 1024, 128, (0.9, 0.74)),
        "police_s": ("POLICE", 352, 128, (0.92, 0.62)),
        "taxi": ("TAXI", 256, 128, (0.8, 0.72)),
        "dest": ("12  TOWN CENTRE", 768, 128, (0.92, 0.6)),
        "plate_f": ("HB23 RFC", 512, 128, (0.86, 0.66)),
        "plate_r": ("HN71 KXE", 512, 128, (0.86, 0.66)),
        "plate_r2": ("PO19 LCE", 512, 128, (0.86, 0.66)),
        "roofid_a": ("H21", 256, 128, (0.86, 0.8)),
        "roofid_b": ("H47", 256, 128, (0.86, 0.8)),
    })

    x0, y0, x1, y1 = _px("police")
    fill(x0, y0, x1, y1, WHITE, 0.6)
    blend(x0, y0, masks["police"], BLUE)
    x0, y0, x1, y1 = _px("police_mir")
    fill(x0, y0, x1, y1, WHITE, 0.6)
    blend(x0, y0, np.fliplr(masks["police"]), BLUE)
    x0, y0, x1, y1 = _px("police_navy")
    fill(x0, y0, x1, y1, NAVY, 0.55)
    blend(x0, y0, masks["police"], WHITE)

    # cordon tape: white with blue diagonal bands and POLICE
    x0, y0, x1, y1 = _px("tape")
    fill(x0, y0, x1, y1, WHITE, 0.55)
    yy, xx = np.mgrid[0:C, 0:(x1 - x0)]
    band = ((xx + yy * 0.6) % 512) < 140
    tape = np.zeros((C, x1 - x0), dtype=np.float32)
    tape[band] = 1.0
    blend(x0, y0, tape, BLUE)
    blend(x0 + 150, y0, masks["police_s"], BLUE)

    # WP5b roof ID numbers (UK air-support markings): black on white, read from above
    for reg, key in (("roofid_a", "roofid_a"), ("roofid_b", "roofid_b")):
        x0, y0, x1, y1 = _px(reg)
        fill(x0, y0, x1, y1, (236, 236, 232), 0.5)
        blend(x0, y0, masks[key], (14, 14, 16))

    # WP5b tinted glass: dark navy at the belt, lighter sky reflection at the top, one soft diagonal streak
    x0, y0, x1, y1 = _px("glass_grad")
    yy, xx = np.mgrid[0:(y1 - y0), 0:(x1 - x0)]
    fy = yy / float(y1 - y0 - 1)
    fx = xx / float(x1 - x0 - 1)
    base = np.array((18, 28, 46)) / 255.0
    sky = np.array((96, 124, 152)) / 255.0
    g = (fy ** 1.6)[:, :, None]
    img = base * (1 - g) + sky * g
    streak = np.exp(-((fx - 0.55 + (fy - 0.5) * 0.9) / 0.07) ** 2)[:, :, None] * 0.22
    col[y0:y1, x0:x1] = np.clip(img + streak, 0, 1)
    msk[y0:y1, x0:x1, 0] = 0.0
    msk[y0:y1, x0:x1, 3] = 0.95

    # chevrons (pointing up), red / yellow
    x0, y0, x1, y1 = _px("chevron")
    yy, xx = np.mgrid[0:(y1 - y0), 0:(x1 - x0)]
    v = (np.abs(xx - (x1 - x0) / 2.0) + yy * 1.0) // 72
    chev = (v % 2 == 0).astype(np.float32)
    fill(x0, y0, x1, y1, YELLOW, 0.45)
    blend(x0, y0, chev, RED)

    # TAXI sign
    x0, y0, x1, y1 = _px("taxi")
    fill(x0, y0, x1, y1, (250, 200, 20), 0.6)
    blend(x0, y0, masks["taxi"], (15, 15, 15))

    # grille: frame + horizontal slats
    x0, y0, x1, y1 = _px("grille")
    fill(x0, y0, x1, y1, (14, 14, 16), 0.3)
    for s in range(y0 + 10, y1 - 8, 14):
        fill(x0 + 10, s, x1 - 10, s + 6, (58, 60, 64), 0.45)
    fill(x0, y0, x1, y0 + 6, (70, 72, 76), 0.6)
    fill(x0, y1 - 6, x1, y1, (70, 72, 76), 0.6)
    fill(x0, y0, x0 + 6, y1, (70, 72, 76), 0.6)
    fill(x1 - 6, y0, x1, y1, (70, 72, 76), 0.6)

    # alloy rim (5 spokes) and steel rim
    for reg, spokes in (("rim", 5), ("rim_steel", 0)):
        x0, y0, x1, y1 = _px(reg)
        n = x1 - x0
        yy, xx = np.mgrid[0:n, 0:n]
        dx = (xx - n / 2 + 0.5) / (n / 2)
        dy = (yy - n / 2 + 0.5) / (n / 2)
        rr = np.sqrt(dx * dx + dy * dy)
        ang = np.arctan2(dy, dx)
        img = np.zeros((n, n, 3), dtype=np.float32) + np.array((26, 26, 28)) / 255.0
        sm = np.full((n, n), 0.3, dtype=np.float32)
        me = np.zeros((n, n), dtype=np.float32)
        silver = np.array((178, 182, 186)) / 255.0
        if spokes:
            spoke = (np.cos(ang * spokes) > 0.55) & (rr < 0.86)
            ring = (rr > 0.84) & (rr < 1.0)
            hub = rr < 0.24
            sel = spoke | ring | hub
            img[sel] = silver
            img[(rr < 0.09)] = np.array((60, 62, 66)) / 255.0
            sm[sel] = 0.75
            me[sel] = 1.0
        else:
            sel = rr < 1.0
            img[sel] = np.array((120, 124, 128)) / 255.0
            holes = (np.abs(rr - 0.62) < 0.08) & (np.cos(ang * 8) > 0.6)
            img[holes] = np.array((20, 20, 22)) / 255.0
            img[rr < 0.3] = np.array((90, 92, 96)) / 255.0
            sm[sel] = 0.5
            me[sel] = 0.8
        col[y0:y1, x0:x1] = img
        msk[y0:y1, x0:x1, 0] = me
        msk[y0:y1, x0:x1, 3] = sm

    # bus destination
    x0, y0, x1, y1 = _px("dest")
    fill(x0, y0, x1, y1, (12, 12, 12), 0.8)
    blend(x0, y0, masks["dest"], (255, 150, 20))

    # number plates (front white, rear yellow) with a thin black border
    for reg, bg, key in (("plate_f", (242, 242, 238), "plate_f"), ("plate_r", (250, 206, 20), "plate_r")):
        x0, y0, x1, y1 = _px(reg)
        fill(x0, y0, x1, y1, (20, 20, 20), 0.5)
        fill(x0 + 4, y0 + 4, x1 - 4, y1 - 4, bg, 0.7)
        blend(x0, y0, masks[key], (16, 16, 16))

    os.makedirs(outdir, exist_ok=True)
    for name, arr in (("T_Livery_Police_BaseColor", np.concatenate([col, np.ones((H, W, 1), np.float32)], 2)),
                      ("T_Livery_Police_Mask", msk)):
        img = bpy.data.images.new(name, W, H, alpha=True)
        img.pixels.foreach_set(arr.astype(np.float32).ravel())
        path = os.path.join(outdir, name + ".png")
        img.filepath_raw = path
        img.file_format = "PNG"
        img.save()
        bpy.data.images.remove(img)
        print("wrote", path, flush=True)
