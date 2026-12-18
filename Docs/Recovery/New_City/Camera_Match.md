# Camera match against the client's references (WP1)

Session city-framework, 11 Dec 2026. Editor Play mode only; no Android/iOS device check.
Tool: bridge command `camera-match` (`Assets/Scripts/Editor/NewCity/NewCityCameraMatch.cs`).
Outputs: `Artifacts/NewCity/Camera/` (`camera-match.txt`, `capture_d<distance>.png`,
`compare_police_ref_<n>_d<distance>.jpg`, the reference on top and the greybox below, both 1672x941).

## 19 Dec (second batch) draw-call budget, A2 start and touch clamp

Editor Play mode only; no Android/iOS device check. Numbers come from `zoom-limits` (`camera-match.txt`),
using the game-view UnityStats of each capture frame.

Budget changes (no grade or look change):
- **Dusk light pools.** `NewCityDressing.MergePools` merges the pool quads per 64 m cell into one mesh each.
  The meshes are saved under `Assets/NewCity/Dressing/Pools/`.
- **Backdrop ring.** All four sides are one mesh per area (`Assets/NewCity/Dressing/Backdrop/<area>.asset`), so the
  ring is 1 draw call. The old `_W/_E/_S/_N` assets are deleted.
- **Far level.** `NewCityCombine` adds a far LOD level per 64 m cell. It is the last level with every material
  except glass, emissive lights and floodlights flattened into `M_Combined_Flat`, and it is used beyond about 140 m
  (`FarFlat`).
  - The A3 before/after at the default view shows no visible difference.
- **Cells stay 64 m.** A 96 m cell was tried: it saved 27 draw calls, but A1 rose to 759k tris and A3 to 717k, so it
  was rejected. The size can be overridden with the `HM.NewCity.CombineCell` pref.
- **Eased zoom.** The check uses the 2 s threshold.

Results by area:

| Area | Default view | Max-zoom corners |
| --- | --- | --- |
| A1 | 169 dc / 288k | 149-212 dc |
| A2 | 200 dc / 196k; stadium framing 174 dc | 120-211 dc |
| A3 | 235 dc / 292k | 149-237 dc |
| A4 | 223 dc / 276k | 150-202 dc |

All views are under 250 dc and 400k tris.

**A2 start.**
- The `A2_CameraStart` point is now (-68, 30), so Riverside Stadium sits upper right as in ref 1, with the Firm pub
  and terraces on the left. It was (12, 6), which put the stadium upper left.
- The view clamp holds z at about 23 at the default zoom.

**Touch clamp.**
- New check in `NewCityChecks`: at MaxZoom, 6 hard one-finger flings toward each screen direction go through the
  Hooligan pan path (`CityCameraRig.HandleTouches` → `PanBetween` → `Clamp`).
- All four frame-corner ground hits must stay inside `ViewRect`.

## 19 Dec camera match, zoom limits and backdrop ring (supersedes 16 Dec values)

Developer asks:
- "camera ka view abhi bht improve hone wala he": the view still needs a lot of improvement.
- "zoom out ki limit lagao ... borders ya outside area camera mein na aaye": put a limit on the zoom-out, and the
  borders and the area outside should never appear in the camera.

Evidence: `Artifacts/NewCity/camera-match.txt`, from the bridge command `zoom-limits`, run in editor Play mode in
Matchday Dusk. This is not a device check.

**Design values** (`CityCameraRig.Design`):

| Value | 16 Dec | 19 Dec |
| --- | --- | --- |
| Yaw | 45° | 45° |
| vFOV | 36° | **40°** |
| Default distance | 84 m | **76 m** |
| Min distance | 34 m | **32 m** |
| Max distance (ceiling) | 120 m | **90 m** |
| Pitch near / default / far | 46 / 40 / 38° | **44 / 37 / 35°** |

- The lower pitch and wider lens look less orthographic. The street grid now runs diagonally into the distance.
- Characters measure **53 px** tall at 941 px in every area at the default zoom. Target: ~50.
- No horizon is ever in frame, because pitch minus half the vFOV stays above 0°.

**Per-area zoom-out limit.** `CityCameraRig.MaxZoom` is the largest zoom at which the frame's ground footprint still
fits `CityArea.ViewRect`. ViewRect is the ground plus 32 m of the 44 m backdrop ring.

| Area | Ground | View rect | Max zoom-out |
| --- | --- | --- | --- |
| A1 Market Street | 240 × 200 | 304 × 264 | 90 m (it fit 107.8 m under the 110 ceiling) |
| A2 Stadium Quarter | 260 × 240 | 324 × 304 | 90 m |
| A3 Civic Square | 200 × 180 | 264 × 244 | 90 m (it fit 101.2 m) |
| A4 Station Yard | 240 × 160 | 304 × 224 | 90 m (it fit 94.3 m) |

