# WP5: vehicles and street props (Harbourne)

Status 12 Dec 2026. Built headless in Blender 5.3.1 from scripts; nothing downloaded. Not committed.
No Unity import check, Play-mode check or device check has been done for these assets (see Gaps).

## Rebuild

Run from the repository root, with `B = D:/Tools/Blender/blender-5.3.1-windows-x64/blender.exe`:

| What | Command |
|---|---|
| All vehicles (+ atlas if missing) | `B -b --factory-startup --python Tools/Blender/NewCity/props/build_vehicles.py` |
| Some vehicles, force the atlas | `... build_vehicles.py -- PoliceVan PoliceCar --livery` |
| All props / some props | `B -b --factory-startup --python Tools/Blender/NewCity/props/build_props.py [-- Cone Bench]` |
| Review renders | `B -b --factory-startup --python Tools/Blender/NewCity/props/render_review.py [-- --shots street_game_day,lod_compare]` |

Scripts in `Tools/Blender/NewCity/props/`:
- `plib.py`: mesh builder, AO bake, FBX export.
- `livery.py` / `build_livery.py`: police atlas.
- `vehicles.py`: loft builder, doors, lights, LODs.
- `vspecs.py`: one spec per vehicle.
- `props.py`: all props.
- `render_review.py`.
- `unity/NewCityVehiclePropLods.cs`: staged, not installed (see Gaps 1).

Every run deletes the old FBX and writes it again. Unity re-imports it, and the `.meta` GUIDs stay.

## Conventions

These follow `Art_Kit_Spec.md` and match WP4.

**Units, axes and pivots**
- 1 unit = 1 m.
- Export settings: FBX "Apply Transform", -Z forward, Y up, flat shading, sharp edges at 40°.
- **Vehicles** face Unity **+Z**, and +X is the right-hand side. The pivot is at ground level, at the centre of the footprint.
- **Props** face Unity **-Z**, with the pivot at bottom centre.

**Hierarchy**
- The root is `<Name>`, with children `<Name>_LOD0`, `<Name>_LOD1` and, for vehicles only, `<Name>_LOD2`.
- Door, light and cannon children sit directly under the root, beside the LOD nodes. LOD0 and LOD1 share them.
- LOD2 has the doors and lights merged in, closed. It has no separate children.

**Vertex colour `Col`**
- RGB is the tint and A is the baked AO.
- The library prop materials use `_VertexTint`/`_VertexAO` = 1, and `M_Emissive_Lights` uses `_EmissionVertexTint` = 1.
- So a single light material shows blue, red, amber, warm or white lamps.

**Materials**
- Only spec slot names are used, and all of them exist in `Assets/NewCity/Art/Materials/`.
- Vehicles use two slots only: `M_Livery_Police` and `M_Emissive_Lights`.
- Props use `M_Metal_Dark`, `M_Metal_Galvanised`, `M_Wood_Paint`, `M_Concrete`, `M_Fabric_Awning`, `M_Signage`, `M_Stone_Trim`, `M_Grass`, `M_Window_Glass`, `M_Emissive_Lights`, and `M_Livery_Police` (for the POLICE tent, the barrier plate and the tape).

## Livery atlas (`M_Livery_Police`)

The atlas files are `Assets/NewCity/Art/Textures/Livery/T_Livery_Police_BaseColor.png` and `T_Livery_Police_Mask.png`. Both are 2048x1024 and are already referenced by `M_Livery_Police.mat`.

The atlas is a grid of 128 px cells. The exact cells are in `REG`/`SW` in `livery.py`.
- **Rows 6-7:** Battenburg strip (yellow/blue checks; `band_rows` 2 for vans, 1 for the PoliceCar).
- **Row 5:** `POLICE` (blue on white) and `police_mir` (mirrored, for bonnets).
- **Row 4:** `police_navy` (for the water cannon) and police tape.
- **Rows 2-3:** chevrons, TAXI, grille, wheel rims (alloy and steel), bus destination `12 TOWN CENTRE`, front plate.
- **Rows 0-1:** rear plate and 28 flat swatches:
  - Paints: white, silver, black, red, blue, green, grey, navy, cream, busred, maroon.
  - Finishes: yellow, pblue, hivis, orange, refl_white.
  - Lenses: lens_red, lens_clear, lens_blue, lens_amber.
  - Others: chrome, rubber, plastic, under, interior, darkgrey, glass, glass_light.
- **Mask:** R = metallic, G = AO, A = smoothness.
- **Text:** rendered with Blender's built-in font only. No system or third-party font is used.
- **Civilian colours:** each colour is a separate FBX, built from atlas swatches, so it does not depend on vertex tint.

## Vehicles (`Assets/NewCity/Art/Models/Vehicles/`)

Budget is 6000 / 2000 / 500 tris. Every vehicle is within it.

