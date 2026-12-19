"""WP6b paired arrest chain (WP10 O10-O15 with S7-S12), the cuffed-kneel loop and the cell bench sit.

Two Swat skeletons share one scene. The suspect's root is at the origin facing -Y; the officer's root is at the pair
offset OFF (0.42 m to the suspect's right, 0.20 m behind, same facing). Every frame is solved from a few key poses:
analytic two-bone IK for arms and legs, the officer's hands pinned to the suspect's bones, then the body is grounded
on the skinned mesh (knee or seat contact where a key asks for it; nothing but the feet ever below the floor).
Each step is exported per actor without skin as BL_<Clip>.fbx with a Humanoid .meta. Officer and suspect clips of a
step have the same frame count; the code snaps the officer to suspect.position + suspect.rotation * (0.42, 0, -0.20).

    blender -b --factory-startup --python Tools/Blender/NewCity/characters_wp6b/wp6b_arrest.py [-- --no-export]

Output: Assets/NewCity/Art/Characters/WP6b/Anims/BL_Arrest_*.fbx, BL_Cell_Sit.fbx (+ .meta)
        Artifacts/NewCity/Art/characters_wp6b/arrest.json, arrest_contacts.txt, arrest_storyboard_*.png
"""
import json
import math
import os
import re
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "characters"))
import clib as C  # noqa: E402

SRC = "D:/Tools/Mixamo_Downloads/WP6b"
OUT = os.path.join(C.ROOT, "Assets", "NewCity", "Art", "Characters", "WP6b", "Anims")
ART = os.path.join(C.ROOT, "Artifacts", "NewCity", "Art", "characters_wp6b")
OFF = Vector((-0.42, 0.20, 0.0))          # officer root, in the suspect's frame (Blender: -X = his right, +Y = behind)
VAN_EDGE, VAN_FLOOR = -0.40, 0.58         # PoliceVan rear sill (vspecs zsi), 0.40 m in front of the suspect's root
BENCH = dict(y0=-0.10, y1=0.40, z=0.45)   # cell bench: front edge 0.10 m in front of the root, seat 0.45 m
WALK = dict(T=36, v=0.8, beta=0.62)       # escort cycle: 36 frames (1.2 s), 0.8 m/s, stance 62 %
ANKLE = 0.122                             # Swat ankle height, foot flat


def V(*a):
    return Vector(a)


def ease(t):
    return t * t * (3 - 2 * t)


def E(yaw=0.0, pitch=0.0, roll=0.0):
    """Character-frame rotation: yaw + turns left, pitch + bends forward (to -Y), roll + leans left (+X)."""
    return (Matrix.Rotation(math.radians(yaw), 3, "Z") @ Matrix.Rotation(math.radians(pitch), 3, "X")
            @ Matrix.Rotation(math.radians(roll), 3, "Y"))


def frame_rot(b_rest, p_rest, b, p):
    def basis(x, y):
        x = x.normalized()
        z = x.cross(y).normalized()
        y = z.cross(x).normalized()
        return Matrix((x, y, z)).transposed()
    return basis(b, p) @ basis(b_rest, p_rest).inverted()


# ---------------------------------------------------------------- rig: own FK, IK, mesh probe

FINGERS = ("Thumb", "Index", "Middle", "Ring", "Pinky")


