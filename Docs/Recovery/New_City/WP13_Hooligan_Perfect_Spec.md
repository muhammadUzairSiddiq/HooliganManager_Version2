# WP13: Hooligan mode "perfect" in the new city (spec for the Unity lane) - 19 December 2026

Status: **spec only, no code changed.** Written by a read-only side session from the repo docs and code (grep and small
reads). It is evidence for the Unity lane, not proof that anything runs. Nothing here was run in Unity.
Goal 3 of the developer's order: (1) Police 100%, (2) WP6b characters in game, **(3) this**. Do this after goals 1 and 2,
because T1 below depends on goal 2.

Read first (short): `Docs/AI_SCOPE_GUARDRAILS.txt`, `Assets/HOOLIGAN.md` section 4, `WP9b_Hooligan_City_Fit.md`,
`WP6b_Characters_Anims.md` sections 3, 5.5, 6.

## 1. Hard rules to carry over (do not break)

1. **Old screen UI is unchanged:** objectives panel top-left, news feed, selected squad bottom-left, command bar
   bottom-centre, fixed minimap bottom-right, compact top panel (cash, heat), crew panel. No new permanent screen.
   (HOOLIGAN.md M2 item 3 and section 4 "fewer screens"; WP9b section 3: only WP12 *world* pins and labels are new.)
2. **Only WP6b characters** in the new city. Old characters (James, Shanon, Ninja, Olivia, old `Fan_*`/Swat) must not be
   instantiated in any new-city scene. The existing check "no old-city character in new-city scenes" stays and is
   extended to "no WP6 `Fan_*`/`Police_Patrol` prefab either" once goal 2 lands.
3. **Every animation comes from `WP6b_Characters_Anims.md` section 5.5.** One event, one clip. **Nothing random:** no
   `Random.*`, `Choose(...)` or `Random.value` clip picks. (Timing jitter for pacing is fine, clip choice is not.)
4. **Backend ids, save keys and saves do not change.** `CityOperationType` names, `Corner.saveName`, `PlayerData` fields,
   `CityGameplay.Locations[i]` indexes (1 pub, 5 stadium, 7 rail side), HomeTerritory site ids 0/1/2 stay. Display
   names may change (WP9b did this for Home). The old city and old Gameplay scene stay untouched; everything is behind
   `NewCityHooligan.Active`.
5. Automated checks use isolated saves (`Artifacts/NewCity/wp9-save.json` pattern). Log each change in
   `Implementation_Status.md` with the real check output. Editor evidence only: **never claim Android/iOS validation.**
6. Do not add scope: shop/restaurant ownership, business income, district takeover, deep economy stay postponed
   (HOOLIGAN.md section 3, guardrail 26 Nov). Corners are a light hold-the-ground objective.
7. Preserve unrelated uncommitted changes (the Police files are being edited by `city-framework`).

## 2. Open decision for the developer (do not guess in code)

**Home crew colour conflict.** Guardrails line 2 (owner correction 26 Nov): "Home crew clothing is always green. Rival
firms have distinct clothing colours; police use blue." WP9b and WP6b dress the home firm **red** and rivals **blue**
(WP6b section 3 notes the WP12 tags are red home, blue rival, green police tag). Police "blue" also conflicts with the
WP6b hi-vis. This is a client rule vs an approved art direction. T0 asks the developer to confirm before more kit work;
the kit colours are data (`Home` `(0.66,0.08,0.07)` in WP6b), so changing them is cheap if the answer is green.

## 3. Requirement table

State key: **Works** (editor evidence in Implementation_Status), **Partial**, **Missing**. All "Works" are editor-only.

