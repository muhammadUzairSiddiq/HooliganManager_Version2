"""WP10 police dog (K9 section): own procedural German Shepherd, Generic rig, LOD0/1/2, 6 clips.

  blender.exe -b --factory-startup --python Tools/Blender/NewCity/police_extra/dog.py
Output: Assets/NewCity/Art/Characters/Police_Dog.fbx (+ .meta with the clips), next to Police_Horse,
because it is a rigged character: one M_Character slot (vertex colour), like every WP6 character.
The Models/ postprocessor only remaps materials from Art/Materials, which has no M_Character.

Faces Unity +Z, pivot on the ground between the four paws. Clips (30 fps, in place, no root motion):
  Dog_Idle (2 s, panting), Dog_Alert (2 s, head up), Dog_Walk (0.6 s, authored for 1.4 m/s),
  Dog_Trot (0.4 s, ~3.5 m/s), Dog_Run (0.4 s rotary gallop, ~7 m/s), Dog_Bark (1 s, two barks).
Child empty Point_LeadClip on the Spine bone: the lead's dog end (harness ring on the back).
No downloads: the CC0 Quaternius animal pack with a dog was not on disk, and the farm pack has a pug only.
"""
import json
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "characters"))
import clib as C  # noqa: E402

NAME = "Police_Dog"
OUT = os.path.join(C.CHAR_OUT, NAME + ".fbx")
ART = os.path.join(C.ROOT, "Artifacts", "NewCity", "Art", "police_extra")
BUDGET = (4000, 1300, 400)
FPS = 30

TAN, TAN_L, BLACK, BROWN, DARK = (172, 112, 54), (196, 144, 84), (30, 26, 24), (104, 66, 36), (58, 44, 32)
NOSE, EYE, MOUTH, EAR_IN = (14, 12, 12), (10, 8, 8), (132, 52, 52), (118, 82, 56)
HARNESS, HIVIS, REFL = (24, 24, 26), (208, 228, 22), (212, 214, 210)

# bone: head, tail, parent (dog faces +Y; ground z 0)
BONES = [("Root", (0, 0, 0), (0, 0.25, 0), None),
         ("Body", (0, -0.05, 0.56), (0, 0.10, 0.56), "Root"),
         ("Pelvis", (0, -0.05, 0.56), (0, -0.32, 0.55), "Body"),
         ("Spine", (0, -0.05, 0.56), (0, 0.18, 0.585), "Body"),
         ("Chest", (0, 0.18, 0.585), (0, 0.34, 0.635), "Spine"),
         ("Neck", (0, 0.34, 0.64), (0, 0.47, 0.835), "Chest"),
         ("Head", (0, 0.47, 0.835), (0, 0.64, 0.865), "Neck"),
         ("Jaw", (0, 0.525, 0.825), (0, 0.69, 0.83), "Head"),
         ("Tail1", (0, -0.35, 0.56), (0, -0.49, 0.49), "Pelvis"),
         ("Tail2", (0, -0.49, 0.49), (0, -0.59, 0.36), "Tail1"),
         ("Tail3", (0, -0.59, 0.36), (0, -0.64, 0.21), "Tail2")]
for sd, sx in (("L", 1), ("R", -1)):
    BONES += [("UpperArm." + sd, (sx * 0.09, 0.27, 0.54), (sx * 0.09, 0.22, 0.30), "Chest"),
              ("Forearm." + sd, (sx * 0.09, 0.22, 0.30), (sx * 0.09, 0.24, 0.08), "UpperArm." + sd),
              ("FPaw." + sd, (sx * 0.09, 0.24, 0.08), (sx * 0.09, 0.30, 0.02), "Forearm." + sd),
              ("Thigh." + sd, (sx * 0.10, -0.25, 0.55), (sx * 0.105, -0.15, 0.33), "Pelvis"),
              ("Shin." + sd, (sx * 0.105, -0.15, 0.33), (sx * 0.10, -0.33, 0.14), "Thigh." + sd),
              ("Hock." + sd, (sx * 0.10, -0.33, 0.14), (sx * 0.10, -0.31, 0.035), "Shin." + sd),
              ("HPaw." + sd, (sx * 0.10, -0.31, 0.035), (sx * 0.10, -0.25, 0.02), "Hock." + sd)]
