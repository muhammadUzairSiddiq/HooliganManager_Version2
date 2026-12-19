# Hooligan Manager: project state (done / current / pending)

Last update: 20 Dec 2026, about 01:00 PKT, by the manager session. Update this file whenever state changes.

## Project
- Unity 6000.0.80f1 mobile RTS, landscape. Repo branch `m3-new-city`; GitHub origin is `muhammadUzairSiddiq/HooliganManager_Version2`.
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
- **WP14 steps 1-3** (b258c7cc..a3bd31ac, compile-checked, not yet run in Unity): new-city routing for Police/Hooligan, build list, UI motion/settings/Ads/Consent/Splash code, 4-currency economy.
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
