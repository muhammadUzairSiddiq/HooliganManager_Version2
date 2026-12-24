"""24 Dec: crew avatars. Studio portraits of the WP6b Mixamo bodies in the Home kit, one look per lad.
blender -b --factory-startup --python lad_avatars.py -- --out DIR [--only 3,5] [--px 512] [--samples 48] [--tex DIR [--texonly]]
Each look = body + face shape + skin tone + hair/beard strands + headwear + scarf. --tex also writes the matching in-game albedo."""
import bpy, bmesh, sys, os, math, random
import numpy as np
from mathutils import Vector, Matrix, Euler, noise
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '../../../..'))
SRC = ROOT + '/Assets/NewCity/Art/Characters/WP6b/Characters/'
args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
def arg(n, d): return args[args.index(n) + 1] if n in args else d
OUT = os.path.abspath(arg('--out', ROOT + '/.utmp/avatars')); PX = int(arg('--px', 512)); SAMPLES = int(arg('--samples', 48)); TEX = arg('--tex', None); TEX = TEX and os.path.abspath(TEX)
TEXONLY = '--texonly' in args   # only the street albedo and hat, no picture
ONLY = [int(x) for x in arg('--only', '').split(',') if x]
GREEN, DARK, WHITE, NAVY, GOLD, GREY = (.012, .19, .045), (.012, .02, .022), (.75, .75, .72), (.012, .022, .05), (.62, .33, .03), (.12, .13, .14)
BLACK, BROWN, DBROWN, BLOND, GINGER, SILVER = (.012, .010, .009), (.075, .038, .018), (.030, .016, .009), (.36, .21, .085), (.30, .085, .022), (.30, .29, .28)
CREAM, TEAL, RED = (.60, .52, .38), (.01, .16, .17), (.30, .02, .02)
FAIR, PALE, WARM, TAN, OLIVE, BROWNS, DARKS, DEEP = (1, .95, .91), (1.03, .97, .94), (.97, .88, .82), (.84, .70, .60), (.72, .57, .46), (.52, .37, .28), (.40, .28, .21), (.32, .22, .165)
def look(body, skin, hair, beard=None, hat=None, scarf=None, glasses=None, kit='plain', shape=(1, 1, 1, 1, 1)):
    """hair (style, colour) | beard (style, mm, colour) | hat (kind, colour, band) | glasses (kind, colour) | shape head width, jaw width, chin, nose, brow"""
    return dict(body=body, skin=skin, hair=hair, beard=beard, hat=hat, scarf=scarf, glasses=glasses, kit=kit, shape=shape)
WIDE, SLIM, SQUARE, BIGNOSE, ROUND = (1.05, 1.13, 1.04, 1.08, 1), (.96, .93, .98, .97, 1), (1.02, 1.12, 1.03, 1.0, 1), (1, 1.0, 1.02, 1.22, 1), (1.05, 1.05, .98, 1.04, 1)
L = [   # 0 = the firm leader; the order is the order recruits get them, so neighbours differ in body, skin, hair and headwear
 look('Josh', FAIR, ('fade', DBROWN), ('stubble', 3, DBROWN), shape=SQUARE),
 look('Remy', FAIR, ('own', None)),
 look('Brian', DARKS, ('buzz', BLACK), ('full', 4, BLACK), ('beanie', GREEN, WHITE)),
 look('Megan', FAIR, ('crop', BLOND), kit='hoops'),
 look('Brian', PALE, ('none', None), ('full', 18, GINGER), shape=WIDE),
 look('Remy', OLIVE, ('quiff', BLACK), ('full', 6, BLACK), kit='sash', shape=SQUARE),
 look('Brian', WARM, ('buzz', DBROWN), ('stubble', 3, DBROWN), ('cap', GREEN, WHITE), shape=SLIM),
 look('Remy', WARM, ('short', BROWN), ('tash', 7, BROWN), ('flat', GREY, GREY), (GREEN, WHITE), shape=BIGNOSE),
 look('Megan', BROWNS, ('afro', BLACK), scarf=(GREEN, GOLD)),
 look('Brian', FAIR, ('buzz', SILVER), ('full', 11, SILVER), glasses=('square', BLACK), shape=ROUND),
 look('Remy', DEEP, ('curly', BLACK), ('goatee', 5, BLACK), kit='hoops'),
 look('Josh', OLIVE, ('slick', BLACK), ('full', 5, BLACK), glasses=('aviator', GOLD), shape=SLIM),
 look('Megan', PALE, ('crop', GINGER), hat=('beanie', NAVY, GREEN)),
 look('Brian', TAN, ('mohawk', BLACK), ('stubble', 3, BLACK), kit='stripes', shape=SQUARE),
 look('Remy', PALE, ('fade', GINGER), ('full', 9, GINGER), scarf=(DARK, GREEN), shape=ROUND),
 look('Brian', DEEP, ('none', None), ('goatee', 6, BLACK), glasses=('round', GOLD), kit='hoops', shape=WIDE),
 look('Remy', TAN, ('short', DBROWN), None, ('bucket', GREEN, WHITE), kit='sash'),
 look('Megan', OLIVE, ('bob', DBROWN), glasses=('round', BLACK)),
 look('Josh', PALE, ('short', BLOND), None, scarf=(GREEN, WHITE), shape=SLIM),
 look('Brian', WARM, ('receding', BROWN), ('tash', 9, BROWN), kit='dark', shape=ROUND),
 look('Remy', BROWNS, ('buzz', BLACK), ('stubble', 3, BLACK), ('cap', NAVY, GREEN), shape=SQUARE),
 look('Brian', FAIR, ('quiff', BLOND), None, kit='hoops', shape=SLIM),
 look('Megan', WARM, ('bob', GINGER), scarf=(GREEN, CREAM), kit='dark'),
 look('Remy', FAIR, ('slick', SILVER), ('full', 8, SILVER), shape=BIGNOSE),
 look('Brian', OLIVE, ('curly', DBROWN), ('full', 7, DBROWN), kit='sash'),
 look('Josh', DARKS, ('fade', BLACK), ('goatee', 4, BLACK), ('flat', DARK, DARK)),
 look('Remy', PALE, ('mohawk', GREEN), None, kit='dark', shape=SLIM),
 look('Brian', TAN, ('buzz', BLACK), ('full', 10, BLACK), ('bucket', NAVY, WHITE), shape=WIDE),
 look('Megan', DEEP, ('buzz', BLACK), glasses=('aviator', GOLD), kit='stripes'),
 look('Remy', WARM, ('receding', GINGER), ('full', 14, GINGER), glasses=('square', DBROWN), shape=WIDE),
 look('Brian', PALE, ('short', DBROWN), ('tash', 6, DBROWN), scarf=(NAVY, GREEN), shape=SQUARE),
 look('Remy', DARKS, ('short', BLACK), None, ('beanie', DARK, GOLD), kit='stripes', shape=ROUND),
 look('Megan', FAIR, ('bob', BLACK), hat=('cap', GREEN, GOLD)),
 look('Brian', BROWNS, ('fade', BLACK), ('stubble', 3, BLACK), kit='sash', shape=SLIM),
 look('Josh', TAN, ('curly', DBROWN), ('stubble', 3, DBROWN), shape=ROUND),
 look('Brian', FAIR, ('bald', None), ('full', 12, DBROWN), kit='hoops', shape=WIDE),
 look('Remy', FAIR, ('slick', GINGER), ('goatee', 9, GINGER), glasses=('round', GREY), shape=BIGNOSE),
 look('Brian', OLIVE, ('bald', None), ('stubble', 3, BLACK), ('beanie', GREEN, GREEN), (GREEN, WHITE), shape=SLIM),
 look('Megan', TAN, ('crop', DBROWN), hat=('bucket', DARK, GREEN), kit='sash'),
 look('Brian', DARKS, ('afro', BLACK), None, kit='plain', shape=ROUND),
 look('Remy', WARM, ('quiff', DBROWN), ('tash', 5, DBROWN), glasses=('aviator', GOLD), kit='stripes', shape=SQUARE),
 look('Brian', PALE, ('receding', SILVER), ('stubble', 4, SILVER), ('flat', BROWN, BROWN), (GREEN, CREAM), shape=BIGNOSE),
 look('Josh', WARM, ('buzz', GINGER), ('full', 13, GINGER), ('beanie', DARK, GREEN), shape=WIDE),
 look('Remy', DEEP, ('mohawk', BLACK), ('full', 4, BLACK), scarf=(GREEN, GOLD), shape=SQUARE),
 look('Megan', PALE, ('bob', BLOND), kit='stripes', shape=SLIM),
 look('Brian', OLIVE, ('none', None), ('tash', 11, BLACK), ('cap', DARK, GOLD), shape=WIDE),
 look('Remy', TAN, ('afro', DBROWN), ('goatee', 5, DBROWN), kit='plain', shape=BIGNOSE),
 look('Brian', WARM, ('short', BLOND), ('full', 6, BLOND), ('beanie', CREAM, GREEN), shape=SQUARE),
 look('Megan', DARKS, ('crop', SILVER), glasses=('square', BLACK), kit='dark'),
 look('Remy', PALE, ('buzz', DBROWN), None, ('bucket', CREAM, GREEN), (GREEN, WHITE), glasses=('round', BLACK), shape=SLIM),
]
for i_, l_ in enumerate(L): l_['turn'] = 20 if i_ % 2 == 0 else -20
S = bpy.context

