# GLOBAL HANDOFF: read this one file first (20 Dec 2026, about 07:45 PKT)

The developer is moving to a new PC. All work was stopped at this point, committed and pushed to GitHub on both
`m3-new-city` and `main`. A new Claude session reads this file once and can start. Read the other docs only when a
task below needs them; do not reread everything (usage limits).

## 1. New PC setup (do once)

1. Clone `https://github.com/muhammadUzairSiddiq/HooliganManager_Version2`. Only `main` exists now (20 Dec); work on `main`.

2. Unity **6000.7.1f1** (since 22 Dec; was 6000.0.80f1), Android build support, and **Git for Windows** (the mesh
   simplifier package is a git URL). First open re-imports everything (long).
3. Restore Claude memory: `powershell -ExecutionPolicy Bypass -File Docs/ClaudeBrain/tools/restore-brain.ps1`.
4. **Not in git: copy these manually from the old PC.**
   - `D:\Tools\Mixamo_Downloads\WP6b\` (the developer's Mixamo downloads: Remy, Swat, Ch01/Ch22/Ch23 = Brian/Josh/Megan,
     30 `Swat@*.fbx` clips). The clips that the game uses are already in `Assets/NewCity/Art/Characters/WP6b/`.
   - `D:\Tools\Blender\blender-5.3.1-windows-x64\` (portable Blender, used headless for kit/character work).
   - The 4 combined meshes over 100 MB that are gitignored (see `.gitignore`). Search the old PC for them, or rebuild them
     with the editor build commands.
   - `Artifacts/NewCity/wp9-save.json` and `Artifacts/NewCity/Police/wp10-save.json` are test saves (never committed).
     The harness recreates them.
5. Editor bridge: write one command into `.utmp/newcity-command.txt` (result in `Artifacts/NewCity/editor-status.txt`).
   The editor only reads it while it ticks. Wake it with `Docs/ClaudeBrain/tools/wake-unity.ps1` (it focuses Unity and sends
   Ctrl+R). Character builds use `.utmp/wp6-command.txt` (`wp6b-build`). A full round script example is
   `Docs/ClaudeBrain/pending-code/round-r20.sh.txt`.
6. Offline compile check without Unity: `dotnet csc` with `Library/Bee/artifacts/*.dag/Assembly-CSharp.rsp` (see memory
   `hooligan-build-tooling.md`). The Library folder exists only after the first Unity import.

## 2. Who and what

- Developer: Uzair, who writes Roman Urdu. Answer in short Roman Urdu. Client: O Kilic.
- Game: Hooligan Manager, a Unity mobile RTS in landscape. New city "Harbourne", areas A1-A4. Modes: Hooligan
  (Home / Matchday / Away) and Police.
- Milestones: M1 done; M2 approved and paid 8 Dec; **M3** is the new city, the complete Police mode, Hooligan in the new
  city, Mixamo characters and the front end (WP14); M4 is polish, device QA and store.
- The full state is in `Docs/ClaudeBrain/PROJECT_STATE.md`, and the evidence log is in
  `Docs/Recovery/Implementation_Status.md` (newest entry on top).

## 3. The developer's complaints on 20 Dec (from the screenshot of the A4 Away "FULL TIME" screen), and their status

| # | Developer's words (short) | Status |
|---|---|---|
| 1 | "Still old 3D world space UI" (PLATFORM 2, RECRUITMENT, CLOCK TOWER, TAXI FAST TRAVEL floating labels) | **DONE in code, checked in wp9 Home.** No floating 3D text or task pins in the new city. Rings under units and the order arrow stay. |
| 2 | Only the new Mixamo characters plus Remy, Brian, SWAT guy and Megan, which he added manually. No other character may appear. | **PARTLY.** On-street bodies were already WP6b only (old-character scan PASS on 19 Dec). The crowd is rebaked with Mixamo clips. **Pending:** the squad-panel faces still come from the old M2 face atlas (other people), and the old character files are still in the project. See 5.1 and 5.2. |
| 3 | "Usless characters remove karo project se bhi" | **PENDING, needs a file-list confirmation from the developer first** (5.2). |
| 4 | Lagging. Cut the zoom-out by 50% so that half as much city renders. | **DONE.** Max zoom 90 to 60 m, default 76 to 54 m (the visible ground area is about 44% of before). |
| 5 | Occlusion culling: hide or destroy what is behind | **DONE as a runtime distance culler** (`NewCityRenderCuller`, 5.4 explains why it is not baked occlusion). Not yet measured (5.3). |
| 6 | Animations make no sense: characters use a carrying walk instead of a normal walk | **DONE in controllers.** Locomotion now uses the Mixamo Walking and Running clips. Not yet looked at in a capture. |
| 7 | Fans: many of them, low poly, but they look completely different from the Mixamo characters. Proper walk, run, scream (cheer) and taunt Mixamo animations, each with a purpose. | **PARTLY.** Crowd pose libraries are rebaked from WP6b bodies with Mixamo Cheer, Clap, Taunt, Taunt Gesture and Walk. **Pending:** textures (5.5), and linking crowd actions to events (5.6). |
| 8 | Optimize every character for mobile. Fewest draw calls, optimized meshes, "sari techniques". Do not compromise quality. | **PARTLY.** Animator off-screen culling, distance culler, far clip, zoom cut and no TMP world text are done. Full pass pending (5.3). |
| 9 | UI overlaps, too many popups, "quality wise bullshit", does not match the new UI | **PENDING** (5.7). |

## 4. Done on 20 Dec in this session (all committed)

Code:
- `Assets/NewCity/UI/Scripts/WorldUILabel.cs`: `HideInGame = true`. In Play mode a label keeps its data but builds no
  mesh or text and draws nothing. This covers the area, crowd, group, task and Police labels in both modes.
- `Assets/Scripts/Battle/ZoneLabelUtil.cs`: old TMP zone labels are never mirrored or drawn in the new city.
- `Assets/Scripts/NewCity/NewCityHooligan.cs`:
  - `AddTaskPins` returns early (no 3D pins).
  - `DisplayNear/Far` changed from 38/84 to 28/60.
  - WP6 bodies that are not police get `Animator.cullingMode = CullUpdateTransforms`.
- `Assets/Scripts/NewCity/CityCameraRig.cs`, Design: Default 54, Min 26, Max 60 (were 76/32/90). The Hooligan camera
  (`CameraPanTouchOnly`) reads the same constants.
- **New** `Assets/Scripts/NewCity/NewCityRenderCuller.cs`:
  - Starts by itself when a `NewCity_A*` scene is loaded.
  - The far clip follows the frame, clamped to 80-320 m. It was 2500 m on the Hooligan camera and 700 m on the rig.
  - Static area MeshRenderers past the frame's reach get `forceRenderingOff`. Small props stop at 78% of that reach.
  - Moving objects, UI and ground slabs are never touched.
  - `NewCityRenderCuller.Enabled` turns it off for A/B tests.
- `Assets/Scripts/Editor/NewCity/NewCityCharacterSetup.cs`: Fan and Police locomotion uses `MX_Walk` 1.4, `MX_Run` 3.5
  and `MX_Run` 6. They replaced the Blender `Walk`/`Walk_Patrol`/`Run`/`Sprint`, whose retarget looked like a carry.
- **New clips** in `Assets/NewCity/Art/Characters/WP6b/Anims/`, copied from the Mixamo files the developer supplied in
  `Assets/NEW ANIMATIONS & Characters/`, with fresh GUIDs:

  | New clip | Copied from |
  |---|---|
  | `MX_Walk` | Ch38 Walking |
  | `MX_Run` | Ch38 Running |
  | `MX_Clap` | Ch38 Clapping |
  | `MX_Cheer` | Supporters Cheering |
  | `MX_Taunt_Gesture` | Ch38 Taunt Gesture |

- `Assets/Scripts/Editor/NewCity/NewCityCrowdPoses.cs`:
  - The crowd sets use the Mixamo clips:
    - Home and Rival: Cheer, Clap, Taunt, Taunt Gesture and Walk.
    - Police and stewards: Idle, Look Around and Talk.
  - Mixamo clips are loaded by file name.
  - A library rebakes whenever a look or clip changes.
  - New `Rebake()` method.
- `Assets/Scripts/Editor/NewCity/NewCityEditorBridge.cs`: new command `crowd-rebake`. It logs to
  `Artifacts/NewCity/crowd-rebake.txt`.
- `NewCityHooliganPlaytest.cs`: the old check for "5 WP12 task pins" now checks that there are 0 pins and no world label
  is drawn.

Evidence (Unity editor only, no device):
- Offline csc compile of runtime and editor assemblies: 0 errors. Unity compiled at 07:29.
- `wp6b-build`: RESULT PASS. `AC_Fan` and `AC_Police` reference `MX_Walk` and `MX_Run`.
- `crowd-rebake` at 07:31:
  - Home 10 variants, Rival 6, Police 6, Steward 3 (Mounted unchanged).
  - Impostor atlases rebaked in place.
- **wp9 Home: 63 passed / 1 failed, 0 console errors.**
  - The new "no floating 3D pins or labels" check passed.
  - The only failure is the old check "Display scale 1.0 at 38 m, people 2.0 at 84 m". It still uses the old 38/84 numbers
    and must be updated to 28/60 (5.8).
- **Not run (stopped by the developer):** wp9 Away, zoom-limits, old-char-scan, the Police suites and perf numbers. No
  captures of the new walk or crowd yet.

## 5. Pending, in order (do these next)

1. **Squad-panel faces.**
   - `ModernCityHud` uses `Resources/M2Presentation/CrewFaces` (old AI faces). The code to fix it is ready in
     `Docs/ClaudeBrain/pending-code/NewCityPortraits.cs.txt`. It renders the WP6b heads into
     `Assets/Resources/NewCityPortraits/CrewFaces.png`, a 4x4 atlas with the same cell layout as the old one.
   - Wire it up:
     - (a) Copy the file to `Assets/Scripts/Editor/NewCity/NewCityPortraits.cs`.
     - (b) In `NewCityHooligan`, add
       `public static readonly string[] PortraitLooks = { "WP6b_Josh_Home","WP6b_Remy_Home","WP6b_Brian_Home","WP6b_Megan_Home","WP6b_Josh_Rival","WP6b_Remy_Rival","WP6b_Brian_Rival","WP6b_Megan_Rival" };`
       and `PortraitSlot(name) = Array.IndexOf(PortraitLooks, CrewMember(name).name)`.
     - (c) Add the bridge command `wp6b-portraits` that runs `NewCityPortraits.Build()`.
     - (d) In `ModernCityHud`, add a `Faces` property: in the new city, load `NewCityPortraits/CrewFaces`, otherwise use
       `profileAtlas`. Use it at lines ~638/650/653. In the new city, `FaceCrop` uses `PortraitSlot(member.AgentName)`.
     - (e) Check it in a capture.
2. **Delete the unused characters from the project** (the developer asked; **show him the list and get a yes first**).
   - The candidates are not referenced by the new city:
     - `Assets/NewCity/Art/Characters/{Fan_Home_A,B,C,F, Fan_Rival_A,B, Police_Patrol, Police_Patrol_F, Police_Riot, Police_Mounted, Steward}.fbx`.
       0 prefab/scene references. Keep `Police_Horse` and `Police_Dog`.
     - `Assets/NEW ANIMATIONS & Characters/{Gang Guy Ninja, Gang Guy Olivia, Gang Guy SHANON, Local Guy James}.fbx`
       (about 50-60 MB each).
     - `Assets/Generated/NewRoleCharacters/` (58 MB, old role prefabs), `Assets/Floreswa/`, `Assets/Models/Character/` and
       `Assets/Resources/FloreswaCrowd/` (old crowd poses).
     - The `M2Presentation/CrewFaces` atlas, after 5.1.
   - Risks: old-city or editor-only scripts reference some of these by path string (`NewCharacterPipeline`,
     `PoliceActionAuthoring`, `FloreswaCrowdBuilder`, `CharacterPortraitRegistry` in `Gameplay.unity`).
     - Before deleting, grep the GUIDs across `*.unity`, `*.prefab`, `*.asset` and `*.controller`.
     - Remove registry entries.
     - Delete the dead editor tools, or guard them.
   - After the deletion, run `old-char-scan`, wp9 Home/Matchday/Away and Police A1.
   - Keep the clips that are still used (the `Ch38_*` clips were copied, so the sources can go too).
3. **Full mobile optimization pass** (the developer's condition: no visible quality loss; show before and after captures).
   - Measure first, with `NewCityPerf` (`Artifacts/NewCity/perf-*.txt`): draw calls, batches, triangles and ms, at default
     zoom and at max zoom, in A1 and A2, with `NewCityRenderCuller.Enabled` on and off.
   - Then work through:
     - SRP batcher and GPU instancing on every character and kit material.
     - Static batching for the area kit (bridge `static-batching-android`).
     - LODGroups on the WP6b characters (LOD0 ≤ 8000 tris; check LOD1/LOD2 and the screen-size thresholds).
     - Shadow distance down to about 1.5 × zoom distance on High and Medium.
       This is runtime only, through QualitySettings or a URP asset copy. Do not edit the URP asset in Play mode.
     - Shadows off for small props.
     - Crowd mesh-or-impostor distance.
     - The per-frame GC hunt (about 50 KB per frame before; the TMP world labels are gone now).
     - Texture sizes and ASTC on Android.
     - The 150 MB APK target.
   - Profile a **development build on an Android device**. The editor numbers are not device numbers.
4. **Occlusion.** Unity baked occlusion was not used:
   - `CityAtmosphere` and `CameraPanTouchOnly` force `useOcclusionCulling = false` ("bad data made buildings vanish").
   - Hooligan mode keeps the Gameplay scene active, so area occlusion data would not be read.
   - From a 35-44° RTS camera, buildings seldom fully hide other buildings.
   - If the developer still wants a bake: bake per area scene (about 223 occluder-static objects per area already), make
     the area the active scene in Hooligan mode, and remove the two `useOcclusionCulling = false` lines. Test carefully.
5. **Fan crowd look.** The pose meshes carry the WP6b kit texture as vertex colour on the LOD2 skin (about 800 tris), so
   up close they look blotchy and different from the textured units.
   - Better: keep uv0 and sample a per-kit texture atlas (Remy/Brian/Josh/Megan) in the instanced crowd shader
     (`Hooligan/Supplied Instanced Supporter`) and the impostor bake. Same draw-call count, real textures.
6. **Crowd actions with a purpose** (the developer asked; the reply promised it).
   - Drive the crowd variant by game events:
     - Rival group within range: Taunt / Taunt Gesture.
     - Goal or win: Cheer.
     - Kick-off and walk-out: Clap.
     - Police charge: Run (MX_Run, flee).
   - Pavement walkers use MX_Walk.
   - `CityCrowd.Group.actions` picks variants. Add an event API (for example `CityCrowd.Play(kitGroup, action, seconds)`)
     and call it from the Matchday and Away directors.
   - Download more Mixamo clips only through the developer's own login (a scream/shout clip is not in the project yet).
7. **UI overlaps and popups** (screenshot: the "FULL TIME" result panel sits over the map and minimap, the event feed
   repeats it, and the "TAP TO FIND" member edge buttons overlap the panel). Make one result modal in the new UI kit
   (`UiKitSkin`, WP14), remove the duplicate popups, and put the edge buttons under the modal. Run the responsive check at
   the 4 resolutions.
8. **Tests to update or run:**
   - The wp9 Home display-scale check should use 28/60.
   - The zoom-limits and checks suites (zoom range 26-60, pitch).
   - wp9 Matchday/Away, wp13 matchday/away/rts/manage, Police A1-A4 and old-char-scan.
   - Police world labels are hidden now: check the Police suites that read label visibility.
9. Older M3 items still open (from `PROJECT_STATE.md`):
   - The P6 hand-IK peak on A2.
   - Away escorts that diverge.
   - WP14 blocked on the developer: PlayFab title ID, IAP product IDs, AppLovin SDK key and ad unit IDs.
   - Device QA (Android/iOS). Never claim it from editor checks.

## 6. Standing rules (short; full set in `Docs/ClaudeBrain/memory/`)

**Global quality gates (developer, 22 Dec): check these BEFORE and AFTER every piece of work, in every lane.**
1. **Character movement is realistic:** natural walk/run speeds and Mixamo locomotion, no sliding, no slow motion,
   no clustering or overlap in fights.
2. **Characters walk only on footpaths (pavements) and roads.** Nobody passes through walls, houses or fences, and
   nobody ends up behind a wall. A NavMesh or path change must be re-checked with the nav-wall check (target 0
   path points inside buildings).
3. **Well optimized and stable:** draw calls, batches, frame time and FPS stay stable; no per-frame GC spikes. Any
   change that adds characters, effects, UI or audio is measured before and after (`perf-render`). Editor numbers
   are not device numbers.
4. **Police mode follows the client exactly:** the client's words in `Docs/Recovery/Sources/Client_Messages_December_09.md`
   (commander + hybrid, teams assigned to tasks that act automatically, live follow, re-assign anytime, shifts AND
   matchdays, escort to station, career AND missions) and the reference images in
   `Docs/Recovery/Sources/December_09_References/police_ref_1..6.jpg` (inspiration for layout and atmosphere, not a copy).
These are permanent watch items: treat any violation as a bug and fix it before new features.

- The client's words drive design. Existing code is only backend. Act as the producer and decide; do not wait.
- Log every change and its test evidence in `Docs/Recovery/Implementation_Status.md` (top) and `PROJECT_STATE.md`.
- Verify in Play mode before saying "done". Batch the work, then one test round. Few captures.
- Only one session drives the Unity editor at a time.
- Do not commit `wp9-save.json` or `wp10-save.json`, `ProjectSettings/QualitySettings.asset`, `Assets/NewCity/Art/Models/**`
  (unless intended), files over 100 MB, or secrets/IDs.
- Never report Android/iOS validation from editor checks.
- Before committing runtime code, run `powershell -File Docs/ClaudeBrain/tools/player-compile.ps1` (Android/iOS x dev/release, no UNITY_EDITOR; `-Head` checks the committed tree). It must say 0 errors; the editor compile hides editor-only API leaks that break device builds.
