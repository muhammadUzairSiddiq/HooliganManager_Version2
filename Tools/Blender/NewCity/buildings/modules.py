"""Building modules of the Harbourne kit. Each builder fills a MeshBuilder for one LOD in
the build frame (facade at y = 0 facing -Y, x from 0 to the module width, y into the
plot). See kitlib.py for the frame and export conventions."""
import math
import random

from mathutils import Vector

from kitlib import (BRICK, BRICK_BROWN, CONCRETE, FLAT, FRONT, Frame, GALV, GLASS, LIGHT, METAL,
                    PAINTED, PAVEMENT, SIGN, SLATE, STONE, WHITE, WOOD, ZUP, cyl, fbox, fquad,
                    offset_poly, prism_along, scale_col, wbox)
from parts import (AWNING_STRIPES_E, BRICK_BROWN_TINTS, BRICK_RED_TINTS, FRAME_DARK, POT_TINTS,  # noqa: F401
                   RENDER_COLS_E, ROOF_TINTS, SHOP_COLS_E, SIGN_COLS, dormer, rooflight, rooftop_kit,
                   sat_dish, tv_aerial)
from parts import (AWNING_STRIPES, BRICK_TINTS, DARK, DOOR_COLS, FRAME_CREAM, FRAME_WHITE,
                   RENDER_COLS, RIDGE_GREY, RIDGE_RED, SHOP_COLS, STONE_PAINT, STONE_T, _shop_bay,
                   _shop_door, bay_window, chimney, corner_chamfer, dentils, downpipe, fband,
                   flat_roof, garden_wall, hanging_sign, hip_roof, lantern, panel_door, pier,
                   quoins, ring_band, roof_height_fn, roof_z, roof_vent, sash_window, shopfront, wall_grid)

STOREY = 3.0
SHOP_H = 3.6
DM = 6.5        # main block depth of terrace houses
DEPTH = 9.0     # module plot depth
PITCH = 35.0
GRASS = "M_Grass"


# ---------------------------------------------------------------- facade helper

class Facade:
    """Collects openings on one wall, cuts them out of a single conforming wall grid and
    places the matching parts."""

    def __init__(self, mb, fr, L, z0, z1, mat, tint, *, stone_tint=STONE_T, frame_tint=FRAME_WHITE,
                 extra_z=()):
        self.mb, self.fr, self.L, self.z0, self.z1 = mb, fr, L, z0, z1
        self.mat, self.tint = mat, tint
        self.stone_tint, self.frame_tint = stone_tint, frame_tint
        self.items = []
        self.extra_z = set(extra_z)

    def win(self, uc, w, zs, ze, **kw):
        self.items.append(("win", (uc - w / 2, zs, uc + w / 2, ze), kw))

    def door(self, u0, u1, ztop, **kw):
        self.items.append(("door", (u0, 0.0, u1, ztop), kw))

    def shop(self, u0, u1, ztop=SHOP_H, **kw):
        self.items.append(("shop", (u0, 0.0, u1, ztop), kw))

    def pubbays(self, u0, u1, bays, ztop, **kw):
        self.items.append(("pub", (u0, 0.0, u1, ztop), dict(kw, bays=bays)))

    def build(self):
        mb = self.mb
        lod = mb.lod
        holes = [h for (k, h, kw) in self.items if lod != 2 or k in ("shop", "pub")]
        wall_grid(mb, self.fr, 0.0, self.L, self.z0, self.z1, holes, self.mat, self.tint,
                  extra_z=self.extra_z)
        for kind, (u0, z0, u1, z1), kw in self.items:
            if kind == "win":
                args = dict(wall_mat=self.mat, wall_tint=self.tint, frame_tint=self.frame_tint,
                            stone_tint=self.stone_tint)
                args.update(kw)
                sash_window(mb, self.fr, u0, u1, z0, z1, **args)
            elif kind == "door":
                args = dict(wall_mat=self.mat, wall_tint=self.tint, frame_tint=self.frame_tint,
                            stone_tint=self.stone_tint)
                args.update(kw)
                panel_door(mb, self.fr, u0, u1, z1, **args)
            elif kind == "shop":
                if lod != 2:
                    # side reveals of the shop opening (wall thickness)
                    P = self.fr.p
                    for (u, n) in ((u0, self.fr.U), (u1, -self.fr.U)):
                        mb.face([P(u, 0, 0), P(u, 0, -0.16), P(u, z1, -0.16), P(u, z1, 0)], self.mat, self.tint, n)
                shopfront(mb, self.fr, u0, u1, z_top=z1, **kw)
            elif kind == "pub":
                pub_front(mb, self.fr, u0, u1, z_top=z1, **kw)


def pub_front(mb, fr, u0, u1, *, bays, z_top, paint, frame_tint=None, sign_tint=(0.06, 0.06, 0.06),
              stone_tint=STONE_T, fascia=True):
    """Victorian pub frontage: painted pilasters between bays, tall windows with transom
    lights, panelled stall risers, deep fascia and cornice. bays: list of 'w' (window) or
    'd' (door) with equal widths."""
    lod = mb.lod
    frame_tint = frame_tint or paint
    n = len(bays)
    pw = 0.32
    fz0, fz1 = z_top - 0.78, z_top - 0.2
    if lod == 2:
        fquad(mb, fr, u0, u1, 0.0, fz0, 0.0, WOOD, paint)
        for k, b in enumerate(bays):
            a = u0 + pw + k * (u1 - u0 - pw) / n
            bb = u0 + (k + 1) * (u1 - u0 - pw) / n
            fquad(mb, fr, a, bb, 0.6 if b == "w" else 0.02, fz0 - 0.4, 0.012, GLASS if b == "w" else WOOD,
                  WHITE if b == "w" else paint, uv="u")
        fquad(mb, fr, u0, u1, fz0, z_top, 0.15, SIGN, sign_tint, uv="u")
        return
    seg = (u1 - u0 - pw) / n
    gd = -0.14
    head = fz0 - 0.04
    P = fr.p
    for k in range(n + 1):
        pa = u0 + k * seg
        side = ()
        if k == 0:
            side = ("left",)
        elif k == n:
            side = ("right",)
        fbox(mb, fr, pa, pa + pw, 0.0, fz0, gd - 0.02, 0.09, WOOD, paint, skip=("back", "bottom") + side)
        fbox(mb, fr, pa - 0.015, pa + pw + 0.015, 0.0, 0.45, 0.09, 0.13, WOOD, paint, skip=("back", "bottom"))
        if lod == 0:
            fbox(mb, fr, pa - 0.02, pa + pw + 0.02, fz0 - 0.26, fz0 - 0.1, 0.09, 0.14, WOOD, paint, skip=("back",))
            fbox(mb, fr, pa + 0.04, pa + pw - 0.04, 0.6, fz0 - 0.5, 0.09, 0.105, WOOD, scale_col(paint, 0.85),
                 skip=("back",))
        fbox(mb, fr, pa + 0.03, pa + pw - 0.03, fz0 - 0.1, z_top - 0.08, 0.09, 0.32, WOOD, paint,
             skip=("back",) if lod == 0 else ("back", "bottom"))
    if fascia:
        fquad(mb, fr, u0 + pw, u1 - pw, fz0, fz1, 0.17, SIGN, sign_tint, uv="u")
        fbox(mb, fr, u0 + pw, u1 - pw, fz0, fz1, 0.0, 0.17, WOOD, paint, skip=("back", "front", "top", "left", "right"))
    fbox(mb, fr, u0 - 0.03, u1 + 0.03, fz1, z_top, 0.0, 0.3, WOOD, paint, skip=("back",))
    mb.face([P(u0 + pw, fz0, gd), P(u1 - pw, fz0, gd), P(u1 - pw, fz0, 0.0), P(u0 + pw, fz0, 0.0)], WOOD,
            frame_tint, -ZUP)
    tz0, tz1 = head - 0.62, head - 0.52
    for k, b in enumerate(bays):
        a = u0 + pw + k * seg
        bb = a + seg - pw
        fbox(mb, fr, a, bb, head, fz0, gd - 0.03, gd + 0.05, WOOD, frame_tint, skip=("back", "left", "right", "top"))
        if b == "w":
            _shop_bay(mb, fr, a, bb, 0.62, tz0, tz1, head, gd, "classic", paint, frame_tint, "panel", stone_tint)
        else:
            dc = (a + bb) * 0.5
            da, db = dc - 0.6, dc + 0.6
            if da - a > 0.05:
                fquad(mb, fr, a, da, 0.0, head, gd, WOOD, paint)
                fquad(mb, fr, db, bb, 0.0, head, gd, WOOD, paint)
            _shop_door(mb, fr, da, db, 0.55, "shop", tz0, tz1, head, gd, paint, frame_tint, "classic")


# ---------------------------------------------------------------- terrace houses

def _style(variant, r, painted):
    if variant == "plain":
        return dict(lintel="soldier", surround=None, bars="2over2", band_mat=BRICK_BROWN,
                    dentil_mat=BRICK_BROWN)
    if variant == "bay":
        return dict(lintel="keystone", surround="hood", bars="2over2", band_mat=STONE, dentil_mat=STONE)
    if variant == "render":
        return dict(lintel="stone", surround=None, bars="1over1", band_mat=PAINTED, dentil_mat=PAINTED)
    if variant == "parapet":
        return dict(lintel="keystone", surround=None, bars="2over2", band_mat=STONE, dentil_mat=STONE)
    return dict(lintel="stone", surround=None, bars="2over2", band_mat=STONE, dentil_mat=STONE)


