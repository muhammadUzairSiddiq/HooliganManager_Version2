# Police Mode: handoff for the next session (09 Dec 2026)

## 1. The owner's direction (09 Dec 2026, overrides earlier police design where they conflict)

The owner rejected the current Police Mode experience. In their own words, summarised:

- "Police Mode must be a full RTS STRATEGY game." Right now officers just walk somewhere, stop near a
  marker, and a message or popup says the task is done ("barrier move up"). That is **useless (fazool)**.
- **Every action, down to the smallest, needs its own animation.** Arrest, handcuff, escort, push a
  crowd back, lift a barrier, set cones, radio call, baton, shield line, enter/exit car, and so on.
  Take the police models into Blender and author animations, or use Mixamo or any other free source.
  The owner gives **full access and authority** for this.
- Quality bar: **professional, high quality**. Today nothing is interesting or unique and there is no
  story; one officer goes one way, another goes the other way.
- Needed: a **proper story plan** and a **movie-style script** (a screenplay, NOT C#) for the whole
  Police Mode, written as a senior game producer with 15+ years' experience.
- It must stay **simple for the player** (always obvious what to do and how), yet unique, engaging,
  and built on **RTS strategy tasks**.
- **No video** is needed now. Focus only on Police Mode.

Earlier owner rules that still apply:
- Top-down game: no unit may ever be hidden under a roof. Prefer keeping units out from under roofs;
  otherwise hide the roof. Implemented in `RtsBuildingVisibility` (08 Dec), not yet Play-mode verified.
- No popups in the middle of action; police are never static; roadblocks and barriers; only the
  "Police Car New" model; keep it simple (`Police_Mode_Design.md` C5-C8).

## 2. Source material, in priority order

1. Owner direction above, plus `Assets/HOOLIGAN.md` (project bible, reference game, milestones).
2. Client requirements C1-C8 with sources: `Docs/Recovery/Police_Mode_Design.md` §1. Key quotes:
   - maintain law and order; manage officers, vehicles and resources; patrol, respond, control
     crowds, prevent violence;
   - 18 Nov HQ picture: "proper police headquarters with garages, multiple police vehicles, officers,
     parking areas, security gates ... not simply a menu with police missions". Picture:
     `Docs/Recovery/Sources/November_18_References/police_hq.png`;
   - the proposal (`tmp/pdfs/proposal/proposal.txt`): same RTS command language; patrol, respond to
     disorder, secure an area, arrest targeted firm members;
   - Matchday phases, with police monitoring groups and controlling crowds.
3. Full client chat transcript (Nov-Dec): the session transcript
   `C:\Users\User\.claude\projects\D--Holligan-Manager-Version-2-HooliganManager-Version2\179f4da1-*.jsonl`
   (line 3 holds the extracted chats).
4. `Docs/Milestone-03-checklist.md` (M3 scope: Police, PlayFab, Ads, IAP), `Docs/AI_SCOPE_GUARDRAILS.txt`,
   and `Docs/Recovery/Implementation_Status.md` (top entries).

## 3. What exists now (code is a backend to build on, not the design)

- `Assets/Scripts/Battle/PoliceCityMode.cs`: separate police career in the city.
  - HUD in the M2 layout: shift tasks, dispatch log, coach strip with SEND n, officers card, and a
    command bar reading MOVE ARREST GUARD PATROL RETREAT STOP.
  - Timed calls with response windows. A late call costs 5 trust once.
  - ARREST walks, detains (a 5 s timer, **no animation**), escorts and books at the station.
  - Station rooms are bought in DISPATCH: GARAGE 2 (second car), MEDICAL, CCTV, HIRE OFFICER.
  - Matchday phases appear in the shift title; barrier-down call (kind 4); firm-march call (kind 3)
    with 6 marchers; stadium clash with SEND 2.
  - Call points are placed only where the camera can see them (`CameraClear` / `OpenPoint`).
  - **The problem:** each task is "stand near the marker for N seconds, then a message". The owner
    wants this replaced with real, animated, strategic actions.
- `Assets/Scripts/SaveDataInLocal/PoliceCampaignStore.cs`: save (`EditorSaveOverride + ".police.json"`)
  and shift calls. Grades A-D from on-time calls, bookings and bribes.
- `PolicePatrolVehicle.cs` (multi-car, capacity 6), `PoliceRecoveryVehicle.cs`,
  `PoliceCrowdOperations.cs` (stadium clash), `CityRoadIncidentSystem.cs` (road jobs).
- `GuidedCityTutorial.cs` `BuildPolice`: a 7-step guide (`PoliceVersion=5`).
- Role screen Police card: `UI/Landscape/SimpleShellLayout.cs` (CONTINUE / NEW CAREER).
- Shared visibility: `Battle/RtsBuildingVisibility.cs` hides roofs, canopies and walls over any
  on-screen unit.
- Officer models and animation: officers are `AgentController` units, painted blue
  (`CrewKit.PaintShirt`). Animation runs through `AgentAnimController`. The police car model is
  "Police Car New" in `Resources/Vehicles/PoliceCar`. Blender (headless) and the existing animation
  import pipeline: see memory `hooligan-build-tooling.md`.

## 4. Tests and the editor

- The Unity editor (6000.0.80f1) is open again. Nobody else is using it; the client-pass session has
  stopped.
- Do not touch that session's uncommitted files, and do not commit them:
  - `BattleManager.cs`, `BodySeparation.cs`, `AgentAnimController.cs`, `AgentController.cs`,
    `EnemyController.cs`;
  - `GameplayTuning.cs`, `GameplayTuning.asset`;
  - `CrowdCoachPlaytest.cs`, `GuidedTutorialPlaytest.cs`, `LineWalkerProbe.cs`;
  - the top entry of `Implementation_Status.md`.
- Police checks are triggered by writing a command to `.utmp/police-command.txt`, polled by
  `Editor/Landscape/PoliceCorePlaytest.cs`:
  - `police-core-playtest` writes its report to `Artifacts/Recovery/police-core-playtest.txt`.
    Last result: 42/42, before the 08 Dec top-view additions (2 new checks not yet run);
  - `police-video` exists (`PoliceShowcaseVideo.cs`) but no video is wanted now.
- Other police checks go through the general bridge: write to `.utmp/landscape-command.txt`, read
  `Artifacts/LandscapeUI/editor-status.txt`.
  - `police-career-playtest`: 48/1. "SHOW ME focuses the detained suspect" also failed before M3.
  - `police-operations-playtest`: 39/2. The bribe check fails because the officer stays about 32 m
    from the crowd suspect; it now logs a diagnostic NOTE.
- Keep Unity in front during runs, or it stalls. Focus helper:
  `powershell -File C:\Users\User\AppData\Local\Temp\claude\s\440008941079\scratchpad\focus.ps1 <minutes>`.
- Offline compile check, with no editor needed: run `dotnet.exe` and `csc.dll` from
  `C:/Users/User/Desktop/D drive Data/Unity Game Engine/6000.0.80f1/Editor/Data` with the rsp files
  `rt.rsp` and `ed.rsp` in the scratchpad above. See memory `hooligan-build-tooling.md`.
- Project rules (AGENTS.md):
  - use isolated saves;
  - log every change, with real Play-mode evidence, in `Implementation_Status.md`;
  - never claim device validation from editor checks;
  - commit only when the user asks.

## 5. What the next session should deliver, in order

1. **Police Mode story plan + screenplay** (movie-style, not code), e.g. `Docs/Recovery/Police_Mode_Story.md`:
   - premise, main characters (the commander/player, sergeant, rookie, the rival firm leaders, the
     city), and a campaign arc across shifts or chapters tied to Matchdays;
   - per chapter: scenes, dialogue beats, and the exact RTS tasks with clear player verbs and the
     visible animated outcome of each;
   - every task strategic (positioning, splitting forces, timing, resources, vehicles, cordons,
     de-escalate or arrest), yet one tap to understand.
2. **Animation list**: every police action mapped to an animation clip, with its source (Mixamo,
   free libraries, or authored in Blender), retargeted to the officer rig.
3. Get the owner's approval on 1-2. Then implement chapter 1 end to end, with real animations, no
   "stand and wait for a message" tasks, Play-mode evidence, and logs.
