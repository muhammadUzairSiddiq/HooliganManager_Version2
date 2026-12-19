# city-framework (WP1 + WP2), 11 Dec 2026: hand-over

Commits on `m3-new-city`: 6b3bae5c, 290efa34, 55ec4474, 279dc9d4.

**Docs**
- `Docs/Recovery/New_City/WP1_WP2_Framework_Greybox.md`
- `Docs/Recovery/New_City/Camera_Match.md`
- Top entry of `Docs/Recovery/Implementation_Status.md`

**What other sessions need to know**
- **Scenes.** Open `Assets/NewCity/Scenes/NewCity_Persistent.unity` and press Play. A1 loads.
  The dev panel at the top right travels A1-A4 and toggles Day/Dusk and High/Medium.
  Area scenes are NOT in Build Settings yet (WP9/WP14).
- **Point ids.** Gameplay should look up points by id: `CityPointIds` constants with
  `CityPointRegistry.Get(id)`. Crowd routes are `CityPoint`s of type CrowdRoute with a
  SplineContainer; use `RoutePosition(t)`.
- **Spawn timing.** Spawn on `AreaLoader.Instance.AreaReady`; the screen is still black then.
- **Character scale (WP6/WP11).** The references draw people at 50-55 px, about 1.7 times true
  scale next to their vans and buildings. At the 60 m default a true 1.8 m person is 29.5 px
  (1672x941). Recommended: a zoom-dependent character display scale, 1.0 at 38 m up to about
  1.7 at 60 m and beyond. The manager has not decided this yet.
- **Bridge.** Write one command into `.utmp/newcity-command.txt`: `build`, `build:A2`, `checks`,
  `camera-match[:d,...]`, `editor-state`, `open-persistent` or `refresh`. Then focus the editor.
  Do not edit scripts while a Play-mode command runs: the run now stops with "interrupted"
  instead of hanging.
- **Checks.** `Artifacts/NewCity/newcity-checks.txt`: PASS, 71 passed, 0 failed. Editor only;
  no device run.
