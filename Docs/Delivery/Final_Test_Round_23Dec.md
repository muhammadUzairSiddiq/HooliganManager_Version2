# Final test round, 23 December (run list for unity-lane)

One round at the end, in this order. Everything here is **editor or Windows-build evidence only**; no result counts as a phone result. Commands go through the bridge (24 Dec: `Temp/utmp-cmd.txt` is polled first, the old `.utmp/newcity-command.txt` still works; if a file is locked the bridge moves it to `.done` or empties it); the result of each is in `Temp/utmp-status.txt` (also copied to `Artifacts/NewCity/editor-status.txt` when that file is writable) and the check's own report in `Artifacts/NewCity/` (or the file named below). Isolated saves only. If a step fails, note it and continue unless the step says STOP.

PASS wording below: "N/0" means N checks passed, 0 failed. Numbers marked (ref) are the last recorded result in `Docs/Recovery/Implementation_Status.md`; later fixes should be at least as good.

Owners: **police-lane**, **perf-lane**, **ui-juice-lane**, **ui-crowd-lane** (progression, result modal, crowd events), **ui-design-lane**, **android-lane** (mobile tooling, settings, build), **unity-lane** (runs everything and owns the Hooligan flow checks).

## 0. Pre-flight (no editor)
| Step | PASS | Owner |
|---|---|---|
| `powershell -File Docs/ClaudeBrain/tools/player-compile.ps1` and `-Head` | 0 errors in android/ios x dev/release | android-lane |
| Editor refresh (`refresh`), then read the console | 0 `error CS`; no red errors on load | unity-lane |
| Close every other lane's uncommitted work first (commit or stash by owner) | working tree matches what is being tested | manager |

## 1. Applies and bakes (these change assets; commit the results after)
| Order | Command | PASS | Owner |
|---|---|---|---|
| 1.1 | `stream-split`, then `stream-split:apply`, `stream-layout:apply`, `streamer-setup` | each reports OK; A1-A4 side by side; no overlapping area bounds | perf-lane |
| 1.2 | `crowd-atlas-rebake`, then `crowd-relink:apply` (always after the rebake) | log "OK"; WP6b libraries have no null poses (Home 772 variants) | perf-lane |
| 1.3 | `shader-warmup:build` | `shader-warmup.txt` shows a non-zero variant count; asset `Assets/Resources/ShaderWarmup.shadervariants` exists | android-lane |
| 1.4 | `mobile-import:audit`, read the report, then `mobile-import:apply` | audit lists counts and the NOTES list; apply finishes without errors; commit importer `.meta` changes. Check the "Read/Write was ON" notes before building | android-lane |
| 1.5 | `size-audit`, then `size-audit:apply` | `size-audit.txt` has estimated size, top 20 assets, unreferenced Resources list (report only) | android-lane |
| 1.6 | `perf-materials`, `perf-lod`, `perf-static:A1..A4`, `perf-textures` in audit mode first; `:apply` only if the report asks for it | no new missing-material or LOD errors | perf-lane |
| 1.7 | `wp6b-portraits`, `music-profile` if the art/audio lanes changed them | OK | unity-lane |
| 1.7b | `loading-art:capture` (after 1.1 stream layout; two Play runs: police phase = A1 high street, A2 stadium plaza, A3 town hall, A4 station yard at dusk + Police van line + officer line close-up; home phase = Hooligan crew walking + crew close-up; every image gets the painterly key-art pass; `:police` / `:home` runs one phase) | `Artifacts/NewCity/Captures/LoadingArt/_loading_art.txt` has `shot` lines and no FAIL; `Assets/Resources/LoadingArt/Hooligan` and `/Police` have 6 PNGs each + `manifest.txt` (12 lines); import shows ASTC 6x6 on Android/iOS, max 2048, Read/Write OFF; look at all 12: no HUD, no 3D text, painted (not photo) look that matches the menu key art, warm vs cool grade. Commit PNGs + metas + manifest | ui-juice-lane |
| 1.8 | Re-run `refresh`; console clean after all the re-imports | 0 errors | unity-lane |

## 2. Start the shader recording (needed for the final warm-up collection)
`shader-warmup:record` clears the editor's variant tracker. Do not stop or restart the editor between this step and step 4.3, and keep the Game view visible while Play runs.

## 3. Hooligan mode (editor Play, isolated save)
| Order | Command | PASS (ref) | Owner |
|---|---|---|---|
| 3.1 | `frontend-entry` (Splash > GDPR > Login > Main menu > Hooligan/Police New + Continue) | 63/0, world UI 0, old characters 0 | unity-lane |
| 3.2 | `wp9-home` | 66/0, no console errors | unity-lane |
| 3.3 | `wp9-matchday` | 45/0; fans, chants and police phases visible | unity-lane |
| 3.4 | `wp9-away` | 45/0 | unity-lane |
| 3.5 | `wp9-fight` (A1 home crew attacks a rival corner) | all checks pass: captures, damage, routing; hit-stop/flash do not break the flow | unity-lane |
| 3.6 | `wp13-matchday`, `wp13-away`, `wp13-away-strong`, `wp13-rts`, `wp13-stream` | each 0 fails; `wp13-away-strong` 18/0 (EXTRACT reached) | unity-lane |
| 3.7 | `ftue-hooligan` (first-session guide) | 0 fails; every step completes by pressing the real control | ui-crowd-lane |
| 3.8 | `economy-wp16` | 35/0 (ref) | unity-lane |

