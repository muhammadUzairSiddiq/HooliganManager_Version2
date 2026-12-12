# WP4c: Harbourne railway station and police station kits

Session city-buildings, 12 Dec 2026. Same contract as the building and stadium kits
(`WP4_Building_Kit.md`, `WP4b_Stadium_Kit.md`, `Art_Kit_Spec.md`):
- spec material slot names only;
- `<Name>_LOD0/1/2` children;
- metric UVs;
- vertex colour RGB = tint, A = baked AO.

Layout source: `City_Layout_Design.md` sections A3 (Civic Square: police station, van bays,
custody yard, stables with 4 horses, briefing room window) and A4 (Railway Station Yard:
Victorian station with a clock tower, 2 platforms at grade, level crossing on Station Road).
There is no bridge and no footbridge. Every route between the forecourt, the platforms and
Station Road is at ground level, via platform ramps and the level crossing.

## Status

| Item | State | Evidence |
| --- | --- | --- |
| 11 station FBX + 5 police station FBX | exported | `Assets/NewCity/Art/Models/Station/`, `.../PoliceStation/` |
| Triangle budgets | 16 of 16 within the spec budgets | `Artifacts/NewCity/Art/station/tri_report.json`, `.../policestation/tri_report.json`, table below |
| Review renders from the exported FBX | done, reviewed | `Artifacts/NewCity/Art/station/*.png`, `.../policestation/*.png` |
| Unity import | `.meta` files generated for all 16 FBX; no import errors in Editor.log | editor not driven by this session |
| Look in Unity with the real materials, LOD Groups, lighting | **not checked** | needs the shared `M_*` materials (WP3) |
| Device performance | **not checked** | no Android/iOS run; the numbers below are triangle and slot counts only |

## Modules

### Railway station (`Assets/NewCity/Art/Models/Station/`)

| Module | What it is |
| --- | --- |
| `Station_Building` | Victorian red-brick station, 30 x 11 m. 2-storey centre block (hipped slate roof, keystone sash windows, stone bands, quoins) with a 15 m clock tower over the entrance: four clock faces (`M_Signage`, 0-1 UVs for a dial texture), a steep slate pyramid roof and a finial. Single-storey wings either side. Glazed entrance canopy on cast-iron columns with a saw-tooth valance and a green fascia board for "HARBOURNE" (`M_Signage`, 0-1 UVs). On the platform side, the door openings start at platform height (0.9 m) because platform 1 butts against this wall. |
| `Station_Platform_W10` | 10 m platform, 5 m deep, 0.9 m high. Brick faces, stone coping on the track edge, yellow safety line. Back edge at local Z 0, track edge at Z 5. |
| `Station_PlatformRamp` / `_R` | 6 m ramp from the platform end down to the ground, with a green handrail. `_R` is the mirror for the other end, so the yellow line and handrail stay on the correct side. |
| `Station_PlatformCanopy_W10` | 10 m canopy bay on two cast-iron columns with spandrel brackets, slate lower slopes, a patent-glazing upper strip, saw-tooth valances on both edges and two hanging lamps. It stands on the platform top. |
| `Station_NameBoard` | Green "HARBOURNE" board on two posts, both faces `M_Signage` with 0-1 UVs |
| `Station_RailStraight_10m` | Standard-gauge track: ballast strip, concrete sleepers, profiled rails. Rail top 0.18 m above the ground. |
| `Station_RailCurve_R60_15deg` | 60 m radius, 15 degree curve turning to the left (+Z when it starts along +X). For a right turn, lay it from the other end. |
| `Station_BufferStop` | Red buffer beam with two buffers, struts and a red tail lamp, on 4 m of track |
| `Station_LevelCrossing` | Two-track crossing, 10 m road across the tracks: concrete deck level with the rails (flangeways open), asphalt ramps, stop lines, barrier posts, and four wig-wag signals (red lamps and an amber lamp on `M_Emissive_Lights`, white sign plate) facing the road traffic |
| `Station_CrossingBarrierArm` | 5.6 m red and white boom with three red lamps and a counterweight. It is a separate module so Unity can rotate it up and down. Pivot = hinge. |

