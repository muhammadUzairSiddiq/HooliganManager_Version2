# WP4b Stadium Kit: Riverside Stadium

Session city-buildings, 12 Dec 2026. Same contract as the building kit (`WP4_Building_Kit.md`,
`Art_Kit_Spec.md`): spec material slot names only, `<Name>_LOD0/1/2` children, metric UVs,
vertex colour RGB = tint and A = baked AO. Look references: `police_ref_3`, `_4`, `_6` and the
main menu image.

## Status

| Item | State | Evidence |
| --- | --- | --- |
| 13 FBX modules | exported | `Assets/NewCity/Art/Models/Stadium/*.fbx` |
| Triangle budgets | 13 of 13 within budget | `Artifacts/NewCity/Art/stadium/tri_report.json`, table below |
| Review renders from the exported FBX | done, reviewed | `Artifacts/NewCity/Art/stadium/*.png` |
| Unity import | not yet imported when written (no `.meta` files) | editor not driven by this session |
| Look in Unity with the real materials, LOD Groups, lighting | **not checked** | needs the shared `M_*` materials (WP3) |
| Device performance | **not checked** | no Android/iOS run |

## Modules

| Module | What it is |
| --- | --- |
| `Stadium_StandBay_W10`, `Stadium_StandBay_W5` | One bay of a covered single-tier stand, 10 or 5 m wide, 24 m from street facade to pitch wall. 24 rows of red tip-up seats (LOD0 every seat, 17 per row on W10), an aisle with yellow-nosed half steps on the left of every bay, pitch wall with advertising boards (`M_Signage`, 0-1 UVs per board), executive-box glazing and balcony on the back wall, profiled metal roof with ribs and a deep white fascia, a white cantilever truss on the roof. Street facade: glazed concourse between concrete piers, slot windows (lit glass), red club band, dark cladding band for the stadium name. |
| `Stadium_StandCorner` | Quarter-round corner joining two runs: the same section swept round the pitch corner, seats on arcs with a radial aisle, curved facade, roof and a 45 degree truss |
| `Stadium_StandEndCap_L` / `_R` | Closes the open end of a run: stepped end wall, full-height screen behind the back rows, roof end |
| `Stadium_Floodlight` | 38 m lattice mast (four legs, bracing, platform with rail) with a tilted head of 24 emissive lamps (`M_Emissive_Lights`; LOD1/2 one emissive panel with 0-1 UVs) |
| `Stadium_Gate_Main` | 20 m entrance block: glazed reception with doors and canopy, three turnstiles each side, big fascia board for "RIVERSIDE STADIUM" (`M_Signage`, 0-1 UVs, text in Unity), red club band, parapet |
| `Stadium_Gate_North` | 10 m turnstile block: four full-height turnstiles with red letter panels (A, B... as in ref 6), canopy with lights, galvanised exit gates, name board ("NORTH GATE") |
| `Stadium_Gate_East` | 10 m block: three turnstiles and glazed double doors, name board ("EAST GATE", ref 4) |
| `Stadium_ConcourseWall_W10` | Free-standing 2-storey concourse block (3.5 m deep) with lit windows, red band and flat roof, for plazas and gaps between stands |
| `Stadium_CrestPanel` | Shield-shaped crest board on a gold-edged plate (`M_Signage` face with 0-1 UVs for the crest texture) |
| `Stadium_BannerHanger` | 2.2 x 6.7 m club banner on two bracket arms (`M_Fabric_Awning`, two-sided, 0-1 UVs for a logo) |
| `Stadium_PerimeterFence_W10` | 1.55 m railing on a concrete plinth, 10 m |

Material slots used: `M_Concrete`, `M_Metal_Galvanised` (roof, trusses, mast, turnstiles),
`M_Metal_Dark` (cladding, frames, canopies, railings), `M_Window_Glass`, `M_Brick_Painted`
(red club band), `M_Wood_Paint` (seats, crest rim: colour by vertex colour), `M_Signage`,
`M_Fabric_Awning`, `M_Emissive_Lights`, `M_Roof_Flat`.

## Placing it in Unity