BH = {b[0]: Vector(b[1]) for b in BONES}
BT = {b[0]: Vector(b[2]) for b in BONES}

# cross-section rows: x, y, z, half width, radius on the "up" side, radius on the "down" side
TORSO = [(0, -0.375, 0.545, 0.05, 0.035, 0.05), (0, -0.345, 0.548, 0.10, 0.06, 0.10),
         (0, -0.27, 0.55, 0.128, 0.07, 0.15), (0, -0.15, 0.555, 0.125, 0.065, 0.125),
         (0, -0.04, 0.565, 0.118, 0.06, 0.11), (0, 0.07, 0.575, 0.133, 0.07, 0.17),
         (0, 0.17, 0.585, 0.143, 0.075, 0.24), (0, 0.26, 0.605, 0.14, 0.08, 0.25),
         (0, 0.33, 0.64, 0.115, 0.07, 0.21), (0, 0.39, 0.71, 0.085, 0.06, 0.12),
         (0, 0.44, 0.79, 0.07, 0.055, 0.075), (0, 0.49, 0.855, 0.075, 0.06, 0.065),
         (0, 0.55, 0.875, 0.077, 0.057, 0.062), (0, 0.605, 0.868, 0.052, 0.037, 0.047),
         (0, 0.655, 0.86, 0.038, 0.03, 0.034), (0, 0.70, 0.855, 0.029, 0.024, 0.024),
         (0, 0.722, 0.853, 0.014, 0.012, 0.012)]
FLEG = [(0.085, 0.285, 0.53, 0.062, 0.066, 0.066), (0.09, 0.25, 0.44, 0.055, 0.06, 0.065),
        (0.09, 0.22, 0.30, 0.04, 0.04, 0.05), (0.09, 0.235, 0.17, 0.03, 0.032, 0.03),
        (0.09, 0.245, 0.075, 0.026, 0.028, 0.026), (0.09, 0.27, 0.03, 0.034, 0.03, 0.03),
        (0.09, 0.31, 0.022, 0.03, 0.02, 0.02)]
HLEG = [(0.095, -0.245, 0.50, 0.07, 0.075, 0.085), (0.105, -0.20, 0.45, 0.07, 0.075, 0.09),
        (0.105, -0.15, 0.33, 0.05, 0.045, 0.05), (0.10, -0.24, 0.23, 0.038, 0.03, 0.045),
        (0.10, -0.33, 0.14, 0.028, 0.025, 0.03), (0.10, -0.32, 0.07, 0.025, 0.024, 0.022),
        (0.10, -0.30, 0.03, 0.033, 0.03, 0.03), (0.10, -0.26, 0.022, 0.028, 0.02, 0.02)]
TAIL = [(0, -0.33, 0.565, 0.04, 0.04, 0.045), (0, -0.43, 0.53, 0.042, 0.04, 0.048),
        (0, -0.53, 0.44, 0.045, 0.042, 0.05), (0, -0.60, 0.33, 0.04, 0.038, 0.042),
        (0, -0.635, 0.23, 0.028, 0.026, 0.028), (0, -0.645, 0.17, 0.012, 0.012, 0.012)]
JAW = [(0, 0.535, 0.832, 0.048, 0.014, 0.016), (0, 0.62, 0.83, 0.034, 0.013, 0.016),
       (0, 0.69, 0.833, 0.02, 0.01, 0.01)]


def _hind(y):
    """Stretches the back half 5 cm (German Shepherd body slightly longer than tall)."""
    if y <= -0.15:
        return y - 0.05
    return y - 0.05 * (-0.04 - y) / 0.11 if y < -0.04 else y


