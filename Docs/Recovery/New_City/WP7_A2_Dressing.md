# WP7: A2 Stadium Quarter dressing (12 December 2026)

> A3 and A4 are dressed in WP8 part 1: see `WP8_A3_A4_Dressing.md`.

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
  - Trees in courtyards and on wide pavements (45 after pass 2).
  - Parked cars on Dock Street and Riverside Road, a taxi and a bus.
- **Materials:** greybox materials map onto the WP3 library (asphalt, pavement, concrete,
  grass, brick red/brown, stone trim, galvanised/dark metal, painted wood). Boxes that get a
  textured material are rebuilt with metric UVs and white vertex colours, because HC_Lit
  multiplies by vertex colour.

## Pass 2: manager review fixes (12 December 2026)

The manager review found the first pass "far from refs". The fixes, in the review's order:

1. **Dusk read muddy brown.** The refs are golden hour: a warm low key light, cool blue
   shadows, saturated colour, wet glossy roads and blooming lights.
   - Removed the brown colour filter and the warm white balance.
   - Dusk ambient is now blue: sky (.42, .54, .82), equator (.52, .52, .62).
   - Fog is blue-lilac and pushed back to 130-430 m.
   - The sun is warmer and stronger: pitch 20, (1, .70, .44), x1.85.
   - Dusk post: SplitToning (blue shadows / warm highlights), contrast 24, saturation 30,
     exposure +0.28, bloom 1.1 at threshold 0.95.
   - At dusk, `CityPresetSwitch` raises lamp heads and police light bars (`M_Emissive_Lights`)
     x6 and floodlight heads x3, so they exceed the bloom threshold.
   - Wetness is 0.8.
   - **Lightmaps were not baked; SSAO is used instead.** The reasons:
     - Unity bakes only LOD0 into lightmaps. LOD1, the LOD players see at reference distance
       (WP4), would get probe lighting and pop against LOD0.
     - Two presets on one scene would need two swapped lightmap sets.
   - In their place, the High tier now has its own renderer, `NewCity_Renderer_High`, with an
     SSAO feature: intensity 1.4, radius 0.6 m, direct-lighting strength 0.3. It gives the
     contact darkening under cars, kerbs, barriers and walls.
   - The Medium tier (mobile) keeps the plain renderer.
2. **The camera showed one plaza.** The capture framings now match the refs' composition: a
   road junction with zebra crossings plus the stadium edge.
   - ref3 is The Firm Pub junction (Stadium Road x Gate Street) with the West Stand.
   - ref4 is the Main Stand / East Gate facade over the fan zone and Riverside Road.
   - Zebra crossings are generated on every arm of every junction (290 stripes in one mesh).
3. **The fan zone was empty.** It now has:
   - a barrier queue pen to the Main Gate, a holding pen, and a barrier line along the West
     Stand apron;
   - 10 more lamps with dusk pools, 13 more trees and more planters;
   - 9 red club flags in front of the Main Stand, and tighter benches and stalls;
   - two police vans inside the zone, plus a car on Riverside Road;
   - two vans and a car at the pub junction.
4. **Stadium kit:** `Assets/NewCity/Art/Models/Stadium/` did not exist when this pass ran, so
   the stands stay greybox-plus. Swap it in with `Dresser.Stand` once the stadium session
   delivers.

## Pass 3: stadium kit and first crowds (12 December 2026)

### Riverside Stadium kit (WP4b, commit e9dc89bc) replaces the greybox-plus stands

- **Stands.** `Dresser.KitStands` places 4 `Stadium_StandCorner` modules and 30
  `Stadium_StandBay_W10` bays on the original outline (x -42..82, z 22..112).
  - The kit's 24 m depth is scaled to 16 m. The greybox stand colliders, the pitch
    (92 x 58 m) and every CityPoint therefore stay as designed, and the rake gets steeper,
    which is closer to the refs.
  - Bays are stretched by at most about 3 % to fill each run.
  - Stand LOD Groups use the WP4b advice (0.9 / 0.15 / 0.03), so the game camera draws LOD1.