class Rig:
    def __init__(self, tag, offset):
        new = C.imported(lambda: bpy.ops.import_scene.fbx(filepath=os.path.join(SRC, "Swat.fbx"), use_anim=False))
        self.arm = next(o for o in new if o.type == "ARMATURE")
        self.meshes = [o for o in new if o.type == "MESH"]
        for o in bpy.context.view_layer.objects:
            o.select_set(False)
        for o in new:
            o.select_set(True)
        bpy.context.view_layer.objects.active = self.arm
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        if self.arm.animation_data:
            self.arm.animation_data_clear()
        self.arm.name = tag
        self.tag = tag
        self.pb = {p.name.split(":")[-1]: p for p in self.arm.pose.bones}
        for p in self.arm.pose.bones:
            p.rotation_mode = "QUATERNION"
        bones = self.arm.data.bones
        self.rest = {b.name.split(":")[-1]: b.matrix_local.copy() for b in bones}
        self.par = {b.name.split(":")[-1]: (b.parent.name.split(":")[-1] if b.parent else None) for b in bones}
        order, seen = [], set()

        def visit(n):
            if n in seen:
                return
            if self.par[n]:
                visit(self.par[n])
            seen.add(n)
            order.append(n)
        for n in self.rest:
            visit(n)
        self.order = order
        self.rel = {n: (self.rest[p].inverted() @ self.rest[n]) if p else self.rest[n].copy() for n, p in self.par.items()}
        h = lambda n: self.rest[n].translation  # noqa: E731
        self.seg, self.rdir = {}, {}
        for s in ("Left", "Right"):
            for up, lo, end in ((s + "UpLeg", s + "Leg", s + "Foot"), (s + "Arm", s + "ForeArm", s + "Hand")):
                self.seg[up], self.rdir[up] = (h(lo) - h(up)).length, (h(lo) - h(up)).normalized()
                self.seg[lo], self.rdir[lo] = (h(end) - h(lo)).length, (h(end) - h(lo)).normalized()
        # contact regions on the body mesh, from the rest pose
        self.body = max(self.meshes, key=lambda o: len(o.data.vertices))
        me = self.body.data
        co = np.empty(len(me.vertices) * 3, np.float32)
        me.vertices.foreach_get("co", co)
        co = co.reshape(-1, 3)
        mw = np.array(self.body.matrix_world, np.float32)
        co = co @ mw[:3, :3].T + mw[:3, 3]
        gname = {g.index: g.name.split(":")[-1] for g in self.body.vertex_groups}
        dom = np.array([gname.get(max(v.groups, key=lambda g: g.weight).group, "") if len(v.groups) else ""
                        for v in me.vertices])
        self.region = {}
        for s, sx in (("L", 1), ("R", -1)):
            side = "Left" if sx > 0 else "Right"
            m = np.isin(dom, [side + "UpLeg", side + "Leg"]) & (np.abs(co[:, 2] - 0.513) < 0.12) & (co[:, 1] < 0.05)
            self.region["knee" + s] = np.nonzero(m)[0]
        m = np.isin(dom, ["Hips", "LeftUpLeg", "RightUpLeg"]) & (co[:, 2] > 0.70) & (co[:, 2] < 1.0) & (co[:, 1] > 0.02)
        self.region["seat"] = np.nonzero(m)[0]
        self.not_feet = np.nonzero(~np.isin(dom, ["LeftFoot", "RightFoot", "LeftToeBase", "RightToeBase",
                                                   "LeftToe_End", "RightToe_End"]))[0]
        self.feet = np.nonzero(np.isin(dom, ["LeftFoot", "RightFoot", "LeftToeBase", "RightToeBase"]))[0]
        self.off = Vector(offset)
        self.arm.location = self.off
        self.reset()

    # -- forward kinematics in armature space
    def reset(self):
        self.basis = {n: Matrix.Identity(4) for n in self.order}
        self.fk()

    def fk(self):
        M = {}
        for n in self.order:
            p = self.par[n]
            M[n] = (M[p] @ self.rel[n] if p else self.rel[n]) @ self.basis[n]
        self.M = M

    def head(self, n):
        return self.off + self.M[n].translation

    def rest_to_pose(self, n):
        return self.M[n] @ self.rest[n].inverted()

    def set_rot(self, n, R):
        """Give bone n the world rotation R; its head stays where its parent puts it."""
        p = self.par[n]
        F = self.M[p] @ self.rel[n] if p else self.rel[n]
        self.basis[n] = F.inverted() @ (Matrix.Translation(F.translation) @ R.to_4x4())
        self.basis[n].translation = (0, 0, 0)
        self.fk()

    def turn(self, n, R):
        """Rotate bone n by the character-frame rotation R on top of what it inherits."""
        p = self.par[n]
        F = self.M[p] @ self.rel[n] if p else self.rel[n]
        self.set_rot(n, R @ F.to_3x3())

    def set_hips(self, pos, R):
        rest = self.rest["Hips"]
        self.basis["Hips"] = rest.inverted() @ (Matrix.Translation(pos) @ (R @ rest.to_3x3()).to_4x4())
        self.fk()

    def ik(self, up, lo, target, pole, rest_pole):
        """Analytic two-bone IK: the end joint to target, the middle joint bent toward pole. Returns the reach miss."""
        A = self.head(up)
        a, b = self.seg[up], self.seg[lo]
        v = target - A
        L = v.length
        d = min(max(L, abs(a - b) + 1e-3), a + b - 1e-4)
        u = v.normalized()
        pp = pole - u * pole.dot(u)
        if pp.length < 1e-5:
            pp = rest_pole - u * rest_pole.dot(u)
        pp.normalize()
        ca = (a * a + d * d - b * b) / (2 * a * d)
        sa = math.sqrt(max(0.0, 1 - ca * ca))
        mid = A + u * (a * ca) + pp * (a * sa)
        T = A + u * d
        self.set_rot(up, frame_rot(self.rdir[up], rest_pole, mid - A, pp) @ self.rest[up].to_3x3())
        self.set_rot(lo, frame_rot(self.rdir[lo], rest_pole, T - mid, pp) @ self.rest[lo].to_3x3())
        return max(0.0, L - d)

    def curl(self, side, amount):
        sx = 1 if side == "Left" else -1
        axis_f = V(sx, 0, 0).cross(V(0, 0, -1))
        for fi in FINGERS:
            for j in (1, 2, 3):
                n = f"{side}Hand{fi}{j}"
                if n not in self.rest:
                    continue
                ax = V(1, 0, 0) if fi == "Thumb" else axis_f
                ang = amount * math.radians(22 if fi == "Thumb" else (62 if j == 1 else 72))
                self.basis[n] = Matrix.Rotation(ang, 4, self.rest[n].to_3x3().transposed() @ ax)
        self.fk()

    # -- Blender side
    def snap(self):
        return {n: (B.to_quaternion(), B.translation.copy()) for n, B in self.basis.items()}

    def push(self, snap=None):
        for n, (q, t) in (snap or self.snap()).items():
            p = self.pb[n]
            p.rotation_quaternion = q
            p.location = t if n == "Hips" else (0, 0, 0)

    def verts(self):
        self.push()
        bpy.context.view_layer.update()
        dg = bpy.context.evaluated_depsgraph_get()
        e = self.body.evaluated_get(dg)
        m = e.to_mesh()
        a = np.empty(len(m.vertices) * 3, np.float32)
        m.vertices.foreach_get("co", a)
        a = a.reshape(-1, 3)
        mw = np.array(e.matrix_world, np.float32)
        e.to_mesh_clear()
        return a @ mw[:3, :3].T + mw[:3, 3]


RIGS = {}


# ---------------------------------------------------------------- pose specs

def foot(p, pitch=0.0, yaw=0.0, toe=0.0, pole=(0, -1, 0)):
    return dict(p=V(*p), pitch=pitch, yaw=yaw, toe=toe, pole=V(*pole))


def hand_free(p, f, n, pole, grip=.25):
    """Wrist at p in the actor's own frame; fingers f, palm normal n."""
    return dict(k="o", p=V(*p), f=V(*f), n=V(*n), pole=V(*pole), grip=grip)


def hand_self(bone, p, f, n, pole, grip=.3):
    """Wrist at p, fingers f, palm n given in the actor's rest pose, carried by its own bone."""
    return dict(k="self", bone=bone, p=V(*p), f=V(*f), n=V(*n), pole=V(*pole), grip=grip)


def hand_grip(rig, bone, axis, out, tan, r, pole, grip=.8):
    """Palm on the partner's limb: axis point, outward side and the wrap direction in the partner's rest pose,
    carried by the partner's bone; r = limb radius."""
    return dict(k="grip", rig=rig, bone=bone, axis=V(*axis), out=V(*out).normalized(), tan=V(*tan).normalized(),
                r=r, pole=V(*pole), grip=grip)


def resolve(rig, h):
    if h["k"] == "o":
        return rig.off + h["p"], h["f"].normalized(), h["n"].normalized()
    if h["k"] == "self":
        M = rig.rest_to_pose(h["bone"])
        R = M.to_3x3()
        return rig.off + M @ h["p"], (R @ h["f"]).normalized(), (R @ h["n"]).normalized()
    other = RIGS[h["rig"]]
    M = other.rest_to_pose(h["bone"])
    R = M.to_3x3()
    axis, out, f = other.off + M @ h["axis"], (R @ h["out"]).normalized(), (R @ h["tan"]).normalized()
    return axis + out * (h["r"] + 0.025) - f * 0.075, f, -out