def terrace(mb, *, W=5, storeys=2, variant="plain", side=None, base_z=0.0, upper=False, seed=1):
    """Victorian terrace module (one house). side: None (mid terrace), 'end' (exposed gable on
    the right) or 'corner' (side street facade + hipped end on the right). upper=True builds
    only the floors over a shop (base_z = 3.6) for the Shop_* ground-floor modules."""
    r = random.Random(seed)
    lod = mb.lod
    painted = variant == "render"
    parapet = variant == "parapet"
    st = _style(variant, r, painted)
    hq = getattr(mb, "hq", False)
    if hq:
        # WP4e: two brick families with warm/deep tints, slate tint families, more render
        # colours, and per-seed trims (window surrounds, sill courses, painted ground floor)
        brick_mat = BRICK if r.random() < 0.55 else BRICK_BROWN
        brick_tint = r.choice(BRICK_RED_TINTS if brick_mat == BRICK else BRICK_BROWN_TINTS)
        wall_mat = PAINTED if painted else brick_mat
        wall_tint = r.choice(RENDER_COLS_E) if painted else brick_tint
        fr_roll = r.random()
        frame_tint = FRAME_WHITE if fr_roll < 0.8 else (FRAME_CREAM if fr_roll < 0.92 else FRAME_DARK)
        door_tint = r.choice(DOOR_COLS)
        stone_tint = STONE_PAINT if painted else STONE_T
        slate_tint = r.choice(ROOF_TINTS)
        ridge_tint = RIDGE_RED if r.random() < 0.5 else RIDGE_GREY
        p_arch = {"plain": 0.4, "render": 0.5, "parapet": 0.65}.get(variant, 0.0)
        surr = "architrave" if r.random() < p_arch else None
        surr_tint = STONE_PAINT if (painted or r.random() < 0.7) else STONE_T
        sill_course = (not painted) and r.random() < 0.35
        rustic = variant == "plain" and not upper and r.random() < 0.3
        rustic_tint = r.choice(RENDER_COLS_E[:1] + RENDER_COLS_E[4:5] + RENDER_COLS_E[6:])
        want_dormer = r.random() < 0.45
        want_rooflight = r.random() < 0.5
        want_dish = r.random() < 0.35
        want_aerial = r.random() < 0.5
        want_quoins = (not painted) and r.random() < 0.5
        pot_tint = r.choice(POT_TINTS)
        chim_h = r.uniform(0.65, 1.2)
        if st["band_mat"] == BRICK_BROWN and brick_mat == BRICK_BROWN:
            st = dict(st, band_mat=BRICK, dentil_mat=BRICK)
    else:
        brick_mat = BRICK
        brick_tint = r.choice(BRICK_TINTS)
        wall_mat = PAINTED if painted else BRICK
        wall_tint = r.choice(RENDER_COLS) if painted else brick_tint
        frame_tint = FRAME_WHITE if r.random() < 0.75 else FRAME_CREAM
        door_tint = r.choice(DOOR_COLS)
        stone_tint = STONE_PAINT if painted else STONE_T
        slate_tint = (r.uniform(0.9, 1.05),) * 3
        ridge_tint = RIDGE_RED if r.random() < 0.5 else RIDGE_GREY
        surr, surr_tint, sill_course, rustic = None, None, False, False
        want_dormer = want_rooflight = want_dish = want_aerial = want_quoins = False
        pot_tint, chim_h = None, 0.9
    band_tint = scale_col(wall_tint, 0.86) if st["band_mat"] == PAINTED else (
        stone_tint if st["band_mat"] == STONE else WHITE)
    z_e = base_z + storeys * STOREY + 0.15
    floors = [base_z + k * STOREY for k in range(storeys)]
    has_ground = not upper

    # ---- front facade
    du0 = 0.4 + 0.1 * (W - 4)
    du1 = du0 + 0.95
    dc = (du0 + du1) * 0.5
    mc = (du1 + W) * 0.5
    gw = {4: 1.2, 5: 1.5, 6: 2.3}[W]
    gl = 2 if W >= 6 else 1
    uw = {4: 1.1, 5: 1.2, 6: 2.0}[W]
    ul = 2 if W >= 6 else 1
    odw = {4: 0.75, 5: 0.85, 6: 0.9}[W]
    top_z = z_e + (0.8 if parapet else 0.0)
    if rustic:
        # painted stucco ground floor under brick upper floors (seam hidden by the 3.04 band)
        fac0 = Facade(mb, FRONT, W, base_z, 3.1, STONE, rustic_tint, stone_tint=STONE_PAINT,
                      frame_tint=frame_tint, extra_z=(0.45,))
        fac = Facade(mb, FRONT, W, 3.1, top_z, wall_mat, wall_tint, stone_tint=stone_tint, frame_tint=frame_tint)
    else:
        fac = Facade(mb, FRONT, W, base_z, top_z, wall_mat, wall_tint, stone_tint=stone_tint,
                     frame_tint=frame_tint, extra_z=(0.45,) if has_ground else ())
        fac0 = fac
    wkw = dict(surround=surr, surround_tint=surr_tint) if surr else {}
    bay = None
    sills = []
    for k, zb in enumerate(floors):
        level = k + (1 if upper else 0)
        if level == 0:
            fac0.door(du0, du1, 2.75, door_tint=door_tint, surround=st["surround"],
                      lintel=st["lintel"], glazed=(variant == "render" or rustic))
            if variant == "bay":
                bay = (mc, {4: 1.0, 5: 1.35, 6: 1.8}[W], {4: 0.5, 5: 0.6, 6: 0.65}[W])
            else:
                fac0.win(mc, gw, 0.9, 2.7, lights=gl, bars=st["bars"], lintel=st["lintel"],
                         **({} if rustic else wkw))
            continue
        head = zb + (2.5 if level == 1 else 2.3)
        sill = zb + 0.85
        sills.append(sill)
        if upper:
            n = {4: 1, 5: 2, 6: 3}[W]
            w = {4: 1.2, 5: 1.1, 6: 0.95}[W]
            for j in range(n):
                fac.win(W * (j + 0.5) / n, w, sill, head, bars=st["bars"], lintel=st["lintel"], **wkw)
        else:
            fac.win(dc, odw, sill, head, bars=st["bars"], lintel=st["lintel"], **wkw)
            fac.win(mc, uw, sill, head, lights=ul, bars=st["bars"], lintel=st["lintel"], **wkw)
    fac.build()
    if fac0 is not fac:
        fac0.build()
    if sill_course:
        for sz in sills:
            fband(mb, FRONT, 0.0, W, sz - 0.13, sz - 0.02, 0.035, STONE, stone_tint)
    if bay:
        uc, wf, proj = bay
        bay_window(mb, FRONT, uc, wf, proj, 2.55, wall_mat=wall_mat, wall_tint=wall_tint,
                   frame_tint=frame_tint, stone_tint=stone_tint, roof_tint=slate_tint,
                   lights_front=2 if wf > 1.3 else 1)
    # plinth, bands, eaves course
    if has_ground:
        segs = [(0.0, du0 - 0.02), (du1 + 0.02, W)]
        if bay:
            uc, wf, proj = bay
            a, b = uc - wf / 2 - proj, uc + wf / 2 + proj
            segs = [(0.0, du0 - 0.02), (du1 + 0.02, a), (b, W)]
        pl_mat = PAINTED if painted else (STONE if rustic else BRICK_BROWN)
        pl_tint = scale_col(rustic_tint if rustic else wall_tint, 0.7) if (painted or rustic) else (0.75, 0.75, 0.8)
        for (a, b) in segs:
            if b - a > 0.05:
                fband(mb, FRONT, a, b, 0.0, 0.45, 0.03, pl_mat, pl_tint, ends=(a > 0.01 or b < W - 0.01))
        fband(mb, FRONT, 0.0, W, 3.04, 3.2, 0.03, st["band_mat"], band_tint)
    elif upper:
        fband(mb, FRONT, 0.0, W, base_z + 0.0, base_z + 0.16, 0.04, st["band_mat"], band_tint)
    if storeys >= 3 or (upper and storeys >= 2):
        zz = floors[-1]
        fband(mb, FRONT, 0.0, W, zz + 0.04, zz + 0.16, 0.025, st["band_mat"], band_tint)
    if parapet:
        fband(mb, FRONT, 0.0, W, z_e - 0.34, z_e, 0.24, STONE, stone_tint)
        dentils(mb, FRONT, 0.1, W - 0.1, z_e - 0.34, STONE, stone_tint, h=0.1, proud=0.12)
        fbox(mb, FRONT, -0.0, W, top_z, top_z + 0.1, -0.35, 0.05, STONE, stone_tint, skip=("left", "right"))
        mb.face([FRONT.p(0, z_e, -0.3), FRONT.p(W, z_e, -0.3), FRONT.p(W, top_z, -0.3), FRONT.p(0, top_z, -0.3)],
                wall_mat, wall_tint, Vector((0, 1, 0)))
    else:
        fband(mb, FRONT, 0.0, W, z_e - 0.2, z_e, 0.04, st["band_mat"], band_tint)
        dentils(mb, FRONT, 0.05, W - 0.05, z_e - 0.2, st["dentil_mat"], band_tint)

    # ---- roof (main block)
    poly = [(0.0, 0.3 if parapet else 0.0), (W, 0.3 if parapet else 0.0), (W, DM), (0.0, DM)]
    exposed_right = side in ("end", "corner")
    sloped = [True, side == "corner", True, False]
    offs = [0.0 if parapet else 0.32, 0.32 if side == "corner" else (0.18 if side == "end" else 0.0), 0.32, 0.0]
    z_roof = roof_z(z_e, 0.32, 0.18, PITCH)
    hip_roof(mb, poly, z_roof, PITCH, wall_top=z_e, offsets=offs, sloped=sloped, tint=slate_tint, gable_mat=brick_mat,
             gable_tint=brick_tint, fascia_tint=frame_tint, ridge_tint=ridge_tint,
             verge_mat=WOOD if side == "end" else None, verge_tint=frame_tint)
    rh = roof_height_fn(poly, z_roof, PITCH, sloped)
    ridge_y = (poly[0][1] + DM) * 0.5
    ridge_z = z_roof + math.tan(math.radians(PITCH)) * (DM - poly[0][1]) * 0.5
    # party walls below the gables (closure; hidden in a row)
    if parapet:
        fquad(mb, Frame((0, 0.3), (0, -1)), 0, 0.3, z_e, top_z, 0.0, wall_mat, wall_tint)
        fquad(mb, Frame((W, 0.0), (0, 1)), 0, 0.3, z_e, top_z, 0.0, wall_mat, wall_tint)
    for (x, U) in ((0.0, (0, -1)), (W, (0, 1))):
        if x == W and exposed_right:
            continue
        o = (x, DM) if x == 0.0 else (x, 0.0)
        fquad(mb, Frame(o, U), 0.0, DM, base_z, z_e, 0.0, brick_mat, brick_tint)
    # chimneys: left party wall (shared stack), plus gable stack on an end house
    pots = 2 if W == 4 else 3
    ckw = dict(brick_mat=brick_mat, brick_tint=brick_tint)
    if pot_tint:
        ckw["pot_tint"] = pot_tint
    chim_top = ridge_z + chim_h
    chimney(mb, -0.02, 0.78, ridge_y - 0.34, ridge_y + 0.34, rh(0.78, ridge_y - 0.34) - 0.1, chim_top,
            pots=pots, **ckw)
    if side == "end":
        chimney(mb, W - 0.72, W + 0.04, ridge_y - 0.32, ridge_y + 0.32, z_e + 1.0, chim_top,
                pots=2, **ckw)
    tpitch = math.tan(math.radians(PITCH))
    if want_dormer and not parapet and side in (None, "end") and W >= 5:
        dw = 1.3 if W == 5 else 1.55
        dormer(mb, mc - dw / 2, mc + dw / 2, 0.75, rh, tpitch, frame_tint=frame_tint, cheek_tint=slate_tint,
               bars="1over1" if painted else "2over2", stone_tint=stone_tint)
    if want_rooflight:
        ow_ = min(2.8, W * 0.55)
        rx = ow_ + max(0.25, (W - ow_ - 0.7) * 0.5)
        rooflight(mb, rx, rx + 0.7, DM - 2.3, DM - 1.3, rh)
    if want_aerial:
        tv_aerial(mb, 0.6, ridge_y + 0.24, chim_top, h=1.1 + (seed % 3) * 0.2, boom=0.9, ang=math.radians(20 + seed % 50))
    if want_dish:
        sat_dish(mb, (0.8, ridge_y - 0.1, chim_top - 0.4), (1.0, -0.7, 0.15))
    if want_quoins and exposed_right:
        quoins(mb, FRONT, W, Frame((W, 0.0), (0, 1)), base_z + (0.45 if has_ground else 0.16), z_e - 0.2,
               tint=STONE_PAINT if r.random() < 0.5 else STONE_T)
    # front downpipe at the right party wall
    downpipe(mb, FRONT, W - 0.14, z_e + 0.13, gutter_out=0.4)

    # ---- exposed right side
    if exposed_right:
        sfr = Frame((W, 0.0), (0, 1))
        sf = Facade(mb, sfr, DM, base_z, z_e, brick_mat, brick_tint, stone_tint=stone_tint,
                    frame_tint=frame_tint, extra_z=(0.45,) if has_ground else ())
        for k, zb in enumerate(floors):
            level = k + (1 if upper else 0)
            head = zb + (2.7 if level == 0 else (2.5 if level == 1 else 2.3))
            sill = zb + (0.9 if level == 0 else 0.85)
            if side == "corner":
                for uc in (1.7, 4.6):
                    sf.win(uc, 1.0, sill, head, bars=st["bars"], lintel=st["lintel"] if st["lintel"] != "soldier" else "soldier")
            elif level >= 1:
                sf.win(DM - 1.5, 0.75, sill, head, bars="1over1", lintel=st["lintel"])
        sf.build()
        if has_ground:
            fband(mb, sfr, 0.0, DM, 0.0, 0.45, 0.03, BRICK_BROWN, (0.75, 0.75, 0.8), ends=True)
            fband(mb, sfr, 0.0, DM, 3.04, 3.2, 0.03, BRICK_BROWN if painted else st["band_mat"],
                  WHITE if painted else band_tint)
        fband(mb, sfr, 0.0, DM, z_e - 0.2, z_e, 0.04, BRICK_BROWN if painted else st["band_mat"],
              WHITE if painted else band_tint)
        if side == "corner":
            dentils(mb, sfr, 0.05, DM - 0.05, z_e - 0.2, BRICK_BROWN if painted else st["dentil_mat"],
                    WHITE if painted else band_tint)
            if has_ground and lod != 2:
                garden_wall(mb, (W, DM), (W, DEPTH), h=1.9, railing=False, brick_tint=brick_tint, end_b=False)
                garden_wall(mb, (W, DEPTH), (min(2.8, W * 0.55), DEPTH), h=1.9, railing=False,
                            brick_tint=brick_tint, end_a=False, end_b=False)
        downpipe(mb, sfr, DM - 0.15, z_e + 0.13, gutter_out=0.4)

    # ---- back wall and outrigger
    ow = min(2.8, W * 0.55)
    n_out = 1 if upper else min(2, storeys)
    z_out = base_z + n_out * STOREY
    bfr = Frame((W, DM), (-1, 0))
    bf = Facade(mb, bfr, W - ow, base_z, z_e, brick_mat, brick_tint, frame_tint=frame_tint)
    for k, zb in enumerate(floors):
        level = k + (1 if upper else 0)
        bf.win((W - ow) * 0.5, 0.85, zb + 0.95, zb + 2.3, simple=True, lintel="soldier", bars="1over1")
    bf.build()
    if z_e - z_out > 0.05:
        fquad(mb, bfr, W - ow, W, z_out, z_e, 0.0, brick_mat, brick_tint)
    # outrigger walls
    rfr = Frame((ow, DM), (0, 1))
    rf = Facade(mb, rfr, DEPTH - DM, base_z, z_out, brick_mat, brick_tint, frame_tint=frame_tint)
    for k in range(n_out):
        zb = base_z + k * STOREY
        level = k + (1 if upper else 0)
        if level == 0:
            rf.door(0.75, 1.6, 2.3, door_tint=door_tint, fan_h=0.0001, step_h=0.0, recess=0.12, lintel="soldier")
        else:
            rf.win(1.25, 0.8, zb + 0.95, zb + 2.25, simple=True, lintel="soldier", bars="1over1")
    rf.build()
    kfr = Frame((ow, DEPTH), (-1, 0))
    kf = Facade(mb, kfr, ow, base_z, z_out, brick_mat, brick_tint, frame_tint=frame_tint)
    for k in range(n_out):
        zb = base_z + k * STOREY
        kf.win(ow * 0.5, 0.8, zb + 1.0, zb + 2.25, simple=True, lintel="soldier", bars="1over1")
    kf.build()
    # party-wall side of the outrigger: no overhang into the neighbour's plot, wall runs up to
    # the fascia so the eave sits flush on the plot line
    z_oroof = roof_z(z_out, 0.2, 0.18, PITCH)
    fquad(mb, Frame((0.0, DEPTH), (0, -1)), 0.0, DEPTH - DM, base_z, z_oroof - 0.18, 0.0, brick_mat, brick_tint)
    opoly = [(0.0, DM), (ow, DM), (ow, DEPTH), (0.0, DEPTH)]
    hip_roof(mb, opoly, z_oroof, PITCH, wall_top=z_out, offsets=[0.0, 0.2, 0.12, 0.0], sloped=[False, True, False, True],
             tint=slate_tint, gable_mat=brick_mat, gable_tint=brick_tint, gable_edges_draw=[False, False, True, False],
             fascia_tint=frame_tint, ridge_tint=ridge_tint, verge_mat=WOOD, verge_tint=frame_tint,
             gutter=[False, True, False, False])
    o_ridge = z_oroof + math.tan(math.radians(PITCH)) * ow * 0.5
    if lod != 2:
        chimney(mb, ow * 0.5 - 0.3, ow * 0.5 + 0.3, DEPTH - 0.75, DEPTH - 0.2, o_ridge - 0.3, o_ridge + 0.75,
                brick_mat=brick_mat, brick_tint=brick_tint, pots=1, **({"pot_tint": pot_tint} if pot_tint else {}))
        downpipe(mb, rfr, DEPTH - DM - 0.12, z_out + 0.13, gutter_out=0.33)


