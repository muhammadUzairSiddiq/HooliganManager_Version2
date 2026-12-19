# Manager handoff: producer session restart point (20 Dec, about 00:30 PKT)

Read memory MEMORY.md first. It holds the rules: producer decides without waiting, usage efficiency, fresh sessions are OK, push only at the usage limit, no screenshots unless asked, never stage the junk list, editor checks are never device validation.

## Sessions (linked)
- **unity-lane** `local_d5a5f372-3cd5-46a7-bb2d-295c3183f941`: the ONLY Unity editor owner. A front-end round 2 is running: Login/MainMenu/Shop scenes are rebuilt, then the flow check, then wp13 away with crew-loss logging. Next comes WP14 steps 1-3.
- **city-framework** `local_82baf0a5-...`: retired (handed over at 2aaa3eb7). Don't use it.
- **hooligan-spec** `local_da61cb64-...` and **hooligan-tests** `local_eedf9f19-...` (Sonnet): code writers. They work in their scratchpads while a Unity round runs and write into Assets otherwise. They are idle now.
- **city-assets** `local_56ef2327-...`: built the WP6b characters and the clip map. Idle.
- **city-props** and **city-buildings**: art lanes, closed.

## State
- **M3:** code about 95%.
  - The developer had been playing the OLD city; the new-city entry marker was missing. It is fixed by the marker and the front-end flow.
  - Old characters were removed from the new city, and the scan passes, including baked crowds.
  - Round 4 passes: Home 64/0, Matchday 43/0, manage 13/0.
  - Still failing:
    - Police: one fail per area, a 6 cm cuff-hand gap against a 5 cm limit.
    - wp13 away 6/4: the squad is wiped after the ambush, so `BattleActive` goes false.
    - `checks` needs a rerun.
  - Performance: in the editor the editor UI dominates. The real fix is about 50 KB of GC per frame, which needs a dev build to measure.
- **WP14** (`Docs/Recovery/New_City/WP14_Frontend_Monetization_UI.md`): about 20%.
  - Done: the login/menu/mode code and the shop/economy/IAP code. Their scenes are being built now.
  - Not started: the GDPR and Splash scenes, the single Monetization SO with placeholder IDs, AppLovin MAX, the UI art and motion redesign, the settings popup with auto quality, the music swap, the responsive safe area.
- **GitHub:**
  - A cleaned copy is at `D:/HM_push_tmp`: the 4 combined meshes over 100 MB are stripped from the 83 unpushed commits and gitignored.
  - It is being pushed in 6 chunks (background task bwvtv7t6p) because the whole push is about 2.7 GB.
  - AFTER the push, reconcile the main repo. Its history differs from the pushed one: tip `c0243b74` in the main repo corresponds to the pushed `7b085328`, minus the .gitignore commit. Rebase the main-repo commits made after `c0243b74` onto `origin/m3-new-city`, add the .gitignore line, and `git rm --cached` the combined meshes. Do this only while unity-lane is idle with a clean tree.
- **Cron:** a one-shot at 20 Dec 02:02 starts WP14 work in all lanes when the 5-hour limit resets. It is session-only in the OLD manager session, so the new manager must recreate it if the old one is gone.

## Next for the manager
1. Watch the unity-lane notes and copy in scratchpad code between rounds.
2. At the 02:02 reset, dispatch WP14: unity-lane takes steps 1-3, hooligan-spec takes the UI motion library, responsive helpers and settings popup, and hooligan-tests takes the Monetization SO, AdsService (APPLOVIN_MAX), GDPR and Splash.
3. Finish the GitHub push and the reconcile.
4. Report to the developer briefly in Roman Urdu, with percentages when asked.

## Swap log, 20 Dec 00:20 PKT
- A fresh manager session took over from the old one, whose context was full.
- WP14 was dispatched at 00:20:
  - hooligan-spec: the UI motion, responsive and settings code, in its scratchpad;
  - hooligan-tests: MonetizationConfig, AdsService, GDPR and Splash, in its scratchpad;
  - unity-lane: steps 1-3, with AppLovin import and the SO asset on its side.
- Crons in the new manager session:
  - 01:23: push check and resume;
  - 02:02: resume any lane stopped by the limit.
- Push at 00:19: the remote was at 8a9f01b8, 53 commits short of 7b085328. git-remote-https was still running.
- 00:40 PKT: origin m3-new-city verified at 7b085328 (push done). The main-repo reconcile is still pending: it runs when unity-lane reports idle with a clean tree.
- 01:05 PKT: ClaudeBrain (Docs/ClaudeBrain: memory, notes, state, sync and restore scripts) was pushed from D:/HM_push_tmp as 70d16dfe, so origin m3-new-city is now 70d16dfe.
  - Reconcile: rebase onto origin/m3-new-city (70d16dfe).
  - Before the rebase, delete the identical untracked Docs/ClaudeBrain in the main repo.
  - The local code commits after c0243b74 (for example the front-end commit 11379159) are NOT on GitHub until the reconcile is done.
- 02:00 PKT: reconcile done. The main repo m3-new-city equals origin at a3bd31ac (all the code is on GitHub). Backup branch: backup/m3-pre-reconcile-20dec (old history, 0fffaaae).