def lerp(a, b, t):
    if isinstance(a, (int, float)):
        return a + (b - a) * t
    if isinstance(a, Vector):
        return a.lerp(b, t)
    if isinstance(a, tuple):
        return tuple(lerp(x, y, t) for x, y in zip(a, b))
    if isinstance(a, dict):
        return {k: lerp(a[k], b.get(k, a[k]), t) if k in b or not isinstance(a[k], str) else a[k] for k in a}
    return a


def inherit(keys):
    out, cur = [], {}
    for f, k in keys:
        cur = {**cur, **k}
        out.append((f, dict(cur)))
    return out


def pose_at(keys, f):
    if f <= keys[0][0]:
        return keys[0][1], keys[0][1], 0.0
    for (f0, k0), (f1, k1) in zip(keys, keys[1:]):
        if f0 <= f <= f1:
            return k0, k1, ease((f - f0) / (f1 - f0)) if f1 > f0 else 0.0
    return keys[-1][1], keys[-1][1], 0.0


def solve(rig, k0, k1, t, dz=0.0, miss=None):
    L = lambda n: lerp(k0[n], k1[n], t)  # noqa: E731
    rig.reset()
    rig.set_hips(L("hips") + V(0, 0, dz), E(*L("hr")))
    y, p, r = L("sp")
    for b, w in (("Spine", .3), ("Spine1", .35), ("Spine2", .35)):
        rig.turn(b, E(y * w, p * w, r * w))
    y, p, r = L("nk")
    for b, w in (("Neck", .3), ("Neck1", .3), ("Head", .4)):
        if b in rig.rest:
            rig.turn(b, E(y * w, p * w, r * w))
    for s in ("l", "r"):
        S = "Left" if s == "l" else "Right"
        ft = lerp(k0[s + "f"], k1[s + "f"], t)
        rig.ik(S + "UpLeg", S + "Leg", rig.off + ft["p"], ft["pole"], V(0, -1, 0))
        rig.set_rot(S + "Foot", E(ft["yaw"], ft["pitch"]) @ rig.rest[S + "Foot"].to_3x3())
        rig.set_rot(S + "ToeBase", E(ft["yaw"], ft["toe"]) @ rig.rest[S + "ToeBase"].to_3x3())
    for s in ("l", "r"):
        S = "Left" if s == "l" else "Right"
        h0, h1 = k0[s + "h"], k1[s + "h"]
        w0, f0, n0 = resolve(rig, h0)
        w1, f1, n1 = (w0, f0, n0) if h1 is h0 else resolve(rig, h1)
        wrist, fd, nd = w0.lerp(w1, t), f0.lerp(f1, t).normalized(), n0.lerp(n1, t).normalized()
        m = rig.ik(S + "Arm", S + "ForeArm", wrist, h0["pole"].lerp(h1["pole"], t), V(0, 1, 0))
        if miss is not None and (h0["k"] == "grip" or h1["k"] == "grip"):
            miss.append(m)
        sx = 1 if s == "l" else -1
        rig.set_rot(S + "Hand", frame_rot(V(sx, 0, 0), V(0, 0, -1), fd, nd) @ rig.rest[S + "Hand"].to_3x3())
        rig.curl(S, lerp(h0["grip"], h1["grip"], t))


def settle(rig, k0, k1, t, floor, miss=None):
    """Solve, then ground: knee or seat contact where the keys ask for it, then no body part below the floor."""
    kn0, kn1 = k0.get("kn", {}), k1.get("kn", {})
    wk = {s: lerp(kn0.get(s, 0.0), kn1.get(s, 0.0), t) for s in ("L", "R")}
    ws = lerp(k0.get("seat", 0.0), k1.get("seat", 0.0), t)
    dz = 0.0
    if max(wk.values()) > 0.01 or ws > 0.01:
        corr = 0.0
        for _ in range(5):
            solve(rig, k0, k1, t, corr)
            w = rig.verts()
            if ws > 0.01:
                c = BENCH["z"] - w[rig.region["seat"], 2].min()
            else:
                idx = np.concatenate([rig.region["knee" + s] for s in ("L", "R") if wk[s] > 0.01])
                c = 0.004 - (w[idx, 2] - floor(w[idx])).min()
            corr += c
            if abs(c) < 0.002:
                break
        dz = corr * max(max(wk.values()), ws)
    for _ in range(4):
        solve(rig, k0, k1, t, dz)
        w = rig.verts()
        nf = w[rig.not_feet]
        low = (nf[:, 2] - floor(nf)).min()
        if low > -0.004:
            break
        dz += 0.002 - low
    solve(rig, k0, k1, t, dz, miss)
    w = rig.verts()
    nf, ff = w[rig.not_feet], w[rig.feet]
    return float((nf[:, 2] - floor(nf)).min()), float((ff[:, 2] - floor(ff)).min())


def flat(w):
    return np.zeros(len(w), np.float32)


def van_floor(w):
    return np.where(w[:, 1] < VAN_EDGE, VAN_FLOOR, 0.0).astype(np.float32)


def bench_floor(w):
    on = (w[:, 1] > BENCH["y0"]) & (w[:, 1] < BENCH["y1"]) & (np.abs(w[:, 0]) < 0.6)
    return np.where(on, BENCH["z"], 0.0).astype(np.float32)


# ---------------------------------------------------------------- key poses

def feet_stand(sx=.11, y=0.0, toe_out=6.0):
    return dict(lf=foot((sx, y, ANKLE), yaw=toe_out, pole=(.15, -1, 0)),
                rf=foot((-sx, y, ANKLE), yaw=-toe_out, pole=(-.15, -1, 0)))


HANG_L = hand_free((.24, .03, .90), (0, -.1, -1), (-1, 0, 0), (.3, 1, 0), .25)
HANG_R = hand_free((-.24, .03, .90), (0, -.1, -1), (1, 0, 0), (-.3, 1, 0), .25)
READY_L = hand_free((.21, -.12, 1.0), (.1, -.7, -.7), (-1, 0, 0), (.4, .8, -.3), .3)
READY_R = hand_free((-.21, -.12, 1.0), (-.1, -.7, -.7), (1, 0, 0), (-.4, .8, -.3), .3)
# the suspect's hands behind his back, wrists together at the cuffs (carried by his Spine bone)
CUFF_L = hand_self("Spine", (.045, .235, 1.0), (-.45, .15, -.88), (0, 1, .1), (.9, .5, 0), .35)
CUFF_R = hand_self("Spine", (-.045, .235, 1.0), (.45, .15, -.88), (0, 1, .1), (-.9, .5, 0), .35)
# the officer's grips on the suspect
G_ARM = hand_grip("S", "RightArm", (-.393, .055, 1.446), (0, .6, .8), (0, -.8, .6), .055, (-.7, .3, -.6), .75)
G_WRIST = hand_grip("S", "RightForeArm", (-.66, .055, 1.446), (0, 1, 0), (0, 0, 1), .045, (.5, .6, -.6), .75)