| # | Requirement | Client / owner source (short) | Current state | Evidence |
|---|---|---|---|---|
| R1 | Hooligan runs in the new city: Home A1, Matchday A2, Away A4 | "keep the existing Hooligan gameplay on the new areas" (developer, 12 Dec); WP9b "match the new city, all tasks" | **Works** (isolated save, `wp9-home` 54/0, `-matchday` 37/0, `-away` 37/0) | `NewCityHooligan.cs:330` `Begin(area)`; Status "WP9b steps 5-6" |
| R2 | Player-facing entry (not editor-only) | M1/M2 flow: Title -> New Game -> Home | **Missing**: entry is editor/dev only; no area-to-area travel, exit lanes only | Status "Open: ... no player-facing entry"; `NewCityHooligan.cs:330` |
| R3 | "Story" = separate strategic RTS tasks per Home, Matchday and Away | "'Story' means strategic RTS tasks, not text ... each separate" (HOOLIGAN.md log 05 Dec) | **Partial**: Home tasks are placed at real A1 doors; A2 and A4 reuse the old operation nodes at offsets from `Locations[]`, not at the WP9b doors | `NewCityHooligan.cs:286-303` `OperationSpot` returns false unless `Area == A1`; `CityOperationsSystem.cs:221-243` `CreateNodes` old landmark offsets |
| R4 | Home GROW: corners, hold/guard, recruit to 6, train, secure district, defend HQ | HOOLIGAN.md section 4 Home table; "recruiting, training, defending" (guardrails 26 Nov) | **Works** in A1 | `StreetTurfDirector.cs:48-51`; `HomeTerritorySystem.cs:100,482`; `wp9-home` |
| R5 | Matchday DEFEND: 3 raid waves, briefing + SEND, CHASE/HOLD, grade, guard approach, police cordons | "Matchday is the backbone ... more RTS decisions, more alive" (07-08 Dec) | **Partial**: runs on A2 points (PASS 37/0) but the verified path is "locations on points, crew at entry, orders moving". No evidence of a full raid wave -> CHASE/HOLD -> grade cycle in A2 | `MatchdayRaidDirector.cs:57,355`; Status step 5 |
| R6 | Away ATTACK: take their corners, ambush on the walk, win the away end, extract | HOOLIGAN.md Away table; "Away: prepared crew travels, stronger police, objectives, consequences" (Nov) | **Partial**: arrival + route + 3 corners verified; the full Away Matchday (taunt, ambush, 2 pushes, scorecard, extract on Platform 1 train) not evidenced in A4 | Status step 6 ("crew ordered to the level crossing"); `AwayMatchdayDirector`, `AwayExtractionSystem` |
| R7 | Management: recruit, train, recover, supplies, cash, reputation, morale carried over and saved | M2 item 5; "spend on recruitment, care and upgrades" (guardrails ~276) | **Partial**: backend works (`RecruitCost`, `d.Money`, `Reputation`, `FanMorale`); on A1 the HQ/Training/Supply pads show real upgrades. **Recruit/care UI and Away "recovery" have no new-city presentation check** (HQ crowd, recovery room). Pad 4 expansion has no backend | `HomeTerritorySystem.cs:482`; `CityOperationsSystem.cs:107-112` (op rewards); WP9b section 1 |
| R8 | Operations/tasks have visible, readable consequence | "Resources must have visible sources, uses and consequences" (Recovery Plan s15) | **Partial**: op rewards are applied (`CityOperationsSystem.cs:107-112`) but results should be 1-line feed + world marker, no popup | HOOLIGAN.md "UI rule: fewer screens" |
| R9 | Character quality: WP6b only, no old characters | developer goal 2; WP9b section 3 "every Hooligan unit is a WP6 character" | **Partial**: `NewCityHooligan.cs:61-66` already names `WP6b_*_Home/Rival/Neutral/Police_*`, and 32 WP6b prefabs exist in `Assets/NewCity/Art/Prefabs/Characters`. Last verified evidence is for WP6 `Fan_Home_A/B/C/F`, `Fan_Rival_A/B`, `Police_Patrol` (Status "step 4"). WP6b switch is **not yet verified** and belongs to `city-framework` goal 2 | `NewCityHooligan.cs:61-66,75` |
| R10 | Animation: no random, one clip per event | "more animations/models"; "natural stride-matched animation" (07-08 Dec, Dec); WP6b section 5.5 and 6 | **Missing**: random picks remain | `AgentAnimController.cs:81` (`Random.value<.65f` Police Run), `:141-146` `Choose`, `:268-270` random cheer/downtime, `:283` random strike, `:336` hit fallback, `:360` random fall |
| R11 | Task clips: Treat/Pickup/Talk/Watch use the right clip | WP6b section 5.5 rows "Task Treat / Pickup / Talk / Watch" | **Missing**: wrong-context clips; AC_Fan/AC_Police lack MX/BL/PA states for Hooligan tasks | WP6b section 6 items 2-3; `MixamoRolePipeline.cs:168`, `NewCharacterPipeline.cs:164` |
| R12 | Crowd/Matchday atmosphere: supporters, rivals, police vans, barriers, all at once, no pop-in | "Proper crowd density and atmosphere on matchdays" (client, Dec); "bodies popping away, supporters walking in one line then jumping" (07-08 Dec) | **Partial**: crowd records follow streets; supporter group counts use `Random.Range(6,13)` (count, fine); kit mix must be 50/50 by model, not random clip | `StadiumMatchdayActivity.cs:523,538,553`; WP6b section 3 roles |
| R13 | Territory read from the world (bunting, flags, kerbs, tags), switched by corner state | WP9b section 2 | **Partial**: bunting, flags, kerbs per corner work (A1/A2/A4). **Missing:** scarves in windows, wall tags; kerbs are square blocks; A2 corners get no kerb strips | Status "WP9b step 5" Remaining; WP9b "Steps 5-6" |
| R14 | Taxi/fast travel is a real cab with a WP12 pin, no ground circle | WP9b sections 3-4 | **Partial**: still the old camper-van model at the A1 cab bay | Status "step 4 Remaining" |
| R15 | HQ build feedback: WP12 outline + progress panel, no old dashed circle | WP9b section 3 | **Partial**: old dashed build circle still shows at the HQ build point | Status "step 4 Remaining" |
| R16 | Crew behind buildings is visible (camera / visibility) | "buildings never hide the crew; crew always findable" (HOOLIGAN.md M2 item 2) | **Missing** in new city: `RtsBuildingVisibility` is off (it hid 64 m merged cells), no see-through cue yet | Status "WP9 step 4" Gap |
| R17 | RTS controls reliable (select/add/remove, MOVE, ATTACK, GUARD, PATROL, RETREAT, STOP; selection persists) | HOOLIGAN.md M2 item 1; Recovery Plan s10 | **Partial**: `wp9-home` covers selection + a move order + WP12 order arrow. Not verified in the new city: the "exact client sequence" (Brick/Dex), GUARD hold-and-return, PATROL loop, split orders | Recovery Plan s10 "Exact client sequence" |
| R18 | Persistence: crew, money, rep, morale, injuries, heat carried Home -> Away -> Home | M2 item 5 | **Partial**: isolated-save tests set state; no check that area travel keeps them (no area travel exists, R2) | Status step 6 |
| R19 | Performance/package: player builds load WP12 and character prefabs | WP9 step 7 | **Missing**: prefabs load through `AssetDatabase` (editor only) | `NewCityHooligan.cs:75` (`UnityEditor.AssetDatabase.LoadAssetAtPath`) |
| R20 | Isolated checks cover all of the above | AGENTS.md "Use isolated saves for automated checks" | **Partial**: `wp9-home/matchday/away/oldcity` exist (editor) | `Assets/Scripts/Editor/NewCity/NewCityHooliganPlaytest.cs` |

