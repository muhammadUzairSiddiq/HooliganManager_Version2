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