def g_cuffs(dx=0.0, dz=0.0):
    return hand_grip("S", "Spine", (dx, .235, 1.0 + dz), (0, 1, 0), (0, 0, -1), .05, (.6, .6, -.5), .6)


G_HEAD = hand_grip("S", "Head", (0, .02, 1.80), (0, 0, 1), (0, -1, 0), 0.0, (.6, .4, -.4), .5)

S_STAND = dict(hips=V(0, 0, .95), hr=(0, 0, 0), sp=(0, 2, 0), nk=(0, 0, 0), lh=HANG_L, rh=HANG_R, kn={}, seat=0.0,
               **feet_stand())
O_STAND = dict(hips=V(0, 0, .94), hr=(0, 0, 0), sp=(0, 3, 0), nk=(0, 0, 0), lh=READY_L, rh=READY_R, kn={},
               seat=0.0, **feet_stand(.12, 0.0, 5.0))
TUCK = dict(pitch=30.0, toe=0.0)   # kneeling foot: on the ball, toes flat on the ground


def kneel_feet(y=.37, z=.15):
    return dict(lf=foot((.12, y, z), pole=(.05, -1, -.6), **TUCK), rf=foot((-.12, y, z), pole=(-.05, -1, -.6), **TUCK))


# One continuous timeline Grab (0-30) > Takedown (30-75) > Cuff (75-135) > Stand (135-189).
CHAIN = [("Arrest_Grab", 0, 30), ("Arrest_Takedown", 30, 75), ("Arrest_Cuff", 75, 135), ("Arrest_Stand", 135, 189)]
S_KNEEL = dict(hips=V(0, .04, .52), hr=(0, 6, 0), sp=(0, 10, 0), nk=(0, 22, 0), lh=CUFF_L, rh=CUFF_R,
               kn=dict(L=1.0, R=1.0), **kneel_feet())
S_CHAIN = [
    (0, S_STAND),
    (8, dict(nk=(-30, 5, 0), sp=(-6, 3, 0), rh=hand_free((-.26, .09, .93), (0, .3, -1), (1, 0, 0), (-.5, 1, 0), .4))),
    (16, dict(hips=V(0, .01, .93), sp=(-3, 10, 0), nk=(-20, 10, 0),
              rh=hand_free((-.22, .24, .99), (.3, .3, -.9), (.2, 1, 0), (-.9, .6, 0), .4),
              lh=hand_free((.27, -.10, .95), (.2, -.6, -.8), (-.8, 0, -.4), (.6, .8, -.2), .3))),
    (30, dict(hips=V(0, .02, .91), hr=(0, 6, 0), sp=(0, 22, 0), nk=(-8, 18, 0), rh=CUFF_R,
              lh=hand_free((.30, -.20, .98), (.3, -.7, -.6), (-.7, 0, -.6), (.6, .7, -.4), .3),
              lf=foot((.12, -.04, ANKLE), yaw=6, pole=(.15, -1, 0)), rf=foot((-.11, .08, ANKLE), yaw=-6, pole=(-.15, -1, 0)))),
    # takedown: right knee down first, then the left
    (42, dict(hips=V(0, .06, .76), hr=(0, 10, 0), sp=(0, 25, 0), nk=(0, 15, 0),
              rf=foot((-.12, .26, .16), pitch=25, pole=(-.1, -1, -.4)), lf=foot((.12, -.10, ANKLE), yaw=6, pole=(.15, -1, 0)))),
    (54, dict(hips=V(0, .06, .58), sp=(0, 20, 0), rf=foot((-.12, .37, .15), pole=(-.05, -1, -.6), **TUCK),
              lf=foot((.12, -.20, ANKLE), yaw=6, pole=(.15, -1, .3)), kn=dict(R=1.0))),
    (63, dict(hips=V(0, .06, .55), lf=foot((.12, .08, .28), pitch=10, pole=(.1, -1, -.5)))),
    (66, dict(lh=hand_free((.30, .10, .66), (0, .3, -1), (-1, 0, 0), (.6, .8, 0), .3))),
    (75, S_KNEEL),
    # cuffing: kneeling, small fidgets
    (90, dict(sp=(0, 8, 0), nk=(-5, 25, 0))), (105, dict(sp=(2, 12, 0), nk=(5, 18, 0))),
    (120, dict(sp=(0, 9, 0), nk=(0, 24, 0))), (135, dict(sp=(0, 10, 0), nk=(0, 22, 0))),
    # stand up: left foot forward, rise, right foot forward
    (147, dict(lf=foot((.12, .02, .30), pitch=15, pole=(.1, -1, .2)), kn=dict(R=1.0, L=0.0), hips=V(0, .06, .55), sp=(0, 18, 0))),
    (157, dict(lf=foot((.12, -.20, ANKLE), yaw=6, pole=(.15, -1, .3)), hips=V(0, .04, .58), sp=(0, 20, 0))),
    (170, dict(hips=V(0, -.04, .80), sp=(0, 22, 0), kn=dict(R=0.0), rf=foot((-.12, .30, .16), pitch=28, pole=(-.1, -1, -.3)))),
    (180, dict(hips=V(0, -.02, .92), sp=(0, 10, 0), rf=foot((-.11, -.02, .20), pitch=-5, yaw=-6, toe=-5, pole=(-.15, -1, 0)),
               lf=foot((.11, -.08, ANKLE), yaw=6, pole=(.15, -1, 0)))),
    (189, dict(hips=V(0, 0, .95), sp=(0, 6, 0), nk=(0, 12, 0), **feet_stand())),
]
O_KNEEL_FEET = dict(lf=foot((.12, -.04, ANKLE), yaw=8, pole=(.3, -1, .2)),
                    rf=foot((-.08, .60, .15), yaw=-5, pole=(-.05, -1, -.6), **TUCK))