### Police station (`Assets/NewCity/Art/Models/PoliceStation/`)

| Module | What it is |
| --- | --- |
| `PoliceStation_Main` | Harbourne Police Station, 24 x 12 m, 3 storeys. Rusticated stone ground floor, red brick above, stone bands, quoins, cornice, parapet with a central pediment, hipped slate roof, three chimneys, and a flagpole with a navy flag. Front: navy double door with a pilaster surround and steps, a navy **POLICE** board above it (`M_Signage`, 0-1 UVs for the lettering), and **two blue lamps** on brackets (blue `M_Emissive_Lights`). Rear (yard side): **briefing room** window band (four tall windows side by side), custody door with a steel canopy and a navy sign, simple office windows above. |
| `PoliceStation_YardWall_W10` | 2.6 m custody yard wall: brick, stone coping, piers and an anti-climb roller bar, 10 m |
| `PoliceStation_YardGate` | 10 m yard entrance: brick piers with lamps, a 6.2 m steel vehicle gate on a floor track, a pedestrian gate and a sign plate |
| `PoliceStation_VanBays` | Steel canopy over **6 van bays** (3.6 m each, 8 m deep): mono-pitch roof, navy fascia with a yellow line, yellow bay lines, wheel stops, downlights |
| `PoliceStation_Stables` | Mounted-unit stable block, 16 x 6.5 m. **4 stalls** with Dutch doors: lower leaf shut, top leaf open onto a dark stall with straw. Also a tack room door, a slate lean-to canopy on timber posts, a gabled slate roof with a louvred cupola and weathervane, **hay bales**, **saddle racks with saddles and bridles**, a water trough and a stone mounting block. |

Material slots used (all from the spec, no new ones):
- `M_Brick_Red`, `M_Brick_Brown`, `M_Stone_Trim`, `M_Roof_Slate`, `M_Wood_Paint`, `M_Metal_Dark`
  (cast iron), `M_Metal_Galvanised` (canopies, gates, patent glazing), `M_Window_Glass`;
- `M_Concrete` (sleepers, platform-side slabs, yard), `M_Pavement` (platform tops), `M_Asphalt`
  (crossing approaches), `M_Brick_Painted` (barrier, buffer, paint lines), `M_Fabric_Awning`
  (hay, flag), `M_Signage`, `M_Emissive_Lights`.

Colours that are not in a material come from vertex colour, as in the other kits:
- green railway paint, navy police paint and blue lamp light;
- red/white barrier bands, red crossing and tail lamps, amber lamp;
- straw and leather.
The Unity materials must therefore multiply albedo, and emission for `M_Emissive_Lights`, by
vertex RGB. Otherwise the blue lamp and the red crossing lamps come out warm white. The review
renders do this multiply (`render_wp4c.py`, `tint_lights`).

## Mobile cost

None of these steps changes what the renders show.

- **Shared materials only.** Every module uses the town's spec slots, with no per-asset
  textures or new materials. The SRP Batcher can batch them with the terraces and the stadium.
  Text and dials go on `M_Signage` faces with 0-1 UVs (one atlas or TextMeshPro).
- **Fewer triangles in the landmarks.** The station building and police station fit the spec's
  "Corner / pub building" row (8,000 / 2,500 / 600):
  - Hidden geometry is not built: the clock tower's sides and back below the centre block's
    eaves, and its back corner quoins inside the roof.
  - Quoin blocks have no top or bottom faces (2.5 cm deep, never visible): 10 instead of 18
    triangles per course.
  - Clock dials have 12 sides and cast-iron columns 6.
  - Effect: the station building went from 10,951 to 7,937 triangles at LOD0, the police
    station from 8,258 to 7,586.
- **No transparent roofs.** Platform canopy and entrance canopy glazing is opaque
  `M_Metal_Galvanised` with a pale blue tint. It reads as patent glazing, adds no transparent
  overdraw, and never lights up like the windows do at dusk.
