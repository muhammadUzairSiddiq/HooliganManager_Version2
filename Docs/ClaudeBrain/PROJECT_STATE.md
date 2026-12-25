# Hooligan Manager: project state (done / current / pending)

Last update: 20 Dec 2026, about 07:45 PKT. **Work stopped for the PC move; read `GLOBAL_HANDOFF.md` first** (the 20 Dec developer issues, what is done and what is pending). Update this file whenever state changes.


## 26 Dec 02:00: M3 complete (developer's decision), M4 starts
The developer builds the M3 APK himself and sends it to the client with `Docs/Delivery/Client_Message_M3_Complete_26Dec.md`. All new changes = M4: store setup, real IDs, QA on phones, fixes, client changes, upload.
Draw calls in Police missions 2-4 (315 / 340 / 359, limit 250) were stopped half way; plan in the top entry of `Docs/Recovery/Implementation_Status.md`. Pushed to GitHub on his order.

## 26 Dec night: Police mode complete with tutorials L1-L10, one-tap calls, daily reward, prizes £100-200, client pictures (local commit, not pushed)
Developer orders of 25 Dec evening: Police needs a real tutorial; everything on open street; camera follows the running officers; the van leaves with the prisoner; test all of Police. 25 Dec 23:55: client pictures, four shots each with headings; daily reward did not work; prizes only £100-200.
Done and played in the editor. Evidence and open items: top entry of `Docs/Recovery/Implementation_Status.md`.
Bridge commands: `tutorial-play:police<a>-<b>`, `police-mission:<1-8>`, `lessons-later`, `progression-police`, `journey:shop` (daily reward with a real press), `showcase:home|away|matchday|police<n>` (client pictures, `Captures/Showcase`), `seam-clean:report|strip`. Never two at once; all use isolated saves.
Next: developer's own play test and phone test; draw calls in Police missions 2-4 (315-347, limit 250); balance of money by feel.

## 25 Dec evening: Home first, then Away level 1-5; trip page; Recovery / Power-ups / Upgrades (local commit, not pushed)
Developer play test 18:45: 7/10. Orders: after L7 stay at Home and finish it, Away unlocks and starts at its own step 1; no old Away screen; recruit must work after a match; recovery, power-ups and upgrades on the Crew page, some of it by reward ad.
Done and played in the editor (`journey:crew|return|home|away|won`). Code: `AwayTrips`, `CrewBoosts`, `Wp15AwayScreen`, `Wp15CrewCare`, `Wp15HooliganLevels` (L7 = Home goals, `Away1`), `NewCityHooligan.Retarget`.
Prices of heals, power-ups and ads are a first setting (`EconomyBalance`, `CrewBoosts`).

## 25 Dec afternoon: tutorial lock, natural idle/walk, old UI gone, missions L7-L12 (local commit, not pushed)
Developer orders: only the shown step or Skip reacts; no carrying pose; thinner green/red outline; no old UI screen anywhere; tactical camera and its UI removed; test every mode like a user.
Done and played in the editor. Evidence and open items: top entry of `Docs/Recovery/Implementation_Status.md`.
New bridge commands: `ui-crawl:home|matchday|away|police[:hud|:places|:panels]` (presses every button, names old art), `campaign-play:8` .. `:12` (report `campaign-play-<n>.txt`), `tutorial-play:7-7`, `tutorial-play:skip`, `natural-anims`, `nav-edge:A2`, `free-memory` (never two at once).
Next: developer's phone test, draw calls in the Police view (A1 257, A2 319, limit 250), balance by feel.

## 25 Dec morning: tutorial + UI + fights round (done, local commit, not pushed)
Developer order (9 screenshots): simple hand-holding tutorial, new UI everywhere, bigger people, normal walk/fight, no walking through buildings, in ALL modes and after the tutorial.
Done and played in the editor: tutorial L1-L6, Home, Matchday, Away, Police. Details, evidence and open items: top entry of `Docs/Recovery/Implementation_Status.md`.
Re-test with one bridge command each: `tutorial-play:1-3`, `tutorial-play:4-6`, `sqa:home`, `sqa:matchday`, `sqa:away`, `sqa:police` (about 60-90 s each; never two at once).
Next: re-bake A2 NavMesh (corner house bay window), play L7+ campaign, developer's phone test, balance by feel.
## NIGHT PLAN 23 Dec (developer's order; the auto-resume runs at 02:05, 07:05 and 12:05 execute this)
Goal by morning (at the latest after the 12:00 reset): a fully functional, client-ready build. Police mode and Hooligan
mode 100% in the new city; new UI with Login, Shop, IAP, rewarded ads and the new Loading screen all working; gameplay
well optimized and smooth; ONLY new WP6b characters moving around the city; a NEW tutorial UI in the new WP15 style
(replace the current tutorial UI completely) for Hooligan, and a hand-holding Police tutorial that shows the player what
to do step by step. NO testing after each task: do all the work first, then ONE big test-and-fix round at the end.
Run several lanes in parallel when usage allows (Sonnet, medium effort; only unity-lane drives the editor).
State at 22 Dec ~23:30: compile 0 errors on 6000.7; committed b3afc1fb/2cebb2d6 (Police, economy, perf, crowd, music,
AppLovin MAX, nav walls 0, no world text, old chars 0, P0 main menu fixed). WP15 UI part 1+2 code is IN the repo but its
scenes/prefabs are not built and it is uncommitted (~820 changed files).
23 Dec 10:00 developer additions (deadline: tonight when he is back from office, then he delivers to the client):
- Seamless city: A1-A4 interconnected; panning/dragging streams the next area in and unloads the ones behind; no area
  buttons, no loading between areas (perf-lane).
- Optimization is the biggest problem: stable 60 fps on a mid-range Android phone (perf-lane).
- Tutorials fully redesigned, more professional, for Hooligan AND Police, with story intro, goal banner, real actions,
  reward, skip/replay; mockups in the WP15 artifact (ui-design-lane).
- Shop/IAP/rewarded ads/Login fully functional per client section 10, editor simulation without IDs, IDs only in
  `MonetizationConfig` placeholders (ui-crowd-lane).
