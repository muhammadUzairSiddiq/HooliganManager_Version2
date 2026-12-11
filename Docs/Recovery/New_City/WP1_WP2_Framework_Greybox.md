# WP1 framework + WP2 greybox A1-A4

Session city-framework, 11 Dec 2026, branch `m3-new-city`.
Read this with `City_Layout_Design.md` (the design), `Production_Plan.md` (the tracker) and
`Camera_Match.md` (camera tuning).

All evidence is from **Unity 6000.0.80f1 editor Play mode**. **No Android/iOS device check.**
I changed no old city, old scene, old gameplay code or project settings. `git status` after
the runs shows only new paths.

## Status

| Item | State | Evidence |
| --- | --- | --- |
| `NewCity_Persistent` scene: camera rig, sun + global volume, lighting manager, quality tiers, area loader, fader, Input System event system, placeholder HUD hook | done | `newcity-checks.txt` (Persistent scene section) |
| Area loader: exactly one area scene, additive, fade, events, queue | done | 4 area loads, previous area unloaded each time, max 1 area seen at any load, last request wins |
| Reference RTS camera: pan, pinch/wheel zoom, clamp to area | done, editor input only | checks: mouse drag 18.4 m vs 18.4 m expected, wheel 60 -> 46.5 -> 77.5 m, tap does not pan, one-finger drag 40.7 m, pinch 60 -> 38 m, clamp per area |
| Camera match vs `police_ref_1/3/4` | measured; default 60 m kept | `Camera_Match.md`; references draw people about 1.7 times too large (decision needed, see below) |
| `CityPoint` + registry by id, crowd routes as Unity Splines | done | every design point present, typed, inside the area, on the NavMesh; no duplicate ids |
| Quality tiers High / Medium (own URP assets) | done in the editor | checks: Medium = scale 0.8, MSAA off, no sun shadow, no vignette; High = scale 1, MSAA 2, 2048 soft shadows to 150 m, vignette. Device frame rate **not checked** |
| Lighting presets Day / Matchday Dusk | done | checks + `Captures/A2_reference_dusk_1672x941.png` |
| A1 Market Street, A2 Stadium Quarter, A3 Civic Square, A4 Railway Station Yard greybox scenes | done | `build-report.txt`, captures below |
| Baked NavMesh per area | done | A1 675 / A2 816 / A3 393 / A4 371 vertices; 37 key point pairs reachable |
| Bridge command + PASS/FAIL report | done | `Artifacts/NewCity/newcity-checks.txt`: **PASS, 71 passed, 0 failed** (11 Dec 22:30) |
| Area scenes in Build Settings | **not done on purpose** | Build Settings belong to the old game for now. The loader uses `EditorSceneManager.LoadSceneAsyncInPlayMode` in the editor. Player builds need the five scenes added (WP9/WP14) |
| Android/iOS | **not checked** | no device run |

## How to run

- **Play by hand.** Open `Assets/NewCity/Scenes/NewCity_Persistent.unity` and press Play.
  A1 loads first. The small panel at the top right travels A1-A4 and toggles Day/Dusk and
  High/Medium.
- **Bridge commands.** Write one command into `.utmp/newcity-command.txt`. The editor reads it
  on its next tick (it ticks only while focused or busy). Status goes to
  `Artifacts/NewCity/editor-status.txt`.

  | Command | Effect |
  | --- | --- |
  | `build` / `build:A2` | Rebuilds the settings assets, the persistent scene and the greybox scenes (or one area), bakes the NavMesh, writes `build-report.txt` |
  | `checks` | Play mode: loads A1-A4 through the loader and checks points, routes, NavMesh, camera, tiers, presets and input. Writes `newcity-checks.txt` and `Captures/*.png` |
  | `camera-match[:38,60]` | Probe captures and reference composites in `Artifacts/NewCity/Camera/` |
  | `editor-state` | Writes: Play mode, scene, dirty flag, loaded areas, Play-mode start scene, Input System editor setting, active pipeline |
  | `open-persistent`, `refresh` | Open the persistent scene; refresh the asset database |

- **Clean-up.** The runs read or write no save data. When they end, these are restored: the
  Play-mode start scene, the active URP asset and LOD bias, and the Input System
  "editor input in Play mode" setting.
- **Script reloads.** A script reload during a Play-mode run now ends that run with
  "interrupted" instead of hanging. So do not edit scripts while a command runs.

## Code map