| FBX | LOD0 | LOD1 | LOD2 | Notes |
|---|---|---|---|---|
| PoliceVan | 2929 | 1531 | 371 | Sprinter-like. Battenburg, POLICE, roof bar, rear chevrons |
| PoliceRiotVan | 3805 | 1973 | 371 | Window guards, push bar, windscreen guard, roof rails |
| PoliceCar | 2772 | 1526 | 382 | Estate in police livery, roof bar, tailgate |
| PoliceWaterCannon | 3293 | 1795 | 373 | 8 m navy truck, cannon turret, lockers, ladder |
| Car_Hatchback_Red / _Blue / _Silver | 2414 | 1268 | 360 | |
| Car_Saloon_Black / _Grey / _Maroon | 2578 | 1340 | 340 | |
| Car_Estate_Silver / _Green | 2644 | 1382 | 336 | Tailgate |
| Taxi_Cab | 2626 | 1372 | 370 | Black cab. Rear doors are rear-hinged. TAXI sign light |
| Bus_SingleDeck | 2436 | 1196 | 300 | 11 m. Red pillars, destination board. **No door children** |

LOD0 and LOD1 include the shared door and light children. The full log is in `Artifacts/NewCity/Art/props/tri_counts_vehicles.txt`.

### Named children for the police code

Rotations are Unity local rotations from the closed pose. The pivot sits on the hinge.

| Child | On | Open motion |
|---|---|---|
| `Door_FrontLeft` | all but bus | Y **+70°** |
| `Door_FrontRight` | all but bus | Y **-70°** |
| `Door_RearLeft` / `Door_RearRight` | cars, PoliceCar | Y +70° / -70° (front-hinged) |
| `Door_RearLeft` / `Door_RearRight` | Taxi_Cab | Y **-70° / +70°** (rear-hinged) |
| `Door_RearLeft` / `Door_RearRight` | PoliceVan, PoliceRiotVan | Y **+100° / -100°** (barn doors, hinged at the outer edges) |
| `Door_SlideLeft` | PoliceVan, PoliceRiotVan | Translate: first 0.07 m outward (local -X), then 0.95 m rearward (local -Z) |
| `Door_Tailgate` | PoliceCar, Car_Estate_* | X **+95°** (hinged at the top edge) |
| `Cannon_Turret` | PoliceWaterCannon | Yaw about local Y |
| `Cannon_Nozzle` (child of turret) | PoliceWaterCannon | Pitch about local X; **negative raises** the jet |
| `Cannon_Muzzle` (empty, child of nozzle) | PoliceWaterCannon | Spawn point for the water effect, pointing along +Z |

The door rotations were checked with the same pivots and angles converted to Blender, in `police_doors_open.png`.

**Lights.** Each light is a separate mesh on `M_Emissive_Lights`. Its origin is at the lamp centre, so a point light can be spawned there.
- Police vehicles have `Light_BlueBar_L/R` (roof bar), `Light_BlueGrille_L/R` and `Light_BlueRear_L/R`.
- All vehicles have `Light_Head_L/R` and `Light_Tail_L/R`.
- The taxi has `Light_TaxiSign`.
- To flash a light, toggle its renderer, or scale `_EmissionColor` through a MaterialPropertyBlock. The colour comes from vertex colour.

**Points.** These are empties:
- `Point_ExitRear` and `Point_ExitSide` on the vans and the PoliceCar. On Car_Estate_* there is only `Point_ExitSide`.
- `Point_Driver` on the vans.
- The water cannon has no Point_* empties.

## Props (`Assets/NewCity/Art/Models/Props/`)

Budgets: street prop 600/200, crowd barrier and Heras fence 300/100, big items (turnstile, tent, bus stop, market stall) 1200/400. LOD1 is followed by a cull. Every prop is within its budget. The log is in `tri_counts_props.txt`.

| FBX | LOD0 | LOD1 | Children / notes |
|---|---|---|---|
| Barrier_Crowd | 256 | 80 | Interlocking steel barrier: hooks on one end, eyes on the other. Pitch 2.3 m |
| Barrier_Crowd_Police | 268 | 92 | The same barrier with a POLICE plate |
| Cone | 218 | 64 | |
| Cordon_Post | 194 | 116 | |
| Cordon_Tape | 12 | 4 | The pivot is at the tape start, and the tape runs along local +X for 1 m. Scale X to the distance between posts |
| Fence_Heras | 300 | 96 | Mesh panel on concrete feet |
| Turnstile | 250 | 192 | `Turnstile_Rotor` rotates about local Y |
| Police_Tent | 172 | 52 | Blue gazebo with a POLICE valance and a table |
| Lamp_Victorian | 320 | 92 | `Light_Lamp` (warm) at the lantern centre |
| Lamp_Modern | 112 | 50 | `Light_Lamp` under the head |
| Traffic_Light | 250 | 124 | `Light_Red`, `Light_Amber`, `Light_Green` |
| Belisha_Beacon | 275 | 139 | `Light_Beacon` (amber globe) |
| Bin, Bench, Bollard, Post_Box | 250 / 176 / 188 / 238 | 40 / 128 / 40 / 86 | |
| Bus_Stop, Phone_Box | 162 / 536 | 150 / 116 | |
| Railings, Planter, Bike_Rack | 202 / 114 / 180 | 76 / 30 / 72 | |
| Cafe_TableSet, Cafe_Parasol, Picnic_Bench | 330 / 66 / 144 | 176 / 28 / 108 | |
| Market_Stall, A_Board | 312 / 44 | 196 / 44 | Striped awning, produce crates |