# ---------------------------------------------------------------- shop ground floor

def shop_unit(mb, *, W=5, style="classic", seed=1, awning=None):
    """Ground-floor shop (3.6 m storey, full 9 m depth, flat roof) that sits under an
    Upper_* terrace module placed at the same pivot."""
    r = random.Random(seed)
    lod = mb.lod
    hq = getattr(mb, "hq", False)
    paint = r.choice(SHOP_COLS_E if hq else SHOP_COLS)
    stripes = r.choice(AWNING_STRIPES_E if hq else AWNING_STRIPES)
    brick_tint = r.choice(BRICK_TINTS)
    sign_tint = r.choice(SIGN_COLS) if hq else (0.08, 0.08, 0.08)
    if awning is None:
        awning = {"classic": "extended", "twin_door": "retracted", "takeaway": "canopy", "pentice": "pentice"}[style]
    riser = "tile" if style in ("twin_door",) else "panel"
    shopfront(mb, FRONT, 0.0, W, style=style, paint=paint, stripes=stripes, awning=awning, riser=riser,
              z_top=SHOP_H, sign_tint=sign_tint)
    for (o, U) in (((0.0, DEPTH), (0, -1)), ((W, 0.0), (0, 1))):
        fquad(mb, Frame(o, U), 0.0, DEPTH, 0.0, SHOP_H, 0.0, BRICK, brick_tint)
    bfr = Frame((W, DEPTH), (-1, 0))
    bf = Facade(mb, bfr, W, 0.0, SHOP_H, BRICK, brick_tint)
    bf.door(0.6, 1.5, 2.3, door_tint=DARK, fan_h=0.0001, step_h=0.0, recess=0.12, lintel="soldier")
    bf.win(W - 1.4, 1.0, 1.4, 2.4, simple=True, lintel="soldier", bars="fixed")
    bf.build()
    flat_roof(mb, [(0, 0), (W, 0), (W, DEPTH), (0, DEPTH)], SHOP_H)
    if lod != 2:
        fbox(mb, bfr, 0.0, W, SHOP_H, SHOP_H + 0.25, -0.25, 0.03, STONE, STONE_T, skip=("left", "right"))
    if hq:
        # WP4e: plant on the exposed back roof (beside the upper floors' outrigger), a blade
        # sign on some shops, and the takeaway's kitchen extract duct up the back wall
        ow = min(2.8, W * 0.55)
        rooftop_kit(mb, ow + 0.2, W - (0.8 if style == "takeaway" else 0.2), DM + 0.2, DEPTH - 0.35, SHOP_H, seed, units=1,
                    vents=0 if style == "takeaway" else 1, hatch=False, light=STONE, dark=WOOD)
        if r.random() < 0.5 or style == "takeaway":
            hanging_sign(mb, FRONT, W - 0.3, SHOP_H + 1.05, out=0.7, w=0.55, h=0.55, sign_tint=r.choice(SIGN_COLS),
                         frame_tint=(0.08, 0.08, 0.08), bracket_mat=WOOD)
        if style == "takeaway" and lod != 2:
            x = W - 0.45
            wbox(mb, x - 0.16, x + 0.16, DM + 0.02, DEPTH - 0.4, SHOP_H + 0.12, SHOP_H + 0.44, STONE, (0.8, 0.81, 0.82))
            wbox(mb, x - 0.16, x + 0.16, DM + 0.02, DM + 0.34, SHOP_H + 0.44, SHOP_H + 2.4, STONE, (0.8, 0.81, 0.82),
                 skip=("-z", "-y"))
            wbox(mb, x - 0.24, x + 0.24, DM - 0.02, DM + 0.42, SHOP_H + 2.4, SHOP_H + 2.52, STONE, (0.66, 0.66, 0.68),
                 skip=("-y",))


