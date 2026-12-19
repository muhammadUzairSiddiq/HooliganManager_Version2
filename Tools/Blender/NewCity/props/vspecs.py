"""Vehicle definitions for the Harbourne kit (WP5). Dimensions in metres, x from the rear bumper
line forward, real-world sizes (Sprinter-class van 5.93 m, estate 4.78 m, bus 11 m)."""
import math

from mathutils import Vector

import livery as LV
import plib as P
from plib import LIGHT, LIVERY, MB
from vehicles import S, box_uv, plan_w, pw


def side_doors(x0, x1, lo="si", hi="gt", prefix="Front", kind="front"):
    return [dict(name="Door_%sLeft" % prefix, kind=kind, side=1, x0=x0, x1=x1, lo=lo, hi=hi),
            dict(name="Door_%sRight" % prefix, kind=kind, side=-1, x0=x0, x1=x1, lo=lo, hi=hi)]


def copy(s, **kw):
    d = S(s)
    d.update(kw)
    return d


# ---------------------------------------------------------------- extra parts

def roof_rails(x0, x1, y, h=0.07):
    def f(mb, s, lod):
        if lod == 2:
            return
        segs = 6 if lod == 0 else 4
        for side in (1, -1):
            z = pw(s.top, (x0 + x1) / 2)
            P.cyl(mb, (x0, side * y, z + h), (x1, side * y, z + h), 0.02, segs, LIVERY, uv=[LV.sw("darkgrey")] * 4,
                  cap_a=True)
            for x in (x0 + 0.05, (x0 + x1) / 2, x1 - 0.05):
                P.box(mb, x - 0.03, x + 0.03, side * y - 0.02, side * y + 0.02, pw(s.top, x) - 0.01, z + h,
                      LIVERY, uv=box_uv("darkgrey"), skip=("-z",))
    return f


def riot_front(mb, s, lod):
    if lod == 2:
        return
    # push bar in front of the grille
    x = s.L + 0.14
    segs = 6 if lod == 0 else 4
    col = [LV.sw("darkgrey")] * 4
    for y in (-0.5, 0.5):
        P.cyl(mb, (x, y, 0.36), (x, y, 1.0), 0.03, segs, LIVERY, uv=col)
        P.cyl(mb, (x, y, 0.42), (s.L + 0.06, y, 0.42), 0.025, segs, LIVERY, uv=col)
    for z in (0.68, 1.0):
        P.cyl(mb, (x, -0.5, z), (x, 0.5, z), 0.03, segs, LIVERY, uv=col, cap_a=True)
    # folded windscreen guard on the cab roof
    z = 2.64
    P.box(mb, 3.95, 4.45, -0.86, 0.86, z, z + 0.035, LIVERY, uv=box_uv("darkgrey"))
    if lod == 0:
        for k in range(7):
            y = -0.78 + k * 0.26
            P.box(mb, 3.97, 4.43, y - 0.012, y + 0.012, z + 0.035, z + 0.05, LIVERY, uv=box_uv("plastic"),
                  skip=("-z",))


def taxi_sign(mb, s, lod):
    x0, x1, hw = 2.78, 2.98, 0.27
    z0 = pw(s.top, (x0 + x1) / 2) + 0.005
    z1 = z0 + 0.13

    def front(p):
        return LV.ruv("taxi", 0.5 + p.y / (2 * hw), (p.z - z0) / (z1 - z0))

    def back(p):
        return LV.ruv("taxi", 0.5 - p.y / (2 * hw), (p.z - z0) / (z1 - z0))
    yel = LV.sw("yellow")
    uv = {"+x": front, "-x": back, "+y": lambda p: yel, "-y": lambda p: yel, "+z": lambda p: LV.sw("plastic"),
          "-z": lambda p: yel}
    P.box(mb, x0, x1, -hw, hw, z0, z1, LIVERY, uv=uv, skip=("-z",))


