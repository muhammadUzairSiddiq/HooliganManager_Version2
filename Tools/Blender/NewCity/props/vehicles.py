"""Harbourne vehicles (WP5): lofted bodies on the M_Livery_Police atlas, separate hinged doors,
emissive light children, three LODs.

Build frame: x = forward (0 at the rear bumper line, L at the front), y = left, z = up.
Each body is a loft of half cross-sections ("rings") mirrored to both sides, closed by flat
end caps. Doors are the same surface patch rebuilt as a separate object 12 mm proud with an
inner skin and a rim; the body under a door is dark interior so an open door shows a doorway.
Vehicles use two material slots only: M_Livery_Police (paint, checks, glass, rubber, chrome are
all atlas regions) and M_Emissive_Lights (light children, coloured by vertex colour).
"""
import math

from mathutils import Vector

import livery as LV
import plib as P
from plib import LIGHT, LIVERY, MB

DOOR_PROUD = 0.012
DOOR_THICK = 0.045


def pw(pts, x):
    if x <= pts[0][0]:
        return pts[0][1]
    for (x0, v0), (x1, v1) in zip(pts, pts[1:]):
        if x <= x1:
            t = (x - x0) / (x1 - x0) if x1 > x0 else 0.0
            return v0 + (v1 - v0) * t
    return pts[-1][1]


class S(dict):
    def __getattr__(self, k):
        return self.get(k)


def sw_uv(name):
    uv = LV.sw(name)
    return lambda p, f: uv


def glass_side(s):
    """WP5b tinted glass: gradient up the pane (f), reflection streak sweeping along the body."""
    fn = lambda p, f: LV.ruv("glass_grad", p.x / s.L, f)  # noqa: E731
    fn.is_glass = True
    return fn


def glass_end(s):
    fn = lambda p, f: LV.ruv("glass_grad", 0.5 + p.y / s.W, f)  # noqa: E731
    fn.is_glass = True
    return fn


# ---------------------------------------------------------------- body shape

def plan_w(s, x):
    W2 = s.W / 2
    if x > s.L - s.rf:
        d = x - (s.L - s.rf)
        return W2 - s.rf + math.sqrt(max(0.0, s.rf * s.rf - d * d))
    if x < s.rr:
        d = s.rr - x
        return W2 - s.rr + math.sqrt(max(0.0, s.rr * s.rr - d * d))
    return W2


def arch_z(s, x):
    z = s.zsk
    for wx in s.wheels:
        d = abs(x - wx)
        if d < s.Ra:
            z = max(z, s.R + math.sqrt(s.Ra * s.Ra - d * d))
    return z


def levels(s, lod):
    if lod == 2:
        return ["fc", "sk", "b0", "b1", "bl", "gt", "rc"]
    return ["fc", "fe", "wt", "sk", "si", "b0", "b1", "bl"] + ["e%d" % i for i in range(len(s.extras or []))] + \
        ["gt", "re", "rc"]


def cabin_at(s, x):
    return pw(s.top, x) - s.drip > pw(s.belt, x) + 0.03


def ring(s, x, lod):
    w = plan_w(s, x)
    ztop = pw(s.top, x)
    zbelt = pw(s.belt, x)
    if cabin_at(s, x):
        zgt = ztop - s.drip
        tum = pw(s.tumble, x) if isinstance(s.tumble, list) else s.tumble
    else:
        zgt = ztop - 0.025
        zbelt = min(zbelt, zgt - 0.012)
        tum = s.hood_tumble or 0.025
    zs = s.zsk
    za = arch_z(s, x) if lod < 2 else zs
    zsi = min(max(s.zsi, za), zbelt)
    zb0 = min(max(s.zb0, zsi), zbelt)
    zb1 = min(max(s.zb1, zb0), zbelt)
    wi = min(s.ty - s.tw / 2 - 0.04, w - s.tuck - 0.02)
    ybl = w - s.belt_in
    ygt = w - tum
    pts = {"fc": (0.0, zs), "fe": (wi, zs), "wt": (wi, za), "sk": (w - s.tuck, za),
           "si": (w - s.tuck * 0.35, zsi), "b0": (w, zb0), "b1": (w, zb1), "bl": (ybl, zbelt)}
    for i, ze in enumerate(s.extras or []):
        z = min(max(ze, zbelt), zgt)
        f = (z - zbelt) / (zgt - zbelt) if zgt > zbelt + 1e-6 else 0.0
        pts["e%d" % i] = (ybl + (ygt - ybl) * f, z)
    pts["gt"] = (ygt, zgt)
    pts["re"] = (max(0.05, ygt - s.rround), ztop - 0.02)
    pts["rc"] = (0.0, ztop + (s.crown or 0.0))
    return [(n, pts[n][0], pts[n][1]) for n in levels(s, lod)]