## 4. Police mode
| Order | Command | PASS (ref) | Owner |
|---|---|---|---|
| 4.1 | `wp10-a1` | 34/0 (ref) | police-lane |
| 4.2 | `wp10-a2` | 40/1 or better; P23 horse moves, P12 screenplay, police line present | police-lane |
| 4.3 | `wp10-a3` | 41/0 (ref) | police-lane |
| 4.4 | `wp10-a4` | arrest chain happens (not 0 of 0), no `PoliceRenderBudget` null-mesh errors | police-lane |
| 4.5 | `wp10-stream` (Police streaming A1>A2>A1>A3>A1>A4>A1) | 19/0; worst frame while loading < 100 ms editor; NavMesh under camera at each stop | perf-lane |
| 4.6 | `ftue-police` (7-step Police tutorial) | 19/0 (ref) | police-lane |
| 4.7 | After 3 and 4 are done: `shader-warmup:save` | `shader-warmup-record.txt` says "merged N new variants" (not FAIL); commit the asset and its `.meta` | android-lane |

## 5. Progression and economy
| Order | Command | PASS | Owner |
|---|---|---|---|
| 5.1 | `progression-police` (and the Hooligan progression check once ui-crowd-lane adds one) | levels unlock one feature at a time; old campaigns start fully unlocked; `OnUnlocked` fires | ui-crowd-lane |
| 5.1b | `progression-police` L1-L7 (police-lane, written 23 Dec, NOT yet run): fresh isolated save, lessons forced on; each level reaches its goal with only its taught orders open | **expect 0 FAIL**; about 50 PASS (3 per level for start/ended/saved plus the per-level checks: L1 one team + no briefing + only MOVE open, L4 point between groups reachable and SEPARATE accepted, L5 rowdy lads appear only after the patrol, L6 at the stadium, L7 nothing locked and ladder over); the exact number is whatever the report prints, never reported before it runs | police-lane |
| 5.1c | Police list for the same round, none run yet: `wp10-a1` (P2b: no unit above the street, highest y printed), `wp10-a2`, `wp10-a4`, `wp9-fight` (damage dealt, rout, 0 errors), `wp9-matchday` (fans visible in captures 32-35, INFO crowd lines), `ftue-police` (step 4 SEPARATE: fix = Issue now widens the NavMesh search 8 m -> 30 m and reports PUSH to OnOrder; if still stuck, send the logged group positions) | per row in section 4 | police-lane |
| 5.1d | Police lesson soft-lock review (police-lane, code only, not run). Cases handled: wrong tap or nothing selected -> after 20 s without an order the coach line repeats (radio + toast); target lost (L3 runner gone, L4 both groups gone) -> 'we lost him', lesson ends as a RETRY (button repeats the same lesson); clock runs out -> RETRY, never a free pass (`Finish` forces failed unless `LessonPassed`; L7 keeps its own scenario end); L1 shopkeeper gone -> fixed post position; L2 group gone counts as calmed; L3 van cannot path or booking never happens -> 40 s after the arrest the lesson ends; L6 SUPPORT is only possible while another team needs help, so 25 s after the group moves on the lesson ends anyway; pause/background keeps the process (clock uses Time.time, so a long pause may run the clock out = retry); app killed mid-level -> progress is saved only on completion, so the level restarts cleanly. Not covered: a manual check of retry after a timeout | per level the report card shows NEXT = same lesson after a failure, no dead end | police-lane |
| 5.1e | `lessons-later` (police-lane, written 24 Dec, NOT run): Police lessons L8 container yard (A7), L9 church square escort (A8), L10 promenade kettle (A5), played after L7 and offered only while the area is streamed (`CityWorldLayout.LiveLaterAreas`, empty today). Smoke test: each lesson started on an isolated save, teams, groups, one objective, no briefing, 25 s without failure | while the areas are not live the report says `SKIP` per lesson (not a pass). Once an area is live: about 8 PASS per lesson, 0 FAIL, console errors 0. Then by hand per lesson: L8 BLOCK two gates and DISPERSE through the third; L9 ESCORT the away fans out and put the mounted unit at the market cross; L10 two SEPARATE lines (or a line and a van) round the firms, ARREST both ringleaders. Gate/point offsets are placeholders from CityPointIds and need tuning on the baked area. Report `Artifacts/NewCity/Police/lessons-later.txt` | police-lane |
| 5.1e | Hooligan level soft-lock cases (by hand, 24 Dec, code only so far): (1) nothing selected / crew deselected at L2, L3, L5: the 20 s hint re-selects the crew; (2) L2 lost: crew wiped or under 25% health while rivals stand -> rivals leave, crew healed and revived, 3 fresh rivals after 3 s (rivals are weaker: 45 hp, 3.5 dmg), a failed spawn retries, after 4 failures the level counts as done; (3) L2 rivals despawn/vanish -> counts as beaten; (4) L3 guard anywhere: after two idle hints (40 s) any guard order counts; (5) L4 cash spent in between -> topped up to HQ + recruit price; (6) L6 hint re-frames the stadium; (7) scene change or app resume mid-level: level restarts cleanly in the new scene (Alive check, step 1 again; L6 done at once if the matchday already started); (8) L7 needs a living crew (L2 heal) and Home cleared (L6 counts). PASS: no level needs more than its one order; every level can be finished after any wrong tap | ui-crowd-lane |
| 5.1f | Campaign levels L8-L12 (rival areas, written 24 Dec, NOT run): (a) `progression-campaign` (data only, no Play): 5 chapters in order, one firm and leader each, taunts and story lines at most 10 words, difficulty and rewards never drop, dormant while `CityWorldLayout.LiveLaterAreas` is empty (no level starts, away trips stay on A4). (b) After the bulk round lists A6/A7/A8/A5 in `LiveLaterAreas` (areas-lane): by hand, a save with the 7 basics done and `ProgCampaign` 0..4: L8 SCOUT the estate then clear the rec ground (A6), L9 guard all 3 container-yard entrances then hold the yard (A7), L10 win the Shambles yard then beat or PAY the square (A8), L11 arcade then run to the extraction with chasers (A5), L12 hold the HQ against every firm (A1). PASS: each level finishes by its own event, the leader line shows once, wipe-out gives a clean retry (crew healed, fresh rivals), reward and next level open, no soft-lock after wrong taps. Needs areas-lane arrival/extraction spawns for A5-A8 in `NewCityHooligan` (today only A1/A2/A4 have area spots and copies) | ui-crowd-lane |
| 5.1d | `progression-hooligan` (ui-crowd-lane, written 24 Dec, NOT yet run): brand-new isolated save plays L1 select + move to the pub, L2 attack 3 rivals, L3 guard a corner with the real orders | **expect 0 FAIL**, about 25 PASS: starts on level 1; attack/guard/patrol locked (order refused, silent); heat/raids/events locked; L1-L3 each complete by their own real event and open the next level; 3 rivals spawn in L2 and the crew survives; level saved as 4; no police heat gained; timeScale back to 1; console errors 0. Report `Artifacts/NewCity/progression-hooligan.txt`; look at one capture per level objective card (one objective on screen). Also by hand: L4-L7 (HQ+recruit, patrol+retreat, matchday, a real away trip) and the event feed opening at L5 | ui-crowd-lane |
| 5.1e | Hooligan level soft-lock cases (by hand, 24 Dec, code only so far): (1) nothing selected / crew deselected at L2, L3, L5: the 20 s hint re-selects the crew; (2) L2 lost: crew wiped or under 25% health while rivals stand -> rivals leave, crew healed and revived, 3 fresh rivals after 3 s (rivals are weaker: 45 hp, 3.5 dmg), a failed spawn retries, after 4 failures the level counts as done; (3) L2 rivals despawn/vanish -> counts as beaten; (4) L3 guard anywhere: after two idle hints (40 s) any guard order counts; (5) L4 cash spent in between -> topped up to HQ + recruit price; (6) L6 hint re-frames the stadium; (7) scene change or app resume mid-level: level restarts cleanly in the new scene (Alive check, step 1 again; L6 done at once if the matchday already started); (8) L7 needs a living crew (L2 heal) and Home cleared (L6 counts). PASS: no level needs more than its one order; every level can be finished after any wrong tap | ui-crowd-lane |
| 5.1f | Campaign levels L8-L12 (rival areas, written 24 Dec, NOT run): (a) `progression-campaign` (data only, no Play): 5 chapters in order, one firm and leader each, taunts and story lines at most 10 words, difficulty and rewards never drop, dormant while `CityWorldLayout.LiveLaterAreas` is empty (no level starts, away trips stay on A4). (b) After the bulk round lists A6/A7/A8/A5 in `LiveLaterAreas` (areas-lane): by hand, a save with the 7 basics done and `ProgCampaign` 0..4: L8 SCOUT the estate then clear the rec ground (A6), L9 guard all 3 container-yard entrances then hold the yard (A7), L10 win the Shambles yard then beat or PAY the square (A8), L11 arcade then run to the extraction with chasers (A5), L12 hold the HQ against every firm (A1). PASS: each level finishes by its own event, the leader line shows once, wipe-out gives a clean retry (crew healed, fresh rivals), reward and next level open, no soft-lock after wrong taps. Needs areas-lane arrival/extraction spawns for A5-A8 in `NewCityHooligan` (today only A1/A2/A4 have area spots and copies) | ui-crowd-lane |
| 5.2 | Settings > Controls > "Replay basics" in both modes (tap twice, inside a city) | the first lesson starts as practice; the level number does not change and no feature re-locks | android-lane |
| 5.3 | `shop-wp16` (shop, ads, IAP, login simulation) | all checks pass; TEST AD / TEST PURCHASE only, delivered once; offline login continues | ui-juice-lane |

