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
