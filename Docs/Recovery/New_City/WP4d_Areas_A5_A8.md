# WP4d: Blender art for areas A5-A8 (12 Dec 2026)

Brief (from the manager session): build the art for A5 Seafront, A6 North End, A7 East Docks and
A8 Old Town from `City_Layout_Design.md`, reuse the existing kits, model only the missing landmarks
and key-space pieces, follow `Art_Kit_Spec.md`. No Unity, no commit.

Status: **34 FBX exported, all within the spec triangle budgets, review renders made in Blender.**
Not opened in Unity, not placed in scenes, not checked on a device. Nothing committed.

## Files

| What | Where |
| --- | --- |
| Geometry (one builder per piece) | `Tools/Blender/NewCity/areas_a5_a8/a58_modules.py` |
| Build + export (LOD0/1/2, tri report) | `Tools/Blender/NewCity/areas_a5_a8/build_a5_a8.py` |
| Review renders | `Tools/Blender/NewCity/areas_a5_a8/render_a5_a8.py` |
| FBX | `Assets/NewCity/Art/Models/Areas_A5_A8/` (34 files) |
| Renders + `tri_report.json` | `Artifacts/NewCity/Art/areas_a5_a8/` (15 PNG) |

Re-run from the project root (about 20 s to build, 2 min to render):

```
"D:/Tools/Blender/blender-5.3.1-windows-x64/blender.exe" -b --factory-startup --python Tools/Blender/NewCity/areas_a5_a8/build_a5_a8.py
"D:/Tools/Blender/blender-5.3.1-windows-x64/blender.exe" -b --factory-startup --python Tools/Blender/NewCity/areas_a5_a8/render_a5_a8.py
```

`--only <name,...>` rebuilds selected pieces; `--shots <key,...>` renders selected shots.

## Conventions (same as the WP4 kits)

- The pieces are built with the building kit library (`buildings/kitlib.py`, `parts.py`, `modules.py`):
  1 m grid, storey 2.8-3.6 m, metric UV0, glass panes and sign boards 0-1.
- Vertex colour `Col`: sRGB tint in RGB, baked AO in A.
- Material slots: only the 20 shared names. `M_Cobble` and `M_Sand` are used for the first time here.
- LOD children are `<Name>_LOD0/1/2`. The WP3 postprocessor remaps the slots and sets LOD screen sizes 0.35/0.12/0.03.
- Pivots:
  - **Buildings:** front-left bottom, facade -Z in Unity, snap along +X.
  - **Freestanding structures and props:** bottom centre. These are the crane, market cross, wheel frame, lifeguard hut and containers.
- Graffiti (A6) is geometry: bright blobs plus dark letter strokes on `M_Brick_Painted`. No graffiti texture or decal was downloaded.
- Downloads: none. Everything is our own Blender work, so `Asset_Sources.md` gets one "own work" row.

## Reuse per area (existing kits, nothing new needed)

| Area | Reused from existing kits |
| --- | --- |
| A6 North End | `Terrace_2S/3S_*_Plain/Render` (poorer terraces), `CornerShop_Chippy_*` and `Shop_*` (corner shops), props (`Bin`, `Bollard`, `Railings`, `Lamp_Modern`, `Fence_Heras`), police vehicles and `Barrier_Crowd_Police` (heavy police) |
| A7 East Docks | `Station_RailStraight_10m`, `Station_RailCurve_R60_15deg`, `Station_BufferStop` (rail sidings), `Fence_Heras`, `Bollard`, `Lamp_Modern`, vehicles |
| A8 Old Town | `Church_StMarys` (church square; its spire is the area landmark), `Lamp_Victorian`, `Bench`, `Market_Stall`, `Post_Box`, `Phone_Box` |
| A5 Seafront | `CornerShop_Chippy_*` (fish & chips), `Terrace_3S_*` (seafront hotels/B&Bs), `Cafe_Parasol`, `Cafe_TableSet`, `Picnic_Bench`, `Bench`, `Lamp_Victorian`, `Bin` |

## New pieces (LOD0 / LOD1 / LOD2 triangles, budget row)