## 6. UI captures (look at every image, not only the pass count)
| Order | Command | PASS | Owner |
|---|---|---|---|
| 6.1 | `responsive-check` | 28/0 (legacy front-end) | ui-design-lane |
| 6.2 | `responsive-wp15` and `hud-wp15` at 2400x1080 and 2048x1536 | no overlap, no cut-off, nothing under the notch area | ui-design-lane |
| 6.3 | `wp15-shots`: main menu, mode select, login, loading (Home/Police; in Play the background must crossfade to a different image every 2.5 s, Ken Burns zoom never stops, the first image differs from the last load), shop tabs, results, HUD Hooligan/Police, **Settings: 08 Audio, 08b Graphics, 08c Controls, 08d Account, 08e Privacy, 08f About**, each at both sizes | no FAIL line in `_edit_mode_shots.txt`; Settings rows are at least 48 dp tall (120 canvas units), text readable, inside the safe area, nothing clipped | ui-juice-lane / android-lane |
| 6.4 | `gp-shots:` (gameplay HUD shots) and `captures-a1..a4` if the art lane wants new area art | images exist and show the area; HUD not overlapped | ui-design-lane |
| 6.4b | UI kit showcase (24 Dec): `ui-gameview-169`, then `wp15-shots`, then in Play `gp-shots:home` and `gp-shots:police` | Client_23Dec/04_main_menu (new layout: profile chip, cash+gems, 4 round nav icons, HOME/AWAY/POLICE cards + PLAY), 05_mode_select, 06/07 shop, 09/11 HUD + 1920x1080/ and 2048x1536/ + gameplay/: 3D icons (wp15_icons3d) everywhere, rendered leather/steel panels, Lilita One headings and buttons, kit buttons on the old HUD; no flat 2-tone icon left | unity-lane runs, ui-design-lane fixes |
| 6.5 | `nav-walls` and `world-scan` after the stream layout | 0 NavMesh triangles / walkers inside buildings; no 3D world UI or old characters | unity-lane |
| 6.6 | SFX listen check (24 Dec, code only, never heard yet): **Police** (`police-a1` or a lesson): DEPLOY = radio chirp + one siren whoop; every team order = radio chirp; a van pulling away (block / pickup) = siren whoop from the van, not repeated within 2.5 s; DISPERSE = pea whistle at the team; an arrest = two cuff clicks + van door. **Hooligan**: a rival group routs near the crew or a turf point is captured = short terrace chant; matchday phase change (kick-off, full time) = crowd roar swells in; during a brawl a quiet scuffle bed (feet + knocks) plays and stops ~2.5 s after the last hit; some knockdowns = bin clang or glass. Also: matchday music is now music only (no stadium bed inside it), sirens/chants come only as SFX | everything is positional (louder close to the camera, gone past ~130 m); nothing spams (no machine-gun repeats in a big fight); music dips under SFX, SFX never cut each other off audibly; Settings SFX mute silences all of it; no console errors from Wp15Sfx / Wp15SfxEvents | ui-juice-lane |

