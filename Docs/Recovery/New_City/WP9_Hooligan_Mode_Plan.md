# WP9 plan: Hooligan mode in the new city (A1-A4) - 12 December 2026

Status: **plan only, no code changed yet.** Written before any WP9 code, as asked.
Read first: `Docs/AI_SCOPE_GUARDRAILS.txt` (owner directions 05-26 Nov), `Implementation_Status.md`,
`City_Layout_Design.md` section 8-9, `Production_Plan.md` row 9.

## Goal

The existing Hooligan gameplay (Home, Matchday, Away arrival) runs on the new Harbourne areas:
- the backend stays the same (BattleManager, CityGameplay, HomeTerritorySystem, MatchdayRaidDirector,
  AwayMatchdayDirector, police, saves);
- the systems read positions from `CityPoint`s in A1-A4 instead of hard-coded old-city vectors;
- **the old city and old Gameplay scene stay untouched and keep working** (default path).

## Rules from the guardrails that bind this work

- Keep the approved landscape gameplay UI and RTS semantics (selection, orders, minimap bottom-right).
- Home crew green, rival firms distinct colours, police blue/hi-vis (26 Nov). Police stops both sides.
- Matchday runs alongside Home with no explicit start (12 Nov); one optional field order at a time.
- Focus: recruit, train, recover crew, defend HQ and the stadium approach, away trips (26 Nov).
  Shop ownership / income / district takeover stay postponed.
- Saves: preserve old save data and unlocks; mode saves isolated; automated checks use isolated saves.
- No device/store claims from editor checks.

## How the backend finds the world today (audit, 12 Dec)

| Dependency | Where | New-city source |
| --- | --- | --- |
| `CityGameplay.Locations[9]` + `LocationNames` (HQ, pub, recruitment, training, recovery, stadium, park, rail, waterfront) | `CityGameplay.ConfigureLocations` hard-coded vectors per destination | CityPoint ids (table below) |
| `CityGameplay.Home` = `BattleManager.playerSpawnRoot` | Gameplay scene `gangPos` | spawn root placed at `A1.HQ` |
| `GangArea`, `TerritoryControlPoint`, `RecruitArea` components | scene objects, found by `FindObjectsByType` | spawned at runtime on A1 corners / shops / HQ |
| Matchday gates, barriers, raids | `MatchdayRaidDirector`, `MatchdayCheckpointNetwork`, `StadiumMatchdayActivity` offsets from `Locations[5]` | `A2.Gate.*`, `A2.Barrier.*`, `A2.Raid.*`, `A2.Guard.StadiumApproach` |
| Away arrival/extraction | `AwayMatchdayDirector`, `AwayExtractionSystem` | `A4.Arrival`, `A4.Extraction`, `A4.Route.AwayFansToStadium` |
| NavMesh | Gameplay scene bake | per-area NavMesh already baked by the greybox builder (WP2) |

358 call sites use `CityGameplay`; 44 files read `Locations`/`Home`/`Stadium`. So the port goes through
**one adapter at the location source**, not through 44 files.

## Point mapping (Home)

| Index | Old name | New CityPoint |
| --- | --- | --- |
| 0 | HEADQUARTERS | `A1.HQ` |
| 1 | LOCAL PUB | `A1.Pub.TheCrown` |
| 2 | RECRUITMENT | `A1.Corner.MarketCross` |
| 3 | TRAINING | `A1.HQ.TrainingYard` |
| 4 | RECOVERY | `A1.HQ.SupplyYard` (recovery room in the HQ yard) |
| 5 | STADIUM | `A2.Landmark.Stadium` (other area: see "areas" below) |
| 6 | CENTRAL PARK | `A1.Landmark.StMarysChurch` (renamed CHURCH) |
| 7 | RAIL DISTRICT | `A4.Arrival` (other area) |
| 8 | WATERFRONT | `A1.Corner.AlbertRoad` (renamed ALBERT ROAD; no waterfront until A5) |

Street corners for territory: `A1.Corner.ChurchStreet`, `A1.Corner.AlbertRoad`, `A1.Corner.MarketCross`.
Businesses: the seven `A1.Shop.*` points (scenery + Matchday venues only; no ownership, per 26 Nov).

## Areas: one living city with streamed areas

The old game is one continuous scene; the new city streams one area scene at a time (`AreaLoader`,
fade between areas). Decision for WP9:
- **Home = A1**, **Matchday = A2** (entered by the existing world MATCHDAY sign / travel to the stadium),
  **Away arrival = A4** (train in, escort to the A2 East Gate). A3 hosts the police base (NPC police
  spawn there in Hooligan mode; Police mode is WP10).