| Area | Piece | Tris | Budget | Size (m) | Slots |
| --- | --- | --- | --- | --- | --- |
| A6 | `NorthEnd_TowerBlock_12S` (landmark, 12 storeys, 42 m) | 5582 / 1182 / 162 | 8000 / 2500 / 600 | 18 x 16 x 42 | 8 |
| A6 | `NorthEnd_EstateBlock_4S` (deck-access flats + stair tower) | 5776 / 1332 / 366 | 8000 / 2500 / 600 | 36 x 13 x 13 | 8 |
| A6 | `Pub_NorthEnd` (rival firm pub, green tiles) | 2825 / 1297 / 125 | 8000 / 2500 / 600 | 13 x 11 x 12 | 9 |
| A6 | `NorthEnd_Garages_W15` (lock-ups with graffiti) | 340 / 56 / 30 | 3000 / 1000 / 250 | 15 x 6 x 2.6 | 6 |
| A7 | `Docks_Crane` (landmark, level-luffing quay crane, 38 m) | 486 / 322 / 200 | 8000 / 2500 / 600 | 11 x 34 x 38 | 4 |
| A7 | `Docks_Warehouse_Brick` (5-storey bonded store, hoist gable) | 5380 / 1196 / 266 | 8000 / 2500 / 600 | 24 x 19 x 19 | 10 |
| A7 | `Docks_Shed_Steel` (portal-frame transit shed) | 894 / 156 / 22 | 8000 / 2500 / 600 | 31 x 21 x 9.5 | 6 |
| A7 | `Pub_Docks` (dock pub, oxblood tiles, name band) | 2845 / 1317 / 145 | 8000 / 2500 / 600 | 13 x 11 x 12 | 10 |
| A7 | `Docks_QuayEdge_W10` (quay wall, fenders, bollard, ladder) | 222 / 78 / 6 | 1500 / 500 / 120 | 10 x 1.2 x 4.7 | 3 |
| A7 | `Container_20ft_Red/Blue/Green`, `Container_40ft_Blue/Grey/Orange` | 268 or 400 / 44 / 10 | 600 / 200 / 24 | 6.1 or 12.2 x 2.5 x 2.6 | 2 |
| A8 | `OldTown_MarketCross` (octagonal butter cross, lantern, vane) | 606 / 594 / 232 | 8000 / 2500 / 600 | 8 x 8 x 10 | 5 |
| A8 | `OldTown_House_Timber_W4_Gable`, `_W5_Gable`, `_W5_Eaves`, `_W6_Eaves` (jettied timber frame) | 546-634 / 210-276 / 48-50 | 3000 / 1000 / 250 | 4-6 x 9 x 9-12 | 6-8 |
| A8 | `OldTown_Archway_W6` (house over an alley passage, cobbled floor) | 530 / 224 / 72 | 3000 / 1000 / 250 | 6 x 9 x 12 | 7 |
| A5 | `Seafront_BigWheel_Frame` (landmark: legs, axle, platform, booth) | 278 / 230 / 132 | 8000 / 2500 / 600 | 16 x 13 x 20 | 6 |
| A5 | `Seafront_BigWheel_Rotor` (two rims, spokes, bulbs; turns) | 1436 / 1212 / 404 | 8000 / 2500 / 600 | 31 x 4 x 31 | 2 |
| A5 | `Seafront_BigWheel_Gondola_A/B/C/D` (4 colours) | 92 / 92 / cull | 600 / 200 | 2.4 x 2 x 2.8 | 3 |
| A5 | `Seafront_Arcade_W16` (amusement arcade, deco parapet, bulbs) | 792 / 310 / 148 | 8000 / 2500 / 600 | 16 x 16 x 11 | 7 |
| A5 | `Seafront_BeachHuts_Row5` | 350 / 200 / 180 | 3000 / 1000 / 250 | 13 x 3.5 x 3.3 | 2 |
| A5 | `Seafront_LifeguardHut` (stilts, flag, stair) | 322 / 208 / 92 | 3000 / 1000 / 250 | 5 x 6 x 8 | 6 |
| A5 | `Seafront_BeachBar` (kiosk, hatch, name board) | 112 / 86 / 50 | 3000 / 1000 / 250 | 7 x 6 x 3.7 | 3 |
| A5 | `Seafront_Promenade_W10`, `Seafront_Promenade_Steps_W10` (wave wall, railings) | 128-284 / 34-178 / 8-38 | 1500 / 500 / 120 | 10 x 2-4.4 x 4.1 | 3 |
| A5 | `Seafront_Groyne_12m` | 172 / 172 / 108 | 1500 / 500 / 120 | 0.3 x 12 x 1.6 | 1 |