def stations(s, lod, door_mode=False):
    """Loft stations. Primary x's (door, glass, text edges) are kept exactly; secondary ones
    (silhouette breakpoints, arch and corner samples, even spacing) only where they are not
    within `snap` of a station already there. door_mode = coarse stations for shared doors."""
    prim = {0.0, s.L}
    sec = set(x for x, _ in s.top)
    side_glass = (s.glass_l or []) + (s.glass_r or [])
    if door_mode or lod < 2:
        for d in s.doors or []:
            if d["kind"] in ("front", "slide", "rear_hinge"):
                prim.update((d["x0"], d["x1"]))
        for r in side_glass:
            prim.update(r)
        sec.update(x for x, _ in s.belt)
    if not door_mode:
        if lod < 2:
            for r in s.glass_top or []:
                prim.update(r)
            if s.text:
                prim.update((s.text["x0"], s.text["x1"]))
            if s.bonnet:
                prim.update(s.bonnet[:2])
            k = {0: 9, 1: 5}[lod]
            for wx in s.wheels:
                for i in range(k):
                    sec.add(wx - s.Ra * math.cos(math.pi * i / (k - 1)))
        else:
            for r in s.glass_top or []:
                prim.update(r)
            if side_glass:
                prim.update((min(a for a, _ in side_glass), max(b for _, b in side_glass)))
    na = {0: 4, 1: 2, 2: 1}[lod]
    for i in range(1, na + 1):
        a = (math.pi / 2) * i / (na + 1)
        sec.add(s.L - s.rf * (1 - math.cos(a)))
        sec.add(s.rr * (1 - math.cos(a)))
    step = {0: s.L / 22.0, 1: s.L / 7.0, 2: s.L / 3.0}[lod]
    n = max(1, int(round(s.L / step)))
    base = [s.L * i / n for i in range(1, n)]
    snap = 0.1 if door_mode else {0: 0.05, 1: 0.14, 2: 0.3}[lod]
    out = []
    for f in sorted(x for x in prim if -1e-6 <= x <= s.L + 1e-6):
        if not out or f - out[-1] > 0.012:
            out.append(f)
    for f in sorted(x for x in sec if -1e-6 <= x <= s.L + 1e-6):
        if min(abs(f - o) for o in out) > snap:
            out.append(f)
    if not door_mode:
        for b in base:
            if min(abs(b - o) for o in out) > step * 0.35:
                out.append(b)
    return sorted(out)


# ---------------------------------------------------------------- classification

def lvl_index(s, lod):
    return {n: i for i, n in enumerate(levels(s, lod))}


def in_ranges(x, ranges):
    return any(a - 1e-4 <= x <= b + 1e-4 for a, b in (ranges or []))


def side_door(s, a, side, xm, lod):
    if lod == 2:
        return None
    li = lvl_index(s, lod)
    for d in s.doors or []:
        if d["kind"] not in ("front", "slide", "rear_hinge") or d["side"] != side:
            continue
        if d["x0"] - 1e-4 <= xm <= d["x1"] + 1e-4 and li[d["lo"]] <= li[a] < li[d["hi"]]:
            return d
    return None


def band_uv(s, side):
    rows = s.band_rows

    def f(p, fz):
        along = (s.L - p.x) if side > 0 else p.x
        return LV.batt_uv(along / s.ck + 0.25, fz, rows)
    return f


def classify(s, a, b, side, xm, lod):
    """Material + uv rule of a loft face between ring levels a -> b at mid x. None = skip."""
    li = lvl_index(s, lod)
    if a == "fc":
        return None
    if a in ("fe", "wt"):
        return LIVERY, sw_uv("under")
    paint = s.paint
    glass_ranges = s.glass_l if side > 0 else s.glass_r
    if a == "sk":
        return LIVERY, sw_uv(s.lower or paint)
    if a == "si":
        return LIVERY, sw_uv(paint)
    if a == "b0":
        if s.band_rows:
            return LIVERY, band_uv(s, side)
        return LIVERY, sw_uv(s.band_sw or paint)
    if a == "b1":
        return LIVERY, sw_uv(s.upper or paint)
    if li["bl"] <= li[a] < li["gt"]:
        if in_ranges(xm, glass_ranges) and cabin_at(s, xm):
            return LIVERY, glass_side(s)
        t = s.text
        if t and lod < 2 and a == t["lo"] and t["x0"] <= xm <= t["x1"]:
            reg = t["region"]

            def tf(p, fz, reg=reg, t=t):
                along = (s.L - p.x) if side > 0 else p.x
                a0 = (s.L - t["x1"]) if side > 0 else t["x0"]
                return LV.ruv(reg, (along - a0) / (t["x1"] - t["x0"]), fz)
            return LIVERY, tf
        return LIVERY, sw_uv(s.pillar or s.upper or paint)
    if a == "gt" and lod < 2:
        return LIVERY, sw_uv(s.rail or s.roof or paint)
    if a == "re" or (a == "gt" and lod == 2):
        if in_ranges(xm, s.glass_top):
            return LIVERY, glass_side(s)
        if s.bonnet and lod < 2 and s.bonnet[0] <= xm <= s.bonnet[1] and not cabin_at(s, xm):
            x0, x1, reg = s.bonnet

            def bf(p, fz):
                wb = 2 * plan_w(s, (x0 + x1) / 2) * 0.86
                return LV.ruv(reg, 0.5 + p.y / wb, (x1 - p.x) / (x1 - x0))
            return LIVERY, bf
        return LIVERY, sw_uv(s.roof or paint)
    return LIVERY, sw_uv(paint)


