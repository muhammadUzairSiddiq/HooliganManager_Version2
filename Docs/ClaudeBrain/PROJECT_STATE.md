# Hooligan Manager: project state (done / current / pending)

Last update: 20 Dec 2026, about 07:45 PKT. **Work stopped for the PC move; read `GLOBAL_HANDOFF.md` first** (the 20 Dec developer issues, what is done and what is pending). Update this file whenever state changes.

## 22 Dec: new PC
- **Engine is now Unity 6000.7.1f1** (developer's choice; was 6000.0.80f1). Script port done, runtime compiles 0 errors
  offline; details and remaining checks in `Docs/Recovery/Implementation_Status.md` (top).
- This Claude session is the **session manager** (developer, 22 Dec). The old PC lanes (unity-lane, hooligan-spec,
  hooligan-tests) do not exist here; new lanes are started from this session and listed below when they exist.
- Old-PC-only items still missing here: portable Blender, `D:\Tools\Mixamo_Downloads`, the 4 gitignored >100 MB meshes.

## Project
- Unity mobile RTS, landscape (6000.7.1f1 since 22 Dec). Repo branch `m3-new-city`; GitHub origin is `muhammadUzairSiddiq/HooliganManager_Version2`.
- People:
  - Developer: Uzair, who writes Roman Urdu. Reports go to him in short Roman Urdu with percentages.
  - Client: O Kilic. The client's words drive design (see `Docs/Recovery/Sources/`).
- Milestones:
  - M1 done.
  - M2 approved and paid on 8 Dec.
  - **M3 is now:** the new city Harbourne (areas A1-A4), the complete Police mode, Hooligan mode moved to the new city, and the WP6b Mixamo characters with the old characters removed.
  - M4: polish, device QA and store delivery.

## Done
- **WP1-WP5:** persistent scene and area loader, greybox A1-A4, CC0 asset library, the Blender building, stadium and station kits, and vehicles and props.
- **WP6b:** Mixamo characters and the clip map. The old WP6 people prefabs are removed (commit 208fad94), and the old-character scan passes, baked crowds included.
- **WP7/WP8:** A1-A4 dressing.
- **WP9:** Hooligan mode in the new city. Home 64/0, Matchday 43/0, Away 43/0 (round 3/4).
- **WP10:** Police mode in the new city: team commander, one-tap control, arrests and custody. The only fail in each area is P6 hand IK.
- **WP12:** World UI.
- **WP13** (Hooligan perfect): matchday 16/0, rts 21/0, manage 13/0.
- **New-city player entry:** marker `Assets/Resources/NewCityHooliganEntry.txt` (07fe174e). The developer had been playing the OLD city before this.
- **WP14 steps 1-3** (b258c7cc..1a37118c; round 3 frontend-flow 31/0 incl. economy, editor only; GDPR/Splash scenes + MonetizationConfig.asset built): new-city routing for Police/Hooligan, build list, UI motion/settings/Ads/Consent/Splash code, 4-currency economy.
- **WP14 front-end batch** (b258c7cc): Login (PlayFab guest with offline fallback), MainMenu, Mode select, Shop, plus EconomyService, DailyRewards and IapService. frontend-flow passed 18/0 in editor Play.
- **GitHub:** a cleaned history is pushed to `origin/m3-new-city` (7b085328). The 4 combined meshes over 100 MB are gitignored.

## In progress (20 Dec)
- **unity-lane:** WP14 step 1.
  - Copy in the UI motion, responsive and settings code and the monetization, GDPR and Splash code, which are in the scratchpads.
  - Route the menu's Police button to the NEW city; it still opens the old PoliceCityMode.
  - Add NewCity_Persistent and A1-A4 to the build list.
  - Then steps 2-3: the AppLovin MAX import, the MonetizationConfig asset, and the economy connected end to end.
- **hooligan-tests:** the wp13 away fix, in its scratchpad.
  - The director must not stall after a squad wipe: apply a crew-loss consequence, then go on to kick-off.
  - Rebalance the ambush and check why only 4 travellers spawn.
- **Main repo reconcile:** DONE 20 Dec 02:00. Main repo = origin at a3bd31ac; backup branch `backup/m3-pre-reconcile-20dec`.

## Pending
- **M3 fixes:**
  - P6 hand-IK peak: 0.06 m against a 0.05 m limit.
  - wp13 away (above).
  - The `checks` rerun.
  - Perf: about 50 KB GC per frame (TMP world labels rebuild each frame). Profile in a dev build, not the editor.
- **WP14 steps 4-6:**
  - Full-HD UI art kit (Blender or procedural), and the redesigned menu, mode select, shop, popups and loading screens using the motion library.
  - Settings popup in the scenes.
  - Relaxing CC0 music swap, with each source logged.
  - Responsive pass at 1672×941, 2400×1080, 2778×1284 and 2048×1536.
  - One Play check of the whole flow, plus profiler numbers.
- **Blocked on the developer:** the PlayFab title ID, the IAP product IDs, and the AppLovin SDK key and ad unit IDs. Placeholders are in MonetizationConfig.
- **Later:** areas A5-A8, device QA (Android/iOS). Never claim device validation from editor checks.

## Sessions (Claude desktop, linked to the manager)
- `unity-lane`: the ONLY Unity editor owner. It runs rounds, commits locally, and logs in `Docs/Recovery/Implementation_Status.md`.
- `hooligan-spec` and `hooligan-tests` (Sonnet): code writers. They write in their scratchpads while a Unity round runs; files are copied in between rounds.
- `city-assets`, `city-props` and `city-buildings`: art lanes, now closed. `city-framework`: retired.
- Manager: coordinates only. Its handoff is `Docs/Recovery/New_City/Manager_Handoff.md`.

## Key docs
- `Docs/Recovery/Implementation_Status.md`: every change, with test evidence. This is the source of truth for evidence.
- `Docs/Recovery/New_City/Production_Plan.md`: WP table and decisions log.
- `Docs/Recovery/New_City/Manager_Handoff.md` and `Unity_Lane_Handoff.md`: restart points.
- `Docs/Recovery/New_City/WP14_Frontend_Monetization_UI.md`: the current scope.

## Log 20 Dec (manager)
- 6b42b4c9: frontend-entry 32/0 (editor). GDPR/Splash hops work, and menu Hooligan/Police New+Continue enter the new city on A1. Fixed UiScreenTransition dropping queued loads.
- unity-lane is copying in: the per-frame GC/TMP fix, the settings popup builder, the procedural UI kit with UiKitTheme, the P6 PoliceBody fix, and the wp13 away HandleWipe fix with rebalance. One round follows.
- hooligan-tests: the responsive pass. LandscapeUI canvases use reference 1600×900 match height, with edge anchors under SafeArea, plus a Responsive Check at 4 resolutions.
- Waiting for the developer's approval: the AppLovin MAX download and the Kenney CC0 music download.
- b768f51c (editor):
  - frontend-entry 38/0, including settings.
  - WP9 Home 64/0.
  - P6: A1 0.016 m and A3 0.021 m PASS, A2 0.056 m FAIL. hooligan-tests is on it.
  - Police New saves at start.
  - GC: no measurable drop in the editor, so a dev-build profile is needed.
  - UI kit: btn_primary and icon_cash went back to hooligan-spec.
  - The wp13 save has 4 recruits by harness design.
  - Round 6 (wp13 away + responsive) is running.
- Round 6 (editor, uncommitted at report time):
  - wp13 away 9/1: the wipe no longer stalls.
  - away-strong 12/1.
  - The only fail is extraction (the test scope does not meet the prerequisites).
  - Responsive 26/2: a hidden legacy LoadGame object, a false positive.
  - frontend-flow 31/0, frontend-entry 38/0.
- Decision: a crew wipe means the trip is LOST. Extraction is skipped, the mission step is marked failed and replayable, and the campaign continues. The harness seeds turf/rivals so away-strong can test EXTRACT. The responsive check skips inactive objects.
- 0fb3d5c4, rounds 6-8 (editor):
  - Responsive 28/0, frontend-flow 31/0, frontend-entry 44/0.
  - wp13 away 10/0 (TRIP LOST).
  - away-strong 12/0, but the crew was still wiped, so the extract path is unproven (hooligan-tests).
- Police round 7: A1 33/0, A3 40/0, A2 33/4 (P23 horse, P12, P6 pair state, P8). This regression came after p6b, and P6 reading 0.000 m is suspicious (hooligan-tests).
- Police HUD and MainMenu 4:3 layout bugs went to hooligan-spec.
- 03:47 safety net:
  - Round 9 had not been reported, so unity-lane was told to resume.
  - Queued for the same round: hooligan-tests r8 (P6 metric, deterministic Police, away-strong diagnostics) and hooligan-spec wp14kit2 and wp14lay (kit rework, 4:3 layout).
- 082df16e, round 9 (editor):
  - Police A1 33/0, A2 39/0 twice, A3 40/0. The P6 peak is ≤0.003 m (fixed).
  - A2 runs still diverge (grade C vs B), so the AI RNG needs seeding (hooligan-tests).
  - away-strong 13/1: the only fail is the extraction hold, 0/8 s (hooligan-tests).
  - UI kit rework OK. 4:3 MainMenu and Police HUD fixed. Responsive 28/0, entry 44/0.
- Next: hooligan-spec is on WP14 step 4, the redesigned screens (MainMenu, mode cards, Shop, Loading, Login/GDPR) using UiKitTheme.
- Queued for unity-lane:
  - Round 10: hooligan-tests r9 (extraction seed fix: mission 3 needs 3 rivals; SimRandom determinism).
  - Round 11: hooligan-spec WP14 step 4 screen redesign (UiKitSkin, CurrencyBar, MainMenu top bar/PLAY/mode cards, Shop, Loading, GDPR), with captures at 2400×1080 and 2048×1536.
- 38e92cd5, round 10 (editor):
  - away-strong 13/1. Extraction unlocks, but the crew stays 118 m from ARRIVAL. Decision: one-tap EXTRACT auto-walks the crew back (hooligan-tests).
  - Police A1 and A3 pass.
  - A2 is still non-deterministic. The first split is the SEND to FIGHT unit pick; P6 chain order fails in both runs (hooligan-tests).
- 48264d05, round 11 screen redesign: flow 31/0, entry 55/0, responsive 24/4 (mode-select overlap). Five layout faults went back to hooligan-spec: full-bleed background, top bar ghost tile, modal hiding the menu, Shop single frame, Shop 4:3 fill.
- 2f5f33cf, round 12:
  - Police A1 33/0, A3 40/0, A2 39/1 on both runs (different fails). The SEND pick is now stable.
  - A2 escorts waited up to about 110 s for the van, so the A2 van route needs a fix (hooligan-tests).
  - away-strong went back to the wipe branch because the away fight is unseeded, with 12 enemies near one member (hooligan-tests).
- f4c0c397, round 13: responsive 28/0, flow 31/0, entry 55/0. MainMenu is good. Remaining faults (hooligan-spec): the mode-select cards are off centre and the panel is empty on 4:3; the Shop frame stops at 78% width and 72% height.
- 773b9a97, round 14: UI OK (responsive 28/0, flow 31/0, entry 55/0; mode select centred; Shop is one frame). Minor polish of the Shop daily row went to hooligan-spec.
- 355d5106, round 15:
  - Turf holders did 90% of the away-walk damage. Decision: put them under the Scaled() cap.
  - away-strong 13/2: one-tap EXTRACT doesn't move the crew.
  - A2 escorts still hit the 120 s give-up, and the staged van probably never spawned.
  - A3 has 1 pair mismatch.
  - All of these went to hooligan-tests.
- Waiting for the next unity-lane round: hooligan-spec's Shop polish (scratchpad `wp14r14/Assets/Scripts/Shop/ShopController.cs`; no rebuild needed; recapture the shop).
  - It is sent together with hooligan-tests' next batch.
  - hooligan-spec is now reskinning the in-game HUDs with the kit.
- Round 16 is running: hooligan-tests r15 (turf holder cap, per-member EXTRACT retry with refusal log, VanFor rewrite with a growing escort tolerance, A3 mismatch over 0.5 s) plus the Shop polish.
- Round 17 is queued: hooligan-spec's in-game HUD kit reskin (UiKitHudSkin; tint mirrored so the selection stays visible; allocation-free rescan).
- 20 Dec: the developer approved downloads. AppLovin MAX 9.7.1 is downloaded (official GitHub; the source is logged in WP14), and the import goes to unity-lane.
  - Kenney has no background tracks, so the music is generated procedurally (hooligan-spec).
- The music generator is ready (hooligan-spec scratchpad wp14mus).
  - Tracks: Menu_Calm (70 BPM), Gameplay_Calm_A and Gameplay_Calm_B (80 BPM), at -16 LUFS, with seamless loops.
  - Wiring goes through the GameFeedbackProfile.
  - Queued for unity-lane together with the AppLovin import.