def bus_door(mb, s, lod):
    """Front entrance door (nearside) and the driver's side window frame."""
    x0, x1 = 9.0, 10.2
    w = plan_w(s, (x0 + x1) / 2) + 0.006
    g = LV.sw("glass")
    f = LV.sw("black")
    P.box(mb, x0, x1, w - 0.01, w, 0.36, 2.66, LIVERY, uv={"+y": lambda p: g, "-y": lambda p: g,
                                                       "-x": lambda p: f, "+x": lambda p: f,
                                                       "+z": lambda p: f, "-z": lambda p: f})
    if lod < 2:
        xm = (x0 + x1) / 2
        P.box(mb, xm - 0.02, xm + 0.02, w, w + 0.012, 0.36, 2.66, LIVERY, uv=box_uv("black"), skip=("-y",))
        P.box(mb, x0, x1, w, w + 0.012, 1.2, 1.24, LIVERY, uv=box_uv("black"), skip=("-y",))


def wc_extras(mb, s, lod):
    if lod == 2:
        return
    # side lockers: shallow panels with a dark gap on the box body
    for side in (1, -1):
        w = plan_w(s, 3.0)
        for x0, x1 in ((0.4, 1.55), (2.85, 4.1), (4.25, 5.5)):
            ya, yb = sorted((side * w, side * (w + 0.015)))
            P.box(mb, x0, x1, ya, yb, 0.62, 1.02, LIVERY, uv=box_uv("darkgrey"),
                  skip=("+y" if side < 0 else "-y",))
    # rear ladder
    if lod == 0:
        for y in (-0.75, -0.45):
            P.cyl(mb, (-0.05, y, 0.9), (-0.05, y, 3.25), 0.02, 4, LIVERY, uv=[LV.sw("darkgrey")] * 4)
        for k in range(8):
            z = 1.1 + k * 0.28
            P.cyl(mb, (-0.05, -0.75, z), (-0.05, -0.45, z), 0.015, 4, LIVERY, uv=[LV.sw("darkgrey")] * 4)


def wc_children(s):
    """Water cannon turret (yaw) and nozzle (pitch) with a muzzle point for the water effect."""
    xt, zt = 5.3, 3.22
    tur = MB()
    P.cyl(tur, (xt, 0, zt), (xt, 0, zt + 0.12), 0.42, 16, LIVERY, uv=[LV.sw("darkgrey")] * 4)
    P.bbox(tur, xt - 0.35, xt + 0.3, -0.3, 0.3, zt + 0.12, zt + 0.46, LIVERY, b=0.04, uv=box_uv("navy"))
    P.bbox(tur, xt + 0.05, xt + 0.25, -0.22, 0.22, zt + 0.46, zt + 0.52, LIVERY, b=0.015, uv=box_uv("plastic"))
    noz = MB()
    zn = zt + 0.32
    cols = [LV.sw("darkgrey")] * 4
    P.cyl(noz, (xt + 0.2, 0, zn), (xt + 0.35, 0, zn), 0.14, 10, LIVERY, uv=cols, cap_a=True)
    P.cyl(noz, (xt + 0.35, 0, zn), (xt + 1.3, 0, zn), 0.075, 10, LIVERY, uv=cols)
    P.cyl(noz, (xt + 1.3, 0, zn), (xt + 1.42, 0, zn), 0.075, 10, LIVERY, r2=0.05, uv=[LV.sw("chrome")] * 4)
    return [("Cannon_Turret", tur, Vector((xt, 0, zt)), None, "yaw"),
            ("Cannon_Nozzle", noz, Vector((xt + 0.2, 0, zn)), "Cannon_Turret", "pitch"),
            ("Cannon_Muzzle", None, Vector((xt + 1.45, 0, zn)), "Cannon_Nozzle", "point")]


# ---------------------------------------------------------------- vans