def _fix(r, scale=1.0):
    return (r[0], _hind(r[1]), r[2]) + tuple(v * scale for v in r[3:])


TORSO = [_fix(r) for r in TORSO]
FLEG = [_fix(r, 1.18) for r in FLEG]
HLEG = [_fix(r, 1.2) for r in HLEG]
TAIL = [_fix(r) for r in TAIL]
BONES = [(n, (h[0], _hind(h[1]), h[2]), (t[0], _hind(t[1]), t[2]), p) for n, h, t, p in BONES]
BH = {b[0]: Vector(b[1]) for b in BONES}
BT = {b[0]: Vector(b[2]) for b in BONES}
LODP = {0: dict(per=2, torso=16, leg=10, tail=8, jaw=8, skip=1),
        1: dict(per=1, torso=10, leg=7, tail=5, jaw=6, skip=1),
        2: dict(per=1, torso=6, leg=4, tail=4, jaw=0, skip=2)}


# ---------------------------------------------------------------- mesh building

class Mesh:
    def __init__(self):
        self.v, self.w, self.f, self.c = [], [], [], []

    def vert(self, p, w):
        self.v.append(Vector(p))
        self.w.append(w)
        return len(self.v) - 1

    def face(self, idx, col, hint):
        pts = [self.v[i] for i in idx]
        n = Vector()
        for i, a in enumerate(pts):
            b = pts[(i + 1) % len(pts)]
            n += Vector(((a.y - b.y) * (a.z + b.z), (a.z - b.z) * (a.x + b.x), (a.x - b.x) * (a.y + b.y)))
        if n.dot(hint) < 0:
            idx = list(reversed(idx))
            n = -n
        self.f.append(tuple(idx))
        self.c.append(col(n.normalized()) if callable(col) else col)


def seg_dist(p, a, b):
    ab = b - a
    t = max(0.0, min(1.0, (p - a).dot(ab) / ab.length_squared))
    return (a + ab * t - p).length


def weights(c, bones):
    ws = sorted(((1.0 / (seg_dist(c, BH[b], BT[b]) + 0.012) ** 4, b) for b in bones), reverse=True)[:2]
    tot = sum(w for w, _ in ws)
    return {b: w / tot for w, b in ws}


def sample(rows, per, skip=1):
    rows = rows[::skip] if rows[-1] in rows[::skip] else rows[::skip] + [rows[-1]]
    R = [np.array(r, dtype=float) for r in rows]
    out = []
    for i in range(len(R) - 1):
        p0, p1, p2, p3 = R[max(i - 1, 0)], R[i], R[i + 1], R[min(i + 2, len(R) - 1)]
        for k in range(per):
            t = k / per
            out.append(0.5 * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t
                              + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3))
    out.append(R[-1])
    return out


def frames(S):
    pos = [Vector(s[:3]) for s in S]
    out = []
    for i, c in enumerate(pos):
        T = (pos[min(i + 1, len(pos) - 1)] - pos[max(i - 1, 0)]).normalized()
        up = Vector((1, 0, 0)).cross(T).normalized()
        side = T.cross(up).normalized()
        out.append((c, T, up, side))
    return out


def ring_pt(c, up, side, s, ph, scale=1.0, add=0.0):
    sn, cs = math.sin(ph), math.cos(ph)
    r = s[4] if sn >= 0 else s[5]
    return c + side * ((s[3] * scale + add) * cs) + up * ((r * scale + add) * sn)