def cap_class(s, end, a, col, lod):
    cap = (s.rear_cap if end == "rear" else s.front_cap) or {}
    li = lvl_index(s, lod)
    if a == "fc" and lod < 2:
        return LIVERY, sw_uv("under")
    for key, region in (("glass", "glass"), ("dest", None), ("chev", None)):
        spec = cap.get(key)
        if not spec:
            continue
        cols, lo, hi = spec[:3]
        if lod == 2 and (lo not in li or hi not in li):
            continue
        if col in cols and li.get(lo, 99) <= li[a] < li.get(hi, -1):
            if key == "glass":
                return LIVERY, glass_end(s)
            if key == "dest":
                def df(p, fz, cols=cols):
                    hw = cap["half"]
                    return LV.ruv("dest", 0.5 + p.y / (2 * hw * cap.get("dest_w", 0.8)), fz)
                return LIVERY, df
            if key == "chev":
                zlo = spec[3]

                def cf(p, fz, zlo=zlo):
                    hw = cap["half"]
                    return LV.ruv("chevron", 0.5 - p.y / (2 * hw), (p.z - zlo) / hw)
                return LIVERY, cf
    if a in ("b0",) and s.band_rows and cap.get("band"):
        return LIVERY, sw_uv("pblue")
    if li[a] >= li["gt"]:
        return LIVERY, sw_uv(s.roof or s.paint)
    if li[a] >= li["bl"]:
        return LIVERY, sw_uv(s.pillar or s.upper or s.paint)
    if a == "sk":
        return LIVERY, sw_uv(s.lower or s.paint)
    if a == "b0" and s.band_sw and not s.band_rows:
        return LIVERY, sw_uv(s.band_sw)
    return LIVERY, sw_uv(s.paint)


def cap_door(s, end, a, col, lod):
    if lod == 2:
        return None
    li = lvl_index(s, lod)
    for d in s.doors or []:
        if d["kind"] in ("cap", "tailgate") and d["end"] == end and col in d["cols"] and \
                li[d["lo"]] <= li[a] < li[d["hi"]]:
            return d
    return None


# ---------------------------------------------------------------- loft + caps

def emit(mb, pts, cls, n, fz):
    mat, uvf = cls
    mb.face(pts, mat, P.WHITE, n, [uvf(p, f) for p, f in zip(pts, fz)])


def loft(s, lod, body, doors, xs=None):
    """Body faces into `body`; door faces (normal surface) into doors[name] (lists of faces)."""
    xs = xs or stations(s, lod)
    rings = [ring(s, x, lod) for x in xs]
    lv = levels(s, lod)
    for i in range(len(xs) - 1):
        r0, r1 = rings[i], rings[i + 1]
        xm = (xs[i] + xs[i + 1]) / 2
        for j in range(len(lv) - 1):
            a, b = lv[j], lv[j + 1]
            (_, ya0, za0), (_, ya1, za1) = r0[j], r1[j]
            (_, yb0, zb0), (_, yb1, zb1) = r0[j + 1], r1[j + 1]
            if a == "wt" and abs(za0 - s.zsk) < 1e-4 and abs(za1 - s.zsk) < 1e-4:
                continue
            for side in (1, -1):
                pts = [Vector((xs[i], side * ya0, za0)), Vector((xs[i + 1], side * ya1, za1)),
                       Vector((xs[i + 1], side * yb1, zb1)), Vector((xs[i], side * yb0, zb0))]
                dy, dz = (yb0 + yb1 - ya0 - ya1) / 2, (zb0 + zb1 - za0 - za1) / 2
                n = Vector((0.0, side * dz, -dy))
                fz = (0, 0, 1, 1)
                d = side_door(s, a, side, xm, lod)
                cls = classify(s, a, b, side, xm, lod)
                if cls is None:
                    continue
                if d is not None:
                    doors.setdefault(d["name"], []).append((pts, cls, n, fz))
                    emit(body, pts, (LIVERY, sw_uv("interior")), n, fz)
                else:
                    emit(body, pts, cls, n, fz)
    # end caps
    for end, k, nx in (("rear", 0, -1.0), ("front", len(xs) - 1, 1.0)):
        x = xs[k]
        rg = rings[k]
        cap = (s.rear_cap if end == "rear" else s.front_cap) or {}
        F = cap.get("cols", [-1.0, 0.0, 1.0])
        cap["half"] = plan_w(s, x)
        for j in range(len(lv) - 1):
            a = lv[j]
            (_, y0, z0), (_, y1, z1) = rg[j], rg[j + 1]
            if z1 - z0 < 1e-5:
                continue
            for c in range(len(F) - 1):
                fa, fb = F[c], F[c + 1]
                pts = [Vector((x, fa * y0, z0)), Vector((x, fb * y0, z0)), Vector((x, fb * y1, z1)),
                       Vector((x, fa * y1, z1))]
                n = Vector((nx, 0, 0))
                fz = (0, 0, 1, 1)
                cls = cap_class(s, end, a, c, lod)
                d = cap_door(s, end, a, c, lod)
                if d is not None:
                    doors.setdefault(d["name"], []).append((pts, cls, n, fz))
                    emit(body, pts, (LIVERY, sw_uv("interior")), n, fz)
                else:
                    emit(body, pts, cls, n, fz)
    return xs