## Review renders (`Artifacts/NewCity/Art/props/`)

The renders use Eevee and AgX. Each one re-imports the exported FBX, so it shows what Unity will receive. A 1.8 m hi-vis figure stands in for scale.

| File | Shows |
|---|---|
| `vehicles_close.png` | All vehicle types, close 3/4 view |
| `police_doors_open.png` | Dusk. Van, car and taxi doors open with the documented pivots; blue light spill |
| `lod_compare.png` | PoliceVan, PoliceCar and hatchback at LOD0, LOD1 and LOD2 |
| `props_close.png`, `props_police_close.png` | All props, close 3/4 view |
| `street_game_day.png`, `street_game_dusk.png` | Game camera (50° pitch, 35° FOV, 60 m). Police vehicles at LOD1, civilians at LOD2, props at LOD1, as the LOD script would pick them |

### What the renders show

These are compared with `Sources/December_09_References/police_ref_1.jpg` and `police_ref_3.jpg`.

**What matches**
- UK van and estate shapes at true scale. A van is about 2.65 m tall next to the 1.8 m figure.
- Battenburg sides and rear chevrons that can still be read at 60 m. Blue roof bars, and blue spill at dusk.
- Grey interlocking crowd barriers, a POLICE gazebo, cones, a red phone box, post box and bus.
- The scene reads as a British street at the game camera.

**Where the renders fall short of the references**
- The concept art exaggerates the livery. It has taller check bands and large glowing light bars, and it is painterly and saturated.
- These models use a realistic band about 0.6 m tall. From the 60 m top-down camera the vans read mostly as **white roofs**, with a thin check band and chevrons.
- To read better from above, add large black roof ID numbers (UK air-support markings) and a larger roof light bar. This is a cheap follow-up through the atlas and `lightbar_*`.
- The models have flat low-poly shading. There is no texture detail beyond the atlas and the WP3 tiling materials.
- In the Blender review the glass is opaque and dark. In Unity it uses `M_Window_Glass`.

## Gaps and decisions for the manager

1. **The LOD script is staged, not installed.**
   - **What goes wrong without it.** Unity's automatic LOD group ignores the shared `Door_*`/`Light_*`/`Cannon_*`/`Turnstile_Rotor` children, so they are always drawn: doubled over LOD2 and never culled. `NewCityAssetPostprocessor` would also give 2-LOD props a cull at 0.12, so benches, bins, bollards, cones and barriers would **disappear at the 60 m game camera**.
   - **The staged fix.** `Tools/Blender/NewCity/props/unity/NewCityVehiclePropLods.cs` puts the shared children in LOD0 and LOD1 and sets the screen sizes below. It runs after the WP3 postprocessor.
   - **Checked so far.** It compiles cleanly with csc against the Assembly-CSharp-Editor references. It has not been run in Unity.
   - **Why it is not installed.** I did not add it because a new model postprocessor makes Unity re-import every FBX once (about 660 files) in the open editor.
   - **To install,** copy it to `Assets/Scripts/Editor/NewCity/` when that re-import is convenient.
2. **LOD screen sizes (decision).**

   | Group | LOD0 → LOD1 | LOD1 → LOD2 | Cull |
   |---|---|---|---|
   | Civilian vehicles | 0.35 | 0.12 | 0.03 (spec) |
   | Police vehicles | 0.35 | 0.05 | 0.015 |
   | Props | 0.12 | – | 0.015 (LOD1 → cull) |

   - Police vehicles keep LOD1 to 0.05 so that their doors and lights stay live at the game camera. A 4.6 m car at 60 m is about 0.12.
   - With 35° FOV, LOD0 is seen only in close-ups: a van at under about 27 m.
   - These sizes do not account for mobile `lodBias`.
3. **No Unity checks.**
   - At the time of writing, the open editor had not imported the FBX. There are no `.meta` files in Models/Vehicles or Models/Props yet.
   - No check has confirmed that import, material remap, LOD groups, door rotations or light toggles work in Unity or in Play mode.
   - There is no Android or iOS device check.
   - The door angles and pivots are verified only in Blender.
4. **Missing children.** `Bus_SingleDeck` has no doors. The water cannon has no exit points. The hatchback, saloon and taxi have no Point_* empties.
5. **`Asset_Sources.md` was not changed.** WP5 made no downloads. The atlas is generated by script with Blender's built-in font.
6. **The riot van is the heaviest vehicle.** It is 3805/1973/371 tris, inside the budget but close to the LOD1 limit because of the window guards.