VAN = S(
    name="PoliceVan", L=5.93, W=2.02, R=0.355, tw=0.235, ty=2.02 / 2 - 0.235 / 2 - 0.035, Ra=0.43,
    wheels=[1.27, 4.935], zsk=0.42, zsi=0.58, zb0=0.80, zb1=1.40, band_rows=2, ck=0.6,
    top=[(0, 2.40), (0.05, 2.55), (0.18, 2.62), (4.30, 2.62), (4.50, 2.55), (5.18, 1.40), (5.50, 1.24),
         (5.85, 1.10), (5.93, 1.02)],
    belt=[(0, 1.42), (5.0, 1.42), (5.25, 1.36)],
    drip=0.10, tumble=0.06, hood_tumble=0.03, rround=0.07, crown=0.02, rf=0.30, rr=0.10, tuck=0.03,
    belt_in=0.01, paint="white", lower="plastic", rim="rim_steel",
    glass_l=[(4.45, 5.06)], glass_r=[(4.45, 5.06)], glass_top=[(4.52, 5.16)],
    extras=[1.85, 2.15],
    text=dict(x0=0.55, x1=3.05, lo="e0", hi="e1", region="police"),
    bonnet=(5.22, 5.86, "police_mir"),
    doors=side_doors(4.28, 5.18, lo="b0") + [
        dict(name="Door_SlideLeft", kind="slide", side=1, x0=2.95, x1=4.20, lo="si", hi="gt"),
        dict(name="Door_RearLeft", kind="cap", end="rear", cols=[2], lo="si", hi="gt"),
        dict(name="Door_RearRight", kind="cap", end="rear", cols=[1], lo="si", hi="gt")],
    rear_cap=dict(cols=[-1, -0.88, 0, 0.88, 1], chev=([1, 2], "si", "bl", 0.58), glass=([1, 2], "bl", "e1")),
    front_cap=dict(cols=[-1, 1]),
    bumper_f=(0.34, 0.62, 0.24, 0.06, "plastic"), bumper_r=(0.36, 0.56, 0.2, 0.08, "plastic"),
    grille=(0.46, 0.64, 0.98), mirror=(5.10, 1.62, (0.10, 0.20, 0.34)),
    plate_f=(0.065, 0.42), plate_r=(0.085, 0.40),
    lamps=[("Light_Head", "front", 0.56, 0.86, 0.84, 0.98, P.L_WARM),
           ("Light_Tail", "rear", 0.82, 0.97, 0.66, 1.16, P.L_RED),
           ("Light_BlueGrille", "front", 0.22, 0.38, 0.70, 0.76, P.L_BLUE)],
    point_lights=[("Light_BlueRear_L", (0.10, 0.70, 2.62), (0.12, 0.24, 0.09), P.L_BLUE),
                  ("Light_BlueRear_R", (0.10, -0.70, 2.62), (0.12, 0.24, 0.09), P.L_BLUE)],
    lightbar=(4.15, 0.80, 2.635, 0.34, 0.13), roofid=("roofid_a", 1.55, 2.35, 0.80),
    points={"Point_ExitRear": (-0.9, 0, 0), "Point_ExitSide": (3.55, 1.75, 0), "Point_Driver": (4.7, -1.6, 0)},
)

RIOT = copy(
    VAN, name="PoliceRiotVan", extras=[], text=None, bars=True,
    glass_l=[(0.42, 1.52), (1.72, 2.78), (3.08, 4.10), (4.45, 5.06)],
    glass_r=[(0.42, 1.52), (1.72, 2.78), (3.08, 4.10), (4.45, 5.06)],
    rear_cap=dict(cols=[-1, -0.88, 0, 0.88, 1], chev=([1, 2], "si", "bl", 0.58), glass=([1, 2], "bl", "gt")),
    lightbar=(4.15, 0.84, 2.635, 0.34, 0.13), roofid=("roofid_b", 1.65, 2.35, 0.70),
    extra_parts=[riot_front, roof_rails(0.4, 3.7, 0.86)],
)