def door_dir(d):
    if d["kind"] in ("cap", "tailgate"):
        return Vector((-1.0 if d["end"] == "rear" else 1.0, 0, 0))
    return Vector((0, d["side"], 0))


def build_door(d, faces):
    """Outer skin (proud), inner skin, rim. Returns MB in the build frame."""
    mb = MB()
    out = door_dir(d)
    edges = {}

    def key(p):
        return (round(p.x, 4), round(p.y, 4), round(p.z, 4))
    for pts, cls, n, fz in faces:
        o = [p + out * DOOR_PROUD for p in pts]
        emit(mb, o, cls, n, fz)
        is_glass = getattr(cls[1], "is_glass", False)
        if not is_glass:
            inner = [p - out * (DOOR_THICK - DOOR_PROUD) for p in pts]
            emit(mb, list(reversed(inner)), (LIVERY, sw_uv("interior")), -n, fz)
        m = len(pts)
        for i in range(m):
            a, b = pts[i], pts[(i + 1) % m]
            if (a - b).length < 1e-6:
                continue
            k = tuple(sorted((key(a), key(b))))
            edges[k] = None if k in edges else (a, b)
    cen = Vector()
    cnt = 0
    for pts, *_ in faces:
        for p in pts:
            cen += p
            cnt += 1
    cen /= max(cnt, 1)
    for k, e in edges.items():
        if e is None:
            continue
        a, b = e
        q = [a + out * DOOR_PROUD, b + out * DOOR_PROUD, b - out * (DOOR_THICK - DOOR_PROUD),
             a - out * (DOOR_THICK - DOOR_PROUD)]
        mid = (a + b) / 2 - cen
        nrm = mid - out * mid.dot(out)
        mb.face(q, LIVERY, P.WHITE, nrm, [LV.sw(d.get("rim", "white"))] * 4)
    return mb


def handle(mb, s, d, faces):
    if d["kind"] not in ("front", "slide", "rear_hinge") or d.get("handle") is False:
        return
    pts = [p for f in faces for p in f[0]]
    x = (min(p.x for p in pts) + 0.12) if d["kind"] != "rear_hinge" else (max(p.x for p in pts) - 0.12)
    if d["kind"] == "slide":
        x = max(p.x for p in pts) - 0.1
    z = min(pw(s.belt, x), max(p.z for p in pts)) - 0.09
    side = d["side"]
    y = side * (plan_w(s, x) + DOOR_PROUD)
    ya, yb = sorted((y, y + side * 0.025))
    P.box(mb, x - 0.08, x + 0.08, ya, yb, z - 0.016, z + 0.016, LIVERY, P.WHITE,
          uv=box_uv(s.handle_sw or "chrome"), skip=("+y" if side < 0 else "-y",))


def door_pivot(s, d, faces):
    pts = [p for f in faces for p in f[0]]
    out = door_dir(d)
    if d["kind"] in ("front", "slide"):
        x = max(p.x for p in pts)
    elif d["kind"] == "rear_hinge":
        x = min(p.x for p in pts)
    if d["kind"] in ("front", "slide", "rear_hinge"):
        zlo = min(p.z for p in pts)
        y = d["side"] * max(abs(p.y) for p in pts if abs(p.x - x) < 0.02) + out.y * DOOR_PROUD
        return Vector((x, y, zlo))
    if d["kind"] == "cap":
        side = 1 if any(p.y > 0.01 for p in pts) else -1
        y = side * max(abs(p.y) for p in pts)
        xe = pts[0].x + out.x * DOOR_PROUD
        return Vector((xe, y, min(p.z for p in pts)))
    # tailgate: hinge along the top edge
    xe = pts[0].x + out.x * DOOR_PROUD
    return Vector((xe, 0.0, max(p.z for p in pts)))


# ---------------------------------------------------------------- parts

def wheel(mb, s, wx, side, lod):
    segs = {0: 16, 1: 8, 2: 6}[lod]
    R, tw = s.R, s.tw
    yc = side * s.ty
    yo = yc + side * tw / 2
    yi = yc - side * tw / 2
    rr = R * (s.rim_frac or 0.62)
    rim = s.rim or "rim"

    def P3(r, ang, y):
        return Vector((wx + math.cos(ang) * r, y, R + math.sin(ang) * r))
    angs = [2 * math.pi * (i + 0.5) / segs for i in range(segs)]
    if lod == 0:
        prof = [(R * 0.9, yi), (R, yi + side * 0.035), (R, yo - side * 0.035), (R * 0.93, yo),
                (rr * 1.04, yo - side * 0.008), (rr, yo - side * 0.03)]
    elif lod == 1:
        prof = [(R, yi), (R, yo - side * 0.02), (rr, yo - side * 0.025)]
    else:
        prof = [(R, yi), (R, yo)]
    rub = LV.sw("rubber")
    for k in range(len(prof) - 1):
        (r0, y0), (r1, y1) = prof[k], prof[k + 1]
        for i in range(segs):
            j = (i + 1) % segs
            pts = [P3(r0, angs[i], y0), P3(r0, angs[j], y0), P3(r1, angs[j], y1), P3(r1, angs[i], y1)]
            am = (angs[i] + angs[j]) / 2
            radial = Vector((math.cos(am), 0, math.sin(am)))
            n = radial * (side * (y1 - y0)) - Vector((0, side, 0)) * (r1 - r0) * 1.0
            if n.length < 1e-6:
                n = radial
            mb.face(pts, LIVERY, P.WHITE, n, [rub] * 4)
    r_last, y_last = prof[-1]
    disc = [P3(r_last, a, y_last) for a in angs]
    reg = rim if lod < 2 else None
    if reg:
        uv = [LV.ruv(reg, 0.5 + (p.x - wx) / (2 * r_last) * (side), 0.5 + (p.z - R) / (2 * r_last)) for p in disc]
    else:
        uv = [LV.sw("darkgrey")] * len(disc)
    mb.face(disc, LIVERY, P.WHITE, Vector((0, side, 0)), uv)