- **Gates.** These kit blocks sit 4.5-5 m in front of the facades:
  - `Gate_Main` at the Main Gate;
  - `Gate_East` at the away gate inside the pen;
  - `Gate_North` on the West Stand facade.

  The greybox gate pillars keep their colliders and lose their visuals. TextMesh boards read
  "MAIN GATE", "EAST GATE" and "NORTH GATE", and "RIVERSIDE STADIUM" sits on the dark name
  band of the Main Stand.
- **Crests and banners.** Three `CrestPanel`s (red face, gold "RFC") and seven
  `BannerHanger`s (`M_Fabric_Awning` recoloured club red, "RFC").
- **Floodlights and fence.** Four kit `Floodlight` masts aimed at the centre spot. Their lamp
  heads are `M_Emissive_Lights`, so the dusk preset drives them x6 into bloom. Kit
  `PerimeterFence_W10` runs along the north and east aprons.
- The kit imports turned 180 degrees like the other kits; `Dresser.Place` handles it.
- 71 stadium kit pieces in total.

### First crowds: visual, instanced idle

- **New runtime component `CityCrowd`** (`Assets/Scripts/NewCity/CityCrowd.cs`). It reuses
  the project's baked supporter poses (`Resources/FloreswaCrowd/Poses`, built by
  `NewCharacterCrowdBuilder` from the role character models and animations) and the
  `Hooligan/Supplied Instanced Supporter` kit-tint shader. The kits are home red, rival blue
  and police hi-vis yellow.
  - People are drawn with `Graphics.DrawMeshInstanced` in three phase cohorts per action.
  - There is no Animator, NavMeshAgent or collider per person. Old-city crowd code is
    untouched.
- **Groups** (465 people placed; area groups are capped by their grid):

  | Group | Kit and pose |
  |---|---|
  | Main Gate queue pen, fan zone, Main Gate forecourt, North Gate apron, West Stand apron, outside The Firm Pub | red home fans, cheering / clapping / rallying |
  | East Gate away pen (behind the Heras fence and barrier lines) | blue rivals, taunting |
  | Police lines: south of the away pen, along the fan-zone split, by the lay-by vans, two ranks across Stadium Road at the pub junction, by the fan-zone van, behind the North Gate barrier | hi-vis police, one held pose |
- **Display scale is 1.5x** at 55-60 m. `Camera_Match.md` measured the refs at about 1.7x.
  The zoom-dependent scale decision is still open; this value is a `CityCrowd` field.
- **Budget.**
  - A low-poly copy of the pose library (`Assets/NewCity/Dressing/Crowd/Poses_Low.asset`) is
    generated by the build. The simplifier stalls at about 770 vertices per person (from
    1,060), so it saves only about 27 %.
  - People in frame: ref3 122 (95k tris), ref4 194 (151k tris), bays 24 (19k tris). That is a
    quarter to well over a third of the High-tier 400k visible-triangle budget
    (`City_Layout_Design.md`) for the crowd alone.
  - The design budget also says only 120 animated characters on screen, with crowds beyond
    that as **instanced impostors**. Billboard impostors are the real fix and are not built yet.
  - Editor `UnityStats` reports 507-640k tris and 1.8-2.9k batches per frame. These figures
    sum all passes (shadow cascades, both capture sizes), so they are **not** comparable with
    the device budget and are not a device measurement.
  - The dressing is now flagged static-batching, which takes effect in device builds. The
    editor numbers did not change.

## Lighting and post (per preset, on one scene)

| | Day | Matchday Dusk |
|---|---|---|
| Sun / ambient / fog | realtime, `Lighting_Day` | realtime, `Lighting_MatchdayDusk` (golden hour, blue ambient) |
| `_HC_Wetness` (WP3 shader global) | 0 | 0.8 |
| Window glass (runtime copy of `M_Window_Glass`) | 0.35 (as authored) | 2.6, warm lit windows |
| Lamp heads, police light bars, floodlights (runtime copies) | x1 / x0.6 | x6 / x3 (bloom) |
| Lamp light pools (84 additive quads, `HM_LightPool.shader`) | hidden | shown |
| Reflection probe | baked `Reflection_Day.exr` | baked `Reflection_MatchdayDusk.exr` |
| SSAO (High tier only) | on | on |
| Post volume | Neutral, contrast 16, saturation 22, bloom 0.25 | Neutral, split toning, contrast 24, saturation 30, bloom 1.1, vignette |