- **Fewer draw calls far away.** The police station's LOD2 (under 12 % of the screen) drops the
  blue lamps, custody canopy and flag: 6 slots instead of 10.
- **Fewer draw calls.** Every slot is one draw call per instance (column in the table).
  Rails, platforms, canopies and yard walls repeat many times, so mark them static (static
  batching) or combine them per area. 19 rail pieces then cost 2 draw calls instead of 38.
- **Small next to the area budget.** The whole review station yard at LOD0 is about 15k
  triangles; the police block with its yard is about 11k. The area budget is 400k (High) or
  200k (Medium).

## Placing it in Unity

Unity axes. The buildings' fronts face **-Z**, and their pivot is the **front-left bottom
corner at ground level**. Rail pieces: the pivot is on the track centreline at the start, the
track runs along **+X**, and the rail top is 0.18 m above the ground.

**Station (A4)**, relative to `Station_Building` at (0, 0, 0). The forecourt is at -Z and the
railway behind at +Z.
- Platform 1: `Station_Platform_W10` at X = -10, 0, 10, 20, 30, Z = 11, rotation 0 (back
  against the building, track edge at Z 16). `Station_PlatformRamp` at (40, 0, 11),
  `Station_PlatformRamp_R` at (-10, 0, 11).
- Track 1 centreline Z = 17.45, track 2 Z = 21.45 (4 m apart). Rail pieces at (X, 0, 17.45)
  every 10 m.
- Platform 2: the same modules rotated Y 180, at X = 0, 10, 20, 30, 40, Z = 27.9 (track edge
  at Z 22.9). Ramps: `Station_PlatformRamp` (-10, 0, 27.9) and `_R` (40, 0, 27.9), both rotated
  Y 180.
- Canopies: on platform 1 at the platform pivots with Y = 0.9; on platform 2 the same, rotated
  Y 180. Name boards at Y 0.9: (34, 0.9, 14.6) rotated Y 180 and (6, 0.9, 24.3).
- Level crossing on Station Road: `Station_LevelCrossing` at (-30, 0, 17.45). Road X -30..-20,
  running along Z. Its two tracks line up with tracks 1 and 2.
  - Barrier arms: (-30.7, 1.0, 14.45) rotation 0, and (-19.3, 1.0, 24.45) rotation Y 180, each
    closing the left-hand lane of its approach.
  - To raise an arm, rotate it about its local Z axis by about 85 degrees.
- Buffer stop: track 2 ends at X 54, `Station_BufferStop` at (54, 0, 21.45) rotated Y 180.
- Curve: track 1 continues at X 60 with `Station_RailCurve_R60_15deg` at (60, 0, 17.45).

**Police station (A3)**, relative to `PoliceStation_Main` at (0, 0, 0). Civic Square is at
-Z and the walled yard behind, X -10..30, Z 12..42.
- `PoliceStation_YardGate` at (-10, 0, 12), rotation 0. Vans leave towards the square.
  `PoliceStation_YardWall_W10` at (24, 0, 12) closes the other side.
- Side walls:
  - X = 30, rotation Y -90, pivots Z 12 / 22 / 32;
  - X = -10, rotation Y +90, pivots Z 22 / 32 / 42.
- Back wall: Z = 42, rotation Y 180, pivots X 0 / 10 / 20 / 30.
- `PoliceStation_VanBays` at (-1.8, 0, 33.3), rotation 0: against the back wall, open towards
  the building.
- `PoliceStation_Stables` at (22.9, 0, 31), rotation Y +90: doors face the yard (-X), hay at
  the south end.
- `CityPoint` markers to author: custody door (rear, X 3.0..4.4), briefing room window
  (X 15.4..20.7), the 6 van bays, the 4 stalls, the yard gate.

## LOD advice