## 7. Mobile behaviour checks (editor, then the device pass)
| Order | Command | PASS | Owner |
|---|---|---|---|
| 7.1 | `back-check` in edit mode | first line PASS (12 decision cases); every build scene classified | android-lane |
| 7.2 | Play a NewCity match and run `back-check` again; also in legacy `Gameplay` | PASS; back opens the pause panel, a second back resumes; popup closes first; MainMenu back opens quit confirm | android-lane |
| 7.3 | Press Settings in the pause panel, change a value, close | panel returns; quality tier / fps / battery saver apply immediately; values survive Play restart | android-lane |
| 7.4 | `touch-audit` in Play with the HUD visible (Hooligan and Police) | list of buttons under 48 dp is empty, or each entry is accepted by ui-design-lane | android-lane |
| 7.4b | First `ui-gameview-169` (Game view 1920x1080 landscape = the phone reference), then `ui-fit-audit` (edit mode), then in Play `ui-fit-audit-live:hooligan-L1:1`, `:hooligan-L4:4`, `:hooligan-L8:8`, and the same for police (`ui-fit-audit-live:police-L1:1` ...) | `Artifacts/Wp15/Playtest/ui-fit-audit.txt` and `ui-fit-live-*.txt`: PRIMARY 1920x1080 (16:9) PASS first, then 0 FAIL at all 7 sizes (2400x1080, 2340x1080, 2778x1284, 1920x1080, 2048x1536, 2960x1440, 1600x720) with the simulated notch and home bar; nothing off screen, outside the safe area or overlapping. WARN lines (button under 120 units, text overflow) go to ui-design-lane | unity-lane runs, ui-design-lane fixes |
| 7.5 | `startup-time`: Play from Splash until the main menu, then run it | verdict PASS or informational; deferred SDK init starts after the first menu frame | android-lane |
| 7.6 | Console during a scene change | "[ShaderWarmup] N variants warmed" appears; loading screen waits at most 3 s on warm-up | android-lane |
| 7.7 | `max-define` / `max-test:on` / `max-test:off` (MAX branch) | compiles both ways | unity-lane |