# ---------------------------------------------------------------- landmark helpers

def _poly_frames(poly):
    out = []
    n = len(poly)
    for i in range(n):
        fr, L = Frame.edge(poly[i], poly[(i + 1) % n])
        out.append((fr, L))
    return out


def _chamfer_poly(W, D, c):
    return [(0.0, 0.0), (W - c, 0.0), (W, c), (W, D), (0.0, D)]


def pediment(mb, fr, u0, u1, z0, h, mat, tint, stone_tint, t=0.3):
    """Triangular gable panel standing on a parapet, with a stone coping on the rakes."""
    if mb.lod == 2:
        mb.face([fr.p(u0, z0), fr.p(u1, z0), fr.p((u0 + u1) / 2, z0 + h)], mat, tint, fr.N)
        return
    P = fr.p
    um = (u0 + u1) * 0.5
    mb.face([P(u0, z0, 0), P(u1, z0, 0), P(um, z0 + h, 0)], mat, tint, fr.N)
    mb.face([P(u0, z0, -t), P(u1, z0, -t), P(um, z0 + h, -t)], mat, tint, -fr.N)
    for (a, b) in ((u0 - 0.06, um), (u1 + 0.06, um)):
        za = z0 - 0.02
        zb = z0 + h + 0.08
        side = ZUP + (fr.U * (-1 if a < um else 1)) * 0.5
        mb.face([P(a, za, 0.06), P(b, zb, 0.06), P(b, zb, -t - 0.06), P(a, za, -t - 0.06)], STONE, stone_tint, side)
        mb.face([P(a, za - 0.12, 0.06), P(b, zb - 0.12, 0.06), P(b, zb, 0.06), P(a, za, 0.06)], STONE, stone_tint, fr.N)
    # plaque
    fbox(mb, fr, um - 0.35, um + 0.35, z0 + 0.12, z0 + 0.5, 0.0, 0.03, STONE, stone_tint, skip=("back",))


def parapet_ring(mb, poly, mask, z0, h, wall_mat, wall_tint, stone_tint, cornice=0.28, t=0.25):
    """Cornice + parapet + coping around the masked edges of a footprint."""
    if mb.lod == 2:
        for i, (fr, L) in enumerate(_poly_frames(poly)):
            if mask[i]:
                fquad(mb, fr, 0.0, L, z0, z0 + h, 0.0, wall_mat, wall_tint)
        return
    ring_band(mb, poly, z0 - 0.36, z0, cornice, mask, STONE, stone_tint)
    ring_band(mb, poly, z0, z0 + h, 0.0, mask, wall_mat, wall_tint, top=False, bottom=False, inner=t, back=True)
    ring_band(mb, poly, z0 + h, z0 + h + 0.1, 0.05, mask, STONE, stone_tint, inner=t + 0.05, back=True)


# ---------------------------------------------------------------- corner flats over shops

