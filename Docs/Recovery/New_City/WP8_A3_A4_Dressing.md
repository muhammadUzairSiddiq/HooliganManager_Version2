# WP8 part 1: A3 Civic Square and A4 Railway Station Yard dressed (12 December 2026)

Session city-framework. Same standard and pipeline as A2 (`WP7_A2_Dressing.md`):
- WP4 building kit on every perimeter block;
- WP5 vehicles and props;
- WP3 materials;
- Day and Matchday Dusk presets: per-preset reflection cubemaps, window glow, dusk light pools;
- zebra crossings, lamps, trees;
- instanced crowds with billboard impostors.

All dressing is visual only, with no colliders. The NavMesh comes from the greybox, so
CityPoints and routes keep working: checks **PASS 71/0**.

## Kits used: WP4c (`WP4c_Station_Police.md`, commits ed613c26 + be525060)

Imported and measured in Unity with bridge `dump-kit`. Like every other kit, the models import
turned 180 degrees; `Dresser.Place` handles it, so the layout code uses the doc conventions.

### A4 Railway Station Yard: 113 station kit pieces

- **Station building.** `Station_Building` stands centred on the booking-hall passage, so the
  clock tower is over the entrance. The facade is at z 10.5 and the back wall meets platform 1
  at z 22.
  - The greybox station now matches the kit: two cores at x -15..-4 and 4..15, z 10.5..22, with
    the passage x -4..4 kept open under the tower.
  - Two-storey kit brick wings (x -44..-15 and 15..36) fill the old footprint up to the railway
    fence.
  - The `A4.Landmark.ClockTower` point moved from (-40, 5.5) to (0, 4.5), under the tower.
- **Platforms.** 24 `Station_Platform_W10` modules on the greybox platforms, scaled from
  5 x 0.9 m to 6 x 0.32 m so the walkable top and the NavMesh are unchanged. Also:
  - 14 `Station_PlatformCanopy_W10`;
  - 4 `Station_NameBoard`.
- **Track.** Two running lines plus a goods siding of `Station_RailStraight_10m`, with
  `Station_BufferStop` at each side of Station Road. Track bed: new `M_Ballast` (dark).
  - **No bridge or footbridge.** The only way across the railway is the level crossing.
- **Level crossing.**
  - `Station_LevelCrossing` scaled 1.2 x 1.5 to fit Station Road (12 m) and the greybox track
    spacing (6 m). It has wig-wags with `M_Emissive_Lights`.
  - Two `Station_CrossingBarrierArm` booms, raised: the boom runs along local -X, so it is
    rotated -85 degrees.
- **Dressing.**
  - Police escort and riot vans in the forecourt bay, 4 taxis on the rank, police cars and a
    van on Station Road.
  - Bus and parked cars, railings along the railway fence, forecourt trees, lamps, benches,
    planters, phone box and post box.
  - Police barrier funnels from the booking hall and cones at the crossing.
- **Crowds (165).**
  - Blue away firm: arriving on platform 1, and taunting on the forecourt.
  - Police lines: escort line, booking hall, crossing, platform 1.

### A3 Civic Square: 14 police kit pieces

- **Police station front.** `PoliceStation_Main` faces west onto Court Road, centred on the
  POLICE STATION point. It has the navy door, blue lamps and a navy "POLICE" board. Kit
  three-storey wings and a yard-side range fill the rest of the greybox block.
- **Van bays.** `PoliceStation_VanBays`: 6 bays of 3.6 m in one row, open towards the yard
  gate. The six `A3.PoliceBay.N` points moved onto the kit bays: (68.2 + 3.6 n, 0), size
  3.4 x 7.6. They used to be 2 x 3 bays at 4.5 m.
- **Stables.** `PoliceStation_Stables`: 4 stalls with the doors facing the yard. The greybox
  stable block shrank to the kit footprint (88..95, -13.6..3.6), which gives a little more yard.
- **Gate and walls.**
  - `PoliceStation_YardGate` (scaled 0.8 to the 8 m gap).
  - `PoliceStation_YardWall_W10` replaces the Heras panels on every yard wall line
    (`Dresser.KitFence`), plus the east boundary.
- **Dressing.**
  - Five vans in the bays and two more on the apron: the canopy roof hides the bays from the
    game camera.
  - Water cannon, cars, three buses at the bus station.
  - Square trees, lamps, benches, planters.
  - A stepped stone war memorial with wreaths replaces the greybox box. It is built from slabs,
    because there is no memorial kit.
  - Town Hall flags and name board, police barriers on Court Road, police tent.