def tube(M, rows, per, nseg, colfn, bones, skip=1, cap0=0.0, cap1=0.0, fixed=None, root=None):
    """root: the leg's parent bone; the top of the leg (inside the body) follows it, so a swinging
    thigh or shoulder does not poke out of the rump or chest."""
    S = sample(rows, per, skip)
    F = frames(S)
    rings = []
    for i, ((c, T, up, side), s) in enumerate(zip(F, S)):
        w = fixed or weights(c, bones)
        u = i / per
        if root and u < 1.0:
            w = {b: x * u for b, x in w.items() if b != root}
            w[root] = 1.0 - sum(w.values())
        rings.append([M.vert(ring_pt(c, up, side, s, 2 * math.pi * j / nseg), w) for j in range(nseg)])
    n = len(rings)
    for i in range(n - 1):
        cc = (F[i][0] + F[i + 1][0]) / 2
        for j in range(nseg):
            k = (j + 1) % nseg
            idx = [rings[i][j], rings[i][k], rings[i + 1][k], rings[i + 1][j]]
            cen = sum((M.v[q] for q in idx), Vector()) / 4
            ph = 2 * math.pi * (j + 0.5) / nseg
            M.face(idx, colfn(cen, math.sin(ph), math.cos(ph), (i + 0.5) / (n - 1)), cen - cc)
    for end, tip in ((0, cap0), (n - 1, cap1)):
        if tip is None:
            continue
        c, T = F[end][0], F[end][1]
        ctr = M.vert(c + T * (tip if end else -tip), M.w[rings[end][0]])
        for j in range(nseg):
            k = (j + 1) % nseg
            ph = 2 * math.pi * (j + 0.5) / nseg
            M.face([rings[end][j], rings[end][k], ctr],
                   colfn(M.v[ctr], math.sin(ph), math.cos(ph), end / (n - 1)), T if end else -T)
    return S, F


def torso_col(cen, sn, cs, t):
    y = cen.y
    if y > 0.705:
        return NOSE
    if y > 0.6:
        return BLACK
    if 0.565 < y < 0.605 and 0.1 < sn < 0.65 and abs(cs) > 0.5:
        return EYE
    if y > 0.46:
        return BROWN if sn > 0.45 else TAN
    if y > 0.34:
        return DARK if sn > 0.25 else TAN
    if y > -0.36:
        lim = -0.1 - 0.3 * max(0.0, 1 - abs(y + 0.02) / 0.22)
        return BLACK if sn > lim else (TAN_L if sn < -0.75 else TAN)
    return BLACK if sn > 0.2 else TAN


def at_y(S, F, y):
    i = min(range(len(S)), key=lambda k: abs(S[k][1] - y))
    return S[i], F[i]


def band(M, S, F, y0, y1, nseg, scale, col, bones, arc=None):
    """A strap (full ring) or a vest panel (arc = (ph0, ph1, segs)) just outside the torso."""
    ys = [y0, y1] if arc is None else list(np.linspace(y0, y1, arc[3]))
    rows = []
    for y in ys:
        s, (c, T, up, side) = at_y(S, F, y)
        c = c + T * (y - s[1])
        phs = [2 * math.pi * j / nseg for j in range(nseg)] if arc is None else \
            list(np.linspace(arc[0], arc[1], arc[2] + 1))
        rows.append((c, [M.vert(ring_pt(c, up, side, s, ph, scale, 0.004), weights(c, bones)) for ph in phs], phs))
    for (ca, ra, phs), (cb, rb, _) in zip(rows, rows[1:]):
        m = len(ra) if arc is None else len(ra) - 1
        for j in range(m):
            k = (j + 1) % len(ra)
            idx = [ra[j], ra[k], rb[k], rb[j]]
            cen = sum((M.v[q] for q in idx), Vector()) / 4
            ph = (phs[j] + (phs[k] if k else 2 * math.pi)) / 2 if arc is None else (phs[j] + phs[k]) / 2
            M.face(idx, col(math.sin(ph)), cen - (ca + cb) / 2)


def ear(M, sx):
    w = {"Head": 1.0}
    bf_o, bf_i = M.vert((sx * 0.068, 0.535, 0.888), w), M.vert((sx * 0.022, 0.535, 0.915), w)
    bb_i, bb_o = M.vert((sx * 0.022, 0.505, 0.915), w), M.vert((sx * 0.068, 0.505, 0.888), w)
    ap = M.vert((sx * 0.075, 0.512, 1.03), w)
    for idx, hint in (([bf_i, bf_o, ap], (0, 1, 0.2)), ([bb_o, bb_i, ap], (0, -1, 0.2)),
                      ([bf_o, bb_o, ap], (sx, 0, 0.2)), ([bb_i, bf_i, ap], (-sx, 0, 0.2))):
        M.face(idx, lambda n: EAR_IN if n.y > 0.3 else BLACK, Vector(hint))