def corner_flats(mb, *, storeys=4, seed=7):
    """3-4 storey corner building at a junction: shops on the ground floor wrapping a
    chamfered corner, flats above, cornice + parapet with a corner pediment, slate roof
    behind. Footprint 10 x 10 m, party wall on the left, corner on the front-right."""
    r = random.Random(seed)
    lod = mb.lod
    W, D, c = 10.0, 10.0, 2.4
    poly = _chamfer_poly(W, D, c)
    frames = _poly_frames(poly)
    brick_tint = r.choice(BRICK_TINTS)
    stone_tint = STONE_T
    frame_tint = FRAME_WHITE
    shop_a = r.choice(SHOP_COLS[:4])
    shop_b = SHOP_COLS[(SHOP_COLS.index(shop_a) + 2) % 6]
    n_up = storeys - 1
    z_e = SHOP_H + n_up * STOREY + 0.3
    floors = [SHOP_H + k * STOREY for k in range(n_up)]
    exposed = [True, True, True, True, False]
    extra = (SHOP_H,)
    facs = [Facade(mb, fr, L, 0.0, z_e, BRICK, brick_tint, stone_tint=stone_tint, frame_tint=frame_tint,
                   extra_z=extra) for (fr, L) in frames]
    f_front, f_ch, f_side, f_back, f_left = facs
    Lf, Lc, Ls, Lb, _ = [L for (_, L) in frames]
    # ground floor
    f_front.shop(0.25, 4.45, style="classic", paint=shop_a, stripes=AWNING_STRIPES[0], awning="extended")
    f_front.door(4.85, 5.8, 2.75, door_tint=r.choice(DOOR_COLS), surround=None, lintel="keystone")
    f_front.shop(6.2, Lf - 0.05, style="classic", paint=shop_b, stripes=AWNING_STRIPES[2], awning="retracted",
                 no_door=True)
    f_ch.shop(0.05, Lc - 0.05, style="classic", paint=shop_b, awning="none")
    f_side.shop(0.05, 4.2, style="classic", paint=shop_b, stripes=AWNING_STRIPES[2], awning="retracted",
                no_door=True)
    f_side.door(5.3, 6.2, 2.4, door_tint=DARK, surround=None, lintel="soldier", fan_h=0.0001, step_h=0.0,
                recess=0.12)
    f_back.door(1.0, 1.9, 2.3, door_tint=DARK, fan_h=0.0001, step_h=0.0, recess=0.12, lintel="soldier")
    f_back.win(7.5, 1.0, 1.4, 2.5, simple=True, lintel="soldier", bars="fixed")
    # upper floors
    for k, zb in enumerate(floors):
        top = k == n_up - 1
        head = zb + (2.45 if not top else 2.3)
        sill = zb + 0.8
        lt = "keystone"
        for uc in (1.3, 3.75, 6.2):
            f_front.win(uc, 1.15, sill, head, bars="2over2", lintel=lt)
        f_ch.win(Lc / 2, 1.2, sill, head, bars="2over2", lintel=lt)
        for uc in (1.4, 3.85, 6.3):
            f_side.win(uc, 1.15, sill, head, bars="2over2", lintel=lt)
        for uc in (3.0, 7.0):
            f_back.win(uc, 1.0, zb + 0.9, zb + 2.3, simple=True, lintel="soldier", bars="1over1")
    for f in (f_front, f_ch, f_side, f_back):
        f.build()
    left_fr, Ll = frames[4]
    fquad(mb, left_fr, 0.0, Ll, 0.0, z_e, 0.0, BRICK, brick_tint)
    # bands, quoins, cornice, parapet
    mask = [True, True, True, False, False]
    ring_band(mb, poly, SHOP_H, SHOP_H + 0.18, 0.05, mask, STONE, stone_tint)
    for zb in floors[1:]:
        ring_band(mb, poly, zb + 0.66, zb + 0.78, 0.035, mask, STONE, stone_tint)
    quoins(mb, f_front.fr, Lf, f_ch.fr, SHOP_H + 0.18, z_e - 0.36)
    quoins(mb, f_ch.fr, Lc, f_side.fr, SHOP_H + 0.18, z_e - 0.36)
    ph = 0.8
    parapet_ring(mb, poly, mask, z_e, ph, BRICK, brick_tint, stone_tint)
    ring_band(mb, poly, z_e - 0.25, z_e, 0.08, [False, False, False, True, False], BRICK, brick_tint)
    pediment(mb, f_ch.fr, 0.15, Lc - 0.15, z_e + ph + 0.1, 1.1, BRICK, brick_tint, stone_tint)
    # roof behind the parapet
    inset = offset_poly(poly, [-0.4, -0.4, -0.4, -0.3, 0.0])
    ipoly = [(p.x, p.y) for p in inset]
    zr = z_e + 0.15
    hip_roof(mb, ipoly, zr, 30.0, offsets=[0.0] * 5, sloped=[True, True, True, True, False],
             gable_mat=BRICK, gable_tint=brick_tint, gutter=False, soffit=False, fascia_h=0.1,
             fascia_tint=DARK, ridge_tint=RIDGE_GREY)
    rh = roof_height_fn(ipoly, zr, 30.0, [True, True, True, True, False])
    top = max(rh(3.0, 5.0), rh(5.0, 5.0)) + 0.9
    for (y0, y1) in ((1.6, 2.4), (6.8, 7.6)):
        chimney(mb, -0.02, 0.85, y0, y1, rh(0.85, y0) - 0.2, top, brick_tint=brick_tint, pots=3)
    chimney(mb, 6.2, 7.0, D - 0.75, D - 0.05, rh(6.6, D - 0.75) - 0.2, top - 0.3, brick_tint=brick_tint, pots=2)
    downpipe(mb, f_back.fr, 0.3, z_e, gutter_out=0.1)
    if lod != 2:
        for (fr, uu) in ((f_front.fr, 5.33), (f_side.fr, 5.75)):
            lantern(mb, fr, uu, 2.55, out=0.25)


# ---------------------------------------------------------------- The Crown (corner pub)

def crown_pub(mb, seed=11):
    """The Crown: corner pub on the main junction with a walled beer garden on its left.
    Plot 20 x 11 m: garden x 0-8, pub x 8-20 with a chamfered corner at the front-right."""
    r = random.Random(seed)
    lod = mb.lod
    brick_tint = (1.0, 0.93, 0.9)
    paint = (0.06, 0.2, 0.14)          # deep pub green
    gold = (0.75, 0.6, 0.25)
    stone_tint = STONE_T
    frame_tint = FRAME_CREAM
    x0, W, D, c = 8.0, 12.0, 11.0, 3.0
    poly = [(x0, 0.0), (x0 + W - c, 0.0), (x0 + W, c), (x0 + W, D), (x0, D)]
    frames = _poly_frames(poly)
    zg = 3.9
    z_e = zg + 3.3
    facs = [Facade(mb, fr, L, 0.0, z_e, BRICK, brick_tint, stone_tint=stone_tint, frame_tint=frame_tint,
                   extra_z=(zg,)) for (fr, L) in frames]
    f_front, f_ch, f_side, f_back, f_left = facs
    Lf, Lc, Ls, Lb, Ll = [L for (_, L) in frames]
    f_front.pubbays(0.0, Lf, ["w", "w", "d", "w"], zg, paint=paint, frame_tint=frame_tint)
    f_ch.pubbays(0.0, Lc, ["d"], zg, paint=paint, frame_tint=frame_tint)
    f_side.pubbays(0.0, Ls, ["w", "d", "w"], zg, paint=paint, frame_tint=frame_tint)
    f_left.pubbays(Ll - 7.6, Ll, ["w", "d", "w"], zg, paint=paint, frame_tint=frame_tint, fascia=False)
    f_left.win(1.6, 1.0, 1.0, 2.6, simple=False, lintel="keystone", bars="2over2")
    f_back.door(1.2, 2.2, 2.5, door_tint=paint, fan_h=0.0001, step_h=0.0, recess=0.12, lintel="soldier")
    f_back.win(5.0, 1.0, 1.2, 2.6, simple=True, lintel="soldier", bars="1over1")
    f_back.win(9.5, 1.0, 1.2, 2.6, simple=True, lintel="soldier", bars="1over1")
    sill, head = zg + 0.75, zg + 2.55
    for uc in (1.3, 4.2, 7.1):
        f_front.win(uc, 1.15, sill, head, bars="2over2", lintel="keystone")
    f_ch.win(Lc / 2, 1.1, sill, head, bars="2over2", lintel="keystone")
    for uc in (1.6, 4.3, 7.0):
        f_side.win(uc, 1.15, sill, head, bars="2over2", lintel="keystone")
    for uc in (1.6, 4.4, 7.2, 9.6):
        f_left.win(uc, 1.1, sill, head, bars="2over2", lintel="keystone")
    for uc in (2.5, 6.0, 9.5):
        f_back.win(uc, 1.0, zg + 0.9, zg + 2.4, simple=True, lintel="soldier", bars="1over1")
    for f in facs:
        f.build()
    mask = [True, True, True, True, True]
    ring_band(mb, poly, zg, zg + 0.2, 0.06, mask, STONE, stone_tint)
    ring_band(mb, poly, zg + 0.62, zg + 0.72, 0.04, mask, STONE, stone_tint)
    ring_band(mb, poly, z_e - 0.3, z_e, 0.1, mask, STONE, stone_tint)
    quoins(mb, f_front.fr, Lf, f_ch.fr, zg + 0.2, z_e - 0.3)
    quoins(mb, f_ch.fr, Lc, f_side.fr, zg + 0.2, z_e - 0.3)
    quoins(mb, f_left.fr, Ll, f_front.fr, zg + 0.2, z_e - 0.3)
    # eaves brackets (corbels) under the overhang
    if lod == 0:
        for i, (fr, L) in enumerate(frames):
            n = max(1, int(L / 0.75))
            for k in range(n):
                u = (k + 0.5) * L / n
                fbox(mb, fr, u - 0.06, u + 0.06, z_e - 0.26, z_e, 0.0, 0.4, WOOD, frame_tint, skip=("back", "top"))
    pitch = 32.0
    offs = [0.45] * 5
    zr = roof_z(z_e, 0.45, 0.22, pitch)
    hip_roof(mb, poly, zr, pitch, wall_top=z_e, offsets=offs, sloped=[True] * 5, fascia_tint=frame_tint,
             ridge_tint=RIDGE_RED, fascia_h=0.22)
    rh = roof_height_fn(poly, zr, pitch, [True] * 5)
    ridge = max(rh(x0 + 6.0, 5.5), rh(x0 + 5.5, 5.5))
    for (cx, cy) in ((x0 + 2.6, 5.5), (x0 + 9.0, 6.0)):
        chimney(mb, cx - 0.5, cx + 0.5, cy - 0.38, cy + 0.38, rh(cx, cy) - 0.4, ridge + 0.9, brick_tint=brick_tint,
                pots=3)
    # hanging sign on the chamfer + lanterns
    if lod != 2:
        hanging_sign(mb, f_ch.fr, Lc / 2 - 0.9, zg + 2.6, out=1.0, w=0.75, h=0.95, sign_tint=(0.08, 0.12, 0.3),
                     frame_tint=gold)
        lantern(mb, f_ch.fr, 0.32, 2.9, out=0.3)
        lantern(mb, f_ch.fr, Lc - 0.32, 2.9, out=0.3)
        lantern(mb, f_side.fr, 0.25, 2.9, out=0.3)
        lantern(mb, f_left.fr, Ll - 0.25, 2.9, out=0.3)
    downpipe(mb, f_back.fr, 0.25, z_e, gutter_out=0.55)
    downpipe(mb, f_left.fr, 0.3, z_e, gutter_out=0.55)
    # ---- beer garden: wall + railings on front and left, high wall at the back, flagged floor
    flat_roof(mb, [(0.25, 0.25), (x0, 0.25), (x0, D - 0.25), (0.25, D - 0.25)], 0.03, tint=(0.95, 0.93, 0.9),
              mat=PAVEMENT)
    garden_wall(mb, (0.0, 0.0), (3.0, 0.0), h=0.7, brick_tint=brick_tint, spacing=0.2)
    garden_wall(mb, (4.4, 0.0), (x0, 0.0), h=0.7, brick_tint=brick_tint, spacing=0.2, end_b=False)
    garden_wall(mb, (0.0, D), (0.0, 0.0), h=0.7, brick_tint=brick_tint, spacing=0.2)
    garden_wall(mb, (x0, D), (0.0, D), h=1.9, brick_tint=brick_tint, railing=False)
    for (px, py) in ((0.0, 0.0), (3.0, 0.0), (4.4, 0.0)):
        pier(mb, px if px > 0 else 0.12, 0.12, w=0.42, h=1.5, brick_tint=brick_tint)
    # planters with greenery inside the front wall
    if lod != 2:
        for (a, b) in ((0.5, 2.8), (4.7, 7.6)):
            wbox(mb, a, b, 0.3, 0.9, 0.0, 0.55, BRICK, brick_tint, skip=("-z", "+z"))
            wbox(mb, a + 0.05, b - 0.05, 0.35, 0.85, 0.55, 0.62, GRASS, (0.55, 0.75, 0.4), skip=("-z",))
        wbox(mb, 0.3, 0.9, 1.2, D - 0.6, 0.0, 0.55, BRICK, brick_tint, skip=("-z", "+z"))
        wbox(mb, 0.35, 0.85, 1.25, D - 0.65, 0.55, 0.62, GRASS, (0.55, 0.75, 0.4), skip=("-z",))


