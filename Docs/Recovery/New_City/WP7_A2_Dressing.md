# WP7: A2 Stadium Quarter dressing (12 December 2026)

The manager session asked for this: dress A2 with the WP4 building kit, WP3 materials and WP5
vehicles/props, keep CityPoints/routes/NavMesh valid, light Day and Matchday Dusk, and capture
the police_ref_3 and police_ref_4 framings.

All evidence comes from **editor Play mode** (Unity 6000.0.80f1, High tier). **No Android/iOS
device claim.** No save data was read or written. The old city and old gameplay code are unchanged.

## How it is built

`build:A2` is the bridge command (or menu *Hooligan > New City > Build area*). It rebuilds A2 from
`NewCityLayouts.StadiumQuarter` with the dressing switched on (`NewCityBuilder.DressedAreas`).
The other areas stay plain greybox.

- **Visual-only dressing over unchanged footprints.** Every greybox block keeps its collider.
  Only its renderer is removed, and kit models are placed on top of it. Kit models, vehicles
  and props carry no colliders.
  - The NavMesh is rebaked from exactly the same footprints, so CityPoints, bays, barrier
    lines and the four crowd routes stay where the gameplay expects them.
  - The NavMesh is 816 verts / 384 tris, the same as the greybox build.
  - Area labels, point markers and route ribbons are hidden in dressed areas.
- **Buildings** (`Dresser.Row`): 382 kit modules on the 1:1 footprints.
  - Terrace rows use runs of 3-6 of one variant (Plain/Bay/Render, 2S/3S by storeys), with
    Corner/Corner_Bay modules at block corners and End modules on free ends. The middle
    modules are stretched by at most a few percent to fill the exact footprint.
  - Shop rows are WM S, SM2 W, SM3 W, East edge and Pub row S. Each has a Shop_* ground
    floor with Upper_* storeys, and CornerFlats/CornerShop_Chippy ends on long rows.
  - Courtyards get 1-4 trees.
- **The Firm Pub** is `Pub_TheCrown` on the pub footprint. It is renamed by a signboard
  ("THE FIRM PUB", dark board, cream letters) over the ground-floor frontage, with cafe
  tables and parasols beside it.
- **Stadium ("greybox-plus", no stadium kit exists).** The four stands are built from metric
  boxes. Each stand has:
  - a brick back wall and plinth, a glazed concourse band and an upper band;
  - a raked red seating deck facing the pitch, a front wall, and a dark roof over 72 % of
    the depth;
  - red fascias.

  Around the stands:
  - A "RIVERSIDE STADIUM" red board on the Main Stand.
  - Red "RFC" banners on the Main Stand and the West Stand.
  - Signs over the Main, East (away) and North gates, plus turnstiles at the gate turnstile
    points.
  - Four floodlight towers: 36 m masts with tilted emissive heads aimed at the centre spot.
- **Police:**
  - PoliceVan in each of the four lay-by bays, with cones between them.
  - Riot van and water cannon on Station Road, and police cars on Station Road and Stadium
    Road.
  - A van at the North Gate, and a Police_Tent at the fan-zone guard post.
  - The blue bars are the WP5 `Light_Blue*` children on `M_Emissive_Lights`.
- **Steel barriers:**
  - `Barrier_Crowd` lines, with every third piece `Barrier_Crowd_Police`, on the three
    BarrierLine points (fan-zone split, Stadium Road, away pen).
  - Plain `Barrier_Crowd` lines along the fan-zone south edge and the Main Stand front.
  - Heras fencing replaces the away-pen greybox fences.
- **Street furniture:**
  - 74 Victorian lamps, about every 26 m on both pavements and 1 m behind the kerb. They
    are skipped on roads, buildings and zones.
  - A bin next to every third lamp.
  - Kerbs along every road, split at crossings.
  - Market stalls, picnic benches, planters, bus stop, phone box and post box.
  - 32 trees in total.
  - Parked cars on Dock Street and Riverside Road, a taxi and a bus.
- **Materials:** greybox materials map onto the WP3 library (asphalt, pavement, concrete,
  grass, brick red/brown, stone trim, galvanised/dark metal, painted wood). Boxes that get a
  textured material are rebuilt with metric UVs and white vertex colours, because HC_Lit
  multiplies by vertex colour.

## Lighting and post (per preset, on one scene)

A2 holds both presets, so lighting is realtime, plus per-preset baked pieces:

| | Day | Matchday Dusk |
|---|---|---|
| Sun / ambient / fog | realtime, from `Lighting_Day` | realtime, from `Lighting_MatchdayDusk` |
| `_HC_Wetness` (WP3 shader global) | 0 | 0.7 (wet sheen on roads and pavements) |
| Window glass emission (runtime copy of `M_Window_Glass`) | 0.35 (as authored) | x2.4/0.35, warm lit windows |
| Lamp light pools (74 additive quads, `HM_LightPool.shader`, no per-object light limit) | hidden | shown |
| Reflection probe | baked cubemap `Reflection_Day.exr` | baked cubemap `Reflection_MatchdayDusk.exr` |
| Post volume (existing WP1 volumes) | Neutral tonemap, bloom 0.25 | Neutral tonemap, bloom 0.6, vignette |

`CityPresetSwitch` sits on the A2 root. `CityLightingManager.Apply` drives it, and it swaps all
of the above on a preset change.

## Kit orientation finding (affects anyone placing WP4/WP5 models)

Placing the models at the origin in Unity (bridge `dump-kit:<names>`) shows that every WP4
building and WP5 vehicle imports **turned 180 degrees from its doc convention**:

| Model | Bounds at the origin |
|---|---|
| Terrace_2S_W5_Plain | x -5..0, z -9.1..0.45 |
| Pub_TheCrown | x -20.6..0.1, z -11.6..0.6 |
| PoliceVan | headlights at z -2.94 |

The bounds show that building facades face +Z and extend along -X, and that vehicles face -Z.
`Dresser.Place` adds 180 degrees to every kit model, so layout code can keep using the
documented conventions (building facade -Z, modules along +X; vehicles +Z). The likely cause
is the Blender FBX axis setting in `Tools/Blender/NewCity`. Either fix it there and re-export,
or keep the +180. Do not do both.

## Evidence

- `Artifacts/NewCity/build-report.txt`:
  - "dressing: 382 kit building modules, 28 vehicles, 251 props (74 lamps), 32 trees";
  - "reflection cubemaps day=baked dusk=baked";
  - navmesh 816 verts / 384 tris;
  - 26 points, 4 crowd routes.
- `Artifacts/NewCity/a2-dressed-captures.txt`: A2 loads in 2.4 s including fades, with
  2555 renderers and 661 LOD groups. The preset switch is present and the glass is swapped.
- **Captures** in `Artifacts/NewCity/Captures/`: `A2_dressed_{ref3|ref4|pub|bays}_{day|dusk}_{2400x1080|1672x941}.png`
  (16 images, reference camera yaw 45 / FOV 35 / pitch about 50).

  | Framing | Focus | Distance | Shows |
  |---|---|---|---|
  | ref3 | (6, 4) | 60 m | Main Stand frontage and fan zone |
  | ref4 | (74, 8) | 45 m | East Gate and away pen |
  | pub | (-64, 72) | 50 m | The Firm Pub and Gate Street |
  | bays | (-28, -30) | 55 m | Police vans in the lay-by and Riverside Road |
- `Artifacts/NewCity/newcity-checks.txt`: **PASS 71/0** (2026-12-12 03:04, re-run on the dressed A2; the area load, point/route/NavMesh, bay and barrier checks are unchanged from the greybox).

## Gaps vs the client references (honest)

- **No people.** The references are dominated by fans, police lines and horses; this pass is
  environment only. The ref3/ref4 framings therefore read as large empty paved areas (the fan
  zone is 76 x 28 m and the away pen 36 x 14 m by design). The character display-scale
  decision from `Camera_Match.md` is still open.
- **No lightmap bake.** Two presets share one scene, so shadows and ambient are realtime. There
  is no baked GI/AO, and contact shadows under cars, kerbs and walls are weaker than in the
  references. A per-preset lightmap bake (two lightmap sets) is the next lighting step if the
  look needs it.
- **Stadium is greybox-plus.** The stands are bevel-free boxes with a raked seat block and
  roof. There are no seat rows, stair gangways, roof trusses or corner infills. A real stadium
  kit (WP6) is still needed for close shots.
- **Trees are procedural placeholders** (a cylinder and three spheres). Neither the WP4 nor the
  WP5 kit contains trees, and Kenney placeholders were not needed.
- **Dusk lamp pools are additive decals,** not real lights, so they do not light walls or
  vehicles. The floodlight heads are emissive only and the pitch is not lit by them.
- **Signage is Unity TextMesh** (the legacy runtime font). It is readable at reference distance
  but not a designed font. "RFC" is a placeholder club mark.
- **Captures are editor renders.** Performance of 2555 renderers and 661 LOD groups is not
  measured on a device. **No Android/iOS validation.**