def mat(name, col, rough=.8, sheen=0., bump=0., scale=300.):
    m = bpy.data.materials.new(name); m.use_nodes = True; p = m.node_tree.nodes['Principled BSDF']
    p.inputs['Base Color'].default_value = (*col, 1); p.inputs['Roughness'].default_value = rough
    if 'Sheen Weight' in p.inputs: p.inputs['Sheen Weight'].default_value = sheen
    if bump:
        nt = m.node_tree; n = nt.nodes.new('ShaderNodeTexNoise'); n.inputs['Scale'].default_value = scale; b = nt.nodes.new('ShaderNodeBump'); b.inputs['Strength'].default_value = bump; b.inputs['Distance'].default_value = .002
        nt.links.new(n.outputs[0], b.inputs['Height']); nt.links.new(b.outputs[0], p.inputs['Normal'])
    return m

def obj(name, verts, faces, m, smooth=True, sub=0):
    me = bpy.data.meshes.new(name); me.from_pydata([tuple(v) for v in verts], [], faces); me.update(); o = bpy.data.objects.new(name, me); S.scene.collection.objects.link(o)
    if m: me.materials.append(m)
    if smooth: me.polygons.foreach_set('use_smooth', [True] * len(me.polygons))
    if sub: s = o.modifiers.new('s', 'SUBSURF'); s.levels = s.render_levels = sub
    return o