# ---------------------------------------------------------------- firm HQ (supporters club)

def firm_hq(mb, seed=21):
    """Riverside Supporters Club, the firm HQ: 2-storey brick club (14 x 11 m) with a
    parapeted front, name panel, central pedimented entrance and a walled yard behind
    (14 x 12 m) for training/supply upgrades, vehicle gates on the right."""
    r = random.Random(seed)
    lod = mb.lod
    brick_tint = (0.96, 0.92, 0.9)
    stone_tint = STONE_T
    frame_tint = FRAME_WHITE
    W, D = 14.0, 11.0
    YD = 23.0
    poly = [(0.0, 0.0), (W, 0.0), (W, D), (0.0, D)]
    frames = _poly_frames(poly)
    zg = 3.4
    z_e = zg + 3.3
    facs = [Facade(mb, fr, L, 0.0, z_e, BRICK, brick_tint, stone_tint=stone_tint, frame_tint=frame_tint,
                   extra_z=(0.5,)) for (fr, L) in frames]
    f_front, f_right, f_back, f_left = facs
    f_front.door(6.2, 7.8, 2.95, door_tint=(0.36, 0.05, 0.07), surround="pilaster", glazed=True, fan_h=0.5)
    for uc in (1.3, 3.3, 5.0, 9.0, 10.7, 12.7):
        f_front.win(uc, 1.25, 0.95, 2.75, bars="2over2", lintel="keystone")
    for uc in (1.3, 3.3, 5.0, 7.0, 9.0, 10.7, 12.7):
        f_front.win(uc, 1.15, zg + 0.8, zg + 2.5, bars="2over2", lintel="stone")
    for uc in (2.0, 5.0, 8.0):
        f_left.win(uc, 1.1, 0.95, 2.6, bars="2over2", lintel="stone")
        f_left.win(uc, 1.1, zg + 0.8, zg + 2.45, bars="2over2", lintel="stone")
    for uc in (3.0, 6.0, 9.0):
        f_right.win(uc, 1.1, 0.95, 2.6, bars="2over2", lintel="stone")
        f_right.win(uc, 1.1, zg + 0.8, zg + 2.45, bars="2over2", lintel="stone")
    f_back.door(3.0, 4.6, 2.5, door_tint=(0.2, 0.2, 0.22), fan_h=0.0001, step_h=0.16, recess=0.15,
                lintel="soldier")
    f_back.win(8.0, 1.2, 1.1, 2.4, simple=True, lintel="soldier", bars="fixed")
    f_back.win(11.0, 1.2, 1.1, 2.4, simple=True, lintel="soldier", bars="fixed")
    for uc in (2.0, 5.0, 8.0, 11.0):
        f_back.win(uc, 1.0, zg + 0.9, zg + 2.3, simple=True, lintel="soldier", bars="1over1")
    for f in facs:
        f.build()
    mask = [True, True, True, True]
    ring_band(mb, poly, 0.0, 0.5, 0.04, mask, BRICK_BROWN, (0.7, 0.7, 0.75))
    ring_band(mb, poly, zg - 0.05, zg + 0.15, 0.05, mask, STONE, stone_tint)
    ring_band(mb, poly, zg + 0.62, zg + 0.72, 0.035, [True, True, False, True], STONE, stone_tint)
    quoins(mb, facs[3].fr, frames[3][1], f_front.fr, 0.5, z_e - 0.35)
    quoins(mb, f_front.fr, W, f_right.fr, 0.5, z_e - 0.35)
    # front parapet with name panel; hipped roof behind on the other sides
    fmask = [True, False, False, False]
    ph = 0.9
    parapet_ring(mb, poly, fmask, z_e, ph, BRICK, brick_tint, stone_tint)
    ring_band(mb, poly, z_e - 0.3, z_e, 0.08, [False, True, True, True], STONE, stone_tint)
    # side parapet returns (short) so the front parapet does not end in mid air
    for (fr, a, b) in ((f_right.fr, 0.0, 0.6), (f_left.fr, D - 0.6, D)):
        fquad(mb, fr, a, b, z_e, z_e + ph, 0.0, BRICK, brick_tint)
    # name panel (raised centre of the parapet)
    P = f_front.fr
    pz0 = z_e + ph
    fbox(mb, P, 4.2, 9.8, pz0, pz0 + 0.75, -0.25, 0.0, BRICK, brick_tint, skip=("bottom",))
    fbox(mb, P, 4.1, 9.9, pz0 + 0.75, pz0 + 0.86, -0.3, 0.05, STONE, stone_tint, skip=())
    fbox(mb, P, 4.45, 9.55, pz0 - 0.5, pz0 + 0.6, 0.0, 0.04, STONE, stone_tint, skip=("back", "front"))
    fquad(mb, P, 4.45, 9.55, pz0 - 0.5, pz0 + 0.6, 0.04, SIGN, (0.55, 0.06, 0.08), uv="u")
    # fascia sign over the entrance
    fbox(mb, P, 5.7, 8.3, 3.42, 3.62, 0.0, 0.32, STONE, stone_tint, skip=("back",))
    inset = [(0.0, 0.45), (W, 0.45), (W, D), (0.0, D)]
    zr = roof_z(z_e, 0.35, 0.18, 30.0)
    hip_roof(mb, inset, zr, 30.0, wall_top=z_e, offsets=[0.0, 0.35, 0.35, 0.35], sloped=[True, True, True, True],
             fascia_tint=frame_tint, ridge_tint=RIDGE_GREY)
    rh = roof_height_fn(inset, zr, 30.0, [True] * 4)
    ridge = rh(7.0, 5.7)
    for cx in (2.8, 11.2):
        chimney(mb, cx - 0.45, cx + 0.45, 5.4, 6.2, rh(cx, 5.4) - 0.3, ridge + 0.8, brick_tint=brick_tint, pots=2)
    if lod != 2:
        roof_vent(mb, 7.0, 8.4, rh(7.0, 8.4) - 0.1, s=0.6, h=0.5)
        lantern(mb, f_front.fr, 5.75, 2.7, out=0.28)
        lantern(mb, f_front.fr, 8.25, 2.7, out=0.28)
    downpipe(mb, f_right.fr, D - 0.3, z_e, gutter_out=0.45)
    downpipe(mb, f_left.fr, 0.3, z_e, gutter_out=0.45)
    # ---- yard: concrete floor, 2.2 m brick walls with piers, vehicle gates on the right
    flat_roof(mb, [(0.25, D), (W - 0.25, D), (W - 0.25, YD - 0.25), (0.25, YD - 0.25)], 0.02, tint=(0.9, 0.9, 0.88),
              mat=CONCRETE)
    yh = 2.2
    gate0, gate1 = 15.0, 19.0
    garden_wall(mb, (W, D), (W, gate0), h=yh, railing=False, brick_tint=brick_tint)
    garden_wall(mb, (W, gate1), (W, YD), h=yh, railing=False, brick_tint=brick_tint)
    garden_wall(mb, (W, YD), (0.0, YD), h=yh, railing=False, brick_tint=brick_tint)
    garden_wall(mb, (0.0, YD), (0.0, D), h=yh, railing=False, brick_tint=brick_tint)
    for (px, py) in ((W - 0.12, gate0), (W - 0.12, gate1), (W - 0.12, YD - 0.12), (0.12, YD - 0.12),
                     (7.0, YD - 0.12), (0.12, 17.0), (W - 0.12, 13.0), (W - 0.12, 21.0)):
        pier(mb, px, py, w=0.48, h=yh + 0.25, brick_tint=brick_tint)
    # steel double gates (sheet panels in a frame)
    gfr = Frame((W - 0.12, gate0 + 0.25), (0, 1))
    gl = gate1 - gate0 - 0.5
    if lod == 2:
        fquad(mb, gfr, 0.0, gl, 0.05, 2.1, 0.0, GALV, (0.55, 0.6, 0.62))
        fquad(mb, gfr, 0.0, gl, 0.05, 2.1, 0.0, GALV, (0.55, 0.6, 0.62), facing=-1)
    else:
        for (a, b) in ((0.0, gl / 2 - 0.02), (gl / 2 + 0.02, gl)):
            fbox(mb, gfr, a, b, 0.05, 2.1, -0.03, 0.03, GALV, (0.6, 0.64, 0.66), skip=())
            if lod == 0:
                for side in (1, -1):
                    for k in range(1, 6):
                        u = a + (b - a) * k / 6
                        fbox(mb, gfr, u - 0.02, u + 0.02, 0.1, 2.05, 0.03 if side > 0 else -0.045,
                             0.045 if side > 0 else -0.03, GALV, (0.5, 0.54, 0.56), skip=("top", "bottom"))