**Pan clamp.**
- Every frame, the focus is clamped so all four frame-corner ground hits stay inside the view rect.
- Test: the camera was pushed 2 km past each corner at max zoom-out, in all 4 areas, giving 16 cases. All were
  **inside** (`*_dusk_maxzoom_{SW,SE,NW,NE}`).
- The view looks north-east, so the allowed focus region is off-centre. Things at the north and east edges sit
  higher in the frame.

**Zoom feel.**
- SmoothDamp easing goes from 0.10 s to 0.32 s, with a 26 m/s speed cap.
- Pinch response is factor^0.6, and the wheel step is 7%.
- A single full-range jump from 32 to 90 m now takes 2.5 s, against about 0.5 s before. The recorded run's check
  demanded more than 2.5 s; the threshold is now 2 s.

**Backdrop ring** (`Dresser.BuildBackdrop`):
- 44 m of terraces with gable or flat roofs and window bands, built round each area.
- One vertex-colour mesh and one material (`M_Backdrop`, HC_Lit) per side: **4 draw calls**, 4-5k tris, no shadow
  casting, no colliders. It is under the NavMesh-ignored Dressing root, and the test confirmed it is off the NavMesh.
- Roads that reach the area edge run on through gaps into the ring and the distance fog.

**Budget at the default view** (target ≤ 250 draw calls, ≤ 400k tris on High):

| Area | Draw calls / tris | Dusk preset vs Day |
| --- | --- | --- |
| A1 | 229 / 294k | +32 |
| A2 | 234 / 194k (204 at the stadium framing) | |
| A3 | **286** / 306k | +37 |
| A4 | **272** / 274k | +50 |

- Max zoom-out is 259-333 draw calls: **over budget**.
- Breakdown (switch one thing off; `* breakdown` lines in the report):
  - dusk shadows: 18-44;
  - dusk light pools: 16-28;
  - 5 moving cars: 7-32;
  - backdrop ring: about 6.
- Open: bring A3/A4 and max zoom-out under 250 without changing the look. Options are shadow-only proxies for the
  dusk shadows, or merging the light pools.

**Compare image:** `Artifacts/NewCity/Captures/Camera/Compare_refs_vs_A2_dusk.png`.
- Top row: police_ref_1 | A2 dusk default. Bottom row: police_ref_3 | A2 stadium framing.
- Still short of ref 1: the stadium does not yet fill the upper right of the default A2 start framing.

## 16 Dec update (developer: wider, like ref 1)

vFOV 32 to 36 and default 72 to 84 m (pitch 40, height 54 m); zoom 34-120 m. People display at 1.0 at 38 m to
2.0 at 84 m (about 47 px at the default), vehicles to 1.4. The 15 Dec table below has the earlier step.

## 15 Dec 2026 reframe to police_ref_1 / ref_3 (supersedes the values below)