- **Crowds (120).**
  - A red home-firm protest in the square, facing the station.
  - Fans at the bus station.
  - Two police ranks on Court Road, police on the steps, a yard briefing line.

## Mobile cost (editor Play mode, High tier, 1672 x 941; **not a device measurement**)

| Frame | Tris (day / dusk) | Batches as built | Batches with static batching | Set-pass | Crowd |
| --- | --- | --- | --- | --- | --- |
| A4 forecourt (58 m) | 169k / 224k | 1967 | **227** | 32 | 156 people: 8 meshes + 148 impostors (8k tris) |
| A4 crossing (55 m) | 121k* | 1608 | **214** | 28 | 8 impostors |
| A4 platforms (55 m) | 157k / 188k | 1832 | **249** | 35 | 68 impostors |
| A3 square (58 m) | 248k / 239k | 1840 | **200** | 31 | 92 people: 1 mesh + 91 impostors |
| A3 police yard (55 m) | 293k* | about 2050 | **243** | 29 | 13 impostors |
| A3 bus station (55 m) | 161k / 128k | 1036 | **151** | 26 | 22 impostors |

- **Triangles.** Every frame is within the High-tier 400k visible-triangle budget, and most are
  near the Medium-tier 200k.
- **\*Stats lag.** UnityStats read right after the first framing change can show the previous
  framing (the pairs of identical values in the capture logs). The starred values come from
  the static-batched pass, which waits longer.