# ---------------------------------------------------------------- corner shop + chippy block

def chippy_block(mb, seed=31):
    """Corner shop and chippy (The Golden Fry): 2-storey block, 11 x 9 m, chamfered corner
    on the front-right, flats above, hipped slate roof, extractor flue at the back."""
    r = random.Random(seed)
    lod = mb.lod
    W, D, c = 11.0, 9.0, 2.2
    poly = _chamfer_poly(W, D, c)
    frames = _poly_frames(poly)
    brick_tint = (0.92, 0.88, 0.86)
    stone_tint = STONE_T
    frame_tint = FRAME_WHITE
    chip = (0.1, 0.18, 0.42)
    shop = (0.08, 0.26, 0.15)
    z_e = SHOP_H + STOREY + 0.2
    facs = [Facade(mb, fr, L, 0.0, z_e, BRICK, brick_tint, stone_tint=stone_tint, frame_tint=frame_tint,
                   extra_z=(SHOP_H,)) for (fr, L) in frames]
    f_front, f_ch, f_side, f_back, f_left = facs
    Lf, Lc, Ls, Lb, Ll = [L for (_, L) in frames]
    f_front.shop(0.2, 5.0, style="takeaway", paint=chip, stripes=((0.12, 0.25, 0.6), (0.95, 0.95, 0.95)),
                 awning="canopy", sign_tint=(0.1, 0.2, 0.5))
    f_front.door(5.35, 6.25, 2.75, door_tint=r.choice(DOOR_COLS), lintel="stone")
    f_front.shop(6.55, Lf - 0.05, style="classic", paint=shop, awning="retracted", no_door=True,
                 stripes=AWNING_STRIPES[1])
    f_ch.shop(0.05, Lc - 0.05, style="classic", paint=shop, awning="none")
    f_side.shop(0.05, 3.8, style="classic", paint=shop, awning="retracted", no_door=True, stripes=AWNING_STRIPES[1])
    f_side.win(5.4, 1.0, 1.0, 2.6, lintel="stone", bars="2over2")
    f_back.door(1.0, 1.9, 2.3, door_tint=DARK, fan_h=0.0001, step_h=0.0, recess=0.12, lintel="soldier")
    f_back.win(4.5, 1.0, 1.4, 2.5, simple=True, lintel="soldier", bars="fixed")
    f_back.door(7.5, 8.4, 2.3, door_tint=DARK, fan_h=0.0001, step_h=0.0, recess=0.12, lintel="soldier")
    sill, head = SHOP_H + 0.8, SHOP_H + 2.45
    for uc in (1.4, 3.8, 6.3):
        f_front.win(uc, 1.1, sill, head, bars="2over2", lintel="stone")
    f_ch.win(Lc / 2, 1.0, sill, head, bars="2over2", lintel="stone")
    for uc in (1.6, 4.3):
        f_side.win(uc, 1.1, sill, head, bars="2over2", lintel="stone")
    for uc in (2.5, 6.0, 9.0):
        f_back.win(uc, 0.9, SHOP_H + 0.9, SHOP_H + 2.3, simple=True, lintel="soldier", bars="1over1")
    for f in (f_front, f_ch, f_side, f_back):
        f.build()
    fquad(mb, frames[4][0], 0.0, Ll, 0.0, z_e, 0.0, BRICK, brick_tint)
    mask = [True, True, True, True, False]
    ring_band(mb, poly, SHOP_H, SHOP_H + 0.16, 0.05, [True, True, True, False, False], STONE, stone_tint)
    ring_band(mb, poly, z_e - 0.22, z_e, 0.05, mask, BRICK_BROWN, (0.8, 0.8, 0.85))
    quoins(mb, f_front.fr, Lf, f_ch.fr, SHOP_H + 0.16, z_e - 0.22)
    quoins(mb, f_ch.fr, Lc, f_side.fr, SHOP_H + 0.16, z_e - 0.22)
    offs = [0.35, 0.35, 0.35, 0.35, 0.0]
    sl = [True, True, True, True, False]
    zr = roof_z(z_e, 0.35, 0.18, PITCH)
    hip_roof(mb, poly, zr, PITCH, wall_top=z_e, offsets=offs, sloped=sl, gable_mat=BRICK, gable_tint=brick_tint,
             fascia_tint=frame_tint, ridge_tint=RIDGE_RED)
    rh = roof_height_fn(poly, zr, PITCH, sl)
    ridge = rh(3.0, 4.5)
    chimney(mb, -0.02, 0.8, 4.1, 4.9, rh(0.8, 4.1) - 0.1, ridge + 0.85, brick_tint=brick_tint, pots=3)
    chimney(mb, 4.6, 5.4, D - 0.8, D - 0.1, rh(5.0, D - 0.8) - 0.2, ridge + 0.4, brick_tint=brick_tint, pots=2)
    # chippy extractor flue up the back wall
    if lod != 2:
        bfr = f_back.fr
        fx = Lb - 3.2
        segs = 8 if lod == 0 else 4
        cyl(mb, bfr.p(fx, 2.2, 0.25), bfr.p(fx, z_e + 2.6, 0.25), 0.16, segs, GALV, WHITE, cap_b=True,
            cap_tint=DARK, smooth=(lod == 0))
        fbox(mb, bfr, fx - 0.25, fx + 0.25, 1.9, 2.3, 0.0, 0.45, GALV, WHITE, skip=("back",))
        if lod == 0:
            cyl(mb, bfr.p(fx, z_e + 2.6, 0.25), bfr.p(fx, z_e + 2.75, 0.25), 0.24, 8, GALV, WHITE, cap_b=True,
                cap_tint=(0.6, 0.6, 0.6))
            for zz in (3.0, 5.0, z_e - 0.4):
                fbox(mb, bfr, fx - 0.04, fx + 0.04, zz, zz + 0.06, 0.0, 0.12, METAL, WHITE, skip=("back",))
        lantern(mb, f_front.fr, 5.1, 2.8, out=0.25)
    downpipe(mb, f_back.fr, 0.3, z_e, gutter_out=0.45)
    downpipe(mb, f_side.fr, Ls - 0.2, z_e, gutter_out=0.45)


# ---------------------------------------------------------------- St Mary's church (WP8 part 5, A1 landmark)

def _gable_wall(mb, fr, L, z_e, z_r, mat, tint):
    """Triangle infill above an end wall (frame fr spans u 0..L), apex at L/2, z_r."""
    P = fr.p
    mb.face([P(0, z_e), P(L, z_e), P(L / 2, z_r)], mat, tint, fr.N)


def _gable_roof(mb, x0, x1, y0, y1, z_e, pitch, tint=WHITE, ov=0.35):
    """Slate gable roof running along x (ridge at mid y), with stone copings on both gables."""
    hw = (y1 - y0) / 2.0
    yc = (y0 + y1) / 2.0
    rise = hw * math.tan(math.radians(pitch))
    drop = ov * math.tan(math.radians(pitch))
    prof = [(-(hw + ov), z_e - drop), (0.0, z_e + rise), (hw + ov, z_e - drop)]
    prism_along(mb, (x0 - 0.15, yc, 0), (x1 + 0.15, yc, 0), prof, SLATE, tint)
    # underside so the eaves do not show through from below
    prism_along(mb, (x0 - 0.15, yc, 0), (x1 + 0.15, yc, 0), [(hw + ov, z_e - drop - 0.12), (0.0, z_e + rise - 0.12),
                                                             (-(hw + ov), z_e - drop - 0.12)], SLATE, (0.5, 0.5, 0.5))
    return z_e + rise


def _lancet(mb, fr, uc, w, z1, _unused, lod):
    """Pointed stone head over a tall window (the window itself comes from the Facade)."""
    if lod == 2:
        return
    P = fr.p
    h = w * 0.75
    mb.face([P(uc - w / 2 - 0.12, z1, 0.03), P(uc + w / 2 + 0.12, z1, 0.03), P(uc, z1 + h + 0.12, 0.03)], STONE, STONE_T, fr.N)
    mb.face([P(uc - w / 2, z1, 0.04), P(uc + w / 2, z1, 0.04), P(uc, z1 + h, 0.04)], GLASS, WHITE, fr.N)