def smoothstep(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

class Head:
    """measures taken on the bind pose: centre and radii of the skull above the ears"""
    def __init__(s, co, body):
        h = co[(co[:, 2] > 1.52) & (np.abs(co[:, 0]) < .13)]
        s.top = {'Remy': 1.755, 'Brian': 1.76, 'Megan': 1.735, 'Josh': 1.765}[body]
        zone = h[(h[:, 2] > s.top - .13) & (h[:, 2] < s.top - .07)]
        s.rx = np.percentile(np.abs(zone[:, 0]), 96); s.y0, s.y1 = np.percentile(zone[:, 1], 2), np.percentile(zone[:, 1], 98)
        s.cy = (s.y0 + s.y1) / 2; s.ry = (s.y1 - s.y0) / 2; s.cz = s.top - .105; s.rz = .105

# --- which part of the head a rest position belongs to (0..1 masks) ------------------------------------------------------
def scalp_mask(p, H, soft=.006, style=None):
    """hairline: high at the forehead, down in front of the ears, low at the nape"""
    y = (p[..., 1] - H.cy) / H.ry                     # -1 forehead .. +1 back
    line = np.interp(y, [-1.1, -.72, -.45, -.2, .15, .5, 1.1], [H.top - .036, H.top - .045, H.top - .066, H.top - .105, H.top - .135, H.top - .185, H.top - .20])
    side = np.abs(p[..., 0]) / H.rx
    line = line - np.where(y < -.45, smoothstep(.55, .95, side) * .02, 0)
    m = smoothstep(-soft, soft, p[..., 2] - line)
    if style == 'mohawk': m = m * smoothstep(.026, .020, np.abs(p[..., 0]))
    if style == 'receding': m = m * np.maximum(smoothstep(-.30, -.05, y), smoothstep(H.top - .040, H.top - .052, p[..., 2]) * smoothstep(-.72, -.5, y))
    return m

def beard_mask(p, H, style='full'):
    y = (p[..., 1] - H.cy) / H.ry; ax = np.abs(p[..., 0]); z = p[..., 2]; mouth = H.top - .178
    front = smoothstep(.02, -.12, y); jaw = smoothstep(mouth - .062, mouth - .044, z)
    chin = smoothstep(mouth - .016, mouth - .030, z) * front
    cheek = smoothstep(mouth + .016, mouth - .010, z - np.clip((ax - .036) * 1.0, 0, .050)) * smoothstep(.029, .046, ax) * smoothstep(.12, -.05, y)
    lip = mouth + .0165 - np.clip(ax - .010, 0, .03) * .35                    # the moustache droops towards the mouth corners
    tash = smoothstep(.0085, .002, np.abs(z - lip) + np.clip(ax - .016, 0, 1) * .30) * smoothstep(.036, .024, ax) * smoothstep(-.55, -.75, y)
    if style == 'tash': return tash
    if style == 'goatee': return np.maximum(np.maximum(chin * smoothstep(.034, .022, ax), tash), smoothstep(.026, .029, ax) * smoothstep(.037, .033, ax) * smoothstep(mouth + .014, mouth + .008, z) * smoothstep(mouth - .034, mouth - .028, z) * smoothstep(-.4, -.6, y)) * jaw
    m = np.maximum(np.maximum(chin, cheek), tash) * jaw
    return m * (.75 if style == 'stubble' else 1)
def raster(co, uv, tris, n):
    """rest position of every texel (n x n x 3, nan = empty)"""
    pos = np.full((n, n, 3), np.nan, np.float32)
    for t in range(len(tris)):
        a, b, c = uv[t] * n - .5; mn = np.floor(np.minimum(np.minimum(a, b), c) - .6).astype(int); mx = np.ceil(np.maximum(np.maximum(a, b), c) + .6).astype(int)
        mn = np.clip(mn, 0, n - 1); mx = np.clip(mx, 0, n - 1); d = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
        if abs(d) < 1e-9: continue
        X, Y = np.meshgrid(np.arange(mn[0], mx[0] + 1), np.arange(mn[1], mx[1] + 1))
        w0 = ((b[1] - c[1]) * (X - c[0]) + (c[0] - b[0]) * (Y - c[1])) / d; w1 = ((c[1] - a[1]) * (X - c[0]) + (a[0] - c[0]) * (Y - c[1])) / d; w2 = 1 - w0 - w1
        e = -.06; ok = (w0 >= e) & (w1 >= e) & (w2 >= e)
        if ok.any(): P = co[tris[t]]; pos[Y[ok], X[ok]] = (w0[ok, None] * P[0] + w1[ok, None] * P[1] + w2[ok, None] * P[2])
    return pos

def srgb(l): l = np.asarray(l, np.float32); return np.where(l <= .0031308, l * 12.92, 1.055 * np.power(np.maximum(l, 1e-6), 1 / 2.4) - .055)

def texture(look, H, co, uv, tris, i):
    im = bpy.data.images.load(SRC + f"Textures/T_WP6b_{look['body']}_Home.png"); n = im.size[0]; px = np.empty(n * n * 4, np.float32); im.pixels.foreach_get(px); px = px.reshape(n, n, 4); rgb = px[..., :3].copy()
    pos = raster(co, uv, tris, n); filled = ~np.isnan(pos[..., 0]); P = np.nan_to_num(pos, nan=-9.)
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]; lum = rgb.mean(-1)
    skin = smoothstep(.03, .10, r - b) * smoothstep(-.02, .02, r - g) * smoothstep(.10, .22, lum)
    V, U = np.meshgrid((np.arange(n) + .5) / n, (np.arange(n) + .5) / n, indexing='ij')
    if look['body'] == 'Remy': skin[(U > .73) & (V < .52)] = 0; skin[(V < .5) & (U < .5)] = 0
    if look['body'] == 'Megan': skin[(V < .26)] = 0
    head = filled & (P[..., 2] > H.top - .30) & (np.abs(P[..., 0]) < .14)
    # face skin of these scans is very smooth and pale: a little red in cheeks, nose and ears
    tone = np.array(look['skin'], np.float32)
    lin = np.power(np.clip(rgb, 0, 1), 2.2) * (np.power(tone, 1.0)); new = np.power(np.clip(lin, 0, 1), 1 / 2.2)
    rgb = rgb * (1 - skin[..., None]) + new * skin[..., None]
    style, hc = look['hair']; under = 0 if style in ('none', 'own', 'bald') else .78 if style == 'buzz' else .9
    if look['body'] in ('Megan', 'Josh') and head.any():   # their crop is painted dark: bring the scalp back to skin before the new hair
        sm = scalp_mask(P, H, .012) * head; ref = np.median(rgb[head & (skin > .8) & (P[..., 2] < H.top - .05) & (P[..., 1] < H.cy - .05)], axis=0) if (head & (skin > .8)).any() else np.array([.7, .5, .4])
        rgb = rgb * (1 - sm[..., None]) + ref * sm[..., None]
    if hc and under:
        m = scalp_mask(P, H, style=style) * head * under
        if style in ('fade', 'mohawk'): m = np.maximum(m, scalp_mask(P, H, .012) * head * .45)
        nz = np.random.default_rng(i).random((n, n))[..., None] * .25 + .85
        rgb = rgb * (1 - m[..., None]) + srgb(np.array(hc) * 1.15) * nz * m[..., None]
    if hc and look['body'] in ('Remy', 'Megan'):   # the street body keeps its low-poly hair cards: give them the lad's hair colour
        st = ((U > .75) & (V < .5) & (V > .25)) if look['body'] == 'Remy' else ((U < .5) & (V < .25)); l2 = lum / max(.05, float(lum[st].mean())); rgb = np.where(st[..., None], np.clip(srgb(np.array(hc) * 1.2) * np.clip(l2, .5, 1.6)[..., None], 0, 1), rgb)
    if look['beard']:
        m = beard_mask(P, H, look['beard'][0]) * head * (.88 if TEXONLY else .60); rgb = rgb * (1 - m[..., None]) + srgb(np.array(look['beard'][2]) * (.7 if TEXONLY else 1)) * m[..., None]
    # kit cut: same green shirt, five patterns (rest pose: x = along the arms, z = height)
    if look['kit'] != 'plain':
        gr = smoothstep(.06, .16, g - np.maximum(r, b)) * filled; x, z = P[..., 0], P[..., 2]; k = look['kit']; wh = np.array([.90, .92, .88], np.float32); dk = np.array([.03, .20, .12], np.float32)
        torso = np.abs(x) < .20
        if k == 'hoops': pat = smoothstep(-.12, .12, np.sin(z * math.pi / .048)) * torso; c = wh
        elif k == 'stripes': pat = smoothstep(-.15, .15, np.cos(x * math.pi / .032)) * torso; c = wh
        elif k == 'sash': pat = np.abs(z - 1.30 - x) < .035; c = wh
        else: pat = np.ones_like(x, bool); c = dk
        m = gr * pat; sh = np.clip(g / .48, .6, 1.2)[..., None]; rgb = rgb * (1 - m[..., None]) + c * sh * m[..., None]
    # paint one texel past the islands so filtering never picks up the old colour
    out = bpy.data.images.new(f'lad{i}', n, n); px[..., :3] = rgb; px[..., 3] = 1; out.pixels.foreach_set(px.ravel()); out.update(); out.pack()
    if TEX and look['hat']:   # hat colours live in an unused corner of the lad's own texture, so the hat needs no second material
        for u0, cc in ((.85, look['hat'][1]), (.95, look['hat'][2])): a, b_ = int((u0 - .03) * n), int((u0 + .03) * n); px[int(.165 * n):int(.215 * n), a:b_, :3] = srgb(np.array(cc))
        out.pixels.foreach_set(px.ravel()); out.update(); out.pack()
    if TEX:
        t = out.copy(); t.scale(512, 512); t.filepath_raw = f'{TEX}/T_Lad_{i:02d}.png'; t.file_format = 'PNG'; t.save()
    return out