- police-lane is the repo integrator for code handovers; unity-lane only does editor/scene work and commits.
- Auto-resume runs every hour at :05; Remote Control is on for the manager; Claude app + Unity start at Windows sign-in.
Steps (each step: the named lane, then commit):
1. unity-lane: build the WP15 UI in the scenes (Login, MainMenu with current BG, Mode Select, Shop with Daily free,
   popups, Loading A, Settings, Hooligan HUD, Police HUD, result modal), wire `mode:home/away/police`, commit all.
2. ui-design-lane (code, parallel with 1): new tutorial UI in WP15 style replacing `GuidedCityTutorial`/`FirstSessionGuide`
   visuals for Hooligan; restyle police-lane's 7-step Police tutorial into a hand-holding flow (dim veil, highlight the
   real button, hand pointer, wait for the real action and result). Hand files to unity-lane.
3. police-lane (code, parallel): finish Police 100% per client words + refs (anything left from its audit), and
   Hooligan Home/Matchday/Away gaps in the new city (EXTRACT, crew wipe flow).
4. perf-lane (code, parallel): optimization pass 2 so gameplay is smooth (fix `perf-render` readings, GC < 5 KB/frame,
   LODs, crowd impostor distance), plus remove any remaining non-WP6b character from the new city.
   Producer decision 22 Dec: the old city is no longer shipped. Also remove Group B of
   `Docs/ClaudeBrain/session-notes/unused-characters-list.md` (~82 MB: `Generated/NewRoleCharacters`, `Floreswa`,
   `Models/Character`, `Resources/RoleCharacterModels.asset`) with the code/scene changes listed there; old-city
   checks (wp9-oldcity) are retired. unity-lane does the scene part in step 5.
5. unity-lane: integrate 2-4, Login/PlayFab guest + offline fallback, IAP (Unity Purchasing, placeholder IDs) and
   AppLovin rewarded ads working in editor simulation; commit.
6. ONE big test-and-fix round (unity-lane + writers fixing): entry flow, Hooligan Home/Matchday/Away, Police A1-A4,
   tutorials, shop/ads/IAP simulation, nav-wall 0, perf numbers. Fix, commit, push `main`.
   Hooligan checklist added 23 Dec (police-lane audit):
   - [ ] Natural full playthrough: Home + 4 Away chapters, no seeded crew; tune costs, travel times, rival growth.
   - [ ] Away balance (`EnemyController.AwayTurfFactor` 0.5) and EXTRACT end to end (wp13-away-strong must not wipe the crew).
   - [ ] Fight pace: knobs in `Resources/GameplayTuning` (fightDamageScale .4, staggerSeconds .55, reinforceWaveSize 3,
     reinforceWaveGapSeconds 6, popupMergeSeconds 20, oneModalPerChain). Check fights last ~2-3x longer, visible back-and-forth,
     no popup spam; multi-choice decisions wait for the open modal (never dropped). Retune if crews now never lose.
   - [ ] Matchday life: pubs busy, rivals arriving, police presence, escalation choice; visual + perf check.
   - [ ] Device test (Android/iOS): touch, safe areas, FPS. Editor checks do not count.
7. Report to the developer in Roman Urdu with percentages and what still needs his IDs.