The station building is 31 m wide and the police station 24 m. At the default 60 m camera
both are LOD0 with the spec's 0.35 / 0.12 / 0.03 transitions. Each landmark appears once per
area, and LOD0 is the full-quality version within the corner budget, so keep the spec values
on the High tier. LOD1 keeps the silhouette, roofs, chimneys, windows and bands
(`lod_compare_*.png`) but loses the quoin relief and sash bars. On the Medium tier,
`QualitySettings.lodBias` 0.5 shows LOD1 from the game camera and keeps LOD0 for close-ups.
Rails, platforms and walls follow the spec values. Name board and barrier arm have LOD0/LOD1
only (spec "street prop": culled after LOD1).

## How to rebuild

From the project root (Blender 5.3.1 headless, a few seconds for the build). The kit imports
`kitlib.py`, `parts.py` and `modules.py` from `Tools/Blender/NewCity/buildings/`.

```
"D:/Tools/Blender/blender-5.3.1-windows-x64/blender.exe" -b --factory-startup --python Tools/Blender/NewCity/station_police/build_wp4c.py
"D:/Tools/Blender/blender-5.3.1-windows-x64/blender.exe" -b --factory-startup --python Tools/Blender/NewCity/station_police/render_wp4c.py
```

Options:
- build: `-- --only Station_Building,PoliceStation_Stables`, `--out DIR`, `--no-ao`;
- render: `-- --shots station_game_day,police_rear`, `--fbx DIR`, `--out DIR`, `--res`, `--samples`.

## Review renders

| File | Shows |
| --- | --- |
| `station/station_game_day.png`, `station_game_dusk.png` | Game camera (50 degree pitch, 35 degree FOV, about 60 m) over the forecourt: building, platforms, canopies, tracks, level crossing |
| `station/station_overview.png` | The whole station yard at LOD1 |
| `station/platforms_close.png` | Along the platforms: canopies, columns, valances, name board, ramps, building's platform side |
| `station/crossing_close.png` | Level crossing: deck, barriers down, wig-wags, stop lines |
| `station/tower_close.png` | Clock tower and entrance canopy from the forecourt |
| `station/sheet_station.png`, `lod_compare_station.png` | All station modules; LOD0/1/2 of the three buildings |
| `policestation/police_game_day.png`, `police_game_dusk.png` | Game camera over the station into the yard |
| `policestation/police_front_close.png` | Front: POLICE board, blue lamps, pediment, flag |
| `policestation/police_rear.png` | Yard side: briefing room window, custody door and canopy, gate |
| `policestation/police_yard_close.png` | Van bays and stables |
| `policestation/sheet_policestation.png`, `lod_compare_policestation.png` | All police modules; LOD comparison (same image as the station one) |

### Honest comparison with the brief and the area design

Matches:
- **Station (A4).** Reads as a Victorian English market-town station from the game camera: red brick, slate hipped roofs,
  stone quoins and bands, and a clock tower visible over the whole yard (the A4 landmark). It
  has a glazed entrance canopy on the forecourt, two platforms with cast-iron canopies and
  valances, ramps instead of a footbridge, and a UK half-barrier level crossing with wig-wags
  (red lamps visible at dusk).
- **Police station (A3).** Reads as a civic building, the tallest block around the square,
  with the classic blue lamps, a POLICE board, pediment and flag. The yard behind has all the
  items A3 asks for: 6 van bays, custody door, briefing room window band, stable block with 4
  stalls, plus hay, tack and a trough.
- Both kits use the town's slots and vertex colours, so they match the terraces and the
  stadium in the same scene.

Gaps:
- No text or graphics yet: "HARBOURNE" boards and fascia, clock dials (a flat white face with
  hands), the POLICE board lettering and the custody sign are blank `M_Signage` faces with
  0-1 UVs for Unity.
- Preview materials only. In the review the patent glazing is a pale opaque strip.
- The dusk shots show lit windows, but the station canopies and police yard have no lamp light
  pools. Those need Unity lights or baked lighting.
- No train, taxi rank, cafe, horses, police vehicles, town hall or bus station. These are
  other work packages (vehicles, characters, the A3 square).
- The station building's platform-side "doors" are tall glazed openings starting at
  platform level, not modelled doors. They read as doors from the platform but have no leaves.