def build_mesh(lod):
    p = LODP[lod]
    M = Mesh()
    torso_b = ["Pelvis", "Spine", "Chest", "Neck", "Head"]
    S, F = tube(M, TORSO, p["per"], p["torso"], torso_col, torso_b, p["skip"], cap0=0.02, cap1=0.006)
    for sd, sx in (("L", 1), ("R", -1)):
        fl = [(sx * r[0],) + tuple(r[1:]) for r in FLEG]
        hl = [(sx * r[0],) + tuple(r[1:]) for r in HLEG]
        legc = (lambda cen, sn, cs, t: TAN_L if t > 0.82 else TAN)
        tube(M, fl, p["per"], p["leg"], legc, ["Chest", "UpperArm." + sd, "Forearm." + sd, "FPaw." + sd],
             p["skip"], cap0=0.0, cap1=0.01, root="Chest")
        tube(M, hl, p["per"], p["leg"], legc,
             ["Pelvis", "Thigh." + sd, "Shin." + sd, "Hock." + sd, "HPaw." + sd], p["skip"], cap0=0.0, cap1=0.01,
             root="Pelvis")
        ear(M, sx)
    tube(M, TAIL, p["per"], p["tail"], lambda cen, sn, cs, t: BROWN if sn > 0.35 else BLACK,
         ["Pelvis", "Tail1", "Tail2", "Tail3"], p["skip"], cap0=0.0, cap1=0.01)
    if p["jaw"]:
        tube(M, JAW, p["per"], p["jaw"], lambda cen, sn, cs, t: MOUTH if sn > 0.3 else BLACK, [], 1,
             cap0=0.0, cap1=0.004, fixed={"Jaw": 1.0})
    # harness: girth strap behind the elbows, chest strap, hi-vis vest with a reflective lower edge
    nb = p["torso"]
    if lod < 2:
        band(M, S, F, 0.15, 0.19, nb, 1.05, lambda sn: HARNESS, torso_b)
        band(M, S, F, 0.33, 0.365, nb, 1.06, lambda sn: HARNESS, torso_b)
    segs = (10, 6, 3)[lod]
    rows = (6, 3, 2)[lod]
    band(M, S, F, -0.04, 0.21, nb, 1.09, lambda sn: HARNESS if sn > 0.86 else (REFL if sn < -0.22 else HIVIS),
         torso_b, arc=(-0.42, math.pi + 0.42, segs, rows))
    lead = at_y(S, F, 0.19)
    return M, lead[1][0] + lead[1][2] * (lead[0][4] * 1.09 + 0.01)


def make_obj(M, name):
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in M.v], [], M.f)
    me.update()
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    groups = {}
    for vi, w in enumerate(M.w):
        for b, x in w.items():
            if b not in groups:
                groups[b] = o.vertex_groups.new(name=b)
            groups[b].add([vi], x, "REPLACE")
    for poly in me.polygons:
        poly.use_smooth = True
    C.single_material(o, C.MAT_CHAR)
    C.paint_faces(o, lambda poly: M.c[poly.index])
    return o


# ---------------------------------------------------------------- rig and clips

def build_rig():
    ad = bpy.data.armatures.new(NAME + "_Rig")
    arm = bpy.data.objects.new(NAME, ad)
    bpy.context.scene.collection.objects.link(arm)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    for nm, h, t, par in BONES:
        eb = ad.edit_bones.new(nm)
        eb.head, eb.tail, eb.roll = h, t, 0.0
        if par:
            eb.parent = ad.edit_bones[par]
    bpy.ops.object.mode_set(mode="OBJECT")
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"
    return arm