## 22 Dec: new PC
- 22 Dec unity-lane: 6000.7 compile 0 errors with all handovers + AppLovin MAX; nav-walls 0 inside A1-A4; commits 85b0a1b7, 5f50d65f, b3afc1fb. Details top of Docs/Recovery/Implementation_Status.md. Open: EXTRACT untested, one test round after Police.
- **Engine is now Unity 6000.7.1f1** (developer's choice; was 6000.0.80f1). Script port done, runtime compiles 0 errors
  offline; details and remaining checks in `Docs/Recovery/Implementation_Status.md` (top).
- This Claude session is the **session manager** (developer, 22 Dec). The old PC lanes (unity-lane, hooligan-spec,
  hooligan-tests) do not exist here; new lanes are started from this session and listed below when they exist.
- Lanes started 22 Dec (new PC):
  - `unity-lane` (local_8800db20): ONLY Unity owner. 6000.7 compile + GDK package decision, baseline suites, stale
    test thresholds (28/60, zoom 26-60), squad portraits (5.1), unused-character LIST only (5.2, no delete).
  - `ui-crowd-lane` (local_12d0ca98): code writer in its scratchpad. One result modal / popup cleanup (5.7), crowd
    event actions (5.6).
  - `perf-lane` (local_6a2566a2): code writer in its scratchpad. Mobile optimization pass + perf command (5.3), crowd
    texture atlas (5.5).
  - The manager forwards writer handovers to unity-lane between rounds.
  - Later on 22 Dec (usage at 20%, nothing visible yet): perf-lane STOPPED. unity-lane narrowed to commit the compile,
    portraits (5.1) and the Away one-tap EXTRACT fix, with no full baseline round. ui-crowd-lane continues on Sonnet.
    The developer then asked to keep optimization running: perf-lane RESUMED (Sonnet), optimization pass first, crowd
    textures after.
  - Developer, 22 Dec, "most important": characters walk through houses/walls; they must walk only on pavements and
    roads. Given to unity-lane as top priority (NavMesh cause + rebake A1-A4 + path-inside-building check = 0) and to
    ui-crowd-lane (crowd movers follow NavMesh/pavement paths).
  - Developer, 22 Dec: old 3D world-space UI and OLD characters are still visible in play. Given to unity-lane as the
    second top priority: check every menu route lands in the new city, Play-mode scan for world-space UI and non-WP6b
    characters (reusable bridge command), fix to 0/0.
  - Developer, 22 Dec: the UI is still poor. New `ui-design-lane` (local_71084368) makes high-fidelity HTML/SVG
    mockups of every screen in ONE professional strategy-RTS theme for approval FIRST (doc
    `Docs/Recovery/New_City/WP15_UI_Theme_Mockups.md`). After approval: build in Unity, then juicy transitions. No local
    image model or Blender on this PC, so mockups are vector and rebuildable 1:1 in Unity UI.
  - perf-lane and ui-crowd-lane finished their first tasks in scratchpads (0 compile errors, untested); handovers
    forwarded to unity-lane for one round after the two top priorities.
  - Developer, 22 Dec: strong full RTS economy per client requirements, with rewarded ads, IAP and a proper shop that
    has daily free ads. ui-crowd-lane now writes `Docs/Recovery/New_City/WP16_Economy_Design.md` and the code;
    ui-design-lane's shop mockup includes the daily free ad section. Real IDs still blocked on the developer.
  - Developer, 22 Dec: music and loading screen are very poor. ui-design-lane: premium loading screen mockup (2 variants).
    perf-lane: music audit + licensed shortlist + `WP17_Music_Plan.md` + music director code; downloads only after the
    developer approves the list.
  - Decisions 22 Dec (developer): mockups approved (Main Menu keeps its current background) -> ui-design-lane now
    writes the Unity UI + juicy transitions in its scratchpad for unity-lane. Ad SDK = **AppLovin MAX** (SDK not on
    this PC; download pending developer's OK). Economy v1 numbers/prices: producer-approved, tune after playtest.
    Music: must stay light (<~4 MB, max 5 tracks, streamed Vorbis) and the developer listens before any download.
  - AppLovin MAX 9.7.1 unitypackage downloaded with the developer's OK (official GitHub release_9_7_1, SHA-256
    a8d549d4...a52e) to the manager scratchpad; unity-lane imports it with the economy handover (ui-crowd-lane:
    economy v1 on AppLovin MAX, rewarded-only, interstitials off). Music shortlist (5 tracks, ~3.1 MB) awaits the
    developer's listening choice; plan in `WP17_Music_Plan.md`.
  - Speed-up (developer wants the UI in fast): unity-lane order = P0 loading -> one integration round (perf, crowd,
    economy, MAX, nav-walls) -> new UI part 1 (theme, Loading, Main Menu, Mode Select, Shop, popups) -> old-UI scan.
    ui-design-lane hands the UI over in 2 parts. The manager decided the music itself (5 tracks); downloads running.
- **Lane ids (for the auto-resume task):** manager = this session (local_6c262e36); unity-lane = local_8800db20;; qa-lane local_21551bf5-36b2-48c8-907f-961f0929ebf2 (Sonnet); android-lane local_a916a4c9-4833-42ec-8084-7cb789d8efc2 (Sonnet)
  police-lane = local_268a7084 (Sonnet); ui-design-lane = local_71084368; ui-crowd-lane = local_12d0ca98 (Sonnet,
  idle, work done); perf-lane = local_6a2566a2 (Sonnet, idle, work done).
- **Priorities (developer, 22 Dec evening):** gameplay bugs + complete Police M3 + full Police tutorial first; UI parts
  after. police-lane audits Police (manager estimate 45-50% of the M3 Police scope), fixes A2 van/escort and
  determinism, builds shift structure, Public Order, Police Matchday, career/missions and the tutorial.
- **Auto-resume:** scheduled task `hooligan-auto-resume` every 3 h nudges idle/stalled lanes after the 5-hour limit
  resets and appends a line here.
- The mesh simplifier package is embedded in `Packages/com.whinarn.unitymeshsimplifier` (v3.1.1, MIT), so no Git is
  needed to open the project.
- Old-PC-only items still missing here: portable Blender, `D:\Tools\Mixamo_Downloads`, the 4 gitignored >100 MB meshes.
- Night run 23 Dec 09:05: dispatched unity-lane: step 1; ui-design-lane: step 2; police-lane: step 3; perf-lane: step 4 (code only, no file deletion). ui-crowd-lane idle, no step. Steps 5-6 not started. Needs the developer: PlayFab ID, store product IDs, AppLovin keys, OK to delete the Group B character files (~82 MB).
- Night run 23 Dec 10:20: dispatched police-lane: step 3 rest + apply step 4 code (streaming, perf2, Group B code patch only, PoliceTrain offset); ui-design-lane: step 2 rest (guessed tutorial button names, step events). BLOCKED: unity-lane step 1, Unity stuck at "Opening project..." since 09:06 with no valid licence, so steps 5-6 cannot start; shop/login, tutorial and Police code is in the repo uncommitted, offline compile only. perf-lane and ui-crowd-lane idle, code handed over. Needs the developer: activate the Unity licence in Unity Hub (first), PlayFab ID, store product IDs, AppLovin keys, OK to delete the Group B character files (~82 MB).
- Night run 23 Dec 11:15: dispatched nothing. unity-lane is working on step 6 (big test-and-fix round, currently a crew-locked bug at the Away end); Unity opens again and steps 1-5 are committed locally up to 5e55134e, not pushed. police-lane, ui-design-lane, perf-lane and ui-crowd-lane are idle with their steps handed over; they wait for step 6 defects, so no parallel code edits disturb the test run. Needs the developer: PlayFab ID, store product IDs, AppLovin keys, yes/no on the Barlow font download, OK to delete the Group B character files (~82 MB).
- Night run 23 Dec 12:15: dispatched nothing. unity-lane is working on step 6 (last commit e2df0f4c at 12:01, streaming drag checks; main is 22 commits ahead of origin, not pushed). police-lane (Police A1-A3 fixes) and perf-lane (perf-render/perf-gc rework, HUD refresh 10 Hz) handed over code, offline compile only per the lanes; unity-lane has been asked to rerun Police A1-A3, perf-render and perf-gc. Open without a cause: Police A2 P6 left-hand IK 0 samples (needs a rerun log). All four writer lanes idle, waiting for step 6 defects. Needs the developer: PlayFab ID, store product IDs, AppLovin keys, yes/no on the Barlow font download, OK to delete the Group B character files (~82 MB).
- Night run 23 Dec 13:15: dispatched nothing. unity-lane is working on step 6 (last commit 3badbda4 at 12:19; main is 23 commits ahead of origin, not pushed). Per perf-lane, the combined static street meshes (gitignored `Assets/NewCity/Dressing/Combined/*.asset`) are missing on this PC, so the perf-render numbers so far describe a nearly empty city and must not be trusted; queued with unity-lane: bridge `build`, then `stream-layout:apply`, then `perf-render:r8:A1,A2`. police-lane fixed the A3 P6 escort (shift end waits up to 60 s for an escorted prisoner), offline compile only; A1-A3 rerun queued with unity-lane. All four writer lanes idle, waiting for step 6 results. Needs the developer: PlayFab ID, store product IDs, AppLovin keys, yes/no on the Barlow font download, OK to delete the Group B character files (~82 MB).
- Night run 23 Dec 14:15: dispatched nothing. unity-lane is working on step 6 (last commit 9ef507e4 at 13:58; main is 30 commits ahead of origin, not pushed). Handed over by the lanes and uncommitted, offline compile only, not run in Unity: perf-lane area split (`stream-split` -> `stream-split:apply` -> `stream-layout:apply` -> `streamer-setup` -> `wp10-stream`; target: the 530-560 ms worst load frame), ui-crowd-lane shop follow-up (`shop-wp16`; the outfit tint needs a visual check), the simplified HUD plus van/cell icons (visual check). police-lane fixed its compile error in `PoliceScenarios.cs`. The four writer lanes are idle, waiting for step 6 results. Needs the developer: PlayFab ID, store product IDs, AppLovin keys, OK to delete the Group B character files (~82 MB).
- Night run 23 Dec 15:15: dispatched nothing. unity-lane is working on step 6 (no commit since 9ef507e4 at 13:58; main is 30 commits ahead of origin, not pushed). New since 14:15: ui-design-lane reports a premium UI polish pass (`Assets/Scripts/UI/Wp15/Wp15Premium.cs`) and a fix for the Barlow fonts unloading after the first screen; offline compile only per the lane, uncommitted, not run in Unity; re-capture of screens 03-08 and 12-14 queued with unity-lane. The four writer lanes are idle, waiting for step 6 results. Needs the developer: PlayFab ID, store product IDs, AppLovin keys, OK to delete the Group B character files (~82 MB).
- Night run 23 Dec 16:15: dispatched nothing. unity-lane is working on step 6 (last commit a2cac0f5 at 15:49; main is 34 commits ahead of origin, not pushed). Handed over by the lanes since 15:15 (per the lanes offline compile 0 errors, uncommitted, not run in Unity): police-lane adds about 160 people to the A2 matchday crowd in `NewCityMatchdayLife.cs` (re-capture 30 and 32, and read `perf-render` on A2 for the budget); ui-design-lane keeps the old command dock off in `ModernCityHud`, hides the MOVE CONFIRMED bar and turns two more big text plates into icon pins (re-capture gameplay 02). Open: the Police tutorial test last stopped at the Patrol step (15:42 run) and has not been rerun since the fix. Both rechecks are queued with unity-lane. The writer lanes are idle, waiting for step 6 results. Needs the developer: PlayFab ID, store product IDs, AppLovin keys, OK to delete the Group B character files (~82 MB).
- Night run 23 Dec 17:15: dispatched nothing. unity-lane is working on step 6 (last commit a2cac0f5 at 15:49; main is 34 commits ahead of origin, not pushed). Play mode was blocked from about 16:28 by a compile error in `NewCityMatchdayLife.cs`; police-lane's fix is on disk (16:41), the manager reports 0 compile errors, and the bridge logged `OK refresh` at 17:15. No tutorial/HUD results yet: the `ftue-police` (16:41) and `ftue-hooligan` (16:53) reports still say RUNNING and `hud-wp15` (17:05) has only its header, so all three need a rerun, plus the matchday crowd and shop re-captures; the manager has queued these with unity-lane, except `hud-wp15`, which is not in the manager's list. police-lane is also active. ui-design-lane, perf-lane and ui-crowd-lane are idle, waiting for step 6 results. Needs the developer: PlayFab ID, store product IDs, AppLovin keys, OK to delete the Group B character files (~82 MB).
- Night run 23 Dec 18:15: dispatched nothing. unity-lane is working on step 6 (last commit ac4061c9 at 17:35; main is 36 commits ahead of origin, not pushed). Editor playtests now pass: `ftue-police` 19/0 (18:15), `ftue-hooligan` 19/0 (17:53), `hud-wp15` 46/0 (18:03). Open: the crowd draws nothing in any area, because police-lane found every pose link in the WP6b crowd libraries empty; still true on disk at 18:15 (null links: Home 772, Rival 516, Police 388). unity-lane has the fix queued: `crowd-relink:apply`, atlas rebake, check the nulls are gone, commit. Perf numbers so far were measured without a crowd and must not be trusted; `perf-render:r9:A1,A2` and `perf-render:matchday` are queued after the relink (limits: 250 draw calls, 16 ms). The writer lanes are idle, waiting for step 6 results. Needs the developer: PlayFab ID, store product IDs, AppLovin keys, OK to delete the Group B character files (~82 MB).
- Night run 23 Dec 19:06: dispatched police-lane: steps 3/6, the three bugs in capture 41 (grey shape, red cubes, cut-off HUD), then a re-capture request for 40/41 at 2400x1080. unity-lane is working on step 6 (last commit d94d743e at 18:59; main is 48 commits ahead of origin, not pushed). ui-design-lane (tutorial layout) and ui-juice-lane (new, local_70d932be, premium buttons/icons/fonts) are also working. Open per the lanes: `perf-build-win` has not built yet (last blocked by a compile error in `Wp15StyleAtlas.Table.cs`, ui-design-lane), so there are no fps numbers per tier; queued with unity-lane: the 3 autoplay runs, the stream-split chain, `perf-cpu:A1`, `perf-render:matchday`, `shop-wp16`, `wp10-a1` (P2b unit heights, decides whether a roof NavMesh is real) with re-captures 20-22. perf-lane, ui-crowd-lane, qa-lane and android-lane are idle, code handed over. Needs the developer: PlayFab ID, store product IDs, AppLovin keys, OK to delete the Group B character files (~82 MB).
- Night run 23 Dec 20:15: dispatched nothing. BLOCKED: step 6 is stopped. Unity hung at about 19:35 (Play-mode `wp9-matchday`, PC out of RAM); per unity-lane it has been restarted and now shows the "Scene Backup Detected" dialog. unity-lane and the manager are both waiting for the developer to answer a computer-use access prompt. Last commit d7a8a5c1 at 19:49; main is 61 commits ahead of origin, not pushed. Queued with unity-lane after the restart: the manager's order 1-12 (compile, matchday crowd captures 32-34, tutorial captures, `wp15-shots`, Police captures and roof check, fight, A2/A4, ftue/HUD, back/startup/touch, size/build settings, shader save, commit). police-lane's three capture-41 fixes and the Police loading transition are offline compile only, not re-captured; uncommitted per the lane's last report on the fixes. police-lane, ui-design-lane, perf-lane, ui-crowd-lane, qa-lane, android-lane and ui-juice-lane are idle, waiting for step 6 results. Needs the developer: answer the access prompt in unity-lane or handle the Unity dialog himself (first), PlayFab ID, store product IDs, AppLovin keys, OK to delete the Group B character files (~82 MB).
- Night run 23 Dec 21:15: dispatched nothing. The developer is live in the manager session and testing by hand in the Unity editor (Login -> Guest -> menu); the manager told unity-lane not to drive Play mode or run bridge commands until told, and reported usage at 94%. Last commit 7c495521 at 21:11; main was 94 commits ahead of origin at 21:15, and the manager said it was starting a push (result not checked). Developer's urgent items: loading screen never closes after login/guest, theme-matching loading images, new background music. ui-juice-lane is working (task not checked). BLOCKED: perf-lane (8 loading images from Pexels/Unsplash) and qa-lane (3 music tracks from Pixabay) have downloaded nothing; each wants the developer's yes in its own chat, and qa-lane says Pixabay has bot checks, so he may have to download the tracks himself into `Assets/Audio/Music/`. police-lane, ui-design-lane, ui-crowd-lane and android-lane are idle; their progression/HUD work is committed but not run in Play, waiting for the manager to call the final test round. Needs the developer: yes in perf-lane and qa-lane for the downloads (or the files), OK to delete the Group B character files (~82 MB). PlayFab/store/AppLovin IDs: he sets them himself (21:00 decision).
- Night run 24 Dec 00:15: dispatched unity-lane: step 6 in compile/apply/commit-only mode (no Play-mode tests or captures until the manager calls the final round; Login -> Guest -> menu first then); ui-crowd-lane: step 6, PlayerProgression L1-L3 (per its 00:20 reply this was already finished and committed on 23 Dec: API de3c37b3, Hooligan L1-L7 0c8396f4/50d33fe0/1d5f22c3, test `progression-hooligan` = row 5.1d in Docs/Delivery/Final_Test_Round_23Dec.md, not yet run in Unity; lane is idle again); police-lane: step 3/6, Police levels L1-L3 + Police FTUE step 4 if open; ui-design-lane: step 2/6, HUD growth per level + minimap/Settings if open. Not dispatched: perf-lane and qa-lane show needs_input (pending download approvals; the 21:30 decisions move music downloads to the manager session, and loading art now comes from in-game renders, not photos), the manager session itself shows needs_input, and ui-juice-lane and android-lane are not on this run's list. Needs the developer: answer the open prompts in the manager, perf-lane and qa-lane sessions; music files into `Assets/Audio/Music/` if Pixabay blocks the download; OK to delete the Group B character files (~82 MB). He sets the PlayFab/store/AppLovin IDs himself.
- Night run 24 Dec 01:06: dispatched nothing. unity-lane is working on step 6, the final test round (last commit 66f460e1 at 00:51: section 1 BuildAll A1-A4, stream-split/layout, nav-walls PASS 0 inside; mobile import 727724bc; music playlists 38fbd405). The manager told police-lane at about 00:16 that its 00:15 auto-resume task was stale (Police L1-L7 already committed 9fd64d63/4d3a6ed6/2ac8e5ca/a10f09b5) and to stand by for unity-lane's FAILs; ui-design-lane, ui-crowd-lane, android-lane, qa-lane and ui-juice-lane are idle. These lanes are left alone so no parallel edits disturb the test round. perf-lane and the manager show needs_input. Needs the developer: answer the open prompts in the manager and perf-lane sessions; OK to delete the Group B character files (~82 MB). He sets the PlayFab/store/AppLovin IDs himself.
- Night run 24 Dec 02:15: dispatched nothing. unity-lane is working on step 6, the final test round (last commit eda4fad7 at 01:46: isolated police saves turn PoliceLessons off; cb439ccc progression gates only in `progression-hooligan`; main is 7 commits ahead of origin, not pushed). police-lane, ui-design-lane, ui-crowd-lane, perf-lane, qa-lane, ui-juice-lane and android-lane are idle and stand by for unity-lane's FAILs, so no parallel edits disturb the test round. The manager shows needs_input. Needs the developer: answer the open prompt in the manager session; OK to delete the Group B character files (~82 MB). He sets the PlayFab/store/AppLovin IDs himself.
- Night run 24 Dec 03:15: dispatched nothing. unity-lane is working on step 6, the final test round (last commit 73be6744 at 03:03: Police features open when lessons are off, fixes the SEPARATE tile gate in `ftue-police`; 6e4274b7 stale lesson pick guard; main is 9 commits ahead of origin, not pushed). police-lane, ui-design-lane, ui-crowd-lane, perf-lane, qa-lane, ui-juice-lane and android-lane are idle and stand by for unity-lane's FAILs, so no parallel edits disturb the test round. The manager shows needs_input. Needs the developer: answer the open prompt in the manager session; OK to delete the Group B character files (~82 MB). He sets the PlayFab/store/AppLovin IDs himself.
- Night run 24 Dec 04:15: dispatched nothing. unity-lane is working on step 6, the final test round (last commit 235eac7e at 03:38: level restart keeps 'intro seen' so the story card does not block or replay; before it 88ef1265 speaker portrait in the coach slot and c8d27ca1 first launch goes straight into Hooligan L1; main is 8 commits ahead of origin, not pushed). police-lane, ui-design-lane, ui-crowd-lane, perf-lane, qa-lane, ui-juice-lane and android-lane are idle and stand by for unity-lane's FAILs, so no parallel edits disturb the test round. The manager shows needs_input. Needs the developer: answer the open prompt in the manager session; OK to delete the Group B character files (~82 MB). He sets the PlayFab/store/AppLovin IDs himself.
- Night run 24 Dec 05:15: dispatched nothing. unity-lane is working on step 6, the final test round (last commit 112db8c1 at 05:01: progression-police guarded Begin, bounded CompleteLevel loop, real gating, per-step progress file; main is 1 commit ahead of origin, not pushed). police-lane, ui-design-lane, ui-crowd-lane, perf-lane, qa-lane, ui-juice-lane and android-lane are idle and stand by for unity-lane's FAILs, so no parallel edits disturb the test round. The manager shows needs_input. Needs the developer: answer the open prompt in the manager session; OK to delete the Group B character files (~82 MB). He sets the PlayFab/store/AppLovin IDs himself.
- Night run 24 Dec 06:15: dispatched nothing. unity-lane shows needs_input (a prompt is waiting in its session) during step 6, the final test round (last commit 217761e0 at 05:27: bridge polls Temp/utmp-cmd.txt + utmp-status.txt first with guarded IO, FTUE playtest logs SEPARATE tile values; main is level with origin, pushed). police-lane, ui-design-lane, ui-crowd-lane, perf-lane, qa-lane, ui-juice-lane and android-lane are idle and stand by for unity-lane's FAILs, so no parallel edits disturb the test round. The manager shows needs_input. Needs the developer: answer the open prompts in the manager and unity-lane sessions; OK to delete the Group B character files (~82 MB). He sets the PlayFab/store/AppLovin IDs himself.
- Night run 24 Dec 07:15: dispatched nothing. unity-lane still shows needs_input (a prompt has been waiting in its session since about 05:31) during step 6, the final test round; no commit since 217761e0 at 05:27; main is level with origin. police-lane, ui-design-lane, ui-crowd-lane, perf-lane, qa-lane, ui-juice-lane and android-lane are idle and stand by for unity-lane's FAILs. The manager shows needs_input. Needs the developer: answer the open prompts in the manager and unity-lane sessions (step 6 is blocked until then); OK to delete the Group B character files (~82 MB). He sets the PlayFab/store/AppLovin IDs himself.
- Night run 24 Dec 08:15: dispatched nothing. unity-lane is working again on step 6, the final test round (the earlier prompt is cleared; last Unity commit ac07a038 at 08:03: ftue playtest per-phase progress file + 15 min hard stop, Hooligan turn-in-place). areas-lane (A5-A8, last commit 7bf35338 at 08:10), ui-design-lane and ui-juice-lane are also working. police-lane, ui-crowd-lane, perf-lane, qa-lane and android-lane are idle and stand by for unity-lane's FAILs. main is 18 commits ahead of origin, not pushed. The manager is idle. Needs the developer: OK to delete the Group B character files (~82 MB). He sets the PlayFab/store/AppLovin IDs himself.
- Night run 24 Dec 09:15: dispatched nothing. The 5-hour limit has NOT reset yet: the manager reported usage 92% at 08:45 with the reset at about 10:10, so new work now would hit the limit mid-task. All lanes are idle (unity-lane, areas-lane, ui-design-lane, police-lane, perf-lane, ui-crowd-lane, qa-lane, ui-juice-lane, android-lane). Per the 24 Dec 08:20 build-first decision step 6 testing is paused; the manager's next steps after the reset are areas-lane A5 Seafront, then the bulk test round. main = origin/main = 678b5324 (A8 at 08:44), pushed. Needs the developer: OK to delete the Group B character files (~82 MB). He sets the PlayFab/store/AppLovin IDs himself.
- Night run 24 Dec 10:15: dispatched areas-lane: A5 Seafront (the manager's queued next step after the 08:20 build-first decision; compile gates only, no captures). The 5-hour limit reset at about 10:10. Not dispatched: step 6 (bulk test round) stays paused per the 08:20 decision until the manager calls it; unity-lane, ui-design-lane, police-lane, perf-lane, ui-crowd-lane, qa-lane, ui-juice-lane and android-lane are idle with no open NIGHT PLAN step. The manager is idle (notified). main = origin/main = 678b5324. Needs the developer: OK to delete the Group B character files (~82 MB). He sets the PlayFab/store/AppLovin IDs himself.
- Night run 24 Dec 11:15: dispatched nothing. unity-lane is working (last commit 5c44070d at 10:33: campaign L8-L11 on the real A5-A8 points, chasers + RunRoute; main is 11 commits ahead of origin, not pushed). NIGHT PLAN steps 1-5 are done and step 6 (bulk test round) stays paused per the 08:20 build-first decision until the manager calls it. perf-lane and qa-lane are idle with no open step; police-lane, ui-design-lane, ui-crowd-lane and areas-lane did not show in list_sessions this run (state not checked; not replaced, since they have no open step). The manager is idle (notified). Needs the developer: OK to delete the Group B character files (~82 MB). He sets the PlayFab/store/AppLovin IDs himself.
- Night run 24 Dec 12:15: dispatched unity-lane: step 6 = the bulk round the manager started at 11:10 (it went idle at about 11:22 after starting Block 1: Unity restart, BuildAll A1-A4, stream-split/layout, ring-kit, nav-walls; told to read that result, continue Block 2 and the 08:20 queued checks, and hand FAILs to qa-lane). Not dispatched: qa-lane (idle, waits for FAILs), perf-lane (idle, no open step); areas, police, ui-crowd, ui-design, ui-juice and android lanes are archived on purpose (11:10 decision), not restarted. Usage 5h 33%, weekly 73%. main = ed12f5fc, 12 commits ahead of origin, not pushed. Needs the developer: OK to delete the Group B character files (~82 MB). He sets the PlayFab/store/AppLovin IDs himself.
- Night run 24 Dec 13:15: dispatched unity-lane: step 6, continue the bulk round (it went idle at 12:58 after de761d0c: Police progression/later playtests wrapped in UNITY_EDITOR; told to rerun ftue-police SEPARATE, progression-police, Police P6 escort/cuff and wp10-a3 draw calls, then the rest of Block 2 and the 08:20 queued checks, hand code FAILs to qa-lane, push when green or at ~95% usage). Not dispatched: qa-lane (idle, waits for FAILs), perf-lane (idle, no open step); areas, police, ui-crowd, ui-design, ui-juice and android lanes stay archived (11:10 decision). main = de761d0c, 20 commits ahead of origin, not pushed. Needs the developer: OK to delete the Group B character files (~82 MB). He sets the PlayFab/store/AppLovin IDs himself.
- Night run 24 Dec 14:15: dispatched nothing. unity-lane is working on step 6, the bulk round (last commit 4080a33b at 14:07: A5-A8 scenes + NavMesh, stream-layout/split, ring-kit, wp6b controllers/prefabs; main is 28 commits ahead of origin, not pushed). ui-design-lane is also working. qa-lane is idle and waits for FAILs; perf-lane is idle with no open step; areas, police, ui-crowd, ui-juice and android lanes stay archived (11:10 decision). Usage: 5h 70% (resets 15:10), weekly 78%. The manager is idle (notified). Needs the developer: OK to delete the Group B character files (~82 MB). He sets the PlayFab/store/AppLovin IDs himself.
- Night run 24 Dec 15:15: dispatched nothing. unity-lane is working on step 6, the bulk round (last commit a57dd7c3 at 15:14: bold white vector glyphs on the currency '+' and Back buttons; before it loading-art capture camera URP data, A2/A6 loading shots, theme on Confirm/Crew/Missions/Ranks panels, foliage NaN fix). ui-design-lane is also working. qa-lane is idle and waits for FAILs; perf-lane is idle with no open step; areas, police, ui-crowd, ui-juice and android lanes stay archived (11:10 decision). The 5-hour limit reset at 15:10: usage 5h 4%, weekly 82% (weekly resets 22:00). The manager is idle (notified). Needs the developer: OK to delete the Group B character files (~82 MB). He sets the PlayFab/store/AppLovin IDs himself.
- Night run 24 Dec 16:15: dispatched nothing. unity-lane is working on step 6, the bulk round (last commit 115823c0 at 15:37: foliage shader shadow/dusk fix; before it 3b88a6ea capture review fixes; main is 59 commits ahead of origin, not pushed). qa-lane, perf-lane and ui-design-lane are idle (unread) with no open step; areas, police, ui-crowd, ui-juice and android lanes stay archived (11:10 decision). Usage: 5h 18% (resets 20:10), weekly 84% (resets 22:00). The manager is idle (notified). Needs the developer: OK to delete the Group B character files (~82 MB). He sets the PlayFab/store/AppLovin IDs himself.
- Night run 24 Dec 17:15: dispatched unity-lane: step 6, continue the bulk round (it went idle at 17:06 after bcdcbf71 Riot portrait; told to close the remaining Block 2 and 08:20 queued checks, keep off ui-design-lane's UI files, hand FAILs to qa-lane, push when green or near 95% weekly). unity-lane replied it is HOLDING: the manager's 14:00 relayed developer decision says no tests/captures until the manager's GO for the single final round, and push only on explicit manager/developer instruction; it has asked the manager for GO + push. Known FAILs ahead (perf-lane): rainbow-noise foliage crowns, dark neck skin on portraits. ui-design-lane is working (Motion pass 2, last commit 52c25ffd at 17:15). qa-lane and perf-lane are idle (unread) with no open step; areas, police, ui-crowd, ui-juice and android lanes stay archived (11:10 decision). Usage: 5h 43% (resets 20:10), weekly 87% (resets 22:00). main is 74 commits ahead of origin, not pushed. The manager is idle (notified). Needs the developer: OK to delete the Group B character files (~82 MB). He sets the PlayFab/store/AppLovin IDs himself.
- Night run 24 Dec 18:15: dispatched nothing (manager's 17:20 rule: auto-resume only reports; no final round, no push requests). unity-lane is working on the render fix (last commit 62cd1786 at 17:54: render-report bridge; before it 75bbb14f HC_Lit DepthNormals pass for SSAO, 04edca63 foliage shader fragment-stage tint/AO). perf-lane shows needs_input (a prompt waits in its session; it owns the render fix). ui-design-lane is unread (motion pass 3/3 result not checked); qa-lane is unread and waits for FAILs; areas, police, ui-crowd, ui-juice and android lanes stay archived (11:10 decision). Usage: 5h 54% (resets 20:10), weekly 89% (resets 22:00). main is 82 commits ahead of origin, not pushed (only the manager pushes). The manager is idle (notified). Needs the developer: answer the open prompt in perf-lane; OK to delete the Group B character files (~82 MB). He sets the PlayFab/store/AppLovin IDs himself.
- Night run 24 Dec 19:15: dispatched nothing (manager's 17:20 rule: auto-resume only reports). unity-lane is working on the render fix (last commit c556895e at 19:10: CityAtmosphere FindAnyObjectByType fix; before it ada4c614 Home grey root cause, where legacy CityAtmosphere.Apply disabled every Volume, turned fog off and forced lilac ambient; 6f4bf373 loading art hero shots). perf-lane, qa-lane and ui-design-lane are unread with no open step (perf-lane's earlier prompt is cleared); areas, police, ui-crowd, ui-juice and android lanes stay archived (11:10 decision). Usage: 5h 67% (resets 20:10), weekly 91% (resets 22:00). main is 96 commits ahead of origin, not pushed (only the manager pushes; weekly is close to the ~95% push point). The manager is idle (notified). Needs the developer: OK to delete the Group B character files (~82 MB). He sets the PlayFab/store/AppLovin IDs himself.
- Night run 24 Dec 20:15: dispatched nothing (manager's 17:20 rule: auto-resume only reports). unity-lane is working (last commit b9e7982f at 20:10: a move order into a streamed neighbour that is still loading is now queued instead of refused; before it c626b626 wp13-stream/wp9-home test fixes, 39dbabc2 streamer per-phase worst-frame report). perf-lane shows needs_input again (a prompt waits in its session; it owns the render fix). qa-lane and ui-design-lane are unread with no open step; areas, police, ui-crowd, ui-juice and android lanes stay archived (11:10 decision). Usage: 5h 1% (reset at 20:10, next reset 01:10), weekly 92% (resets 22:00). main is 6 commits ahead of origin (it was pushed after 19:15), not pushed since (only the manager pushes). The manager is idle (notified). Needs the developer: answer the open prompt in perf-lane; OK to delete the Group B character files (~82 MB). He sets the PlayFab/store/AppLovin IDs himself.
- Night run 24 Dec 21:15: dispatched nothing (manager's 17:20 rule: auto-resume only reports). unity-lane is working (last commit a22d22a1 at 21:10: no settings gear on the login screen; before it 99a74d06 one random gameplay track per match, 70b7a4a0 popups without a currency bar unless asked). The manager is working. perf-lane still shows needs_input (a prompt waits in its session; it owns the render fix). qa-lane and ui-design-lane are unread with no open step; areas, police, ui-crowd, ui-juice and android lanes stay archived (11:10 decision). Usage: 5h 24% (resets 01:10), weekly 95% (resets 22:00), the ~95% push point; only the manager pushes. main is 5 commits ahead of origin, not pushed. Needs the developer: answer the open prompt in perf-lane; OK to delete the Group B character files (~82 MB). He sets the PlayFab/store/AppLovin IDs himself.
- Night run 24 Dec 22:15: dispatched nothing (manager's 17:20 rule: auto-resume only reports). The final round (step 6) is PAUSED by the manager since 22:05 because the developer is testing by hand in the same editor; the manager restarts it with a code freeze when he is done (resume list: end of `Docs/Delivery/Final_Test_Round_23Dec.md`). unity-lane, perf-lane and the manager show needs_input; qa-lane and ui-design-lane are unread with no open step; areas, police, ui-crowd, ui-juice and android lanes stay archived (11:10 decision). The non-lane session "Shape color selection issue" (local_8f7a3eff) is working in this folder; the manager reports uncommitted GameManager/AreaLoader/loading-screen edits with no known owner. Usage: 5h 51% (resets 01:10), weekly 1% (reset at 22:00). main is 5 commits ahead of origin, not pushed (only the manager pushes). Needs the developer: finish the manual test and tell the manager; answer whether he started "Shape color selection issue"; check the open prompts in unity-lane and perf-lane; OK to delete the Group B character files (~82 MB). He sets the PlayFab/store/AppLovin IDs himself.
- Night run 24 Dec 23:15: dispatched nothing (manager's 17:20 rule: auto-resume only reports). The final round (step 6) is still PAUSED since 22:05 for the developer's manual test in the editor; no later resume is recorded and there is no commit after 8a2c6bf6 (22:04). No lane is working. unity-lane, perf-lane and the manager show needs_input (prompts not read by this run); qa-lane and ui-design-lane are unread with no open step; areas, police, ui-crowd, ui-juice and android lanes stay archived (11:10 decision). The non-lane session "Shape color selection issue" (local_8f7a3eff) is now idle (last active 22:37). Usage: 5h 56% (resets 01:10), weekly 2%. main is 5 commits ahead of origin, not pushed (only the manager pushes). Needs the developer: finish the manual test and tell the manager; check the open prompts in the manager, unity-lane and perf-lane; OK to delete the Group B character files (~82 MB). He sets the PlayFab/store/AppLovin IDs himself.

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

## 23 Dec 21:00 — developer decision
- Real store/ad/PlayFab IDs + privacy URL: developer sets them manually. Lanes must NOT wait on or ask for them.
- Everything else must be finished: crowd visible, vehicles (scale/grounding), Police FTUE step 4, juice pass 1+2, loading screen, music (existing clips), minimap, fight feel, Settings, A2/A4 reruns, perf rerun, build/size/back/startup checks.
- New top priority: simple start + level-by-level progression in both modes (PlayerProgression by ui-crowd-lane; HUD growth by ui-design-lane; Police levels by police-lane). Target: L1-L3 tonight, L1-L7 tomorrow ~14:00.
- 21:05 developer: "testing aik sth baad me". NO per-change playtests/captures now. Lanes write code (0 compile errors + player-compile.ps1) and commit; unity-lane only refreshes/compiles, runs apply/bake tools and commits. ONE big test + capture round at the end, when the manager calls it.

## 23 Dec 21:30 developer decisions (do first after the 00:00 reset)
1. Music: the developer APPROVED adding tracks ("different sound tracks add krdo"). Gameplay = 4-6 slow RTS/strategy tracks in the style of the "EPIC SPORTS" track he likes, NOT anthems, NO sirens; picked at random, with no repeat back-to-back. Sirens/chants remain SFX only. Download in the MANAGER session (lanes refuse relayed approvals) from Pixabay; if a bot check blocks it, ask the developer to drop the files into Assets/Audio/Music/. Then qa-lane does import + MusicDirector random playlist + credits.
2. Loading images: NO real photos (Pexels list rejected). He wants 5-6 per mode in the painted main-menu key-art style, matching the gameplay theme, consistent. No image-gen tool exists in these sessions: make them from in-game renders (loading-art:capture) + a painterly/key-art post-process in the same style as the menu art, or Blender renders. Remove the rejected photo plan.
3. Loading-stuck fix 01defdc5 is pushed; verify Login → Guest → menu first in the final round.
- 21:35 CORRECTION to item 1 (this replaces it): FRONTEND scenes (login, GDPR, main menu, mode select, loading, shop, i.e. everything outside gameplay) = "EPIC SPORTS" + 4-5 similar epic sports tracks, random pick, no back-to-back repeat. GAMEPLAY = separate slow strategy/RTS theme tracks (not sports, not anthems, no sirens) at LOW volume, ducked under SFX; SFX are the focus and must never be masked.

## 24 Dec 08:20 build-first decision
The developer: stop testing and screenshots for now; build a lot first, then one bulk test round in Unity, fix those bugs, and show everything together. All lanes: compile gates only. unity-lane stops the final-round chain after the current test. Queued test/capture work (anim-shots, scale-audit, wp13-seam, ui-fit-audit, area-visibility-audit, A5-A8 builds/captures, ftue-police retry, mounted-police zoom check) waits for the bulk round.

## 24 Dec 11:10 bulk round started (manager)
The build batch is finished: A5-A8 areas + spawns, Hooligan L8-L12, Police L8-L10, HUD campaign tiles, 3D icons, the new menu, UI motion, the kit backdrop ring and the area ambience. The BULK ROUND has STARTED: unity-lane runs it (Unity restart, rebuild, playtests, visual checks, A5-A8 builds), and qa-lane fixes FAILs. The areas, police, ui-crowd, ui-design, ui-juice and android lanes are ARCHIVED on purpose (the developer: "jo behtr lge karo", to free RAM: 0.4 GB was free). Auto-resume: don't restart or dispatch the archived lanes; only report.

## 24 Dec 17:20 manager rule for auto-resume
Do NOT dispatch the bulk/final test round and do NOT ask lanes to push. The developer's 14:00 rule is still in force: build to 100% first, then one final round that the MANAGER starts. Only the manager pushes main (end of day or ~95% usage). The open work is the render fix (Unity 6000.7 default volume: Exposure/SSR/SurfaceCache GI/SSAO, rainbow trees, flat grey render, neck speckle; owned by perf-lane with A/B from unity-lane) and ui-design-lane's motion pass 3/3. Auto-resume only reports.