- The level crossing deck is flat concrete; no rubber panels or road markings beyond the stop
  lines.
- Not checked in Unity with real materials or on a device. Unity generated the `.meta` files
  (all 16 FBX imported); Editor.log has no lines about them, so no import errors were seen.
- No files were downloaded; nothing was added to `Asset_Sources.md`.

## Triangles, budgets and draw calls

| Module | Bounds W x D x H (m) | LOD0 | LOD1 | LOD2 | Budget | Draw calls (slots, LOD0) | OK |
| --- | --- | ---: | ---: | ---: | --- | ---: | --- |
| `Station_BufferStop` | 5.0 x 3.4 x 1.5 | 252 | 156 | 78 | 1500/500/120 | 4 | yes |
| `Station_Building` | 31.0 x 15.7 x 21.3 | 7937 | 2267 | 448 | 8000/2500/600 | 9 | yes |
| `Station_CrossingBarrierArm` | 6.3 x 0.2 x 0.3 | 106 | 106 | - | 600/200/cull | 3 | yes |
| `Station_LevelCrossing` | 14.1 x 12.8 x 3.2 | 646 | 354 | 214 | 3000/1000/250 | 6 | yes |
| `Station_NameBoard` | 3.2 x 0.1 x 2.6 | 34 | 34 | - | 600/200/cull | 2 | yes |
| `Station_PlatformCanopy_W10` | 10.0 x 5.2 x 4.7 | 366 | 182 | 72 | 3000/1000/250 | 5 | yes |
| `Station_PlatformRamp` | 6.1 x 5.0 x 1.9 | 46 | 46 | 4 | 1500/500/120 | 4 | yes |
| `Station_PlatformRamp_R` | 6.1 x 5.0 x 1.9 | 46 | 46 | 4 | 1500/500/120 | 4 | yes |
| `Station_Platform_W10` | 10.0 x 5.0 x 0.9 | 14 | 14 | 10 | 1500/500/120 | 4 | yes |
| `Station_RailCurve_R60_15deg` | 16.0 x 5.4 x 0.2 | 696 | 132 | 42 | 1500/500/120 | 2 | yes |
| `Station_RailStraight_10m` | 10.0 x 3.4 x 0.2 | 136 | 44 | 14 | 1500/500/120 | 2 | yes |
| `PoliceStation_Main` | 24.6 x 14.1 x 18.4 | 7586 | 2374 | 325 | 8000/2500/600 | 10 | yes |
| `PoliceStation_Stables` | 18.8 x 8.4 x 8.4 | 788 | 494 | 108 | 8000/2500/600 | 9 | yes |
| `PoliceStation_VanBays` | 22.0 x 8.9 x 4.8 | 300 | 180 | 138 | 3000/1000/250 | 4 | yes |
| `PoliceStation_YardGate` | 10.1 x 0.8 x 3.4 | 840 | 288 | 70 | 3000/1000/250 | 6 | yes |
| `PoliceStation_YardWall_W10` | 10.1 x 0.7 x 3.1 | 150 | 66 | 22 | 1500/500/120 | 3 | yes |

## Addendum 12 Dec: police dog and regional train (WP10 open items)

Both models are built and checked in an isolated Unity copy (method at the end of this section). They are not placed in a scene, not driven by game code, and not checked on a device. Nothing is committed.

| File | What | LOD0 / LOD1 / LOD2 tris | Budget |
| --- | --- | ---: | --- |
| `Assets/NewCity/Art/Characters/Police_Dog.fbx` | German Shepherd police dog: Generic rig, 6 clips, harness and hi-vis vest | 2604 / 928 / 298 | 4000 (brief) / 1300 / 400 |
| `Assets/NewCity/Art/Models/PoliceExtra/Train_Regional_2Car.fbx` | 2-car regional diesel unit for the A4 platforms | 3778 / 1398 / 368 | 12000 / 4000 / 1000 (two vehicles at 6000 / 2000 / 500) |