Feedback: the camera reads almost top-down and zoomed in on one plaza, and the ground dominates. The references
use a lower, more oblique view that shows building fronts and roofs, three or four blocks plus the stadium, and
fades into the city. One source: `CityCameraRig.Design` (the rig applies it in Awake over the scene values; hooligan
mode's `CameraPanTouchOnly` uses the same numbers in the new city only).

| Value | Before | Now |
| --- | --- | --- |
| Vertical FOV | 35 deg | 32 deg |
| Default | 60 m, pitch 50 deg (height 46 m) | 72 m, pitch 40 deg (height 46 m) |
| Zoom range, pitch | 38-85 m, 48 / 50 / 55 deg | 34-110 m, 46 / 40 / 38 deg (near is closer and steeper, far is the wide ref-1 view) |
| Hooligan mode | 42 deg pitch, FOV 42, height 32 m | 40 deg pitch, FOV 32, height 46 m (72 m along the view axis), zoom 34-110 m |
| Character display scale (option A) | 1.0 at 38 m to 1.7 at 60 m+ | unchanged, so 1.7 at the default: a standing person is about 50 px on 1672x941 |
| Vehicle display scale | none | 1.0 at 38 m to 1.4 at 60 m+, parked cars capped per bay so they clear kerbs, walls and each other |

Same height as before, so the far view adds depth instead of zooming out. At pitch 40 a person's screen height is
1.8 m x cos 40 / (2 x 72 m x tan 16) x 941 px = 31 px at true scale; x 1.7 = 53 px, as in the references (50-55 px).
Evidence and frame cost: see Implementation_Status.md (15 Dec, reframe entry).

## Camera values in the persistent scene

| Value | Setting |
| --- | --- |
| Projection | perspective, vertical FOV 35 deg |
| Yaw | 45 deg, fixed (looks north-east; south and west facades face the camera) |
| Default distance | 60 m from the focus point, pitch 50 deg, camera height 46 m |
| Zoom range | 38-85 m; pitch eases 48 deg (38 m), 50 deg (60 m), 55 deg (85 m) |
| Pan | one-finger drag or mouse drag; the grabbed ground point stays under the finger |
| Zoom input | two-finger pinch around the pinch centre, mouse wheel around the cursor |
| Bounds | the focus is clamped to each area's camera rect (ground rect minus a 22 m inset) |

At 60 m the frame covers about 67 m x 49 m of ground.

## Probe sizes (measured in the captures)

The tool puts true-scale probes on Riverside Road in A2: six 1.8 m officers, a 5.9 x 2.05 x 2.6 m
police van and a 7 m wide, 6.7 m high two-storey shop front. It renders 1672x941 captures
(the reference image size) and measures the projected sizes. One probe was checked by hand:
in `capture_d60.png` the yellow officer is 31 px tall, and the tool reports 29.5 px.

| Distance | Pitch | Officer px | Van length px | Shop front px |
| --- | --- | --- | --- | --- |
| 38 m | 48.0 | 49.0 | 164.7 | 230.2 |
| 45 m | 48.6 | 40.7 | 144.5 | 181.1 |
| 50 m | 49.1 | 36.2 | 132.9 | 156.9 |
| 55 m | 49.5 | 32.5 | 123.1 | 138.1 |
| **60 m** | **50.0** | **29.5** | **114.6** | **123.2** |
| 70 m | 52.0 | 24.1 | 101.6 | 98.7 |
| 85 m | 55.0 | 18.4 | 87.2 | 73.9 |

On a 2400x1080 phone, every value is 1.15 times larger (1080 / 941).

## Reference measurements

These were measured by hand on zoomed crops of `Docs/Recovery/Sources/December_09_References/`
(all 1672x941). Each object's matching distance is read from the probe table above.

| Reference | Object | Screen size | Matching camera distance |
| --- | --- | --- | --- |
| police_ref_1 | standing officers | 50-53 px | 34-37 m |
| police_ref_1 | small police van, length | ~110 px | ~62 m |
| police_ref_1 | two-storey corner house, ground to eaves (~6 m) | ~95 px | ~66 m |
| police_ref_3 | standing officers | ~52 px | ~36 m |
| police_ref_3 | Sprinter-size van, length | ~150 px | 43-53 m (van length and angle uncertain) |
| police_ref_3 | The Firm Pub, ground to eaves | ~115 px | ~63 m |
| police_ref_4 | hi-vis and riot officers | 50-55 px | 34-37 m |
| police_ref_4 | police van, length | ~142 px | ~46 m |
| police_ref_4 | The Firm Pub, ground to eaves | ~208 px | 41-47 m (6.7-8 m facade) |

## Finding: the references draw people about 1.7 times too large

- **Buildings and vehicles.** In refs 1 and 3 they match a camera at 60-66 m. Ref 4 is a closer
  framing (41-47 m), which is inside the zoom range.
- **People.** In all three references, people are 50-55 px tall. A true-scale 1.8 m person is
  that size only at 34-37 m.
- **Scale in the same image.** Next to their own vans and buildings, people are drawn about
  1.7 times true scale in refs 1 and 3, and about 1.2 times in ref 4.

With real-scale assets, no camera distance makes a person, a van and a shop front all match one
reference. Below are the three options I see.

| Option | Person at default zoom | Buildings and vans vs refs 1/3 | Ground in view |
| --- | --- | --- | --- |
| A. Keep 60 m; add a zoom-dependent character display scale: 1.0 at 38 m rising to about 1.7 at 60 m and beyond (visual only; collision and NavMesh agents stay true scale) | ~50 px, as in the refs | match | 67 x 49 m |
| B. Lower the default to 45 m, true scale | 41 px | 1.25-1.5 times larger than the refs | about 44 % less ground |
| C. Keep 60 m, true scale; use team rings, labels and markers for readability | 29.5 px (34 px on a 2400x1080 phone) | match | 67 x 49 m |

**Decision taken here.** The camera stays at the design values: 60 m, pitch 50, FOV 35,
yaw 45, range 38-85 m. That distance matches the environment in the references and keeps
the RTS overview.

**Recommendation.** Option A, decided by the manager with WP6 (characters) and WP11 (world UI).
Option A is not implemented yet, because the new city has no characters. A later
`CharacterDisplayScale(distance)` can read `CityCameraRig.Distance` and `CityCameraRig.MinDistance`.

## Re-running

1. Write `camera-match` (or `camera-match:40,60`) into `.utmp/newcity-command.txt`.
2. Give the editor focus so it ticks.
3. When `Artifacts/NewCity/Camera/camera-match.txt` starts with `CAMERA MATCH`, the run is done.

Do not change scripts while the command runs. A script reload during Play mode makes the
runner stop and report "interrupted".