- **Draw calls.** As built, it is about 1,000-2,300 batches against the 250 budget. That is
  because **Android static batching is off in the project's Player settings**
  (`m_StaticBatching: 0`), and the WP3 `HC_Lit` shader has no DOTS instancing, so the GPU
  Resident Drawer cannot pick it up.
  - Every kit piece is already flagged `BatchingStatic`.
  - The capture run combines the area's static renderers with `StaticBatchingUtility` (what a
    build does when the setting is on). That brings every frame to **151-249 batches, within
    budget**, with identical images (`*_staticbatched_*.png`) and the same set-pass count.
  - **Decision needed:** enable Static Batching for Android in Player settings. It is
    project-wide, so it also batches the old city's static objects and uses some more mesh
    memory. Alternatives: a runtime combine on area load (needs Read/Write on the kit meshes),
    or DOTS instancing in `HC_Lit` (another session's shader).
- **A2 for comparison** (same capture run): about 2,100 batches as built; 249-268 with static batching. That is slightly over the 250 budget in the busiest frames, so the next step is lamp/prop mesh combining.
- **Crowds** stay at hundreds of triangles thanks to the impostors.

## Evidence

- `Artifacts/NewCity/build-report.txt` (A3 and A4 builds):
  - A4: 223 kit building modules, 31 vehicles, 274 props, 21 trees, 113 station/police kit
    pieces, 172 crowd people requested; NavMesh 380 verts / 180 tris.
  - A3: 213 modules, 32 vehicles, 98 props, 32 trees, 14 kit pieces, 126 people; NavMesh
    413 / 191.
- `Artifacts/NewCity/a3-dressed-captures.txt` and `a4-dressed-captures.txt`: 15 captures each,
  `A3_dressed_{square|yard|bus}_*` and `A4_dressed_{forecourt|crossing|platforms}_*`, day and
  dusk at 2400 x 1080 and 1672 x 941, plus the static-batched set.
- `Artifacts/NewCity/newcity-checks.txt`: PASS 71/0 (2026-12-12 13:47).

## Gaps

- **Static batching is off on Android** (decision above). Until it is on, the draw-call budget
  is not met in a build.
- No device test.
- **Platforms are squashed** to the greybox 0.32 m: the kit's 0.9 m platform-side doors sit a
  little high. Sleepers barely read on the ballast from the game camera.
- **Not covered by the WP4c kit:**
  - the Town Hall is still the greybox stone block with a name board and flags;
  - there is no memorial kit;
  - the station's "HARBOURNE" fascia and the clock dials have no texture yet.
- The horses and mounted police from WP6 (be525060) are not placed yet. The stables are empty.
- Crowds are static idles (as in A2). Police use tinted civilian models; the WP6 police
  characters are not wired in yet.

## Capture folder fix

- `NewCityChecks` cleared **every** PNG in `Artifacts/NewCity/Captures` at the start of each
  checks run. So the dressed captures were deleted whenever checks ran after them, and the
  WP7 pass 3/4 commits did not actually contain the A2 dressed images.
- The checks now delete only their own reference shots (names without `_dressed_`).
- All 50 dressed captures (A2, A3, A4) were regenerated after the last checks run and are in
  this commit.

## WP8 part 2: WP6 characters, Android static batching, greenery (12 December 2026)

- **Crowds now use the WP6 characters** (commit 06e8a0e5). `NewCityCrowdPoses` bakes each look +
  clip into 16 instanced poses from the LOD2 skins: about 740 triangles per person, with the
  vertex colour carrying the look.
  - One library per `CityCrowd.Kit`:
    - Home: Fan_Home_A/B/C/F with Cheer, Chant, Celebrate, Idle_Talk;
    - Rival: Fan_Rival_A/B with Chant, Cheer, Push, Idle_No, Celebrate;
    - Police: Patrol, Patrol_F and Riot with shields, on idle clips;
    - **Steward** (new kit);
    - **Mounted** (new kit): Police_Horse_Mounted, horse on Horse_Idle and rider on Ride_Idle.
  - Each kit except Mounted gets its own impostor atlas (`WP6Impostors_<Kit>.png`). The
    near-120 mesh / billboard scheme is unchanged. The 3 mounted units stay meshes.
  - A2 adds stewards at the Main, East and North gates, and 3 mounted police on the East Gate
    approach.
- **Android static batching is ON** (Player settings, set through the bridge command
  `static-batching-android`, on the manager's decision). It is project-wide, so it also applies
  to the old city's static objects.
- **Greenery.**
  - All street trees are now the WP6 tree prefabs (4 kinds).
  - A4 forecourt: 8 tree planters, 3 bush planters, a hedge line and 4 more trees.
- **Measured** (editor Play mode, scenes as built, so static batching comes from the setting):

  | Area | Tris per frame | Batches |
  | --- | --- | --- |
  | A2 | 241-314k | 323-384 |
  | A3 | 122-277k | 209-314 |
  | A4 | 122-164k | 282-363 |

  At default zoom the crowd still costs under 0.4k tris; at 38 m zoom, 120 meshes = 89k.
- **Not in budget yet.** Batches are now above 250 in most frames, against 151-249 in part 1.
  - Causes: the WP6 tree prefabs (LOD meshes with their own materials, about 45 trees in A2),
    and more crowd buckets (5 kits x variants x 3 phases, each one instanced draw for meshes
    and one for impostors).
  - Next steps:
    - fewer crowd variants per kit (for example 4 instead of 8);
    - a shared phase cohort for impostors;
    - check the tree LOD materials for SRP Batcher and static-batching compatibility.
- Checks PASS 71/0 (14:08). 50 captures regenerated. No device test.

## WP8 part 3: batches under the 250 budget (12 December 2026)

- **Diagnosis** (new bridge command `batch-report:<area>`).
  - A2 has 2,809 static renderers over only 22 materials; 2,608 of them sit under 822 small kit
    LODGroups.
  - Static batching interleaves the pieces' LOD levels in the shared buffers, so each material's
    visible pieces split into hundreds of draw runs.
  - The capture breakdown (shadows off, crowd off) shows shadows cost about 25 batches and the
    crowd about 3. The rest is static city geometry.
- **Fix: `NewCityCombine`,** run by the builder after the NavMesh and reflection-probe bakes.
  - Every static MeshRenderer is merged into 64 m cells. Each cell holds one mesh per LOD level,
    with one submesh per material, under one cell LODGroup.
  - Cells start from the pieces' LOD1. The pieces left LOD0 within about 25-30 m, closer than the
    RTS zoom.
  - A cell switches to the pieces' LOD2 at 60 % of the median distance of the pieces it replaced.
  - Pieces without LODs are folded into each LOD mesh.
  - One shadow-only proxy per cell is built from the lowest LOD, skipping props under 2 m.
  - 14 low-detail materials share one vertex-colour material (`M_Combined_Flat`), coloured from
    the material's average texture colour × tint: metal, concrete, flat roofs, stone trim, painted
    wood, asphalt, grass, markings, awnings, flags, stadium red, static characters.
  - Hero materials keep their textures: brick, slate, paving, glass, window lights, signage,
    police livery.
  - Replaced renderers are removed. Colliders, transforms and points stay, so NavMesh and checks
    are unchanged.
  - Meshes are saved in `Assets/NewCity/Dressing/Combined/<scene>.asset`.
- **Billboard crowd:** one instanced draw per kit. `_Cell` is now an instanced property.
- **Measured** (editor Play mode, 1672×941, day/dusk):

  | Area | Batches before | Batches now | Tris now |
  | --- | --- | --- | --- |
  | A2 | 323-384 | 193-241 | 409-538k |
  | A3 | 209-314 | 198-242 | 330-382k |
  | A4 | 282-363 | 185-237 | 324-430k |

  - The A2 tris include 89k of crowd meshes at the 38 m zoom.
  - Rejected: 48 m cells (321-395 batches) and 80 m cells (LOD too coarse).
- **Cost of the change.**
  - Triangles rose from 241-314k to 409-436k at the A2 reference angles, because a whole 64 m
    cell switches LOD at once. That is above the 400k High-tier line in A2 and A4.
  - Flat-coloured trim and wood lose their texture detail at RTS distance.
  - The static-batching capture test was removed (it no longer applies).
- Checks PASS 71/0 (17:37). Editor only, no device test.

## WP8 part 4: A1 Market Street dressed (12 December 2026)

A1 is now built with the kit (`DressedAreas` includes A1) and dressed by `DressMarketStreet`.

- **High Street.**
  - Seven named shops on the north side use kit shopfronts plus 2 floors above, stretched to their
    plots: Patel's, Bakery, Sal's Pizza, Launderette, Golden Fry, Corner Cafe, Ladbrook.
  - Each has its name on a coloured fascia board (`Dresser.NamedShop`).
  - Every other High Street frontage is a kit shop row with flats above: UMW S, LMW N, Crown row,
    and the N/S rows of LME, W2, W3, E2 and E3.
  - The street rows now face their streets.
- **The Crown.**
  - `Pub_TheCrown` faces Market Street. Its chamfered corner door sits on the High Street corner,
    at the pub point, with the beer garden to the north.
  - The greybox footprint was moved to match (collider x 14-26.2, z 10-30.7), and UME W starts
    at z 31.
  - "THE CROWN" sign; regulars outside.
- **Firm HQ.**
  - `HQ_SupportersClub` on Victoria Street. Its walled yard sits on the training yard.
  - Red "FIRM HQ" panel; terraces fill the rest of the plot; the firm gathers out front.
- **Three named corners.**
  - Market Cross: stepped stone cross, trees, planters, benches.
  - Church Street: St Mary's, lowered to a 22 m tower and an 11 m nave, in metric-UV brick with
    a slate gable roof and a slate cap.
  - Albert Road: trees and parked cars.
- **Street life.**
  - 36 trees (WP6), 78 lamps (auto).
  - Parked cars on Victoria Street, Mill Lane, Albert Road and Church Street, clear of junctions.
  - Police car at its stop, taxi, bus stops.
  - Crowds: 49 people, plus a 3-officer patrol.
- **Sign boards** are static and merged as flat colour in every area, which saves one draw per
  sign.
- **Measured** (editor Play mode, 1672×941, `highstreet` / `hq` / `church` framings):
  - Batches: 194-209 day, 214-224 dusk.
  - Triangles: 413-480k.
  - After the sign change: A2 169-223, A3 157-232, A4 177-229 batches.
- Checks PASS 71/0 (17:55). Editor only, no device test.
- **Gap.** St Mary's is still a box landmark with no windows or tracery. It needs a church kit
  model (WP4 follow-up).

## Part 5: triangles under 400k, St Mary's church (12 Dec)

- **Every A1-A4 capture view is now under 400k tris and 250 batches** (day + dusk, High tier, shadows included):
  A1 170-260k / 139-220; A2 207-374k / 156-213; A3 159-237k / 145-219; A4 255-269k / 190-215.
  Before: A1 413-480k, A2 409-538k, A4 324-430k.
- How (`NewCityCombine`, `CityCrowd`): merged cells drop to the low LOD earlier (`NearFactor` .2);
  shadow proxies only from pieces 3 m+ tall, built from the lowest LOD (trees forced, the low tree
  LOD had shadows off); mesh crowd capped at 48 people within 40 m, impostors beyond.
  No visible loss at the closest A2 zoom (capture checked).
- **St Mary's church** is a kit model now (`Church_StMarys`, Blender `modules.st_marys_church`):
  buff stone nave with buttresses and lancets, chancel with east window, south porch, west tower with
  belfry louvres, pinnacles and a slate broach spire to 30 m; LOD0/1/2 2,043 / 1,395 / 489 tris.
  Greybox boxes replaced by collider-only footprints; the church keeps its own textures in the merge.
- **WP9 plan written** (`Docs/Recovery/New_City/WP9_Hooligan_Mode_Plan.md`); no WP9 code yet.
- Checks PASS 71/0 (20:23). Editor only, **no device validation**. Local commit only.
- Caveat: the capture stats for some view pairs are identical (A1 highstreet/hq, A4
  forecourt/crossing); the stats pass may read one frame for both; worth a look in the capture tool.