Draw calls = slots per piece (one per material). Containers are 2 slots and stack in rows, so they
are the main candidates for static batching or GPU instancing.

## Placement notes for the scene builder

- **Big wheel:**
  - Put `Seafront_BigWheel_Rotor` at the frame pivot + (0, 19, 0) Unity, as a child that rotates about the local Z axis (the axle; Blender Y).
  - Hang 16 gondolas from the rotor's hangers at radius 15 m, angle k x 22.5 degrees.
  - Gondola pivots are their hang points. Keep them upright with a counter-rotation script, or parent them to an un-rotated helper per hanger.
  - The bottom gondola floor is level with the 1.2 m boarding platform.
- **Crane:** the portal straddles two rails 10.5 m apart (Unity Z +/-5.25), and the jib luffs out over the water on the facade side (-Z). Place the quay edge with its front (-Z) on the water. Water level is about -2.5 m.
- **Quay edge and promenade:** pivot at quay/promenade level, wall face dropping to the water (quay -4 m) or the beach (sea wall -3 m). Ground surfaces (quay asphalt, promenade paving, beach `M_Sand` at -3 m, water) belong to the scene; the pieces carry none.
- **Lamps:** the promenade has a stone lamp plinth at mid-length for `Lamp_Victorian`.
- **Estate block:** the access decks project 1.6 m in front of the pivot line and the stair tower sits at its right end (+X 32-36 m). Keep a 2 m paved strip in front.
- **Archway:** `OldTown_Archway_W6` has a 2.8 m wide cobbled passage through the whole plot. Use it as the alley entrance (NavMesh: walkable, 2.6 m headroom).
- **Text:** rival pub names, the warehouse name bands, arcade fascia, beach-bar board and the lifeguard sign are blank `M_Signage` boards with 0-1 UVs for TextMeshPro.

## Verification (Blender only)

- `build_a5_a8.py`: 34 modules exported, every LOD within its budget (`tri_report.json`, `within: true` x 34).
- `render_a5_a8.py`, 15 renders in `Artifacts/NewCity/Art/areas_a5_a8/`:
  - one review sheet per area;
  - game-camera views (50 degree pitch, 35 degree FOV, 60-66 m, LOD1) for each area, plus dusk for A5 and A7;
  - overviews for A5, A6 and A7;
  - close 3/4 LOD0 views of A6 and A8.
- What the renders show:
  - the estate decks and doors read at the game camera;
  - the tower block, crane and big wheel stand out as landmarks;
  - the jettied Old Town row reads as a different period from the Victorian terraces;
  - the wheel bulbs and arcade bulbs glow at dusk.
- The renders use the preview materials in `render_review.py`, not the Unity WP3 materials.

## Not verified / not done

- **Unity:** not opened, as the brief said. The open editor will import the 34 FBX through the WP3 postprocessor. Check the console for "missing material" warnings and the LOD Groups.
- **Scenes:** none built. A5-A8 have no greybox, CityPoints, NavMesh or crowd routes yet.
- **Detail is below the quality bar on several pieces.** The Old Town houses (about 600 of the 3,000 allowed triangles), the arcade, wheel frame, beach bar and shed are simple:
  - no edge bevels;
  - windows on the Old Town houses are casements without moulded frames;
  - no gutters or downpipes on the Old Town and seafront pieces.

  There is plenty of budget left for a second detail pass.
- **Not compared yet:** the renders have not been checked against `December_09_References` or the main menu image, which the spec asks for before a kit is "done".
- **Missing pieces:**
  - water surface material (not in the 20-material contract);
  - ships or boats for the docks;
  - estate fencing and bin stores;
  - Old Town shopfronts in timber style (use `Shop_*` for now);
  - seafront shelters;
  - ground pieces (kerbs, cobble lanes and gutters are left to the scene).
- **Device checks:** none. No device numbers are claimed.