## 8. Performance (editor and Windows build numbers, no phone claims)
perf-lane's own list is in `Docs/Recovery/New_City/WP17_Perf_Final_Round.md`; run it as written:
| Order | Command | PASS | Owner |
|---|---|---|---|
| 8.1 | `perf-render:r11:A1,A2`, `perf-render:matchday` | BUDGET PASS; the result must show a rendered Game view (a 15-draw-call / 12-triangle result is invalid, rerun with the Game view visible) | perf-lane |
| 8.2 | `perf-cpu:A1`, `perf-gc:A1` | GC below 5 KB/frame is the goal (last 11 KB); top markers listed | perf-lane |
| 8.3 | CityCrowd time-sliced bake and CityTraffic time-sliced spawn | no single-frame spike on area enable; fans and cars appear within about 1 s | perf-lane |
| 8.4 | `perf-build-win`, then three runs `HooliganPerf.exe -screen-width 2400 -screen-height 1080 -screen-fullscreen 0 -perfAutoplay A2Matchday -tier Low\|Mid\|High -seconds 60` | `perf-autoplay-<Tier>.txt` average at most 16 ms (this is a Windows number, not a phone number) | perf-lane |
| 8.5 | In that build: Low has soft shadows off and 1 cascade (MobileQualityTier log line plus one screenshot) | confirmed | perf-lane |
| 8.6 | Adaptive quality (editor): dev overlay (F10) > "Adaptive on/off" to on; in Play force load with `-targetFrameRate` 60 and a heavy view (A2Matchday, Low shadows off) so frames stay above 16.7 ms; wait 8 s per notch. Then stop the load and wait 30 s | `hm-log.txt` shows `[Adaptive] DOWN notch` lines in order: scale (floor 0.6), crowd, shadow, tier; then `UP` only after 30 s of headroom, one notch at a time, never DOWN/UP in a loop (a quick DOWN after an UP doubles the wait). With Graphics = Low/Medium/High (manual) only scale notches appear. Switching it off restores render scale, crowd and shadows. Editor evidence only; phone heat behaviour is not claimed | perf-lane / unity-lane |

## 9. Builds and delivery
| Order | Command | PASS | Owner |
|---|---|---|---|
| 9.1 | `build-audit`, read it, then `build-audit:apply`, then `build-audit` again | no FAIL lines; bundle id and keystore are WARN (developer sets them) | android-lane |
| 9.2 | `player-compile.ps1 -Head` after the last commit | 0 errors | android-lane |
| 9.3 | `build-android-dev` and `build-ios-xcode` | `Artifacts/Builds/build-android-dev.txt` says Succeeded; Xcode project folder exists (iOS install needs a Mac) | android-lane |
| 9.4 | Update `Implementation_Status.md` with the real results of steps 0-9 (PASS and FAIL, editor only) and refresh `Client_Build_Notes_23Dec.md` | no device claim | unity-lane / manager |

## 10. After this round (the developer, on a phone)
Install the dev build and follow `Docs/Delivery/Phone_Test_Guide.md`. Until that is done, the build is **not validated on a device** and nothing may say so.

## Known risks to watch during the round
- `mobile-import:apply` turns Read/Write off on textures and meshes; any script that reads pixels or vertices at runtime will break (the audit NOTES list them).
- Settings: privacy policy URL is an empty placeholder; consent toggles write through `ConsentService`.
- `shader-warmup:record` uses internal `ShaderUtil` calls; if the report says FAIL, keep the authored collection from 1.3.
- The wp9/wp10 playtests use isolated saves; do not commit `wp9-save.json`, `wp10-save.json` or `ProjectSettings/QualitySettings.asset`.

## 11. Sizes (24 Dec developer rule)
One adult height (1.80 m), real vehicle classes, no vehicle zoom scale. Rebuild chain and the `scale-audit` command (RESULT PASS = 0 flagged), plus the Play-mode checks, are in `Docs/Delivery/Final_Round_Size_Rules.md`. Run it after section 1 (areas rebuilt) and before the screenshots.

---