WATER = S(
    name="PoliceWaterCannon", L=8.0, W=2.50, R=0.52, tw=0.32, ty=1.25 - 0.16 - 0.04, Ra=0.58,
    wheels=[2.2, 6.6], zsk=0.55, zsi=0.70, zb0=1.10, zb1=1.70, band_rows=2, ck=0.6,
    top=[(0, 3.10), (0.06, 3.22), (5.90, 3.22), (6.00, 3.00), (6.10, 2.98), (7.70, 2.98), (7.86, 2.90),
         (7.98, 2.30), (8.0, 2.20)],
    belt=[(0, 1.78), (8.0, 1.78)],
    drip=0.12, tumble=0.05, hood_tumble=0.03, rround=0.08, crown=0.02, rf=0.22, rr=0.12, tuck=0.03,
    belt_in=0.01, paint="navy", rim="rim_steel",
    glass_l=[(6.45, 7.75)], glass_r=[(6.45, 7.75)], glass_top=[(7.87, 7.985)],
    extras=[2.35, 2.85],
    text=dict(x0=0.5, x1=4.5, lo="e0", hi="e1", region="police_navy"),
    doors=side_doors(6.35, 7.72, lo="b0"),
    rear_cap=dict(cols=[-1, -0.9, 0, 0.9, 1], chev=([1, 2], "si", "b1", 0.70)),
    front_cap=dict(cols=[-1, 1]),
    bumper_f=(0.45, 0.78, 0.26, 0.08, "plastic"), bumper_r=(0.50, 0.76, 0.2, 0.06, "plastic"),
    grille=(0.62, 0.86, 1.40), grille_trim="darkgrey", mirror=(7.62, 2.1, (0.10, 0.26, 0.46)),
    plate_f=(0.085, 0.52), plate_r=(0.065, 0.56),
    lamps=[("Light_Head", "front", 0.74, 1.08, 0.86, 1.0, P.L_WARM),
           ("Light_Tail", "rear", 0.98, 1.20, 0.82, 1.30, P.L_RED),
           ("Light_BlueGrille", "front", 0.30, 0.50, 1.44, 1.52, P.L_BLUE)],
    point_lights=[("Light_BlueRear_L", (0.12, 0.95, 3.27), (0.14, 0.26, 0.10), P.L_BLUE),
                  ("Light_BlueRear_R", (0.12, -0.95, 3.27), (0.14, 0.26, 0.10), P.L_BLUE)],
    lightbar=(7.25, 0.98, 2.995, 0.34, 0.13), roofid=("roofid_b", 2.0, 2.95, 0.95),
    extra_parts=[wc_extras, roof_rails(0.3, 4.6, 1.12)],
    children=[wc_children],
)

# ---------------------------------------------------------------- cars

ESTATE = S(
    name="Car_Estate", L=4.78, W=1.80, R=0.32, tw=0.205, ty=0.90 - 0.1025 - 0.035, Ra=0.36,
    wheels=[0.95, 3.73], zsk=0.20, zsi=0.30, zb0=0.55, zb1=0.85, band_rows=0, ck=0.6,
    top=[(0, 1.36), (0.10, 1.43), (0.30, 1.47), (2.75, 1.48), (3.05, 1.42), (3.62, 0.98), (4.30, 0.86),
         (4.70, 0.76), (4.78, 0.70)],
    belt=[(0, 0.98), (3.40, 0.95), (3.70, 0.92), (4.78, 0.74)],
    drip=0.05, tumble=0.15, hood_tumble=0.03, rround=0.08, crown=0.025, rf=0.42, rr=0.20, tuck=0.05,
    belt_in=0.025, paint="silver", lower="plastic",
    glass_l=[(0.22, 1.26), (1.36, 2.32), (2.42, 3.40)], glass_r=[(0.22, 1.26), (1.36, 2.32), (2.42, 3.40)],
    glass_top=[(3.06, 3.60)],
    doors=side_doors(2.37, 3.47) + side_doors(1.30, 2.37, prefix="Rear") + [
        dict(name="Door_Tailgate", kind="tailgate", end="rear", cols=[1], lo="b0", hi="re")],
    rear_cap=dict(cols=[-1, -0.9, 0.9, 1], glass=([1], "bl", "gt")),
    front_cap=dict(cols=[-1, 1]),
    bumper_f=(0.22, 0.48, 0.16, 0.05, "plastic"), bumper_r=(0.24, 0.50, 0.14, 0.05, "plastic"),
    grille=(0.36, 0.50, 0.66), mirror=(3.42, 0.97, (0.08, 0.15, 0.10)),
    plate_f=(0.054, 0.31), plate_r=(0.054, 0.31),
    lamps=[("Light_Head", "front", 0.40, 0.78, 0.56, 0.66, P.L_WARM),
           ("Light_Tail", "rear", 0.60, 0.86, 0.80, 1.05, P.L_RED)],
    points={"Point_ExitSide": (1.9, 1.4, 0)},
)