X, Z = Vector((1, 0, 0)), Vector((0, 0, 1))


class Pose:
    def __init__(self, arm):
        self.arm, self.q, self.loc = arm, {}, {}

    def rot(self, bone, axis, deg):
        m = self.arm.data.bones[bone].matrix_local.to_3x3().inverted()
        q = Quaternion((m @ axis).normalized(), math.radians(deg))
        self.q[bone] = q @ self.q.get(bone, Quaternion())

    def move(self, bone, world):
        m = self.arm.data.bones[bone].matrix_local.to_3x3().inverted()
        self.loc[bone] = m @ Vector(world)


def gait(ph, duty, A, F):
    if ph < duty:
        return A * (1 - 2 * ph / duty), 0.0
    s = (ph - duty) / (1 - duty)
    return -A + 2 * A * (0.5 - 0.5 * math.cos(math.pi * s)), F * math.sin(math.pi * s)


def legs(P, t, offs, duty, A, F):
    for sd in "LR":
        sw, fl = gait((t + offs["F" + sd]) % 1.0, duty, A[0], F[0])
        P.rot("UpperArm." + sd, X, sw)
        P.rot("Forearm." + sd, X, -0.6 * fl)
        P.rot("FPaw." + sd, X, -1.0 * fl)
        sw, fl = gait((t + offs["H" + sd]) % 1.0, duty, A[1], F[1])
        P.rot("Thigh." + sd, X, sw)
        P.rot("Shin." + sd, X, -0.8 * fl)
        P.rot("Hock." + sd, X, 1.2 * fl)


def tail(P, lift, wag, t, cycles):
    a = math.sin(2 * math.pi * cycles * t)
    P.rot("Tail1", X, -lift)
    P.rot("Tail1", Z, wag * a)
    P.rot("Tail2", Z, 0.6 * wag * math.sin(2 * math.pi * cycles * t - 0.7))
    P.rot("Tail2", X, -0.3 * lift)


def jaw_pulse(t, n, hits):
    f = t * n
    v = 0.0
    for h in hits:
        d = (f - h) % n
        v = max(v, d / 2 if d < 2 else (1.0 if d < 3 else max(0.0, 1 - (d - 3) / 5)))
    return v


def clip_idle(P, t):
    pant = 0.5 + 0.5 * math.sin(2 * math.pi * 6 * t)
    P.rot("Jaw", X, -(7 + 5 * pant))
    P.rot("Chest", X, 1.0 * math.sin(2 * math.pi * 6 * t))
    P.rot("Head", Z, 6 * math.sin(2 * math.pi * t))
    P.rot("Head", X, 3 * math.sin(2 * math.pi * t + 1))
    tail(P, 5, 10, t, 2)
    P.move("Body", (0, 0, 0.003 * math.sin(2 * math.pi * 6 * t)))


def clip_alert(P, t):
    P.rot("Neck", X, 6)
    P.rot("Head", X, 4 + 2 * math.sin(2 * math.pi * t))
    P.rot("Head", Z, 10 * math.sin(2 * math.pi * t))
    tail(P, 25, 3, t, 1)
    P.rot("Chest", X, 0.6 * math.sin(2 * math.pi * 2 * t))


def clip_walk(P, t):
    legs(P, t, {"HL": 0.0, "FL": 0.25, "HR": 0.5, "FR": 0.75}, 0.62, (24, 22), (45, 40))
    P.move("Body", (0, 0, -0.008 * math.cos(4 * math.pi * t)))
    P.rot("Neck", X, 2 * math.sin(4 * math.pi * t))
    P.rot("Spine", Z, 3 * math.sin(2 * math.pi * t))
    tail(P, 10, 8, t, 1)


def clip_trot(P, t):
    legs(P, t, {"HL": 0.0, "FR": 0.0, "HR": 0.5, "FL": 0.5}, 0.45, (32, 30), (60, 55))
    P.move("Body", (0, 0, 0.018 * math.cos(4 * math.pi * t)))
    P.rot("Neck", X, -6)
    tail(P, 20, 6, t, 1)