**Scripts** (Blender 5.3, `blender.exe -b --factory-startup --python <script>`), all in `Tools/Blender/NewCity/police_extra/`:
- `dog.py`
- `train.py`
- `render_police_extra.py` (review renders)
- `HCVerifyPE.cs.txt` (copy of the Unity batch check)

**Review renders** are in `Artifacts/NewCity/Art/police_extra/`:
- `train_game_day`, `train_close`, `train_lods`;
- `dog_poses`: every clip plus the three LODs;
- `dog_gait`: walk, gallop and bark frame strips, side view;
- `tri_report.json`;
- the Unity check outputs, prefixed `unity_`.

### Police dog

- **Why it is in `Characters/`, not `Models/PoliceExtra/`:** it is a rigged character like `Police_Horse`, with one `M_Character` slot (vertex colour). The `Models/` import postprocessor only remaps materials from `Art/Materials/`, which has no `M_Character`, so it would log a warning on every import.
- **Modelling:** my own procedural model, with no download. The CC0 Quaternius animal pack that has a dog was not on disk, and the farm pack only has a pug.
  - The body, legs, tail and jaw are lofted rings.
  - Black saddle, tan legs, black muzzle and erect ears.
  - Black harness straps and a hi-vis vest with a reflective lower edge.
  - About 0.68 m at the withers and 1.45 m from nose to tail.
- **Rig:** 25 bones:
  - Root and Body;
  - Pelvis, Spine, Chest, Neck, Head and Jaw;
  - Tail1-3;
  - per leg: UpperArm, Forearm and FPaw (front), or Thigh, Shin, Hock and HPaw (hind).

  Up to 4 weights per vertex. The top of each leg follows the pelvis or chest, so a swinging thigh does not show through the rump.
- **Orientation and pivot:** faces Unity +Z, with the pivot on the ground under the body.
- **`Point_LeadClip`:** an empty on the Spine bone, at the harness ring on the back. It is the dog end of the handler's lead. There is no lead mesh: a LineRenderer from the handler's hand is cheaper.

Clips (30 fps, every clip loops, in place, no root motion; the script moves the dog):

| Clip | Length | Use |
| --- | --- | --- |
| `Dog_Idle` | 2.0 s | standing, panting, slow tail wag |
| `Dog_Alert` | 2.0 s | head up, scanning, tail raised (dog line holding a gap) |
| `Dog_Walk` | 0.6 s | lateral walk, authored for 1.4 m/s (handler walking) |
| `Dog_Trot` | 0.4 s | diagonal trot, about 3.5 m/s (handler running) |
| `Dog_Run` | 0.4 s | rotary gallop with spine flex, about 7 m/s (off the lead, chasing) |
| `Dog_Bark` | 1.0 s | braced stance, two barks per loop, jaw opens 32 degrees (holding a suspect) |

**Limits:**
- No foot IK. A paw can lift a few centimetres at the ends of a stride.
- No sit, lie or bite clips.
- The vest has no "POLICE" text: vertex colour cannot carry text. A small decal or TextMeshPro patch would add it.

### Regional train

- **Layout:** two identical driving cars back to back, each with a 23 m body. 47.6 m over the couplers, 2.74 m wide (2.84 m at the door step boards), 3.97 m to the roof (4.22 m at the exhaust stack).
- **Running gear:** wheels sit on the 0.18 m rail top on standard gauge. Two bogies per car, with axleboxes, springs and an underframe with equipment boxes and a fuel tank.
- **Livery:** generic regional; no real operator's colours or marks.
  - Maroon body, cream stripe and doors, black window band with glazing.
  - Yellow cab fronts with a wrap-round windscreen and a destination blind ("12 TOWN CENTRE", the bus strip of the atlas).
  - Grey roof with vents and an exhaust stack.
- **Materials:** `M_Livery_Police` (plain atlas swatches only; vertex tint is off on that material, so the colour comes from the swatch) and `M_Emissive_Lights` (head and tail lamps). That is 2 draw calls.
  - The brief said "M_Livery not police". No other livery material exists, so the train uses the police atlas's plain paint, glass, rubber and chrome swatches and none of the checks or POLICE text.