POLICE_CAR = copy(
    ESTATE, name="PoliceCar", paint="white", lower="white", band_rows=1, zb0=0.55, zb1=0.85,
    bumper_f=(0.22, 0.48, 0.16, 0.05, "white"), bumper_r=(0.24, 0.50, 0.14, 0.05, "white"),
    bonnet=(3.70, 4.66, "police_mir"),
    lamps=ESTATE.lamps + [("Light_BlueGrille", "front", 0.12, 0.26, 0.50, 0.56, P.L_BLUE)],
    point_lights=[("Light_BlueRear_L", (0.16, 0.55, 1.47), (0.08, 0.18, 0.05), P.L_BLUE),
                  ("Light_BlueRear_R", (0.16, -0.55, 1.47), (0.08, 0.18, 0.05), P.L_BLUE)],
    lightbar=(2.62, 0.64, 1.50, 0.30, 0.11), roofid=("roofid_a", 1.15, 1.75, 0.60),
    points={"Point_ExitRear": (-0.8, 0, 0), "Point_ExitSide": (1.9, 1.4, 0)},
)

HATCH = S(
    name="Car_Hatchback", L=4.06, W=1.74, R=0.30, tw=0.195, ty=0.87 - 0.0975 - 0.035, Ra=0.34,
    wheels=[0.74, 3.23], zsk=0.19, zsi=0.29, zb0=0.55, zb1=0.60, band_rows=0, ck=0.6,
    top=[(0, 1.02), (0.06, 1.24), (0.32, 1.42), (0.50, 1.46), (2.20, 1.47), (2.50, 1.40), (3.02, 0.94),
         (3.55, 0.84), (3.98, 0.74), (4.06, 0.68)],
    belt=[(0, 0.96), (3.0, 0.92), (3.25, 0.88), (4.06, 0.72)],
    drip=0.05, tumble=0.15, hood_tumble=0.03, rround=0.08, crown=0.025, rf=0.40, rr=0.22, tuck=0.05,
    belt_in=0.025, paint="red", lower="plastic",
    glass_l=[(0.42, 0.98), (1.05, 1.74), (1.82, 2.78)], glass_r=[(0.42, 0.98), (1.05, 1.74), (1.82, 2.78)],
    glass_top=[(0.07, 0.45), (2.52, 3.0)],
    doors=side_doors(1.78, 2.92) + side_doors(1.06, 1.78, prefix="Rear"),
    rear_cap=dict(cols=[-1, 1]), front_cap=dict(cols=[-1, 1]),
    bumper_f=(0.20, 0.46, 0.15, 0.05, "plastic"), bumper_r=(0.22, 0.48, 0.13, 0.05, "plastic"),
    grille=(0.34, 0.47, 0.62), mirror=(2.88, 0.92, (0.08, 0.14, 0.10)),
    plate_f=(0.054, 0.29), plate_r=(0.054, 0.30),
    lamps=[("Light_Head", "front", 0.38, 0.74, 0.55, 0.65, P.L_WARM),
           ("Light_Tail", "rear", 0.58, 0.82, 0.78, 0.98, P.L_RED)],
)

SALOON = S(
    name="Car_Saloon", L=4.75, W=1.80, R=0.32, tw=0.205, ty=0.90 - 0.1025 - 0.035, Ra=0.36,
    wheels=[0.98, 3.76], zsk=0.19, zsi=0.29, zb0=0.56, zb1=0.61, band_rows=0, ck=0.6,
    top=[(0, 0.98), (0.12, 1.02), (0.55, 1.05), (1.05, 1.36), (1.30, 1.43), (2.75, 1.44), (3.05, 1.38),
         (3.62, 0.96), (4.20, 0.86), (4.68, 0.74), (4.75, 0.69)],
    belt=[(0, 1.00), (3.50, 0.93), (3.75, 0.90), (4.75, 0.74)],
    drip=0.05, tumble=0.16, hood_tumble=0.03, rround=0.08, crown=0.025, rf=0.42, rr=0.30, tuck=0.05,
    belt_in=0.025, paint="black", lower="plastic",
    glass_l=[(1.42, 2.40), (2.50, 3.40)], glass_r=[(1.42, 2.40), (2.50, 3.40)],
    glass_top=[(0.62, 1.28), (3.06, 3.60)],
    doors=side_doors(2.45, 3.50) + side_doors(1.36, 2.45, prefix="Rear"),
    rear_cap=dict(cols=[-1, 1]), front_cap=dict(cols=[-1, 1]),
    bumper_f=(0.20, 0.46, 0.15, 0.05, "plastic"), bumper_r=(0.22, 0.50, 0.14, 0.05, "plastic"),
    grille=(0.36, 0.48, 0.64), grille_trim="chrome", mirror=(3.45, 0.97, (0.08, 0.15, 0.10)),
    plate_f=(0.054, 0.29), plate_r=(0.054, 0.32),
    lamps=[("Light_Head", "front", 0.40, 0.78, 0.56, 0.66, P.L_WARM),
           ("Light_Tail", "rear", 0.52, 0.86, 0.78, 0.94, P.L_RED)],
)