def _buttress(mb, fr, u, z1, tint, depth=0.75, w=0.6):
    fbox(mb, fr, u - w / 2, u + w / 2, 0.0, z1 * 0.55, 0.0, depth, STONE, tint, skip=("back",))
    fbox(mb, fr, u - w / 2 + 0.06, u + w / 2 - 0.06, z1 * 0.55, z1 - 0.4, 0.0, depth * 0.6, STONE, tint, skip=("back",))


def st_marys_church(mb, seed=31):
    """Victorian Gothic-revival parish church, 30 x 12 m: west tower (6.5 m square, 17 m) with belfry
    openings, corner pinnacles and an octagonal slate broach spire to 29 m; 5-bay nave with buttresses
    and lancet windows; lower chancel with a big east window; south porch facing the street."""
    lod = mb.lod
    wall = (0.86, 0.82, 0.74)        # buff sandstone (M_Stone_Trim)
    dark = (0.62, 0.6, 0.56)
    # ---- nave x 6.5..24, y 0..11.5
    nx0, nx1, ny0, ny1, nz = 6.5, 24.0, 0.0, 11.5, 8.5
    poly = [(nx0, ny0), (nx1, ny0), (nx1, ny1), (nx0, ny1)]
    fr = _poly_frames(poly)
    front = Facade(mb, fr[0][0], fr[0][1], 0.0, nz, STONE, wall, frame_tint=(0.18, 0.18, 0.2))
    back = Facade(mb, fr[2][0], fr[2][1], 0.0, nz, STONE, wall, frame_tint=(0.18, 0.18, 0.2))
    bays = [2.2, 5.6, 9.0, 12.4, 15.2]
    for i, uc in enumerate(bays):
        if i != 1:   # porch bay
            front.win(uc, 1.2, 2.4, 6.2, bars="fixed", simple=True, lintel="stone")
        back.win(fr[2][1] - uc, 1.2, 2.4, 6.2, bars="fixed", simple=True, lintel="stone")
    front.build(); back.build()
    for uc in bays:
        if uc != bays[1]:
            _lancet(mb, fr[0][0], uc, 1.2, 6.2, 0, lod)
        _lancet(mb, fr[2][0], fr[2][1] - uc, 1.2, 6.2, 0, lod)
    for u in (0.6, 3.9, 7.3, 10.7, 13.8, 17.0):
        _buttress(mb, fr[0][0], u, nz, wall)
        _buttress(mb, fr[2][0], fr[2][1] - u, nz, wall)
    # nave end walls (west one is hidden behind the tower up to 17 m) and gables
    for k in (1, 3):
        f, L = fr[k]
        fquad(mb, f, 0.0, L, 0.0, nz, 0.0, STONE, wall)
    zr = _gable_roof(mb, nx0, nx1, ny0, ny1, nz, 50.0)
    _gable_wall(mb, fr[1][0], fr[1][1], nz, zr, STONE, wall)
    ring_band(mb, poly, 0.0, 0.6, 0.05, [True] * 4, STONE, dark)
    ring_band(mb, poly, nz - 0.3, nz, 0.08, [True, False, True, False], STONE, STONE_T)
    # ---- chancel x 24..30, y 2..9.5, lower
    cx0, cx1, cy0, cy1, cz = 24.0, 30.0, 2.0, 9.5, 7.0
    cpoly = [(cx0, cy0), (cx1, cy0), (cx1, cy1), (cx0, cy1)]
    cf = _poly_frames(cpoly)
    east = Facade(mb, cf[1][0], cf[1][1], 0.0, cz, STONE, wall, frame_tint=(0.18, 0.18, 0.2))
    east.win(cf[1][1] / 2, 2.4, 2.0, 5.4, bars="fixed", simple=True, lintel="stone")
    east.build()
    _lancet(mb, cf[1][0], cf[1][1] / 2, 2.4, 5.4, 0, lod)
    for k in (0, 2):
        f, L = cf[k]
        fc = Facade(mb, f, L, 0.0, cz, STONE, wall, frame_tint=(0.18, 0.18, 0.2))
        fc.win(L / 2, 1.0, 2.2, 5.0, bars="fixed", simple=True, lintel="stone")
        fc.build()
        _lancet(mb, f, L / 2, 1.0, 5.0, 0, lod)
    czr = _gable_roof(mb, cx0, cx1, cy0, cy1, cz, 50.0)
    _gable_wall(mb, cf[1][0], cf[1][1], cz, czr, STONE, wall)
    ring_band(mb, cpoly, 0.0, 0.6, 0.05, [True, True, True, False], STONE, dark)
    # ---- south porch x 8.7..12.3, y -3..0 with a gable to the street
    px0, px1, py0, pz = 8.7, 12.3, -3.0, 3.6
    ppoly = [(px0, py0), (px1, py0), (px1, 0.0), (px0, 0.0)]
    pf = _poly_frames(ppoly)
    pd = Facade(mb, pf[0][0], pf[0][1], 0.0, pz, STONE, wall)
    pd.door(0.9, 2.7, 2.9, door_tint=(0.3, 0.16, 0.08), glazed=False, fan_h=0.0001)
    pd.build()
    for k in (1, 3):
        f, L = pf[k]
        fquad(mb, f, 0.0, L, 0.0, pz, 0.0, STONE, wall)
    hw = (px1 - px0) / 2
    rise = hw * math.tan(math.radians(50))
    prism_along(mb, ((px0 + px1) / 2, py0 - 0.25, 0), ((px0 + px1) / 2, 0.2, 0),
                [(-(hw + 0.25), pz - 0.2), (0.0, pz + rise), (hw + 0.25, pz - 0.2)], SLATE, WHITE)
    _gable_wall(mb, pf[0][0], pf[0][1], pz, pz + rise, STONE, wall)
    # ---- tower x 0..6.5, y 2.5..9, 17 m, set back from the street
    tx0, tx1, ty0, ty1, tz = 0.0, 6.5, 2.5, 9.0, 17.0
    tpoly = [(tx0, ty0), (tx1, ty0), (tx1, ty1), (tx0, ty1)]
    tf = _poly_frames(tpoly)
    for k, (f, L) in enumerate(tf):
        ft = Facade(mb, f, L, 0.0, tz, STONE, wall, frame_tint=(0.18, 0.18, 0.2))
        if k == 0:
            ft.door(2.35, 4.15, 3.2, door_tint=(0.3, 0.16, 0.08), glazed=False, fan_h=0.0001)
            ft.win(L / 2, 1.1, 6.0, 8.8, bars="fixed", simple=True, lintel="stone")
        elif k != 1:
            ft.win(L / 2, 1.1, 6.0, 8.8, bars="fixed", simple=True, lintel="stone")
        ft.build()
        if k != 1:
            _lancet(mb, f, L / 2, 1.1, 8.8, 0, lod)
        # belfry openings (louvred, dark) on every face
        if lod != 2:
            for uc in (L / 2 - 0.85, L / 2 + 0.85):
                fquad(mb, f, uc - 0.45, uc + 0.45, 12.6, 15.0, 0.02, METAL, (0.12, 0.12, 0.13))
                mb.face([f.p(uc - 0.55, 15.0, 0.03), f.p(uc + 0.55, 15.0, 0.03), f.p(uc, 15.75, 0.03)], STONE, STONE_T, f.N)
                for z in (12.9, 13.5, 14.1, 14.7):
                    fbox(mb, f, uc - 0.45, uc + 0.45, z, z + 0.08, 0.0, 0.06, STONE, dark, skip=("back",))
        else:
            fquad(mb, f, L / 2 - 1.3, L / 2 + 1.3, 12.6, 15.0, 0.02, METAL, (0.12, 0.12, 0.13))
    ring_band(mb, tpoly, 0.0, 0.7, 0.06, [True] * 4, STONE, dark)
    ring_band(mb, tpoly, 5.6, 5.8, 0.06, [True] * 4, STONE, STONE_T)
    ring_band(mb, tpoly, 11.9, 12.1, 0.06, [True] * 4, STONE, STONE_T)
    # parapet with corner pinnacles, then the broach spire
    ring_band(mb, tpoly, tz, tz + 0.9, 0.08, [True] * 4, STONE, wall)
    flat_roof(mb, tpoly, tz + 0.02, tint=(0.6, 0.6, 0.6))
    for (x, y) in ((tx0, ty0), (tx1, ty0), (tx1, ty1), (tx0, ty1)):
        wbox(mb, x - 0.35, x + 0.35, y - 0.35, y + 0.35, tz, tz + 1.6, STONE, wall)
        if lod != 2:
            cyl(mb, (x, y, tz + 1.6), (x, y, tz + 3.0), 0.32, 4, STONE, wall, r2=0.02, phase=math.pi / 4)
    sx, sy = (tx0 + tx1) / 2, (ty0 + ty1) / 2
    cyl(mb, (sx, sy, tz), (sx, sy, 29.0), 2.9, 8, SLATE, WHITE, r2=0.04, phase=math.pi / 8, smooth=False)
    cyl(mb, (sx, sy, 29.0), (sx, sy, 30.2), 0.05, 4, METAL, (0.2, 0.2, 0.2))
    # buttresses at the tower corners
    for (f, L) in (tf[0], tf[3]):
        _buttress(mb, f, 0.45, 11.0, wall, depth=0.9, w=0.7)