def strands(name, pts, nrm, comb, length, col, seed, curl=0., thick=.00035, lift=.5, seg=5, drape=None):
    if TEXONLY: return
    rng = np.random.default_rng(seed); n = len(pts); ln = length * rng.uniform(.65, 1.1, n)[:, None]
    d = nrm * lift + comb * (1 - lift) + rng.normal(0, .16, (n, 3)); d /= np.linalg.norm(d, axis=1)[:, None]
    P = np.empty((n, seg, 3), np.float32); ph = rng.uniform(0, 6.28, n); side = np.cross(d, nrm + .01); side /= np.linalg.norm(side, axis=1)[:, None] + 1e-6
    for s in range(seg):
        t = s / (seg - 1); q = pts + d * ln * t + comb * ln * .35 * t * t
        if curl: q = q + (side * np.cos(ph + t * 9)[:, None] + nrm * np.sin(ph + t * 9)[:, None]) * curl * t
        P[:, s] = q
    if drape:   # long hair: falls with gravity and stays outside the skull and the neck
        H = drape; q = pts.astype(np.float64).copy(); v = d.copy(); step = ln / (seg - 1); off = rng.uniform(.002, .012, n)
        for s in range(seg):
            P[:, s] = q; v = v * .55 + np.array([0, 0, -1.]) * .45; v /= np.linalg.norm(v, axis=1)[:, None]; q = q + v * step
            k = np.interp(q[:, 2], [H.top - .24, H.top - .15, H.top - .10], [.74, .97, 1.0]); e = np.sqrt((q[:, 0] / ((H.rx + off) * k)) ** 2 + ((q[:, 1] - H.cy) / ((H.ry + off) * k)) ** 2 + np.clip((q[:, 2] - H.cz) / (H.rz + off), 0, 1) ** 2); push = np.maximum(1, 1 / np.maximum(e, .2))
            q[:, 0] *= push; q[:, 1] = H.cy + (q[:, 1] - H.cy) * push
            fr = (q[:, 1] < H.cy - H.ry * .35) & (q[:, 2] < H.top - .050) & (np.abs(q[:, 0]) < .064); q[fr, 0] += np.sign(q[fr, 0]) * .008   # parts around the face
    c = bpy.data.hair_curves.new(name); c.add_curves([seg] * n); c.position_data.foreach_set('vector', P.ravel())
    ra = c.attributes.get('radius') or c.attributes.new('radius', 'FLOAT', 'POINT'); ra.data.foreach_set('value', np.tile(np.linspace(1, .35, seg) * thick, n).astype(np.float32))
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; p = nt.nodes['Principled BSDF']; p.inputs['Roughness'].default_value = .50; p.inputs['Specular IOR Level'].default_value = .28
    hi = nt.nodes.new('ShaderNodeHairInfo') if hasattr(bpy.types, 'ShaderNodeHairInfo') else None
    if hi:
        mx = nt.nodes.new('ShaderNodeMix'); mx.data_type = 'RGBA'; mx.inputs[6].default_value = (*[min(1, x * .75) for x in col], 1); mx.inputs[7].default_value = (*[min(1, x * 1.7) for x in col], 1); nt.links.new(hi.outputs['Random'], mx.inputs[0]); nt.links.new(mx.outputs[2], p.inputs['Base Color'])
    else: p.inputs['Base Color'].default_value = (*[min(1, x * 1.2) for x in col], 1)
    c.materials.append(m); ob = bpy.data.objects.new(name, c); S.scene.collection.objects.link(ob); return ob
def sample(co, tris, mask, n, seed):
    """n points on the faces, density follows the mask"""
    rng = np.random.default_rng(seed); A, B, C = co[tris[:, 0]], co[tris[:, 1]], co[tris[:, 2]]; cr = np.cross(B - A, C - A); area = np.linalg.norm(cr, axis=1); nr = cr / (area[:, None] + 1e-12)
    c = (A + B + C) / 3; w = area * (np.abs(c[:, 0]) < .13) * (c[:, 2] > 1.45); w /= w.sum(); k = rng.choice(len(tris), n, p=w); u, v = rng.random(n), rng.random(n); f = u + v > 1; u[f], v[f] = 1 - u[f], 1 - v[f]
    p = A[k] + (B[k] - A[k]) * u[:, None] + (C[k] - A[k]) * v[:, None]; keep = rng.random(n) < mask(p); return p[keep], nr[k][keep]

def dome(H, grow, z0, segs=48, rings=14, squash=1., back=0., fn=None):
    V = []; F = []
    for j in range(rings + 1):
        t = j / rings; a = t * math.pi / 2; r = math.cos(a); zz = math.sin(a)
        for k in range(segs):
            q = 2 * math.pi * k / segs; x = math.cos(q) * r * (H.rx + grow); y = H.cy + math.sin(q) * r * (H.ry + grow) + back * zz; z = z0 + zz * (H.top + grow - z0) * squash
            V.append(fn(x, y, z, q, t) if fn else (x, y, z))
    for j in range(rings):
        for k in range(segs): F.append((j * segs + k, j * segs + (k + 1) % segs, (j + 1) * segs + (k + 1) % segs, (j + 1) * segs + k))
    return V, F

def loop_band(profile, segs=96, fn=None):
    """profile(q, s) -> point; closed tube around the head"""
    V = [profile(2 * math.pi * k / segs, s) for k in range(segs) for s in range(10)]
    F = [(k * 10 + s, ((k + 1) % segs) * 10 + s, ((k + 1) % segs) * 10 + (s + 1) % 10, k * 10 + (s + 1) % 10) for k in range(segs) for s in range(10)]
    return V, F