TAXI = S(
    name="Taxi_Cab", L=4.58, W=1.94, R=0.33, tw=0.205, ty=0.97 - 0.1025 - 0.045, Ra=0.38,
    wheels=[0.82, 3.70], zsk=0.22, zsi=0.34, zb0=0.62, zb1=0.67, band_rows=0, ck=0.6,
    top=[(0, 1.12), (0.06, 1.48), (0.28, 1.74), (0.55, 1.82), (2.95, 1.83), (3.30, 1.66), (3.72, 1.12),
         (4.15, 1.00), (4.52, 0.86), (4.58, 0.80)],
    belt=[(0, 1.12), (3.50, 1.08), (3.75, 1.05), (4.58, 0.86)],
    drip=0.06, tumble=0.10, hood_tumble=0.03, rround=0.10, crown=0.03, rf=0.38, rr=0.25, tuck=0.05,
    belt_in=0.02, paint="black", lower="black", handle_sw="chrome",
    glass_l=[(0.40, 1.20), (1.35, 2.60), (2.75, 3.50)], glass_r=[(0.40, 1.20), (1.35, 2.60), (2.75, 3.50)],
    glass_top=[(0.07, 0.52), (3.32, 3.70)],
    doors=side_doors(2.70, 3.62) + side_doors(1.30, 2.62, prefix="Rear", kind="rear_hinge"),
    rear_cap=dict(cols=[-1, 1]), front_cap=dict(cols=[-1, 1]),
    bumper_f=(0.24, 0.50, 0.16, 0.06, "plastic"), bumper_r=(0.26, 0.52, 0.14, 0.05, "plastic"),
    grille=(0.38, 0.52, 0.80), grille_trim="chrome", mirror=(3.55, 1.20, (0.08, 0.15, 0.11)),
    plate_f=(0.064, 0.30), plate_r=(0.054, 0.34),
    lamps=[("Light_Head", "front", 0.42, 0.82, 0.62, 0.76, P.L_WARM),
           ("Light_Tail", "rear", 0.62, 0.92, 0.80, 1.02, P.L_RED)],
    point_lights=[("Light_TaxiSign", (2.88, 0, pw([(2.75, 1.83), (2.95, 1.83)], 2.88) + 0.15),
                   (0.18, 0.40, 0.025), P.L_AMBER)],
    extra_parts=[taxi_sign],
)

BUS = S(
    name="Bus_SingleDeck", L=11.0, W=2.50, R=0.50, tw=0.30, ty=1.25 - 0.15 - 0.05, Ra=0.56,
    wheels=[3.2, 8.4], zsk=0.32, zsi=0.45, zb0=0.92, zb1=1.06, band_rows=0, band_sw="cream", ck=0.6,
    top=[(0, 2.95), (0.06, 3.05), (10.94, 3.05), (11.0, 2.98)],
    belt=[(0, 1.15), (10.6, 1.15), (11.0, 0.95)],
    drip=0.35, tumble=0.05, hood_tumble=0.03, rround=0.12, crown=0.02, rf=0.25, rr=0.20, tuck=0.03,
    belt_in=0.01, rim="rim_steel", paint="busred", lower="busred", pillar="busred", rail="cream", roof="white",
    glass_l=[(0.6, 1.9), (2.0, 3.3), (3.4, 4.7), (4.8, 6.1), (6.2, 7.5), (7.6, 8.75), (9.0, 10.2), (10.3, 10.85)],
    glass_r=[(0.6, 1.9), (2.0, 3.3), (3.4, 4.7), (4.8, 6.1), (6.2, 7.5), (7.6, 8.75), (8.85, 10.85)],
    glass_top=[],
    doors=[],
    rear_cap=dict(cols=[-1, -0.9, 0.9, 1], glass=([1], "bl", "gt")),
    front_cap=dict(cols=[-1, -0.92, 0.92, 1], glass=([1], "bl", "gt"), dest=([1], "gt", "re"), dest_w=0.92),
    bumper_f=(0.30, 0.55, 0.16, 0.05, "plastic"), bumper_r=(0.30, 0.55, 0.16, 0.05, "plastic"),
    mirror=(10.85, 2.2, (0.10, 0.30, 0.42)),
    plate_f=(0.054, 0.36), plate_r=(0.054, 0.38),
    lamps=[("Light_Head", "front", 0.60, 0.92, 0.48, 0.66, P.L_WARM),
           ("Light_Tail", "rear", 0.86, 1.10, 0.52, 1.02, P.L_RED)],
    extra_parts=[bus_door],
)