All positions are relative to the corner's pivot, Unity axes, D = 24 m, W = bay width.

- Stand pieces, gates, concourse wall: pivot at the **front-left bottom corner at street
  level**, street facade faces **-Z**, the pitch is towards **+Z**, bays snap along **+X**.
  The roof overhangs the street by 1.2 m and stops 2.5 m short of the pitch wall.
- `Stadium_StandCorner` fills X 0..24, Z 0..24; the pitch corner is at (24, 0, 24).
  - Front run: bay k at (24 + k*W, 0, 0), rotation 0.
  - Side run: bay k at (0, 0, 24 + (k+1)*W), rotation Y +90 (its facade faces -X).
  - The other three corners are the same module rotated by 90 degree steps.
- End caps: `_L` at the same pivot and rotation as the first bay of a run (the run's left end
  as seen from the street), `_R` at the last bay's pivot + W along the run.
- Gates: put the block's back against the stand facade, i.e. gate pivot = bay pivot moved
  4.5 m (Main: 5 m) towards the street (-Z for the front run).
- `Stadium_Floodlight`: pivot at the base centre, lamp head faces local +Z (rotate to aim at
  the pitch). Behind a corner it stands at about (4, 0, 4) with rotation Y +45, clear of the
  curved facade and roof.
- `Stadium_CrestPanel`, `Stadium_BannerHanger`: pivot at the bottom centre on the wall plane,
  they stick out towards -Z. On the stand facade the crest fits the dark band at height
  12.45 m; banners hang well from 4.9 m.
- `Stadium_PerimeterFence_W10`: pivot at the left end on the fence line, faces -Z.

## LOD advice

A stand bay is 25 m deep and 21 m high, so at the default 60 m camera its screen size is
about 0.6 and the spec's 0.35 / 0.12 / 0.03 transitions keep **LOD0 (about 3,100 triangles
per bay, 6,200 per corner) on screen**. The seats are mostly under the roof from the
street-side camera, and LOD1 has the same silhouette (see `lod_compare_stadium.png`), so set
the stand LOD Groups to about 0.9 / 0.15 / 0.03. The game view then uses LOD1 (about 500
per bay, 2,000 per corner) and LOD0 only for close-ups. Crest, banner and fence have LOD0
and LOD1 only (spec "street prop": culled after LOD1).

## How to rebuild

From the project root (Blender 5.3.1 headless, a few seconds; the kit imports `kitlib.py`
and `parts.py` from `Tools/Blender/NewCity/buildings/`):

```
"D:/Tools/Blender/blender-5.3.1-windows-x64/blender.exe" -b --factory-startup --python Tools/Blender/NewCity/stadium/build_stadium.py
"D:/Tools/Blender/blender-5.3.1-windows-x64/blender.exe" -b --factory-startup --python Tools/Blender/NewCity/stadium/render_stadium.py
```

Build options after `--`: `--only Gate,Floodlight`, `--out DIR`, `--no-ao`. Render options:
`--shots stadium_game_day,gates_close`, `--res`, `--samples`, `--fbx`, `--out`.
`stadium_modules.py` holds the geometry; `build_stadium.py` the registry and budgets;
`render_stadium.py` the review layout (it reuses the building kit's `render_review.py`
helpers, which now have an importable main and an extra FBX search folder).

## Review renders

`Artifacts/NewCity/Art/stadium/`, 1672 x 941, from the exported FBX:

| File | View |
| --- | --- |
| `stadium_game_day.png` | game camera (50 degrees, 35 degree FOV, 60 m) on the Main Stand from the street: corner, main gate, concourse block, North gate, floodlight, banners, crests, fence, terraces across the road |
| `stadium_game_dusk.png` | same at dusk with lit windows, lamp heads and a floodlight spot |
| `stadium_overview.png` | one quadrant of the ground from 150 m (LOD1) |
| `stand_inside.png` | low view from the pitch into the seats, aisles, boards and roof |
| `gates_close.png` | close 3/4 of the main and North gates |
| `sheet_stadium.png` | every module |
| `lod_compare_stadium.png` | stand bay and floodlight at LOD0 / LOD1 / LOD2 |