O_CHAIN = [
    (0, O_STAND),
    (10, dict(hips=V(.03, -.04, .93), sp=(8, 10, 0), nk=(10, 10, 0), rh=G_ARM, lh=G_WRIST,
              lf=foot((.15, -.14, ANKLE), yaw=8, pole=(.2, -1, 0)))),
    (20, dict(hips=V(.05, -.04, .91), sp=(5, 15, 0))),
    (30, dict(hips=V(.05, -.03, .91), sp=(0, 16, 0), nk=(0, 14, 0))),
    (42, dict(hips=V(.06, .06, .84), sp=(0, 24, 0), lf=foot((.14, -.06, ANKLE), yaw=8, pole=(.2, -1, 0)))),
    (54, dict(hips=V(.05, .16, .70), sp=(0, 26, 0), rf=foot((-.07, .45, .14), pitch=25, yaw=-5, pole=(-.1, -1, -.4)))),
    (66, dict(hips=V(.04, .22, .57), kn=dict(R=1.0), **O_KNEEL_FEET)),
    (75, dict(lh=g_cuffs(), sp=(0, 28, 0), nk=(0, 20, 0))),
    (85, dict(lh=g_cuffs(-.03), sp=(-4, 29, 0))), (95, dict(lh=g_cuffs(.03, -.01))), (105, dict(lh=g_cuffs(0, .01), sp=(3, 28, 0))),
    (115, dict(lh=g_cuffs(.03, -.01))), (125, dict(lh=g_cuffs(-.02), sp=(0, 28, 0))), (135, dict(lh=g_cuffs())),
    (147, dict(sp=(0, 24, 0))),
    (160, dict(hips=V(.06, .18, .66), kn=dict(R=0.0), rf=foot((-.08, .50, .14), pitch=25, pole=(-.1, -1, -.3)))),
    (172, dict(hips=V(.04, .08, .84), sp=(0, 16, 0), rf=foot((-.12, .20, .17), pitch=10, pole=(-.15, -1, 0)))),
    (182, dict(hips=V(.01, .02, .93), sp=(0, 8, 0), **feet_stand(.12, .02, 5.0))),
    (189, dict(hips=V(0, 0, .94), sp=(0, 5, 0), nk=(0, 8, 0), lh=g_cuffs(), rh=G_ARM, **feet_stand(.12, 0.0, 5.0))),
]


def foot_cycle(p, x, yaw, Ls, beta):
    """Ankle target and foot angles at foot phase p (0 heel strike forward, beta toe-off back), in place."""
    heel, ball = V(0, .045, -.11), V(0, -.083, -ANKLE)

    def stance(p):
        y = -Ls / 2 + Ls * p / beta
        if p < .08:
            pitch = -15 * (1 - p / .08)
            Hp = V(x, y, ANKLE) + heel
            return Hp - E(0, pitch) @ heel, pitch, pitch
        if p < beta - .22:
            return V(x, y, ANKLE), 0.0, 0.0
        pitch = 38 * ((p - (beta - .22)) / .22) ** 1.5
        B = V(x, y, ANKLE) + ball
        return B - E(0, pitch) @ ball, pitch, 0.0
    if p < beta:
        a, pitch, toe = stance(p)
    else:
        s = ease((p - beta) / (1 - beta))
        a0, p0, _ = stance(beta - 1e-6)
        a1, p1, _ = stance(0.0)
        a = a0.lerp(a1, s) + V(0, 0, .09 * math.sin(math.pi * (p - beta) / (1 - beta)))
        pitch, toe = p0 + (p1 - p0) * s, p1 * s
    return foot(tuple(a), pitch=pitch, yaw=yaw, toe=toe, pole=(math.copysign(.12, x), -1, 0))


def gait(f, base, sx):
    T, beta = WALK["T"], WALK["beta"]
    Ls = WALK["v"] * beta * T / 30.0
    phi = (.25 + f / T) % 1.0          # starts at the left mid-stance: hips and shoulders square
    k = dict(base)
    k["lf"] = foot_cycle(phi % 1.0, sx, 6.0, Ls, beta)
    k["rf"] = foot_cycle((phi + .5) % 1.0, -sx, -6.0, Ls, beta)
    c, s, c2 = math.cos(2 * math.pi * phi), math.sin(2 * math.pi * phi), math.cos(4 * math.pi * phi)
    k["hips"] = base["hips"] + V(.015 * s, 0, -.015 * c2)
    k["hr"] = (-4 * c, base["hr"][1], -3 * s)
    k["sp"] = (3 * c, base["sp"][1], 2 * s)
    return k


S_ESC = dict(S_STAND, hips=V(0, 0, .915), sp=(0, 6, 0), nk=(0, 12, 0), lh=CUFF_L, rh=CUFF_R)
O_ESC = dict(O_STAND, hips=V(0, 0, .915), sp=(0, 5, 0), nk=(0, 6, 0), lh=g_cuffs(), rh=G_ARM)