def wheels(mb, s, lod):
    for wx in s.wheels:
        for side in (1, -1):
            wheel(mb, s, wx, side, lod)


def end_x(s, end, y):
    """x of the body surface at lateral |y| on an end (plan rounding)."""
    y = abs(y)
    W2 = s.W / 2
    if end == "front":
        if y <= W2 - s.rf:
            return s.L
        d = y - (W2 - s.rf)
        return s.L - s.rf + math.sqrt(max(0.0, s.rf * s.rf - d * d))
    if y <= W2 - s.rr:
        return 0.0
    d = y - (W2 - s.rr)
    return s.rr - math.sqrt(max(0.0, s.rr * s.rr - d * d))


def end_patch(mb, s, end, y0, y1, z0, z1, mat, tint, uv, proud=0.008, segs=3, depth=0.02):
    """Curved panel following the end plan shape (lamps, grilles). y0 < y1, same sign."""
    sgn = 1.0 if end == "front" else -1.0
    ys = [y0 + (y1 - y0) * i / segs for i in range(segs + 1)]
    xs = [end_x(s, end, y) + sgn * proud for y in ys]
    for i in range(segs):
        pa, pb = Vector((xs[i], ys[i], z0)), Vector((xs[i + 1], ys[i + 1], z0))
        qa, qb = Vector((xs[i], ys[i], z1)), Vector((xs[i + 1], ys[i + 1], z1))
        n = Vector((sgn * (ys[i + 1] - ys[i]) * 0 + sgn, 0, 0))
        tang = pb - pa
        n = Vector((tang.y * sgn, -tang.x * sgn, 0)) if tang.length > 1e-6 else n
        if n.x * sgn < 0:
            n = -n
        u = uv if not callable(uv) else None
        mb.face([pa, pb, qb, qa], mat, tint, n, [u] * 4 if u else [uv(p) for p in (pa, pb, qb, qa)])
    # thin rim so the lamp reads as a lens with depth
    for y, x in ((ys[0], xs[0]), (ys[-1], xs[-1])):
        a, b = Vector((x, y, z0)), Vector((x, y, z1))
        a2, b2 = a - Vector((sgn * depth, 0, 0)), b - Vector((sgn * depth, 0, 0))
        n = Vector((0, -1 if y == ys[0] else 1, 0)) * (1 if y1 > y0 else -1)
        mb.face([a, b, b2, a2], mat, tint, n, [uv if not callable(uv) else uv(a)] * 4)
    a = [Vector((x, y, z1)) for x, y in zip(xs, ys)]
    a2 = [p - Vector((sgn * depth, 0, 0)) for p in a]
    for i in range(segs):
        mb.face([a[i], a[i + 1], a2[i + 1], a2[i]], mat, tint, (0, 0, 1),
                [uv if not callable(uv) else uv(a[i])] * 4)


def box_uv(name):
    uv = LV.sw(name)
    return lambda p: uv


def region_box_face(reg, axis_u, axis_v, o, su, sv, flip=False):
    def f(p):
        d = p - o
        fu = d.dot(axis_u) / su + 0.5
        fv = d.dot(axis_v) / sv + 0.5
        return LV.ruv(reg, 1 - fu if flip else fu, fv)
    return f


def plate(mb, s, end):
    """Number plate on an end, 4:1 like the atlas region; text reads from the viewer's side."""
    spec = s.plate_f if end == "front" else s.plate_r
    if not spec:
        return
    dx, z0 = spec
    hw, h = 0.26, 0.13
    sgn = 1 if end == "front" else -1
    x = end_x(s, end, 0) + sgn * dx
    reg = "plate_f" if end == "front" else "plate_r"
    a, b = (-hw, hw) if end == "front" else (hw, -hw)
    pts = [Vector((x, a, z0)), Vector((x, b, z0)), Vector((x, b, z0 + h)), Vector((x, a, z0 + h))]
    uv = [LV.ruv(reg, 0, 0), LV.ruv(reg, 1, 0), LV.ruv(reg, 1, 1), LV.ruv(reg, 0, 1)]
    mb.face(pts, LIVERY, P.WHITE, (sgn, 0, 0), uv)


def bumper(mb, s, end, lod):
    b = s.bumper_f if end == "front" else s.bumper_r
    if not b:
        return
    z0, z1, depth, proud, name = b
    hw = plan_w(s, s.L / 2) - 0.03
    if end == "front":
        x1 = s.L + proud
        x0 = x1 - depth
    else:
        x0 = -proud
        x1 = x0 + depth
    if lod == 0:
        P.bbox(mb, x0, x1, -hw, hw, z0, z1, LIVERY, P.WHITE, b=0.03, uv=box_uv(name), bottom=False)
    else:
        P.box(mb, x0, x1, -hw, hw, z0, z1, LIVERY, P.WHITE, uv=box_uv(name), skip=("-z",))


