"""WP6c foliage atlas: every leaf is modelled and rendered here (own work, no downloads).

  blender.exe -b --factory-startup --python atlas.py -- <out.png>
1024 x 1024 RGBA, straight alpha, colour bled past the leaf edges. UV regions (origin bottom left):
  A  (0.0, 0.5)-(0.5, 1.0)     leaf spray, lobed plane leaves          alpha card
  B  (0.5, 0.5)-(1.0, 1.0)     leaf spray, oval lime leaves            alpha card
  C  (0.0, 0.0)-(0.5, 0.5)     whole leaf clump, used by LOD2          alpha card
  bark (0.5, 0.0)-(0.625, 0.5) opaque
  D  (0.625, 0.0)-(1.0, 0.375) dense leaf wall: hedges, crown cores    opaque
"""
import math
import os
import random
import sys

import bpy
import numpy as np

OUT = sys.argv[sys.argv.index("--") + 1]
TMP = os.path.join(os.path.dirname(OUT), "_tile.png")
SS = 2
PLANE = [(0, 0), (.10, .10), (.36, .12), (.30, .30), (.50, .48), (.27, .56), (.20, .74), (0, 1)]      # right half outline
LIME = [(0, 0), (.20, .06), (.34, .24), (.36, .44), (.27, .68), (.12, .88), (0, 1)]
HILITE, LIGHT, MID = (180, 190, 112), (142, 158, 90), (92, 118, 62)


def lin(c):
    c = np.asarray(c, float) / 255
    return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)


class Leaves:
    def __init__(self):
        self.v, self.f, self.c = [], [], []

    def leaf(self, x, y, z, ang, size, shape, col, bright, rnd):
        ca, sa = math.cos(ang), math.sin(ang)
        wide = rnd.uniform(.75, 1.1)                       # foreshortened leaves
        for side in (1, -1):
            # the half facing the top left of the tile is lighter: a fold along the midrib
            face = ca * side * -.5 + sa * side * -.5
            b = bright * (1.0 + .24 * face + rnd.uniform(-.04, .04))
            n0 = len(self.v)
            for px, py in shape:
                lx, ly = px * side * wide * size, py * size
                self.v.append((x + lx * sa + ly * ca, y - lx * ca + ly * sa, z + .002 * abs(px)))
            n = len(shape)
            self.f.append(tuple(range(n0, n0 + n)))
            self.c.append(tuple(lin(col) * b))
        # midrib
        n0 = len(self.v)
        w = .018 * size
        for lx, ly in ((-w, 0), (w, 0), (0, .9 * size)):
            self.v.append((x + lx * sa + ly * ca, y - lx * ca + ly * sa, z + .004))
        self.f.append((n0, n0 + 1, n0 + 2))
        self.c.append(tuple(lin(col) * bright * 1.35))


def mixc(a, b, t):
    return tuple(a[i] + (b[i] - a[i]) * t for i in range(3))


def spray(seed, shape, n, size, radius):
    """Layered leaves, dark and deep first, bright on top, tips pointing outwards."""
    rnd, L = random.Random(seed), Leaves()
    for i in range(n):
        t = i / (n - 1)
        r = radius * math.sqrt((i * .7548777 + rnd.uniform(0, .1)) % 1.0) * (1.0 - .2 * t)
        a = i * .5698403 * math.tau + rnd.uniform(-.4, .4)
        ang = a + rnd.uniform(-.8, .8)
        s = size * rnd.uniform(.8, 1.15)
        x, y = r * math.cos(a) - .4 * s * math.cos(ang), r * math.sin(a) - .4 * s * math.sin(ang)
        col = mixc(MID, LIGHT, min(1, t * 1.2 + rnd.uniform(-.2, .2))) if rnd.random() > .16 * t else HILITE
        L.leaf(x, y, i * .01, ang, s, shape, col, .34 + .66 * t ** .8, rnd)
    return L


def clump(seed, n=260):
    """A whole puff seen from outside: rim darker, centre bright; carries its own soft volume."""
    rnd, L = random.Random(seed), Leaves()
    for i in range(n):
        t = i / (n - 1)
        r = .42 * math.sqrt((i * .7548777) % 1.0) * (1 - .12 * t)
        a = i * .5698403 * math.tau + rnd.uniform(-.3, .3)
        ang, s = a + rnd.uniform(-1, 1), .135 * rnd.uniform(.8, 1.2)
        rim = 1 - .38 * (r / .42) ** 2
        col = mixc(MID, LIGHT, min(1, max(0, t + rnd.uniform(-.25, .25)))) if rnd.random() > .13 * t else HILITE
        L.leaf(r * math.cos(a) - .4 * s * math.cos(ang), r * math.sin(a) - .4 * s * math.sin(ang), i * .01, ang, s,
               PLANE if i % 3 else LIME, col, (.36 + .64 * t) * rim, rnd)
    return L


def wall(seed, n=420):
    rnd, L = random.Random(seed), Leaves()
    L.v += [(-1, -1, -.1), (1, -1, -.1), (1, 1, -.1), (-1, 1, -.1)]
    L.f.append((0, 1, 2, 3))
    L.c.append(tuple(lin((34, 48, 18))))
    for i in range(n):
        t = i / (n - 1)
        x, y = (i * .7548777) % 1.0 * 1.1 - .55, (i * .5698403) % 1.0 * 1.1 - .55
        col = mixc(MID, LIGHT, min(1, max(0, t + rnd.uniform(-.3, .2)))) if rnd.random() > .08 else HILITE
        L.leaf(x, y, i * .005, rnd.uniform(0, math.tau), .105 * rnd.uniform(.8, 1.2), LIME, col, .36 + .6 * t, rnd)
    return L