FL = VAN_FLOOR + ANKLE
S_VAN = [
    (0, dict(S_STAND, sp=(0, 6, 0), nk=(0, 12, 0), lh=CUFF_L, rh=CUFF_R)),
    (10, dict(hips=V(.03, -.06, .93), sp=(0, 15, 0), nk=(0, 22, 0), rf=foot((-.11, -.10, .56), pitch=-4, toe=-4, pole=(-.15, -1, .3)))),
    (15, dict(rf=foot((-.11, -.36, .94), pitch=-2, toe=-5, pole=(-.15, -1, .3)))),
    (20, dict(hips=V(.02, -.24, 1.02), sp=(0, 25, 0), nk=(0, 25, 0), rf=foot((-.11, -.62, FL), yaw=-4, pole=(-.15, -1, .3)),
              lf=foot((.11, 0, ANKLE), pitch=12, toe=0, yaw=6, pole=(.15, -1, 0)))),
    (30, dict(lf=foot((.11, -.10, .40), pitch=20, toe=10, pole=(.15, -1, .3)))),
    (32, dict(hips=V(0, -.50, 1.36), sp=(0, 32, 0), nk=(0, 28, 0))),
    (36, dict(lf=foot((.11, -.30, .88), pitch=0, pole=(.15, -1, .3)))),
    (41, dict(lf=foot((.11, -.56, .88), pitch=0, pole=(.15, -1, .3)))),
    (46, dict(hips=V(0, -.80, 1.48), sp=(0, 35, 0), lf=foot((.11, -.92, FL), yaw=5, pole=(.15, -1, 0)))),
    (58, dict(hips=V(0, -.97, 1.50), sp=(0, 26, 0), nk=(0, 20, 0), rf=foot((-.11, -1.0, FL), yaw=-5, pole=(-.15, -1, 0)),
              lf=foot((.11, -.97, FL), yaw=5, pole=(.15, -1, 0)))),
    (72, dict(hips=V(0, -1.0, 1.50), sp=(0, 20, 0), nk=(0, 15, 0))),
]
O_VAN = [
    (0, dict(O_STAND, sp=(0, 5, 0), nk=(0, 8, 0), lh=g_cuffs(), rh=G_ARM)),
    (6, dict(lh=G_HEAD, hips=V(.06, -.06, .93), sp=(8, 12, 0), lf=foot((.18, -.20, ANKLE), yaw=10, pole=(.2, -1, 0)))),
    (14, dict(hips=V(.10, -.12, .92), sp=(10, 15, 0))),
    (26, dict(lh=hand_free((.30, -.30, 1.25), (.2, -.8, -.5), (-.6, 0, -.8), (.6, .6, -.3), .3),
              rh=hand_free((-.05, -.35, 1.15), (-.2, -.8, -.5), (.6, 0, -.8), (-.6, .6, -.3), .3))),
    (50, dict(hips=V(.03, -.04, .94), sp=(0, 5, 0), lf=foot((.12, -.02, ANKLE), yaw=5, pole=(.15, -1, 0)))),
    (72, dict(hips=V(0, 0, .94), sp=(0, 3, 0), nk=(0, 0, 0), lh=HANG_L, rh=HANG_R, **feet_stand(.12, 0.0, 5.0))),
]
S_KNEEL_LOOP = [(0, S_KNEEL), (30, dict(sp=(0, 13, 0), nk=(0, 26, 0), hips=V(0, .04, .515))), (60, S_KNEEL)]
SIT = dict(hips=V(0, .06, .56), hr=(0, 8, 0), sp=(0, 30, 0), nk=(0, 22, 0), kn={}, seat=1.0,
           lf=foot((.14, -.42, ANKLE), yaw=8, pole=(.2, -1, .3)), rf=foot((-.14, -.40, ANKLE), yaw=-8, pole=(-.2, -1, .3)),
           lh=hand_free((.07, -.40, .50), (-.2, -.5, -.85), (-.9, 0, .3), (.8, .3, -.4), .35),
           rh=hand_free((-.07, -.40, .50), (.2, -.5, -.85), (.9, 0, .3), (-.8, .3, -.4), .35))
S_SIT = [(0, SIT), (30, dict(sp=(0, 33, 0), nk=(0, 26, 0))), (60, SIT)]

# contact checks for the Unity check: (clip, clip frame, officer bone, suspect bone)
CONTACTS = [("Arrest_Grab", 30, "RightHand", "RightForeArm"), ("Arrest_Grab", 30, "LeftHand", "RightHand"),
            ("Arrest_Takedown", 45, "RightHand", "RightForeArm"), ("Arrest_Takedown", 45, "LeftHand", "RightHand"),
            ("Arrest_Cuff", 30, "LeftHand", "RightHand"), ("Arrest_Cuff", 30, "RightHand", "RightForeArm"),
            ("Arrest_Stand", 54, "RightHand", "RightForeArm"), ("Arrest_Stand", 54, "LeftHand", "RightHand"),
            ("Arrest_Escort", 0, "RightHand", "RightForeArm"), ("Arrest_Escort", 18, "LeftHand", "RightHand"),
            ("Arrest_Van", 10, "LeftHand", "Head")]


# ---------------------------------------------------------------- run, export, review

def track(n, s_keys=None, o_keys=None, s_fn=None, o_fn=None, s_floor=flat, contacts=()):
    S, O = RIGS["S"], RIGS["O"]
    sk = inherit(s_keys) if s_keys else None
    ok = inherit(o_keys) if o_keys else None
    res = dict(S=[], O=[], low=dict(S=[], O=[]), feet=dict(S=[], O=[]), miss=[], contact={})
    for f in range(n + 1):
        k0, k1, t = s_fn(f) if s_fn else pose_at(sk, f)
        lo, fl = settle(S, k0, k1, t, s_floor)
        res["S"].append(S.snap())
        res["low"]["S"].append(lo)
        res["feet"]["S"].append(fl)
        if ok or o_fn:
            k0, k1, t = o_fn(f) if o_fn else pose_at(ok, f)
            miss = []
            lo, fl = settle(O, k0, k1, t, flat, miss)
            res["O"].append(O.snap())
            res["low"]["O"].append(lo)
            res["feet"]["O"].append(fl)
            res["miss"].append(max(miss) if miss else 0.0)
            for (fr, ob, sb) in contacts:
                if fr == f:
                    res["contact"][(fr, ob, sb)] = round((O.head(ob) - S.head(sb)).length, 3)
    return res


def make_action(rig, snaps, name):
    act = bpy.data.actions.new(name)
    rig.arm.animation_data_create()
    rig.arm.animation_data.action = act
    prev = {}
    for i, snap in enumerate(snaps):
        for n, (q, t) in snap.items():
            if n in prev and prev[n].dot(q) < 0:
                q = -q
            prev[n] = q
            p = rig.pb[n]
            p.rotation_quaternion = q
            p.keyframe_insert("rotation_quaternion", frame=i)
            if n == "Hips":
                p.location = t
                p.keyframe_insert("location", frame=i)
    return act


def bl_meta(fbx, name, last, loop):
    C.write_model_meta(fbx, 3, [(name, name, 0, last, loop)])
    meta = fbx + ".meta"
    t = open(meta, encoding="utf-8").read()
    # paired clips: rotation, height and XZ baked into the pose; XZ based on the original root, so the officer's
    # body keeps the authored offset from his root (the pair snaps by the root offset). Height based on the feet:
    # with Foot IK on in the state, the isolated check grounded every clip within 0.05 m on both rigs (kneeling
    # clips were 0.11-0.15 m low based on the original)
    t = t.replace("      loopBlendPositionXZ: 0\n      keepOriginalOrientation: 0\n      keepOriginalPositionY: 1\n"
                  "      keepOriginalPositionXZ: 0\n      heightFromFeet: 0\n",
                  "      loopBlendPositionXZ: 1\n      keepOriginalOrientation: 0\n      keepOriginalPositionY: 0\n"
                  "      keepOriginalPositionXZ: 1\n      heightFromFeet: 1\n")
    t = re.sub(r"  externalObjects:\n  - first:\n(?:      .*\n)+    second: .*\n", "  externalObjects: {}\n", t)
    open(meta, "w", encoding="utf-8", newline="\n").write(t)