- Crew travel to another area = an order to the area's exit lane (`A1.Lane.*`, `A2.Lane.*`) -> fade ->
  crew appear at the matching entry lane. Off-area state (raids at home while on Matchday) keeps
  running in data and reports through the existing news feed, as the old directors already do for
  off-screen districts.

## Implementation steps (each one Play-mode verified with an isolated save, logged in Implementation_Status)

1. **Entry and flag.** `NewCityHooliganEntry` (new, NewCity folder): a mode-select option "Hooligan (new
   city, preview)" in the editor/dev build only, sets `NewCityLayout.Active`, loads the persistent
   new-city scene and A1. The old Hooligan button keeps loading the old Gameplay scene.
2. **Backend host.** A prefab copy of the Gameplay scene's manager objects (BattleManager, HUD canvas,
   minimap, police manager) instantiated into the persistent scene; nothing removed from Gameplay.unity.
3. **Location adapter.** One early branch in `CityGameplay.ConfigureLocations`:
   `if (NewCityLayout.Active && NewCityLayout.Fill(out names, out locs)) { ...; return; }`, plus the spawn
   root moved to `A1.HQ`. This is the only edit to old backend files planned for steps 1-4.
4. **Home on A1.** Spawn GangArea / TerritoryControlPoint / RecruitArea at the A1 points; HQ plots
   (HQ, SUPPLY YARD, TRAINING) on the kit HQ and its yard; rivals enter from `A1.Lane.*`; police from
   `A1.PoliceBay.HighStreet`. Tutorial targets re-pointed to the new positions.
5. **Matchday on A2.** Gates, barriers, raids, guard and fan routes from the A2 points; crowds from
   `CityCrowd` (dressing) plus the backend's live agents; police vans at `A2.PoliceBay.1-4`.
6. **Away arrival on A4.** Train arrival, escort route to the East Gate, extraction at `A4.Extraction`.
7. **Build settings.** Add the persistent + A1-A4 scenes for player builds (WP1 note); APK size check
   against the 150 MB target with a real build.
8. **Checks.** New `newcity-hooligan` editor check: each mapped point exists, NavMesh path HQ -> every
   location, one Home cycle (recruit, train, defend HQ raid), one Matchday raid, one away arrival,
   isolated save round-trip. Captures from the game camera in A1/A2/A4.

## Out of scope for WP9

Police mode (WP10), world UI restyle (WP11), A5-A8, shop ownership/income, PlayFab/IAP/ads,
device validation (needs a phone run, not editor checks).

## Risks

- Hidden old-city assumptions (absolute vectors, `Locations[5]` offsets, road splines for police cars,
  `RtsBuildingVisibility` on old building tags). Mitigation: step 8 checks plus a grep of absolute
  `new Vector3(` positions in the 44 files before step 4.
- Cross-area raids: keep them data-only off-area in WP9; live cross-area agents are later.
- Performance: backend agents add to the 400k / 250-batch budget measured with dressing only.

## Progress

### Steps 1-3 done (12 Dec, editor only)

Change from the plan: the backend host is **the existing Gameplay scene itself**, not a prefab copy. Many
old systems test `scene.name == "Gameplay"`, so a copy would need edits in many files. Under the flag the
old-city roots are switched off at runtime (never saved) and A1 is loaded additively. Old backend edits are
5 guarded lines in `BattleManager` / `CityGameplay` (see Implementation_Status, WP9 steps 1-3).
Play-mode checks: bridge commands `wp9-home` (new city) and `wp9-oldcity` (regression, flag off), both
with the isolated save `Artifacts/NewCity/wp9-save.json`.

Next: step 4 (HQ plots on the kit HQ and yards, corners/recruit on A1 points, police from the A1 bay, WP12
markers for the task UI), then the player-facing entry.

### Step 4 done (12 Dec, editor only)

Home plots on the kit HQ and yards, police route on A1 roads (road area 3), WP12 Home task pins; RtsBuildingVisibility
off in the new city (it hid merged cells). wp9-home PASS 36/0, wp9-oldcity PASS 9/0, checks 71/0.

### Steps 5-6 done (12 Dec, editor only)

Matchday on A2 and Away arrival on A4 through `NewCityHooligan.Begin(area)`; checks `wp9-matchday` 32/0, `wp9-away` 32/0.
Next: area travel between A1/A2/A4 (exit lanes -> fade -> entry lane), the player-facing entry, build settings (step 7).