def mirror(mb, s, side, lod):
    m = s.mirror
    if not m or lod == 2:
        return
    x, z, size = m
    w = plan_w(s, x)
    y0 = side * (w - 0.02)
    y1 = side * (w + size[1])
    if lod == 0:
        P.cyl(mb, (x - 0.02, y0, z - 0.05), (x - 0.02, (y0 + y1) / 2, z - 0.05), 0.018, 4, LIVERY,
              P.WHITE, uv=[LV.sw("plastic")] * 4)
    ya, yb = sorted(((y0 + y1) / 2, y1))
    if lod == 0:
        P.bbox(mb, x - size[0], x, ya, yb, z - size[2] / 2, z + size[2] / 2, LIVERY, P.WHITE, b=0.015,
               uv=box_uv(s.mirror_sw or "plastic"), bottom=True)
    else:
        P.box(mb, x - size[0], x, ya, yb, z - size[2] / 2, z + size[2] / 2, LIVERY, P.WHITE,
              uv=box_uv(s.mirror_sw or "plastic"))


def grille(mb, s, lod):
    g = s.grille
    if not g:
        return
    hw, z0, z1 = g
    x = end_x(s, "front", 0) + 0.006
    reg = "grille"
    pts = [Vector((x, hw, z0)), Vector((x, -hw, z0)), Vector((x, -hw, z1)), Vector((x, hw, z1))]
    uv = [LV.ruv(reg, 0, 0), LV.ruv(reg, 1, 0), LV.ruv(reg, 1, 1), LV.ruv(reg, 0, 1)]
    mb.face(pts, LIVERY, P.WHITE, (1, 0, 0), uv)
    if lod == 0:
        P.box(mb, x - 0.02, x + 0.012, -hw - 0.025, hw + 0.025, z1, z1 + 0.025, LIVERY, P.WHITE,
              uv=box_uv(s.grille_trim or "chrome"), skip=("-x",))


def lightbar_base(mb, s, lod):
    lb = s.lightbar
    if not lb:
        return
    xc, half, z0, depth, h = lb[:5]
    P.box(mb, xc - depth / 2, xc + depth / 2, -half, half, z0, z0 + 0.035, LIVERY, P.WHITE,
          uv=box_uv("plastic"), skip=("-z",))
    # clear centre section between the two blue halves
    P.box(mb, xc - depth / 2 + 0.01, xc + depth / 2 - 0.01, -0.12, 0.12, z0 + 0.035, z0 + 0.035 + h,
          LIVERY, P.WHITE, uv=box_uv("lens_clear"), skip=("-z",))
    if lod == 0:
        for side in (1, -1):
            P.box(mb, xc - 0.04, xc + 0.04, side * (half - 0.06) - 0.02, side * (half - 0.06) + 0.02,
                  pw(s.top, xc) - 0.01, z0, LIVERY, P.WHITE, uv=box_uv("plastic"), skip=("-z",))


def lightbar_lights(s):
    lb = s.lightbar
    out = {}
    if not lb:
        return out
    xc, half, z0, depth, h = lb[:5]
    for side, nm in ((1, "Light_BlueBar_L"), (-1, "Light_BlueBar_R")):
        mb = MB()
        ya, yb = sorted((side * 0.12, side * half))
        P.box(mb, xc - depth / 2 + 0.005, xc + depth / 2 - 0.005, ya, yb, z0 + 0.035, z0 + 0.035 + h,
              LIGHT, P.L_BLUE, uv="u", skip=("-z",))
        out[nm] = (mb, Vector((xc, (ya + yb) / 2, z0 + 0.035 + h / 2)))
    return out


def lamp_lights(s):
    """Head/tail/grille lights as separate emissive objects (origin = lamp centre)."""
    out = {}
    for nm, end, ya, yb, z0, z1, col in s.lamps or []:
        for side, suf in ((1, "_L"), (-1, "_R")):
            mb = MB()
            y0, y1 = side * ya, side * yb
            end_patch(mb, s, end, y0, y1, z0, z1, LIGHT, col, "u_dummy", proud=0.01, segs=2, depth=0.02)
            # replace dummy uv with 0..1 per face
            mb.f = [(pts, mat, tint, "u") for pts, mat, tint, uv in mb.f]
            c = Vector((end_x(s, end, (ya + yb) / 2), side * (ya + yb) / 2, (z0 + z1) / 2))
            out[nm + suf] = (mb, c)
    for nm, c, size, col in s.point_lights or []:
        mb = MB()
        P.box(mb, c[0] - size[0] / 2, c[0] + size[0] / 2, c[1] - size[1] / 2, c[1] + size[1] / 2,
              c[2] - size[2] / 2, c[2] + size[2] / 2, LIGHT, col, uv="u", skip=("-z",))
        out[nm] = (mb, Vector(c))
    return out