def export(rig, snaps, name, loop):
    act = make_action(rig, snaps, name)
    sc = bpy.context.scene
    sc.name = name                       # the FBX take is named after the scene
    sc.frame_start, sc.frame_end = 0, len(snaps) - 1
    ad = rig.arm.animation_data
    ad.action = act
    if hasattr(ad, "action_slot") and act.slots:
        ad.action_slot = act.slots[0]
    keep = rig.arm.location.copy()
    rig.arm.location = (0, 0, 0)
    path = os.path.join(OUT, f"BL_{name}.fbx")
    C.export_fbx([rig.arm], path, anim=True)
    rig.arm.location = keep
    ad.action = None
    bl_meta(path, name, len(snaps) - 1, loop)
    return path


def stage():
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_EEVEE"
    sc.render.resolution_x, sc.render.resolution_y = 300, 300
    sc.world = bpy.data.worlds.new("w")
    sc.world.color = (.42, .44, .47)
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy = 3.5
    sc.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(45), 0, math.radians(-35))

    def mat(name, rgb, emit=0.0):
        m = bpy.data.materials.new(name)
        try:
            m.use_nodes = True
        except Exception:
            pass
        m.diffuse_color = (*rgb, 1)
        bsdf = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None) if m.node_tree else None
        if bsdf:
            bsdf.inputs["Base Color"].default_value = (*rgb, 1)
            if emit:
                bsdf.inputs["Emission Color"].default_value = (*rgb, 1)
                bsdf.inputs["Emission Strength"].default_value = emit
        return m
    for tag, rgb in (("O", (.10, .15, .34)), ("S", (.62, .13, .09))):
        m = mat(tag, rgb)
        for o in RIGS[tag].meshes:
            for i in range(len(o.material_slots)):
                o.material_slots[i].material = m
    props = {}
    for name, size, loc, rgb in (("ground", (6, 6, .02), (0, 0, -.01), (.36, .36, .35)),
                                 ("van", (2.0, 3.0, VAN_FLOOR), (0, VAN_EDGE - 1.5, VAN_FLOOR / 2), (.82, .82, .84)),
                                 ("bench", (1.2, BENCH["y1"] - BENCH["y0"], BENCH["z"]),
                                  (0, (BENCH["y0"] + BENCH["y1"]) / 2, BENCH["z"] / 2), (.45, .33, .22))):
        bpy.ops.mesh.primitive_cube_add(size=1, location=loc)
        o = bpy.context.active_object
        o.scale = size
        o.name = name
        o.data.materials.append(mat(name, rgb))
        props[name] = o
    target = bpy.data.objects.new("look", None)
    sc.collection.objects.link(target)
    target.location = (-.2, 0, .85)
    cams = {}
    for name, d, scale in (("A", V(-.62, -.78, .32), 2.7), ("B", V(.62, .78, .32), 2.7), ("C", V(.03, .06, 1), 2.4),
                           ("D", V(.55, .75, .45), 1.1)):
        cam = bpy.data.objects.new("cam" + name, bpy.data.cameras.new("cam" + name))
        sc.collection.objects.link(cam)
        cam.data.type = "ORTHO"
        cam.data.ortho_scale = scale
        cam["dir"] = list(d.normalized())
        c = cam.constraints.new("TRACK_TO")
        c.target, c.track_axis, c.up_axis = target, "TRACK_NEGATIVE_Z", "UP_Y"
        cams[name] = cam
    txt = bpy.data.curves.new("lbl", "FONT")
    txt.size = .14
    lbl = bpy.data.objects.new("lbl", txt)
    sc.collection.objects.link(lbl)
    txt.materials.append(mat("lblm", (1, 1, 1), 3.0))
    return cams, props, lbl, target


def bone_world(tag, bone):
    a = RIGS[tag].arm
    return a.matrix_world @ a.pose.bones["mixamorig:" + bone].head


def board(panels, cams, props, lbl, target, out, views=("A", "B", "C"), res=360, focus=None):
    sc = bpy.context.scene
    sc.render.resolution_x = sc.render.resolution_y = res
    paths = []
    tmp = os.path.join(ART, "_board")
    os.makedirs(tmp, exist_ok=True)
    stem = os.path.splitext(os.path.basename(out))[0]
    for i, (title, snapS, snapO, prop) in enumerate(panels):
        RIGS["S"].push(snapS)
        for o in RIGS["O"].meshes:
            o.hide_render = snapO is None
        if snapO is not None:
            RIGS["O"].push(snapO)
        for k, o in props.items():
            o.hide_render = k not in ("ground", prop)
        bpy.context.view_layer.update()
        if focus:
            target.location = focus[i]()
        else:
            target.location = (-.2, -.5 if prop == "van" else 0, 1.1 if prop == "van" else .85)
        for cn in views:
            cam = cams[cn]
            cam.location = target.location + Vector(cam["dir"]) * 8
            bpy.context.view_layer.update()
            sc.camera = cam
            lbl.data.body = title if cn == views[0] else ""
            lbl.data.size = .14 * cam.data.ortho_scale / 2.7
            lbl.parent = cam
            lbl.location = (-cam.data.ortho_scale * .474, cam.data.ortho_scale * .433, -3)
            lbl.rotation_euler = (0, 0, 0)
            p = os.path.join(tmp, f"{stem}_{i:02d}{cn}.png")
            sc.render.filepath = p
            bpy.ops.render.render(write_still=True)
            paths.append(p)
    montage(paths, 3 * len(views) if len(views) > 1 else 4, out)