## 4. Task list for the Unity lane (priority order)

Sizes: S under 2 h, M half a day, L a day or more. Run one batch of tasks, then **one** test + capture round
(developer's usage rule). Every task ends with an isolated-save check and an `Implementation_Status.md` entry with the
real output. Files are under `Assets/Scripts/` unless stated.

### T0 (S) Confirm the home colour with the developer
- Files: none (decision). Then data only in the WP6b kit materials.
- Accept: written answer logged in Implementation_Status; the kit colour data matches it. R: section 2.

### T1 (M) WP6b characters verified in all three Hooligan areas (depends on goal 2)
- Files: `NewCity/NewCityHooligan.cs` (lines 61-66 names), `Editor/NewCity/NewCityCharacterSetup.cs`,
  `Editor/NewCity/NewCityHooliganPlaytest.cs`.
- Do: crew/recruits = `WP6b_*_Home` (Josh_Home as the firm leader), rivals = `WP6b_*_Rival` (Josh_Rival = rival leader),
  fans/pedestrians = Home/Rival/Neutral mixed 50/50 **by model**, stewards = Brian Steward, police = `Police_Foot`,
  `Police_Riot`, `Police_Handler`, mounted. Remove every old and WP6 `Fan_*` reference in new-city paths.
- Accept: `wp9-home/matchday/away` PASS with 0 console errors **and** a new assertion "0 non-WP6b character prefabs in
  loaded new-city scenes"; same member always the same body (no re-roll on reload). R9.

### T2 (M) Remove all random animation choice from `AgentAnimController` (WP6b section 6 item 1)
- Files: `Battle/AgentAnimController.cs` (lines 81, 141-146 `Choose`, 268-270, 283, 336, 360), `Battle/AgentAnimParams.cs`,
  `Battle/SupporterGestureAnimation.cs` / `Battle/CityLandmarkWork.cs` if they pick clips.
- Do: combo counter n mod 3 -> `Punching`, `Cross Punch`, `Punch Combo`; `Mma Kick` finisher below 20 % target
  health; reaction by hit zone (`Hit To Body`/`Rib Hit`/`Head Hit`), no random fallback; fall by direction/strength
  (`Falling Back Death`, `DeathFallForward`, `Shoulder Hit And Fall`); `MX_Writhe_Ground` when down; cheers by event
  (Chant `Rallying`, Goal `Cheering`, Kick-off `Clapping`, Rival in range `MX_Taunt`, Fight won `Standing Fist Pump`, Match
  won `Victory`); Downtime = Idle; Match lost `MX_Defeated`; Police Run by chase target only.
- Accept: grep `Random\.|Choose\(` in `AgentAnimController.cs` finds no clip picks; a Play check that fires each event
  and asserts the state name. R10.

### T3 (M) Task clips and controller states (WP6b sections 5.5, 6 items 2-3)
- Files: `Assets/NewCity/Art/Characters/**/AC_Fan.controller`, `AC_Police.controller` (add MX/BL/PA states with trigger
  names matching the WP6 pattern), `Editor/MixamoRolePipeline.cs:168`, `Editor/NewCharacterPipeline.cs:164`,
  `Battle/CityLandmarkWork.cs`.
- Do: Talk -> `MX_Talk` (QUEUE, REGROUP); Watch -> `MX_Look_Around` at lookout points (WATCH, PATROL, SCOUT); Treat ->
  `MX_Kneel_Down` then `MX_Kneel_Idle` (Foot IK on); Pickup -> `MX_Pick_Up`.
- Accept: every `CityOperationType` that runs a worker shows its mapped clip in a Play check (log state name per op);
  no `Clapping` during Treat. R11.

### T4 (L) Move A2 Matchday and A4 Away tasks to the WP9b places (R3)
- Files: `NewCity/NewCityHooligan.cs` (`OperationSpot` 286-303: add A2 and A4 branches; `JobCopy` 306 names for those
  areas), `Battle/CityOperationsSystem.cs` (`CreateNodes` 221-243, `Place` 245+), `NewCity/CityPointIds.cs`.
- Do: use the WP9b section 4 tables. A2: The Firm Pub, fan zone, Matchday Grill, ticket windows, North Gate, stadium
  approach, to-the-station lane. A4: Platform 2, taxi rank, station cafe, clock tower, level crossing, crossing corner,
  Platform 1 (extraction). Display names match the place; `CityOperationType` ids unchanged. Pins only (WP12
  `UI_TaskPin_Matchday` / `_Away`), no ground text.
- Accept: per-area check: each op node within 3 m of its CityPoint, on NavMesh, reachable from crew entry
  (`PathComplete`), 0 nodes at old offsets; all 9 op types present; 0 console errors. R3.

### T5 (L) Full Matchday cycle on A2, evidenced
- Files: `Editor/NewCity/NewCityHooliganPlaytest.cs` (new `wp13-matchday` command), `Battle/MatchdayRaidDirector.cs`,
  `Battle/MatchdayCoach*.cs`, `Battle/StadiumMatchdayActivity.cs` only if a defect is found.
- Do: with an isolated save, run prep -> arrival -> 3 raid waves (HQ/pub/fan route, 25/95/165 s) -> briefing + SEND ->
  CHASE/HOLD -> full time scorecard and grade, with the crew defending by GUARD. Time-accelerate, do not fake results.
- Accept: PASS log shows each wave, repelled/lost outcome with the cash/rep/morale deltas of HOOLIGAN.md section 4
  (`RepelCash 150`, `RepelReputation 2`, `RepelMorale 3`, chase +60/+1 rep), grade posted to the feed (no popup),
  save round-trip keeps them. Police stop both sides on arrests (26 Nov rule) asserted once. R5, R12.

### T6 (L) Full Away cycle on A4, evidenced
- Files: `Editor/NewCity/NewCityHooliganPlaytest.cs` (`wp13-away`), `Battle/AwayMatchdayDirector.cs`,
  `Battle/AwayExtractionSystem.cs`, `NewCity/NewCityHooligan.cs`.
- Do: arrive by train (Platform 2), take a corner, taunt, ambush on the walk to the away end (use the **A4 route that
  stays off the track bed**), kick-off presence bonus, two pushes, scorecard with EXTRACT, extraction on Platform 1
  (hold 8 s), left-behind crew hurt/arrested, state saved, return Home.
- Accept: PASS log with each reward from HOOLIGAN.md Away table (`+100/+2`, `+150/+3`, `+125/+2/+3`, `-3 rep -6 morale`
  on loss); extraction ends the trip; reloading keeps `PlayerData.AwayMatchday`. R6, R18.

### T7 (M) Player-facing entry and area travel
- Files: `NewCity/NewCityHooligan.cs`, `NewCity/AreaLoader.cs`, the existing title/mode-select scripts (find via
  `grep -rn "Hooligan" Assets/Scripts/UI`), build settings list.
- Do: New Game / Continue starts Home in A1 for new-city builds (flag-controlled so the old city keeps working);
  stadium sign / travel order fades A1 -> A2 (Matchday) and Away destination -> A4 using the existing exit lanes; HQ
  state keeps running off-area and reports through the feed (WP9 plan "Areas").
- Accept: a Play check goes A1 -> A2 -> A1 -> A4 -> A1 with crew, money, reputation, morale, heat unchanged except by
  game events; old-city path `wp9-oldcity` still PASS 9/0. R2, R18.

### T8 (M) RTS control proof in the new city
- Files: `Editor/NewCity/NewCityHooliganPlaytest.cs` (`wp13-rts`), `Battle/AgentSelectionManager.cs` only if a defect.
- Do: scripted run of the "exact client sequence" (Recovery Plan s10) with 2 members; GUARD holds then returns after a
  fight; PATROL A<->B loops 2 cycles; STOP, RETREAT; split orders; selection persists after each order.
- Accept: PASS with each assertion logged. R17.

### T9 (M) Management proof and presentation (HQ, recruit, train, recover)
- Files: `Battle/HomeTerritorySystem.cs:482` (recruit), `Battle/CityOperationsSystem.cs:107-112`,
  `Editor/NewCity/NewCityHooliganPlaytest.cs` (`wp13-manage`), the HQ crowd spawn in `NewCityHooligan.cs`.
- Do: recruit at the HQ door (cash debited once, new member is a WP6b Home body, roster cap shown by feed reason),
  train on Pad 2 (stat change visible, crew animates), recover on the supply/HQ route, FIRST AID op restores health.
  Costs and results as one-line feed entries (no popup). Pad 4 stays unbuilt (no backend, no UI).
- Accept: PASS with before/after `Money`, `Reputation`, `FanMorale`, roster count, heat; failures report a reason
  (no cash, capacity, busy member). R7, R8.

### T10 (M) Visibility and polish defects already known
- Files: `Battle/RtsBuildingVisibility.cs` (new-city mode: do not hide merged cells; use a see-through ring/pin cue),
  `Battle/HomeTerritorySystem.cs` (hide old dashed build circle under `NewCityHooligan.Active`),
  taxi: replace the camper van with a kit taxi (WP5 vehicles, `Docs/Recovery/New_City/WP5_Vehicles_Props.md`) at the
  A1 bay and A4 rank, `NewCity/NewCityWorldUIAdapter.cs`.
- Accept: capture-free assertions: crew behind a building has a visible ring/pin; no `Build circle` object active in
  A1; taxi mesh is not the old van. R14, R15, R16.

### T11 (M) Street dressing remaining (WP9b section 2)
- Files: `Battle/StreetTurfDirector.cs`, `Editor/NewCity/*Dresser*.cs` (turf sets), WP4/WP5 prop prefabs.
- Do: kerb-shaped painted strips (not blocks), scarves in windows and wall tags per owned/rival corner, A2 corners
  moved or given kerb strips. Switched by `corner.ours`, no new save data.
- Accept: existing per-corner checks plus "each corner has kerb strips and tags in both states". R13.

### T12 (M) Player-build safety (WP9 step 7)
- Files: `NewCity/NewCityHooligan.cs:75` (no `UnityEditor` in a player build), prefab references or Addressables,
  build settings scenes, `Docs/Recovery/Implementation_Status.md`.
- Accept: a development build loads WP12 pins, WP6b prefabs and A1-A4 (editor `BuildPipeline` check). **Report it as a
  build check only; no Android/iOS device claim.** R19.

## 5. Order of work and the one test round

1. T0 now (a question). 2. After goal 2 lands: T1, T2, T3 (one batch). 3. T4, T10, T11 (one batch). 4. T7, T12.
5. T5, T6, T8, T9 as the checks that prove it, run in **one** isolated-save round. 6. One capture round at the
   `wp12_close_2400x1080.png` angle for A1, A2, A4. 7. Log everything and state remaining work.

## 6. Done means

Hooligan mode is "perfect in the new city" when: all of R1-R20 read Works with evidence; Home, Matchday and Away each
complete their task cycle from a player-facing start with saves carried across; the old UI is untouched; only WP6b bodies
appear; no random clip; and Implementation_Status lists what is verified in the editor and what is not (no device
claim).