def headwear(look, H):
    if not look['hat']: return []
    kind, col, col2 = look['hat']; out = []
    m1 = mat('hat', col, .95, .4, .55, 420); m2 = mat('band', col2, .95, .4, .55, 420)
    tilt = lambda y: (y - H.cy) * .22     # rim: higher at the forehead, lower at the nape
    if kind == 'beanie':
        rim = H.top - .070
        def fn(x, y, z, q, t):
            z = rim + (z - rim) * 1.22; rib = 1 + .010 * math.cos(q * 40) * (1 - t); w = 1 + .02 * math.sin(q * 3 + 1) * t; return (x * rib * w, H.cy + (y - H.cy) * rib + .010 * t, z - tilt(y) * (1 - t) + .012 * t)
        V, F = dome(H, .007, rim, 240, 22, fn=fn); out.append(obj('beanie', V, F, m1, sub=1))
        def prof(q, s):
            a = 2 * math.pi * s / 10; rib = .0022 * math.cos(q * 40); rr = .0045 * math.cos(a) + rib * .8; x = math.cos(q) * (H.rx + .0065 + rr); y = H.cy + math.sin(q) * (H.ry + .0065 + rr); return (x, y, rim + .012 + .022 * math.sin(a) - tilt(y))
        V, F = loop_band(prof, 320); out.append(obj('fold', V, F, m1 if col2 == col else m2, sub=1))
    elif kind == 'cap':
        rim = H.top - .060
        def fn(x, y, z, q, t): z = rim + (z - rim) * 1.18; return (x, y, z - tilt(y) * (1 - t) * .5 + (.014 if y < H.cy else 0) * math.sin(t * math.pi) * abs((y - H.cy) / H.ry))
        V, F = dome(H, .006, rim, 96, 16, fn=fn); out.append(obj('cap', V, F, m1, sub=1))
        V = []; F = []; ns, nr = 28, 8
        for j in range(nr + 1):
            for k in range(ns + 1):
                a = math.radians(200 + 140 * k / ns); e = j / nr; x = math.cos(a) * (H.rx + .006); y = H.cy + math.sin(a) * (H.ry + .006); out_ = .068 * e * math.sin(math.radians(180 * k / ns)) ** .55
                V.append((x * (1 + .05 * e), y - out_, rim + .004 - tilt(y) * .5 - .020 * e * e - 1.6 * x * x * e))
        for j in range(nr):
            for k in range(ns): a = j * (ns + 1) + k; F.append((a, a + 1, a + ns + 2, a + ns + 1))
        o = obj('visor', V, F, m1, sub=1); so = o.modifiers.new('t', 'SOLIDIFY'); so.thickness = .004; out.append(o)
        bpy.ops.mesh.primitive_uv_sphere_add(radius=.007, location=(0, H.cy, H.top + .019)); b = S.object; b.data.materials.append(m1); out.append(b)
        # round firm badge on the front panel
        bpy.ops.mesh.primitive_cylinder_add(radius=.017, depth=.004, vertices=48, location=(0, H.cy - H.ry - .0065, rim + .040), rotation=(math.radians(74), 0, 0)); b = S.object; b.data.materials.append(m2); out.append(b)
    elif kind == 'flat':
        rim = H.top - .058
        def fn(x, y, z, q, t):
            f = max(0, -(y - H.cy) / H.ry); k = math.sin(min(1, t * 1.4) * math.pi / 2); return (x * (1 + .10 * k * (1 - t)), y - .030 * k * f, min(z, H.top + .004) - tilt(y) * (1 - t) * .8 - .018 * f * f * k + .010 * (1 - f) * t)
        V, F = dome(H, .014, rim, 96, 16, fn=fn); m = mat('tweed', col, .95, .3, .9, 160); out.append(obj('flatcap', V, F, m, sub=1))
        V = []; F = []; ns = 28
        for j in range(5):
            for k in range(ns + 1):
                a = math.radians(205 + 130 * k / ns); e = j / 4; x = math.cos(a) * (H.rx + .013); y = H.cy + math.sin(a) * (H.ry + .013); o_ = .040 * e * math.sin(math.radians(180 * k / ns)) ** .6; V.append((x, y - o_, rim + .003 - tilt(y) * .8 - .014 * e - 1.2 * x * x * e))
        for j in range(4):
            for k in range(ns): a = j * (ns + 1) + k; F.append((a, a + 1, a + ns + 2, a + ns + 1))
        o = obj('peak', V, F, m, sub=1); so = o.modifiers.new('t', 'SOLIDIFY'); so.thickness = .006; out.append(o)
    elif kind == 'bucket':
        rim = H.top - .058
        def fn(x, y, z, q, t): k = min(1, t * 1.7); r = max(.02, 1.02 - .10 * k) if t < .62 else None; return (x, y, z - tilt(y) * (1 - t) * .5)
        def crown(x, y, z, q, t):
            t2 = min(t / .7, 1); rr = 1.0 - .10 * t2 if t < .7 else .90 * (1 - (t - .7) / .3); zz = rim + (H.top + .010 - rim) * (t2 if t < .7 else 1 + .02 * (t - .7)); yy = H.cy + math.sin(q) * (H.ry + .013) * rr; return (math.cos(q) * (H.rx + .013) * rr, yy, zz - tilt(yy) * (1 - t2) * .5)
        V, F = dome(H, .013, rim, 96, 20, fn=crown); out.append(obj('bucket', V, F, m1, sub=1))
        V = []; F = []; ns = 96
        for j in range(6):
            for k in range(ns): q = 2 * math.pi * k / ns; e = j / 5; y = H.cy + math.sin(q) * (H.ry + .013 + .030 * e); V.append((math.cos(q) * (H.rx + .013 + .030 * e), y, rim - tilt(y) * .5 - .036 * e + .004 * math.sin(q * 5) * e))
        for j in range(5):
            for k in range(ns): F.append((j * ns + k, j * ns + (k + 1) % ns, (j + 1) * ns + (k + 1) % ns, (j + 1) * ns + k))
        o = obj('brim', V, F, m1, sub=1); so = o.modifiers.new('t', 'SOLIDIFY'); so.thickness = .004; out.append(o)
        def prof(q, s): a = 2 * math.pi * s / 10; y = H.cy + math.sin(q) * (H.ry + .0142 + .002 * math.cos(a)); return (math.cos(q) * (H.rx + .0142 + .002 * math.cos(a)), y, rim + .013 + .010 * math.sin(a) - tilt(y) * .45)
        V, F = loop_band(prof, 96); out.append(obj('ribbon', V, F, m2, sub=1))
    return out