def montage(paths, cols, out):
    ims = []
    for p in paths:
        im = bpy.data.images.load(p)
        w, h = im.size
        a = np.empty(w * h * 4, np.float32)
        im.pixels.foreach_get(a)
        ims.append(a.reshape(h, w, 4))
        bpy.data.images.remove(im)
    h, w = ims[0].shape[:2]
    rows = math.ceil(len(ims) / cols)
    sheet = np.full((rows * h, cols * w, 4), .1, np.float32)
    sheet[..., 3] = 1
    for i, a in enumerate(ims):
        r, c = rows - 1 - i // cols, i % cols
        sheet[r * h:(r + 1) * h, c * w:(c + 1) * w] = a
    img = bpy.data.images.new("m", sheet.shape[1], sheet.shape[0])
    img.pixels.foreach_set(sheet.ravel())
    img.file_format = "PNG"
    img.filepath_raw = out
    img.save()
    print("SHEET", out, flush=True)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    do_export = "--no-export" not in argv
    C.reset(30)
    RIGS["S"] = Rig("Suspect", (0, 0, 0))
    RIGS["O"] = Rig("Officer", OFF)
    report = dict(offset_blender=list(OFF), offset_unity=[-OFF.x, 0.0, -OFF.y], fps=30, clips={})
    # chain
    cc = [(a + fr, ob, sb) for (n, a, b) in CHAIN for (cn, fr, ob, sb) in CONTACTS if cn == n]
    chain = track(CHAIN[-1][2], S_CHAIN, O_CHAIN, contacts=cc)
    esc_cc = [(fr, ob, sb) for (cn, fr, ob, sb) in CONTACTS if cn == "Arrest_Escort"]
    escort = track(WALK["T"], s_fn=lambda f: (gait(f, S_ESC, .11),) * 2 + (0.0,),
                   o_fn=lambda f: (gait(f, O_ESC, .12),) * 2 + (0.0,), contacts=esc_cc)
    van_cc = [(fr, ob, sb) for (cn, fr, ob, sb) in CONTACTS if cn == "Arrest_Van"]
    van = track(72, S_VAN, O_VAN, s_floor=van_floor, contacts=van_cc)
    kneel = track(60, S_KNEEL_LOOP)
    sit = track(60, S_SIT, s_floor=bench_floor)
    clips = []   # (name, actor, snaps, loop, lows, feet, miss)
    for (n, a, b) in CHAIN:
        for tag in ("Officer", "Suspect"):
            k = tag[0]
            clips.append((f"{n}_{tag}", k, chain[k][a:b + 1], False, chain["low"][k][a:b + 1], chain["feet"][k][a:b + 1],
                          chain["miss"][a:b + 1] if k == "O" else []))
        report["clips"].setdefault(n, {})["contact"] = {f"{ob}-{sb}@{fr - a}": d for (fr, ob, sb), d in chain["contact"].items()
                                                         if a <= fr <= b and (n, fr - a, ob, sb) in CONTACTS}
    for n, tr, loop in (("Arrest_Escort", escort, True), ("Arrest_Van", van, False)):
        for tag in ("Officer", "Suspect"):
            k = tag[0]
            clips.append((f"{n}_{tag}", k, tr[k], loop, tr["low"][k], tr["feet"][k], tr["miss"] if k == "O" else []))
        report["clips"].setdefault(n, {})["contact"] = {f"{ob}-{sb}@{fr}": d for (fr, ob, sb), d in tr["contact"].items()}
    clips.append(("Arrest_KneelCuffed_Suspect", "S", kneel["S"], True, kneel["low"]["S"], kneel["feet"]["S"], []))
    clips.append(("Cell_Sit", "S", sit["S"], True, sit["low"]["S"], sit["feet"]["S"], []))
    lines = []
    for name, k, snaps, loop, lows, feet, miss in clips:
        base = name.rsplit("_", 1)[0] if name.startswith("Arrest_") and name.split("_")[-1] in ("Officer", "Suspect") else name
        d = report["clips"].setdefault(base, {})
        d.setdefault("actors", {})[name] = dict(frames=len(snaps) - 1, seconds=round((len(snaps) - 1) / 30, 3), loop=loop,
                                                min_body_z=round(min(lows), 3), min_feet_z=round(min(feet), 3),
                                                max_reach_miss=round(max(miss), 3) if miss else 0.0,
                                                worst_feet_frame=int(np.argmin(feet)), worst_body_frame=int(np.argmin(lows)))
        print("CLIP", name, json.dumps(d["actors"][name]), flush=True)
        if do_export:
            export(RIGS["O" if k == "O" else "S"], snaps, name, loop)
    for n, d in report["clips"].items():
        for key, dist in d.get("contact", {}).items():
            ob, rest = key.split("-")
            sb, fr = rest.split("@")
            nf = d["actors"][f"{n}_Officer"]["frames"]
            lines.append(f"{n} {fr} {nf} {ob} {sb} {dist}")
            print("CONTACT", n, key, dist, flush=True)
    os.makedirs(ART, exist_ok=True)
    json.dump(report, open(os.path.join(ART, "arrest.json"), "w"), indent=1)
    open(os.path.join(ART, "arrest_contacts.txt"), "w", newline="\n").write("\n".join(lines) + "\n")
    # storyboard
    cams, props, lbl, target = stage()
    pc = [("Grab", 0), ("Grab", 10), ("Grab", 20), ("Grab", 30), ("Takedown", 42), ("Takedown", 54), ("Takedown", 66),
          ("Takedown", 75), ("Cuff", 105), ("Cuff", 135), ("Stand", 150), ("Stand", 165), ("Stand", 178), ("Stand", 189)]
    panels = [(f"{n} {f - dict((c[0].split('_')[1], c[1]) for c in CHAIN)[n]}", chain["S"][f], chain["O"][f], "ground")
              for n, f in pc]
    board(panels, cams, props, lbl, target, os.path.join(ART, "arrest_storyboard_chain.png"))
    panels = [(f"Escort {f}", escort["S"][f], escort["O"][f], "ground") for f in (0, 9, 18, 27)]
    panels += [(f"Van {f}", van["S"][f], van["O"][f], "van") for f in (0, 12, 24, 36, 48, 72)]
    panels += [("KneelCuffed 0", kneel["S"][0], None, "ground"), ("Cell_Sit 0", sit["S"][0], None, "bench"),
               ("Cell_Sit 30", sit["S"][30], None, "bench")]
    board(panels, cams, props, lbl, target, os.path.join(ART, "arrest_storyboard_more.png"))
    # hand close-ups at the contact frames
    cl, foc = [], []
    for (cn, fr, ob, sb) in CONTACTS:
        a = dict((c[0], c[1]) for c in CHAIN).get(cn)
        tr = chain if a is not None else (escort if cn == "Arrest_Escort" else van)
        g = fr + (a or 0)
        cl.append((f"{cn[7:]} {fr} {ob}>{sb}", tr["S"][g], tr["O"][g], "van" if cn == "Arrest_Van" else "ground"))
        foc.append(lambda ob=ob, sb=sb: (bone_world("O", ob) + bone_world("S", sb)) / 2)
    board(cl, cams, props, lbl, target, os.path.join(ART, "arrest_contacts_closeup.png"), views=("D",), res=420, focus=foc)
    print("DONE", flush=True)


main()