# BULK ROUND list (24 Dec, developer decision 08:20: testing stopped to save usage; one big round later, when the build work is done)

The chain was stopped after the run that was in progress. Nothing below the "Done" table has been re-run on the final tree. All editor-only evidence, no device claim.

## Results so far (editor, isolated saves)

| Date/time | Command | Result |
|---|---|---|
| 23 Dec | section 1 applies (build:A1-A4, stream-split(+apply), stream-layout:apply, streamer-setup, mobile-import:apply, shader-warmup:build, probes-setup:apply, nav-walls) | all OK, nav-walls PASS |
| 23 Dec | frontend-entry 63/0, wp9-matchday 45/0, wp9-away 45/0, wp13-away-strong 18/0, wp13-rts 23/0, economy-wp16 35/0, ftue-hooligan 19/0 | PASS |
| 23 Dec | wp9-home 65/1 (display scale 1.0 at 28 m, people 2.0 / vehicles 1.4 at 60 m) | FAIL, perf-lane |
| 23 Dec | wp9-fight 2/2, wp13-matchday 12/2 (T5), wp13-away 14/2 (T6), progression-hooligan 15/11, wp13-stream 3/1 (S1 no rig, test now drags Camera.main), ftue-police 9/1 (step 4 SEPARATE), wp10-stream 18/1 (S4 A2 522 ms editor frame) | FAIL before the lane fixes, need re-run |
| 24 Dec 07:42 | wp10-a1 | 36 PASS / 0 FAIL (console errors 2) |
| 24 Dec 07:44 | wp10-a2 | 41 PASS / 2 FAIL (P6 escort FAN ZONE 74 s over 60 s; P6 left-hand IK 0 samples). police-lane fixed both in 1d54b0b3, not re-run |
| 24 Dec 07:47 | ftue-police | no result in 11 min (report stayed RUNNING). Unexplained, machine RAM bound |
| 24 Dec 07:59 | hud-wp15 | no result (report header only, ~13 min). Unexplained, machine RAM bound |
| 24 Dec 08:13 | wp10-a3 | started; see Implementation_Status if a result was recorded |

Not run: wp10-a4, wp9-fight (re-run), wp13-matchday/away/stream (re-run), wp10-stream (re-run), progression-hooligan (re-run), progression-police (hung earlier; police-lane added try/catch, bounded loop, per-step progress file), anim-shots, scale-audit, wp13-seam, ui-gameview-169, ui-fit-audit, A5-A8, UI captures at all sizes, mobile checks, perf.

Machine note: about 8 GB RAM, 0.4 to 1 GB free during the runs; the editor is paged out and Play runs can stall. For the bulk round close everything else first (free RAM at least 2 GB), and stop other lanes' tools.

## Bulk round order (everything the lanes added on 24 Dec included)

0. Freeze all lanes; `refresh`, 0 compile errors; `editor-prefs` (ScriptCompilationDuringPlay=1); free RAM check.
1. Controllers + animation: `wp6b-build` (rebuilds controllers/prefabs, adds the Mixamo fight set to AC_Fan), then `anim-shots` -> `Artifacts/NewCity/Anims/anim-shots.txt` + `anim-<role>.png`. Send FAIL lines to police-lane; look at hooligan-crew, police-foot, police-riot sheets for arms-forward walks (limits: foot slide 0.30 m/s walk, 0.45 m/s run, T-pose frames 0).
2. Rebuild for sizes: `build:A1`..`build:A4`, `stream-split:apply`, `stream-layout:apply`, `nav-walls`; then `scale-audit` (own poller: write `scale-audit` to `.utmp/scaleaudit-command.txt`; report `Artifacts/NewCity/scale-audit.txt`).
3. Mounted officer check (qa-lane): mounted unit next to a foot officer at near and far zoom, capture both, log the rider's world height. If the rider is a child of the horse and both get the zoom scale it comes out about 1.3 squared too big. No command exists yet: needs a small playtest.
4. Seam: `wp13-seam` (report `Artifacts/NewCity/wp13-seam.txt`, captures `Captures/SEAM_A1_to_A#.png`, pan captures).
5. Hooligan (sections 3 of this doc): wp9-home (display scale rule), wp9-matchday, wp9-away, wp9-fight, wp13-matchday/away/away-strong/rts, wp13-stream (now Camera.main), economy-wp16, ftue-hooligan, progression-hooligan.
6. Police (section 4): wp10-a1..a4, wp10-stream (send perf-lane the "[CityAreaStreamer] A#: integrate / Sync / worst frame" lines), ftue-police (if step 4 fails log tile Interactable, op.Selected.Available, UnlockAll, Lessons.Enabled), progression-police LAST (if it hangs over 15 min send police-lane the progress file + last 40 Editor.log lines).
7. UI: hud-wp15, `wp15-shots` (all sizes incl. 1920x1080), `gp-shots:home`, `gp-shots:police`, settings tabs, loading screens, `ui-gameview-169` then `ui-fit-audit` (primary 1920x1080), responsive-check/responsive-wp15, tutorial captures (Client_23Dec/tutorial, police step 5 missing). UI motion (ui-juice-lane, code only, never run): in Play on MainMenu run `motion-strip:menu`, then `motion-strip:loading` -> `Artifacts/NewCity/Captures/Motion/menu_1..5.png`, `loading_1..5.png` + `_motion_strip.txt`; look for: screens slide + fade in from their edge and leave in reverse, rows deal in one by one, PLAY heartbeat + wobble every 3 s, loading never static (Ken Burns + crossfade between the painted images, crest breathe/flip, sparks at the bar head, tips slide); by hand: splash punch + sweep (tap skips, under 1.5 s), GDPR card drop, login crest punch, button press 0.92 then bounce, popup 0.8 -> 1 + sparkle, HUD unlock pop + glow ring, toast slide; and the SFX listen check 6.6.
8. New areas (areas-lane 7bf35338): per area in order A6, A7, A8, A5: `build:A#`, `stream-layout:apply`, `stream-split:apply`, then `captures-a#` (3 default-zoom shots + 1 overview into `Artifacts/NewCity/Areas/A#/`, report `captures.txt`). Check A7 crane jibs over the basin, A5 promenade walls facing the beach and ramps reaching the sand, A8 archway passage open, kerbs at the seams, NavMesh reachability of corners/arrival/extraction/pub points, water not walkable. A5-A8 stay out of streaming until added to `CityWorldLayout.LiveLaterAreas`.
9. Mobile checks and perf: section 7 and 8 of this doc, shader-warmup:save after the Play sections, size-audit/build-audit, perf-render/cpu/gc, Windows dev build autoplay Low/Mid/High.
10. Group B old-character deletion (manager procedure) and pink-material scan of police dog/horse FBXs, if still open.
11. Commit results per area; update `Docs/Recovery/Implementation_Status.md` and `Client_Build_Notes_23Dec.md` with real numbers; lift the freeze.