- **Pivot:** on the track centreline at ground level, at the coupling between the cars. The unit runs along the X axis and is symmetric, so either direction works.
  - In the WP4c layout's own coordinates: track 1 along platform 1 at `(15, 0, 17.45)`, spanning X -8.8 to 38.8; track 2 along platform 2 at `(25, 0, 21.45)`, which stops short of the buffer stop at X 54.
  - Read the orientation finding below before placing anything.
- **Platform fit:** the body side is 1.37 m from the track centre and the platform edge 1.45 m, so the gap is 8 cm. The floor is about 1.33 m above ground and the platform top 0.9 m. The canopies and step boards clear the platform (checked in `train_close`).

**Limits:**
- The doors are painted, not separate moving leaves.
- Both ends carry lit white headlamps and red tail lamps. There are no light children to switch.
- No interior: the glazing is dark and opaque.

### Unity import check (isolated batch project)

The main editor was left alone: city-framework is driving it.

**Setup:** the two FBX, the dog's `.meta`, `M_Character`, the livery textures and two station pieces were copied into a separate Unity 6000.0.80f1 URP project. That project uses the same shader, library materials and `NewCityAssetPostprocessor`. The batch method `HCVerifyPE.Run` opens no saved scene; it builds an unsaved empty scene for the previews.

**Train:**
- Scale 1, one LODGroup with 3 LODs at 0.35/0.12/0.03.
- Triangles 3778/1398/368, identical to Blender.
- Slots `M_Livery_Police` and `M_Emissive_Lights` from `Art/Materials`; vertex colour and lightmap UVs present.
- LOD0 bounds X -23.8..23.8, Y 0.19..4.22, Z -1.42..1.42: it runs along X and the wheels sit on the rail top.

**Dog:**
- Generic rig with 6 looping clips at the lengths in the table; 25 bones, 4 weights per vertex; `Point_LeadClip` present.
- One LODGroup with 3 LODs, triangles 2604/928/298, the slot is `Characters/Materials/M_Character.mat`.
- The head bone is at +0.45 Z at rest, so it faces +Z.
- Sampling each clip in Unity moves the bones as intended:

  | Clip | Front paw travel | Jaw | Tail |
  | --- | --- | --- | --- |
  | Walk | 0.25 m | | |
  | Trot | 0.51 m | | |
  | Run | 0.45 m | | |
  | Bark | | 32 degrees | |
  | Idle | | | wags 9 degrees |

**Result:** 0 problems.

**Previews** rendered in Unity with the real shader and materials:
- `unity_train.png` and `unity_train_close.png`: the livery, destination blind and lamps render.
- `unity_dog.png`: the dog is sampled from five clips (Idle, Alert, Walk, Trot, Run).

**Finding: the WP4c station pieces arrive rotated 180 degrees about Y compared with the "Placing it in Unity" notes above.** Measured in Unity at rotation 0:
- `Station_RailStraight_10m` spans X -10..0 (the notes say it runs along +X).
- `Station_Platform_W10` spans X -10..0 and Z -5..0, with the stone coping at Z -4.8 (the notes say back edge at Z 0, track edge at Z +5).

Laid out with the numbers as written, the platforms end up about 6.5 m from the tracks: `unity_train.png` shows this. Each piece is only turned, not mirrored. So the layout works if every A4 piece, and the train, is placed under one parent rotated Y 180, using the listed positions as local positions. Negating X and Z on every position gives the same result.

This was not checked for `Station_Building` or the police station pieces, which probably behave the same way. Whoever owns WP4c should confirm and correct the notes; the scene builder needs to know before laying out A4.

**Follow-ups (not mine):**
- The dog's LOD transitions are Unity's defaults (0.25/0.13/0.01), because the postprocessor only covers `Models/`. `NewCityCharacterSetup.cs` sets transitions for the other characters' prefabs, so the dog needs adding there, together with an Animator controller.
- In Unity, the FBX root and the armature child are both named `Police_Dog`. Clip paths are relative to the root, so this is harmless, but a lookup by name must take the child.