def lamp_housings(mb, s, lod):
    """Lens-coloured housings on the body (always present; LOD2 uses them as the lamps)."""
    for nm, end, ya, yb, z0, z1, col in s.lamps or []:
        lens = "lens_red" if col == P.L_RED else ("lens_blue" if col == P.L_BLUE else
                                                  ("lens_amber" if col == P.L_AMBER else "lens_clear"))
        for side in (1, -1):
            y0, y1 = side * (ya - 0.015), side * (yb + 0.015)
            end_patch(mb, s, end, y0, y1, z0 - 0.015, z1 + 0.015, LIVERY, P.WHITE,
                      LV.sw(lens if lod == 2 else "chrome"), proud=0.003, segs=2 if lod < 2 else 1, depth=0.01)
            if lod < 2:
                # WP5b: lens on the body under the emissive child, so a parked car with its Light_*
                # children switched off still shows coloured lamps (one material, batchable)
                end_patch(mb, s, end, side * ya, side * yb, z0, z1, LIVERY, P.WHITE, LV.sw(lens),
                          proud=0.006, segs=2, depth=0.003)


def arch_lips(mb, s, lod):
    """WP5b wheel-arch trims: a flared lip round each arch so the wheels read from the RTS camera."""
    if lod == 2 or s.no_arch_lip:
        return
    k = 9 if lod == 0 else 5
    lip = s.arch_lip or 0.06
    uv = LV.sw(s.arch_sw or "arch")
    for wx in s.wheels:
        lo = math.asin(max(-1.0, min(1.0, (s.zsk + 0.02 - s.R) / s.Ra)))
        angs = [lo + (math.pi - 2 * lo) * i / (k - 1) for i in range(k)]
        for side in (1, -1):
            ring_in, ring_out, ring_back = [], [], []
            for a in angs:
                x = wx - math.cos(a) * s.Ra
                z = s.R + math.sin(a) * s.Ra
                w = plan_w(s, x) - s.tuck * 0.5
                d = Vector((-math.cos(a), 0, math.sin(a)))
                ring_in.append(Vector((x, side * (w + 0.022), z)))
                ring_out.append(Vector((x, side * (w + 0.022), z)) + d * lip)
                ring_back.append(Vector((x, side * (w - 0.03), z)))
            for i in range(k - 1):
                f = [ring_in[i], ring_in[i + 1], ring_out[i + 1], ring_out[i]]
                mb.face(f if side > 0 else list(reversed(f)), LIVERY, P.WHITE, (0, side, 0), [uv] * 4)
                g = [ring_back[i], ring_back[i + 1], ring_in[i + 1], ring_in[i]]
                am = (angs[i] + angs[i + 1]) / 2
                mb.face(g, LIVERY, P.WHITE, (math.cos(am), 0, -math.sin(am)), [uv] * 4)


def roof_id(mb, s, lod):
    """WP5b roof ID number for the air-support view (police only): s.roofid = (region, x0, x1, half_w)."""
    if not s.roofid:
        return
    reg, x0, x1, hw = s.roofid
    z = max(pw(s.top, x0), pw(s.top, x1)) + (s.crown or 0.0) + 0.006
    pts = [Vector((x0, hw, z)), Vector((x0, -hw, z)), Vector((x1, -hw, z)), Vector((x1, hw, z))]
    # reads upright when the vehicle points up the screen
    uv = [LV.ruv(reg, 0, 0), LV.ruv(reg, 1, 0), LV.ruv(reg, 1, 1), LV.ruv(reg, 0, 1)]
    mb.face(pts, LIVERY, P.WHITE, (0, 0, 1), uv)


def window_bars(mb, s, side, ranges, lod, door=None):
    """Riot-carrier window guards: vertical bars over side glass."""
    if lod == 2:
        return
    step = 0.11 if lod == 0 else 0.5
    for a, b in ranges:
        if door is not None and not (door["x0"] - 1e-3 <= a and b <= door["x1"] + 1e-3):
            continue
        if door is None and any(d.get("side") == side and d["kind"] == "slide" and d["x0"] - 1e-3 <= a and
                                b <= d["x1"] + 1e-3 for d in s.doors or []):
            continue
        n = max(2, int((b - a) / step))
        zb, zt = pw(s.belt, (a + b) / 2) - 0.02, pw(s.top, (a + b) / 2) - s.drip + 0.02
        w = plan_w(s, (a + b) / 2) + (DOOR_PROUD if door else 0.0)
        if lod == 1:
            # WP5b: flat outward strips at LOD1 (same outer faces as the LOD0 boxes) keep the riot van under 2000
            bo = w + 0.025 if side > 0 else -w + 0.005
            ro = w + 0.03 if side > 0 else -w + 0.005
            gu = [LV.sw("darkgrey")] * 4
            strips = [(a + (b - a) * i / n - 0.012, a + (b - a) * i / n + 0.012, zb, zt, bo) for i in range(n + 1)]
            strips += [(a, b, z - 0.02, z + 0.02, ro) for z in (zb, zt)]
            for x0, x1, z0, z1, yo in strips:
                f = [Vector((x0, yo, z0)), Vector((x1, yo, z0)), Vector((x1, yo, z1)), Vector((x0, yo, z1))]
                mb.face(list(reversed(f)) if side > 0 else f, LIVERY, P.WHITE, (0, side, 0), gu)
            continue
        for i in range(n + 1):
            x = a + (b - a) * i / n
            P.box(mb, x - 0.012, x + 0.012, side * w - 0.03 if side > 0 else side * w + 0.005,
                  side * w - 0.005 + 0.03 if side > 0 else side * w + 0.035, zb, zt, LIVERY, P.WHITE,
                  uv=box_uv("darkgrey"), skip=("-z", "+y" if side < 0 else "-y"))
        for z in (zb, zt):
            P.box(mb, a, b, side * w - 0.03 if side > 0 else side * w + 0.005,
                  side * w + 0.035 if side < 0 else side * w + 0.03, z - 0.02, z + 0.02, LIVERY, P.WHITE,
                  uv=box_uv("darkgrey"), skip=("+y" if side < 0 else "-y",) + (("-z",) if lod else ()))