def clip_run(P, t):
    legs(P, t, {"HL": 0.0, "HR": 0.08, "FR": 0.48, "FL": 0.58}, 0.32, (42, 38), (60, 45))
    fx = math.sin(2 * math.pi * (t - 0.1))
    P.rot("Pelvis", X, 9 * fx)
    P.rot("Spine", X, -5 * fx)
    P.rot("Chest", X, -4 * fx)
    P.rot("Neck", X, -14 + 8 * fx)
    P.move("Body", (0, 0, 0.04 * (0.5 + 0.5 * math.cos(2 * math.pi * (t - 0.3))) - 0.03))
    tail(P, 35, 4, t, 1)


def clip_bark(P, t):
    n = 30
    pv = jaw_pulse(t, n, (0, 13))
    P.rot("UpperArm.L", X, 9)
    P.rot("UpperArm.R", X, 9)
    P.rot("Thigh.L", X, -6)
    P.rot("Thigh.R", X, -6)
    P.rot("Neck", X, -4 - 8 * pv)
    P.rot("Head", X, 12 + 4 * pv)
    P.rot("Jaw", X, -32 * pv)
    P.move("Body", (0, -0.015 * pv, -0.01 * pv))
    tail(P, 22, 5, t, 2)


CLIPS = [("Dog_Idle", 60, clip_idle), ("Dog_Alert", 60, clip_alert), ("Dog_Walk", 18, clip_walk),
         ("Dog_Trot", 12, clip_trot), ("Dog_Run", 12, clip_run), ("Dog_Bark", 30, clip_bark)]


def bake(arm):
    arm.animation_data_create()
    out = []
    for nm, n, fn in CLIPS:
        act = bpy.data.actions.new(nm)
        act.use_fake_user = True
        arm.animation_data.action = act
        for f in range(n + 1):
            P = Pose(arm)
            fn(P, (f % n) / n)
            for pb in arm.pose.bones:
                pb.rotation_quaternion = P.q.get(pb.name, Quaternion())
                pb.location = P.loc.get(pb.name, Vector())
                pb.keyframe_insert("rotation_quaternion", frame=f)
                pb.keyframe_insert("location", frame=f)
        out.append((nm, f"{NAME}|{nm}", 0, n, True))
    arm.animation_data.action = None
    for pb in arm.pose.bones:
        pb.rotation_quaternion = Quaternion()
        pb.location = Vector()
    return out


def main():
    C.reset(FPS)
    arm = build_rig()
    lods, tris, lead = [], [], None
    for lod in range(3):
        M, lp = build_mesh(lod)
        lead = lead or lp
        o = make_obj(M, f"{NAME}_LOD{lod}")
        C.limit_weights(o, 4)
        C.bind_modifier(o, arm)
        lods.append(o)
        tris.append(C.tri_count(o))
    pt = bpy.data.objects.new("Point_LeadClip", None)
    bpy.context.scene.collection.objects.link(pt)
    pt.empty_display_size = 0.05
    pt.parent, pt.parent_type, pt.parent_bone = arm, "BONE", "Spine"
    pt.matrix_world = Matrix.Translation(lead)
    clips = bake(arm)
    C.write_model_meta(OUT, 2, clips)
    C.export_fbx([arm] + lods + [pt], OUT, anim=True, actions_all=True)
    os.makedirs(ART, exist_ok=True)
    rep = os.path.join(ART, "tri_report.json")
    data = json.load(open(rep)) if os.path.exists(rep) else {}
    data[NAME] = {"lods": tris, "budget": BUDGET, "within": all(t <= b for t, b in zip(tris, BUDGET)),
                  "bones": len(BONES), "clips": [c[0] for c in clips], "materials": [C.MAT_CHAR]}
    json.dump(data, open(rep, "w"), indent=1)
    print("DOG", tris, "budget", BUDGET, "clips", [c[0] for c in clips], flush=True)


main()