def headwear_clear(objs):
    for o in objs: bpy.data.objects.remove(o)

def scarf(look, H):
    if not look['scarf']: return
    c1, c2 = look['scarf']; ms = [mat('sc1', c1, .95, .5, .9, 500), mat('sc2', c2, .95, .5, .9, 500)]; z0 = H.top - .278
    for turn_, (rx, ry, dz, th) in enumerate([(.098, .100, .0, .026), (.108, .112, -.032, .028)]):
        segs = 160; V = []; F = []
        for k in range(segs):
            q = 2 * math.pi * k / segs
            for s in range(14):
                a = 2 * math.pi * s / 14; f = .0022 * math.sin(q * 6 + s * 1.7 + turn_ * 2) + .0015 * math.sin(q * 13 + s); rr = th * .62 * math.cos(a) + f; y = H.cy + .018 + math.sin(q) * (ry + rr); V.append((math.cos(q) * (rx + rr), y, z0 + dz + th * math.sin(a) + (y - H.cy) * .38 + .004 * math.sin(q * 2 + turn_)))
        for k in range(segs):
            for s in range(14): F.append((k * 14 + s, ((k + 1) % segs) * 14 + s, ((k + 1) % segs) * 14 + (s + 1) % 14, k * 14 + (s + 1) % 14))
        o = obj('scarf', V, F, None, sub=1); [o.data.materials.append(m) for m in ms]
        for i, p in enumerate(o.data.polygons): p.material_index = ((i // 14 + turn_ * 5) // 10) % 2

def eyewear(look, H, co):
    if not look['glasses']: return
    kind, col = look['glasses']; ez = H.top - .178 + .069; ex = .0325
    fr = co[(np.abs(co[:, 0]) < .012) & (np.abs(co[:, 2] - ez) < .012)]; yf = fr[:, 1].min() - .009
    m = mat('frame', col, .28); m.node_tree.nodes['Principled BSDF'].inputs['Metallic'].default_value = .9 if col == GOLD else .1
    g = bpy.data.materials.new('lens'); g.use_nodes = True; p = g.node_tree.nodes['Principled BSDF']; dark_ = kind == 'aviator'; p.inputs['Base Color'].default_value = (.010, .018, .016, 1) if dark_ else (.9, .95, 1, 1); p.inputs['Roughness'].default_value = .06; p.inputs['Alpha'].default_value = .93 if dark_ else .05
    rad = {'round': (.0225, .0215), 'square': (.0255, .0185), 'aviator': (.0265, .0225)}[kind]; pw = {'round': 1, 'square': .42, 'aviator': .8}[kind]; th = .0010 if col == GOLD else .0019
    def rimpt(sx, q):
        c, s_ = math.cos(q), math.sin(q); x = math.copysign(abs(c) ** pw, c) * rad[0]; z = math.copysign(abs(s_) ** pw, s_) * rad[1]
        if kind == 'aviator' and z < 0: x *= .86; z *= 1.15
        X = sx * ex + x; return Vector((X, yf + 3.2 * X * X, ez + z))
    def tube(pts, closed):
        cu = bpy.data.curves.new('w', 'CURVE'); cu.dimensions = '3D'; cu.bevel_depth = th; cu.bevel_resolution = 3; sp = cu.splines.new('POLY'); sp.points.add(len(pts) - 1)
        for a, q in zip(sp.points, pts): a.co = (*q, 1)
        sp.use_cyclic_u = closed; cu.materials.append(m); o = bpy.data.objects.new('w', cu); S.scene.collection.objects.link(o)
    for sx in (-1, 1):
        ring = [rimpt(sx, 2 * math.pi * k / 48) for k in range(48)]; tube(ring, True); obj('lens', ring, [tuple(range(48))], g, False)
        o_ = Vector((sx * (ex + rad[0]), yf + 3.2 * (ex + rad[0]) ** 2, ez + .004)); w = H.rx + .0005
        tube([o_, Vector((sx * (w - .012), o_.y + .034, ez + .004)), Vector((sx * w, H.cy + .010, ez - .002)), Vector((sx * (w - .003), H.cy + .028, ez - .022))], False)
    tube([Vector((x, yf + 3.2 * x * x - .001, ez + .006 + (.0035 if kind != 'square' else 0) * (1 - (x / .011) ** 2))) for x in np.linspace(-.0115, .0115, 9)], False)

def build(i):
    look = L[i]; bpy.ops.wm.read_factory_settings(use_empty=True); random.seed(i); np.random.seed(i); sc = S.scene
    if not sc.world: sc.world = bpy.data.worlds.new('w')
    bpy.ops.import_scene.fbx(filepath=SRC + f"WP6b_{look['body']}.fbx")
    body = [o for o in bpy.data.objects if o.name.endswith('LOD0')][0]; arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
    for o in list(bpy.data.objects):
        if o.type == 'MESH' and o != body: bpy.data.objects.remove(o)
    # rest-pose data in metres (the whole body for the texture, the head for hair)
    me = body.data; M = body.matrix_world; me.calc_loop_triangles(); co = np.array([M @ v.co for v in me.vertices], np.float32)
    tris = np.empty(len(me.loop_triangles) * 3, np.int32); me.loop_triangles.foreach_get('vertices', tris); tris = tris.reshape(-1, 3); lo = np.empty(len(tris) * 3, np.int32); me.loop_triangles.foreach_get('loops', lo)
    uvl = np.empty(len(me.loops) * 2, np.float32); me.uv_layers[0].data.foreach_get('uv', uvl); uv = uvl.reshape(-1, 2)[lo].reshape(-1, 3, 2); cu = uv.mean(1)
    # the old low-poly hair cards go (strands replace them); Remy may keep his curls
    card = np.zeros(len(tris), bool)
    if look['body'] == 'Remy': card = (cu[:, 0] > .74) & (cu[:, 1] < .51) & (cu[:, 1] > .24)
    if look['body'] == 'Megan': card = (cu[:, 0] < .5) & (cu[:, 1] < .25)
    own = look['hair'][0] == 'own'
    H = Head(co[np.unique(tris[~card])], look['body']); img = texture(look, H, co, uv, tris, i)
    bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table(); ul = bm.loops.layers.uv[0]
    def is_card(f):
        u = sum(l[ul].uv.x for l in f.loops) / len(f.loops); v = sum(l[ul].uv.y for l in f.loops) / len(f.loops)
        return (look['body'] == 'Remy' and u > .74 and .24 < v < .51) or (look['body'] == 'Megan' and u < .5 and v < .25)
    if not own: bmesh.ops.delete(bm, geom=[f for f in bm.faces if is_card(f)], context='FACES')
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if (M @ v.co).z < 1.0], context='VERTS')
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=.00015 / max(M.to_scale())); bm.to_mesh(me); bm.free()
    if me.has_custom_normals:
        S.view_layer.objects.active = body; body.select_set(True); bpy.ops.mesh.customdata_custom_splitnormals_clear()
    me.polygons.foreach_set('use_smooth', [True] * len(me.polygons))
    # face shape: smooth scaling zones around the skull axis
    hw, jw, ch, no, br = look['shape']; mouth = H.top - .178
    def shape(P):
        P = P.copy(); x, y, z = P[:, 0], P[:, 1], P[:, 2]; k = smoothstep(H.top - .29, H.top - .20, z) * (np.abs(x) < .14); jz = np.exp(-((z - (mouth - .020)) / .045) ** 2); fr = smoothstep(.1, -.6, (y - H.cy) / H.ry)
        P[:, 0] = x * (1 + ((hw - 1) + (jw - 1) * jz) * k)
        P[:, 2] = z - (ch - 1) * .5 * smoothstep(mouth, mouth - .05, z) * k * .1 * fr
        nose = np.exp(-(x / .014) ** 2 - ((z - (mouth + .038)) / .022) ** 2) * fr; P[:, 1] = y - (no - 1) * .06 * nose
        return P
    inv = M.inverted(); C2 = shape(np.array([M @ v.co for v in me.vertices], np.float32)); [setattr(v, 'co', inv @ Vector(map(float, p))) for v, p in zip(me.vertices, C2)]; me.update()
    # material: subsurface skin where the albedo is skin-like
    m = bpy.data.materials.new('lad'); m.use_nodes = True; nt = m.node_tree; p = nt.nodes['Principled BSDF']; t = nt.nodes.new('ShaderNodeTexImage'); t.image = img; t.interpolation = 'Cubic'; nt.links.new(t.outputs[0], p.inputs['Base Color'])
    sep = nt.nodes.new('ShaderNodeSeparateColor'); nt.links.new(t.outputs[0], sep.inputs[0]); sub = nt.nodes.new('ShaderNodeMath'); sub.operation = 'SUBTRACT'; nt.links.new(sep.outputs[0], sub.inputs[0]); nt.links.new(sep.outputs[1], sub.inputs[1])
    mr = nt.nodes.new('ShaderNodeMapRange'); mr.inputs['From Min'].default_value = .0; mr.inputs['From Max'].default_value = .05; mr.inputs['To Max'].default_value = .22; nt.links.new(sub.outputs[0], mr.inputs[0]); nt.links.new(mr.outputs[0], p.inputs['Subsurface Weight'])
    p.inputs['Subsurface Radius'].default_value = (1, .35, .2); p.inputs['Subsurface Scale'].default_value = .010
    r2 = nt.nodes.new('ShaderNodeMapRange'); r2.inputs['From Max'].default_value = .05; r2.inputs['To Min'].default_value = .85; r2.inputs['To Max'].default_value = .46; nt.links.new(sub.outputs[0], r2.inputs[0]); nt.links.new(r2.outputs[0], p.inputs['Roughness'])
    ns = nt.nodes.new('ShaderNodeTexNoise'); ns.inputs['Scale'].default_value = 900; bu = nt.nodes.new('ShaderNodeBump'); bu.inputs['Strength'].default_value = .12; bu.inputs['Distance'].default_value = .001; nt.links.new(ns.outputs[0], bu.inputs['Height']); nt.links.new(bu.outputs[0], p.inputs['Normal'])
    me.materials.clear(); me.materials.append(m); me.polygons.foreach_set('material_index', [0] * len(me.polygons))
    s = body.modifiers.new('sub', 'SUBSURF'); s.levels = s.render_levels = 2
    # arms down
    S.view_layer.objects.active = arm
    for side, sg in (('Left', 1), ('Right', -1)):
        for bn, deg in ((f'mixamorig:{side}Shoulder', 6), (f'mixamorig:{side}Arm', 66)):
            pb = arm.pose.bones.get(bn)
            if pb: S.view_layer.update(); hd = arm.matrix_world @ pb.head; R = Matrix.Translation(hd) @ Matrix.Rotation(math.radians(deg) * sg, 4, 'Y') @ Matrix.Translation(-hd); pb.matrix = arm.matrix_world.inverted() @ R @ arm.matrix_world @ pb.matrix
    S.view_layer.update()
    # strands on the reshaped head
    me.calc_loop_triangles(); tc = np.empty(len(me.loop_triangles) * 3, np.int32); me.loop_triangles.foreach_get('vertices', tc); tc = tc.reshape(-1, 3)
    style, hc = look['hair']; back = lambda n_, d: (lambda c: c / (np.linalg.norm(c, axis=1)[:, None] + 1e-6))(np.array(d)[None] - n_ * (n_ @ np.array(d))[:, None])
    hatted = bool(look['hat']); rim = H.top - .066
    def hm(pp):
        a = scalp_mask(pp, H, .008, style)
        if hatted: a = a * (pp[:, 2] < rim + .01 - (pp[:, 1] - H.cy) * .22)
        return a
    unit = lambda v: v / (np.linalg.norm(v, axis=1)[:, None] + 1e-6)
    ST = dict(buzz=(90000, .0045, .55, 0, .00017, 5), short=(110000, .022, .40, .0015, .00021, 5), fade=(110000, .026, .45, .0015, .00021, 5), quiff=(120000, .040, .45, .0015, .00021, 7), slick=(120000, .036, .16, .0008, .00021, 7),
              crop=(110000, .036, .28, .002, .00021, 7), bob=(130000, .150, .10, .0, .00024, 16), curly=(110000, .034, .75, .006, .00021, 9), afro=(150000, .060, .92, .007, .00021, 9), mohawk=(70000, .055, .95, .001, .00022, 6), receding=(80000, .012, .40, .001, .0002, 5))
    if style in ST:
        N, ln, lift, cu_, th, seg = ST[style]
        if hatted: ln = min(ln, .022) if style != 'bob' else ln
        pp, nn = sample(C2, tc, hm, N, i); z = pp[:, 2]; yy = (pp[:, 1] - H.cy) / H.ry; f = np.ones(len(pp))
        if style in ('short', 'fade'): d = back(nn, (.15, -.55, .35)); f = np.interp(z, [H.top - .13, H.top - .05], [.22 if style == 'short' else .07, 1.])
        elif style == 'quiff': d = back(nn, (.1, .55, .55)); f = np.interp(z, [H.top - .10, H.top - .035], [.10, 1.]) * np.interp(yy, [-1, .6], [1.15, .5])
        elif style == 'slick': d = back(nn, (0, 1, -.15)); f = np.interp(z, [H.top - .13, H.top - .06], [.35, 1.])
        elif style in ('crop', 'bob'): d = back(nn, (0, .30, -1.)); d[:, 0] += (.8 if style == 'bob' else .4) * np.sign(pp[:, 0] - .02) * np.interp(z, [H.top - .06, H.top - .02], [0, 1]); d = unit(d); f = np.interp(z, [H.top - .19, H.top - .09], [.45, 1.])
        elif style in ('curly', 'afro'): d = back(nn, (.35, .45, -.55)); f = np.interp(z, [H.top - .14, H.top - .05], [.35, 1.])
        elif style == 'mohawk': d = back(nn, (0, .4, .9))
        else: d = back(nn, (0, .6, -.6))
        strands('hair', pp, nn, d, ln * f[:, None], hc, i, cu_, th, lift, seg, H if style == 'bob' else None)
        if style in ('fade', 'mohawk', 'quiff') and not hatted: p2, n2 = sample(C2, tc, lambda q: scalp_mask(q, H, .012) * .8, 60000, i + 9); strands('sides', p2, n2, back(n2, (0, .3, -1.)), .0022, hc, i, 0, .00015, .5)
    if look['beard']:
        bs, mm, bc = look['beard']; pp, nn = sample(C2, tc, lambda q: beard_mask(q, H, bs), 110000, i + 50); d = back(nn, (0, -.25, -1.)); ed = np.interp(pp[:, 2], [H.top - .178 - .01, H.top - .178 + .03], [1., .45]) if mm > 6 and bs == 'full' else np.ones(len(pp))
        strands('beard', pp, nn, d, mm / 1000 * ed[:, None], bc, i, .0008 if mm > 6 else 0, .00020, .45 if mm < 6 else .3, 6)
    eyewear(look, H, C2)
    hats = headwear(look, H); scarf(look, H)
    if TEX and hats:   # low-poly copy for the street body: metres from the head joint, Unity axes
        import json
        hb = next(b for b in arm.data.bones if b.name.endswith('Head')); o0 = arm.matrix_world @ hb.head_local; V, T, UV = [], [], []
        total = sum(len(o.data.polygons) for o in hats) * 2
        for o in hats:
            for m_ in [m_ for m_ in o.modifiers if m_.type == 'SUBSURF']: o.modifiers.remove(m_)
            r = min(1, 900 / total)
            if r < 1: dm = o.modifiers.new('d', 'DECIMATE'); dm.ratio = r
            S.view_layer.update(); e = o.evaluated_get(S.evaluated_depsgraph_get()); q = e.to_mesh(); bm_ = bmesh.new(); bm_.from_mesh(q); bmesh.ops.recalc_face_normals(bm_, faces=bm_.faces); bm_.to_mesh(q); bm_.free(); q.calc_loop_triangles(); base = len(V); band = q.materials and q.materials[0].name.startswith('band')
            for v in q.vertices: w_ = o.matrix_world @ v.co - o0; V.append([round(-w_.x, 5), round(w_.z, 5), round(-w_.y, 5)]); UV.append([.95 if band else .85, .19])
            for t_ in q.loop_triangles: a, b, c = t_.vertices; T += [base + a, base + b, base + c] if o.matrix_world.determinant() < 0 else [base + a, base + c, base + b]
            e.to_mesh_clear()
        json.dump(dict(v=[x for p_ in V for x in p_], uv=[x for p_ in UV for x in p_], t=T), open(f'{TEX}/Hat_{i:02d}.json', 'w')); headwear_clear(hats); headwear(look, H)
    if TEXONLY: return
    # studio
    sc.render.engine = 'CYCLES'; sc.cycles.samples = SAMPLES; sc.cycles.use_denoising = True; sc.cycles.device = 'CPU'; sc.cycles.max_bounces = 6; sc.render.film_transparent = True
    sc.render.resolution_x = PX * 5 // 4; sc.render.resolution_y = PX; sc.render.image_settings.file_format = 'PNG'; sc.render.image_settings.color_mode = 'RGBA'; sc.view_settings.view_transform = 'AgX'; sc.view_settings.look = 'AgX - Medium High Contrast'; sc.view_settings.exposure = .35
    w = sc.world; w.use_nodes = True; bg = w.node_tree.nodes.get('Background') or w.node_tree.nodes.new('ShaderNodeBackground'); bg.inputs[0].default_value = (.30, .36, .45, 1); bg.inputs[1].default_value = .45
    tg = Vector((0, -.02, H.top - .125)); sgn = 1 if look['turn'] > 0 else -1
    def area(loc, e, size, col): l = bpy.data.lights.new('a', 'AREA'); l.energy = e; l.size = size; l.color = col; o = bpy.data.objects.new('a', l); sc.collection.objects.link(o); o.location = loc; o.rotation_euler = (tg - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    area((-1.0 * sgn, -1.5, 2.45), 31, .9, (1, .93, .84)); area((1.5 * sgn, -1.2, 1.7), 9, 1.4, (.75, .86, 1)); area((1.0 * sgn, 1.0, 2.2), 20, .5, (.80, .92, 1)); area((-1.1 * sgn, .9, 1.9), 11, .5, (.55, 1, .68))
    cam = bpy.data.cameras.new('c'); cam.lens = 85; cam.sensor_width = 36; co_ = bpy.data.objects.new('c', cam); sc.collection.objects.link(co_); sc.camera = co_
    hatup = .022 if hatted or style in ('own', 'curly', 'afro', 'mohawk', 'quiff') else .0
    if style in ('afro', 'mohawk'): hatup = .040
    focus = Vector((0, -.01, H.top - .150 + hatup)); wide = .485 + hatup * 1.6; dist = wide / (36 / 85); a = math.radians(look['turn'])   # frame height = wide * 4/5
    co_.location = focus + Vector((math.sin(a) * dist, -math.cos(a) * dist, .06)); co_.rotation_euler = (focus - co_.location).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = f'{OUT}/Lad_{i:02d}.png'; bpy.ops.render.render(write_still=True)

os.makedirs(OUT, exist_ok=True)
if TEX: os.makedirs(TEX, exist_ok=True)
for i in (ONLY or range(len(L))):
    try: build(i); print('LAD', i, 'ok', flush=True)
    except Exception:
        import traceback; print('LAD', i, 'FAILED'); traceback.print_exc()
