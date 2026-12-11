# WP4 Building Kit: Harbourne town buildings

Session city-buildings, 11 Dec 2026. Read with `Art_Kit_Spec.md` (contract) and
`../M3_Art_Direction.md` (look).

## Status

| Item | State | Evidence |
| --- | --- | --- |
| 58 FBX modules with `_LOD0/1/2` children | exported | `Assets/NewCity/Art/Models/Buildings/*.fbx` (7.3 MB) |
| Triangle budgets (spec table) | 58 of 58 within budget | `Artifacts/NewCity/Art/buildings/tri_report.json`, table below |
| Material slots | only contract names | slot names read back from the FBX files (list below) |
| Review renders from the exported FBX | done, reviewed | `Artifacts/NewCity/Art/buildings/*.png` |
| Unity import | Unity auto-imported all 58 files with no importer error (one "file changed during import" race, re-imported clean) | `Editor.log`; editor not driven by this session |
| Look in Unity with real materials, LOD Group set-up, lighting bake | **not checked** | needs the shared `M_*` materials (WP3) and the main session |
| Device performance | **not checked** | no Android/iOS run |

## What the kit contains

All modules are procedural Blender scripts, so widths, storeys and variants are parameters.
Plot depth is 9 m for houses. "R" variants have their exposed end or corner on the right
(+X in Unity, viewer's right when facing the facade); "L" variants are exact mirrors.

| Family | Modules | Notes |
| --- | --- | --- |
| Victorian terrace houses | `Terrace_{2S,3S}_W{4,5,6}_{Plain,Bay,Render}` (18) | 2/3 storeys, 4/5/6 m. Recessed sashes (2-over-2; 1-over-1 on render), stone sills and lintels or keystones or soldier courses, panelled doors in a recessed porch with fanlight, step, hood or pilasters. Dentil eaves course, slate roof with ridge tiles, party-wall chimney stack with pots, gutters, downpipe. Back wall with windows, 2-storey back outrigger with its own roof, chimney and back door. `Bay` = canted ground-floor bay with slate roof. `Render` = painted render on `M_Brick_Painted` (cream, pastel blue, green, pink by vertex colour) with brick back. |
| Terrace ends | `Terrace_{2S,3S}_W5_End_{R,L}` (4) | exposed gable end wall with a window, gable chimney breast, verge boards |
| Terrace corners | `Terrace_{2S,3S}_W5_Corner_{R,L}` and `..._Corner_Bay_{R,L}` (8) | hipped end, side-street facade with windows, stone quoins, dentil eaves, 1.9 m brick wall round the side and back yard. Budget row "Corner / pub building". |
| Shop ground floors | `Shop_{Classic,TwinDoor,Takeaway,Pentice}_W{5,6}` (8) | 3.6 m storey. Fascia board for the sign (`M_Signage`), pilasters with consoles, stall riser (panelled or tiled), mullioned glazing with transom lights, recessed lobby door with glazed returns (TwinDoor adds a separate door to the flats). Awnings: striped extended blind with arms and valance (Classic), retracted blind box (TwinDoor), flat canopy with lights (Takeaway), slate pentice roof (Pentice). Full 9 m depth with flat roof, back door and window. |
| Floors over shops | `Upper_{1F,2F}_W{5,6}_{Brick,Render,Parapet}` (12) | sit on a `Shop_*` at the same pivot (they start at 3.6 m). `Parapet` = flat front parapet with stone coping in front of the roof. |
| Corner flats over shops | `CornerFlats_{3S,4S}_{R,L}` (4) | 10 x 10 m plot, chamfered corner with the shop entrance, shopfronts wrapping both streets, flats above with quoins, string courses, parapet and corner pediment, inset hipped roof, three chimneys |
| The Crown pub | `Pub_TheCrown` (1) | 20 x 11 m plot. Pub 12 x 11 m with chamfered corner door, green-painted ground-floor frontage with fascia and corbels, quoins, hanging sign, wall lanterns, hipped slate roof with terracotta ridge, two chimneys. Beer garden (8 m) on the left: low brick wall with railings, piers, planters. |
| Firm HQ | `HQ_SupportersClub` (1) | 2-storey brick supporters' social club, 14 x 11 m, parapet front with name panel (`M_Signage`), pilaster entrance with steps, hipped roof behind the parapet; concrete yard behind (to 23 m, for the HQ upgrades) with 2.2 m brick walls, piers and galvanised double gates on the right |
| Corner shop and chippy | `CornerShop_Chippy_{R,L}` (2) | 11 x 9 m, chamfered corner. Takeaway (chippy) front with canopy on the main street, classic corner shop with blind round the corner, flats above, hipped roof, extractor flue |

## Conventions (for the scene and materials sessions)

- Units metres. Unity axes after import: pivot at the **front-left bottom corner at pavement
  level**, facade faces **-Z**, modules snap along **+X** at their nominal width (4, 5, 6 m).
  Bay windows, steps, sills and awnings project in front of the pivot line (up to 1.45 m for
  awnings), so line the pivot up with the back of the pavement, not the kerb.
- A mid-terrace module stays inside its plot except a 7 cm shared chimney cap on its left
  party wall, which is meant to meet the neighbour. End, corner and landmark modules overhang
  on their exposed side (eaves, cornices).
- Each FBX: root empty `<Name>` with children `<Name>_LOD0`, `_LOD1`, `_LOD2`. LODs are
  built procedurally per level (not decimated): LOD1 drops reveal undersides, sill and
  lintel ends and inner detail and merges wall runs; LOD2 is wall shells, roof planes and
  flat window/shop cards. At the default camera (60 m) a house fills about 0.28 of the screen,
  so with the spec's 0.35 / 0.12 / 0.03 transitions **LOD1 is the mesh players see**; it was
  built for that and is what the street renders use.
- Material slots used (contract names only): `M_Brick_Red`, `M_Brick_Brown`,
  `M_Brick_Painted`, `M_Stone_Trim`, `M_Roof_Slate`, `M_Roof_Flat`, `M_Window_Glass`,
  `M_Wood_Paint`, `M_Metal_Dark`, `M_Metal_Galvanised`, `M_Fabric_Awning`, `M_Signage`,
  `M_Emissive_Lights`, `M_Grass`, `M_Pavement`, `M_Concrete` (the last three only in the pub
  garden and HQ yard).
- UV0 is **metric** (1 UV unit = 1 m), planar per face (u along the face, v up the face; roofs
  in plan). Brick, slate, render and stone textures therefore tile at their real size; set the
  material tiling to the texture's real size (e.g. a 2 m brick texture = tiling 0.5). Glass
  panes and sign boards use 0-1 UVs per pane or board, so the glass emission mask and sign
  text placement work per window.
- Vertex colour (`Col`, sRGB): **RGB = tint**, white means none. Door, frame, shopfront, render
  and awning colours, brick batch variation and slate variation all come from it.
  **A = baked ambient occlusion** (0.32 to 1; ray-cast per vertex with a ground plane).
  URP/Lit ignores vertex colour, so the shared materials need a Shader Graph lit shader that
  multiplies base colour by vertex RGB and uses vertex A as occlusion (or multiplies it in).
- Normals: flat-shaded except gutters, downpipes, chimney pots and sills, which carry
  weighted normals. Import with Normals = Import.
- No lightmap UV2. Turn on "Generate Lightmap UVs" in the importer if the buildings are baked
  (WP7 plans a Day and Dusk bake).
- Colour variants come from a seed (CRC of the module name), so every module has a fixed,
  repeatable door and trim colour; the build is deterministic.

## How to rebuild

From the project root (Blender 5.3.1, headless, about 30 s for all 58):

```
"D:/Tools/Blender/blender-5.3.1-windows-x64/blender.exe" -b --factory-startup --python Tools/Blender/NewCity/buildings/build_buildings.py
```

Options after `--`: `--only Terrace_2S,Pub` (substring filter), `--out DIR`, `--no-ao` (fast
preview). The build prints a budget table and writes
`Artifacts/NewCity/Art/buildings/tri_report.json`.

Review renders (EEVEE, preview materials with the contract names, from the exported FBX):

```
"D:/Tools/Blender/blender-5.3.1-windows-x64/blender.exe" -b --factory-startup --python Tools/Blender/NewCity/buildings/render_review.py
```

Options after `--`: `--shots street_game_day,pub_close`, `--engine CYCLES`, `--res 1672x941`,
`--samples 64`, `--fbx DIR`, `--out DIR`.

Scripts in `Tools/Blender/NewCity/buildings/`:

| File | Role |
| --- | --- |
| `kitlib.py` | mesh builder, face frames, boxes and cylinders, polygon clipping, vertex AO bake, metric UVs, material slots, mirror, FBX export |
| `parts.py` | architectural parts: wall grids with openings, sash windows, panelled doors, bays, hipped and gabled roofs with gutters and ridges, chimneys, downpipes, shopfronts and awnings, garden walls, lanterns, signs |
| `modules.py` | the buildings: terrace (all variants, ends, corners, uppers), shop units, corner flats, The Crown, supporters' club, chippy block |
| `build_buildings.py` | registry of the 58 modules, budgets, export and report |
| `render_review.py` | review street layout and shots |

## Review renders

All in `Artifacts/NewCity/Art/buildings/`, 1672 x 941, made from the exported FBX files.

| File | View |
| --- | --- |
| `street_game_day.png`, `street_game_day_b.png` | game camera (50 degree pitch, 35 degree FOV, 60 m), LOD1, a crossroads of mixed modules: terraces, shops with uppers, corner flats, pub, HQ, chippy |
| `street_game_dusk.png` | same street at dusk, lit windows and lanterns |
| `street_close.png` | close 3/4 of the shop parade under the corner flats |
| `pub_close.png` | The Crown and beer garden at dusk |
| `hq_close.png` | supporters' club and neighbours |
| `corner_close.png` | corner flats, shop parade with awnings, chippy |
| `terrace_close.png` | terrace row: plain, bay, render, end |
| `sheet_terraces.png`, `sheet_shops.png`, `sheet_landmarks.png` | contact sheets of every module family |
| `lod_compare.png` | LOD0 / LOD1 / LOD2 of a bay terrace and The Crown |

### Honest comparison with the references

Compared against `Sources/December_09_References/police_ref_1,3,4` and
`Assets/Resources/M2Presentation/MainMenuBackground.png`.

Matches:
- The building language is right: red-brick terraces with white sash windows, stone sills and
  lintels, dark slate hipped roofs, chimney stacks with pots, bays, a corner pub with a beer
  garden behind railings (main menu), shop parades with coloured awnings under flats
  (ref 1, ref 4 right edge), a 3-4 storey corner block with quoins.
- Reads at the game camera: roofs, chimneys, window rhythm and awnings are clear at 60 m, and
  the silhouettes are richer than the main menu's buildings.
- Dusk: random lit windows and lanterns give the lit-street idea of refs 3/4.

Weaker than the references at dusk: the preview's lit windows read cream-white rather than
amber, and the scene is darker and bluer than the golden light in refs 3/4. That is preview
lighting and the stand-in glass material, not geometry, but WP3/WP7 should aim warmer.

Gaps (the renders use preview materials, so part of this is up to WP3):
- Surface richness: the references have painted brick texture with soot, weathering and
  colour variation; the preview brick is a clean procedural pattern. The real look depends on
  the shared `M_*` texture sets and the vertex AO.
- Density: the references pack the streets with trees, signs with text, hanging baskets,
  bunting, street lamps, bins, cars and people. None of that is in this kit (WP5 props,
  TextMeshPro signs in Unity). Bare, the streets look emptier than the references.
- Roofscape clutter: the references show dormers, roof lights, aerials and satellite dishes;
  the kit has none.
- Ref 4's pub has a big illuminated sign and a terrace of tables and umbrellas; The Crown has
  the sign board, bracket and garden, but no tables, umbrellas or sign text.
- Not checked in Unity URP with real materials and the Day/Dusk bake.

## Known gaps and follow-ups

- No props: beer-garden tables and umbrellas, hanging baskets, the pub's hanging sign board
  graphic, satellite dishes, bins, street lamps (WP5).
- No sign text or shop names: `M_Signage` boards are blank, sized for TextMeshPro in Unity.
- No dormers, roof lights or back-garden walls between terrace backs; the back yards are open.
- No interior cards behind the glass; the glass material needs the warm interior and the
  dusk emission mask (spec) for lit windows.
- No lightmap UV2 (use Unity's generator).
- Wall corners are not bevelled; edges use stone quoins, chamfered sills and steps, bevelled
  bands, piers and chimney stacks instead.
- Station, police station with stables and stadium kits are the next WP4 items (Production
  Plan) and are not in this delivery.
- Nothing has been looked at in the Unity editor or on a device.
- No files were downloaded; nothing added to `Asset_Sources.md`.

## Triangle counts

Bounds include overhangs (eaves, chimney caps, sills, awnings), so they exceed the nominal
plot; the plot is the width in the name by 9 m for houses and shops.

| Module | Size W x D x H (m) | LOD0 | LOD1 | LOD2 | Budget | OK |
| --- | --- | ---: | ---: | ---: | --- | --- |
| `Terrace_2S_W4_Bay` | 4.1 x 9.9 x 10.3 | 1821 | 661 | 97 | 3000/1000/250 | yes |
| `Terrace_2S_W4_Plain` | 4.1 x 9.6 x 10.3 | 1539 | 559 | 85 | 3000/1000/250 | yes |
| `Terrace_2S_W4_Render` | 4.1 x 9.6 x 10.3 | 1487 | 539 | 85 | 3000/1000/250 | yes |
| `Terrace_2S_W5_Bay` | 5.1 x 10.0 x 10.3 | 1937 | 679 | 97 | 3000/1000/250 | yes |
| `Terrace_2S_W5_Corner_Bay_L` | 5.5 x 10.0 x 10.3 | 2739 | 891 | 115 | 8000/2500/600 | yes |
| `Terrace_2S_W5_Corner_Bay_R` | 5.5 x 10.0 x 10.3 | 2739 | 891 | 115 | 8000/2500/600 | yes |
| `Terrace_2S_W5_Corner_L` | 5.5 x 9.6 x 10.3 | 2363 | 781 | 103 | 8000/2500/600 | yes |
| `Terrace_2S_W5_Corner_R` | 5.5 x 9.6 x 10.3 | 2363 | 781 | 103 | 8000/2500/600 | yes |
| `Terrace_2S_W5_End_L` | 5.5 x 9.6 x 10.3 | 1947 | 683 | 101 | 3000/1000/250 | yes |
| `Terrace_2S_W5_End_R` | 5.5 x 9.6 x 10.3 | 1947 | 683 | 101 | 3000/1000/250 | yes |
| `Terrace_2S_W5_Plain` | 5.1 x 9.6 x 10.3 | 1601 | 569 | 85 | 3000/1000/250 | yes |
| `Terrace_2S_W5_Render` | 5.1 x 9.6 x 10.3 | 1549 | 549 | 85 | 3000/1000/250 | yes |
| `Terrace_2S_W6_Bay` | 6.1 x 10.0 x 10.3 | 2023 | 687 | 97 | 3000/1000/250 | yes |
| `Terrace_2S_W6_Plain` | 6.1 x 9.6 x 10.3 | 1741 | 585 | 85 | 3000/1000/250 | yes |
| `Terrace_2S_W6_Render` | 6.1 x 9.6 x 10.3 | 1665 | 561 | 85 | 3000/1000/250 | yes |
| `Terrace_3S_W4_Bay` | 4.1 x 9.9 x 13.3 | 2111 | 767 | 109 | 3000/1000/250 | yes |
| `Terrace_3S_W4_Plain` | 4.1 x 9.6 x 13.3 | 1817 | 665 | 97 | 3000/1000/250 | yes |
| `Terrace_3S_W4_Render` | 4.1 x 9.6 x 13.3 | 1741 | 633 | 97 | 3000/1000/250 | yes |
| `Terrace_3S_W5_Bay` | 5.1 x 10.0 x 13.3 | 2227 | 785 | 109 | 3000/1000/250 | yes |
| `Terrace_3S_W5_Corner_Bay_L` | 5.5 x 10.0 x 13.3 | 3253 | 1065 | 135 | 8000/2500/600 | yes |
| `Terrace_3S_W5_Corner_Bay_R` | 5.5 x 10.0 x 13.3 | 3253 | 1065 | 135 | 8000/2500/600 | yes |
| `Terrace_3S_W5_Corner_L` | 5.5 x 9.6 x 13.3 | 2845 | 955 | 123 | 8000/2500/600 | yes |
| `Terrace_3S_W5_Corner_R` | 5.5 x 9.6 x 13.3 | 2845 | 955 | 123 | 8000/2500/600 | yes |
| `Terrace_3S_W5_End_L` | 5.5 x 9.6 x 13.3 | 2317 | 823 | 117 | 3000/1000/250 | yes |
| `Terrace_3S_W5_End_R` | 5.5 x 9.6 x 13.3 | 2317 | 823 | 117 | 3000/1000/250 | yes |
| `Terrace_3S_W5_Plain` | 5.1 x 9.6 x 13.3 | 1879 | 675 | 97 | 3000/1000/250 | yes |
| `Terrace_3S_W5_Render` | 5.1 x 9.6 x 13.3 | 1803 | 643 | 97 | 3000/1000/250 | yes |
| `Terrace_3S_W6_Bay` | 6.1 x 10.0 x 13.3 | 2367 | 801 | 109 | 3000/1000/250 | yes |
| `Terrace_3S_W6_Plain` | 6.1 x 9.6 x 13.3 | 2073 | 699 | 97 | 3000/1000/250 | yes |
| `Terrace_3S_W6_Render` | 6.1 x 9.6 x 13.3 | 1961 | 661 | 97 | 3000/1000/250 | yes |
| `Shop_Classic_W5` | 5.0 x 10.5 x 3.9 | 542 | 260 | 24 | 3000/1000/250 | yes |
| `Shop_Classic_W6` | 6.0 x 10.5 x 3.9 | 598 | 270 | 24 | 3000/1000/250 | yes |
| `Shop_Pentice_W5` | 5.0 x 10.0 x 3.9 | 564 | 250 | 22 | 3000/1000/250 | yes |
| `Shop_Pentice_W6` | 6.0 x 10.0 x 3.9 | 608 | 254 | 22 | 3000/1000/250 | yes |
| `Shop_Takeaway_W5` | 5.0 x 10.2 x 3.9 | 346 | 176 | 22 | 3000/1000/250 | yes |
| `Shop_Takeaway_W6` | 6.0 x 10.2 x 3.9 | 346 | 176 | 22 | 3000/1000/250 | yes |
| `Shop_TwinDoor_W5` | 5.0 x 9.4 x 3.9 | 464 | 254 | 22 | 3000/1000/250 | yes |
| `Shop_TwinDoor_W6` | 6.0 x 9.4 x 3.9 | 490 | 264 | 22 | 3000/1000/250 | yes |
| `Upper_1F_W5_Brick` | 5.1 x 9.6 x 10.9 | 1067 | 377 | 63 | 3000/1000/250 | yes |
| `Upper_1F_W5_Parapet` | 5.1 x 9.5 x 10.8 | 1099 | 389 | 77 | 3000/1000/250 | yes |
| `Upper_1F_W5_Render` | 5.1 x 9.6 x 10.9 | 1043 | 365 | 63 | 3000/1000/250 | yes |
| `Upper_1F_W6_Brick` | 6.1 x 9.6 x 10.9 | 1203 | 409 | 67 | 3000/1000/250 | yes |
| `Upper_1F_W6_Parapet` | 6.1 x 9.5 x 10.8 | 1245 | 421 | 81 | 3000/1000/250 | yes |
| `Upper_1F_W6_Render` | 6.1 x 9.6 x 10.9 | 1167 | 391 | 67 | 3000/1000/250 | yes |
| `Upper_2F_W5_Brick` | 5.1 x 9.6 x 13.9 | 1329 | 483 | 75 | 3000/1000/250 | yes |
| `Upper_2F_W5_Parapet` | 5.1 x 9.5 x 13.8 | 1381 | 495 | 89 | 3000/1000/250 | yes |
| `Upper_2F_W5_Render` | 5.1 x 9.6 x 13.9 | 1281 | 459 | 75 | 3000/1000/250 | yes |
| `Upper_2F_W6_Brick` | 6.1 x 9.6 x 13.9 | 1565 | 547 | 83 | 3000/1000/250 | yes |
| `Upper_2F_W6_Parapet` | 6.1 x 9.5 x 13.8 | 1637 | 559 | 97 | 3000/1000/250 | yes |
| `Upper_2F_W6_Render` | 6.1 x 9.6 x 13.9 | 1493 | 511 | 83 | 3000/1000/250 | yes |
| `CornerFlats_3S_L` | 10.4 x 11.6 x 14.2 | 4901 | 1719 | 188 | 8000/2500/600 | yes |
| `CornerFlats_3S_R` | 10.4 x 11.6 x 14.2 | 4901 | 1719 | 188 | 8000/2500/600 | yes |
| `CornerFlats_4S_L` | 10.4 x 11.6 x 17.2 | 6219 | 2035 | 224 | 8000/2500/600 | yes |
| `CornerFlats_4S_R` | 10.4 x 11.6 x 17.2 | 6219 | 2035 | 224 | 8000/2500/600 | yes |
| `Pub_TheCrown` | 20.7 x 12.2 x 12.6 | 6468 | 2358 | 218 | 8000/2500/600 | yes |
| `HQ_SupportersClub` | 15.0 x 23.6 x 11.5 | 5788 | 1746 | 334 | 8000/2500/600 | yes |
| `CornerShop_Chippy_L` | 11.6 x 10.6 x 11.8 | 3342 | 1258 | 140 | 8000/2500/600 | yes |
| `CornerShop_Chippy_R` | 11.6 x 10.6 x 11.8 | 3342 | 1258 | 140 | 8000/2500/600 | yes |