In `lod_compare_stadium.png` the camera looks from the pitch side, so LOD0 is on the right
and LOD2 on the left.

### Honest comparison with the references

Matches:
- Read from the street (ref 6, main menu): pale concrete stand with a glazed concourse, a red
  club band, a dark name band under a light metal roof, white roof trusses, a lattice
  floodlight mast with a lamp head, turnstile entrances with red letter panels and canopies,
  name boards over the gates, red banners and crest shields on the facade, a low railing round
  the forecourt.
- Inside (refs 1/3/4): steep single tier of red seats with aisles, advertising boards on the
  pitch wall, executive-box glazing at the back, a corner that sweeps round the pitch.

Gaps:
- No text or graphics yet: "RIVERSIDE STADIUM", gate names, letter panels, crests, banners
  and pitch boards are blank boards with 0-1 UVs for TextMeshPro or textures in Unity. The
  references get much of their character from those.
- The refs' stands are taller and steeper, with two tiers, a second roof line and big
  floodlight rigs on the roof. This kit is a single tier with separate masts.
- No crowd, flags, flares, barriers or police vehicles (those come from props and characters).
- The pitch in the renders is a preview box, not part of the kit.
- Preview materials only. At dusk the lit windows read cream rather than amber, and the
  floodlights are not bright enough to light the pitch like refs 3/4. That needs real
  emission and lights in Unity.

## Known gaps and follow-ups

- No pitch, dugouts, tunnel, scoreboard or away-end segregation fencing.
- No turnstile interior or concourse interior. The openings end in dark back panels.
- No upper tier and no roof-mounted floodlights. Only the single-tier stand exists.
- The corner's front rows narrow to a point at the pitch corner, so the first rows have only
  a few seats.
- End caps are a single wall plane, seen from outside only.
- Unity had not imported the new folder when this was written (no `.meta` files yet). Nothing
  has been checked in the editor or on a device.
- No files were downloaded; nothing was added to `Asset_Sources.md`.

## Triangle counts

| Module | Bounds W x D x H (m) | LOD0 | LOD1 | LOD2 | Budget | OK |
| --- | --- | ---: | ---: | ---: | --- | --- |
| `Stadium_BannerHanger` | 2.4 x 0.7 x 6.8 | 44 | 30 | - | 600/200/cull | yes |
| `Stadium_ConcourseWall_W10` | 10.0 x 3.8 x 9.1 | 324 | 188 | 52 | 3000/1000/250 | yes |
| `Stadium_CrestPanel` | 2.9 x 0.3 x 3.9 | 38 | 24 | - | 600/200/cull | yes |
| `Stadium_Floodlight` | 6.4 x 4.5 x 38.6 | 1530 | 676 | 48 | 3000/1000/300 | yes |
| `Stadium_Gate_East` | 10.1 x 5.6 x 5.7 | 420 | 228 | 70 | 8000/2500/600 | yes |
| `Stadium_Gate_Main` | 20.1 x 7.4 x 8.7 | 804 | 428 | 122 | 8000/2500/600 | yes |
| `Stadium_Gate_North` | 10.1 x 5.6 x 5.7 | 618 | 300 | 76 | 8000/2500/600 | yes |
| `Stadium_PerimeterFence_W10` | 10.1 x 0.3 x 1.6 | 472 | 182 | - | 600/250/cull | yes |
| `Stadium_StandBay_W10` | 10.0 x 25.2 x 21.1 | 3100 | 486 | 60 | 8000/2500/800 | yes |
| `Stadium_StandBay_W5` | 5.0 x 25.2 x 21.1 | 1514 | 408 | 40 | 8000/2500/800 | yes |
| `Stadium_StandCorner` | 25.2 x 25.2 x 21.1 | 6204 | 2054 | 140 | 8000/2500/800 | yes |
| `Stadium_StandEndCap_L` | 0.0 x 25.2 x 17.9 | 54 | 54 | 54 | 600/200/60 | yes |
| `Stadium_StandEndCap_R` | 0.0 x 25.2 x 17.9 | 54 | 54 | 54 | 600/200/60 | yes |