# ---------------------------------------------------------------- assembly

def body_mb(s, lod, door_faces=None):
    mb = MB()
    doors = {}
    loft(s, lod, mb, doors)
    if door_faces is not None:
        door_faces.update(doors)
    if lod == 2:
        for nm, faces in doors.items():
            for pts, cls, n, fz in faces:
                emit(mb, pts, cls, n, fz)
    wheels(mb, s, lod)
    arch_lips(mb, s, lod)
    roof_id(mb, s, lod)
    bumper(mb, s, "front", lod)
    bumper(mb, s, "rear", lod)
    grille(mb, s, lod)
    lamp_housings(mb, s, lod)
    lightbar_base(mb, s, lod)
    if lod < 2:
        plate(mb, s, "front")
        plate(mb, s, "rear")
        for side in (1, -1):
            mirror(mb, s, side, lod)
            if s.bars:
                window_bars(mb, s, side, s.glass_l if side > 0 else s.glass_r, lod)
    else:
        for side in (1, -1):
            mirror(mb, s, side, 1)
        if s.lightbar:
            xc, half, z0, depth, h = s.lightbar[:5]
            P.box(mb, xc - depth / 2, xc + depth / 2, -half, half, z0 + 0.03, z0 + 0.03 + h, LIVERY,
                  P.WHITE, uv=box_uv("lens_blue"), skip=("-z",))
    for fn in s.extra_parts or []:
        fn(mb, s, lod)
    return mb


def centre_fn(s):
    off = Vector((s.L / 2, 0, 0))
    return lambda p: p - off


def build(s, outdir, log):
    P.clear_scene()
    rot = P.VEHICLE_ROT
    cf = centre_fn(s)
    root = P.make_empty(s.name, rot)
    door_faces = {}
    tris = {}
    shared_tris = 0
    for lod in (0, 1, 2):
        mb = body_mb(s, lod).transformed(cf)
        o = P.make_object(mb, "%s_LOD%d" % (s.name, lod), rot, rays=12 if lod else 16)
        P.parent_keep(o, root)
        tris[lod] = P.tri_count(o)
    loft(s, 1, MB(), door_faces, xs=stations(s, 1, door_mode=True))
    names = []
    for d in s.doors or []:
        faces = door_faces.get(d["name"])
        if not faces:
            print("WARNING door without faces", s.name, d["name"])
            continue
        mb = build_door(d, faces)
        handle(mb, s, d, faces)
        if s.bars and d["kind"] == "slide":
            window_bars(mb, s, d["side"], s.glass_l if d["side"] > 0 else s.glass_r, 0, door=d)
        piv = door_pivot(s, d, faces)
        o = P.make_object(mb.transformed(cf), d["name"], rot, origin=cf(piv), rays=10)
        P.parent_keep(o, root)
        shared_tris += P.tri_count(o)
        names.append((d["name"], d["kind"], d.get("open", "")))
    lights = {}
    lights.update(lightbar_lights(s))
    lights.update(lamp_lights(s))
    for nm, (mb, c) in sorted(lights.items()):
        o = P.make_object(mb.transformed(cf), nm, rot, origin=cf(c), ao=False)
        P.parent_keep(o, root)
        shared_tris += P.tri_count(o)
        names.append((nm, "light", ""))
    for fn in s.children or []:
        for nm, mb, piv, parent, kind in fn(s):
            o = P.make_object(mb.transformed(cf), nm, rot, origin=cf(piv), rays=10) if mb else \
                P.make_empty(nm, rot, cf(piv))
            par = root if parent is None else next(c for c in root.children_recursive if c.name == parent)
            P.parent_keep(o, par)
            if parent is not None:
                o.location = o.location - par.location
            if mb:
                shared_tris += P.tri_count(o)
            names.append((nm, kind, ""))
    for nm, pos in (s.points or {}).items():
        e = P.make_empty(nm, rot, cf(Vector(pos)))
        P.parent_keep(e, root)
        names.append((nm, "point", ""))
    bpy_path = "%s/%s.fbx" % (outdir, s.name)
    P.export_fbx(root, bpy_path)
    line = "%s\tLOD0 %d\tLOD1 %d\tLOD2 %d\t(body %d/%d + shared children %d)\t%s" % (
        s.name, tris[0] + shared_tris, tris[1] + shared_tris, tris[2], tris[0], tris[1], shared_tris,
        ", ".join(n for n, _, _ in names))
    print("EXPORTED", line, flush=True)
    P.log_line(log, line)
    return tris, shared_tris, names
