# Unity lane handoff (start point after a context reset)

## 19-20 Dec 2026 handover to `unity-lane` (all commits local on m3-new-city, never pushed)

**State:**
- Main Menu -> Gameplay now starts new-city Hooligan. The marker `Assets/Resources/NewCityHooliganEntry.txt` was added in 07fe174e.
- Before that, the developer was playing the OLD city. That was the cause of the old characters, old 3D buttons and lag they saw.
- New-city Police is still only reachable through the dev `NewCityHud` toggle until the front-end batch lands.

**Last round (round 4, 22:50-23:47, editor Play mode only, no device):**

| Suite | Result |
|---|---|
| Police A1 / A2 / A3 | 32/1, 37/1, 39/1 |
| WP9 Home | 64/0 PASS |
| WP9 Matchday | 43/0 PASS |
| WP9 Away (round 3) | 43/0 |
| wp13 matchday (round 3) | 16/0 |
| wp13 rts (round 3) | 21/0 |
| wp13 manage | 13/0 PASS |
| wp13 away | 6/4 |
| old-character scan | PASS (instanced crowd, kit slots and Resources loads checked too) |
| checks | interrupted by a script reload; rerun. Round 3 was 84/1, the bootstrap wait (now 90 s). |
| wp9-oldcity | 4/5: expected, the marker now sends Gameplay to the new city (the old city is retired by decision) |

- Police: the only failure in each area is P6 hand IK; the gap is now 0.058–0.064 m max against a 0.05 threshold (mean 0.015–0.035).

