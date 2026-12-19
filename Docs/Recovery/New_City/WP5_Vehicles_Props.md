# WP5: vehicles and street props (Harbourne)

Status 12 Dec 2026. Built headless in Blender 5.3.1 from scripts; nothing downloaded. Not committed.

**19 Dec, WP5b, vehicles only** (MODELS lane): all vehicles were rebuilt to police_ref_1..6, a new SUV body was added, and all 27 vehicle FBX passed the isolated Unity import check with 0 problems. See [WP5b vehicles quality pass](#wp5b-vehicles-quality-pass-19-dec). The WP5b street furniture belongs to city-props and is not covered here. There is still no Play-mode check and no Android/iOS device check.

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
- `unity/NewCityVehiclePropLods.cs`: now installed as `Assets/Scripts/Editor/NewCity/NewCityVehiclePropLods.cs` (see Gaps 1).
- `vehicles_sheet.py`: the WP5b vehicle review sheet (police_ref_1/2 beside the Unity renders).
- `HCVerifyWP5b.cs.txt`: a copy of the WP5b isolated Unity check.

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
- **WP5b additions:**
  - **Row 4:** `tape` narrowed to 4 cells to make room for `roofid_a` (`H21`, cells 12-13) and `roofid_b` (`H47`, cells 14-15). These are the roof numbers for the air-support view.
  - **Cell (14,1):** `glass_grad`, a tinted glass gradient with a dark bottom and a sky reflection band at the top. Glass UVs are mapped over the window height.
  - **Quarter swatches in cells (15,1), (14,2) and (15,2).** The atlas was full, so each of these cells holds 4 swatches:
    - glass and glass_light, which fixes the glass swatch bleed;
    - yellowp, skyblue, orangep, teal, beige, purple, darkblue, vanwhite and lime;
    - `arch`, a dark plastic for the wheel-arch trims.

## Vehicles (`Assets/NewCity/Art/Models/Vehicles/`)

Budget is 6000 / 2000 / 500 tris. Every vehicle is within it.

| FBX | LOD0 | LOD1 | LOD2 | Notes |
|---|---|---|---|---|
| PoliceVan | 3131 | 1669 | 373 | Sprinter-like. Battenburg, POLICE, bigger roof bar, roof ID `H21`, rear chevrons |
| PoliceRiotVan | 4007 | 1901 | 373 | Window guards (flat strips at LOD1), push bar, windscreen guard, roof rails, roof ID `H47` |
| PoliceCar | 2974 | 1664 | 384 | Estate in police livery, bigger roof bar, roof ID `H21`, tailgate |
| PoliceWaterCannon | 3495 | 1933 | 375 | 8 m navy truck, cannon turret, lockers, ladder, roof ID `H47` |
| Car_Hatchback_Red / _Blue / _Silver / _Orange / _White / _Yellow | 2590 | 1380 | 360 | |
| Car_Saloon_Black / _Grey / _Maroon / _Blue / _White | 2754 | 1452 | 340 | |
| Car_Estate_Silver / _Green / _Red / _Teal | 2820 | 1494 | 336 | Tailgate |
| **Car_SUV_Silver / _Black / _Blue** (new, WP5b) | 2890 | 1572 | 338 | Taller estate loft, 4.55 m long, roof rails, tailgate, `Point_ExitSide` |
| Van_Panel_White / _Silver / _Blue | 2941 | 1427 | 325 | Civilian panel van, sliding door, `Point_Driver` |
| Taxi_Cab | 2802 | 1484 | 370 | Black cab. Rear doors are rear-hinged. TAXI sign light |
| Bus_SingleDeck | 2612 | 1308 | 300 | 11 m. Red pillars, destination board. **No door children** |

These are the counts measured in Unity by the WP5b isolated check, so they include the shared door and light children.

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

## WP5b vehicles quality pass (19 Dec)

**Scope.** This pass covers vehicles only. The producer split WP5b on 19 Dec: street furniture (barriers, bins, benches, signs, shelters, phone boxes) stays with city-props, and `props.py` was not changed here.

**What changed.** It started from city-props' uncommitted script changes in `livery.py`, `vehicles.py` and `vspecs.py`, which were rebuilt and checked unchanged:
- **Glass:** the tinted glass gradient (atlas region `glass_grad`) on every window, with side and end windows mapped over their height.
- **Arch trims:** dark trims round every wheel arch (`arch_lips`), 9 segments at LOD0 and 5 at LOD1, so the wheels read from the RTS camera.
- **Lamps:** head and tail lamp lenses are now part of the body mesh for LOD0 and LOD1 (`end_patch`), and they remain separate `Light_*` children as well.
- **Police:** bigger roof light bars, and roof IDs `H21` (van, car) and `H47` (riot van, water cannon) for the air view.
- **Colours:** 7 civilian car paints in total. The hatchback has 6 colours, the saloon 5 and the estate 4. There is also a civilian panel van in White, Silver and Blue.
- **Atlas:** the glass-swatch fix and the quarter swatches (see [Livery atlas](#livery-atlas-m_livery_police)).

**Added in this pass:**
- **`Car_SUV` in Silver, Black and Blue** (`vspecs.py`). This is the taller, shorter loft of the estate, with roof rails and a tailgate. The hatchback, saloon, estate, taxi and bus that were asked for already existed. They now come in the new colours.
- **Riot van LOD1 budget fix** (`vehicles.py`, `window_bars`). At LOD1 the window guards are flat outward strips on the same outer faces, 2 tris instead of 8 per bar. This brings LOD1 from 2111 down to 1901, under the 2000 limit. LOD0 is unchanged.

**Rules kept:**
- Upgrades are in place, with the same FBX names, the same pivots and the same `.meta` GUIDs.
- The pivot of every existing vehicle was compared with the committed model: the LOD0 bottom, centre and size match. The roof bars make the police vehicles up to 0.04 m taller.
- All vehicle bodies share the one `M_Livery_Police` atlas material. Lights stay on `M_Emissive_Lights`.

**Isolated Unity check** (HCVerify, Unity 6000.0.80f1 + URP 17.0.4, batch mode; the main editor was not touched). It checked the 27 vehicle FBX with the installed `NewCityAssetPostprocessor` and `NewCityVehiclePropLods`. **Result: 0 problems.**

| Check | Result |
|---|---|
| LODGroup | One per vehicle, 3 LODs. Civilian 0.35/0.12/0.03; police 0.35/0.05/0.015 |
| Tris | All within 6000/2000/500, as in the table above |
| Body material | Every body LOD uses only `M_Livery_Police` |
| `Light_*` | All on `M_Emissive_Lights`: 4 per car, 5 on the taxi, 10 per police vehicle |
| Children | Door, tailgate, slide-door and Point children present, as listed below |
| Pivots | The 16 existing vehicles match the committed models. The SUV, new colours and panel vans have no earlier model to compare |
| `.meta` | The open main editor had already made metas for the 16 new FBX, so no GUIDs were copied from HCVerify |

- **Evidence.** The log is in `Artifacts/NewCity/Art/vehicles/unity_import_check.txt`.
- **Renders:**
  - `unity_street_game.png`: 60 m game camera;
  - `unity_close.png`: police line-up;
  - `unity_air_roofids.png`: top view showing the roof IDs;
  - `unity_cars_close.png`: civilian colours and the SUV.
- **Review sheet.** `Artifacts/NewCity/Art/vehicles/review_sheet.png` has police_ref_1 (top left) and police_ref_2 (middle left) beside the renders.
- **Test scene.** The renders use a plain test road. Its pavement quads show flat blue because the pavement texture is missing in the HCVerify copy. That is a test-scene artefact, not a vehicle problem.

**Look against the refs:**
- The white Battenburg vans and car, the navy water cannon, the roof bars and the yellow/red rear chevrons read at the game camera, as in ref 1/2.
- The roof IDs read upright from the air.
- The civilian paints are brighter than the refs' parked cars. That is a possible tuning item for the dressing pass, not changed here.

**Not done:**
- No Play-mode check: doors, light toggles and LOD switching are untested in the city scenes.
- No Android/iOS device check.
- The bus still has no door children.

**Isolated-project upkeep (HCVerify).** HCVerify is a temp-folder scratch project. While this check ran, temp cleanup had emptied the URP package, and the manifest had been replaced by Unity's default manifest without URP. I restored URP 17.0.4 from the editor's built-in packages, put it back in the manifest and copied the missing `HC_LitMetaPass.hlsl`. City-props uses the same project (`HCVerifyWP5bProps.cs`), so its checks need the same state.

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
| Bus_Stop, Phone_Box | 202 / 536 | 180 / 116 | WP5b: Bus_Stop gained a red roof fascia and a kerb plinth (see below) |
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

1. **The LOD script is installed now** (`Assets/Scripts/Editor/NewCity/NewCityVehiclePropLods.cs`). The WP5b isolated check ran it on all vehicles: shared children land in LOD0/LOD1 and the screen sizes match the table below. The notes that follow describe the original staging decision.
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
3. **Unity checks.** *19 Dec:* the vehicles have passed the isolated import check (see WP5b). There is still no Play-mode or device check. Original 12 Dec note:
   - At the time of writing, the open editor had not imported the FBX. There are no `.meta` files in Models/Vehicles or Models/Props yet.
   - No check has confirmed that import, material remap, LOD groups, door rotations or light toggles work in Unity or in Play mode.
   - There is no Android or iOS device check.
   - The door angles and pivots are verified only in Blender.
4. **Missing children.** `Bus_SingleDeck` has no doors. The water cannon has no exit points. The hatchback, saloon and taxi have no Point_* empties.
5. **`Asset_Sources.md` was not changed.** WP5 made no downloads. The atlas is generated by script with Blender's built-in font.
6. **The riot van is the heaviest vehicle.** After WP5b it is 4007/1901/373 tris. The bigger bar and the roof ID had pushed LOD1 to 2111, and the flat LOD1 guards brought it back under 2000.

## WP5b street furniture (19 Dec)

Scope: the street-furniture half of the WP5b quality pass. The vehicles half (new livery atlas cells, SUV, rebuilt vehicle FBX) belongs to the vehicles lane and is reported separately. This pass touched `props.py` and the prop FBX only. `vehicles.py`, `livery.py` and `vspecs.py` were not edited by this lane after the split. Nothing is committed.

### What changed

| FBX | LOD0 | LOD1 | Materials | Notes |
|---|---|---|---|---|
| Barrier_Crowd_Banner (new) | 280 | 96 | Galvanised + Livery | `Barrier_Crowd` with a red/white stripe panel on both faces. These are the stadium-apron barriers in police_ref_1. Same pivot, 2.3 m pitch and interlock as `Barrier_Crowd`, so the three barrier types mix in one line |
| Sign_NoEntry (new) | 138 | 70 | Galvanised + Livery | 2.45 m pole, 0.64 m red disc with a white bar |
| Sign_Warning (new) | 51 | 39 | Galvanised + Livery | Red-bordered triangle with a black "!" (crowd / pedestrians ahead) |
| Sign_StreetName (new) | 52 | 52 | Livery | Low two-post plate, white face, black border, dark band. **No lettering**: the atlas has no free cell for a street name |
| Sign_Police_Notice (new) | 28 | 28 | Livery | Free-standing A-frame incident board: navy POLICE header (the existing `police_navy` region) over a hi-vis body with a black band. For cordons and road closures |
| Bin_Wheelie (new) | 124 | 66 | Livery | 240 l wheelie bin: green body, black lid, handle and wheels at the back |
| Bollard_Steel (new) | 168 | 28 | Galvanised + Wood_Paint | Brushed-steel pedestrian-zone bollard with two white bands (the bands use the existing bollard convention, `M_Wood_Paint` tinted) |
| Bus_Stop (upgraded in place) | 202 | 180 | 4, unchanged | Red roof fascia on the front and sides, so the shelter reads from the RTS camera, plus a kerb plinth at LOD0. A first build put the plinth on `M_Concrete` (a 5th slot); it was moved to `M_Metal_Galvanised` so the slot count stays at 4 |

Unchanged geometry: Barrier_Crowd, Barrier_Crowd_Police, Bench, Bin, Bollard, Phone_Box (536, already near its 600 cap), Post_Box, the lamps and the rest. All 33 props were re-exported from the current script. Cordon_Tape and the police plates pick up the WP5b atlas layout: the tape region is now 4 cells wide, and the vehicles lane rebuilt `T_Livery_Police_*`.

All new graphics use swatches or existing regions of `M_Livery_Police`. No new texture, material or shader was added. Six of the seven new props use only `M_Livery_Police` plus at most `M_Metal_Galvanised` (Bollard_Steel uses Galvanised + Wood_Paint), so they batch with the cones, tape and police vehicles.

Rebuild: `blender.exe -b --factory-startup --python Tools/Blender/NewCity/props/build_props.py` (all) or `-- <names>`. The tri log is `Artifacts/NewCity/Art/props/tri_counts_props.txt`; it has 33 lines, all within budget.

### Isolated Unity check (props only)

Unity 6000.0.80f1 in batch mode in the separate HCVerify URP project, not the main project or editor. The method is `HCVerifyWP5bProps.Run` (reference copy `Tools/Blender/NewCity/props/HCVerifyWP5bProps.cs.txt`; its own script, separate from the vehicles lane's `HCVerifyWP5b`). It opens no saved scene. Output is in `Artifacts/NewCity/Art/props/wp5b_unity_check/unity_props_check.txt`.

- **33 files checked, 0 problems.** There were no compile, import or shader errors.
- Every prop has importer scale 1, root scale 1, one LODGroup with 2 LODs, and Unity triangles within the kind budget (crowd 300/100, street 600/200, big 1200/400).
- Only library materials from `Assets/NewCity/Art/Materials/` are used, and vertex colour is present.
- **Pivots:** every prop that exists at HEAD matches its committed model (LOD0 min y, centre x/z). Bus_Stop is 3.52 → 3.53 m wide from the fascia lip; its pivot is unchanged.
- The run was delayed twice because the shared HCVerify project was busy:
  - first, its `Packages/manifest.json` had lost URP; the vehicles lane restored it;
  - then the vehicles lane's own batch run had the project open.

Not covered: the main project's dressed scenes, the LOD cross-fade, lighting bakes and any device. Nothing here is a device validation.

### Review sheet

`Artifacts/NewCity/Art/props/props_review_sheet.png` (built by `Tools/Blender/NewCity/props/props_sheet.py`). Rows, left | right:

| Row | Left | Right |
|---|---|---|
| 1 | police_ref_1 | Unity game-angle view |
| 2 | ref_1 stadium barriers | Unity apron close-up |
| 3 | police_ref_3 barrier line | Unity north pavement |
| 4 | Unity south pavement | Unity game view, LOD1 forced |

The separate renders are in `wp5b_unity_check/`. The ground is a plain URP Lit plane, because the library ground materials render with wrong colours in the preview scene (the known preview-ground issue). This is a check sheet, not a dressed scene.

### Honest comparison with the refs

- **Closer:**
  - The striped banner barrier mixes with the plain and POLICE barriers, which gives the ref-1 apron look.
  - The incident board, cones and no-entry sign give police cordons street dressing.
  - Wheelie bins, steel bollards and the red-fascia shelter add UK street variety that reads at the game camera.
- **Still short of the refs:**
  - The refs pack barriers far denser, in long runs and pens. That is a dressing and density job for the scene lane, not a model gap.
  - The ref barriers carry sponsor or club print. Ours are plain red/white stripes, because there is no free atlas cell for printed graphics.
  - The street name plate has no lettering (same reason).
  - Phone_Box was left at 536/116 because it is already near its cap.