def render(L, px):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    me = bpy.data.meshes.new("l")
    me.from_pydata(L.v, [], L.f)
    at = me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
    for p, c in zip(me.polygons, L.c):
        for li in p.loop_indices:
            at.data[li].color = (*c, 1)
    m = bpy.data.materials.new("e")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    o, e, a = (nt.nodes.new(x) for x in ("ShaderNodeOutputMaterial", "ShaderNodeEmission", "ShaderNodeVertexColor"))
    a.layer_name = "Col"
    nt.links.new(a.outputs[0], e.inputs[0])
    nt.links.new(e.outputs[0], o.inputs[0])
    me.materials.append(m)
    sc = bpy.context.scene
    sc.collection.objects.link(bpy.data.objects.new("l", me))
    cam = bpy.data.cameras.new("c")
    cam.type, cam.ortho_scale, cam.clip_end = "ORTHO", 1.0, 100
    co = bpy.data.objects.new("c", cam)
    co.location = (0, 0, 20)
    sc.collection.objects.link(co)
    sc.camera = co
    r = sc.render
    r.engine = "BLENDER_EEVEE"
    r.resolution_x = r.resolution_y = px * SS
    r.film_transparent = True
    r.image_settings.file_format, r.image_settings.color_mode = "PNG", "RGBA"
    sc.view_settings.view_transform = "Standard"
    r.filepath = TMP
    bpy.ops.render.render(write_still=True)
    im = bpy.data.images.load(TMP)
    t = np.array(im.pixels[:], np.float32).reshape(px * SS, px * SS, 4)
    t[..., :3] *= t[..., 3:]
    t = t.reshape(px, SS, px, SS, 4).mean((1, 3))
    t[..., :3] /= np.maximum(t[..., 3:], 1e-4)
    return t


def bleed(t, steps=48):
    """Fill the colour of transparent texels from their neighbours so mips have no dark fringe."""
    rgb, ok = t[..., :3] * (t[..., 3:] > .3), (t[..., 3] > .3).astype(np.float32)
    for _ in range(steps):
        s, w = np.zeros_like(rgb), np.zeros_like(ok)
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            s += np.roll(rgb * ok[..., None], (dy, dx), (0, 1))
            w += np.roll(ok, (dy, dx), (0, 1))
        new = (ok == 0) & (w > 0)
        rgb[new] = s[new] / w[new][:, None]
        ok[new] = 1
    mean = rgb[ok > 0].mean(0)
    rgb[ok == 0] = mean
    return np.dstack([rgb, t[..., 3]])


def bark(w, h):
    rng = np.random.default_rng(5)
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    v = np.zeros((h, w), np.float32)
    for fx, fy, amp in ((4, 1, .5), (9, 3, .35), (19, 7, .25), (40, 24, .15)):
        g = rng.random((fy + 1, fx))
        gx, gy = x / w * fx, y / h * fy
        x0, y0 = gx.astype(int), gy.astype(int)
        tx, ty = gx - x0, gy - y0
        x1 = (x0 + 1) % fx
        v += amp * ((g[y0, x0] * (1 - tx) + g[y0, x1] * tx) * (1 - ty) + (g[np.minimum(y0 + 1, fy), x0] * (1 - tx) + g[np.minimum(y0 + 1, fy), x1] * tx) * ty)
    v = (v - v.min()) / (v.max() - v.min())
    a, b = np.array((62, 50, 38)) / 255, np.array((138, 120, 96)) / 255
    return np.dstack([a + (b - a) * v[..., None], np.ones((h, w))]).astype(np.float32)


at = np.zeros((1024, 1024, 4), np.float32)                  # row 0 = bottom, as Blender stores it
at[512:, :512] = bleed(render(spray(3, PLANE, 64, .25, .39), 512))
at[512:, 512:] = bleed(render(spray(8, LIME, 80, .20, .42), 512))
at[:512, :512] = bleed(render(clump(5), 512))
d = render(wall(4), 384)
d[..., 3] = 1
at[:384, 640:] = d
at[384:512, 640:] = (*d[..., :3].mean((0, 1)), 1)
at[:512, 512:640] = bark(128, 512)
im = bpy.data.images.new("T_Foliage_Atlas", 1024, 1024, alpha=True)
im.pixels.foreach_set(np.clip(at, 0, 1).ravel())
im.file_format = "PNG"
im.filepath_raw = OUT
im.save()
os.remove(TMP)
for n, t in (("A", at[512:, :512]), ("B", at[512:, 512:]), ("C", at[:512, :512])):
    print("ATLAS", n, "coverage %.2f" % (t[..., 3] > .4).mean())
grey = at.copy()                                             # cut-out preview for the report
grey[..., :3] = np.where(at[..., 3:] > .4, at[..., :3], .75)
grey[..., 3] = 1
im.pixels.foreach_set(np.clip(grey, 0, 1).ravel())
im.filepath_raw = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", "..", "Artifacts", "NewCity", "Art", "trees", "atlas_preview.png")
im.save()