## 12. Area visibility (buildings must not hide gameplay) - bulk round only
| Order | Command | PASS | Owner |
|---|---|---|---|
| 12.1 | `area-visibility-audit:all` (A1-A4), later `area-visibility-audit:A5,A6,A7,A8` after their build + NavMesh. Write the command into `.utmp/areavis-command.txt` | each `Artifacts/NewCity/Areas/<A#>/visibility.txt` starts `RESULT PASS`: no key point (with its 8-12 m forecourt) over 20% hidden, no 25 m street segment over 30%; tall buildings by a border listed | unity-lane |
Rules and overlay (`visibility.png`, red = hidden streets) are described at the top of `Assets/Scripts/Editor/NewCity/NewCityAreaVisibilityAudit.cs`. Not run yet.

| 12.2 | `mounted-scale-check` (bridge command; Hooligan Home on A1; report `Artifacts/NewCity/wp13-mounted-scale.txt`, captures `WP13_mounted_scale_near/default/far.png`) | MS4 PASS: rider / foot-officer height ratio the same (within 3%) at 26, 54 and 60 m; MS5: display scale differs between near and far | unity-lane |

## Addendum 08:30 (24 Dec)
- ftue-police, hud-wp15 and wp10-a3 gave NO result (report stuck on RUNNING/header) under memory pressure (about 8 GB RAM, editor swapped out). Stopped via stop-play; editor left open and idle. Re-run all three in the bulk round after freeing RAM (fewer Claude sessions).
- Add to the bulk round (ui-design-lane, manager reviews every capture): `ui-gameview-169`, `wp15-shots` (edit mode), then Play `gp-shots:home` and `gp-shots:police`. They cover the new main menu (33e7cb9d), mode select, shop and the HUD buttons in kit style (e778b03b). Output: `Artifacts/NewCity/Captures/Client_23Dec/` (04_main_menu, 04b_main_menu_career_H3_P2, 05_mode_select, 06/07/07b shop, 09/11 hud) plus `2048x1536/`, `1920x1080/` and `gameplay/`.
- Add (qa-lane, af4b892e): `area-visibility-audit:A1` .. `all` (A1-A4; A5-A8 after build + NavMesh). Trigger via `.utmp/areavis-command.txt`, edit mode, own poller. Output `Artifacts/NewCity/Areas/<A#>/visibility.txt` (RESULT first) + `visibility.png`. Send RESULT lines to qa-lane, say if it throws.

---

# FINAL ROUND list (developer decision 24 Dec 14:00: STOP all tests; build the game to 100% first, then ONE final test round of everything together)

unity-lane does only BUILD steps until then (wp6b-build, build:A6/A7/A8/A5 + stream-layout:apply + stream-split(:apply), ring-kit:apply, LiveLaterAreas, import/apply steps from lanes). Restart guard: restart Unity cleanly between runs when it holds over 3.5 GB private or free RAM is under 1 GB.