**Open (in order):**
1. **Front-end batch**, approved: Login -> MainMenu -> Hooligan New (A1) / Police New / Shop.
   - Copy from `C:\Users\User\AppData\Local\Temp\claude\s\740172831738\scratchpad\wp14fe\`:
     - `Frontend\*.cs` -> `Assets/Scripts/Frontend/`
     - `UI\MainMenuController.cs` -> `Assets/Scripts/UI/` (`UI\ins.txt` is the flow notes)
     - `NewCity\NewCityHooliganEntry.cs` -> `Assets/Scripts/NewCity/`
     - `Editor\Frontend\FrontendSceneBuilder.cs` -> `Assets/Scripts/Editor/Frontend/`
   - Copy from `C:\Users\User\AppData\Local\Temp\claude\s\773825961569\scratchpad\shop\`:
     - `Runtime\*.cs` -> `Assets/Scripts/Shop/`
     - `Editor\ShopSceneBuilder.cs` -> `Assets/Scripts/Editor/Frontend/`
   - `PlayerData.cs`: after `PowerPackagesPurchased` add `[OptionalField] public int PremiumGems;` and `[OptionalField] public ShopState Shop;`.
   - IAP:
     - Only `IapService` connects to the store.
     - `GamePurchasesService` is lazily created only by the ModernCityHud "OPTIONAL STORE" row. Make its `Initialize()` return without connecting, and make `ShowShop()` load `Shop.unity`.
   - Add a SHOP button to MainMenu.
   - Run the menus "Hooligan/Front-end Build Login + wire Main Menu + build order" and "Build Shop Scene".
   - Short Play check of the whole flow.
2. **wp13 away T6:**
   - After the ambush the crew is gone ("crew standing 0/0"): no kick-off, no full time, no scorecard, no extraction.
   - This is a real gameplay defect in `AwayMatchdayDirector` / trip end. Investigate with logging of who the crew lose to and when the trip ends.
3. **P6 hand-IK peak:** 0.06 m against 0.05.
   - Either lower the reach release to a 0.95–1.0 arm ramp, or accept 0.065 with the producer.
4. **Perf:**
   - `NewCityPerf` (Editor/NewCity/NewCityPerf.cs) samples at the default view in the Police and WP9 runs and writes `Artifacts/NewCity/perf-*.txt`.
   - Its recorders captured only 5 frames. Read the samples before the recorders are disposed, or use a larger capacity and keep it running; this is a bug to fix.
   - Even so, the ranking is clear:
     - Editor UI dominates: IMGUI/OnGUI about 10 ms, and an open **Animator window costs about 4 ms**.
     - Game rendering is 2–4 ms.
     - No game script is in the top list.
     - **GC about 46–62 KB per frame** (900–1260 allocations): the real target.
   - Main thread 20–28 ms in the editor; one spike over 33 ms on Home.
   - Next: allocation hunt (TMP.GenerateText 1.4–1.6 ms appears, from world labels rebuilding text each frame).
   - Then profile in a development build, not the editor.
5. O16 van boarding with `MX_Car_Enter` / `MX_Car_Exit` (WP6b/Anims).
6. H6 rider radio with Idle_Phone (IdleStyle 3) on the seated pose. S9 stays as it is.

**Key files:**
- Police: PoliceBody (pair API, PairHandIK with reach), PoliceActions (arrest chain), PoliceOperation (BookAtCustody O31 and S19), PoliceRenderBudget (NearShadows 6), PoliceScreenHud.
- Tests: NewCityPolicePlaytest, NewCityHooliganPlaytest(+Wp13, +Manage), NewCityOldCharacterScan, NewCityPerf.
- Bridge (NewCityEditorBridge) commands: checks, wp9-home/matchday/away/oldcity, wp10-a1..a4, wp13-matchday/away/rts/manage, old-char-scan, prefab-library, stop-play.
- wp6b-build (`.utmp/wp6-command.txt`) also recolours the home kit green.

**Rounds:**
- The scratchpad scripts are `round4.sh` and friends in `C:\Users\User\AppData\Local\Temp\claude\s\382717383771\scratchpad\`.
- Each suite is preceded by stop-play, and the compile wait is capped at 10 minutes.
- Offline compile: `"$D/NetCoreRuntime/dotnet.exe" "$D/DotNetSdkRoslyn/csc.dll" @compile/runtime.rsp|editor.rsp`, where `D="C:/Users/User/Desktop/D drive Data/Unity Game Engine/6000.0.80f1/Editor/Data"`. Add new .cs files to the rsp.

**Never stage:**
- `Tools/Blender/**` (including .pyc);
- `Assets/NewCity/Art/Characters/Police_Dog.fbx(.meta)`;
- `Artifacts/NewCity/wp9-save.json` and `Artifacts/NewCity/Police/wp10-save.json`;
- `Artifacts/NewCity/Art/{buildings,policestation,vehicles}`;
- `Docs/Recovery/New_City/{WP6_Characters,WP4_Building_Kit,Asset_Sources}.md`;
- `ProjectSettings/QualitySettings.asset`;
- `Assets/NewCity/Art/Models/**`;
- `Assets/NewCity/Settings/Volume_Day.asset` and `Volume_MatchdayDusk.asset` (reorder only).

**Rules:**
- Commit locally only and never push.
- No captures unless a check needs one.
- Targeted rounds.
- Send "round done" to the producer after each commit.


## 19 Dec 2026 late: no-test code batch (commits 0cdc731b, 2607ca3c, 25d67bb5, all local)
- **Developer order:** no tests, no captures, no Play runs; gameplay code only, compile-check, commit after each piece.
- **Last real evidence (partial round, 19:22–20:12, before the stop order):**
  - Police A1 32/1 and A3 38/2, both editor Play mode. A3 has P19 at 253 dc; A1 and A3 have hand IK max 0.22 m.
  - P2, P21, P22, P23 and the P6 pair offset all pass.
  - wp13 matchday: 4 raids launched (wave 3 is split).
  - WP9 Home P22 still failed. That run predates the minimap ground-point fix.
- **Untested since then:**
  - Hand IK reads the target in the suspect's root space and releases past arm reach.
  - NearShadows lowered to 6 (for A3 ≤ 250).
  - T5 expects Waves + 1.
  - The prefab library has no old people; EnemyController POLICE uses WP6b_Police_Foot.
  - The green home kit landed in 0cdc731b, with the textures recoloured by wp6b-build.
- **Open:**
  - Rerun Police A3 for P19 and P6 hand.
  - Rerun WP9 Home P22, and wp13 away, rts and manage.
  - Run NewCityOldCharacterScan.
  - The old Fan_/Police_Patrol/Riot/Mounted/Steward prefab files still exist on disk; nothing in the new city references them.
  - The chars-hooligan.patch from city-assets is pending.


## 19 Dec 2026 round (combined: Police + horse + screen UI + arrest chain + WP13)
- **State:**
  - Police runs on the WP6b characters: Police_Foot, Riot, Handler and the Mounted rider, plus the Remy, Brian, Josh and Megan kits, with Brian as the steward.
  - The horse is at 50% and animated by speed.
  - The old screen UI (top, objectives, EVENT FEED, crew, minimap) is back in Police mode.
  - The paired BL_Arrest chain (Grab to Van) runs with the snap and the hand IK.
  - Results:
    - checks 85/0;
    - Police A1 28/5, A2 31/7, A3 33/7, A4 36/6;
    - WP13 matchday 8/2.
  - Details are in the top entry of Docs/Recovery/Implementation_Status.md.
- **Open (Police):**
  - False failures in P2 (mounted look), P21 (@Arrest params on AC_Fan, old Arrest_Kneel) and P23 scale (it reads 1.06).
  - P6 pair mismatches on A1 and A3.
  - Hand IK peaks: blend the weight.
  - The A2 feed check.
  - P19 draw calls 287–367, budget 250.
- **Open (Hooligan / WP13):**
  - Hooligan P22: 1 feed line, minimap camera outside the area.
  - T5 raid waves never run.
  - The wp13 away and rts reports are not written.
  - wp9-save.json IO 1224 lock.
  - T0: the home kit goes GREEN (material only), done with T1. The rival stays blue.
- **Next:**
  - Targeted rounds only:
    - a Police change runs Police on 1–2 areas;
    - a Hooligan change runs wp13 plus WP9 Home.
  - Full round (A1–A4 rebuild) only every 3rd batch or before a milestone. No rebuild unless scenes or dressing change.
  - Commit locally, then send the peer "round done" at once.
  - No screenshots (developer, 19 Dec): take none and send none, except where a check itself needs an image. Spend usage on gameplay fixes.
- **Key files:**
  - Police: Assets/Scripts/NewCity/Police/PoliceScreenHud.cs, PoliceHud.cs, PoliceBody.cs (pair API, PairHandIK), PoliceActions.cs (arrest chain), PoliceScenarios.cs (HorseScale).
  - Editor: Assets/Scripts/Editor/NewCity/NewCityCharacterSetup.cs (Paired states, foot IK), NewCityPolicePlaytest.cs (P6/P21/P22/P23), NewCityHooliganPlaytest*.cs (P22, wp13-*), NewCityEditorBridge.cs.
  - The round script is in the scratchpad (round.sh). Rebuild it if the scratchpad was cleared: the bridge commands are wp6b-build, prefab-library, build:A1..A4, checks, wp9, wp10 a1..a4, wp13-matchday|away|rts.
- **Never stage:**
  - Tools/Blender;
  - Police_Dog.fbx;
  - the wp9 and wp10 save json files;
  - Artifacts/NewCity/Art/{buildings,policestation,vehicles};
  - WP6_Characters.md, WP4_Building_Kit.md and Asset_Sources.md;
  - QualitySettings.asset;
  - Assets/NewCity/Art/Models;
  - the Volume_* reorder.