| File | Role |
| --- | --- |
| `Assets/Scripts/NewCity/CityAreaCatalog.cs` | A1-A8 ids, codes, scene names, ground sizes |
| `AreaLoader.cs` | One area at a time. Fade out, unload the old area and unused assets, load additively, set active, apply camera bounds and lighting, fade in. Events: `AreaLoading`, `AreaUnloaded`, `AreaReady` (screen still black: spawn here), `AreaShown` |
| `CityArea.cs` | Area root: ground rect, camera rect, camera start point, default lighting preset |
| `CityPoint.cs`, `CityPointIds.cs` | Typed gameplay points (29 types). The static `CityPointRegistry` holds them by id and by type. Crowd routes are `CityPoint`s with a `SplineContainer`. `CityPointIds` has the id constants, the expected points per area and the reachability pairs |
| `CityCameraRig.cs` | Reference camera (see `Camera_Match.md`); Input System touch and mouse; does not act when the pointer is over UI |
| `CityQualityTiers.cs` | High/Medium. Swaps `QualitySettings.renderPipeline`; sets LOD bias, target fps (60/30 on mobile), sun shadow and vignette. Restores the previous pipeline when destroyed. Saved in PlayerPrefs `HM.NewCity.Tier`; auto-detect on mobile (5 GB RAM and shader level 4.5 = High) |
| `CityLightingPreset.cs`, `CityLightingManager.cs` | Day / Matchday Dusk: sun angle, colour and intensity, trilight ambient, fog, post volume. Uses a runtime copy of the volume profile, so assets are never edited |
| `ScreenFader.cs`, `NewCityBootstrap.cs`, `NewCityHud.cs` | Fade overlay; start-area boot; HUD hook (`Root`, `AreaChanged`) with the development panel |
| `Assets/Scripts/Editor/NewCity/NewCityBuilder.cs` | Builds the settings assets in `Assets/NewCity/Settings/`, the scenes in `Assets/NewCity/Scenes/` and the NavMesh assets |
| `NewCityLayouts.cs`, `NewCityGreybox.cs` | A1-A4 layouts (coordinates from the design) and the greybox kit (roads, kerbs, blocks, fences, labels, point markers, routes) |
| `NewCityEditorBridge.cs`, `NewCityPlayRunner.cs`, `NewCityChecks.cs`, `NewCityCameraMatch.cs` | Bridge, Play-mode runner, checks, camera match |

## Areas

Shared rules:
- Streets are 10-14 m wide.
- The camera looks north-east, so only south- and west-facing facades are seen. Rows on the
  north/east side of a block (they would hide the next street) are 2 storeys; rows on the
  south/west side are 3.
- Landmarks are on the far (north) side.
- No bridges. The railway is at grade with a level crossing.
- Buildings, fences and props are NavMesh "not walkable". The NavMesh uses the Humanoid agent.

| Area | Ground | Streets | Points (incl. routes) | Notes |
| --- | --- | --- | --- | --- |
| A1 Market Street | 240 x 200 m | High St (14 m), Mill Lane, Victoria St, Church St, Market St, Albert Rd | 23: HQ + training and supply yards, 3 corners, The Crown, 7 shops, 3 spawn lanes, police bay, St Mary's (34 m tower, north-west), 3 routes | HQ faces Victoria St with the yards behind; shops on the north side of High St |
| A2 Stadium Quarter | 260 x 240 m | Riverside Rd (14 m), Dock St, Gate St, Stadium Rd, Terrace Rd, Station Rd | 30: stadium; North (west face), Main and East gates; 2 turnstiles; fan zone + Matchday Grill; The Firm Pub; 3 raid targets; guard post; 3 barrier lines; 4 police lay-by bays; mounted holding; 4 spawn lanes; 4 routes | Away fans come from Station Rd into a fenced pen at the East gate |
| A3 Civic Square | 200 x 180 m | Hall St, Union St, West Rd, Court Rd | 21: Town Hall (north), civic square, bus station, police station facing west, briefing, custody, stables, yard gate, 6 van bays, 3 spawn lanes, 3 routes (bus to square, square loop, protest march) | Police yard behind the station, reached through the gate at (83, -26.5) |
| A4 Railway Station Yard | 240 x 160 m | Station Rd (level crossing), Station Approach, Brunel St, Goods Yard Rd | 18: 2 platforms, arrival, extraction, level crossing, taxi rank, station cafe, clock tower, crossing corner, away-end route, forecourt police bay, 3 spawn lanes, 3 routes | Railway at grade (z 22-58) with fences; station building with an open passage; forecourt |

Captures (all in `Artifacts/NewCity/Captures/`):
- Each area at the reference view, 1672x941 and 2400x1080, plus a top-down overview.
- `A2_zoom_min.png` and `A2_zoom_max.png`, `A2_reference_dusk_1672x941.png`, `A3_medium_tier.png`.

The greybox is not dressed. The art kits in `Assets/NewCity/Art/` are not placed (WP7/WP8).

## Fixes found by the checks

- The first `checks` run failed mouse drag (9.3 of 18.4 m) and pinch (no zoom). The test sent
  Input System events one editor tick apart, faster than the player frames read them. The
  rig was fine. The test now waits 80 ms between events; the result is 18.4 m (0 % error),
  and pinch zooms 60 -> 38 m. The rig has a `Diagnostics` trace for this.
- The bridge now ignores a command file that is still being written. It had thrown a
  sharing violation once.
- The Play-mode runner now fails fast after a script reload during Play mode. It had hung.
  The checks also restore the Input System setting in that case.

## Remaining work and decisions

1. **Character display scale (manager, with WP6/WP11).** The references draw people about
   1.7 times true scale against their vans and buildings. My recommendation is option A in
   `Camera_Match.md`: the camera stays at 60 m and characters get a zoom-dependent display
   scale.
2. Add the persistent scene and the area scenes to Build Settings when Hooligan mode moves
   (WP9), and check that loading works in a player build.
3. Device runs on a 2022+ phone: the High/Medium frame rate, touch pan/pinch feel and
   load times. All of these are still **unverified**.
4. Dress A2 first (WP7), then A1, A3, A4 (WP8). The CityPoint ids are the contract for
   gameplay code (`CityPointIds`).
