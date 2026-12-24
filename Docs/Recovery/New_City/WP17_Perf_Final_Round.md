# WP17 perf-lane: checks for the final test round (nothing below has been run yet)

All numbers so far are EDITOR numbers (2400x1080). Findings: frame is fill-bound (render scale 0.7 halves it), project scripts cost ~0, crowd is not the cost; r9 A1 120 DC / 16.7 ms, A2 114 / 17.3, matchday 114 / 18.6 ms (A2 crowd/traffic were asleep: streamSkip bug, fixed in 0bea5679 -> re-measure).

Run in this order (unity-lane drives the editor; commands go through the bridge):
1. Stream-split: `stream-split` -> `stream-split:apply` -> `stream-layout:apply` -> `streamer-setup` -> `wp10-stream`. Expect log lines `[CityAreaStreamer] A2: integrate X ms, worst frame while loading Y ms`; target worst frame < 100 ms (before the split: A2 562 ms, A3 393, A4 531). Check the seam: no gap, NavMesh walkable across borders, units rescued, backdrop ring side hidden toward the neighbour.
2. `crowd-relink` check: WP6b libraries have no null poses (Home 772 variants). `crowd-atlas-rebake` must not null them again (fixed: variants assigned before save).
3. `perf-render:r11:A1,A2` then `perf-render:matchday` (BUDGET PASS/FAIL, TOP MARKERS block), `perf-cpu:A1`, `perf-gc:A1`.
4. CityCrowd time-sliced bake (4 ms/frame, nearest first) + 0.8 s reveal: area enable shows no single spike; `wp9-matchday` still shows the matchday fans; anything reading `CityCrowd.Population` right after enable must wait ~1 s.
5. CityTraffic spawns cars over frames (4 ms): cars appear within ~1 s, none missing.
6. `perf-build-win` then three runs: `HooliganPerf.exe -screen-width 2400 -screen-height 1080 -screen-fullscreen 0 -perfAutoplay A2Matchday -tier Low|Mid|High -seconds 60` -> `perf-autoplay-<Tier>.txt` (target avg <= 16 ms; Low in builds also has the 30 fps cap, adaptive render scale, crowd 50%, mesh distance .6, soft shadows off).
7. In a build, confirm the reflection setters worked (Low: soft shadows off, 1 cascade): MobileQualityTier log line + a screenshot.
8. Never claim phone numbers from these; a device pass is separate.

9. Seam check (24 Dec, top-priority bug "rough empty 3D models between areas"): bridge `wp13-seam` (Home on A1; walks one crew member A1 -> A2, A3, A4 along the NavMesh). PASS only if it arrives by walking (no step over 2.5 m, never off the NavMesh) and writes Artifacts/NewCity/Captures/SEAM_A1_to_A2/A3/A4.png at the default zoom: look at them for grey boxes (backdrop ring), bare shells, a ground gap or a kerb step at the seam.
   `wp13-seam` also checks, per seam: (3) ground height equal within 5 cm at 2 m either side, (2) sun/ambient/fog unchanged after streaming the neighbour, (4) slowest frame while crossing (<250 ms editor, target 120), captures during the pan (`..._pan1_approach`, `..._pan2_crossing`), and reports (5) how many cars drove across a seam (CityTraffic hands a car over when a lane end meets a lane start of a loaded neighbour within 8 m, same heading; info only). Not covered by a check: (6) there is no per-area ambience audio in the project yet, so nothing to crossfade; (7) streaming raises no toast/spinner (only AreaChanged is fired; the HUD title still changes only on teleports).