`CityPresetSwitch` sits on the A2 root. `CityLightingManager.Apply` drives it on every preset
change.

## Kit orientation finding (affects anyone placing WP4/WP5 models)

Placing the models at the origin in Unity (bridge `dump-kit:<names>`) shows that every WP4
building and WP5 vehicle imports **turned 180 degrees from its doc convention**:

| Model | Bounds at the origin |
|---|---|
| Terrace_2S_W5_Plain | x -5..0, z -9.1..0.45 |
| Pub_TheCrown | x -20.6..0.1, z -11.6..0.6 |
| PoliceVan | headlights at z -2.94 |

`Dresser.Place` adds 180 degrees to every kit model, so layout code keeps the documented
conventions (building facade -Z, modules along +X; vehicles +Z). Either fix the Blender FBX axis
setting and re-export, or keep the +180. Do not do both.

## Evidence (pass 2)

- `Artifacts/NewCity/build-report.txt`:
  - "dressing: 382 kit building modules, 34 vehicles, 313 props (84 lamps), 45 trees, 290 zebra stripes";
  - "reflection cubemaps day=baked dusk=baked";
  - navmesh 816 verts / 384 tris (unchanged from the greybox);
  - 26 points, 4 crowd routes.
- `NewCity_Renderer_High.asset` holds the SSAO feature (intensity 1.4, radius 0.6), and only
  `NewCity_High_RPAsset` references it.
- `Artifacts/NewCity/a2-dressed-captures.txt`: A2 loads in 2.7 s including fades, with
  2869 renderers and 720 LOD groups. The preset switch is present and the glass is swapped.
- **Captures** in `Artifacts/NewCity/Captures/`: `A2_dressed_{ref3|ref4|bays}_{day|dusk}_{2400x1080|1672x941}.png`
  (12 images, reference camera yaw 45 / FOV 35 / pitch about 50). The pass-1 pub framing was
  removed because ref3 now covers the pub.

  | Framing | Focus | Distance | Shows |
  |---|---|---|---|
  | ref3 | (-52, 60) | 58 m | The Firm Pub junction, zebra crossings, vans, West Stand with banners |
  | ref4 | (38, -2) | 55 m | Main Stand / gate facade, fan zone with pens, lamps, flags, Riverside Road |
  | bays | (-28, -30) | 55 m | Police vans in the lay-by and Riverside Road |
- `Artifacts/NewCity/newcity-checks.txt`: **PASS 71/0** (2026-12-12 06:56, re-run on the pass-2 build). All four A2 crowd routes are 0.00 m from the NavMesh.

## Gaps vs the client references (honest)

- **No people.** The refs are dominated by fans, police lines, horses and dogs. Crowds come
  later, per the manager. Without them the junction and fan zone still read emptier than the
  refs. The character display-scale decision from `Camera_Match.md` is still open.
- **Bloom on small lights is subtle** at 55-60 m. The lamp heads and light bars are a few pixels
  wide, so their halos are small next to the refs' painted glows. The lamp pools carry most of
  the dusk light. They are additive decals, not real lights, so they do not light walls or
  vehicles.
- **No lightmaps** (reasons above). SSAO is High tier only, and the Medium tier has no contact
  darkening.
- **The stadium is greybox-plus** (boxes, raked seat block, roof, banners). There is no curved
  bowl, seat rows, glazed concourse, or floodlight gantries like the refs. It waits for the
  stadium kit.
- **Trees are procedural placeholders** (a cylinder and three spheres).
- **Signage is Unity TextMesh.** It is readable, but not the refs' illuminated signboards.
  "RFC" is a placeholder mark.
- **Editor renders only.** Performance of 2869 renderers, 720 LOD groups and SSAO is not
  measured on a device. **No Android/iOS validation.**

## Evidence (pass 3)

- `Artifacts/NewCity/build-report.txt`: "dressing: 382 kit building modules, 34 vehicles,
  299 props (84 lamps), 45 trees, 290 zebra stripes, 71 stadium kit pieces, 554 crowd people
  (requested)". The NavMesh is unchanged at 816 verts / 384 tris.
- `Artifacts/NewCity/a2-dressed-captures.txt`:
  - crowd 465 people instanced, 773 vertices each, scale 1.5;
  - A2 loads in about 3 s, with 2955 renderers and 777 LOD groups;
  - per-frame "crowd in frame" counts and the editor stats quoted above.