# WP5b civilian panel van: the police van body without livery, light bar or blue lamps
VAN_PANEL = copy(
    VAN, name="Van_Panel", text=None, bonnet=None, band_rows=0, lightbar=None, point_lights=None, roofid=None,
    paint="vanwhite", lamps=VAN.lamps[:2],
    rear_cap=dict(cols=[-1, -0.88, 0, 0.88, 1], glass=([1, 2], "bl", "e1")),
    points={"Point_Driver": (4.7, -1.6, 0)},
)


# WP5b SUV / crossover: the estate's loft, taller and shorter, roof rails
SUV = copy(
    ESTATE, name="Car_SUV", L=4.55, W=1.86, R=0.35, tw=0.22, ty=0.93 - 0.11 - 0.035, Ra=0.39,
    wheels=[0.88, 3.55], zsk=0.27, zsi=0.37, zb0=0.64, zb1=0.70,
    top=[(0, 1.55), (0.10, 1.63), (0.30, 1.68), (2.60, 1.69), (2.92, 1.62), (3.45, 1.13), (4.10, 1.01),
         (4.48, 0.92), (4.55, 0.86)],
    belt=[(0, 1.16), (3.25, 1.13), (3.55, 1.09), (4.55, 0.90)],
    glass_l=[(0.22, 1.20), (1.30, 2.22), (2.32, 3.25)], glass_r=[(0.22, 1.20), (1.30, 2.22), (2.32, 3.25)],
    glass_top=[(2.93, 3.44)],
    doors=side_doors(2.27, 3.32) + side_doors(1.24, 2.27, prefix="Rear") + [
        dict(name="Door_Tailgate", kind="tailgate", end="rear", cols=[1], lo="b0", hi="re")],
    bumper_f=(0.26, 0.54, 0.18, 0.05, "plastic"), bumper_r=(0.28, 0.56, 0.16, 0.05, "plastic"),
    grille=(0.42, 0.58, 0.70), mirror=(3.27, 1.15, (0.09, 0.16, 0.11)),
    plate_f=(0.054, 0.36), plate_r=(0.054, 0.36),
    lamps=[("Light_Head", "front", 0.42, 0.80, 0.66, 0.77, P.L_WARM),
           ("Light_Tail", "rear", 0.62, 0.88, 0.92, 1.18, P.L_RED)],
    extra_parts=[roof_rails(0.35, 2.55, 0.74, 0.06)],
    points={"Point_ExitSide": (1.8, 1.45, 0)},
)


def all_specs():
    out = [VAN, POLICE_CAR, RIOT, WATER]
    for nm, paint in (("Red", "red"), ("Blue", "blue"), ("Silver", "silver"),
                      ("Yellow", "yellowp"), ("White", "white"), ("Orange", "orangep")):
        out.append(copy(HATCH, name="Car_Hatchback_" + nm, paint=paint))
    for nm, paint in (("Black", "black"), ("Grey", "grey"), ("Maroon", "maroon"),
                      ("Blue", "darkblue"), ("White", "white")):
        out.append(copy(SALOON, name="Car_Saloon_" + nm, paint=paint))
    for nm, paint in (("Silver", "silver"), ("Green", "green"), ("Red", "red"), ("Teal", "teal")):
        out.append(copy(ESTATE, name="Car_Estate_" + nm, paint=paint))
    for nm, paint in (("White", "vanwhite"), ("Silver", "silver"), ("Blue", "darkblue")):
        out.append(copy(VAN_PANEL, name="Van_Panel_" + nm, paint=paint))
    for nm, paint in (("Silver", "silver"), ("Black", "black"), ("Blue", "darkblue")):
        out.append(copy(SUV, name="Car_SUV_" + nm, paint=paint))
    out.append(TAXI)
    out.append(BUS)
    return out