Results so far on 24 Dec (editor only, no device claim), tree ~12:15 to 13:40:
- Core run 11:25-12:52: wp9-home 60/6, wp9-matchday 41/4, wp9-away 41/4, wp9-fight 3/2, wp10-a1 34/2, a2 41/2, a3 40/3, a4 42/2, wp13-matchday 11/2, wp13-away-strong 16/1, wp13-rts 15/8, wp13-stream 17/8, ftue-hooligan 19/0, ftue-police 9/1 (step 4 SEPARATE not interactable), progression-hooligan 24/2, progression-campaign 33/0, economy-wp16 35/0; scale-audit PASS 57 rows 0 flagged.
- Root cause of the crew 115 m from HQ (the wp9/fight/rts/stream cascade): BattleManager.FindOpenReachableSpawn blocker scan, fixed in qa-lane 0b496d6c. Other fixes since: 7848d48b, af3e1cc9 (escort), fe4c4240 (heat lock, WinMoment), 27665a27 (UI panels/rings). None of these re-run yet.
- No result: wp13-away, wp10-stream (stalled), hud-wp15, progression-police (hung twice), mounted-scale-check, wp13-seam, anim-shots (wp6b-build must run first via `.utmp/wp6-command.txt`, it is NOT a bridge command).

Final round order (every test and capture):
1. refresh, 0 compile errors, editor-prefs, nav-walls, area-visibility-audit:all (A1-A8, `.utmp/areavis-command.txt`).
2. Crew-spawn proof first: wp9-home, wp13-rts, wp13-stream.
3. Hooligan: wp9-matchday/away/fight, wp13-matchday/away/away-strong, mounted-scale-check, wp13-seam, ftue-hooligan, progression-hooligan, progression-campaign, economy-wp16.
4. Police: wp10-a1..a4, wp10-stream, lessons-later, ftue-police (DIAG step 4 line to qa-lane), progression-police (last; if it hangs over 15 min send qa-lane the Editor.log tail).
5. Animation: anim-shots (after wp6b-build), scale-audit.
6. UI: ui-gameview-169, ui-fit-audit, hud-wp15, wp15-shots (all sizes, main menu, shop daily, hooligan HUD), gp-shots:home/police, motion-strip:menu/loading, tutorial captures.
7. New areas: captures-a6/a7/a8/a5 (3 default-zoom shots + overview each), NavMesh/reachability, kerbs at seams, A7 crane jibs over the basin, A5 promenade walls and ramps, A8 archway.
8. Mobile checks and perf: sections 7 and 8 of this doc; Windows dev build autoplay Low/Mid/High.
Send per block 3 lines (PASS/FAIL, FAIL lines, capture paths); code FAILs go to qa-lane.

## FINAL ROUND progress, 24 Dec 19:30-22:05 (unity-lane, editor only, no device claim) - PAUSED by the manager at 22:05 (developer is testing by hand in the same editor)
Tree: HEAD cee137a4 (does NOT contain qa-lane fixes c626b626 / b9e7982f / the wp9-fight save fix, nor perf-lane 39dbabc2). Free RAM about 0.9 GB: the editor restarts before most tests (6-17 min per test).
| Test | Result | Evidence |
|---|---|---|
| wp13-rts (crew-spawn proof) | PASS 23/0 | Artifacts/NewCity/wp13-rts.txt |
| progression-hooligan | PASS 26/0 | Artifacts/NewCity/progression-hooligan.txt |
| wp9-home | FAIL 51/3 (P22 minimap/event feed picks A4, display scale 1.25, Win32 IO 1224 capture lock) | Artifacts/NewCity/wp9-home.txt (re-run on HEAD with c626b626) |
| wp13-stream | FAIL 19/6 (S2 focus stays A1 x3, S4 hitches A2 785 ms / A4 602 ms, S5 border route refused) | Artifacts/NewCity/wp13-stream.txt (re-run on HEAD, perf-lane wants S4 'phases' lines, run twice in one session) |
| wp9-fight | FAIL 3/2 (F1 no rival corner: test save lacked HQ site 0, fixed by qa-lane) | Artifacts/NewCity/wp13-fight.txt (re-run) |
| wp13-matchday, wp13-away, wp13-away-strong, wp9-matchday, wp9-away | NO RESULT (compile break by another lane at 21:21 and script reloads from lane edits killed the Play runs; area start took 63 s) | no report file written |
Not started: wp10-a1..a4, wp10-stream, ftue-police, lessons-later (L8-L10), progression-police, ui-gameview-169, ui-fit-audit, anim-shots (wp6b-build first), scale-audit.
Next on resume: reimport on the new HEAD, re-run wp9-home, wp13-stream (twice), wp9-fight, then the five no-result Hooligan tests, then the Police block, UI, anim, scale-audit. Needs a full code freeze (no lane edits under Assets) or the Play runs are killed by reloads.