- **Captures:** 12 images, `A2_dressed_{ref3|ref4|bays}_{day|dusk}_{2400x1080|1672x941}.png`.
  ref4 now focuses on (44, 2) at 55 m: the Main Stand, the Main and East gates, the fan zone
  and the away pen.
- `Artifacts/NewCity/newcity-checks.txt`: **PASS 71/0** (2026-12-12 07:21). The run before it (07:20) failed 4 simulated-input checks (mouse drag, wheel, touch drag, pinch: 0 movement) while every A2 content, point, route and NavMesh check passed. The immediate re-run with no code change passed, so it is recorded here as an editor input flake, not hidden.

## Gaps after pass 3

- ~~The crowd is over budget.~~ Fixed in pass 4 with billboard impostors (see below).
  are on screen, against a 120-character design budget. Impostors (or lower counts on the
  Medium tier) are needed. Nothing is measured on a device.
- **Crowds are static idles.** They do not walk the crowd routes, have no flags, scarves or
  flares, and police wear tinted civilian clothing rather than a police model. They are not
  selectable, and they have no gameplay link to the RTS units yet.
- **Floodlights light only by bloom.** The pitch is not lit by them, and the stands hide most
  of the pitch from the street camera anyway.
- **Stadium text is TextMesh, the crest is "RFC" text, and the banners carry no logo
  texture.** There is still no upper tier or roof-mounted lights like the refs.

## Pass 4: billboard impostors for the distant crowd (12 December 2026)

- **Atlas bake.** `Dresser.ImpostorMaterial` renders the full supporter pose library once into
  `Assets/NewCity/Dressing/Crowd/CrowdImpostors.png` and writes `M_CrowdImpostor.mat`.
  - It uses the editor-only shader `Hidden/NewCity/Crowd Impostor Bake`.
  - Layout: 2048 x 1280; 10 variant rows, 32 columns (4 animation frames x 8 view directions);
    64 x 128 px cells; orthographic, seen from the game camera's 50 degree elevation.
  - RGB holds the shaded albedo with white clothing. Alpha is 0 for empty, 0.5 for skin and
    hair and 1 for clothing, so the kit colour still tints clothing only.
- **Runtime shader** `Hooligan/NewCity Crowd Impostor` (`Assets/Scripts/NewCity/Shaders`).
  - It draws a camera-facing quad: 2 triangles per person, instanced.
  - It picks the view-direction cell from each person's facing, and the frame from the same
    pose clock as the meshes.
- **`CityCrowd` level of detail.** Each frame it:
  - culls people outside the camera frustum;
  - draws the nearest people within 50 m as full meshes, capped at 120 (the High-tier limit
    for animated characters);
  - draws everyone else in frame as an impostor.

  Because impostors now carry the distance, the near meshes are back on the full-quality pose
  library. The pass-3 low-poly copy (`Poses_Low.asset`) had stray triangles and is removed.
- **Measured** (`a2-dressed-captures.txt`, editor Play mode):

  | Frame | Camera | Crowd in frame | Crowd cost | Editor UnityStats total (day / dusk) |
  |---|---|---|---|---|
  | ref3 | 58 m | 124 impostors | 248 tris | was 624k / 665k in pass 3 |
  | ref4 | 55 m | 197 impostors | 394 tris | 325k at dusk |
  | bays | 55 m | 24 impostors | 48 tris | |
  | zoom (new; Main Gate pen) | 38 m | 120 meshes + 28 impostors | 127k tris | 329k / 438k |

  At default zoom the crowd went from 95-151k to under 0.4k triangles.
  - At closest zoom, the 120-mesh cap keeps the crowd at about 127k.
  - The UnityStats totals still sum every pass, so they are not a device number.
- **Look.** In `A2_dressed_zoom_*` the mesh/impostor boundary cannot be seen, and impostors at
  55-60 m read as clearly as the meshes.
  - Impostors use 4 frames per action (meshes use 16) and 8 facing steps.
  - A hand stretched far out can clip at the cell edge.
- **Open.**
  - No device test.
  - The 50 m mesh distance and 120 cap are inspector fields to tune on device.
  - The Medium tier should use a lower cap.
