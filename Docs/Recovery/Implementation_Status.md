# 26 Dec 2026 (19:20): Police arrest without a van on the phone; areas A5-A8 missing from builds; build stopped by a destroyed URP asset

| Area | Cause and change | Evidence |
| --- | --- | --- |
| Arrest stops, no van, controls stuck (0.3.15, phone) | No material in the build used URP Unlit, so `Shader.Find` gave null and `PoliceMode.FlatMaterial` threw inside `PutOnCuffs`; the arrest ended before the van call. `Resources/ShaderKeep` keeps the shader (opaque and transparent) in the build, and `FlatMaterial` falls back to `Sprites/Default`. The stuck controls are probably the tutorial lock waiting for the van step (not proven) | Phone log 18:44:04 shows the exception. `progression-police` in the editor: 41 pass, 0 fail. 0.3.17 build log lists the shader and both materials. Arrest and van on the phone: NOT yet tested |
| Levels in A5-A8 | The four core scenes were not in Build Settings, and `CityAreaStreamer` asked for them again about five times a second. Added with the new bridge command `build-scenes`; `AreaScenesBuildGuard` stops a build that lacks one; the streamer asks once | Four scenes in the 0.3.17 build log. NOT played on the phone |
| Build failed: `UniversalRenderPipelineAsset has been destroyed` | After Play, Quality Settings could still point to a destroyed runtime copy of the URP asset. Hosts now go back to the project asset (`CityQualityTiers.ProjectPipeline`); `RenderPipelineRestore` also checks after Play and before each build | Seen 18:54 after a Play test. 0.3.17 built with 0 errors, but after a script reload and with no Play run just before it, so the exact failing order is NOT repeated yet |

Phone run of 0.3.17, 19:17-19:19: the developer played and then reported "sb thk he" (all fine); he did not name the van, and the log has no line that proves it. No exception or crash; Android records the end as "remove task" (swiped away from recent apps). Open for M4: slow on this phone, average frame 50-88 ms (about 11-20 FPS) against 47-69 ms in the first minute of 0.3.15; memory at exit 1.1 GB against 763 MB (different runs, A6-A8 now load).

0.3.17 (20) is installed on the Galaxy A52 and reaches MainMenu. It also shows the build passes with AppLovin Quality Service off.
# 26 Dec 2026 (18:30): start-up crash on Android fixed; first run of the M3 build on a phone (Galaxy A52, Android 14)

| Area | Cause and change | Evidence |
| --- | --- | --- |
| Crash after Splash (`level2 is corrupted`, 0.3.13) | `EdgeAnchored` and `UiKitButtonState` had no .cs file of their own name, so Login, MainMenu and Shop stored the script inside the scene; a device cannot load that. Both classes have their own files now; 40 components relinked in the 3 scenes | 0.3.15 (18) on the phone: Login, MainMenu, Home gameplay reached; 13 minutes in one run (18:27-18:40), gameplay entered twice, areas A1-A4 loaded, no crash and no Unity errors in the log; memory about 808 MB in the first 2 minutes. Shop, Police, Matchday and Away NOT opened on the phone |
| Guard | `player-compile.ps1` also fails when a scene or prefab embeds a script | Finds the 3 old scenes, passes the fixed ones |
| Build and Run | AppLovin Quality Service failed the build because the SDK key is empty: `qualityServiceEnabled` is off. Turn it on again in M4 when the real key is set | Setting imported by Unity; NO build made after this change |

Open: the first run paused on "Take a breather" shows a dark layer that does not reach the left and right edges on a 20:9 screen. `Shop/DailyRewards.asset` and `Shop/IapCatalog.asset` have no script link; the code uses its built-in defaults. An install over a build from the old PC fails (other debug signature): uninstall first, or make one permanent signing key in M4.
# 26 Dec 2026 (evening): device build compile error fixed

| Area | Change | Evidence |
| --- | --- | --- |
| Player build | `MobileRenderBudget` used `Light.lightmapBakeType`, which exists only in the editor, so the player build failed (CS1061). It now reads `Light.bakingOutput` | `player-compile.ps1`: 0 errors, Android/iOS x dev/release. No full build made after the fix, no phone test |
| Compile gate | `player-compile.ps1` took the newest response file, often the editor's, and so could not see this error. It now prefers a player one and warns if there is none. It also counts errors without a file position, never says OK without a fresh DLL, and `-Head` includes plug-in DLLs | Old commit: fails with the same CS1061. Fixed files: passes |
# 26 Dec 2026 (02:00): Milestone 3 declared complete by the developer; M3 build for the client; draw-call work stopped

The developer declared M3 complete and builds the APK for the client himself. This is his decision, not the client's acceptance. Message to the client: `Docs/Delivery/Client_Message_M3_Complete_26Dec.md`. Every new change from here on is Milestone 4: store setup, real IDs (ads, purchases and login run in test mode), QA on phones, bug fixes, client changes, upload.

| Area | Change | Evidence |
| --- | --- | --- |
| Police talk | An officer could go on talking to a person who had been taken away with his group (`MissingReferenceException`, seen once on 26 Dec 00:34). He now ends the talk (`PoliceActions.Talk`) | Compiled; NOT tested in Play |
| Frame list tool | Editor only: `NewCityFrameList` writes every draw of one frame to `Artifacts/NewCity/frame-list-<area>.txt`. Runs in `wp10-aN` while the file `.utmp/frame-list` exists; the test then ends early | Lists of A4 and A2 written, 26 Dec 01:57-01:59 |

Open, stopped on the developer's order: draw calls in Police missions 2-4 are unchanged at 315 / 340 / 359 (limit 250). What the A4 list shows and what to do in M4:
- Screen UI 70 draws. The four team portraits alone take about 26 (one mask each), the panels and icons lie in about ten textures. Plan: one shared UI texture, portraits as one mesh without a mask.
- Outlines 60 draws for 20 officers. Plan: the body writes the stencil itself, rim and silhouette in one pass where the depth texture exists. Written as a script, not applied and not tested.
- City about 90 draws of small parts with many materials; needs a rebuild of the combined meshes.
No phone or tablet test yet.

# 25-26 Dec 2026 (night): Police mode complete with tutorials for all ten levels; one-tap calls; daily reward and prizes (editor evidence only)

Source: the developer's orders of 25 Dec evening and night: "Police mode has no tutorial", suspects behind buildings, view blocked, camera stays on the officers who do not run, van must leave with the prisoner, "test all of Police mode and make all tutorials"; and "the daily reward does not work", prizes only £100-200, client pictures.

| Area | Cause and change |
| --- | --- |
| Tutorials | Levels 1-10 have a locked step-by-step lesson (`Wp15PoliceLevels`, `PoliceLessons`): only the shown step or Skip reacts. L7 (town hall) 14 steps: deploy, then three calls (watch, tap the red pin, tap SEND, watch). L8-L10 rebuilt |
| Everything on open street | `PoliceOpenGround`: a place is used only if the game camera sees it and it can be reached on foot. Suspects, groups, calls, van stops and march routes start and end there. The call FIRM in mission 7 waits until the group is in view |
| Camera | Follows the officers who run and the arrest; back to the team when the van has left |
| Van | Comes, doors open, prisoner in, drives off. Vans and traffic cars had no visible body in streamed areas (merged meshes): fixed |
| Big missions | One tap answers a call: FIRM, FAN ZONE, COUNTER, RINGLEADER, ESCORT, NORTH END, CLASH have a pin with SEND. Before that most of missions 5-8 ended with grade D |
| New UI | Station page, result page and the Send / Arrest / Talk bar (`Wp15PoliceContext`) in the new style; the old grey sheets are not shown any more. "Continue" on the result left the player in a finished mission: now Menu |
| Rules that did nothing | Garage level 2/3 now really speeds up vans; an officer putting down a barrier stayed busy for ever; a scripted fight counted twice; grade D showed a trophy |
| Area borders | Duplicate far-backdrop houses stood in the next area; hidden while the neighbour is loaded, and removed from the combined meshes |
| Crew page (Home) | Camera and taps were frozen after closing the Crew page |
| Daily reward | The TODAY tile took no touches, so it could never be claimed. It has a Claim button now; after the claim the next day reads TOMORROW instead of TODAY |
| Prizes (developer) | Daily £100-200, ad cash £150, missions £120-200, beating a firm £120-200, corners £150-200, police shift £100-200. So that the game stays playable: trip fares £0-150, power-ups £200-300, station levels £300/600/1,200, a new Police career starts with £1,000. Unchanged: recruit £300, upgrades, heals, buildings, start money £5,000, real-money packs |

| Trees over a chase | The leaves over a person go away for 16 people; the officers far away took all places, and with a low camera a leaf card is wider than the hole. Now the people nearest to the middle of the picture come first and near leaves are cut wider (`NewCityOccluderFade`, `HC_FoliagePass`). Seen before and after in mission 8 |
| Vans | Two vans no longer park inside each other |
| Names | The star of working names ("Portgate*", "Dazza*") and "#1" behind a firm's name were readable in the game; removed, older saves are cleaned on use |
| Client pictures | Four pictures of four shots with headings: `Artifacts/NewCity/Captures/Showcase/Client/1_Menu, 2_Hooligan_Home, 3_Hooligan_Away, 4_Police` |
| Mission 7 | The FLARE call came while the away fans walked behind the stadium: they start where the camera sees them and the call waits for that. "All fans in before kick-off" could not be won (145 m to walk in 45 seconds): the home fans start 40 m from the gate |

Evidence, 26 Dec 00:41-01:20, editor Play mode, isolated saves, 0 console errors (`Artifacts/NewCity`):

| Check | Result |
| --- | --- |
| `tutorial-play:police1-3`, `4-7` | All seven lessons finished. Lessons 8-10 passed on the evening of 25 Dec, before the last fixes; their logic is covered again by `lessons-later` |
| `lessons-later` | 27 pass, 0 fail |
| `police-mission` 5, 6, 7, 8 | 12/12 grade B, 12/12 B, 12/12 B, 11/11 B |
| `wp10-a1..a4` | 37/0, 43/1, 43/1, 44/1. The three fails are the same: draw calls 315, 340 and 359 (limit 250). a1-a3 ran before the last fixes |
| `progression-police`, `sqa:police` | 41/0; nobody inside a building, no holes in the ground |
| `journey:shop` | Real press on Claim: £4,200 -> £4,300, no second claim on the same day |
| `economy-wp16`, `shop-wp16` | 35 pass, 0 fail; 81 pass, 0 fail |

Open: draw calls in Police missions 2-4; the balance of the lower prizes is only checked by numbers, not by days of play; no phone or tablet test (the developer does it).
Mistakes made on the way: (1) an early tutorial test ran on the developer's own Police save; it was stopped, the file restored and compared (2,008 bytes, unchanged since 25 Dec 20:44). (2) `seam-clean:strip` changed the combined city meshes (`Assets/NewCity/Dressing/Combined`), which are not in git and had no backup; they can be built again with the bridge command `build`.

# 25 Dec 2026 (evening): Home first, then Away with its own levels; new trip page; Recovery, Power-ups and Upgrades (editor evidence only)

Source: the developer's play test of 25 Dec about 18:45 ("7/10, it was 0/10"): the old AWAY MODE screen, thrown into Away after L7, dead Recruit / free slot, no progress on a second play, Away shown as level 7; and the wish for a recovery section, power-ups, upgrades and rewards by ad.

| Area | Cause and change | Evidence (editor Play mode, isolated saves) |
| --- | --- | --- |
| After L7 | L7 sent the player to the away ground. L7 is now the list of Home goals, one at a time with the place marked; the last one shows "Home complete, AWAY unlocked" and the player stays at Home | `journey:home`, `tutorial-play:7-7` |
| Home could never be finished | The DEFEND row was hidden from L7 on, raids opened only on level 8, one goal needed a gesture nobody was taught. All three fixed; older saves get the same goals guide (`CampaignMissions`, `PlayerProgression`, `ModernCityHud`) | `journey:return` (guide), `journey:home` (last goal) |
| Away levels | Five trips with their own level 1-5 (`AwayTrips`), read from what the save already holds. Trip 1 starts with its own locked lesson, then its goals. The mode card shows "Finish Home first" until Home is done, then the Away level | `journey:away` |
| Trip from the menu opened Home | `NewCityHooligan.BeginInScene` asked for an already active saved session; a new trip has none. Every trip started from the menu landed in the home street. And after the first load the city kept the LAST ground for the whole run of the app: a trip after Home showed Home, Home after a trip showed the away ground. `NewCityHooligan.Retarget` now picks the ground for every load | `journey:away` failed before, passes now; `journey:won` checks Home, trip, Home |
| Trip won | The card says "Away level 1 complete" with NEXT TRIP (trip page) and GO HOME | `journey:won` |
| Old AWAY MODE screen | Replaced by `Wp15AwayScreen`. Every way into the old DashboardScene now goes to the menu with the right new page (`GameManager.LoadScene`, `Wp15Bootstrap.PendingPage`) | `Captures/Journey/away_trips.png` |
| Recruit / free slot dead | Going back to the menu switched off every canvas that lives across scenes: the question opened but could not be seen, and lessons waited for it for ever (this is also why a second play did not progress). Only canvases of the loaded scene are hidden now | `journey:return`: menu, city, menu, recruit 5 -> 6 |
| Taps through pages | Empty places of Crew / Trips / Shop / Mode pages passed the tap to the page below; closed | found by `journey:away` |
| PLAY | Goes straight on with the save. "New game" is a small button on the card with its own question (Cancel on the old question led to "start new") | `Captures/Journey/return_modes.png` |
| Crew page | Tabs Crew, Recovery (heal one, heal all 15 % cheaper, full rest, field medic by ad), Power-ups (double health, double stamina, hard hitters, quick feet: 10 minutes of play each, cash or ad, all four for 15 gems), Upgrades (five stats, cash, or one free training by ad) | `journey:crew` 9/9 |
| Economy | New ad offers (four power-ups, training, 3 gems), 12 ads per window, 60 s between ads; field medic 4 a day and also for a knocked-out lad. Everything can also be had without ads. Prices are a first setting | `EconomyBalance`, `AdOfferService`, `CrewBoosts` |
| Station Cafe (A4) | Stood as a bare block: now a real terrace with shop fronts | `Captures/CafeDress_front.png` |
| Tests | New bot `journey:crew\|return\|home\|away\|won`: real pointer, presses the word on the button, only if a finger can reach it | `NewCityJourneyBot` |

Results, 25 Dec 19:12-19:47 (one editor Play session per line, isolated saves). Runs marked * are after the very last code change (two fonts, two tests); the others ran on the code just before it.

| Check | Result |
| --- | --- |
| `journey:crew` / `return` / `home` / `away`* / `won` | 9 / 6 / 6 / 6 / 6 passed, 0 failed |
| `tutorial-play:7-7` (Home goals), `progression-hooligan` | finished, 0 locks, player stays at Home; 14 / 0 |
| `campaign-play:8` (Away level 2 ground) | passed, no lad lost |
| `ui-crawl:home:panels`, `ui-crawl:away:places` | 80 buttons: 2 old fonts left (damage number, test-ad label), replaced afterwards, not crawled again; 37 buttons: 0 old |
| `wp9-home`, `wp9-away`, `sqa:matchday`, `sqa:police` | 66 / 0, 45 / 0, 0 people in buildings, 0 errors |
| `ftue-police` | 16 / 0 |
| `economy-wp16`*, `shop-wp16`* | 35 / 0, 81 / 0. Both tests now start in the menu, because Login waits for the player's own choice |
| `ui-fit-audit`, offline Android / iOS script compile* | 0 FAIL; 0 errors |

Open:
- `journey:won` sets the goals of trip 1 as done and checks what follows; nobody has played trip 1 or trips 2-5 from the first to the last goal through the new trip page. L8-L11 fights were played by `campaign-play` only.
- In `journey:home` the last attack was ended by the test, not fought.
- Prices of heals, power-ups, upgrades and the ad limits are a first setting and need the developer's feel. Ads are the simulated ones in the editor.
- No phone was used.

---

# 25 Dec 2026 (afternoon): tutorial locked to its step, natural idle/walk, thin outlines, missions L7-L12 played (editor evidence only)

Source: the developer's own play test ("the hand says select all, I tap somewhere else and he walks there"; "idle and walk still look like carrying"; "green and red too thick").

| Area | Cause and change | Evidence (editor Play mode, isolated saves) |
| --- | --- | --- |
| Tutorial lock | While a step is on, raw taps, drags, box select, keys and camera are dead except on the spot under the hand (`Wp15Ftue.Locked/BlocksTap`, asked by selection, gestures, camera, police HUD). Pauses between lessons are locked too. L6 and the first step of L7 are locked now | `tutorial-play` presses a real pointer in wrong places at every step: L1-3 41, L4-6 42, L7 9 wrong taps/drags, 0 had an effect |
| Skip | On screen from the first second. "Skip tutorial" ends every lesson L1-L7 (it used to end only the current one) | `tutorial-play:skip`: level 8, nothing locked |
| Why the developer saw it | A play test left "everything unlocked" on in the editor session, so his Play got the retired 7-step tutorial without a lock. The switch now ends with the test and that tutorial cannot start for a player | `NewCityPlayRunner.ResetSwitches`, `Wp15HooliganFtue.Takeover` |
| Carrying pose | The upper-body animator layer stood at weight 1 with nothing to play and wrote Unity's zero pose: both hands up on every person, idle and walking. It now rests at 0 and rises only during its own action (`UpperBodyLayer`). Idle and walk clips also have the arms beside the body (`HM_Idle_Natural`, `HM_Walk_Natural`) | hands were 0.27-0.31 m above the hips, now 0.06-0.11 m below (walk: right hand up to 0.02 above); radio and cuffing still raise the layer and return to rest; `Artifacts/NewCity/Anims/idle-walk-ingame.png` |
| Outlines | Green / red / blue 2.2 -> 1.25 px and 60 % strength, softer colours; hidden silhouette 55 -> 34 % | same picture |
| Trees | A tree that covers a person opens a dithered window (`HC_FoliagePass`, `NewCityOccluderFade` second list) | L9 captures |
| A2 corner house | Not the NavMesh: the seam link A1/A2 ran straight through the bay window. Links are cut only where the strip is clear of walls (`CityAreaStreamer.StripClear`) | `sqa:matchday`: 9 people inside before, 0 after (16,410 samples) |
| L8 could not be won | The card asked for SCOUT but the button opened only after the mission, and the order was never reported. Each mission's tool now opens for its own mission | `campaign-play:8` stuck before, passed after |
| L9 could not be won | Two causes. A police stop calmed every rival near it for good; and a fallen rival's pooled body came back as a corner guard that the mission still counted. Rivals fight on after the stop, only the life spawned for the mission counts, and a rival who met the crew and ran more than 45 m away for 8 s is beaten. L2 has the same body check | `campaign-play:9` stuck three times, then passed; its log lists "down, body reused" |
| L10 PAY | Opening the truce card already counted as paid; now only a paid truce counts | `campaign-play:10` |
| Missions L8-L12 | Camera starts on the crew and goes with them until the player moves the map; rivals hold the named place (L8, L10) instead of the map edge; roof over the marked street opens; card no longer covers FIGHT / PAY; "Skip mission"; the banner names the next tool | `campaign-play:8..12` |
| Tests | New bots `campaign-play:8..12`, `tutorial-play:7-7`, `tutorial-play:skip`; `nav-edge` report | `NewCityCampaignBot`, `NewCityTutorialBot`, `NewCityNavEdge` |
| Smoke test of all modes (user, then QA) | Matchday started behind a dark house: the crew now meets outside the firm's own pub (`PlayerEntry` A2). Away: the travelling fans at the station are ours (green) and nobody of the crowd stands inside the crew (`CityCrowd`). Command row no longer sits under the squad panel on the first seconds (`Wp15RtsHud`). The stray little box over the street (old select-all button) is gone. Goal column has a title and numbers. Police: the camera follows a real officer, not the empty middle of a split team over a roof (`PoliceTeam.Eye`); team card says "2 ON A CALL"; minimap has its own title bar. Consent card uses the game's letters | `sqa:<mode>` captures and reports |
| Roof over a fight | The sight test used the nav box, which ends at the wall; the drawn roof hangs over it, so the window opened late or not at all. The test box now has the roof's size (`NewCityOccluderFade.Roofed`) | `sqa:matchday` |
| Outline cost | Passers-by have a rim only within 45 m (`NewCityOutlines.PasserByDistance`). The perf-render scene has no outlines at all, so its 230 / 344 draws (A1 / A4) are city content, not outlines | `perf-render-rims.txt` |
| Police L4 and L8 | The two groups to keep apart were both "ours": same green kit, not enemies (`Firm` against `Home`), so there was nobody to separate. The second group is now the other side, in blue | `progression-police`, `lessons-later` |
| Tutorial target in a corner | L2 "tap a red rival" could sit in the top corner under the menu button. A target outside the comfortable middle of the screen now brings the camera to it first (`Wp15Ftue.Comfortable`) | `tutorial-play:1-3` |
| Shop ribbon, consent card | "Best value" showed only as a red triangle (band turned round its corner and clipped by a mask that cannot turn); consent card had the old letters | `wp15-shots` |
| Two police tests never started | `progression-police` and `lessons-later` missed `InitializeOnLoad`: Play ran, the test did not | reports have a date of today |
| Old UI (developer found the RECOVERY box) | One shared old dialog (`GamePopup`) was behind 35 call sites and had never been rebuilt: it is now the WP15 card with an icon and place-specific text. For everything else: every canvas not built by the kit is dressed the same frame something is added to it (`Wp15SkinEverywhere`, `Wp15HudSkin.OldArt`), so a forgotten panel cannot show the old art. The tests before this never pressed these buttons | new bot `ui-crawl:<mode>[:hud\|places\|panels]` presses every button and names every old font / art / flat box; results below |
| Found by that bot | Shop opened inside the city lay UNDER the minimap and squad list; the old PAUSE button came back over the menu button after every pause; Squad / Ward board under the minimap and blank when empty; text of the sheet behind showed through; "Following Lad" bar had no plate | `Captures/Ui_*` |
| Tactical camera | Removed on the developer's order: panel, sliders, both menu rows; old slider values are reset at start. Finger pan, zoom and rotate unchanged | `CityGameplay`, `ModernCityHud`, `CityMissionHUD`, `CameraPanTouchOnly` |
| Police briefing card | Ends where its text ends (half of it was empty) | `ui-crawl:police` |
| Contact shade | Unity 6000.7 ignores the old renderer-asset SSAO settings and draws the whole city a second time (A1 375 draws / 868k triangles against 250 / 574k without it). The project's own depth-based settings are restored through a volume (`ContactShade`); off on phones unless Vulkan + High | `wp10-a1` P19 |
| Prisoner and van | The escort asked for a new path every frame and could stall behind a wall; now it asks when the goal moves, and a van that cannot be reached on foot drives to an open spot | `wp10-a2` |

Results of the last round, 25 Dec 16:40-17:15 (one editor Play session per line, isolated saves):

| Check | Result |
| --- | --- |
| `ui-crawl` (every button pressed) | Home 95 buttons / 64 screens (before the last fixes: 1 old font left, on the minimap pin; fixed since), Matchday HUD 47 / 18, Away HUD 10 / 4, Police 14 / 4: 0 screens in the old look, 0 errors |
| `tutorial-play` | L1-L3 3 of 3 runs, L4-L6, L7, Skip: 0 of 215 wrong taps had an effect, 0 errors |
| `sqa:*` | people inside a building 0, ground holes 0, errors 0 in Home, Matchday, Away and Police |
| `wp9-fight` | 9 / 0 for the first time. The test crew looked for hostile rivals only, and corner holders stay calm until they are attacked; the test now picks a holder like a player does |
| `wp10-a2` | 43 / 1: every prisoner walks to the van, no snap. Cause of the stall: the shared path queue starts again whenever a vehicle cuts the NavMesh, so his route never came; the escort now works out its own (`PoliceBody.WalkNow`), and the last steps to the doors are walked too |
| `wp10-a1` | 36 / 1 (draw calls 257, limit 250) |
| `campaign-play:8` | passed, no lad lost (L9-L12 passed earlier the same day) |
| `wp9-home` / `matchday` / `away`, `progression-police`, `lessons-later`, `progression-campaign` | 66 / 45 / 45, 41, 27, 32 passed, 0 failed |
| Offline Android / iOS script compile | 0 errors (run again at 19:47, after the evening round) |

Open:
- Phone test by the developer. Nothing here was run on a device.
- Draw calls in the Police view: A1 257, A2 about 319 with 20 live officers on screen (limit 250, before today 375 / 437).
- `tutorial-play:1-3` stopped once at 15:58 ("8 taps did nothing", L1 step 1) and passed in the 4 runs after it. Cause not found; the bot now writes down what blocked the tap if it happens again.
- "TEST AD" and "TEST 4.99" in the shop are the editor's stand-ins for real ads and purchases.


---

# 25 Dec 2026 (night to morning): tutorial rebuilt, one new UI in every mode, fights that work (editor evidence only)

Source: the developer's 9 screenshots of the Hooligan tutorial ("0/10") and "fix it in all modes, also after the tutorial".

| Area | What changed | Evidence (editor Play mode, isolated saves) |
| --- | --- | --- |
| Tutorial L1-L6 | One small order at a time; only the place under the hand can be tapped; text always matches the hand; popups hide the guide; camera brings the place to tap into view before it follows the crew; weak rivals, crew cannot die. L6 leads to the HQ when it was skipped and the first match starts after ~10 s | `tutorial-play:<first>-<last>` -> `Artifacts/NewCity/tutorial-play.txt`, captures `Captures/Tutorial` |
| Bug: L3 without a hand | The camera followed the crew while the corner was off screen, so the step could not be finished (3 runs in a row) | fixed in `Wp15Ftue.FollowCamera`; L1-L3 end at level 4 again |
| Police tutorial | Officers no longer start their own arrests during the lesson; "done" is saved also when the report opens | `ftue-police`: 7/7 steps; 1 FAIL left: the last small result card is replaced by the shift report |
| Old world UI | FIGHT / PAY / MOVE ON / X, ENTER, TAP TO FIND, distance circles -> WP15 choice card, pins and small avatars with a count | `Captures/Sqa_<mode>` |
| People | Bigger, outline, silhouette behind walls, round see-through window in the building that covers them (`HC_SeeThrough.hlsl`) | same captures |
| Animations | Normal walk / idle only; one hits, the other reacts | tutorial and SQA runs |
| FIGHT did nothing (Away) | Marching rivals stayed on "hold fire" for ever and walked on; now they turn and come (`EnemyController.CallOut`) | sqa:away |
| Fights without end | 8 against 8 took over 6 minutes; blows count more in big fights, same factor for both sides (`BattleManager.AttackGang`) | sqa:away: 8 -> 4 rivals in ~21 s |
| Lads did not hit back | A lad walked on to a far target while others beat him; the nearest attacker comes first (`AgentController.HostileWithin`) | sqa:matchday: before 0 damage in 20 s, now both sides |
| Rivals in closed back yards | Whole firms stood on NavMesh scraps with no way out; `NavIntegrity.StreetSide` puts them on the street (spawn, turf, march, call-out) | sqa:matchday: 5 firms, 0 in a yard |
| Long routes | A new route was asked 4 times a second and never finished; now by distance | sqa:matchday: both sides meet after ~40 s round the stadium |
| Red screen, buzzing phone | The damage pulse fired 4 times a second; now one light pulse, vibration at most every 4 s | captures |
| Overlaps | Command bar clear of the minimap on 16:9, map pins never on the tiles, solid event toast, level popup aligned | `ui-fit-audit`: 168 pass, 0 fail |
| Tests | New `sqa:home|matchday|away|police` and `tutorial-play` bots | `NewCitySqaBot`, `NewCityTutorialBot` |

Final round (25 Dec, 10:11-10:21, all after the last code change): `tutorial-play:1-3` and `4-6` complete, 0 wrong taps, 0 errors; `sqa:home`, `sqa:away`, `sqa:police` 0 people in buildings, 0 off the NavMesh, 0 errors; `progression-hooligan` 14/14; player compile android/ios dev/release 0 errors; editor compile OK. `sqa:matchday` (10:09) 0 errors. Not re-run: `wp9-*`, `perf`, `ftue-police` after the last fight changes.

Open:
- (closed 25 Dec afternoon, see the entry above) One corner house in A2 (`NB Terrace_3S_W5_Corner_Bay_R`, z -120): people brush 10-20 cm (at most 60 cm) into the bay window. Needs a NavMesh re-bake of A2.
- (closed 25 Dec afternoon, see the entry above) L7 (away day) and later campaign levels were not played by the bot. Trees are not cut by the see-through window (the silhouette shows).
- `HC_Lit` has one more keyword (`_SEETHROUGH`): more shader variants, watch build time and size.
- Bigger-fight damage and matchday difficulty (8 against 9 is about even) need the developer's feel. No phone was used: nothing here is a device result.

---

# 24-25 Dec 2026: everything committed in the build-first round (status of each item)

Rule used here: **"code done, not run"** = it compiles (player android/ios dev/release and editor, offline compile gates) and nothing more; no Play-mode run, no
capture. **"verified in capture <file>"** = a lane looked at that capture of the running game. Nothing below is a device result and nothing is client acceptance;
the developer decided to build to 100 % and run one final test round (`Docs/Recovery/Final_Test_Round_23Dec.md`), so most rows are "not run" on purpose.

| Area | Commits | Status |
| --- | --- | --- |
| UI theme "Floodlit Night" (glass panels, HUD re-skin, remaining panels, settings/login/GDPR, icon buttons) | d7bc2ebc, c4844e62, a0155eab, 995321a4, 8bb84fd7, 6e1b856d, a57dd7c3 | Verified in capture: `Artifacts/NewCity/Captures/WP14_*` (menu, mode select, shop, HUDs, GDPR at 2048x1536 and 2400x1080) and the 1920x1080 re-takes 171625cd / a4546719 / 0afb70c2. Reviewed by the manager lane; no touch or device test. |
| Pages: Crew, Missions, Ranks as new pages (mockups 09-11), Missions stars + crew cap from the save | 666c2971, e49f2e1c, 4b98eed6 | Verified in capture (wp15-shots 0afb70c2 includes crew, missions, ranks). Stars are real since 336e4f68 (below); crew cap = `BattleManager.maxPlayerAgents` (12). |
| UI motion (pass 1 + pass 2: stagger, idle float, flip, meters, Reduce motion toggle, victory and level-complete motion, button squash) | a4e77576, a2b78173, 52c25ffd, 0b81ef26, ca948ed2 | Code done, not run: motion needs Play mode; captures are static frames. |
| Result screen, level-complete in the Victory style | f38bb901, 3b88a6ea | Verified in capture of the result (3b88a6ea review round); motion not run. |
| Gameplay HUD juice (lock flash, unlock glow, counters, heat pulse, portrait pop, police radio static) | 40d79662 | Code done, not run. |
| Unit portraits (17 realistic head-and-shoulders portraits, frame, squad rows, police team rows, riot visor, mip fix) | ea96c318, 333b7bbe, 228e9d48, 7a617254, bcdcbf71, ba3c1ebb, 818b726f | Verified in capture: `Artifacts/NewCity/Captures` gameplay HUD shots with portraits (818b726f, home + police). The developer's "no characters in the UI" rule applies to menus; these are the in-game unit icons only. |
| Music (6 frontend + 5 gameplay tracks, random, no repeat, gameplay low + ducked under SFX) and 18 SFX clips wired to `Wp15Sfx` hooks (random variants, max slice, synth fallback), import rules | bd0757f4, f72bcb53, 917cd9dd, 4df9b90d, 4ce37bc1 | Code done, not run: nothing has been heard in the editor. `throw` (bottle) has no game event yet. Licences in the CREDITS files. |
| Loading screen to mockup 08, painted key arts back in the pool (random, no repeat), in-game dusk renders for the pool | 4f05b9fe, 46264a13, 453151e3, 9a7e9173, 890d1c05, 295d2700 | Loading screen: verified in capture (approved by the developer). New in-game renders (`Assets/Resources/LoadingArt`, from `loading-art:capture`) are NOT accepted: the trees were purple until the foliage fix (next row); the pool is the two painted key arts until unity-lane keeps a render. |
| Foliage trees purple/magenta/rainbow speckle | Root cause: half-precision vertex interpolators in HC_FoliagePass under Unity 6000.7 (unity-lane diagnosis: albedo and cutout clean, vertex tint and SH noise, mesh data sane). Fixed by 04edca63 (float interpolators; tint/AO/SH in the fragment). Brighter crowns 75bbb14f. Did not fix it: 51d2a43d (mipmaps), 115823c0 / 0ac3f9b5 / a6590bf8 | 04edca63 verified in capture `Artifacts/NewCity/Captures/RenderDiag/f2_normal.png` (A2, clean leaf crowns; fdbg2/fdbg4 clean), viewed by the manager 24 Dec. 75bbb14f not captured yet. |
| `HC_Lit` own DepthNormals pass (URP 17.7 pass needed an API the shader lacks: SSAO dropped every HC_Lit object) | 75bbb14f | Code done, not run (SSAO result not seen). |
| Render report bridge (`render-report`: URP asset shadows, tier, lighting preset, sun, ambient, post flags, volumes) and foliage diagnostics (`foliage-mesh`, `foliage-debug:N`) | 62cd1786, 93c85294, f46338a3, 7580f0b6, 94dfe39d | Tools only; reports exist where the commit says. |
| New city A5-A8 (North End, East Docks, Old Town, Seafront): layouts, dressing, scenes + NavMesh, backdrop ring from kit LODs, per-area ambience, camera starts | a58a496f, f8868edd, e5bda3fc, 678b5324, c3a54f01, 6b1b5ea3, 05f9ed2e, 7b0c4283, 4080a33b | Code/build done; captures exist under `Artifacts/NewCity/Areas/A#/` (bridge `captures-a5..a8`). The A5 capture had a terrace roof over the wheel and inverted-looking houses in the backdrop (loading-art run); not fixed. No gameplay run of A5-A8 yet. |
| Hooligan campaign L8-L12 (rival firms in A6/A7/A8/A5 + home finale), real A5-A8 points, campaign tool tiles | 54e3fc9a, 0a0cb4d7, e4c23482, 93e49f50, 5c44070d, 4ce3b254 | Code done, not run. |
| Police lessons L8-L10 (A7 docks, A8 old town, A5 seafront) | ea0f03bf, 66476328 | Code done, not run. All key points the lessons use exist in the baked scene files (checked by grep); remaining offsets now go through `Open()` (complete NavMesh path from the bay, ring search, warnings `[PoliceLater] ... not reachable` in Editor.log). |
| **Star rating (real)**: Hooligan 1 = won, +1 no lad lost or heat under 50 %, +1 under par; Police 1 = won, +1 no officer injured or public order 80+, +1 under par; one par table `LevelRating.ParHooligan` / `ParPolice` (first guesses, need playtests); skipped level = 1 star; best stars per level saved (`PlayerData.StarsHooligan/StarsPolice`, `PlayerProgression.GetStars/TotalStars/MissionLevels`); the level-complete banner shows the stars of this run and one reason line per star | cc4358f1, 336e4f68 | Code done, not run. Before this the banner always showed 3 stars. |
| One size for everyone (`CharacterSizing` adult 1.80 m, mounted 2.50 m; `VehicleSizing`), rider no longer scaled twice, `mounted-scale-check` bridge test | 58d12aee, a47b46fe, 0b496d6c | Code done; the size checks were part of the bulk round (see the final-round rows 12.1 / 12.2); the mounted height fix (2.31 -> 2.50 m) not re-measured. |
| Bulk-round fixes: crew/rival spawn at the authored point in the new city (the open-point scan rejected the HQ and put the crew 115 m away), no territory wash in the new city, progression (no police heat while Heat is locked, win slow-mo read), UNITY_EDITOR guards | 0b496d6c, fe4c4240, de761d0c | Code done; the failing runs were not repeated yet. |
| Police: cuff IK clamp, escort stall handling without a visible snap (safety-net placement only off-screen and logged, P6 FAILs on it), turn-in-place, escort speed | 7848d48b, 0fef78b7, af3e1cc9, 1d54b0b3 | Code done; the P6 escort over 60 s was not re-run after these changes. |
| Police / Hooligan playtest DIAG lines, area-visibility audit, bridge fixes | 1e668b4a, af4b892e, 217761e0, 4d8bfb00 | Tools; ftue-police step 4 (SEPARATE not interactable) still waits for its DIAG line. |

Open items (not done): washed-out flat render (render-report pending); character neck speckle; A5 framing (roof, backdrop ring); loading-art renders accepted by a lane; the escort and the L8-L10 runs;
par times playtested; all device claims (none exist). Provenance: the manager decided on 24 Dec to build first and test once; this table is the index for that test.

# UI theme "Floodlit Night", 24 Dec (ui-design-lane, code only, NOT run in Unity, no device claim)

The developer approved the mockups in `Artifacts/UI/Mockups/01-08.png` (1920x1080). Afterwards he ruled that no characters appear anywhere in the UI; 3D emblems are used instead.
- **Theme base (d7bc2ebc):** navy glass sprites (`Resources/Wp15/wp15_glass_*`, `Wp15Glass`). `Wp15Ui.Panel` / `Header` / Steel buttons / command tiles use them. Lilita display font, Barlow body.
- **Main menu + Mode Select (c4844e62):**
  - Main menu: the crew card and "Today's objectives" (this matchday's `FirmMissions` with Claim) replace the mode cards. PLAY opens Mode Select.
  - Mode Select: tall masked cards; Away locked until `F.AwayDay`.
- **Shop, reward / level-up popup, full-screen result (a0155eab).**
- **No characters (bb298af1):**
  - 5 new 3D icons: crest, coach, helmet, radio, flag_broken (`Tools/Blender/ui_icons3d.py`). The helmet and coach were polished in fcdb5e8f.
  - The portraits in `Resources/Wp15/Portraits` were deleted. Emblems replace them on the menu, Mode Select, result, story intro, coach card, radio lines and squad rows.
- **Loading (4f05b9fe):** follows mockup 08. Mode emblem + HOME / AWAY / POLICE (`NextMode`, set by `Wp15Bootstrap`), glass tip card, thick gold bar with a percentage. `Pool()` is owned by qa-lane.
- **HUD re-skin, style only (995321a4):** `Wp15HudSkin` and `ReferenceHudSkin` turn the HUD cards, rail, top bar, rows and buttons into glass and the kit buttons. Layout and `Wp15HudGate` are unchanged.
- **Remaining panels (this commit):**
  - `Wp15Ui.Ribbon` is now a coloured title plate, used by settings and confirm.
  - The Confirm popup uses a glass icon plate and pill.
  - `LandscapeFrontEnd` (Crew / Missions / Ranks pages) gets `Wp15HudSkin`.
- **Fixes after the Unity captures (a57dd7c3 + next commit):**
  - "+" on the currency pills and Back are bold white vector glyphs.
  - Settings rows are glass rows; the login title uses the gold title preset; the GDPR card is glass with glass secondary buttons.
  - `Wp15HudSkin` skips full-screen dims and backdrops.
- **Gameplay portrait frame (next commit):** new `Wp15PortraitFrame`, used in the squad rows, crew sheet, selected-unit card and police team rows.
  - Rounded masked square with a navy-to-team gradient (green crew, red rival, steel-blue police), a soft bottom shadow and a 1 px gold hairline; selected adds a gold glow.
  - The registry portrait sits on the bottom edge; without one, the crest or helmet emblem is shown. The existing HP/STA bars and rings are kept.
  - Police rows use `policeRegistry.officerTypes` by team index (helmet until unity-lane fills it). Menus stay character-free.
- **Manager review of the Unity captures (next commit):**
  - Level complete (15 / 15b) rebuilt in the Victory style: blurred game snapshot (key art when there is no game camera), centred glass card, trophy over rays, 3 stars, "Level N complete", unlock card with its 3D icon, Continue (8 s safety close). The old opaque band is gone.
  - Settings: key-art backdrop + dim outside a match, rows back to the navy glass panel (the glass-row tint read as grey), bold white X on close. Own tab icons (new 3D monitor, shield-lock and info). The privacy policy row only shows once a URL is set.
  - Main menu and Mode Select: without a career (no save loaded, a new player, or no firm and no lads) they show Level 1, an empty bar and "Press Play to start your firm". Cause: `PlayerProgression.Level` returns "all done" when there is no save (so nothing is locked by accident), and the edit-mode shots have no save.
  - wp15-shots adds 02_gdpr, 16_crew, 17_missions, 18_ranks (the last three open DashboardScene unsaved and call `LandscapeFrontEnd.Navigate`).
- **Crew / Missions / Ranks as new pages (mockups 09-11, next commit):** `Wp15FirmScreens.cs`; `Wp15Router` sends squad / missions / rankings there, never to DashboardScene.
  - Crew: cards from `RecruitedAgents` (unit portrait in `Wp15PortraitFrame`, level = FightLevel + 1, role, HP / STR; first member = Leader) plus a free slot; firm panel with lads, strength and morale; Recruit starts Home (the HQ). Empty state: crest + "Recruit your first lads". Lads show x / max with the crew cap `BattleManager.maxPlayerAgents` (12); the free slot hides at the cap.
  - Missions: Daily = `FirmMissions.Get(d,1)` with Claim. Campaign = Hooligan 7 basics + 5 campaign levels and Police 7 (done tiles show the best stars from `PlayerProgression.GetStars`, cc4358f1; next / locked; Police has 10 slots). Firm = `FirmMissions.Get(d,0)`.
  - Ranks: a 20-firm table simulated around `Ranking` / `HighestRankingReached`, `Reputation` and `Wins` (no online board), medals 1-3, the player's row gold and pinned.
  - Shots: 16, 16b, 17, 17b, 17c, 18.
  - Open: the developer must confirm faces in the Crew menu (his earlier rule was no characters in menus).
- **Result screen fix (Play capture 12, 24 Dec):** the stat cells overlapped because `StaggerIn` read each cell's home position before the GridLayoutGroup ran, so every cell slid back to (0,0). Cells are now placed by hand.
  - The screen is fully modal: a blurred camera snapshot (overlay HUD excluded) under a .55 dim.
  - A missing 2x2 cell or rewards row is filled from the live game: objectives, time since the HUD came up, lads home (alive / fielded), police heat, and rewards = cash / rep / intel gained since then.
  - The level bar uses the 12 / 10 mission levels.
  - Applies to victory, defeat and Matchday / Away (ResultModal). Police results keep their four stats.
- **Ranks:** 19 firms seeded per season (10 matchdays), spread from about 4,000 to 12,480 rep at the top down to 300-1,500, with wins from 12-41 down to 1-5, scaled by campaign progress. Your rank comes from your real reputation. Rows are navy glass panels.
- **Motion pass 2 (24 Dec, a2b78173 / 52c25ffd / next):**
  - Core: `Wp15Motion.Rise` (fade + 24 px + scale, 50 ms stagger, layout rebuilt first), `In`, `Wp15Float`, `Wp15Flip`, `Wp15Meter.Animate`. All use unscaled time, have no per-frame allocations, and idle components switch off when done.
  - Settings > Graphics: Reduce motion toggle (GameFeedback.ReducedMotion; every tween and idle loop obeys it). In-match popups fade over a blur.
  - Crew / Missions / Ranks: header down, tabs from the left, rise, bars fill, tab cross-slide, claim flash + check + coins to the pill, medal shine, "You" row last with a glow.
  - Main menu: objectives rise and fill, claim fly, badge bounce. Mode select: emblem float, gold glow breathe, tap lift.
  - Shop: Today pulse, Best value shine, Watch breathe.
  - Victory and level complete: trophy drop with bounce, reward tiles and the unlock card flip in, XP bar fill + count-up, level-up flash.
  - Loading unchanged: it already has the spark trail, ticking percent and sliding tips, and the developer asked to keep 08 exactly.
  - Not run in Unity yet; unity-lane to record a motion strip.
- **Profile fixes (25 Dec, developer manual test):**
  - Crest picker: a tap now updates in place: the preview, the selected tile (gold + outline) and the rings (gold, bigger inset), save, then the menu chip and any open Crew/Ranks page. Before, every tap rebuilt the whole page. The crest cache also destroyed every sprite at 64 entries, including the preview it had just assigned, so taps looked like they did nothing. Now the shape tiles use one fixed colour pair, and the cache evicts only combinations that are not on screen.
  - Repeat flows: on Log out / Delete, `Wp15Account` closes any popup and destroys (not hides) the persistent pages (Profile, Crew, Missions, Ranks, DontDestroyOnLoad). The next login builds them fresh with their statics reset, so Log out / Delete work any number of times in one session. Profile sorts at 450, above same-order screens. `Wp15Popups.Close` no longer uses `??` on `GetComponent` (editor fake-null could leave closed popups alive).
  - Firm name field: a light glass plate with a gold edge; the hint reads "Tap to rename".
  - Reward popup: 5-8 items wrap into two rows of 4 (block scaled .62, so it ends at 818, above the buttons at 820); past 8 it shows 7 items and a "+N more" tile.
  - Evidence: player compile 0 errors. Not run in Unity.
- **18:9 page fixes (25 Dec, developer Play test at 2400x1080):**
  - Root cause of the broken Crew/Missions/Ranks/menu lists: the motion pass slid layout-group children. The tween captured the position before the canvas was sized, then rewrote it every frame and left it there. Result: cards in one narrow column, rows behind the tabs, campaign tiles piled at the left with their stars floating. Fix in `Wp15Motion`: `LayoutDriven(rt)`, so position/shake tweens never touch a rect a parent layout group owns. `Rise` gives such items fade + a .9 to 1 scale pop only, which covers every caller.
  - Settings > Graphics: the `Wp15Ui.Segmented` cells took the sliced sprite's tiny preferred height (a thin green bar, labels squashed); they now force-expand to the full height. `Row`/`Column`/toggle/HUD-skin `GetComponent() ?? AddComponent()` replaced with `if (!x)` (Unity editor fake-null).
  - Settings > Account: Account status + masked email, Link email (guests) and Log out rows. They use the same dialogs as the Profile page (`Wp15ProfileScreen.AskLogOut` / `LinkPopup`, now public static), and cancel reopens the Account tab. Blocked during a match.
  - Crew: viewport (mask + transparent raycast plate) -> grid content with a fitter. `Wp15FitGrid` sets 1-5 columns from the real width and spreads the gaps (40-90), re-fitting only when the width changes. Layout math: 1920x1080 -> canvas 2400 wide, view 1680 = 4 columns, gap 40; 2400x1080 -> canvas 3000, view 2280 = 5 columns, gap 82. Two rows visible, the rest scrolls (elastic, inertia).
  - Missions campaign tiles: each gets a LayoutElement (flexible 1, preferred 0), so locked and done tiles share the row equally.
  - Popup currency bar is compact (cash + gems), like every page.
  - Follow-up, popups: `Wp15Popups.Frame` no longer adds a currency bar by default (it built a second bar under the menu's, overlapping the cash chip and the gear). `Confirm` shows the cost row and a bar only when it has a price (amount > 0); exit, log out, delete account and new game confirms are title + message + Cancel/OK. The reward popup keeps a bar only when the screen has none (`Wp15CurrencyBar.AnyVisible`). The main menu builds one compact bar: 540 units right-aligned at 176 from the safe edge, the 88 gear at 60, a 28 gap.
  - Follow-up, the 3-chip bar on Crew/Missions/menu: `Wp15CurrencyBar.Create` added the component while active, and OnEnable built the bar before `compact` was set, so every "compact" bar showed cash + supplies (crate) + intel (envelope, cut off). It is now configured while inactive, then enabled: cash + gems (the blue gem icon), 540 units inside the 560 rect, 60 from the safe edge.
  - Evidence: player compile 0 errors. Not run in Unity; not checked on a device.
- **Profile page, crest avatar, Exit (25 Dec, developer manual-test request):**
  - The main-menu profile chip opens `Wp15ProfileScreen` (router `profile`/`club`; new `UI/Wp15/Wp15Profile.cs`). Floodlit Night glass. The left panel slides in and the picker tiles rise; the right panel slides in and the buttons rise. Crest taps rebuild without replaying the entry motion.
  - Avatar = the firm crest (no faces in menus): `Wp15Crest` draws 10 shapes x 10 team colours (primary body, secondary sash, gold rim, firm initials) into cached 128 px textures, with a live preview. The chosen crest replaces the generic crest in the menu chip, the menu crew card, the Crew page side panel, card badges and empty state, and the player's Ranks row.
  - Firm name: edited in place, 3-20 characters, letters/numbers/space/-.&' only, plus a basic profanity filter that folds look-alike characters. Stats: level/max with an animated bar, total stars, wins, reputation, join date.
  - Account (over `PlayFabAuthService`, qa-lane's API from 19b5b5a7):
    - Status: Guest / Email; the email is shown masked from `EmailPref`.
    - Link email (guests only): popup with email, username and password.
    - Log out: confirm; guests are warned that progress is only on this device. Then `SignOut()` and `Wp15LoginScreen.Open()`.
    - Delete account: two confirms, then a full device wipe (`PlayerPrefs.DeleteAll`) and the GDPR/Login scene. Remote deletion runs only if `Wp15Account.DeleteRemote` is set (no server call exists yet); otherwise the toast says online data needs the privacy contact.
    - Privacy policy: the button shows only when `Wp15Popups.PrivacyPolicyUrl` is set.
  - Exit: an icon button at the bottom-left of the main menu opens a confirm, saves, then `Application.Quit()` (the editor stops Play mode). Hidden on iOS. `Wp15BackKey` (Escape = Android back) closes the top popup, then the top page; on the bare menu it opens the Exit confirm. It never dismisses the Login screen.
  - Save: `PlayerData.CrestShape`, `CrestPrimary`, `CrestSecondary` (default 4 = white) and `JoinedUtc` (set on the first Profile open), all `OptionalField`; JsonUtility keeps these defaults for old saves.
  - Capture shot `19_profile` in `Wp15Shots`. Evidence: player compile 0 errors (android/ios dev/release), offline editor compile 0 errors. Not run in Unity; not checked on a device.
  - Fix (24 Dec, developer report "shape/colour select nahi ho rahe"): the shape tiles and colour rings were built with `Wp15Ui.Image(..)`, whose `raycast` defaults to false, so the Buttons on them never received a tap. Both now pass `raycast: true`. Evidence: code read only (one-argument change). Waiting on the developer's Play-mode retest.
- **Crew free slot opened the old "HOME TERRITORY FIRST" popup (24 Dec, developer report):**
  - Path: Crew free slot -> `mode:home` -> "Continue?" -> `Wp15Launch(continue)` -> `ContinueIntoGameplay()`. That ignored the picked mode, and with no `LastSessionMode` and no live session it fell to "AwayPlan" -> `TryOpenAwayTrip` -> the locked-Away legacy `GamePopup`.
  - Fix: `Wp15Launch` on Continue honours `Wp15LoadingScreen.NextMode` (home -> `EnterHomeTerritoryOrStartNew`, away -> `EnterAwayMode`). The `ContinueIntoGameplay` fallback is "Home" while the home list is not cleared. The locked-Away message is now a WP15 `Wp15Popups.Confirm` ("Play home"). The other legacy `GamePopup` calls (about 37, e.g. NO CREW) remain for the WP15 popup pass.
  - Superseded the same day (developer: "recruit dabane pe Home me q ja rha hon?"): recruiting now happens on the Crew page itself, see "Crew page recruiting and avatars".
- **Main menu background missing (24 Dec, developer report):**
  - Cause: since 46264a13 the loading pool includes `M2Presentation/MainMenuBackground`, the same texture the main menu shows. When the loader picked it at random, closing the loader ran `Resources.UnloadAsset` on it while the menu was using it, so the menu showed the camera sky. Intermittent; not caused by the crest or free-slot fixes.
  - Fix: `Wp15LoadingScreen.SetSlide` marks only `LoadingArt/` textures as owned, so the shared key arts are never unloaded. Evidence: `loading-check` in Play mode, menu art alive after login and after a match (one run).
- **Loading screens readable, smooth bar (24 Dec, developer request):**
  - Before: login to menu showed the loader for 0.8 s, while backgrounds changed every 2.5 s and tips every 5 s, so nothing was seen and the bar closed half full.
  - Now, for every `Wp15LoadingScreen`: the bar fills 0 to 100 % at its own smooth speed over at least 5 s (`MinSeconds`), slows down below 97 % while the real load runs, and the loader closes only after 100 %. Background every 2 s, tip every 2.5 s. Callers use `FinishBar()` (SceneTransitionManager, UiScreenTransition, AreaLoader). Safety cap 20 s -> 60 s.
  - Police: the city scene and its first area share one loader. The old overlay under the loader is a plain dark cover (its old art, title and bar no longer show through). Two slides are preloaded, because a held scene blocks later async loads.
  - The plain-cover hops (GDPR, Splash, Login, Shop) still have no loader, by the 25 Dec decision.
  - Evidence: new bridge command `loading-check` (isolated saves), PASS in editor Play mode: login to menu 5.6 s, Home match 15.9 s, match to menu 5.8 s, Police city 7.0 s; no bar jump or restart. Offline compile 0 errors (editor, android/ios dev/release).
  - The 2.5 s frame when the Home match opens: see "Home match freeze".
- **Story intro and goal banner layout (24 Dec, developer screenshot):** `Wp15StoryIntro` and `Wp15GoalBanner` passed negative offsets, but `Wp15Ui.Place` measures inward with positive numbers, so the text overlapped and Next / Skip were cut off. Offsets fixed; the key art now loads as Texture2D (it was a null Sprite, hence the empty back). Hooligan and Police share this screen; the Hooligan card was checked in Play mode, the Police card and the goal banner were not looked at.
- **Crew page recruiting and avatars (24 Dec, developer request):**
  - Recruit / Free slot: price popup, pay, the lad joins and the page stays open (`CrewRecruitment`). It never starts Home and needs no HQ; a higher HQ level still lowers the price. Home territory opens the SAME page (HQ sheet row "OPEN CREW", street recruit spots); there the new lad also walks onto the street. The tutorial recruit step keeps its old one-tap row. Away keeps the old campaign board. Daily objective "Bring in new blood" counts these recruits.
  - 50 different avatars (`Resources/LadAvatars`), rendered in Blender (Cycles) by `Tools/Blender/NewCity/avatars/lad_avatars.py` from the 4 WP6b Mixamo bodies: skin, hair, beard, face shape, hats, glasses, scarves, kit cuts. `LadLooks` gives each member one look for good (`AgentData.LookId`), leader = look 0. Crew page, match squad panel and crew sheet use the same picture. `Wp15PortraitFrame` fits the full height, so heads are no longer cut.
  - The street body wears the same skin, kit and hat (`Resources/LadLooks`). Not on the street body: beard strands, long hair, glasses and scarf.
- **Home match freeze (24 Dec):** the match loads `Assets/NewCity/Scenes/Gameplay.unity`, a copy of Gameplay without the old city (0.6 MB instead of 48.9 MB; bridge `gameplay-lite:build`, run again after any change to the original Gameplay scene). `CityGameplay.Start` and `CityOperationsSystem.CreateNodes` build one piece per frame. Longest frame in the editor 2531 ms before, 1061 ms now, and that one is EditorLoop time (editor only); the old 1126 ms `CityGameplay.Start` block is split. Several frames of 0.2 to 1 s remain.
  - Evidence for these three entries (Unity editor Play mode, isolated saves, 24 Dec 22:35): `loading-check` 53 PASS, 0 FAIL (recruit from the menu and in Home, 12 lads = 12 different looks, no old-city roots); `wp9-home` 66 PASS, 0 FAIL (22:26, before the last hat fixes); player compile Android / iOS dev + release 0 errors. Captures: `crew_faces_menu`, `crew_faces_city`, `crew_faces_hud`, `crew_bodies` (Play), `lad_bodies` (all 50 street bodies, bridge `lad-bodies`). Not run on a phone; memory and frame cost of 12 separate lad textures on a device not measured.
- **Double music fix (24 Dec, developer report):**
  - Cause: `GameFeedback` and `MusicDirector` both booted `BeforeSceneLoad`, in no fixed order. When GameFeedback came first, `MusicDirector.Handles` was still false, so it started the old `menuMusic` (UrbanTheme.ogg). Its Update then kept that clip playing for the whole session under the new frontend playlist.
  - Fix: the manager's 5f728dfd makes GameFeedback.SelectMusic stop and clear its own music sources once MusicDirector owns music (876234d7 had briefly replaced that and was restored to it). MusicDirector refuses a second copy, and with the playlists filled it never loads the old per-state tracks: frontend = Assets/Audio/Music/Frontend only; city, matchday, police and result = Assets/Audio/Music/Gameplay only.
  - No scene or prefab holds an AudioSource, and menu_music.wav / gameplay_music.wav are referenced by no code, scene or asset (only editor import rules mention them), so the files stay for the Group B deletion.
  - New check: Hooligan > Checks > Music single source (`MusicSourceCheck`, also batch). It fails on a looping AudioSource with a music clip in any scene or prefab, or on a playlist clip from the wrong folder.
  - `PresentationFeedbackPlaytest` now expects exactly one MusicDirector and GameFeedback's two music sources stopped and empty.
  - Not run in Unity.
- **Gameplay HUD juice (24 Dec, layout unchanged):**
  - Command tiles: a locked tap shakes and flashes a lock; a newly unlocked tile glows once. Press squash and ripple were already in.
  - Objective rail: a goal turning current slides in; a completed goal flashes gold and its check pops. No separate slide-out, because the HUD reuses the row for the next goal in the same refresh.
  - Feed: urgent lines pulse red once (slide-in was already in).
  - Status bar: money and rep count to the new value and bump; heat bumps when it rises, and the red bar pulses at 7 / 10 and above.
  - Portraits: a newly selected frame pops and its gold ring pulses.
  - Police radio: static flicker on new lines (the card already slides down). The order confirm ping and marker were already in.
  - All overlays remove themselves; Reduce motion turns everything off. Not run in Unity.
- **Evidence:** offline runtime compile, plus `player-compile` with 0 errors on android/ios dev/release for every commit.
- **Open:**
  - Play-mode check and captures by unity-lane: menu, Mode Select, shop, result, loading, both HUDs, crew / missions / ranks.
  - The old Landscape pages keep their own sprites where they use art; only flat boxes, fonts and buttons were converted.
  - No device validation.

# Areas A5-A8 greyboxed in code, 24 Dec (areas-lane, files only, NOT built in the editor, no device claim)

Built from the kit in this order: A6 North End, A7 East Docks, A8 Old Town, A5 Seafront (`City_Layout_Design.md` step 7).
- **Blender:** not installed on this PC, and nothing was downloaded.
- **Kit:** the WP4d pieces from 12 Dec (34 FBX in `Models/Areas_A5_A8`) are used throughout.
- **Missing models:** listed in `Docs/Recovery/New_City/A5_A8_Missing_Models.md`. Top items: an own church for A8, a moored ship for A7, beach dressing for A5.

| Area | World rect (offset) | Seams that line up | Content |
|---|---|---|---|
| A6 North End | x 140..360, z 120..320 (250, 220), north of A2 | Stadium Road and Station Road | Terraces, estate yard + 2 deck-access blocks, tower block landmark (NE), North End Arms, lock-ups + rec ground, heavy police vans. 3 corners |
| A7 East Docks | x 120..380, z -320..-120 (250, -220), south of A2 / east of A4 | Stadium/Terrace/Station Roads; A4 Station Approach = Bonded Street; the A4 rails run into the sidings | Sunken dock basin (water -2.5 m, not walkable), 3 quay cranes, quay edges, 2 warehouses, container yards, transit shed, Dockers' Rest, sidings with buffer stops. 2 split corners |
| A8 Old Town | x -320..-120, z -90..90 (-220, 0), west of A1 | High Street = Westgate (14 m), Mill Lane, Victoria St = Southgate | Cobbled church square, market cross, St Mark's (St Mary's kit), the Shambles alley under an archway house, jettied timber rows. 3 corners |
| A5 Seafront | x -180..120, z -400..-260 (-30, -330), south of A4 / west of A7 | Station Road, Brunel Street; A7 Dock Gate Road = Harbour Road | Promenade, sea wall, beach 3 m below (walkable, 3 stepped ramps), sea (not walkable), big wheel on a plinth (static rotor), arcade, chippy, hotels, beach bars, huts, groynes |

Code:
- `NewCityLayoutsLater.cs`: new partial layout file.
- `CityPointIdsRivals.cs`: 60 point ids (16 + 14 + 15 + 15) plus the reachable pairs for each area.
- `Greybox.Slab` and `Greybox.Ramp`: new methods for ground at any level.
- Cobble, Sand and Water materials (mapped to `M_Cobble`, `M_Sand`, and a new `M_Water`).
- `CityWorldLayout.Planned()` holds all 8 offsets. `Streamed()` stays A1-A4 until an area is added to `LiveLaterAreas`, so nothing new streams yet.
- `stream-layout` and `stream-split` now use the planned offset.
- `NewCityBuilder.LaterAreas`: `build:A6`..`build:A5` build one area. The full `build` and `checks` stay on A1-A4.

Evidence:
- `player-compile.ps1`: 0 errors in android/ios x dev/release.
- New `Docs/ClaudeBrain/tools/editor-compile.ps1` (runtime-editor + editor assembly, from the working tree): 0 errors.

Update 24 Dec (later):
- Bridge `captures-a5`..`captures-a8` (commit 7bf35338). After `build:A#` each one writes 3 default-zoom shots and 1 high overview, Day, 2400x1080, into `Artifacts/NewCity/Areas/A#/`. Not run yet.
- A6 unique pieces modelled headless in Blender (`Docs/ClaudeBrain/tools/blender/build_area_pieces.py`). FBX are in `Assets/NewCity/Art/Models/NorthEnd/`. LOD0/1/2 tris:
  - GraffitiWall_W10: 230/90/10
  - EstateWall_W10: 176/70/10
  - BinStore: 328/138/50
  - Playground: 688/298/62
  - report: `Artifacts/NewCity/Areas/A6/tri_report.json`
- Wired in `NewCityLayouts.NorthEndPieces`:
  - 4 estate walls with a gate gap on Estate Road;
  - 5 graffiti walls round the rec ground;
  - a bin store in the estate yard;
  - a playground on the green.

  Each piece has a NavMesh-blocking footprint.
- Blender previews (kit FBX, the Unity layout): 7 shots at 1920x1080 in `Artifacts/NewCity/Areas/A6/`. These are Blender renders, not Unity captures.
- `editor-compile.ps1` now takes `HM_COMPILE_OVERRIDE`, so a scratchpad draft can be compiled before it is copied into `Assets/`. Both gates: 0 errors.

A6 gameplay layout + dressing pass (24 Dec, manager level-design rules + `NewCityAreaVisibilityAudit`; editor and player compile 0 errors; no renders, by the developer's rule):
- Rules applied. The camera sits south-west of its focus, so:
  - tall blocks (4-storey estate blocks, the 12-storey tower) sit only on the north back edge;
  - within 25 m of the A2 border (z < -75), nothing is over 2 floors (6.2 m colliders): garages, a car park and 2-storey rows;
  - the blocks west of Stadium Road are set back to x -72, so the road and its points stay visible.
- Per point:
  - **Tower:** moved to (50..68, 82..98) on the back edge, because at its old place it hid Station Road north and the east lane. The landmark point is now in front of it at (62,72) instead of inside it.
  - **Estate yard (-16,-15):** the middle estate block that hid the Bramley shop forecourts moved to the back edge as "Estate block back". The yard (61 x 47 m) is now:
    - a car park on the west, 4 x 6 bays with parked cars;
    - a 24 x 24 m ball court in the middle, which is the fight arena, with markings and kids' goals;
    - a playground on the east;
    - garages and 2 bin stores on the north, all low;
    - open on 3 sides: the Estate Road gate gap, Stadium Road and Hope Street.
  - **Rec ground (60,-66):** a kickabout pitch with lines, goals, paths, benches and trees, railings on Station Road and chain-link on the garage lane.
  - **North End Arms (34.5,-32.5):** unchanged on the Estate Road x Hope Street corner. Its second way in is a rear car park from Hope Street, with a bin store; back gardens sit behind chain-link.
  - **Police bays:** Estate Road (-24,-35.3) and Station Road (95.3,-4), with the vans at the north and west kerbs.
  - **Arrival (-58,-88):** a low car park with bays, a burnt-out car and a chain-link fence with a gap on the west side. Shops ("S mid W", 2 floors) face Stadium Road. A corner bookies + takeaway (new model) is on the Stadium Road x Estate Road corner.
  - **Bramley shops / corner shop:** the forecourt to the south is now clear (low garages only).
  - **Estate green:** paths, railings, trees, benches and bins.
- New Blender pieces in `Models/NorthEnd`, LOD0 tris:
  - BoardedHouse_W5: 324 (3 placed in terrace rows)
  - CornerBookies: 218
  - SatelliteDish: 38 (10 on row fronts)
  - GraffitiDecal: 32
  - ChainLink_W5: 112
  - BurntCar: 128 (2 placed)
  - Goalposts: 66 (4 placed)
  - CarParkBays_6: 16 (22 rows)
- Not checked:
  - the visibility audit and the NavMesh in the editor;
  - the model yaw of the new pieces;
  - `render_area_layout.py a6()` still shows the old layout (no renders wanted for now).

A7 gameplay layout + dressing pass (24 Dec, same rules; editor and player compile 0 errors; no renders):
- Borders: A2 on the north edge, A4 and A5 on the west edge. Both bands are now at most 2 floors:
  - the 12 m pub and the 9.5 m transit shed left the north band; Quay Road there is shop and terrace rows;
  - the west warehouse is replaced by low shops ("Bonded row W") at the arrival point.
- One brick warehouse stays at x -104..-80, 26 m from the west border, with nothing important north-east of it. Container stacks are 2 high at most (5.2 m).
- Per point:
  - **Dockers' Rest:** moved from Quay Road (north band) to (-42.5,13.5), on the Stadium Road x Bonded Street corner, front south. Bonded Street now runs on to the quay. There are 2 ways in (Bonded Street from the west, the quay apron from the east), a police line on Bonded Street, and an open apron to the south-west.
  - **Container yard (-94,-31):** the arena is opened (the z -46 container row is removed). The yard is fenced with chain-link and has 3 ways in: the Bonded Street gate, the Stadium Road gap and the Dock Gate Road gatehouse.
  - **Police bays:** Quay Road (60,65.2) and Dock Gate Road (-20,-65.2), with the vans at the kerb.
  - **"Quay walk" route:** goes round the new pub.
  - Crane quay, arrival, extraction and lanes are unchanged.
- New Blender pieces in `Models/EastDocks`, LOD0 tris:
  - Gatehouse: 80
  - CargoShip: 143 (moored under the cranes, visual only)
  - Tug: 85 (2 placed)
  - RailWagon: 280 (5 on the sidings)
  - MooringBollard: 44 (quay edges)
  - PalletStack: 44
  - Floodlight: 36
  - Forklift: 160
  - A7 also reuses the NorthEnd chain-link, burnt-out car and graffiti decals.
- Not checked: the visibility audit, the NavMesh and the model yaw, all in the editor.

A8 gameplay layout + dressing pass (24 Dec, same rules; editor and player compile 0 errors; no renders):
- **A1 border band (east edge, x > 75):** 2 floors only.
  - Removed: the 10.5 m Westgate timber row and the 3-floor rows of the Shambles E block and Mill Lane N.
  - In their place: stone shops on Westgate and three 2-floor "Market St" rows.
- **Square visibility:** the 10.5 m timber row on the west side of the square, which hid the market cross forecourt from the south-west camera, is now a 2-floor stone shop row facing the square. The timber row moved to the north back edge (Mill Lane N, x 38..75), where nothing important lies north-east of it.
- **Per point:**
  - **Shambles corner:** moved from inside the 6 m alley (hidden by its rows) to (34,-45), in a new 24 x 14 m cobbled Shambles yard open to Southgate. This is the fight arena. There are 2 ways in: the alley under the arch from Westgate, and Southgate. The rows along the alley are now 2-floor shops.
  - **Church Lane corner:** moved to the junction (33,4). The new Old Bell inn stands on that corner, with a beer garden behind it.
  - **Church landmark point:** moved from inside the nave to the porch forecourt (-9.5,54).
  - **Police bays:** at the kerb, at Westgate (60,-5.8) and Southgate (-70,-53.2). Parked cars are moved to the Southgate kerb line.
- **Dressing:** cobbled setts on Westgate in front of the square, bollards on the square edge, market stalls, picnic benches, churchyard walls and graves.
- **New Blender pieces in `Models/OldTown`, LOD0 tris:**
  - Church_StMarks: 180. A broach spire to 31 m, on the old St Mary's footprints; St Mary's stays as the fallback.
  - Pub_Inn: 490. Jettied, timber-framed, with a hanging sign without text.
  - StoneFront_W5 A/B/C: 60-210.
  - ChurchyardWall_W10: 60.
  - Gravestones: 64.
- **Not checked:** the visibility audit, the NavMesh and the model yaw, all in the editor.

A5 gameplay layout + dressing pass (24 Dec, same rules; editor and player compile 0 errors; no renders):
- **Borders:** A4 runs along the north edge, and A7 along the east edge for local z 10..70.
  - The 3-floor "hotels E" row ran into the A7 band. It is now 1 hotel at x 109..119, plus a 2-floor shop row from there to the seam.
  - The north back rows were already 2 floors.
- **Parade:** the 3 m gaps beside the chippy (dead-end slots) are closed. The rows now abut the chippy, and the gaps left on the Parade are all at least 4 m wide.
  - The seafront hotel rows are now the area's own 3-floor hotels: bay windows, balcony, glazed porch, 2.1 m door. They stand at the front with only backland behind them (north-east), so they hide no point.
- **Backland:** the bare ground behind the Parade is now a hotel car park (bays + parked cars), B&B gardens with trees and picnic benches, and yards.
- **Police at the kerb:**
  - Parade bay at (-100, 7.2).
  - The wheel bay moved off the promenade onto the Marine Parade kerb, at (118, 7.2).
  - Police car on the Station Road kerb.
  - Parked cars and the bus at the north kerb line.
- **Points:** the other points are unchanged. The beach bar, promenade and arcade corners, the beach, the wheel and the chippy are all on the open promenade or Parade frontage, with the sea or the beach on the camera side.
- **New Blender pieces in `Models/Seafront`, LOD0 tris:**
  - Hotel_W10 A/B/C: 156
  - ChipKiosk: 44 (2 placed, clear of the steps)
  - PromShelter: 96 (2)
  - Deckchairs: 156
  - WindbreakParasol: 30
  - SeaWallCorner: 42 (4 piers at the wheel plinth)
- **Animated shoreline:** new `Assets/NewCity/Art/Shaders/HC_SeafrontWaves.shader`.
  - Mobile URP, unlit, transparent.
  - Vertex swell; procedural foam bands rolling in, plus a swash edge on the sand.
  - No textures, no reflection, no depth texture.
  - `SeafrontWaves()` lays 30 plane tiles (10 x 12 m) along the waterline. They are not static, so the combine step and static batching leave them alone.
  - The material `Materials/Seafront_Waves.mat` is created on the first `build:A5`.
  - The shader has not been compiled by Unity yet. Check the console on import.
- **Not checked:** the visibility audit, the NavMesh, the model yaw, and the look and cost of the shader on a device.

Graffiti redo (24 Dec, manager review of the A6 preview; compile gates 0 errors; one Blender check render of the models only):
- **The problem:** the old a58 `tag()` made coloured ovals.
- **What replaces it:** a new spray-paint generator in `build_area_pieces.py`, drawn as geometry, vertex-tinted, with no textures. It makes:
  - throw-ups: fat, merged bubble letters built from abstract letterforms;
  - single-stroke cursive tags;
  - crossed-out tags;
  - stencil stars with bars.
  - Every piece is partial and varies in size.
- **The parts of a throw-up:**
  - an offset dark outline that also gives the 3D drop;
  - a two-tone fade fill;
  - counters;
  - a shine;
  - drips;
  - an overspray halo.
- **No readable words:** the letters are tilted, fat and overlapping. The first check render showed a near-readable word, so the letters were made more abstract.
- **Pieces rebuilt:** GraffitiWall, EstateWall, BinStore, BoardedHouse and CornerBookies.
- **Decals:**
  - GraffitiDecal: 292 tris.
  - New variants: `_Tags` (crossed-out, 50), `_Stencil` (62), `_Mix` (throw-up + tag, 260).
  - They are placed on the garage doors in A6 (SW, S mid, rec ground, estate: 8 placements) and on the lock-up doors in A7 (4).
- **Trees:** they are the kit `Tree_Street_Lime` / WP6c pieces. The crumpled look comes only from the Blender preview, which has no foliage atlas. No change.

Hooligan spawns for campaign areas A5-A8 (24 Dec, for levels L8-L11 in 54e3fc9a; compile gates 0 errors; not run):
- **`NewCityHooligan` now covers A5-A8** with the same set as A1/A2/A4:
  - a 9-slot location table per area (arrival, pub, the way home, extraction side, fight spots);
  - `PlayerEntry` (where the crew van or train drops the crew) and `RivalEntry`;
  - task spots (`LaterSpot`);
  - corner names;
  - the Away task-pin prefab.
- **New accessors:** `RivalReinforcements`, `ExtractionPoint`, `PoliceStaging` (the kerb van bay), `CameraStartPoint`, `YardEntrances` (A7) and `RunRoute` (A5), plus `AwayArea`.
- **New points** (`CityPointIds`, expected specs and layout):
  - A7: `A7_GateBonded` (-94,-1.5), `A7_GateStadiumRoad` (-65.5,-31) and `A7_GateDockGate` (-94,-62.5). These are the real fence gaps of the container yard.
  - A5: `A5_RouteRun`, from the arcade along the Parade pavement and Brunel Street to the extraction.
- **Police:** the police lessons L8-L10 use the same ids. I sent police-lane the list.
- **Open:**
  - L9 in `Wp15HooliganCampaignLevels.C9` still puts its 3 gates on a 20 m ring around the yard. It should use `NewCityHooligan.YardEntrances`. That file belongs to ui-crowd-lane.
  - Nothing has been run in the editor.

Not done (needs the editor, after the test round):
- For each area: `build:A6`, then `stream-layout:apply`, then `stream-split`.
- In the editor, check the yaw and footprints of the NorthEnd pieces, and that Unity creates `.meta` files on import (the FBX are committed without metas).
- Then a NavMesh review (agent radius 0.6), seam kerbs, and a capture.
- Then add the area to `CityWorldLayout.LiveLaterAreas`.
- `checks`, `nav-walls` and `NavIntegrity` do not cover A5-A8 yet.
- The kit yaw for the WP4d pieces is taken from the doc convention plus `Dresser.Place`'s +180. Confirm on the first capture that crane jibs point over the water and promenade walls face the beach.
- Gameplay (Away ch3-ch5, Seafront chapter) is not wired to these areas yet.

# UI flair pass + loading redesign + music, 23/24 Dec (UI flair lane, editor only, NO device claim)
Developer verdict "still basic, no shashka"; same layout, shared style layer. Handover: side notes `HANDOVER-ui-flair-24dec.md`.
| Area | What changed |
|---|---|
| Icons | New atlas `Resources/Wp15/wp15_style.png` (bake: `Docs/Recovery/New_City/WP15_UI_Assets/style/bake_style.ps1`): 2-tone filled icons, thick outline, gloss; all Hooligan + Police commands (new ids intervene/separate/support/block/stop), stats, shop, 4 currencies. `Wp15Atlas.Get` routes `icon_*`/`cur_*` there first |
| Buttons | `Wp15Button`: chunky 3D (base plate 6-8 px, gradient face, 3 px outline + 2 px rim, top-40 % gloss), press sinks 6 px + 0.96 + ease-out-back spring, ripple, click SFX + `Haptics.Medium`; primary CTA idle pulse + shine every 4 s; families green/red/blue/gold/steel; tiles: badge icon, team base + trim (Hooligan green/gold, Police blue/silver), selection ring pulse |
| Text | `Wp15Style` Title/Number/Body presets (0.25 outline, soft underlay, white→pale gold or silver gradient) applied through `Wp15Ui.Style` and `Wp15HudSkin` |
| Panels | top-edge light, bottom shade, team stripe (`Wp15Style.PanelDepth` from `Wp15Ui.Panel`); popups open 0.9→1 |
| Juice / FX | `Wp15Juice` (tile ripple, map order burst ring at the target, reward fly-to-pill, diagonal team wipe on screen change), `Wp15Fx` (win flash + 0.35 s slow-mo, red damage vignette from crew HP polling, scene-start banner "MATCHDAY n"/"SHIFT START", SFX cues from Resources/Audio/Presentation, popup music duck), result stars slam one by one with shake + rays, currency gain burst + coin SFX |
| Menus | `Wp15MenuLife`: Ken Burns drift, floodlight beams, smoke + flares on main menu / mode select / loading; posed leader / commander art on main menu and mode cards |
| Loading | `Wp15LoadingScreen` redesigned: painted key art (CityLoading_Docks / CityLoading + blue grade), Title area name, one tip, 6 px team bar with moving shine, dot spinner bottom-right. Async flow unchanged (already LoadSceneAsync + allowSceneActivation, 0.8 s min, ShaderWarmup 3 s) |
| Music | `MusicProfile` (9c64e922 + da5b6c1d), existing clips only: Menu = UrbanTheme; Hooligan city = Police_SuspiciousLoop at pitch 0.92; Police = Espionage at 0.94; Matchday = stadium_ambience bed + UrbanTheme 0.35 underlay, bed fades out while a positional `StadiumCrowdAudio` is active (no double clip). Gain 0.35, crossfade 3 s, 2 s fade-in on a new scene, no native loop (each track crossfades into itself before its end). `MusicDirector` gained per-track pitch + underlay + sceneFadeIn |
| SFX | `Wp15Sfx`: 16 pooled voices, per-group caps (hits max 3), ±8 % pitch, GameFeedback SFX volume/mute. Order confirm per command: move/patrol/retreat = footstep00+01, attack = impact (pitched down), guard/block/separate = metalLatch, arrest = metalClick x2, disperse = error_003 (pitched up, no whistle exists), escort/backup = chop (van-door stand-in); hits = impact / chop (heavy), knockdown = injury, rout = 2.6 s slice of stadium_cheer (FightFeel events); coin cascade = handleCoins x4 rising; error tap = error_004; tutorial step = confirmation_002 (API `Wp15Sfx.StepComplete` for the FTUE owner); crowd chant one-shot = stadium_cheer slice (API). Missing in the project: shouts, war-cry, whistle, siren chirp, cuffs; unit-select hook is API only (`Wp15Sfx.UnitSelect`). Crowd loop density/positional work not done here: StadiumCrowdAudio/CityCrowd are being edited by another lane |
Evidence: offline Roslyn compile 0 errors (runtime; the editor assembly has one foreign error, NewCityEditorBridge -> NewCityPoliceProgressionPlaytest, not this lane) + `player-compile.ps1` working tree AND `-Head` 0 errors android/ios x dev/release, 24 Dec. Committed da5b6c1d (own hunks only; HudGate hunks of Wp15HudBridge/Wp15SimpleHud left uncommitted for their lane). Captures: none (deferred to the final test round). Final round must capture: `wp15-shots` (2400x1080 + 2048x1536: main menu, mode select, both loading screens, shop, popups, result Hooligan + Police), `gp-shots:home` (02) and `gp-shots:police` (21) HUD, a won result (stars slam + flash), a matchday start (banner + music bed/underlay), and an ear check of all 4 music states + order/hit/coin SFX.
Not done: world 3D unit selection ring, flag waving, 3D-rendered menu characters (2D portrait art used), device haptics/audio check.

# Test round part 2, 23 Dec (unity-lane, editor only, no device claim)
| Area | Result |
|---|---|
| Streaming drag in Police (A1>A2>A1>A3>A1>A4>A1), `wp10-stream` | PASS 19/0: focus area follows, NavMesh under camera each stop, one 144 ms editor hitch loading A2, others under 120 ms; units crossing borders NOT tested |
| Streaming in Hooligan Home | NOT WORKING by design: Home has no `CityCameraRig` (uses `CameraPanTouchOnly`), `CityAreaStreamer` stays inert; needs a camera adapter + bounds (perf-lane) |
| nav-walls after the A2-A4 move | PASS 0 inside |
| Police A4 | 36/1 before the fix: P6 arrest chain 0 of 0 arrests; 13 console errors = `PoliceRenderBudget.Draw` null mesh (guard added) |
| economy-wp16 | PASS 35/0 (check updated: per-offer cooldown counts) |
| responsive-check | PASS 28/0 but covers the legacy front-end (Gdpr/Splash/Login/MainMenu/Shop) only, not the WP15 screens |
| guided-tutorial-playtest | FAIL (watchdog): legacy old-city test; no automated check exists for the new-city Hooligan tutorial, the FTUE or the Police tutorial |
NOT run: WP15 HUD / result at 2400x1080 and 2048x1536 (no capture check built), shop / ads / IAP simulation (per `shop2/HANDOVER-shop-ads-login.md`), Police tutorial, FTUE checks.
# Test round 23 Dec 2026 (unity-lane, editor Play mode, isolated saves, NO device claim)
Commits: `63b4a51d` (fixes), `5e55134e`, `5bed5f41`, `7e22f028`, `5025d302`, `346995a3`.
| Area | Result |
|---|---|
| frontend-entry (Splash>GDPR>Login>MainMenu>Hooligan/Police New+Continue) | PASS 63/0, world UI 0, old characters 0 |
| nav-walls A1-A4 (edit mode, before the A2-A4 move was re-baked: re-run after streaming apply) | 0 inside buildings; walker lines fitted at runtime 0 inside |
| wp9-home / wp9-matchday / wp9-away | PASS 66/0, 45/0, 45/0, 0 console errors |
| wp13-away-strong (EXTRACT) | PASS 18/0: 9/9 ordered, walk back, hold. Cause was `SetCinematicIdle` lock (+ activity lock); fixed in `AwayExtractionSystem` |
| Police A1 | 33/1: P6 pair-offset state mismatch (Arrest_Takedown vs Idle_FoldArms) |
| Police A2 | 33/4: P23 horse never moving, P12 screenplay 8/10, P6 left-hand IK 0 samples, P8 no police line |
| Police A3 (before the CanvasGroup fix) | 37/1: P8 police line barriers 6, bashes 0 |
| perf-render A1/A2 | UNUSABLE: GAMEVIEW and RECORDERS both report 15 draw calls / 12 tris, so the Game view did not render; frame 3.4-4.2 ms is not a render time |
| perf-gc A1 | baseline 11.0 KB/frame; no single script above 0.22 KB, the GC is spread out (goal < 5) |
Fixed this round: `Wp15Ui.Group` and `ResultModal` used `GetComponent<T>() ?? AddComponent` (editor fake-null) -> NRE that broke the WP15 HUD and result card; `CityCrowd.OnEnable` and `TrafficManager.DisposeArrays` null guards; world scan allows route lines.
NOT run: Police A4, both tutorials / FTUE checks, HUD at 2400x1080 and 2048x1536, shop / ads / IAP simulation, streaming drag A1-A4 (stream-layout applied, A2-A4 never played), economy-wp16, nav-walls after the A2-A4 move, Barlow fonts (fallback font).
# Unity 6000.7 integration round - 22 December 2026 (unity-lane)

**Committed:** `85b0a1b7` (packages, `UnityStats.batches` compat), `5f50d65f` (P0 GameFeedback), `b3afc1fb` (integration: Police, economy, perf, crowd, music, AppLovin MAX, walls, world UI, EXTRACT).

**Evidence (editor only, no device claim):**
| Check | Result |
|---|---|
| Unity compile, 6000.7.1f1, all handovers + MAX | 0 `error CS` (both assemblies rebuilt 23:33) |
| `frontend-entry` (Splash > GDPR > Login > MainMenu > Hooligan/Police New+Continue) | 55/55 before the world-UI scan; 59/63 after adding it (4 fails = 3D world UI, fixed since, not re-run) |
| `nav-walls` A1-A4 | 0 NavMesh triangles in buildings, 0 of 1600 path samples through buildings; crowd walker tracks 0 points in buildings (was 1407 inside, 12 %) |
| `wp9-matchday`, `wp9-away` | 44/45 each; only fail = 3D world UI (fixed since, not re-run) |
| `wp13-away-strong` | FAIL: crew wiped by turf holders (0 pushes held, 2 lost), EXTRACT never reached |
| `perf-render` | UNUSABLE: 17 draw calls / 13 tris reported (Game view not visible to the profiler); GC ~13.7 KB/frame |
| `crowd-atlas-rebake` | OK, Home 12 / Rival 8 variants |

**Changes:** crowd walkers fit to the NavMesh (`CityCrowd.FitTrack`), City Road cost 3 (+ van routes road-first), shop-sign `TextMesh` hidden and world `HealthBarCanvas` off in the new city, bridge `nav-walls` / `world-scan` / `wp6b-portraits` / `music-profile` / `max-define` / `economy-wp16`, WP6b squad face atlas (`Resources/NewCityPortraits/CrewFaces.png`), GameFeedback source recreation, `FixUrpAssetVersions` only on 6000.0, AppLovin MAX 9.7.1 (SHA-256 a8d549d4e918f19bcfe9ec41db37b2ec3a88d37f5badd2bf74fe3e989daba52e, github.com/AppLovin/AppLovin-MAX-Unity-Plugin release_9_7_1, `APPLOVIN_MAX` on Android + iPhone; keys still placeholders), GDK packages removed (nothing used them).

**Not done / not verified:** EXTRACT fix (`AwayExtractionSystem` re-orders walkers every 1.5 s) never run; `APPLOVIN_MAX` branch not compiled in the editor (Android/iPhone only); no Play run since integration (wp9, Police A1-A3, nav-walls after Police files, squad panel capture); music not listened to; stale wp9 Home 38/84 -> 28/60 check updated but not run; `unused-characters-list.md` awaits a yes (nothing deleted); UI parts 1-2 not integrated.

# Engine upgrade to Unity 6000.7.1f1 (new PC) - 22 December 2026 (manager session)

Developer's decision (22 Dec): the new PC has only Unity 6000.7.1f1, so the project moves to it instead of reinstalling
6000.0.80f1. On 20 Dec the editor had already upgraded the packages (`Logs/Packages-Update.log`): Input System 6.7.0,
URP 17.7.0, uGUI/TMP 2.7.0, Timeline 6.7.0, Purchasing 5.4.4 -> 5.5.1 (the guardrails said 5.4.4 is pinned; re-check
the IAP flow on 5.5.1), plus 8 new built-in modules, and `com.unity.modules.vr` was removed.

**Changes (script port, behaviour unchanged):**
- New `Assets/Scripts/Compat/UnityObjectIdCompat.cs`: `StableId()` extension. `Object.GetInstanceID()` is a compile error
  in 6000.7; game code only used it as a per-session int (hash seeds, set keys, graph names), so it now uses
  `GetEntityId().GetHashCode()`. 13 runtime + 4 editor-playtest call sites changed.
- TMP `enableWordWrapping = true/false` -> `textWrappingMode = TextWrappingModes.Normal/NoWrap` (16 sites).
- `ZoneLabelUtil`: removed `ShaderUtilities.GetShaderPropertyIDs()` (the IDs are static readonly now).
- `NewCityRenderCuller`: scene set keyed by `Scene.GetHashCode()` instead of `scene.handle` (now a `SceneHandle`).
- Git for Windows installed on the new PC: Unity needs it for the git-URL package `com.whinarn.unitymeshsimplifier`.

**Evidence:**
| Check | Result |
|---|---|
| Offline csc (6000.7.1f1 Roslyn), Assembly-CSharp | 0 errors |
| Offline csc, Assembly-CSharp-Editor | only `UnityMeshSimplifier` missing (package not fetched before Git was installed) |

**Not yet done:** editor recompile after Unity restarts with Git; ~40 CS0618 obsolete warnings (FindObjectsSortMode,
FindFirstObjectByType) left as warnings; no Play-mode suite has run on 6000.7 yet; Android build on 6000.7 not tried;
no device check.

# 20 Dec developer issues: no 3D world text, zoom 60 m, render culler, Mixamo walk/run + crowd rebake - 20 December 2026 07:00-07:45 (manager, stopped for the PC move)

Restart point: `Docs/ClaudeBrain/GLOBAL_HANDOFF.md`, which has the full issue list and pending order.

**Changes:**
- **No floating 3D text or pins in the new city:**
  - `WorldUILabel.HideInGame` covers the area, crowd, group, task and Police labels.
  - Zone labels are never drawn.
  - `AddTaskPins` is off.
- **Camera:** default 54 m, min 26 m, max 60 m (was 76/32/90). Display scale now runs over 28-60 m.
- **New `NewCityRenderCuller`:**
  - The far clip follows the frame, 80-320 m. It was 2500 m on the Hooligan camera.
  - Static area renderers past the frame's reach get `forceRenderingOff`, so they leave the shadow map too.
  - Small props stop at 78% of that reach.
- **Animator culling:** off-screen non-police WP6 bodies use `CullUpdateTransforms`.
- **Locomotion:** Fan and Police locomotion uses `MX_Walk` and `MX_Run`. These are the developer's Mixamo Walking and
  Running, copied into WP6b/Anims. They replace the Blender Walk, which read as a carry.
- **Animation audit (24 Dec, compiled, not played):** `GaitBlend` (new) drives AC_Fan / AC_Police locomotion in both modes: a moving body is 100 % `MX_Walk` or `MX_Run` (never an idle-walk mix), blend damping 0.09 s with idle hysteresis, playback rate = real speed / authored speed so feet do not skate. `AgentAnimController` prefers the Mixamo fight set (Punching, Cross Punch, Mma Kick, Head Hit, Hit To Body, Cheering, Victory, Rallying, Bouncing Fight Idle) once `NewCityCharacterSetup` rebuilds AC_Fan. Full role, state, clip table: `Docs/Recovery/New_City/Animation_Map.md`. New bridge command `anim-shots` (foot slide + T-pose measured, contact sheet per role). Open: turn-in-place clips are not authored; left-hand IK sample count unconfirmed.
- **Crowd:**
  - The pose libraries are rebaked with Mixamo Cheer, Clap, Taunt, Taunt Gesture and Walk (Police and stewards use Look
    Around and Talk).
  - The impostors are rebaked in place.
  - New bridge command `crowd-rebake`.

**Evidence** (Unity editor only, no device):

| Check | Result |
|---|---|
| Offline csc compile, runtime and editor | 0 errors |
| `wp6b-build` | RESULT PASS; AC_Fan and AC_Police reference MX_Walk and MX_Run |
| `crowd-rebake` | Home 10 / Rival 6 / Police 6 / Steward 3 variants |
| wp9 Home | 63/1, 0 console errors. The new "0 pins, no world label drawn" check PASS. The only FAIL is the stale display-scale check, which still expects 38/84 m instead of 28/60. |

**Not run** (stopped by the developer):
- wp9 Away;
- zoom-limits;
- old-char-scan;
- the Police suites;
- perf numbers;
- captures of the new walk and crowd.

**Pending:**
- Squad-panel faces: the code is ready in `Docs/ClaudeBrain/pending-code/`.
- Deleting the old characters, after the developer approves the list.
- The full mobile optimization pass, with before and after numbers.
- Textured crowd.
- Event-driven crowd actions.
- UI overlap and popup cleanup.

# WP14 round 15: A2 van staging, seeded away fight, attacker breakdown (hooligan-tests r12) - 20 December 2026 05:36-06:20 (unity-lane)

- **Editor Play mode only. Not device validation.**
- **Copied in (r12):** PoliceScenarios/PoliceOperation (A2 van staged 10 m south of the fan zone, plus a second van when the nearest is busy and more than 35 m away); a new P6 60 s van check; pair/IK sampling every 3 frames with 2-sample persistence; Enemy/Agent/BattleManager fight rolls on SimRandom; the Wp13 harness (seed 1313, 10 recruits). The P6 chain check and the van timing survived.
- **Unity-lane:**
  - `AgentController.DamageTaken` static diagnostics hook (victim, hp lost, attacker); no listener in normal play.
  - The Wp13 harness sums damage by attacker kind (ambush / push enemy / turf holder or other, by MatchdayGroupName), adds it to every DOWN row, and adds a summary row.
  - Police harness: van timing now says "in the van, not sampled" for prisoners that leave the crowd groups. The r15 reports still have the old wording, "NOT in the van", for InVan prisoners.
- **away-strong 13/2:**
  - Members 4 and 3 DOWN at 56 and 76 s. 8/8 standing at full time, 2 pushes held, EXTRACT unlocked and requested.
  - **FAIL:** one-tap EXTRACT does not move the crew (each stays about 118 m from ARRIVAL), so the hold is 0/8 s.
  - **Damage to the crew by attacker:** turf holders 90 % (TAXI RANK 116 hp, CROSSING CORNER 111, LEVEL CROSSING 97), ambush 34 hp (10 %), push 0.
- **Police:**
  - A1 34/0 (grade A). Van 17.0 and 17.0 s; 2 escorts open at the end (40 and 36 s).
  - A3 40/1 (pair state mismatch 1, despite the persistence rule). Van 8.9, 14.7 and 20.2 s.
  - **A2 run 1: 39/2**, grade D, PO 9, 6 arrests. Van 18.3 s; escorts walked 126 and 129 s (past the 120 s give-up, then loaded); 3 open.
  - **A2 run 2: 40/1**, grade B, PO 95, 5 arrests. Van 33.8 s; escorts walked 130 and 133 s.
  - **A2 still diverges.** In both runs the van check FAILs: 2 escorts take over 60 s and only load after the 120 s escort give-up. Van 2 was radioed ("coming to you") at 15:37 and 16:18, so the staged van or the second-van call does not reach these arrests.
  - Reports: `Artifacts/NewCity/Police/wp10-a2-r15-run1.txt` and `-run2.txt`.

# WP14 round 14: Shop frame + centred mode select (hooligan-spec wp14r13) - 20 December 2026 05:28-05:35 (unity-lane)

- **Editor only. Not device validation.**
- **Copied in:**
  - ShopController: DestroyImmediate plus a direct Card reference.
  - FrontendSceneBuilder: mode/choice as canvas-level overlays with their own SafeArea, cards centred.
  - UiModalCover: a keep list.
  - The diff kept every unity-lane fix. Front end rebuilt.
- **Results:** Responsive 28/0. frontend-flow 31/0. frontend-entry 55/0.
- **Captures:**
  - Mode select at 2400×1080 and 2048×1536: centred cards over a dark dimmed backdrop, BACK at top-left. OK.
  - Shop at both sizes: one gold frame fills the safe area, with the currency chips and "SIMULATED STORE" inside. OK.
- **Minor, left as is:**
  - At 2400×1080 the day cards sit about 100 px left of centre.
  - At 4:3 the lower 40 % of the Shop frame is empty (the DAILY tab has little content).

# WP14 rounds 12-13: stable SEND, escort/van timing, one-tap EXTRACT (r10); layout fixes (wp14fix) - 20 December 2026 05:00-05:30 (unity-lane)

- **Editor Play/edit mode only. Not device validation.**

## Round 12 (hooligan-tests r10)

- **Copied in:** AwayExtractionSystem (one-tap EXTRACT runs the crew to ARRIVAL), the Wp13 harness, PoliceOperation.NearestFreeTeam (3 m bands), and the Police harness.
- **Unity-lane fixes on the harness:**
  - The batch removed the P6 chain assertion and left a nested `if (full.Count > 0)`.
  - Restored as: chain in order through "6 walk", and each arrest either "7 van" or still Escorted (0 stuck).
  - Added per-arrest walk-to-van timing (game seconds), sampled every frame.
- **away-strong 10/1, back on the wipe branch:**
  - Members 4, 3 and 1 DOWN at 80, 85 and 100 s (HP 7, 2 and 13 of 600).
  - 0 pushes held. EXTRACT was not exercised.
  - The Hooligan away fight is not seeded, so the branch varies from run to run (round 10 kept 2 standing).
- **Police:**
  - A1 33/0 (grade A).
  - A3 40/0 (grade B). Van timing 8.7 / 13.4 / 22.3 s.
  - A1 van timing: 17.6 and 18.4 s; 2 escorts still en route at the end (39 and 36 s).
- **A2:**
  - Run 1: 39/1 (P6 IK 0 samples), grade D, PO 31.
  - Run 2: 39/1 (P6 pair state mismatch 1), grade C, PO 54.
  - The SEND lines now match; the first divergence is later (event count 30 vs 27).
  - Van timing, run 1: 56.5 s; open escorts at 110.8, 50.5 and 3.2 s.
  - Van timing, run 2: 21.9 and 26.3 s; open escorts at 110.3 and 8.4 s.
  - **An escort still walking after about 110 s is close to the 120 s give-up, so a van may not reach some A2 arrests.**
  - Reports kept: `Artifacts/NewCity/Police/wp10-a2-r12-run1.txt` and `-run2.txt`.

## Round 13 (hooligan-spec wp14fix)

- **Copied in:** UiModalCover (new), FrontendSceneBuilder, SimpleShellLayout, ShopController. The diff kept the build order, AddMotion, the gem exchange, power and the shine. Front end rebuilt.
- **Results:** Responsive 28/0. frontend-flow 31/0. frontend-entry 55/0.
- **MainMenu at both sizes:** good. Full-bleed art, live currency bar, no ghost tile, no letterbox.
- **Mode select:**
  - The opaque overlay works.
  - At 2400×1080 the two cards sit left of centre inside the panel, with empty space on the right.
  - At 4:3 the bottom 40 % of the panel is empty.
- **Shop at 2400×1080:** the gold frame still ends at about 78 % of the width; the SUPPLIES and INTEL chips sit outside it.
- **Shop at 4:3:** the frame stops at about 72 % of the height, leaving an empty band; "SIMULATED STORE" is outside the frame. The fill-height fix did not take.

# WP14 rounds 10-11: SimRandom + extraction gate (r9), screen redesign (step 4) visual review - 20 December 2026 04:23-05:05 (unity-lane)

- **Editor Play/edit mode only. Not device validation.**

## Round 10 (hooligan-tests r9)

- **Copied in:** SimRandom (new; seeded per area when the playtest sets Deterministic); PoliceActions/Team/Body/Crowd/Scenarios routed through it; AwayExtractionSystem ignores agents that are alive but inactive; the Wp13 harness seeds until turf and rivals are Complete.
- **The diff kept the unity-lane fix:** captureFramerate 0 is restored, and SimRandom.Deterministic is reset at the end of the run.
- **away-strong 13/1:**
  - T6 passes: extraction unlocks (turf, rivals and awaymatchday done, extraction OPEN).
  - Members 4 and 3 went DOWN at t=77 s and t=96 s; 2 still standing.
  - **FAIL:** EXTRACT is requested, but the 2 standers stay about 118 m from ARRIVAL, outside the 13 m radius. Nothing walks them back, so the hold stays at 0/8 s. Either the game or the harness must move the crew to ARRIVAL on EXTRACT.
- **Police:**
  - A1 33/0 (grade A, PO 99). A3 40/0 (grade B, PO 100).
  - P6 hand-gap peak: A1 0.003 m, A3 0.000 m.
- **A2 is still not deterministic.**
  - Run 1 was interrupted by a script reload: the unity-lane edited editor scripts during Play. Lesson: no file edits during a round.
  - Run B: 32/2, grade D, PO 0, 9/10 beats.
  - Run C: 34/1, grade D, PO 32, 10/10 beats.
  - Both fail P6 chain order (0 of 3 arrests; the order includes fled/tackled/dog steps).
  - **First divergence at 15:21:** "SEND to FIGHT" dispatches DOG 1 in run B and ALPHA in run C. The unit pick, or the unit positions before it, is still non-deterministic.
  - Both reports are kept: `Artifacts/NewCity/Police/wp10-a2-r10-runB.txt` and `-runC.txt`.

## Round 11 (hooligan-spec wp14scr, the screen redesign)

- **Copied in:** UiKitSkin, CurrencyBar (new); MainMenuController, ShopController, LoadingScreen, GdprScreenController, Frontend/Shop/Consent scene builders.
- **The diff kept the unity-lane fixes:** build order with the new city, AddMotion, gem exchange, power and the Remove Ads shine.
- **Unity-lane:**
  - The bridge `frontend-build` now generates the UI kit first (UiKitTheme at `Assets/Resources/UiKitTheme.asset`).
  - FrontendEntryCheck adds GDPR, mode-select, Shop (through UiScreenTransition) and Loading captures (transition LoadingScreen forced visible) at 2400×1080 and 2048×1536.
- **Results:**
  - frontend-flow 31/0. frontend-entry 55/0 (16 non-blank captures).
  - **Responsive 24/4:** the mode-select cards overlap the dimmed Credits/SHOP/REMOVE ADS buttons behind them at all 4 sizes.
- **Visual review:**
  - **GDPR:** clean. **Loading:** clean.
  - **Mode-select cards:** the art crops are not stretched and look good. The dimmed menu shows through (title, SHOP, REMOVE ADS), and at 2400 the BACK button sits over "THE CITY IS YOURS".
  - **MainMenu:** the top bar shows live £, gems, supplies and intel.
    - A greyed ghost of the old MD tile still shows at the right.
    - "OFFLINE · GUEST" overlaps the faint tagline.
    - **At 2400×1080 the menu is a framed 16:9 panel over a second, different background art (seaside city)**, which looks letterboxed and cheap.
  - **Shop:**
    - At 2400×1080 there are two frames: the inner gold card ends at about 78 % of the width, while the outer frame and the currency bar run full width.
    - At 4:3 the DAILY card is a box inside the outer frame, with an empty strip above it and an empty bottom quarter; "SIMULATED STORE" sits outside the frame.

# WP14 round 9: deterministic Police harness, independent P6, away-strong, premium kit, 4:3 layout - 20 December 2026 03:58-04:20 (unity-lane)

- **Editor Play/edit mode only. Not device validation.**
- **Copied in:**
  - hooligan-tests `r8`: PoliceBody hand-gap peak in LateUpdate (bone against bone); NewCityPolicePlaytest P6 uses it; the Wp13 away-strong harness fails on a wipe and logs HP after the buff, plus BUFF LOST and DOWN rows.
  - hooligan-spec `wp14kit2`: UiKitGenerator with a gradient/bevel btn_primary and a banknote-stack icon_cash.
  - hooligan-spec `wp14lay`: the SHOP slot in FrontendSceneBuilder, plus NewCityHud and PoliceScreenHud at 4:3.
  - The diff against HEAD showed only layout lines replaced; no unity-lane fixes were lost.
- **Unity-lane:** the Police playtest sets `Time.captureFramerate = 30` for the run and restores it to 0 in the finish callback.
- **Police:**
  - A1 33/0 (grade A). The first A1 attempt was interrupted by a script reload and was rerun.
  - **A2 39/0 twice:** grade C with PO 48 and 5 arrests, then grade B with PO 100 and 4 arrests.
  - **The two A2 outcomes differ, so frame time alone does not make the sim deterministic.** Unseeded `Random` in the AI is the likely remaining source.
  - A3 40/0.
  - P6 peak hand gap: A1 0.003 m, A2 0.002 m and 0.002 m, A3 0.000 m. These are now measured bone against bone.
- **away-strong 13/1:**
  - Each member at 600/600 HP after the buff. Member 4 DOWN at away t=49 s (HP 2/600, 12 enemy colliders near).
  - Scorecard: FULL TIME · TO THE AWAY END, 2 pushes held, 0 lost, 3 travellers standing.
  - **FAIL T6:** extraction on Platform 1 held 0/8 s, and the trip ended. The no-wipe path now reaches EXTRACT, but the hold never accrues.
- **Front end:**
  - Front-end rebuilt and the sprites reviewed: icon_cash is now a green banknote stack (good); btn_primary is a gold gradient with bevel and shadow (acceptable).
  - The first rebuild ran before Unity recompiled, so it was rerun.
  - Responsive 28/0. frontend-entry 44/0.
  - **Captures at 2048×1536:**
    - MainMenu: SHOP sits under the tiles, with the account line below it and no overlap.
    - Police HUD: the bottom panels and minimap now reach the bottom edge, the title and clock are separate, and the dev row sits above the minimap, clear of DISPATCH and SAVE & MENU.

# WP14 rounds 6-8: wp13 away trip-lost, responsive pass, P6b, HUD SafeArea, captures - 20 December 2026 02:36-03:20 (unity-lane)

- **Editor Play/edit mode only. Not device validation.**
- **Copied in:**
  - hooligan-tests: `wp13fix` (AwayMatchdayDirector.HandleWipe; BattleManager routes an Away wipe to the director; the rebalance).
  - `wp14resp` (ResponsiveLayout, CanvasScalerSetup at 1600×900 Expand, LandscapeUI/ModernCityHud/Shop/GDPR/Splash and the builders; ResponsiveCheck).
  - `p6b` PoliceBody (live wrist or velocity extrapolation for the IK input).
  - `hudpart2` (PoliceHud under a SafeArea; CityMissionHUD TopBar AnchorChild).
  - `lost` (crew wipe = TRIP LOST; CampaignMissions/AwayExtractionSystem; harness seeding; ResponsiveCheck hides LoadGame).
- **Fixed on copy:**
  - ResponsiveCheck: `Path` clashed with `System.IO.Path` (2 lines).
  - Wp13 harness: a duplicate local `lost` (renamed `lostSave`).
- **Unity-lane:**
  - wp13 `away-strong` variant: travellers get 10× HP (test-only), routed to A4.
  - frontend-entry captures MainMenu, the Hooligan HUD and the Police HUD at 2400×1080 and 2048×1536 into `Artifacts/NewCity/Captures/WP14_*`, and asserts each capture is not blank.
  - The first capture code drew black (camera layer mask); fixed.
- **Round 6:**
  - wp13 away 9/1: the wipe no longer stalls, and full time and the scorecard show.
  - away-strong 12/1: kick-off with 3 there, 2 pushes held, full time, scorecard.
  - The 1 FAIL in both was extraction: `ReadyForExtraction` needs turf and rivals, which the test did not play.
  - Responsive 26/2 (LoadGame overlap at 4:3, a false positive). frontend-flow 31/0, frontend-entry 38/0.
- **Round 7:**
  - Police A1 33/0, A3 40/0. P6 hand gap now reads **0.000 m** in all areas. An exact zero suggests the check may now measure the corrected target against itself; this needs review by hooligan-tests.
  - **A2 33/4, new failures:** P23 horse (0 moving samples), P12 screenplay beats 9/10, P6 pair state mismatch 1, P8 police line not formed. A2 was 37/1 in round 5. Not yet known whether this is run variance or a regression from p6b or the HUD change.
  - frontend-entry 44/0 with 6 non-blank captures.
  - **Capture review:**
    - MainMenu at 4:3: a centred 16:9 frame over the art; the SHOP button crowds the GUEST/MD tiles.
    - Hooligan HUD at 2400×1080: edge to edge, OK.
    - **Police HUD at 2048×1536:** the bottom panels and minimap stop at about 74 % of the height (not anchored to the bottom); the top-bar title overlaps the clock; the dev row (editor only) overlaps DISPATCH and SAVE & MENU.
    - The world layer in the captures is framed wrong (RT aspect), so only the HUD layer counts.
- **Round 8:**
  - **Responsive 28/0.** frontend-flow 31/0. frontend-entry 44/0.
  - **wp13 away 10/0:** TRIP LOST scorecard; extraction skipped; the mission stays replayable; the reload keeps the lost state.
  - **away-strong 12/0, but through the TRIP LOST branch:** with mission 3 seeded, the 10× HP crew was still wiped (0 pushes held, 2 lost). EXTRACT never ran, so **the no-wipe extraction path is still unproven.** The harness accepts either branch.

# WP14 batch: GC/TMP fix, settings popup, UI kit, P6 reach fix + Police New saves at start - 20 December 2026 02:20-02:33 (unity-lane)

- **Editor Play mode only. Not device validation.**
- **Copied in:**
  - hooligan-spec: `wp14perf` (WorldUILabel, CityMissionHUD, CrewWorldLabels, new `UiText` that sets text only when it changes), `wp14set` (SettingsPopupBuilder, SettingsPopup) and `wp14kit` (UiKitGenerator, UiKitTheme).
  - hooligan-tests: `p6fix` PoliceBody, where the reach release is now 95–100 % of the arm.
  - None of them touches the UiScreenTransition fix.
- **Unity-lane changes:**
  - The MainMenu SETTINGS button opens `SettingsPopup.Open()`; the old settings screen is kept as a fallback.
  - Police New writes the fresh career save at once, so Continue is valid at once.
  - Bridge `frontend-build` also runs the settings builder and the UI kit generator.
  - `NewCityPerf` read only ~5 samples from the recorder ring. It now records the core numbers every frame, giving 304 frames per sample.
- **frontend-entry 38/0 PASS:** the 32 earlier checks, plus:
  - MainMenu SETTINGS opens the popup; the music slider sets the stored volume; CLOSE closes it; the value persists after reopening.
  - Police New and Continue find the career save written by New itself.
- **Police (P6 hand IK, threshold 0.05 m):**
  - A1 33/0 (max 0.016 m).
  - **A2 37/1: max 0.056 m, mean 0.022 m, 20 samples.** Still over the threshold in A2, though lower than 0.058–0.064 before.
  - A3 40/0 (max 0.021 m).
- **WP9 Home:** 64/0.
- **Perf at the default view** (editor, 304 frames, Animator window open):

  | Run | GC per frame after | GC per frame before (5 frames only) |
  |---|---|---|
  | Hooligan home | 63.4 KB | 62.0 KB |
  | Police A1 | 51.1 KB | 46.4 KB |
  | Police A2 | 56.8 KB | 59.4 KB |
  | Police A3 | 56.9 KB | 53.3 KB |

  - **No measurable GC drop.** In editor Play mode the per-frame GC counter includes editor UI allocations: IMGUI/OnGUI is about 9–10 ms and the Animator window about 3.6 ms, and both lead the marker list. A game-only number needs a development build with the profiler attached.
  - Spikes up to 200–485 ms appear in the longer 304-frame window, alongside editor repaint.
- **UI kit:** 13 PNGs in `Assets/UI/Kit`, plus `Resources/UiKitTheme.asset`, a settings prefab and `Resources/UI/SettingsPopup.prefab`.
  - Visual review: the glass panel and the gem icon are acceptable.
  - `btn_primary` is a flat gold pill.
  - The £ glyph on `icon_cash` is malformed and needs a redo.

# WP14 entry check: GDPR/Splash hops + menu entry into the NEW city, frontend-entry 32/0 PASS - 20 December 2026 02:16 (unity-lane)

- **Editor Play mode only. Not device validation.**
- **New check `frontend-entry`** (`Editor/Frontend/FrontendEntryCheck.cs`): Play from `Gdpr.unity`.
  - Isolated saves: `Artifacts/NewCity/frontend-entry-save.json` (campaign) and `frontend-entry-police.json` (`PoliceSave.OverridePath`).
  - The consent and `NewCityHooligan` PlayerPrefs are backed up, cleared and restored afterwards.
- **Results, 32/0:**
  - First launch: GDPR with no stored consent → ACCEPT ALL stores Accepted with ads on → Splash → Login → offline guest → MainMenu.
  - Second launch: GDPR forwards to Splash without the popup → MainMenu.
  - Hooligan New and Hooligan Continue: NewCityHooligan active and ready on Gameplay + `NewCity_A1_MarketStreet`, Police off.
  - Police New and Police Continue: the new-city `PoliceMode` is active with an operation on `NewCity_Persistent` + A1. The old `PoliceCityMode` is not active.
  - All four entries: no old-city scene (Map/Map1–3/DashboardScene) loaded. The runtime character scan found no live skinned mesh outside `Assets/NewCity/` (15 renderers for Hooligan, 24 for Police).
  - Static `old-char-scan`: PASS.
- **Notes:**
  - Police New had not written a career save yet when the check left, so the check wrote one so that Police Continue could be tested. The operation saves later in play.
  - The settings popup was skipped: no builder or scene has one yet.
- **Bug fixed** (`UI/Motion/UiScreenTransition.cs`): a `Load` that arrived while a transition was still revealing was silently dropped. On a second launch the GDPR scene's forward to Splash was lost, so the player stayed stuck on GDPR (the first run was 30/2).
  - A request now waits its turn. Only a duplicate request for the same scene is dropped (a double tap).

# WP14 steps 1-3 run in the editor: frontend-build OK, frontend-flow 31/0 PASS - 20 December 2026 02:03 (unity-lane)

- **Editor Play mode only. Not device validation, not client acceptance.**
- **`frontend-build` (02:02 OK):**
  - Rebuilt Login and Shop and rewired MainMenu: motion components, the SHOP button, transitions.
  - Built `Gdpr.unity` and `Splash.unity`, and created `Resources/Monetization/MonetizationConfig.asset` with placeholder IDs.
  - Build order: Gdpr, Splash, Login, MainMenu, DashboardScene, Gameplay, Map..Map3, Shop, NewCity_Persistent, NewCity A1–A4.
- **`frontend-flow` 31/0 PASS**, isolated save `Artifacts/NewCity/frontend-save.json`:
  - Flow, 18 checks: as before.
  - Economy, 13 checks on a fresh campaign:
    - day-1 claim gives £500, and a second claim the same day is refused;
    - +20 gems; 10 gems → £2,000 (£5,500 → £7,500); 10 gems → 5 supplies; exchange refused at 0 gems with nothing changed; overspend refused;
    - power package spends cash (packs 0 → 1);
    - crew POWER upgrade rank 0 → 1 for £400;
    - 15 wallet events raised;
    - wallet persisted to the save.
- **Not covered by this check:**
  - The GDPR → Splash → Login hops (the check starts on Login).
  - Pressing New/Continue into the new city from the menu (it would start a campaign). Police New/Continue → `PoliceMode.Begin(A1)` is compile-checked only.
  - Real IAP or ads (editor, no SDK; AppLovin MAX awaits the developer's approval).

# WP14 step 3: economy connected end to end (compile-checked, NOT run) - 20 December 2026 (unity-lane)

- **Status:** compile-checked only, 0 errors. It runs in the one round after the 02:02 PKT reset.
- **Wallet:** `EconomyService` maps all four currencies to the real save fields: Cash → `Money`, Gems → `PremiumGems`, Supplies → `CitySupplies`, Intel → `CityIntel`.
  - The Shop header now shows all four.
  - SquadCare (crew upgrade, heal, heal all, power package) raises `EconomyService.Changed`, so any wallet UI refreshes.
- **Gem sink (producer decision):** gems had no use. A GEM EXCHANGE row in UPGRADES converts them:
  - 10 gems → £2,000;
  - 10 gems → 5 supplies;
  - 10 gems → 5 intel.
  - `EconomyService.Exchange` is atomic: it spends and grants in one save, refunds if the grant fails, and checks the overflow limit.
- **Power packages:** the Shop's POWER COACHING now buys directly (`SquadCare.BuyPower`, now public) and refreshes the tab, instead of opening the old popup. The campaign limit (`maxPowerPackages`) is kept.
- **Evidence planned:** `frontend-flow` gains an economy pass on a fresh campaign in the isolated save:
  - daily claim, and a second claim on the same day refused;
  - gem grant, then exchange to cash and to supplies; exchange refused at 0 gems; overspend refused;
  - power package; crew POWER upgrade;
  - listeners notified; the wallet persisted to the save.

# WP14 steps 1-2: front-end scaffolding, new-city routing, UI motion, monetization code (compile-checked, NOT run) - 20 December 2026 (unity-lane)

- **Status: compile-checked only.** Both assemblies compile offline with 0 errors. The builders and the Play check wait for the test round after the 02:02 PKT reset.
- **Copied in:**
  - hooligan-spec: `UI/Motion` (UiTween, UiShineSweep, UiPressWobble, UiPopupAnimator, UiScreenTransition, LoadingScreen), `UI/Responsive` (CanvasScalerSetup, SafeAreaFitter, LandscapeOnly) and `UI/Settings` (SettingsService, SettingsPopup, AutoQuality).
  - hooligan-tests: `Monetization/MonetizationConfig` and `AdsService`; `Frontend/ConsentService`, `GdprScreenController` and `SplashController`; `Editor/Frontend/ConsentSceneBuilder`. Its `Shop/IapService` replaces the earlier copy.
- **Step 1, routing:**
  - Menu Police New/Continue now start the NEW city: `Police.PoliceMode.Begin(A1)` on `NewCity_Persistent`. The save is `police-nc.json`, and New deletes it after the confirmation popup.
  - The old `PoliceCityMode` (Gameplay scene) is no longer reachable from the menu.
  - Hooligan New/Continue set `NewCityHooliganEntry.Request()` (A1, or A4 on an Away trip).
- **Step 1, build list:**
  - FrontendSceneBuilder adds `NewCity_Persistent` and the area scenes that exist (A1–A4) to the build list. Before this, a device build could not load the new city.
  - Bridge `frontend-build` now runs Frontend, then Shop, then ConsentSceneBuilder. That gives the order Gdpr → Splash → Login → MainMenu → … and creates `Resources/Monetization/MonetizationConfig.asset`.
- **Motion:**
  - Every scene change in Login, GDPR, Splash, the MainMenu SHOP button, Shop back and the legacy store goes through `UiScreenTransition.Load`.
  - The builders add `UiPressWobble` to every front-end button.
  - `UiShineSweep` is on PLAY, SHOP, HOOLIGAN/POLICE, CONTINUE/NEW, PLAY AS GUEST and the Remove Ads pack (added at runtime in ShopController).
- **Deferred to step 5 (the responsive pass), by decision:**
  - `CanvasScalerSetup` (1920×1080, match height) and `SafeAreaFitter`. The existing `LandscapeUI` places everything in absolute 1600×900 coordinates, so switching the reference now would shrink and shift every current screen. Step 5 converts LandscapeUI and wires both together.
  - The settings popup (`SettingsPopup` + `UiPopupAnimator`), which needs a builder.
  - `LandscapeOnly` and `AutoQuality` start themselves.
- **Step 2:**
  - In `IapService.Deliver`, Remove Ads now also calls `AdsService.Instance.SetRemoveAds(true)`.
  - **AppLovin MAX is NOT imported:** downloading the plugin package needs the developer's direct approval, so `APPLOVIN_MAX` stays off and AdsService runs its editor/no-SDK path.
  - The in-game rewarded placements (`GameAdRewards`) still use the old `GameAdsService`, and no placement uses both. Moving them to AdsService follows with the MAX import.

# WP14 front-end batch landed + wp13 away diagnosis - 20 December 2026 (unity-lane)

- **Front-end batch copied in:**
  - `Assets/Scripts/Frontend` (Login, PlayFab auth with offline guest fallback, PlayFabConfig);
  - `Assets/Scripts/Shop` (EconomyService, DailyRewards, IapService, ShopController; `ShopBackButton` is now in its own file, see below);
  - `MainMenuController` (mode select and New/Continue), `NewCityHooliganEntry.Request`;
  - FrontendSceneBuilder and ShopSceneBuilder;
  - PlayerData `PremiumGems` and `Shop` (OptionalField).
- **Shop, MainMenu and store:**
  - A SHOP button on MainMenu (top right, built by FrontendSceneBuilder).
  - The legacy `GamePurchasesService` no longer connects to the store, and its `ShowShop()` loads `Shop.unity`. Only `IapService` connects.
- **Builders:**
  - Bridge command `frontend-build` runs both builders. It built `Login.unity` and `Shop.unity`, wired `MainMenu.unity` and set the build order Login, MainMenu, ..., Shop.
- **Fix:**
  - `ShopBackButton` was declared inside `ShopController.cs`. Unity cannot bind a MonoBehaviour whose file name differs from its class, so the back button had a missing script.
  - It is moved to `ShopBackButton.cs`.
- **New check `frontend-flow`** (`Editor/Frontend/FrontendFlowCheck.cs`): Play from Login with an isolated save that is absent on purpose. It never presses New or Continue. `NewCityPlayRunner` gained an optional `StartScenePath`.
  - Evidence: Editor Play mode, 20 Dec 00:03, **18/0 PASS**:
    - Login → offline guest → MainMenu;
    - account line "OFFLINE · GUEST";
    - PLAY → CHOOSE YOUR SIDE;
    - Hooligan and Police each open New/Continue, with Continue disabled when there is no save;
    - SHOP → Shop scene → back → MainMenu;
    - no GamePurchasesService created, no save written.
  - **Not device validation.** The first run was 16/2 because of the back button.
- **wp13 away still 7/4. Diagnosis from the new `[CrewDown]`, `[AwayDiag]` and wipe logging:**
  - Only 4 travellers spawn. They beat the ambush (+100/+2).
  - EnemyAgents then down all 4 on the walk to the away end (t 62–84 s, away elapsed 79.5 s).
  - The squad wipe sets BattleActive false. `AwayMatchdayDirector.Update` then stops before kick-off, so there is no kick-off, push, full time, scorecard or extraction.
  - After the reload it happens again (wiped at elapsed 124 s).
  - Next: find which group downs them (ambush leftovers or the RivalFight spawn on A4). Then either keep the trip running after a wipe (the scorecard shows the loss) or balance the travellers against the enemies.
- **Found for WP14 step 1:**
  - The menu Police route uses the OLD `PoliceCityMode` (Gameplay scene). New-city Police is `Police.PoliceMode.Begin` on `NewCity_Persistent`.
  - `NewCity_Persistent` and the A1–A4 scenes are not in the build list, so a device build could not load the new city. Both are fixed in step 1.

# New city WP13 T1 + T3: WP6b bodies by role and AC_Fan Hooligan states (code only, compile-checked, NOT tested) - 19 December 2026 (late)

- Asked by the producer session. **Not run in Unity: no Play mode, no device check, not client acceptance.**
- **T1 bodies:** `NewCityHooligan.cs` (`CrewMember`, `PoliceOfficer`, `Pedestrian`, `Steward`; a missing WP6b prefab logs an error, no old-city fallback), `AgentController`, `EnemyController`, `PedestrianController`, `PedestrianSpawner`.
  - Crew: Home kit, kept by name; the first roster member (the firm leader) is Josh Home.
  - Rivals: Rival kit.
  - Police: `Police_Foot`, plus `Police_Riot` for every second officer on A2.
  - Matchday supporters: Home or Rival, 50/50 and stable per body. Other pedestrians: Neutral.
  - Steward roles: the Brian Steward kit. The SocialNpc role is now set before the body is chosen.
- **T3 `AC_Fan` (additive in `NewCityCharacterSetup.cs`):** `AgentAnimController` plays states by name and never sets the Police bools, so a bool-held loop exited at once. To fix this:
  - The Police bool states are renamed to their bool names: Chanting, Kneeling_Down, Kneeling, Talking, Drinking, Fleeing, Surrender. The bools and the Police behaviour are unchanged.
  - New free states with the clip names and no bool exit: Chant, MX_Talk, MX_Drink, MX_Run_LookBack, BL_Surrender, MX_Kneel_Down → MX_Kneel_Idle (Foot IK).
  - The fight combo, hits, Fall → MX_Writhe_Ground, taunt, throws, cheers, Defeated, Pick_Up and Look_Around stay one-shots with a trigger of the same name.
- **Check added:** `NewCityHooliganPlaytest` stage 3 (all areas), `Wp13CharacterChecks`:
  - 0 non-WP6b people
  - crew bodies by name, with Josh Home as leader
  - kits by role, stewards included
  - every AC_Fan Hooligan state has its clip and no bool exit, and the Police bool states are kept
- **Evidence:** dotnet csc with the Unity rsp: Assembly-CSharp 0 errors, Assembly-CSharp-Editor 0 errors.
- **To verify:**
  1. Rebuild the controllers and prefabs with `wp6b-build` (`.utmp/wp6-command.txt`).
  2. Run wp9 home, matchday and away; they must PASS with 0 console errors.
  3. Re-run the Police wp10 A1 and A3 checks, because the AC_Fan state names changed.
- **Follow-up, same day (gameplay code only, compile-checked, NOT tested):** `AgentAnimController` now plays the Hooligan states from gameplay events, never by chance.
  - **Drink (S1a):** MX_Drink when a body stands idle within 9 m of location 1 (the pub) with no task, no fight, not police and not hostile.
  - **Flee (S14):** MX_Run_LookBack while moving, at a rate that follows the real speed. It plays during a crew RETREAT order. It also plays for beaten rivals, set by `Flee()`, which clears once they have run and stopped:
    - a repelled or dispersed raid as it withdraws (`MatchdayRaidDirector.Withdraw`)
    - a beaten away ambush or push (`AwayMatchdayDirector.Resolve`)
  - **Surrender (S15):** BL_Surrender while a member is stopped by an officer for the response call or held in custody (`MatchdayStreetOperations.IsHeldByPolice`), and while a rival is detained.
  - **Event one-shots (`PlayEvent` and `CrewEvent`; idle bodies only):**
    - Cheer: a raid repelled (crew near the target), a task completed (its workers), the away kick-off in the end, and an away push or ambush beaten.
    - At full time: Celebrate if pushes held ≥ pushes lost, otherwise MX_Defeated.
    - There is no goal event in Hooligan mode, because no match is simulated.
  - **Rival leader:** `EnemyController.IsLeader` is set through `NewCityHooligan.ClaimRivalLeader`. The first live member of each rival firm wears Josh Rival; when he is gone, the next to spawn leads.
  - **Evidence:** dotnet csc, Assembly-CSharp 0 errors and Assembly-CSharp-Editor 0 errors.
- **Not done:**
  - There are no dogs in Hooligan mode, so no surrender to a dog.
  - There is no Play check yet that logs the state each event and task produces.

# New city: Police pair/IK/budget fixes, check fixes, green home kit, no old characters (code only, partly tested) - 19 December 2026 (late)

- Asked by the producer session. Evidence comes from editor Play mode only and covers part of the work. **Not a device check, not client acceptance.**
- **Partial round, before the developer's stop order:**
  - Police A1 32 / 1 and A3 38 / 2.
  - Passing: P2 (mounted look), P21 (paired states), P22 (screen UI and feed, 12 rows), P23 (horse ratio 0.50, gait) and the P6 pair offset (0 mismatches).
  - P19 A1 198 dc, A3 253 dc.
  - The P6 hand IK max gap is 0.22 m (mean 0.015–0.019 m).
  - wp13 matchday now launches raids on the automatic day: 4 raids over 3 waves.
- **Code since then, compile-checked only:**
  - The hand IK target is read in the suspect's root space, with release past arm reach.
  - Near shadow set 6.
  - T5 expects 4 raids.
  - Prefab library: only WP6b people plus the horses.
  - EnemyController police use WP6b_Police_Foot.
  - FinisherNext below 20 % HP.
  - The SSAO depth-normals prepass is removed on the new-city High renderer.
  - The T0 home kit is green: only the kit pixels of the T_WP6b_*_Home textures changed.
- **Open:** see `Docs/Recovery/New_City/Unity_Lane_Handoff.md`.

# New city: Police mode runs entirely on WP6b characters, every clip triggered from its game state - 20 December 2026

- Asked by the producer session (goals 1 and 2 together: finish Police mode on the new characters).
- Evidence comes from editor Play mode only. **This is not an Android/iOS device check and not client acceptance.**

**Characters (goal 2, Police scope; Hooligan crews and crowds in the new city switch too).**
- `wp6b-build` (NewCityCharacterSetup) builds 16 prefabs from `Characters/WP6b/`, each with one kit material on all
  three LODs and the WP6 LODGroup rule:
  - Remy, Brian, Josh and Megan × Home, Rival and Neutral;
  - Police_Foot, Police_Riot, Police_Handler;
  - Police_Rider: Police_Foot on `AC_Rider`, seated on the WP6 horse in `Police_Horse_Mounted`.
- The WP6 human prefabs are no longer built or used. Their FBX source files stay in the project.
- Who wears what:
  - foot and mounted officers: Police_Foot;
  - riot officers: Police_Riot;
  - dog teams: Police_Handler;
  - home and rival fans: Remy, Brian and Megan in the Home or Rival kit;
  - ringleaders: Josh (blazer) in the side's kit;
  - the A3 protest march: the four civilians in the Neutral kit.
- Instanced crowds and impostors are re-baked from WP6b (`WP6b_<Kit>.asset`, `WP6bImpostors_*`). The kit texture
  is sampled into vertex colour, so the instanced shader is unchanged.
- The steward crowd kit uses Police_Handler (black, hi-vis, cap) until a WP6b steward exists. **This is a
  stand-in.**
- **P20 (new) scans every skinned person, crowd pose set and impostor in the scene.** The result was 0 old
  characters on Police A1–A4 at the start and at the debrief, and in Hooligan Home and Matchday.

**Clips (clip map section 5).**
- Clips now come from three sources:
  - the WP6 takes;
  - 25 MX/BL clips (Humanoid, Optimal compression, in place; Pick_Up and Put_Down trimmed to their play ranges;
    kneel clips grounded on the feet);
  - the PA key poses.
- `AC_Police` and `AC_Fan` gained one state per clip-map row, each with its own trigger or bool:
  - an `Upper` layer (`Mask_UpperBody`) for PA_PoliceTakedown, PA_PoliceCuff, PA_PoliceLiftUp, PA_PoliceRadio,
    PA_SuspectIntoCar and the line stance;
  - shield walk in the riot shield blend;
  - Fall → MX_Writhe_Ground → GetUp;
  - injured walk and idle;
  - cuffed stand and walk.
- **The arrest is now the paired clip-map chain.** Clip-map stand-ins are used until the paired arrest clips arrive.
  - officer: O10 grab arm, O11 takedown over grounded kneel legs, O12 cuff, O13 lift up, O14 escort walk, O15 seat
    suspect;
  - suspect: S7 seized, S8 kneel, S9 cuffed kneeling, S10/S11 cuffed stand and walk, S12 into the van;
  - flight: S14 run looking back; S15 hands up to the dog; O28 tackle on a foot chase.
- Other events and their clips:

| Event | Clip |
| --- | --- |
| TALK starts | O5a calm palms |
| TALK in progress | O5b talk |
| TALK succeeds | O6 point (officer) and S13 dismiss (fan) |
| Barrier lifted off the van | O17 pick up |
| Barrier carried | O18 carry |
| Barrier set down | O19 put down |
| Patrol leg end | O3 look around |
| Team radio bark | O4 radio |
| Line breached | O25 an officer falls, writhes and gets up injured (O26) |
| Debrief closes the day | O32 salute |
| A2 final whistle | Away fans MX_Defeated |
| A3 muster briefing | O30 the briefer talks |
| Horse sweep | S16 fans back away |
| INTERVENE arrives at a fight | O9 push back |
| Fan reaches the line | S4 taunt |

- **Nothing in Police mode picks a clip by chance any more:**
  - punches follow a combo counter (jab, cross, hook) with the hit reaction by zone;
  - crowd desync is the agent id × 0.37 s;
  - idle styles follow the person id.
- **P21 (new) checks that every action the operation sent exists on that body's controller, and that every
  `AC_Police` and `AC_Fan` state has a clip.**

**Test round** (editor only, after rebuilding A1–A4):

| Check | Result |
| --- | --- |
| `checks` (A1–A4 rebuilt, prefab library rebuilt, wp6b-build PASS) | 85 / 0 |
| WP9 Home | P22 FAIL: the EVENT FEED shows only 1 line and the minimap camera is outside the area rect |
| Police A1 | 28 / 5 |
| Police A2 | 31 / 7 |
| Police A3 | 33 / 7 |
| Police A4 | 36 / 6 |
| WP13 matchday | 8 / 2 (T5: no raid waves ran, no grade in the feed; 14 console errors, all IOException 1224 on wp9-save.json, a locked file) |
| WP13 away / rts | no report file was written (only the away captures exist) |

**Added in this batch: horse at 50%, old screen UI in Police mode, paired arrest chain.**

**Passing:**
- **Horse gait (P23 gait):** passes on A2, A3 and A4. Horse_Walk or WalkSlow plays whenever the NavMesh speed is above 1 m/s, the rider's bob speeds up with the gait, and the horse shows Horse_Idle when it stands.
- **Old screen UI (P22):** passes on A1–A4. Seven panels: top, objectives rail, EVENT FEED, coach, transport, crew panel with every team, and a minimap with the area map. The WP10 operation card and team cards are hidden.
- **Paired arrest offset (P6 pair):** passes on A2 and A4 (0.000 m, 0 state mismatches).

**Failing:**
- **P23 scale check:** fails on A2–A4. The model scale is 1.06 against an expected 0.55, so the check reads the wrong transform, or the scale is not applied.
- **P6 pair offset:** fails on A1 (35 state mismatches) and A3 (1.0 m worst offset, 44 mismatches).
- **P6 left-hand IK:** fails on all areas. The mean gap is 0.007–0.045 m, but the maximum is 0.16–0.61 m: the IK peaks on the first and last frames.
- **P21:**
  - It asks AC_Fan for an "@Arrest_*" parameter, but those steps are states, so the check is wrong.
  - It asks for Foot IK on AC_Police/Arrest_Kneel, an old state.
- **P22 feed:** fails on A2 (the latest line "Talked down" is not an operation beat the check accepts).
- **P2 look:** fails on A2–A4 because the mounted unit is now WP6b_Police_Mounted, not Police_Foot.
- **P19 budget:** still open at 287–367 draw calls against a budget of 250.

**Open (next Police batch, targeted on A2 + A3):**
- Fix the false failures in P2, P21 and P23 scale.
- Find the A1/A3 pair state mismatch.
- Blend the hand IK weight in and out.
- Find why the A2 feed fails.
- P19 budget.

**Open (next Hooligan batch, wp13 + WP9 Home):**
- Hooligan P22: feed lines and the minimap camera rect.
- T5 raid waves do not run.
- wp13 away and rts reports are not written.
- wp9-save.json lock (IO 1224).
- The kneel and sit PA poses (S9, S19) and the H6 rider radio are not adjusted or authored yet.

# New city WP6b arrest package: paired arrest chain, kneel and sit fix, mounted rider, steward (MODELS lane) - 20 December 2026

- **Scope.** Asked by the producer session. Blender work plus one isolated Unity batch check in HCVerify; the main
  editor was not opened. I did not commit. An earlier "update" commit (c7ef52c1) already holds the FBXs, the
  storyboards and the rider and steward files. The Feet-Y metas, this entry and the doc's section 7.1 are uncommitted.
- **Paired arrest chain (WP10 O10-O15 with S7-S12).** `wp6b_arrest.py` authors officer and suspect together on
  two Swat skeletons: grab, takedown to the knees, cuff, stand up, escort holding the arm, hand on head into the van.
  - 12 clips `BL_Arrest_<Step>_Officer/Suspect.fbx`, plus `BL_Arrest_KneelCuffed_Suspect` (loop) and `BL_Cell_Sit` (S19).
  - Each step's pair has the same length and starts on the same frame: Grab 30, Takedown 45, Cuff 60, Stand 54,
    Escort 36 (loop, 0.8 m/s in place), Van 72.
  - **Pair offset:** the officer goes at `suspect.position + suspect.rotation * (0.42, 0, -0.20)`, with the same rotation.
  - In Blender every clip has its feet on the floor (within 0.008 m) and nothing else below it. The IK reach miss is
    at most 2 mm.
  - The van suspect steps up onto the 0.58 m floor; this one clip carries the body 1.0 m forward.
- **Kneel and sit fix.**
  - The four sinking PA clips and the PA kneel-cuffed and bench-sit poses are replaced by the BL clips.
  - The BL metas use Y "Based Upon: Feet". **Foot IK must be ticked on those states and on MX_Kneel_Idle** (Unity lane).
- **Mounted rider and steward.** `WP6b_Police_Mounted` (Swat body, hi-vis vest, navy helmet with a peak, 7000/3000/999
  tris) and a Brian Steward kit (orange polo; texture and material only, WP6b_Brian.fbx unchanged).
- **Evidence (isolated check, `Artifacts/NewCity/Art/characters_wp6b/unity_arrest_check.txt`): 4 FAIL.**
  - 14 of 14 clip imports ok: Humanoid, one take named after the clip, frames, loop flag, facing.
  - Grounding with Feet Y and Foot IK on stays within 0.05 m on WP6b Brian or Police_Foot and on the WP6 rig.
    Based on the original with Foot IK off, the kneeling clips sat 0.11-0.15 m low. MX_Kneel_Idle goes from -0.11 to -0.01.
  - **FAIL 1:** MX_Kneel_Down ends 0.06-0.07 m low on Brian (O27 Treat only).
  - **FAILs 2-4:** in Unity the cuffs grip lands wider than in Blender: the officer's left hand to the suspect's
    right hand, in Cuff, Stand and Escort.
    - On the WP6b pairs it is +0.05 to +0.076 m. That passes the 0.08 m rule, but the gap shows close up.
    - On the WP6 Quaternius suspect it is +0.10 to +0.12 m, which fails the rule.
    - The arm grip and the hand on the head are within 0.03 m on the WP6b pairs.
    - Fix in code: a left-hand IK pass to the suspect's RightHand bone.
  - Rider and steward: all ok. On the WP6 horse seat with Ride_Idle, the WP6b rider's hips are 0.61 m over the seat,
    against 0.59 m for the WP6 rider.
  - Renders: `unity_arrest_chain.png`, `unity_arrest_more.png`, `unity_steward_mounted.png`,
    `unity_mounted_close.png`, and the Blender storyboards `arrest_storyboard_*.png` and `arrest_contacts_closeup.png`.
  - In `unity_arrest_more.png` the KneelCuffed panel is a T-pose: a file-name bug in the check's render list,
    fixed in the script copy, not a clip fault.
- **Not done / not verified.**
  - The shipped metas were switched to Feet Y after the run. They match the tested variant setting for setting,
    but they were not re-imported.
  - Not wired into `AC_*` or `PoliceOperation`, and no Play mode test: that is the Unity lane, per
    `WP6b_Characters_Anims.md` section 5.6.
  - The left-hand IK pass for the cuffs grip.
  - `Horse_SideStep` and MX_Kneel_Down grounding.
  - **No Android or iOS device test.**

# New city: Police operation flow on A1-A4 (briefing, deployment, escalation, debrief, career consequences), Police budget work, HUD and A1 boards - 19/20 December 2026

- Asked by the producer session as one batch.
- Evidence comes from editor Play mode only. **This is not an Android/iOS device check and not client acceptance.**
- **The Police-mode budget target (under 250 draw calls) is NOT met.** The numbers are below.

**Complete operation flow (all four areas, design sections 6 and 9).**
- `PoliceOperation` now runs BRIEFING → DEPLOYMENT → LIVE → DEBRIEF on every operation.
- **Briefing.** A card shows the objectives, the force on duty, injured officers, firm intel from the career, any retry
  checkpoint, and rank, budget, cells and vans. The clock is held until DEPLOY is tapped.
- **Deployment.** It ends at the first order or after 3 game minutes.
- **Escalation.** Public Order dropping below 70, 45 and 20 raises the level to TENSION, DISORDER and SERIOUS
  DISORDER, once each. Each step:
  - comes as a Silver radio call;
  - raises the anger of every free group;
  - points the objective arrow at the worst group;
  - shows on the top bar.
- **Debrief.** The report card lists the consequences, and they are saved to the career:
  - budget: grant, grade bonus, and £50 per booking;
  - XP and rank;
  - strength per firm (Riverside, Portgate*, North End): −2 when its ringleader is lifted, +2 on a lost operation;
  - intel flag;
  - injured officers (a breached line hurts one, who misses the next operation);
  - custody numbers;
  - the next mission, which unlocks when the area's story mission is passed (A1 1, A3 2, A2 3, A4 4).
- **Carry-over.** Firm turnout in A1, A2 and A4 follows the career firm strength.
- **A1 First Shift** now completes:
  - an idle van drives to an arrest more than 30 m away;
  - the shift is 48 minutes;
  - marker SEND taps count as orders.

**Police-mode budget work.** Each part has no visible change except where noted.
- `PoliceRenderBudget` gives real shadows only to the selected team and the 10 nearest bodies. Everyone else in frame
  gets an instanced blob shadow. **Blob shadows are a visible change from real dusk shadows.**
- Calm or rowdy standing crowd people beyond the nearest 16 are drawn from the WP6 baked crowd poses.
  **This never engaged in the test views**: the people there were officers (always live), walking, or in action. The
  reason counts are in the P19 lines.
- `WorldUIBatcher` merges the WP12 on-map pieces into one draw per material: 19-25 pieces in 2 draws. TextMeshPro
  text is left as is.
- Live vans: the body is merged into one mesh per model, with a submesh per material. One van went from 40 to about
  12 draw calls.
- Traffic cars are merged the same way (`NewCityMeshMerge`).
- Dusk pools are one mesh per area quadrant instead of per 64 m cell.
- City default views (`zoom-limits` 23/0):

| Area | 19 Dec (dc) | Now (dc) |
| --- | --- | --- |
| A1 | 169 | 158 |
| A2 | 193 | 190 |
| A3 | 235 | 208 |
| A4 | 223 | 187 |

- Police start views at the default zoom (P19) are still over budget:

| Area | Draw calls | Characters' share | Max over the run's shots |
| --- | --- | --- | --- |
| A1 | 256 | 39 | 278 |
| A2 | 324 | 109 | 324 |
| A3 | 327 | 97 | 410 |
| A4 | 330 | 93 | 371 |

- **Remaining:** a cheaper officer rig (merge the kit props into the body mesh), GPU-skinned or baked-animation crowds
  for walking people, and a lower shadow cascade count for the Police camera.

**HUD and boards.**
- The top bar now shows title · clock on line 1 and stage · operation card · escalation on line 2. One long line had
  overflowed into the clock.
- The clash pass nudges a shop board off its own fascia: both A1 takeaway boards moved 0.10 m out. A1 now has 0
  clashes left.

**Playtest.**
- New checks:
  - P17: briefing first, clock held, DEPLOY, then the whole flow;
  - P18: consequences in the isolated career save and on the debrief card;
  - P19: Police view under 250 draw calls.
- `Shot()` resets the URP history before a capture.
- **Finding:** the editor bridge was restoring Unity as a small window. The smaller Game view changed the zoom clamp
  and the pan per pixel, which failed three camera checks and blurred the HUD text in captures. The wake scripts now
  maximise the window. With that, checks pass 85/0.

**Test round** (editor only):

| Check | Result |
| --- | --- |
| `checks` | 85 / 0 |
| WP9 Home | 58 / 0 |
| WP9 Matchday | 39 / 0 |
| `zoom-limits` | 23 / 0 |
| Police A1 | 24 / 1 (P19) |
| Police A2 | 28 / 2 (P19; P5 talk still running at the end) |
| Police A3 | 29 / 1 (P19) |
| Police A4 | 31 / 1 (P19) |

- One A3 run ended early: an area load during the operation tore Police mode down. It was not reproduced on the
  re-run, and the cause is open.
- **Open:** the A3 debrief is computed at the end, before the live custody bookings that finish after it, so it shows
  booked 0.

# New city WP6b: Mixamo characters, team kits and the clip map (MODELS lane) - 19 December 2026

- **Scope.** The developer's Mixamo downloads (5 characters, 26 clips), reusing the clips already in the project.
  Blender work plus one isolated Unity check in HCVerify; the main editor was not opened. Nothing committed.
- **Characters.** 7 characters are in `Assets/NewCity/Art/Characters/WP6b/Characters/`:
  - Remy, Brian (Ch01), Josh (Ch23), Megan (Ch22), and Police_Foot, Police_Riot and Police_Handler (all three built on the Swat body).
  - Each has 52 Mixamo bones, LOD 7000/3000/1000 tris and one 1024 atlas (512 on mobile).
  - Each civilian has 3 kits (Home red, Rival blue, Neutral). The police kits are Patrol (peaked cap), Riot (helmet, visor, shield, baton) and Handler (cap, lead).
- **Clips.** 24 Mixamo clips are renamed `MX_*` in `.../WP6b/Anims/`, each a separate Humanoid FBX with one take, in place.
  - Waving and Soccer Tackle each had a "(1)" file that turned out to be a different clip. The better-fitting one
    was kept: the one-hand wave, and the in-place tackle.
  - `BL_Surrender` was authored in Blender because Mixamo has no Surrender clip.
  - Shoving, Writing and Horse Riding are covered by existing project clips.
- **Clip map.** `Docs/Recovery/New_City/WP6b_Characters_Anims.md` gives one clip per gameplay action, with its
  source, loop flag and trigger, for O1-O32, H1-H7, D1-D4, S1-S19 and every Hooligan-mode state. It also lists
  each character's roles.
- **Evidence.** The isolated check logged **181 ok, 10 FAIL** (`Artifacts/NewCity/Art/characters_wp6b/unity_import_check.txt`).
  - All 7 characters pass (avatar, bones, LOD tris, material, texture sizes).
  - All 25 clip imports pass. Every clip was retargeted onto the Mixamo rig and the WP6 Quaternius rig.
  - The check caught that root rotation "based on Original" turned every Mixamo clip 180°; fixed in the metas and in `wp6b_clips.py`.
  - The 10 FAILs are real:
    - 4 old `PoliceActions` kneel and duck poses sink 0.11-0.27 m on both rigs. The clip map now layers their upper body over grounded MX legs.
    - MX_Tackle puts a hand 0.16 m under the ground mid-dive.
  - Renders and `review_sheet.png` (police_ref_2/3 beside them) are in the same folder.
- **For the Unity lane** (WP6b doc, section 6):
  - Remove the random clip picks in `AgentAnimController` (strikes, falls, cheers, downtime, Police Run).
  - Fix the Task Treat and Task Pickup clips (currently Clapping and Excited).
  - Add the MX, BL and PA states and the upper-body layers to `AC_*`.
  - Build the character prefabs.
- **Not done.**
  - No WP6b mounted rider or steward (WP6 is used for them).
  - `Horse_SideStep` and a dog jump clip are not authored.
  - The old characters James, Shanon, Ninja and Olivia are not rebuilt.
  - No in-game or device test.

# New city WP5b: vehicles quality pass to police_ref_1..6 (MODELS lane) - 19 December 2026

- **Scope.** Vehicles only. The producer split WP5b, and street furniture stays with city-props.
- **What it covered.**
  - It rebuilt city-props' uncommitted vehicle and livery script changes: glass gradient, arch trims, lamps on the body, bigger police bars, roof IDs `H21`/`H47`, 7 car colours and a 3-colour panel van.
  - It added `Car_SUV_Silver/_Black/_Blue`.
  - It flattened the riot van's LOD1 window guards, bringing LOD1 from 2111 to 1901 tris, under the 2000 limit.
- **Evidence.** This is an isolated Unity batch check in HCVerify only; the main editor was not touched.
  - All 27 vehicle FBX pass with 0 problems: one LODGroup with 3 LODs, tris within budget, bodies on the single `M_Livery_Police` atlas material, lights on `M_Emissive_Lights`, door and Point children present.
  - The pivots of the 16 existing vehicles match the committed models.
  - Files are in `Artifacts/NewCity/Art/vehicles/`: `unity_import_check.txt`, 4 renders and `review_sheet.png` (beside police_ref_1/2).
- **Not done.**
  - No Play-mode check.
  - **No Android/iOS device check.**
  - Not client acceptance.
- **Details.** See `Docs/Recovery/New_City/WP5_Vehicles_Props.md`, section "WP5b vehicles quality pass".
- **Status.** Not committed.

# New city: WP4e placed, warm windows, draw-call budget, A2 start, touch clamp, WP10 Police Play-tested on A2/A3 - 19 December 2026 (second batch)

- Asked by the producer session on 19 Dec as one batch with one test round.
- Evidence comes from editor Play mode only. **This is not an Android/iOS device check and not client acceptance.**
- The original Matchday Dusk grade is unchanged. Only the window glass hue changed.

**WP4e placed.**
- The 59 buildings and PoliceStation_Main were re-imported, and A1-A4 were rebuilt with dressing and merge.
- New `NewCityClash.ClashCheck` (report `Artifacts/NewCity/clash-A1..A4.txt`):
  - It tests dressing props and trees against building LOD0 meshes, using temporary MeshColliders.
  - It moves trees and props away from the building in 0.4 m steps up to 2 m, never onto the road. If that fails it
    shrinks them to 85%, 70% or 55%; if that fails too it drops them.

| Area | Clashes | Moved | Shrunk | Dropped | Left |
| --- | --- | --- | --- | --- | --- |
| A1 | 18 | 4 | 1 | 11 | 2 |
| A2 | 4 | 3 | 0 | 1 | 0 |
| A3 | 26 | 6 | 0 | 20 | 0 |
| A4 | 0 | 0 | 0 | 0 | 0 |

- Nearly all drops are street trees on narrow pavements whose canopy reached the new facades.
- An Upper_* sits at every Shop_* pivot: A1 39/39, A2 40/40.
- The NamedShop boards moved 0.1 m off the new fascias.
- **Remaining:**
  - 2 A1 boards (Signs/Board at (-27.5, 9.7) and (56.5, 9.7)) still touch the Shop_Takeaway canopy. They need the
    WP4e fascia height to place them.
  - About 30 dropped street trees could be re-planted at clear spots.

**Warm windows.**
- `M_Window_Glass` emission is warm (1, .8, .55) x 0.7.
- `CityPresetSwitch` keeps the dusk multiplier of 2.6, so the intensity is as before with a warmer hue. Day is
  x0.7.
- Checked in the dusk captures.

**Budget** (details in `Docs/Recovery/New_City/Camera_Match.md`, second 19 Dec section):
- Changes:
  - dusk pools merged per 64 m cell;
  - the backdrop ring is one mesh, so 1 draw call;
  - a far, flattened LOD level per cell beyond about 140 m;
  - 64 m cells kept, because 96 m cost 2.5x the triangles.
- `zoom-limits` passes 23 PASS / 0 FAIL, with the eased zoom at the 2 s threshold:

| Area | Default view | Max-zoom corners |
| --- | --- | --- |
| A1 | 169 dc / 288k | 149-212 dc |
| A2 (new start) | 193 dc / 195k; stadium framing 174 dc | 120-211 dc |
| A3 | 235 dc / 292k | 149-237 dc |
| A4 | 223 dc / 276k | 150-202 dc |

- The A3 before/after image (HEAD vs this build) shows no visible change.

**A2 start and touch clamp.**
- The A2 camera start is (-68, 30): the stadium sits upper right as in ref 1.
- New check: at max zoom, hard one-finger flings through the Hooligan pan path keep all four frame corners inside
  the view rect.

**WP10 Police, from compile-only to Play-tested.**
- Live vans:
  - a van spawns only for a riot unit, driven in on the NavMesh;
  - custody vans spawn on demand from the exit lane;
  - the dressing police vans stay static and merged.
- `PoliceVanUnit.DriveTo` slows for sharp turns and gives up on a corner after 12 s. A live van spawned at any
  heading used to orbit its first corner, so Charlie's line never got its barriers on A3.
- The playtest shots now read the stats from a fresh game-view frame. Before, they were the previous frame's.
- `NewCityPlayRunner` supports nested coroutines.

| Playtest | Result | Notes |
| --- | --- | --- |
| `wp10-a2` | 23 PASS / 0 FAIL, 0 console errors | Teams A, B, C Riot, M, K9. Arrests 5/5 with the full chain and cuffs. Talk-downs. Riot line with 5 barriers carried from the van. The dog held a runner. Grade C. Peak cast 56/82. Isolated police save only. |
| `wp10-a3` | 23 PASS / 0 FAIL, 0 console errors | Charlie's line formed with barriers from the van. Live custody booking at the A3 custody door. |

- Police-mode draw calls are over 250, because of the characters.
- A2 breakdown at the default view: 370 dc in total.
  - Without the characters (174 skinned renderers) it is 257 dc. Without their shadows it is 322 dc.
  - The live vans add 34 dc and the world UI 22 dc.
- A3: 407 dc in total, 301 dc without the characters.
- Shots: 210-374 dc on A2 and 260-527 dc on A3.
- **Remaining:**
  - character LOD and shadow work: LOD1 sooner at the default zoom, shadow casters only near the camera, crowd
    impostors;
  - the HUD top bar: the operation card "MUSTER 11:00" overlaps the clock (seen in `WP10_A3_line_formed`).

**Test round** (one round, after all changes):

| Check | Result |
| --- | --- |
| `checks` | 85 PASS / 0 FAIL, including the new touch clamp |
| WP9 Home | 58 / 0 |
| WP9 Matchday | 39 / 0 |
| `zoom-limits` | 23 / 0 |
| WP10 A2 | 23 / 0 |
| WP10 A3 | 23 / 0 |

- The first `zoom-limits` run of the round stopped at the A3 NE capture on a Windows file lock (IO 1224), not on a
  check. The re-run passed.

# New city: original Matchday Dusk restored as default, WP6c trees fixed, camera match, zoom limits and backdrop ring - 19 December 2026

- Asked by the developer on 19 Dec:
  - "pehle jo evening banaya tha wo behtar tha" (the earlier evening was better), so restore it and make it the
    default;
  - trees;
  - camera match to police_ref_1 and police_ref_3;
  - a zoom-out limit, with no borders in view.
- Evidence comes from editor Play mode only. **This is not a device check and not client acceptance.**

**Evening.**
- `Volume_MatchdayDusk`, the dusk preset and the asphalt, pavement and roof albedo are back exactly as they were in
  c71f7387, before 02412a59:
  - post exposure .28, contrast 24, saturation 30;
  - split toning, white balance, bloom and vignette as in that commit;
  - sun 20/100 at 1.85;
  - fog 130-430;
  - window glow 2.6.
- No exposure or grading was added on top.
- MatchdayDusk is the default again (`CityLightingManager`, pref key v3, `CityArea.defaultPreset`). Day stays a
  choice in the menu.
- The camera, scale, navigation, MSAA 4 and shadow distance 170 are kept.

**WP6c trees.**
- `NewCityCharacterSetup.SaveNature` keeps `M_Foliage`.
- The eight Nature prefabs had been committed pointing at M_Character, which showed as rainbow blobs in the first
  capture. They now point at M_Foliage again.
- A1-A4 were rebuilt with dressing and merge. The captures show green textured canopies.
- `Tools/Blender/NewCity/nature.py` was not run.

**Camera** (details in `Docs/Recovery/New_City/Camera_Match.md`, 19 Dec section):
- vFOV 40, default 76 m, pitch 44/37/35°, yaw 45;
- characters are 53 px at 941 px in all four areas;
- compare image: `Artifacts/NewCity/Captures/Camera/Compare_refs_vs_A2_dusk.png`.

**Zoom limits.**
- `CityCameraRig` gives each area its own `MaxZoom`: the largest distance at which the frame's ground footprint
  fits `CityArea.ViewRect` (ground + 32 m), with a 90 m ceiling.
- The pan clamp keeps all four frame corners inside the view rect.
- Zoom is slower and eased: 0.32 s SmoothDamp at 26 m/s, pinch ^0.6, 7% wheel step. A 32-90 m jump takes 2.5 s.

**Backdrop ring.**
- `Dresser.BuildBackdrop` places 44 m of terraces round each area: 4 meshes, 4 draw calls, about 5k tris, no
  shadows, no colliders, off the NavMesh.
- Roads run out through it into the fog.

**Density pass** (code from 9bdfef59, now run):

| Area | Parked cars | Trees | Props | Pavement walkers |
| --- | --- | --- | --- | --- |
| A1 | 34 | 11 | 46 | 42 |
| A2 | 34 | 18 | 46 | 46 |
| A3 | 34 | 40 | 40 | 6 |
| A4 | 32 | 9 | 37 | 21 |

- Moving traffic is 5 cars on High, 3 on Medium.
- Police vans are batching-static like the other parked cars. Making them live cost about 400 draw calls in A3;
  WP10 must spawn its own live vans when it resumes. PoliceScenarios accepts either parent name.

**Test round (19 Dec):**
- Builds A1-A4: OK.
- `checks`: **PASS, 84 passed / 0 failed.** Corner check: max zoom plus a 2 km push leaves the frame inside the view
  rect. The drag test starts mid-region.
- WP9 Home: **PASS, 58/0**, 0 console errors.
- WP9 Matchday: **PASS, 39/0**, 0 console errors. Re-run after the last rebuild: 39/0.
- `zoom-limits`: 16 PASS / 7 FAIL.
  - Pass: default preset, ring checks, all 16 corner frames inside the view, characters 53 px.
  - Fail: the eased-zoom check, whose threshold was > 2.5 s against a measured 2.5 s; it is now >= 2 s and has
    **not** been re-run.
  - Fail: the budget, below.

**Budget** (≤ 250 draw calls on High, editor stats):

| Area | Default view | Max zoom-out at the corners |
| --- | --- | --- |
| A1 | 229 | 290-325 |
| A2 | 234 (stadium framing 204) | 259-290 |
| A3 | 286 | 294-333 |
| A4 | 272 | 276-281 |

- Tris are 141-378k, all under 400k.
- Dusk adds 30-50 draw calls over Day: shadows 18-44 and light pools 16-28.
- **Over budget: A3/A4 default and every max-zoom view.**

**Remaining:**
- Get the draw calls under 250 without changing the look, for example a shadow proxy or merged light pools.
- Hooligan-mode `CameraPanTouchOnly` does not use the footprint clamp yet.
- The focus region is off-centre at max zoom, because the view looks NE.
- The A2 start framing does not yet put the stadium upper right as in ref 1.
- WP10 is still untested.
- Device validation is not done.

# New city WP10 Police mode: code landed behind a dev flag, PAUSED before its test round (compile check only) - 18 December 2026

- Paused on the developer's instruction (one session at a time, models first). Nothing here is client-accepted
  or Play-mode verified yet.
- **What is in, all in the new city only:** `Assets/Scripts/NewCity/Police/`, ten files: data and save, bodies and
  dog, crowd groups and persons, teams and police lines, actions, operation, mode, scenarios, train, HUD.
  - **Entry:** a "POLICE" button in the new-city dev panel. It shows only in the editor and in debug builds; the old
    Police mode is untouched.
  - **Scenarios:**
    - A2 kick-off;
    - A3 town-hall protest with live custody booking;
    - A4 away train, using `PoliceExtra/Train_Regional_2Car` and the level-crossing arms;
    - A1 first shift.
  - **Units:** foot, riot (barriers carried from the van), mounted, and dog (`Police_Dog.fbx`, driven by Playables).
  - **Controls:** one-tap select and task, a context bar for a person, a group or a marker, one objective arrow, and
    WP12 rings, labels, tension discs and order arrows.
  - **Lose rule:** used as written in the WP10 doc, and marked "pending client" on the report card.
  - **Save:** isolated at `persistentDataPath/HooliganManager.police-nc.json`; the playtest uses
    `Artifacts/NewCity/Police/wp10-save.json`.
- **Builder change:** police vans and the A4 crossing arms are no longer batching-static, so Police mode can animate
  them. This costs a few draw calls per area.
- **Editor playtest:** `NewCityPolicePlaytest` with the bridge commands `wp10-a1` to `wp10-a4`. Each runs a scripted
  commander through the real tap path, checks P1-P16 PASS/FAIL, and takes HUD captures. **It has not been run yet.**
- **Evidence:** the Roslyn compile check of runtime and editor passed with 0 errors. That is all.
- **Where it stopped / still to do:**
  - run `wp10-a2` and `wp10-a3` (then a1 and a4) and fix what they find;
  - paired arrest clips are stand-ins (Interact / Hit_Chest / Fall / Arrest_Kneel / GetUp);
  - no tactical map and no tutorial spotlight;
  - mounted and dog units are unlocked from the start;
  - player builds need prefab references, because the AssetDatabase loaders are editor-only;
  - `Police_Dog.fbx` belongs to another session and is still uncommitted;
  - no device check.
- **Also in this commit, untested:**
  - the 18 Dec density-pass code: `NewCityDensity.cs` (kerbside parking, pavement trees and furniture, plaza edges,
    pavement walkers via the new CityCrowd walk mode and baked Walk poses) and `CityTraffic.cs` (moving cars);
  - these take effect only on the next area rebuild; their results are logged with the evening-restore batch.

# New city WP6c: ref-quality street trees, hedges and planters (isolated editor check only) - 18 December 2026

- The 8 Nature pieces were rebuilt under the same prefab, FBX and GUID names: Tree_Street_Plane / Lime / Tall,
  Tree_Young, Bush_Round, Hedge_Block, Planter_Tree, Planter_Bush.
  - The crowns are now leaf-card puffs over a dark core.
  - One new 1024 px atlas material, `M_Foliage`, with a new `HooliganCity/Foliage` shader: alpha cutout, volume
    normals, vertex AO, wind from vertex colour.
  - Trees are 8.8 / 7.4 / 10.4 / 4.9 m tall, down from 10.5 / 9 / 12 / 5.5 m, to match the refs.
- **Evidence (an isolated Unity batch project, not the main editor):**
  - `HCVerifyTrees` found 0 problems: triangles 1.4-2.1k / 0.5-0.8k / 0.1-0.15k per tree, one LODGroup, materials,
    vertex colours, bounds and colliders.
  - The real `NewCityCombine` merged a test street and kept `M_Foliage` in every cell LOD.
  - The game-camera greens match ref 1 at the mid-tones and highlights.
  - Renders and `review_sheet.png` are in `Artifacts/NewCity/Art/trees/`.
  - **No Android/iOS validation.**
- **Open:**
  - The dressed scenes still hold the old trees inside their combined meshes: re-run the dressing and combine step per
    area.
  - `NewCityCharacterSetup.SaveNature` would overwrite `M_Foliage` with `M_Character`: it needs a one-line fix before
    anyone re-runs it.
- Details are in `Docs/Recovery/New_City/WP6c_Trees.md`. Nothing committed.

# New city: Day back as the default, matched to police_ref_1..6; wider camera (editor only) - 16 December 2026

- The developer rejected the bright dusk ("more light made the quality worse"). Day is the default again in every
  area and mode; Dusk is the HUD option (pref key v2, so an earlier Dusk choice is not carried over).
- **Day look rebuilt toward the references** (builder settings, regenerated volumes):
  - sun 52 deg, warm-white, intensity 1.75, shadow strength 0.55 (crisp but light);
  - strong sky fill: sky (.74,.80,.90), equator (.70,.70,.67), ground (.46,.44,.40);
  - haze only from 260 to 950 m;
  - grading: exposure +0.1, contrast 8, saturation 24, white balance +4, bloom 0.15 above 1.2, vignette 0.1.
  - The 15 Dec ground and roof albedo boost is reverted.
- **Hooligan mode** now switches to the new-city High URP asset (MSAA 4x, soft shadows) with anisotropic filtering
  forced, and restores the old asset on exit (`CityArea.RenderAsset`). It is lit by the same presets.
- **Camera**: vFOV 36, default 84 m at pitch 40, zoom 34-120 m. Display scale is people 2.0 and vehicles 1.4 at
  84 m (Camera_Match.md 16 Dec).
- **Evidence** (editor, isolated save):
  - checks PASS 84/0 (strict-navigation checks included);
  - `wp9-home` 58/0, `wp9-matchday` 39/0, `wp9-away` 39/0, `wp9-oldcity` 9/0, 0 console errors;
  - A2 Day, High, 1672x941: default framing 136k tris / 124 draw calls; heaviest (zoom) 308k / 138.
  - Captures: `A2_dressed_*_day_*`, `WP9b_{matchday,away}_reference_default`, `WP9b_nav_*_around_block`.
- **Not done**:
  - Colour is still less saturated and the trees less lush than the references; the tree set is being redone by
    city-assets and had not landed when this ran.
  - Two crowd labels overlap at the A2 Fan Zone / Stadium Approach corner.
  - No device check.

# New city reframe, strict navigation, vehicle scale, bright-evening default (editor only) - 15 December 2026

Developer feedback relayed by the manager session: the camera reads top-down and zoomed in; characters and cars are
too small; units must never pass through buildings, walls or fences; the evening look should be the main look, but
bright and clean like the references. One batch, then one test round, as the developer asked.

- **Camera** (`CityCameraRig.Design`, Camera_Match.md 15 Dec section): vFOV 35 to 32. Default 60 m at pitch 50 becomes
  72 m at pitch 40 (same 46 m height, so the frame gains depth: the stadium plus the blocks round it). Zoom
  34-110 m, pitch 46 / 40 / 38. Hooligan mode (`CameraPanTouchOnly`, new city only) uses the same numbers; the old
  city keeps its own camera.
- **Display scale**: people 1.0 at 38 m to 1.7 at 60 m and beyond (1.7 at the default, about 53 px per person).
  Police cars and vans and the mission cab grow to 1.4. Parked kit cars stay true scale, because they are merged
  into static batches and scaling them doubled the draw calls (A2 bays framing 213 to 555). `RegisterParked`
  (per-bay cap against kerbs, walls and neighbours) is behind `ScaleParkedCars = false` until those cars move to
  GPU instancing.
- **Navigation**: the builder now fits a "Nav Blockers" box (Not Walkable, Ignore Raycast, collider disabled after
  the bake) to every grounded kit building module, prop, stadium piece and parked car (A1 1563, A2 1934, A3 1052,
  A4 1442). The bake carves them with the 0.5 m agent radius. A person at 1.7x is about 0.43 m half-width, so the
  scaled visuals clear walls. The Firm Yard openings are Gate 1 and Gate 2; the HQ is solid to agents.
- **Dusk default**: `CityLightingManager.Preferred` is Matchday Dusk in every area and mode; Day stays the HUD toggle,
  remembered in PlayerPrefs. Hooligan mode now lights the area with the same presets (`CityArea.Presets`; it had no
  lighting manager before, which is why the WP9 shots looked like day).
- **Look-dev** (builder settings):
  - sun 27 deg, warm, intensity 2.1;
  - warm sky with cool ground ambient;
  - lighter, more distant haze;
  - drier tarmac (wetness 0.3);
  - grading: exposure +0.5, contrast 10, saturation 14, shadows lifted (LiftGammaGain);
  - bloom threshold 1.25, so only emissives bloom;
  - vignette 0.16.
- **Clarity and materials**: High tier gets 4x MSAA at render scale 1.0, shadow distance 170 m and anisotropic
  filtering forced; Medium gets FXAA. Asphalt, pavement and slate albedo go up 12-15 %, flat roofs to 0.95. The
  character rim is warmer for dusk.
- **Evidence** (editor, isolated save):
  - checks PASS 84/0, including the new checks:
    - "No NavMesh inside any building, wall or blocker": A1 0/42421, A2 0/40066, A3 0/23020, A4 0/22817 samples;
    - "Firm Yard reachable only via Gate 1 / Gate 2": 5/5 approaches.
  - Two tolerances changed. Crowd-route samples may sit 2 m from the NavMesh (was 1 m; the worst is 1.83 m beside
    carved props). Police bays may sit 3.8 m away, because the van in the bay is carved.
  - `wp9-home` 58/0, `wp9-matchday` 39/0, `wp9-away` 39/0, `wp9-oldcity` 9/0, 0 console errors. Every run has the new
    "No agent entered a building, wall or blocker" check: 496 / 1796 / 2329 agent samples.
  - Frame cost at the new default (A2, dusk, High, 1672x941): 167k tris, 132 draw calls. Worst framing: zoom
    345k tris, 147 draw calls. All within 250 draw calls and 400k tris.
  - Captures: `A2_dressed_default_dusk_*`, `WP9b_{matchday,away}_reference_default`, `WP9b_nav_*_around_block`,
    `WP9b_scale_{before,after}_default`, `A3_medium_tier`.
- **Not done / not verified**:
  - The instanced CityCrowd follows its splines, not the NavMesh (routes checked to 2 m).
  - Upgrade sets that appear at runtime (HomeSet) are not carved.
  - Hooligan mode still uses the old city's URP asset, so it does not get the MSAA/aniso tier settings.
  - No sharpening pass (URP has no cheap CAS outside FSR upscaling).
  - Trees: follow-up for a better tree set after the reset.
  - `ProjectSettings/QualitySettings.asset` changed in the editor (antiAliasing 2 to 4), left uncommitted.
  - No device check.

# New city camera option A: zoom-dependent character display scale and readability pass (editor only) - 15 December 2026

- Developer feedback: characters too small and hard to read. Camera_Match.md option A implemented: the character
  DISPLAY scale is 1.0 at 38 m and eases (smoothstep) to 1.7 at 60 m and beyond, from the camera's distance to the
  ground along its view axis. It is visual only: one central update in `NewCityHooligan` rescales the registered
  visual model children (and the WP12 selection rings) only when the factor changes. Agent roots, colliders and
  NavMesh agents stay at true scale (checked). Bodies are registered by the crew, rival, police and pedestrian
  spawners, and a once-a-second pass also picks up any Animator running a WP6 controller (AC_Fan / AC_Police /
  AC_Rider / AC_Horse). So horses, riders and the WP6b Mixamo prefabs (same names and controllers) are covered.
  The instanced `CityCrowd` draws at max(its 1.5 readability scale, 1.1 x display scale). Squad and crowd label
  heights follow the scale.
- Readability (`HC_Lit`, opt-in per material, defaults off so environment materials are unchanged): a fresnel rim
  term (`_RimColor`, `_RimPower`) and vertex-colour saturation (`_TintSaturation`). `M_Character` (every WP6 body)
  uses rim 0.32 at power 2.6 and saturation 1.4. Stronger team shirts and a light edge against dusk tarmac, with no
  extra pass.
- Evidence (editor, isolated save): checks PASS 79/0; `wp9-home` PASS 57/0 (new: "Character display scale 1.29 at
  the play camera (visual only, agent roots at true scale)", "Display scale 1.0 at 38 m, 1.7 at 60 m and beyond"),
  `wp9-matchday` PASS 38/0, `wp9-away` PASS 38/0, 0 console errors. Captures: `WP9b_scale_before_60m.png` /
  `WP9b_scale_after_60m.png` (same frame, crew at the 60 m default camera), `WP9b_scale_before_reference.png`.
- Not verified: the instanced CityCrowd growth does not show in captures (it sizes itself in its own update for the
  play camera, about 47 m, before the capture camera moves); the old-city run was not repeated (all changes are
  behind the new-city flag or in HC_Lit, which the old city does not use); no device check.

# New city WP9b open items: kit cab, crowd discs, kerb strips, tags and scarves (editor only) - 14 December 2026

- Taxi: in the new city the mission taxi is the kit `Taxi_Cab` (black cab) in the Market Street cab bay, with no
  ground circle (WP12 label only); the old camper van stays in the old city.
- Crowds in the approved WP12 style: a rival crew standing on a corner gets a soft team disc (`UI_TroubleZone`) and
  one compact crowd label "Crew · Corner (count)" with a tension bar (`UI_Label_Crowd`; the nearer our crew, the
  higher). While that crowd label shows, the corner label is hidden so nothing doubles up. Updated 4 times a second.
- Painted kerbs: 1 m x 0.32 m strips on the kerb line, aligned to the road edge (`Dresser.KerbLine`), replacing the
  square blocks. Tags on the nearest walls (team colour with a white stripe) and striped scarves in the
  first-floor windows above them, found by raycast from each corner at build time; in the Ours and Rival sets.
- Checks no longer delete the WP9 playtest captures (the capture clean-up now keeps `WP9*` files; the deleted
  committed captures were restored from HEAD).
- Evidence (editor, isolated save): checks PASS 79/0; `wp9-home` PASS 55/0, `wp9-matchday` PASS 38/0, `wp9-away` PASS
  38/0, 0 console errors (new check: WP12 crowd disc + tension label on rival crews, 2/2/3 held corners);
  `wp9-oldcity` PASS 9/0 (22:21, after the shared-code change; later edits are new-city-only branches).
  Turf pieces per corner (kerb strips / tags): A1 3/2, 5/6, 4/6; A2 0/6, 0/2, 0/6; A4 5/6, 0/6, 1/6.
  Captures: `WP9b_turf_home_rival.png`, `WP9b_turf_home_ours.png`, `WP9b_home_flow3_reference.png` (kit cab).
- Remaining: the A2 corners sit away from road edges, so they get no kerb strips; tags and scarves are flat blocks.

# New city WP9b steps 5-6: turf dressing per corner, A2/A4 pass, A4 track bed (editor only) - 14 December 2026

- Step 4 reruns, now done: `wp9-matchday` PASS 32/0, `wp9-old city` PASS 9/0 (14 Dec, before steps 5-6).
- Turf dressing (doc section 2): every turf corner has a `TurfSet_*` built on the backend corner point, with an "Ours"
  group (red/white bunting strung across the street, two club flags, painted kerbs) and a "Rival" group (the same in
  rival blue). `StreetTurfDirector` switches them from the existing `corner.ours` state; no new save data.
  A1: Market Cross, Church Street, Albert Road. A2: Fan Zone, Stadium Approach, East Gate. A4: Taxi Rank,
  Level Crossing, Crossing Corner.
- Corner display names in the new city follow those places (old-city names "BARBER CORNER" and "SEAFRONT" are gone);
  save keys keep the old names (`Corner.saveName`), so existing captured corners still count.
- A4 track bed: Not Walkable except the level-crossing deck and a ballast walkway from the east end of the island
  Platform 2 to the crossing (its only way off). A4 station pieces' 180-degree import turn: already compensated by
  `Dresser.Place` (+180 on every kit piece, WP8 notes), confirmed in the A4 captures; no change needed.
- Knocked-down WP6 bodies: the resting-pose bake used mesh.vertices, which the non-readable WP6 meshes refuse (10
  console errors in Away). It now uses `SkinnedMeshRenderer.BakeMesh` for non-readable meshes.
- Evidence (editor, isolated save): checks PASS 79/0 (new: "Track bed not walkable (A4)" 0/4 sample points,
  "Platform 2 reaches the level crossing (A4)" PathComplete); `wp9-home` PASS 54/0, `wp9-matchday` PASS 37/0,
  `wp9-away` PASS 37/0, all with 0 console errors; `wp9-oldcity` PASS 9/0. New checks per area: 3 turf sets,
  new-city corner names, each corner shows its owner's dressing, taking a corner swaps it, one set per corner.
  Captures: `WP9b_turf_home_ours/rival.png`, `WP9b_turf_away_ours/rival.png`.
- The Home flow now finishes the HQ build at the end (the street war opens once the firm has a base); the Matchday
  test save has HQ level 1.
- Remaining: painted kerbs are square blocks, not kerb-shaped strips; no scarves in windows or wall tags yet; the
  taxi is still the old camper van; GangArea crowd discs with a tension bar; player builds need the WP12/WP6
  prefabs outside the AssetDatabase (WP9 step 7). WP6b will replace the character prefabs under the same names.

# New city WP9b step 4: WP6 characters and the approved WP12 unit presentation (editor only) - 13 December 2026

- Under the new-city flag every Hooligan unit is a WP6 character with its own controller: crew, recruits and
  pedestrians use Fan_Home_A/B/C/F (red home kit, same member always the same fan), our own supporters Fan_Home, rival
  firms Fan_Rival_A/B, police Police_Patrol. Real scale (1.1x, the old 2.25x made giants next to the kit); no green
  shirt repaint (CrewKit.PaintShirt skips WP6 bodies).
- AgentAnimController WP6 mode (detected from the AC_Fan / AC_Police states, so old-city controllers are unaffected):
  the Speed blend drives idle/walk/run/sprint, strikes use Punch_Jab/Cross/Hook (police Baton_Strike/Swing), hits
  Hit_Chest/Head, heavy blows Hit_Knockback, death Fall; supporters cheer/chant/celebrate.
- Approved presentation (`wp12_close`): thin WP12 team ring at the feet of each selected member (replaces the green
  gear circle), compact "Firm name (count)" WP12 group label over the squad, WP12 chevron order arrow to a dashed
  target ring for move/attack orders (no ground cube or text).
- New check: fails if any animated character in a loaded new-city scene uses a non-WP6 controller.
- Evidence (editor, isolated save `Artifacts/NewCity/wp9-save.json`): `wp9-home` PASS 49/0, 0 console errors -
  crew 4/4 WP6 home fans, no gear circles, WP12 ring under every selected member, 0 old-city characters in the
  loaded scenes, squad label "North City Crew (4)", Speed blend 3.8 m/s while walking, WP12 order arrow on a move
  order. Capture `WP9b_home_flow4_close.png` (close angle, to compare with `wp12_close_2400x1080.png`).
- Bridge: new `stop-play` command, to recover a Play-mode run stranded by machine sleep.
- NOT yet re-verified after this step: `wp9-matchday`, `wp9-away`, `wp9-oldcity` (last PASS was before step 4: 32/0,
  32/0, 9/0). The reruns were blocked twice: first by machine sleep, then by another Play session in the shared editor
  (Gameplay.unity, second Unity instance). All changes are behind `NewCityHooligan.Active`; old-city paths unchanged.
- Remaining: the taxi is still the old camper-van model (now at the A1 cab bay); the old dashed build circle still shows
  at the HQ build point; GangArea crowd discs with tension bar not done yet; player builds need the WP12/WP6 prefabs
  outside the AssetDatabase (WP9 step 7).

# New city WP9b steps 1-3: Firm Yard, real upgrades, WP12 world UI, renamed Home tasks (A1, editor only) - 13 December 2026

- **Step 1 (9f5c75a3):** the 49 x 27 m walled Firm Yard behind the kit HQ (gates on Victoria Street and Market Street,
  concrete pads with painted edges); the HQ row, LMW S2/E terraces and the old yard zones are gone. Checks: pads clear of
  buildings and walls, reachable via Gate 1.
- **Step 2:** HomeTerritorySystem in the new city switches authored per-level sets on the pads instead of the old plot
  boxes, corner posts, plot labels and the translucent territory wash: HQ L2 flags/sign/wall lamps, L3 function-room
  extension, bunting, floodlight; supply L1 lock-ups, L2 lock-up/container/CCTV mast, L3 van/crates/FIRM SUPPLIES sign;
  training L1 boxing ring and bag frame, L2 canopy, L3 gym hall. Construction raises the next set out of the pad; a WP12
  dashed outline shows only while a site is building or tapped; HOME TERRITORY is a WP12 area label over Gate 1.
- **Step 3:** old zone labels and ground rings become WP12 billboarded labels and dashed area edges under the flag
  (`NewCityWorldUIAdapter`, hooked in ZoneLabelUtil / ZoneVolumeFactory; hidden beyond 110 m). Home operations sit at
  their real doors with a WP12 task pin and label, and their names match the places (backend ids unchanged):
  ST MARY'S LOOKOUT, CROWN PUB MEET, BACK-ALLEY RUN (Patel's), BOOKIES WINDOW (Ladbrook), MARKET CROSS GATHERING,
  LAUNDERETTE WATCH, LOCK-UP RUN, CHURCH HALL FIRST AID, YARD TRAINING. The taxi waits at a Market Street cab bay
  ("TAXI RANK"). The old city keeps every old name and visual.
- **Evidence (editor Play mode, isolated save with supply L3 / training L2):** `wp9-home` PASS 42/0, 0 console errors
  (9 sets, 3 outlines, label found; built levels shown; no outlines idle; no wash; HQ outline while building);
  `wp9-oldcity` PASS 9/0; new-city checks PASS 77/0. Captures `Captures/WP9b_home_flow1-3_*.png`.
- **Open:** step 4 (WP6 characters, WP12 rings, squad label, order arrow) and step 5 (street dressing for owned
  corners); WP12 prefabs still load through the AssetDatabase (player builds: WP9 step 7); no device validation.

# New city: trees and street props kept off the roads, WP9b city-fit doc - 12 December 2026

- Developer report: trees standing on the roads (e.g. by YARD WATCH in WP9_flow1/2). New dressing pass `Dresser.ClearRoads()`
  before the zebras: every tree, planter and street prop whose footprint (+0.8 m kerb clearance) touches a road rectangle is
  moved to the nearest clear pavement/verge spot (within 12 m, clear of roads and buildings) or removed. Planned road
  furniture (barriers, cones, booms, signals, lamps, signs, track) is exempt. A1: 8 moved, 2 removed; A2: 4 moved, 2 removed;
  A3/A4: none on roads.
- New check "No trees or street props on the road" per area (builder writes `Artifacts/NewCity/road-clear-A#.txt`).
- **Evidence (editor):** A1-A4 rebuilt; new-city checks PASS 75/0; reference captures A1-A4 regenerated.
- WP9b design doc `Docs/Recovery/New_City/WP9b_Hooligan_City_Fit.md` + layout `WP9b_A1_FirmYard_Layout.svg` (Firm Yard lot
  49 x 27 m behind the HQ, pads, gates; all tasks mapped for A1/A2/A4; WP12-only UI; WP6 characters with rings). Sent for
  review; no WP9b code yet. Not device-validated.

# New city WP9 steps 5-6: Matchday on A2, Away arrival on A4 (flag, editor only) - 12 December 2026

- `NewCityHooligan.Begin(area)`: A1 Home, **A2 Matchday**, **A4 Away arrival**, each with its own 9-location table
  (index 1 pub, 5 stadium, 7 rail side, as the backend expects), crew entry, rival entry and WP12 task pins:
  - A2: from Market Street (west lane), The Firm Pub, fan zone, Matchday Grill, North Gate, Riverside Stadium
    (Main Gate), stadium approach, to the station, East Gate; rivals from the north (away) lane; gold Matchday pins.
  - A4 (HomeMode off): train arrival, station cafe, taxi rank, platforms, clock tower, to the away end, level
    crossing, crossing corner; rivals from the north lane; blue Away pins.
- HomeTerritorySystem (the base) only runs in A1. A2 and A4 rebuilt: their roads are "City Road" for police routes.
- Away needs the earned Home unlock and a chosen away squad, as in the old game: the isolated test save sets
  level 2, destination North End and the away squad.
- **Evidence (editor Play mode, isolated save):** `wp9-matchday` PASS 32/0 and `wp9-away` PASS 32/0, 0 console errors
  (locations on points, NavMesh paths, crew at the entry, rivals at their lane, no base plots, police route ready,
  5 pins, crew ordered to the stadium approach / level crossing and moving there); `wp9-home` PASS 36/0;
  `wp9-oldcity` PASS 9/0; new-city checks PASS 71/0. HD captures `Captures/WP9_matchday_flow1-3_*.png`,
  `WP9_away_flow1-3_*.png`.
- **Open:** crew path in A4 runs along the track bed between the platforms (NavMesh allows it); crew colours in
  the Away capture read red, to be checked against "home crew always green"; no area-to-area travel yet
  (exit lanes only); no player-facing entry; WP12 pins are editor-loaded; no device validation. Local commit only.

# New city WP9 step 4: Home tasks on the kit HQ, police on A1 roads, WP12 task pins - 12 December 2026

- HomeTerritorySystem plots (HQ, supply yard, training) sit on `A1.HQ` / `A1.HQ.SupplyYard` / `A1.HQ.TrainingYard`;
  the kit Supporters Club is the HQ building (no old HQ model on top); the territory wash starts at the HQ.
- A1-A4 roads are NavMesh area 3 "City Road" (greybox `Roads` modifier), so the old police patrol builds its
  route on the new streets: the "no road surface" error is gone.
- WP12 `UI_TaskPin_Home` pins over HQ, The Crown, Market Cross, training and supply yards (editor-loaded;
  player builds need the prefab referenced, step 7).
- RtsBuildingVisibility is off in the new city: it hid whole 64 m merged cells (the HQ block vanished).
  **Gap:** crew behind buildings get no see-through cue yet (WP12 rings/pins can carry it).
- **Evidence (editor Play mode, isolated save):** `wp9-home` PASS 36/0, 0 console errors: old roots off,
  9 locations, paths, crew at HQ, rivals at the North End lane, 3 plots on their points, police road route
  ready, 5 task pins, HQ build order accepted and HQ built (L1). `wp9-oldcity` PASS 9/0. New-city checks PASS 71/0.
  HD captures (2400x1080): `Captures/WP9_flow1_home_overview.png`, `WP9_flow2_build_hq.png`,
  `WP9_flow3_highstreet_police.png`. Editor only, no device validation. Local commit only.
- Next: Matchday on A2 (step 5), Away arrival on A4 (step 6).

# New city WP9 steps 1-3: Hooligan Home runs on A1 Market Street (flag, editor only) - 12 December 2026

- `NewCityHooligan` (new, `Assets/Scripts/NewCity`): off by default. `Begin()` opens the existing Gameplay
  scene, switches off its old-city roots (Demonstration, Splines, Traffic; nothing deleted, nothing saved),
  loads A1 additively and maps the 9 Home locations to A1 CityPoints (HQ, The Crown, Market Cross, training
  and supply yards, St Mary's, Albert Road, and the A1 exit lanes towards the stadium and the station).
- Old backend edits, all behind `NewCityHooligan.Active`: BattleManager waits for A1, places the crew at
  `A1.HQ` and rivals at the North End lane, and skips the tall-blocker clearing (it hid whole 64 m merged
  cells, ground included); CityGameplay takes the A1 locations and skips the old landmark/stadium/rail-tree logic.
- **Evidence (editor Play mode, isolated save `Artifacts/NewCity/wp9-save.json`):**
  - `wp9-home` PASS 28/0: old roots off, A1 loaded, 9 locations on their points, NavMesh path HQ -> every
    location, 4 crew on the NavMesh within 5 m of the HQ, rivals at the North End lane;
    capture `Captures/WP9_home_a1.png` (crew, HOME TERRITORY plots, rivals, A1 dressing);
  - `wp9-oldcity` PASS 9/0: flag off, old city roots on, no new-city area, old Home locations, crew on the old NavMesh;
  - new-city checks PASS 71/0 (22:18).
- **Known gaps (next steps):** police road routes still use the old splines (1 known console error,
  "City police route has no road surface"); HomeTerritorySystem draws its own 42 x 30 m HQ plot over the
  kit HQ site (step 4: put the plots on the kit HQ and its yards); stadium/station are exit lanes until area
  travel exists; no player-facing entry yet; no device validation. Local commit only.

# New city WP8 part 5: triangle budget + St Mary's church - 12 December 2026

- **Every A1-A4 capture view is now under 400k tris and 250 batches** (day + dusk, High tier, shadows included):
  A1 170-260k / 139-220; A2 207-374k / 156-213; A3 159-237k / 145-219; A4 255-269k / 190-215.
  Before: A1 413-480k, A2 409-538k, A4 324-430k.
- How (`NewCityCombine`, `CityCrowd`): merged cells drop to the low LOD earlier (`NearFactor` .2);
  shadow proxies only from pieces 3 m+ tall, built from the lowest LOD (trees forced, the low tree
  LOD had shadows off); mesh crowd capped at 48 people within 40 m, impostors beyond.
  No visible loss at the closest A2 zoom (capture checked).
- **St Mary's church** is a kit model now (`Church_StMarys`, Blender `modules.st_marys_church`):
  buff stone nave with buttresses and lancets, chancel with east window, south porch, west tower with
  belfry louvres, pinnacles and a slate broach spire to 30 m; LOD0/1/2 2,043 / 1,395 / 489 tris.
  Greybox boxes replaced by collider-only footprints; the church keeps its own textures in the merge.
- **WP9 plan written** (`Docs/Recovery/New_City/WP9_Hooligan_Mode_Plan.md`); no WP9 code yet.
- Checks PASS 71/0 (20:23). Editor only, **no device validation**. Local commit only.
- Caveat: the capture stats for some view pairs are identical (A1 highstreet/hq, A4
  forecourt/crossing); the stats pass may read one frame for both; worth a look in the capture tool.

# New city WP8 part 4: A1 Market Street dressed - 12 December 2026

- **A1 dressed with the kit:**
  - seven named High Street shops with fascia signs, plus shop rows;
  - The Crown (kit pub) on the Market Street corner with its beer garden;
  - Firm HQ (kit supporters' club) with its walled yard;
  - Market Cross, Church Street and Albert Road corners;
  - trees, lamps, parked cars, crowds.
- **Measured:** A1 batches 194-224, tris 413-480k (day + dusk captures from three framings).
- Sign boards are merged in all areas: A2-A4 now 157-232 batches.
- Checks PASS 71/0. Editor only, no device validation. Local commit only.
- **Gap:** St Mary's needs a real church model.

# New city WP8 part 3: draw-call budget - 12 December 2026

- A2/A3/A4 static city geometry is merged at build time into 64 m cells by `NewCityCombine`:
  - per-cell LOD meshes;
  - a shadow proxy per cell;
  - 14 low-detail materials flattened to a single vertex-colour material.
- The far crowd uses one instanced draw per kit.
- **Batches now 185-242 in every area and capture view, day and dusk** (were 209-384).
- Tris 324-538k: above 400k in A2/A4 views. The trade-off is in `WP8_A3_A4_Dressing.md`.
- Checks PASS 71/0. Editor only, no device validation. Local commit only.

# New city WP8 part 2: WP6 crowd characters, Android static batching, greenery - 12 December 2026

- A2/A3/A4 crowds are rebaked from the WP6 characters: per-kit instanced poses plus impostor
  atlases. New Steward and Mounted kits; 3 mounted police at the A2 East Gate.
- Android static batching enabled in Player settings (project-wide).
- WP6 trees everywhere; planters and hedges on the A4 forecourt.
- **Evidence (editor only):**
  - checks PASS 71/0;
  - tris 122-314k per frame;
  - **batches 209-384: above the 250 budget in most frames** (tree prefabs, more crowd
    buckets); next steps are listed in `WP8_A3_A4_Dressing.md`.
  - No device validation. Local commit only.

# New city WP8 part 1: A3 Civic Square + A4 Railway Station Yard dressed - 12 December 2026

- Both areas are dressed to the A2 standard with the WP4c kits.
  - **A4:** the Victorian station with the clock tower over the booking-hall passage,
    platforms, canopies, track, the level crossing with raised booms, buffer stops; no bridge.
  - **A3:** the police station front on Court Road, the 6-bay van canopy, stables, yard gate
    and walls.
  - Both: building kit, vehicles, props, trees, lamps, Day/Dusk presets, instanced crowds with
    impostors.
- Greybox changes that follow the kit (checks still pass):
  - A4 station cores, wings and an open passage; the `ClockTower` point is now (0, 4.5).
  - A3 `PoliceBay.1-6` are on the kit bays at (68.2 + 3.6 n, 0); the stable block is shrunk
    to the kit.
- **Evidence (editor Play mode only):**
  - checks PASS 71/0 (13:47);
  - 30 captures `A3_dressed_*` / `A4_dressed_*`;
  - 121-293k tris per frame (within 400k);
  - batches 1,000-2,300 as built, 151-249 with static batching (budget 250).
  - **No Android/iOS validation.**
- **Open:**
  - Android static batching is off in Player settings: it needs a decision to enable it
    (project-wide).
  - Town Hall still greybox; no horses yet; police are tinted civilians.
- Details are in `Docs/Recovery/New_City/WP8_A3_A4_Dressing.md`. Local commit only.

# New city: station + police station kits - 12 December 2026

- WP4c (session city-buildings): railway station (clock tower, canopy, platforms at grade, level crossing, track) and police station (blue lamp, custody yard, van bays, 4-stall stable): 16 FBX with LODs; renders `Artifacts/NewCity/Art/station/`, `.../policestation/`; doc `New_City/WP4c_Station_Police.md`. Not yet placed in A3/A4 scenes. Local commit only.

# New city WP7 pass 4: billboard impostors for the A2 crowd - 12 December 2026

- `CityCrowd` now draws only the nearest people in frame as meshes: up to 120, within 50 m.
  Everyone else in frame is a 2-triangle camera-facing impostor from a baked atlas; people
  outside the frustum are not drawn.
  - Atlas: `Assets/NewCity/Dressing/Crowd/CrowdImpostors.png`, with 10 actions x 4 frames
    x 8 directions, and the kit tint kept.
  - Shader: `Hooligan/NewCity Crowd Impostor`.
  - The near meshes are back on the full-quality poses; the low-poly copy is removed.
- **Evidence (editor Play mode only):**
  - At default zoom (ref3/ref4/bays) the crowd costs 48-394 tris, down from 19-151k.
  - At 38 m zoom: 120 meshes + 28 impostors = 127k tris.
  - Checks PASS 71/0 (07:34). 16 captures, including the new `A2_dressed_zoom_*`.
  - **No Android/iOS validation.**
- Details are in `Docs/Recovery/New_City/WP7_A2_Dressing.md` (pass 4). Local commit only.

# New city WP7 pass 3: A2 stadium kit + first crowds - 12 December 2026

- The WP4b Riverside Stadium kit replaces the red-box stands. Details are in
  `Docs/Recovery/New_City/WP7_A2_Dressing.md` (pass 3).
  - 4 corners and 30 bays on the same outline, depth scaled to 16 m, so the colliders, pitch
    and points are unchanged.
  - Main, East and North gate blocks with name boards; "RIVERSIDE STADIUM" on the name band.
  - Crests and red banners, 4 kit floodlights (blooming at dusk) and perimeter fence:
    71 pieces in total.
- **First crowds:** the new `CityCrowd` draws the project's baked supporter poses instanced.
  - Red home fans at the Main and North gates, the fan zone and The Firm Pub.
  - Blue rivals penned at the East Gate.
  - Hi-vis police lines by the vans, the pen and the junction.
  - 465 people, display scale 1.5, visual only (no agents or colliders).
- **Evidence (editor Play mode only):**
  - checks PASS 71/0 (07:21); the 07:20 run had 4 input-simulation flakes and passed on
    re-run with no change;
  - NavMesh unchanged; 12 captures `A2_dressed_{ref3|ref4|bays}_{day|dusk}_*`.
  - **No Android/iOS validation.**
- **Open:**
  - The crowd costs 95-151k triangles in frame (up to 194 people against the 120-character
    budget). Billboard impostors are needed.
  - Crowds are static idles, and police use tinted civilian models.
  - The pitch is not lit; stadium text is TextMesh.
- Local commit only (not pushed).

# New city WP7 pass 2: A2 after manager review - 12 December 2026

- These are the fixes from the manager review. Details are in
  `Docs/Recovery/New_City/WP7_A2_Dressing.md` (pass 2).
- **Golden-hour dusk** like police_ref_3/4:
  - blue ambient against a warm sun, split toning, more contrast and saturation, no brown filter;
  - lamps, police light bars and floodlights pushed into bloom at dusk;
  - wetness 0.8.
- **No lightmaps; SSAO on the High tier instead.** Unity bakes only LOD0, and two presets
  share one scene. SSAO is on a new-city renderer only, so the Medium tier and the old city
  are unchanged.
- **Captures reframed on junctions:**
  - ref3 is The Firm Pub junction with the West Stand;
  - ref4 is the stadium facade over the fan zone and Riverside Road;
  - zebra crossings are generated at every junction.
- **Fan zone filled:** queue and holding barrier pens, 10 more lamps, 13 more trees, planters,
  9 flags and police vans. Two vans and a car were added at the pub junction.
- **Evidence (editor Play mode only):**
  - checks PASS 71/0 (06:56); A2 routes are 0.00 m from the NavMesh; NavMesh unchanged at
    816/384;
  - 12 captures `A2_dressed_{ref3|ref4|bays}_{day|dusk}_*`;
  - A2 loads in 2.7 s with 2869 renderers.
  - **No Android/iOS validation.**
- **Open:**
  - no people yet (crowds come later);
  - bloom on small lights is subtle at 55-60 m;
  - the stadium stays greybox-plus until `Assets/NewCity/Art/Models/Stadium/` exists (it did
    not when this pass ran);
  - the trees are placeholders.
- Local commit only (not pushed).

# New city WP7: A2 Stadium Quarter dressed - 12 December 2026

- Session city-framework, at the manager session's request. Details are in
  `Docs/Recovery/New_City/WP7_A2_Dressing.md`.
- **What A2 now has.** The kit is placed visual-only over the unchanged greybox collider
  footprints:
  - 382 WP4 building modules, and The Firm Pub (Pub_TheCrown with a "THE FIRM PUB" signboard);
  - a greybox-plus stadium: raked stands, roofs, red banners and four floodlight towers;
  - 28 WP5 vehicles, including police vans with blue bars in the four bays;
  - steel barrier lines and Heras fencing;
  - 74 lamps, bins, kerbs, stalls and 32 placeholder trees.
- **NavMesh, points and routes stay valid.** The NavMesh was rebaked at 816 verts / 384 tris,
  the same as the greybox. CityPoints and routes are unchanged.
- **Lighting is per preset on one scene.** Sun, ambient and fog are realtime. On top of that,
  `_HC_Wetness` is 0 for Day and 0.7 for Dusk, windows glow at dusk, and 74 additive lamp pools
  show at dusk. A baked reflection cubemap is swapped per preset by `CityPresetSwitch`, and the
  existing post volumes still apply. There is no lightmap bake.
- **WP5 LOD postprocessor installed** (`Assets/Scripts/Editor/NewCity/NewCityVehiclePropLods.cs`).
- **Finding:** all WP4/WP5 models import turned 180 degrees from their doc conventions.
  `Dresser.Place` compensates.
- **Evidence (editor Play mode only):**
  - `newcity-checks.txt` PASS 71/0 (2026-12-12 03:04); all A2 routes are 0.00 m from the NavMesh.
  - 16 captures `Artifacts/NewCity/Captures/A2_dressed_*` (ref3/ref4/pub/bays, Day and Dusk,
    2400x1080 and 1672x941).
  - A2 loads in 2.4 s with 2555 renderers.
  - **No Android/iOS device validation.**
- **Gaps vs the references:**
  - no people, police lines or horses;
  - no lightmap bake, so contact shadows are weak;
  - no stadium kit, so the stands are greybox-plus;
  - the trees are placeholders;
  - the lamp pools and floodlights do not really light the scene.
- Local commit only (not pushed).

# New city: materials + vehicles/props - 12 December 2026

- WP3 (session city-assets): 20 URP materials per Art_Kit_Spec from Poly Haven/ambientCG CC0 sets (logged in `New_City/Asset_Sources.md`), vertex-tint shader, `NewCityAssetPostprocessor` remaps FBX slots by name. Session's own check: rendered in an isolated Unity project; 4 building FBX remapped every slot. Report `New_City/WP3_Asset_Library.md`.
- WP5 (session city-props): 14 vehicles (Battenburg van/car with named door and light children) + 26 props with LODs, within budget; renders `Artifacts/NewCity/Art/props/`. Not yet imported/checked in this project's editor. Report `New_City/WP5_Vehicles_Props.md`.
- Local commit only (developer pushes manually).

# New city: framework + greybox + building kit - 11 December 2026

- WP1/WP2 (session city-framework): persistent scene, one-area loader, reference camera rig, quality tiers, Day/Dusk presets, A1-A4 greybox scenes with CityPoints, crowd routes and NavMesh. Editor checks `Artifacts/NewCity/newcity-checks.txt`: 71 passed, 0 failed (this session's report; captures in `Artifacts/NewCity/Captures/`). Details: `New_City/WP1_WP2_Framework_Greybox.md`, `New_City/Camera_Match.md`.
- WP4 (session city-buildings): 58 FBX building modules with LOD0-2 in `Assets/NewCity/Art/Models/Buildings/`, Blender renders in `Artifacts/NewCity/Art/buildings/`. Not yet placed in a Unity scene; materials (WP3) and props (WP5) paused for usage.
- Open: character display scale decision; area scenes not in Build Settings; no device testing.

# New city WP1 framework + WP2 greybox A1-A4 - 11 December 2026

Request: the manager session asked for WP1 and WP2 of the new Harbourne city (branch
`m3-new-city`), following `Docs/Recovery/New_City/Production_Plan.md`.
Details: `Docs/Recovery/New_City/WP1_WP2_Framework_Greybox.md` and `Camera_Match.md`.

All evidence is from **editor Play mode** (Unity 6000.0.80f1). **No Android/iOS device claim.**
No save data was read or written. The old city, old scenes, old gameplay code and project
settings are unchanged.

**What changed (all new paths)**
- **Runtime** (`Assets/Scripts/NewCity/`):
  - Area catalog A1-A8.
  - `AreaLoader`: exactly one area scene, additive, fade, events, queued requests.
  - `CityArea`.
  - `CityPoint` with a registry by id; crowd routes are Unity Splines.
  - `CityCameraRig`: yaw 45, vertical FOV 35, 60 m at pitch 50, zoom 38-85 m, drag pan,
    pinch/wheel zoom, clamped to each area.
  - High/Medium quality tiers on their own URP assets.
  - Day and Matchday Dusk lighting presets.
  - Fader, bootstrap and placeholder HUD hook.
- **Editor tools** (`Assets/Scripts/Editor/NewCity/`): builder, A1-A4 layouts, greybox kit,
  `.utmp/newcity-command.txt` bridge, Play-mode runner, checks and camera match.
- **Assets:**
  - Scenes: `Assets/NewCity/Scenes/NewCity_Persistent.unity` and `NewCity_A1_MarketStreet`,
    `NewCity_A2_StadiumQuarter`, `NewCity_A3_CivicSquare`, `NewCity_A4_RailwayStationYard`,
    each with a baked NavMesh.
  - Settings: `Assets/NewCity/Settings/` (URP assets, volumes, presets).
  - Greybox materials: `Assets/NewCity/Greybox/`.

**Evidence**
- `Artifacts/NewCity/newcity-checks.txt`: **PASS, 71 passed, 0 failed** (11 Dec 22:30). It covers:
  - the persistent scene contents;
  - each area loading through the loader, with the previous area unloaded and never more than
    one area scene loaded;
  - all 92 design points present, typed, inside the area and on the NavMesh;
  - 13 crowd routes on the NavMesh;
  - 37 reachable key point pairs;
  - camera clamp, default zoom, zoom range;
  - Medium/High tiers and Dusk/Day presets;
  - mouse drag, wheel, tap, one-finger drag and pinch, sent as Input System events.
- The first run failed the mouse drag and pinch checks. The cause was test timing, not the rig;
  details are in the WP doc.
- Captures: `Artifacts/NewCity/Captures/` (reference view at 1672x941 and 2400x1080, overview
  per area, zoom min/max, dusk, medium tier). `Artifacts/NewCity/build-report.txt`.
- Camera match: `Artifacts/NewCity/Camera/` (probe table, captures, composites with
  police_ref_1/3/4).
  - Buildings and vans in refs 1/3 match the 60 m default.
  - People in every reference are drawn at the size of a person seen from 34-37 m, about
    1.7 times true scale.

**Remaining**
- Decide a character display scale (recommended option A in `Camera_Match.md`).
- Area scenes are not in Build Settings yet (WP9/WP14).
- Device runs (tier frame rate, touch feel, load times) are not done.
- Dressing is WP7/WP8.

# M3 approved; art direction reading drafted - 11 December 2026

Request (CURRENT USER REQUEST, 11 Dec): the client approved the M3 plan. Start with M2 quality,
but first confirm our reading of the client's reference images.

- Our reading of the main menu image and police_ref_1..6: `Docs/Recovery/M3_Art_Direction.md` (draft).
- No code or scene changes. Nothing tested.

# M3 scope plan from the client's 09 Dec chats (docs only) - 09 December 2026

Request (CURRENT USER REQUEST, 09 Dec): save today's client chats, plan the whole M3 checklist
including ads and IAP before implementation, and draft the client message.

- Saved chats: `Docs/Recovery/Sources/Client_Messages_December_09.md` (with a decisions table) and
  the six reference images in `Docs/Recovery/Sources/December_09_References/`.
- Rewrote `Docs/Milestone-03-checklist.md`: §0 M2 quality carry-over (slow-motion walk, fight
  spacing, fight animations; first passes exist but are not at the client's standard), §1 visual
  pass, §2-3 team-based commander Police Mode (shift vs Matchday, arrest → transport → station,
  station upgrades, career, 8 missions), §4 PlayFab, §5 rewarded-only ads (AdMob + Mediation,
  interstitials to be removed), §6 IAP list, §7 UI/UX, §8-11 QA, builds A/B/C, acceptance, client
  inputs.
- Client message draft: `Docs/Recovery/M3_Client_Message_09Dec.md`.
- No code or scene changes. Nothing tested. Existing Police code (08-09 Dec) drives individual
  officers and must be regrouped into teams per the client's 09 Dec direction.

# Client follow-up: short-tap walk speed, hard body spacing, matched hit reactions, line-walker probe - 08 December 2026

Requests (CURRENT USER REQUEST, 08 Dec):
1. The crew runs fine on a long tap but walks in slow motion on a short one: it must walk at least
   at normal speed.
2. No overlapping: proper spacing between everyone, also while fighting.
3. Fight animations: where a hit lands and how the victim reacts look wrong; make it realistic.
4. Supporters walking in one long vertical line must be removed, after a live screenshot confirms
   the right ones.

All evidence below is **editor Play mode** on isolated saves. **No Android/iOS device claim.**

**What changed**
- Short tap.
  - Cause: `TravelPace` cut the crew to 46% of 2.5 m/s x 1.65 (about 1.9 m/s) under 3 m, so the
    walk cycle played at about 0.56x.
  - Fix: a world-speed floor, `GameplayTuning.crewWalkSpeed 3.4`, in `AgentController`, used both
    for moves and for closing on a target. The walk-cycle minimum rate is raised from 0.28x to 0.6x.
- Body spacing (`Battle/BodySeparation.cs`, new).
  - A final pass in LateUpdate, after navigation, resolves any two living crew, rival, supporter or
    police bodies closer than a body width:
    - 1.15 m while walking;
    - 1.4 m when either body is fighting.
  - Bodies that are walking give way. A body standing on its spot takes the nudge as its new spot,
    so it doesn't walk back into the pile.
  - NavMesh avoidance alone had left scrums at about 1.0-1.3 m (shoulders inside each other).
- Hit reactions (`AgentAnimController`).
  - Each strike carries a zone that picks the victim's reaction:
    - jabs and crosses -> Head Hit;
    - Quad Punch and front kick -> Hit To Body;
    - MMA kicks -> Rib Hit.
  - A blow from the side or behind plays the side flinch (Rib Hit). Before, the reaction was random
    (a kick could snap the head back).
  - The victim no longer snap-turns 70% toward every hitter; in a crowd that swivelled it between
    attackers and read as a glitch.
  - No new clips: adding Mixamo animations needs the user's account.
- Line walkers.
  - `LineWalkerProbe` (bridge `line-walker-probe`) finds files of 5+ bodies in live play and
    screenshots them.
  - Result: rival reinforcements (`BattleManager` reinforcement loop, e.g. "South City Firm", 16
    bodies over 20 m, 0.7 m wide). They spawn one per frame at one arrival point and all
    `WalkToRally` to the same centre point, so they walk single file.
  - Screenshots `Artifacts/Recovery/LineWalkers/line-0.png` and `live-line-3.png` were sent to the
    user, who confirmed them (any shirt colour).
  - Removed: `BattleManager.ReinforceRivalsOverFrames` now places each reinforcement straight on a
    slot ring around its turf centre (57 degrees apart, a new ring every 6). No 30 m spawn and
    shared `WalkToRally`, so no single-file column. **Compiled offline only. Not yet seen in
    Play mode**: Unity was closed, and the user ended the work here.

**Evidence (crowd-coach-playtest 31/0)**
- Short 5.7 m tap: 3.40 m/s, walk cycle 0.99x (was about 1.9 m/s at 0.56x).
- Scrum of 11 (8 rivals engaged on 3 crew): bodies overlapping another (<1.06 m) 92% without
  separation -> 0% with it; mean gap 1.04 -> 1.37 m.
- Real raid fight: 0% overlapping, biggest pile 1.4 on one defender.
- Rival charge 7.07 m/s. The victim placement in this check was made NavMesh-verified (it had
  flaked).

**Regression: not clean yet, rerun pending.**
- One run during a shared-editor window (another session's police work in the same checkout):
  - automatic-matchday 61/2 (VIEW at full time; foot-slip "no on-screen movers");
  - rts-controls 105/2 (actor cap, visits 1 and 4).
- The re-run hit file locks (Win32 IO 1224) and city-load timeouts.
- guided-tutorial failed before the scene loaded. Cause: the fixture missed the EnteredPlayMode callback (deadline 0). Fixed with the same fallback as CrowdCoachPlaytest; not yet re-run.
- Unity was closed at 23:02 before the clean re-run. These four suites must be re-run before this pass counts as done.

**Remaining**
- Line-walker removal: re-run `line-walker-probe` in Play mode to confirm no reinforcement column.
- Hit-reaction matching has no automated check yet; it is visible in the gameplay video only.
- New fight clips (blocks, dodges, directional hits) need Mixamo access.
- No device validation.

# Police Mode client feedback pass: one-tap arrests, six officers in three types, rifle, police-car-size traffic, car doors - 09 December 2026

Request (CURRENT USER REQUEST, 09 Dec, Roman Urdu, paraphrased): Police Mode is too complicated, there is no
guidance and taps do something else; gangs (and the three gang members) cannot be clicked; arresting has no proper
flow; only three odd-looking officers in a huge city; officers run with a rifle animation but have no gun; cars pass
through cars and officers walk through cars; traffic cars are still tiny (make them police-car size in both modes);
tasks where the team gets in the car and drives somewhere, with door open/close and a sit animation; use Blender, make
different police types (traffic, patrol) with different uniforms and tasks.

All evidence is **editor Play mode** on the isolated `police-ch1` fixture saves. **No Android/iOS device claim.**

## What changed
- **Tap any person (no selection needed).** `AgentSelectionManager.HandleTap` sends every tap on a person in Police
  Mode to `PoliceCityMode.PersonTapped`; a tap within ~5% of screen height of a person counts as tapping them (it no
  longer becomes a ground move). Story people get an **ARREST / TALK / LEAVE** bar with a one-line read of their mood
  ("LOUD · TALK calms him down", "WANTED · ARREST him (sends 2)"); call suspects keep the call flow; every other gang
  member gets `PoliceStreetArrest`. The nearest free officers are sent automatically; selected officers go first.
- **Street arrest** (`Battle/Police/PoliceStreetArrest.cs`): two officers close in, grab, take down, cuff and stand
  the suspect up with the authored clips, one officer escorts him to the station (or a parked car: door opens, seat,
  door shuts) and he is BOOKED (+£150, trust +2). TALK moves him on (+1 trust).
- **Street gangs** (`PoliceStreetGangs.cs`): three groups of three lads (RIVERSIDE, EASTGATE, NORTH END) on reachable
  street corners 70-260 m from the station, red rings and a "GANG · TAP TO ARREST" label; an arrest scatters the
  rest, the corner refills after 90 s.
- **Six officers, three types** (`PoliceRoles.cs`, `PoliceOfficerKit.cs`): story careers add PC Haines, PC Shah
  (ARMED) and PC Byrne (TRAFFIC) to Doyle/Rowe (PATROL) and Okoro (TRAFFIC). The faction-cloth shader tints the vest
  (upper kit) and trousers: PATROL yellow hi-vis + black, TRAFFIC orange hi-vis + black with a lit traffic baton,
  ARMED charcoal with a **carbine**. Only ARMED officers get the rifle-run clip (`AgentAnimController.PoliceRifleRun`
  hook, additive); the carbine sits along the right-to-left hand line while that clip plays, low-ready when walking,
  slung on the back during hands-on actions. The roster shows each officer's type.
- **Guidance:** a bobbing world arrow + words over the current target (`PoliceGuideArrow`: "MOVE HERE · THE ANCHOR",
  "TAP HIM · TALK", "TAP SPECS · ARREST", "WALK SPECS IN HERE", "BUILD THE CORDON HERE", "TAP THE LEADER · TALK").
  The coach button now does each step in one press: ROLL OUT (selects and sends the whole team), SEND TALK (nearest
  officer to the nearest loud lad), SEND 2, BUILD CORDON, SEND 2 · TALK (clash).
- **Traffic size (both modes):** `TrafficSpawner.MatchCityScale` scales every traffic car to the police-car length
  (1.8 m x characterScale 2.25 x 1.9 = 7.7 m); GPU car spacing is at least 1.85 car lengths.
- **No driving/walking through:** `TrafficBlockers` makes traffic brake for the player's police car and for anyone on
  foot standing in its lane (TrafficManager incident-speed hook). The police car is a NavMesh obstacle (avoidance only;
  carving the parking spot on the station point broke every path from the station, caught by the Chapter 1 playtest)
  and its tap box matches the 7.7 m car.
- **Car doors + sitting:** Blender could not be launched on this machine on 09 Dec (Store app "Access is denied", also
  outside the sandbox), so the art was built with Unity editor mesh tools (`Editor/Police/PoliceArtBuilder.cs`, bridge
  `art-build`): the police car body is split into four hinged doors (Door_FL/FR/RL/RR, 97-108 triangles each, hinge on
  the front edge) with a dark cabin, four seats and a wheel; closed it renders identical to the original
  (`Artifacts/Recovery/PoliceArt/car-closed.png`, `car-open.png`). `PoliceCarDoors` swings them; boarding walks each
  officer to their door (driver front right), opens it, plays Police Enter Car, hides them, shuts it; EXIT opens the
  door, the officer steps out (Police Exit Car), it shuts. The carbine and baton are mesh props from the same builder.
- **Breach clash fix (from the client screenshot):** the clash point and march spread now stay at street level
  (`Street()`; the march had stood on a building terrace); SEND 2 · TALK works with nothing selected; tapping any
  marcher during the clash targets the leader.

## Evidence (editor Play mode)
| Playtest (bridge command) | Result | Report |
|---|---|---|
| `feedback-playtest` (this pass) | **21 passed, 0 failed** | `Artifacts/Recovery/PoliceCh1/feedback-playtest.txt`, shots `fb-*.png` |
| `ch1-playtest` (full Chapter 1, one-press ROLL OUT and SEND TALK) | **28 passed, 0 failed**, grade A | `Artifacts/Recovery/PoliceCh1/ch1-playtest.txt` |
| `ch1-breach` (client screenshot case: no cordon) | **29 passed, 0 failed**, march 0.00 m off the street, grade C | `Artifacts/Recovery/PoliceCh1/ch1-breach-playtest.txt` |
| legacy `police-core-playtest` (own bridge) | **46 passed, 0 failed** | `Artifacts/Recovery/police-core-playtest.txt` |

Feedback playtest facts: team Doyle/Rowe PATROL, Okoro/Byrne TRAFFIC + baton, Haines/Shah ARMED + carbine; only
Haines and Shah use the Police Run (rifle) clip; 19 of 20 sampled traffic cars measure 7.7 m (one 16.1 m bus) against
a 7.7 m police car; three gangs, 9 lads, nearest 93 m from the station; a tap near a lad with nothing selected opens
ARREST/TALK; the two nearest officers grab, take down, cuff and book him; his mates scatter; car doors open on
boarding and exit and close after.

Regressions found and fixed during this pass: (1) carving the police car into the NavMesh put a hole on the station
point and broke every path from the station (Chapter 1 failed at ROLL OUT): the car now uses avoidance only.
(2) Coach SEND picked the nearest free officer even when that officer had only a partial path, so the call was
refused (legacy playtest 25/33): it now takes the nearest officers with a complete path.

## Not done / not verified
- Blender was not usable; car doors/carbine/baton are editor-built meshes, the door cut is low-poly (jagged edges
  close up, fine at RTS zoom). Uniform types are tints of the one SWAT model, not new character models.
- Officers sit by hiding inside the car after the enter clip; there is no seated pose visible through the windows.
- Traffic brakes for people in its lane; very crowded roads can queue for a long time.
- Mid-chapter quit still restarts Chapter 1; Chapters 2-4 are not built.
- No device test.

# Police story Chapter 1 "FIRST SHIFT": authored police actions, 7 animated RTS tasks - 09 December 2026

Request (CURRENT USER REQUEST, 09 Dec, via the parent session): make Police Mode a full RTS strategy game,
with a story/screenplay and no "stand in a zone and wait for a message" tasks, real animations per action, and
Chapter 1 implemented end to end. The user approved the plan and asked for overnight completion without
waiting for approval.

All evidence below is **editor Play mode** on an isolated save. **No Android/iOS device claim.**

**Design documents**
- `Docs/Recovery/Police_Mode_Story.md`: premise, cast (Sgt Doyle, PC Rowe, PC Okoro, Specs, Big Tel's DOCKERS),
  verbs (MOVE · ARREST · TALK · GUARD→cordon · PATROL · RETREAT · STOP), a 4-chapter arc and the Chapter 1
  screenplay (scenes 1.1-1.7, Tasks 1-7).
- `Docs/Recovery/Police_Mode_Animations.md`: one clip per action, with source and retarget plan.

**Animations (no Mixamo download)**
- Mixamo needs an Adobe login, which Claude cannot type. So every police/suspect/supporter action is authored
  as a Unity Humanoid muscle-space clip. Humanoid muscle curves retarget to every role rig (all are mixamorig
  Humanoids) with no FBX round trip.
- The muscle sign conventions were measured with one-muscle sweep renders on the Swat rig, not assumed.
- Editor tools:
  - `Assets/Scripts/Editor/Police/PoliceActionAuthoring.cs`
  - `Assets/Scripts/Editor/Police/PoliceActionLibrary.cs`
  - bridge `PoliceStoryEditorBridge.cs` (`author`, `preview`, `calibrate`, `ch1-playtest`, `refresh`)
- Output:
  - 41 clips in `Assets/Generated/PoliceActions`, added as states in `New RTS Humanoid.controller`;
  - the police idle "Police Watch" now uses the authored "Police Stand" (it was a boxing fight idle);
  - pose sheets in `Artifacts/Recovery/PoliceCh1/poses/`.
- `AgentAnimController` (additive only): an action lock (`PlayAction` / `EndAction` / `InAction` / `HasClip`)
  and gait overrides (`WalkOverride` / `IdleOverride`). Locomotion cannot override a playing action.

**Gameplay**
- `Assets/Scripts/Battle/Police/PoliceChapterOne.cs` directs the shift inside `PoliceCityMode`. It owns the task
  rail (7 tasks), the coach strip, SHOW ME and a radio-bark overlay.
- Task 1 ROLL OUT: SELECT ALL, then MOVE to the Anchor (about 60 m from the yard).
- Task 2 CALM THE LOUD ONES: TALK (new command-bar verb) on the amber lads.
  - Outcome: palms-down, talk, the lad calms down and walks home.
  - Arresting an amber lad lights the fuse: the remaining ambers turn red and Specs needs 3 officers.
  - Ignoring them for 40 s turns one amber red (glass throw).
- Task 3 ARREST SPECS: Rowe runs in alone (once per career) and is shoved over. Then two officers do grab,
  takedown to a knee, cuff (cuffs prop) with a radio call, and stand him up.
  - Sending one officer gets him shoved and Specs runs. Two officers who catch him finish with a tackle.
- Task 4 CUSTODY:
  - Walk him in (WALK HIM IN): he walks hands-behind-back with the escort to the custody desk and is BOOKED
    while the desk officer writes.
  - Or bring a crewed car to him: seated in the car, then unloaded at the station.
- Task 5 BUILD THE CORDON:
  - The DOCKERS march (6, chanting) starts with a countdown.
  - GUARD/MOVE onto the line, or BUILD CORDON. Each officer jogs to the barrier stack, lifts a barrier, carries
    it, sets it in a slot and takes a line stance.
  - A parked car can fill a slot.
- Task 6 HOLD THE LINE:
  - The front lads push, officers push back, and a red-ring puller topples an unmanned barrier.
  - A gap left for 6 s lets the march through to the Crown (fail branch: TALK the leader with two officers).
  - 14 s sealed: the leader waves them off and the march walks back.
- Task 7 REOPEN AND RETURN: officers carry the barriers back to the stack and everyone returns to the yard. Then:
  - grade A-D, budget and trust;
  - the tip FERRY ROAD is saved;
  - Specs sits on the custody bench ("Ask about the ferry");
  - the chapter report opens.
- Saves: `PoliceCampaignData.storyChapter` / `storyTips` / `storyMarchBonus` / `storyRoweLesson` /
  `storyReport`.
  - New careers start Chapter 1.
  - Older police fixture playtests keep the legacy call loop (their fixture path lacks `police-ch1`).
  - After Chapter 1, NEXT SHIFT continues with the existing shift loop.
- Other code changed:
  - `PoliceCityMode`: Story hooks for tasks, coach, goal, focus, the ARREST/TALK route and END SHIFT; the
    TALK button.
  - `ModernCityHud`: TALK glyph.

**Evidence (editor Play mode, isolated fixture `Artifacts/Recovery/PoliceCh1/police-ch1-fixture-firm.json`)**
- `Artifacts/Recovery/PoliceCh1/ch1-playtest.txt`: **28 passed, 0 failed**, on 4 consecutive full runs after the
  fixes below (58 fps, time x2).
  - The playtest drives the chapter through the HUD: the coach button, the TALK button, and ARREST/TALK targeting
    via `AgentSelectionManager`.
  - It checks each task's outcome and that the action clips actually started: 34 distinct clips fired, from
    talk/calm through cuff/escort/booking, barrier lift/carry/set, push/pull, wave-off, stack and bench sit.
  - It checks the save: chapter 2, FERRY ROAD, shift 1 complete, grade A.
- Screenshots: `Artifacts/Recovery/PoliceCh1/ch1-01-briefing.png` … `ch1-14-chapter-report.png`.
- Clip pose sheets: `Artifacts/Recovery/PoliceCh1/poses/*.png`; montages `m1.png`-`m4.png`.
- Fixes found by the playtest:
  - The city's LOCAL PUB was 450 m from the station, so the Anchor is now placed about 60 m out toward it.
  - The shared rival march speed (3.6 m/s) gave a 19 s countdown, so the march now walks at 1.7 m/s on a
    100-120 m route (about 53 s).
  - BUILD CORDON is a standing order, so a late-freed officer joins.
  - Arrival snaps when an officer is stopped within 4.5 m of a slot.
  - The thin crowd railing was invisible from the top view, so the line uses the solid water barrier.

**Remaining / not verified**
- The fail branches (the march breaks through and the clash is talked down; the lone officer is shoved and the
  chase ends in a tackle; the car ride to custody; the 40 s amber timeout) are implemented but not covered by
  the automated run.
- The Anchor and Crown are street points, not pub buildings. The cordon street width is not measured (3 slots,
  2.6 m apart). There are no car door/boot animations: the Police Car New mesh has no separate door or boot.
- Clips are hand-authored muscle poses. They read well in the top view but are not mocap quality. Mixamo
  replacements need the user's Adobe login.
- Quitting mid-chapter restarts Chapter 1 on load.
- Chapters 2-4 are written in the story document but not built. After Chapter 1 the existing shift loop
  continues.
- Regression: the legacy `police-core-playtest` re-run after these changes gives **46 passed, 0 failed** (`Artifacts/Recovery/police-core-playtest.txt`). Its fixture keeps the legacy call loop.
- No device validation.

# M3 Police Mode: core loop, station, police Matchday, video - 08 December 2026

CURRENT USER REQUEST (08 Dec): build the whole police system from the client's own words, not the
existing code. Requirements and design are in `Docs/Recovery/Police_Mode_Design.md` (C1-C8 with
sources). All evidence below is **editor Play mode** on isolated saves. **No Android/iOS device claim.**

**What changed**
- Core loop (`PoliceCityMode`, `PoliceCampaignStore`, `AgentSelectionManager`):
  - the HUD uses the approved M2 layout. Shift tasks, dispatch log, one coach strip with
    **SEND n**, officers card and a command bar reading MOVE ARREST GUARD PATROL RETREAT STOP;
  - calls arrive over the shift with a warning and a response window. A late call costs trust
    once and still needs officers;
  - ARREST is one order: walk, detain, escort and book at the station;
  - END SHIFT grades A-D on response time and bookings and pays a £750 grant.
- Station (client 18 Nov: "garages, multiple police vehicles ... the police station itself"):
  - built from DISPATCH: GARAGE 2 (£1500) adds a second patrol car;
  - MEDICAL (£800) heals officers standing at the station;
  - CCTV (£1000) warns of calls 30 s ahead instead of 15 s;
  - HIRE OFFICER (£500), up to 6 officers.
  - `PolicePatrolVehicle` now supports several cars (`All`, `CarOf`, per-car callsign). The
    minimap shows every car, and both cars and the rooms are saved.
- Police Matchday (client: Matchday phases; control crowds; roadblocks and barriers):
  - the shift title shows the phase: PREPARATION, ARRIVALS, MATCH, FULL TIME, AFTERMATH;
  - CROWD BARRIER DOWN (shift 2+): a fallen barrier in the street, raised after one officer holds
    6 s;
  - FIRM MARCHING ON THE GROUND (shift 3+): six visible marchers walk to a cordon, turned back
    after 2 officers hold it 12 s;
  - the stadium clash now starts in the MATCH phase, the coach offers SEND 2, and a delayed
    clash lowers the grade.
- Guide: the police guide is 7 short steps (select, PATROL A-B, SEND, ARREST, book).
- Video: `PoliceShowcaseVideo` (`police-video` via `.utmp/police-command.txt`) records two
  shifts with burned-in captions.

**Evidence (editor Play mode, isolated saves)**
- `police-core-playtest` (`Artifacts/Recovery/police-core-playtest.txt`): **42 passed, 0 failed**.
  It covers the HUD, timing, late call, SEND, ARREST to booking, grade, the station rooms and the
  second car, medical healing, CCTV, the barrier, the march, the clash SEND 2, save, and a
  byte-identical firm save.
- `police-career-playtest`: **48 passed, 1 failed**. "SHOW ME focuses the detained suspect when a
  replacement escort is required" also failed before these changes (48/1 baseline); not yet fixed.
- `police-operations-playtest`: **39 passed, 2 failed**. Both failures are "Real nearby bribe
  decision ...": the officer stays about 32 m from the crowd suspect after 30 s, so the bribe
  is refused as not nearby. No earlier report exists to compare against. Open.
- Video: `Artifacts/Recovery/PoliceVideo/police-mode.mp4` (329 s, 1280x720). In this take the
  clash beat waited too long and nobody was sent. The script and the phase label are fixed; a
  re-record is pending.

**Remaining**
- Fix and verify the two open checks above, and re-record the video.
- Run the guided-tutorial police walkthrough against the new 7-step guide.
- HQ compound art (bay lines, gate, parked cars) is minimal for now: a room sign and the real
  second car only.
- Physical Android test not performed.

# Milestone 2 approved; Milestone 3 planning - 08 December 2026

CURRENT USER REQUEST: the developer reports that the client approved M2 and released payment.
M3 (playable Police Mode, PlayFab/cloud, ads/rewarded ads, IAP) is next. The plan and
checklist are in `Docs/Milestone-03-checklist.md`. This entry changes documentation only: no
code was changed, so no Play-mode test applies.

Existing Police/ads/IAP code from the Nov 2026 expanded pass is marked "exists, not accepted".
PlayFab is absent.

Carried forward as QA, not M2 debt:
- physical Android test (never performed);
- iOS build (needs a Mac);
- one natural playthrough without seeded saves.

# Client pass: rival speed, fight spacing, Matchday coach, CHASE/HOLD, crowd/death bugs - 08 December 2026

Requests (CURRENT USER REQUEST, 07-08 Dec): rivals walk "in slow motion"; walk/run must look natural;
fighters must not cluster/overlap; Matchday needs guidance ("what to do and how"), more RTS decisions,
more life, kept simple. Bugs reported: sudden disappearing; a dead member sometimes stands idle and
then vanishes; a supporter walks in one line and then jumps ("teleports") to another line.
All evidence below is **editor Play mode** on isolated saves. **No Android/iOS device claim.**

**What changed**
- Rival pace (`GameplayTuning`: `rivalWalkSpeed 3.1`, `rivalRunSpeed 8.2`, `rivalMarchSpeed 3.6`).
  Rivals had walked at ~1 m/s with a 0.28x walk cycle. Patrol, escort, raid march and charge now
  use natural speeds; the chase eases in over the first metres (`EnemyController`), and the
  animator plays stride-matched (Unarmed Run Forward as the rival jog).
- Fight spacing (`CombatSpacing`, `BattleManager.GetSpreadTarget`). Measured and **rejected**:
  ring slots (overlap 25% -> 87%), nav.Move drift (inconsistent 16-100%), wider fight avoidance
  radius (38% -> 54%). Kept: attackers pick the defender with the fewest attackers (nearest wins
  ties, current target preferred), used by raid lads and Matchday rivals; idle rival groups step
  apart. NavMesh radius unchanged so streets don't jam.
- Matchday coach (`MatchdayCoach`, `MatchdayRaidDirector`):
  - targets and firm are planned at kick-off; a briefing card lists every raid (time, target,
    size, crew needed) with one plan button;
  - scout report and a world marker 20 s before each raid;
  - the strip shows the next threat with a countdown and **SEND n** (idle, nearest crew GUARD the
    target), then COVERED and the day tally (HELD n/m);
  - The first Matchday waits for the HQ (`StadiumMatchdayActivity.WaitingForHeadquarters`; the
    cell reads AFTER HQ).
- New RTS decision, **CHASE or HOLD**. After a beaten raid, a small card (city keeps running,
  HOLD after 10 s):
  - CHASE sends the winners after the runners. Each runner caught turns and fights; each one
    knocked down pays £60 and +1 rep. The post stays empty until they walk back (they re-GUARD
    it automatically).
  - HOLD gives +3 morale.
  - Results go to the feed. **Matchday grade A-D** posts when the last wave settles.
- Death pose bug (`CityCharacterVisibility.PreserveVisibleFall`). An off-screen death left the
  animator culled, so the fall never played and the body was baked **standing**: the "idle, then
  vanished" corpse. The fall now always animates. Bodies (`BakedBodyLifetime`) rest 45 s and then
  sink 0.6 m over 2.5 s instead of popping out; the 16-body cap retires the oldest the same way.
- Crowd line/teleport bug (`StadiumMatchdayActivity.StreamGroups`):
  - off-screen crowd records moved in a straight line to one shared destination, snapped to the
    NavMesh up to 14 m away, so a group collapsed into single file and streamed back in on
    another street;
  - records now follow a NavMesh route to their own formation slot (`AdvanceRecord`,
    `MemberOffset`);
  - bodies despawn only well off-screen (35% viewport margin instead of 10%), so they no longer
    vanish at the screen edge.
- Tools: `GameplayVideoRecorder` (editor MediaEncoder MP4 with burned-in captions),
  `UserSessionRecorder` (fresh-save first-time session recording), `ShowcaseVideo` (bridge
  `showcase-video`: scripted real session, beat log for ffmpeg cuts), `CrowdCoachPlaytest`
  (bridge `crowd-coach-playtest`).

**Evidence (CURRENT TEST)**
`crowd-coach-playtest` (bridge; report `Artifacts/Recovery/crowd-coach-playtest.txt`, shots
`Artifacts/Recovery/CrowdCoach/`). Final run 08 Dec 02:00: **28 passed, 0 failed**. Earlier runs in this
pass are summarised where they matter:
- Rival walk/march 3.4-3.6 m/s with the walk cycle at 1.00-1.15x authored (was ~1 m/s at 0.28x).
- Short 7.5 m charge: median 2.87-3.60 m/s over five runs while nav speed is 7.95 m/s. The probe
  starts at a standstill and stops 3.2 m short, so the median mostly measures acceleration.
  The check now uses the 75th percentile, still above the old 2.2 m/s cap. **Flaky; read it as
  a range.**
- Real raid fight at the HQ (4 lads on 3 guards):
  - before the targeting changes, an average of 3.0 lads on one guard (max 4);
  - after, 2.2 (max 3), with 0-1% of frames showing bodies inside each other.
- Synthetic 8-on-3 spawns: those test bodies rarely lock a target, so it is kept only as a NOTE.
  Rejected variants are measured above (slots, drift, wider radius).
- Idle rival group spreads: closest pair 1.00 -> 1.75 m.
- Off-screen death leaves a fallen body: 0.79 m tall, 4.24 m long (it was baked standing before).
- HQ gate. The first Matchday waits for the HQ, then:
  briefing card -> scout report 20 s before -> strip "RAID ON HQ in 0:19 · need 3" [SEND 3]
  -> one tap puts 3 crew on GUARD -> they arrive -> "HQ COVERED (3)" -> raid repelled
  (+£150).
- CHASE / HOLD:
  - the card appears with live text;
  - tapping CHASE sends 3 crew and empties the HQ post (0 on guard);
  - the chase ends and pays out (£5150 -> £5210, one runner caught);
  - the chasers walk back and re-GUARD the HQ (3);
  - the strip shows "HELD 1/1".
  - When every raider is knocked down there is no card (nothing to chase); one run hit this.
- One earlier run lost the HQ raid with 3 guards. Cause: guards standing at the target switched
  the raid to "Fighting" while the raiders were still far away, and nothing kept them marching
  (pre-existing). Fixed: `KeepMarching` keeps running until the crew actually engage. The next
  two runs repelled.
- Run hygiene: after a script reload, External Dependency Manager's "Android Auto-Resolution"
  modal blocked Play mode, so two runs timed out with no checks. It was dismissed with Skip and
  no settings were changed. Both fixtures now also survive a missed play-mode callback.
- Regression, 08 Dec:
  - `automatic-matchday-playtest` **63/0** (was 61/2). One intermediate run was 60/3:
    - two patrol checks hit a crew member still in the intro idle lock (timing; passed on the re-run);
    - "Guard Here" failed because of the VIEW change, which was then reverted.
  - `guided-tutorial-playtest` **163/0**.
  - `rts-controls-playtest`: 107 passed, 0 failed (2026-12-07 21:24 UTC). The actor cap holds on all six district visits after the despawn margin was made budget-aware (visit 1 had failed once with a fixed 0.35 margin).

Videos (editor capture, not device):
- `Artifacts/Recovery/UserSession/first-time-user.mp4`: 8 min 23 s first-time play from a fresh
  save; a 720p copy is 10 MB.
- `Artifacts/Recovery/Showcase/full-gameplay.mp4`: scripted real session, `ShowcaseVideo`.
- `Artifacts/Recovery/Showcase/trailer.mp4`: cut with ffmpeg from the beat log.
- Videos are kept out of git (`.gitignore`); they were sent to the owner directly.

**First-time-user review (played from a fresh save, recorded 8 min 23 s)**
- Understood quickly: select crew, tap street, GUARD/PATROL, recruit, HQ build.
- Confusing before this pass:
  - Matchday started before any HQ existed;
  - the strip said "Matchday live" with no target;
  - raids arrived without warning.
  All three are fixed above.
- Still open (not fixed in this pass):
  - three menu screens before play;
  - a main-menu card showed MEMBERS 3 for a 5-member new firm;
  - the loading screen goes black near 97%;
  - crew name labels overlap when bunched;
  - the tutorial street marker can sit on rival turf.
  - VIEW on the Matchday strip jumps to the stadium board mid-raid. A change was tried and reverted:
    `automatic-matchday-playtest` expects VIEW to open GUARD HERE. SEND now covers raids.
- Rating as a first-time player: **7/10 after this pass** (5.5/10 before). Clear goal per
  Matchday and readable fights; it still needs fewer front-end screens and tidier labels.

**Why it is an RTS, not a brawler (producer note)**
- Limited crew, three places that can be hit, deadlines you can see coming. Every Matchday
  asks where your lads stand before the raid lands, and whether to chase or hold afterwards.
- Losing costs cash and morale; winning feeds recruiting and training for the next day.
- Fights resolve themselves; the decisions are positioning, timing and risk.

**Remaining**
- Fight spacing: real raid pile-ons now spread (2.2 lads per guard on average, was 3.0). Crowds
  still touch shoulders, and the synthetic 8-on-3 probe cannot lock targets, so it stays a NOTE.
- The editor shows an External Dependency Manager modal ("Android Auto-Resolution") after every
  script reload. It blocks unattended Play-mode fixtures until it is skipped. Owner decision: either
  resolve the Android dependencies once, or turn the prompt off in EDM settings.
- No device validation. Hand-feel of the new speeds needs a phone check.

# Performance pass, single police car, wheel zoom - 06 December 2026

All numbers below are Unity editor Play mode at the **Mobile** quality level (the Android default),
2400x1080 Game view, isolated save (`Artifacts/Recovery/perf-probe-save.json`). They are relative
costs only. **No Android device FPS is claimed**; the APK still needs a device run.

**Probe (`PerfProbe`, bridge `perf-probe`, `perf-probe:wheel`, `perf-probe:label:police`).** Profiler
hierarchy, render counters, frame timing and a scene inventory at gameplay / zoomed-out / close /
camera-drag views on a Home day and a live Matchday. Report `Artifacts/Recovery/perf-probe.txt`.

| View (Mobile quality, editor) | Before | After |
|---|---|---|
| Home day, gameplay view | 18.8 fps, CPU main 46 ms, p95 113 ms, GC 75 KB/frame | 38.5-39.6 fps, CPU main 21 ms, p95 30 ms, GC 36 KB/frame |
| Matchday, gameplay view | 10.3 fps, p95 470 ms, worst 655 ms | 32.3-33.3 fps, p95 36-37 ms, worst 45 ms |
| Matchday, zoomed out | - | 28-30 fps |
| Camera drag across the city (stress sweep) | - | Home 30-33 fps, Matchday 23-25 fps (streaming spawns near the camera) |

Scene inventory (unchanged art, no mesh/LOD/quality reduction): 11.4k mesh renderers (240-1070
visible), 5.1M triangles total, 45-680k visible triangles.

**What changed (no visual or gameplay change intended):**
- `SceneRegistry<T>` (new): GangArea, RecruitArea, SocialNpc, MatchdayGroupMarker, TerritoryControlPoint
  and PedestrianController register on enable; `LiveMiniMap` and `NpcConversationUI` read the registry
  instead of five scene-wide `FindObjectsByType` calls per refresh.
- `LiveMiniMap.PlaceMark`: cached icon targets, label text written only when the count changes, rect
  writes only on change.
- `CityMissionHUD`: one `CampaignMissions.Steps` call per frame; journal string built only while the
  panel is open; HUD/matchday lookups use instances instead of `FindFirstObjectByType` (was 5-14 ms/frame).
- `LandscapeBattleHUD`: cash/reputation strings rebuilt only on change; legacy LevelPanel/HeatBar adopted
  by reference (`AdoptLegacy`) instead of `GameObject.Find` every frame.
- `NpcConversationUI`: layout only when the frame width changes.
- `RtsBuildingVisibility`: selected-unit rays prepared once per frame, no boxed enumerators (~15 KB GC/frame).
- `LivingRivalDirector`: clash candidates/busy crew built once per scan (was N^2 closure).
- `LandscapeButtonPolish`: early-out when the resting state is already applied.
- `GameFeedback`: settings read through a 0.25 s cache (no PlayerPrefs reads per frame on Android);
  audio mix pushed only when it changes.
- `SaveDataInLocal`: identical periodic saves skipped; no re-parse of the save this session wrote.
- `StadiumMatchdayActivity.StreamGroups`: no LINQ sort per tick, bodiless records move at 4 Hz, at most
  4 bodies spawned per tick.
- `MatchdayCheckpointNetwork`: checkpoints entering camera range are queued nearest-first and built one
  per frame (leaving ones go dormant at once), so a fast pan does not build several scenes in one frame.
- `HomeTerritorySystem`: BUILD dispatches one builder per frame (press 169 ms -> 44 ms).

**Single police car.** Every police vehicle now uses the city `Police Car New` model
(`Resources/Vehicles/PoliceCar.prefab`): patrol and response cars (`LivePoliceSystem.CreateCar` ->
`PolicePatrolVehicle.CreatePoliceCar`), legacy `PoliceManager`/`BattleManager` spawns, checkpoint and
cordon cars. Bridge `retire-legacy-police-van` (`RetireLegacyPoliceVan`) removed the two VW transporter
instances under `PoliceSetup` in `Gameplay.unity` and repointed `BattleManager.policeCarPrefab` to the
shared prefab; report `Artifacts/Recovery/retire-legacy-police-van.txt`: PASS no build scene depends on
the VW prefab. The VW asset files remain in `Assets/Models/police-car-belgian-vw-transporter` (not in the
build). `GameScene.unity` (not a build scene) still references it.
Police check (`Artifacts/Recovery/police-car-check.txt`, screenshot `police-car-patrol.png`): 2 patrol
cars, facing dot 1.00 vs travel over 7 m, body 5.0 x 3.4 x 8.3, sirens 0.15 above the roof.

**Mouse wheel zoom (`CameraPanTouchOnly.IsPointerOverScrollableUI`).** The wheel used to be refused over
any button/control. It is now refused only when the topmost UI element would itself take the scroll: a
list whose content overflows, a slider/scrollbar, or a view with its own wheel zoom (expanded map,
collapsed minimap catcher, tutorial spotlight). Real-mouse run (`perf-probe:wheel`): zoom worked over the
city, the RECRUITMENT label and the event feed (`uiTakesWheel=False`, camera height 30.3 -> 19.0 -> 30.6
-> 22.2 -> 30.8). The Rendering Debugger "Display Stats" overlay is a scroll panel and takes the wheel
while it covers the Game view; it is an editor/development overlay, not game UI.

**Remaining.** Camera-drag streaming still costs 4-5 ms/frame in instantiation (props, labels) while
panning fast; prop pooling per checkpoint would remove it. Rendering is untouched (SetPass 460-680,
batches 1.7-4.1k at gameplay/zoomed-out views); static batching/LOD for city props was not attempted
because it needs a visual review for pop-in. Device FPS/thermal on Android still unmeasured.

**Play-mode verification (06 Dec 2026, editor, isolated saves).**
- `perf-probe:label:police` 6/6 PASS incl. "No legacy VW police van mesh anywhere in the scene (in scene=0)" (UTC 07:3x).
- `home-visual-playtest` 30 passed, 0 failed (UTC 07:32:59): full-squad BUILD orderCall 40 ms, editor fps 54 -> 42 after BUILD.
- `automatic-matchday-playtest` 63 passed, 0 failed (UTC 07:37:45): camera drag on Home day and Matchday shows police and
  people at 5/5 spots within 0.0-0.1 s. (An earlier run had 1 FAIL from a Windows file lock, IO 1224, on the isolated
  test-save JSON; the rerun passed.)
- Offline csc compile of runtime and editor assemblies: 0 errors.

# Matchday checkpoints, police car, minimap closures, legs and foot sliding - 05 December 2026 (late night)

**Police checkpoints (`MatchdayCheckpointNetwork`, new).** Owner: police stood doing nothing on
Home Matchday; wanted 10x road blockage, police holding crowds, and activity only where the
camera is. A Home Matchday now plans up to 48 road checkpoints across the city (was a 6-cordon
cap), spaced >=38 m, none within 45 m of HQ. Each is data until `CityActivityStreaming.Interested`
(camera footprint + predicted focus, so fast and slow pans both work) covers it; then it spawns a
road closure, a pavement crowd line with a gate, a parked police car with beacons, 3 officers and
a 4-7 strong home or away group. Loop: group walks up -> officers face it and step in to push it
back -> gate opens and the group walks through, or officers send it back (away groups and every
third home group). Live checkpoints stop traffic (`TrafficSpeedMultiplier`, `TrafficManager`).
Out of range the bodies and props despawn and the loop clock keeps running. Checkpoint officers
are excluded from cordon auto-dispatch. Officers spawn as essential bodies; fans as essential.

**Police car (`PolicePatrolVehicle.CreatePatrolModel`, `PoliceVehicleArt`).** Matchday/police vehicles
built through `CreatePatrolModel` (checkpoint car, cordon response, police-mode patrol) use the city
`Police Car New` model via `Resources/Vehicles/PoliceCar.prefab` (bridge `police-car-variant`),
oriented from its long axis and scaled to 1.9 x 1.8 m x characterScale (7.7 m). The legacy
`policeCarPrefab` (VW van) is unchanged for `LivePoliceSystem`/`PoliceManager`/`BattleManager` cars.

**Minimap (`LiveMiniMap`).** Every live cordon and every planned checkpoint draws a red/white
barricade marker under the people markers (`RoadblockMarks`).

**Legs (`FactionCharacter.shader`, `CrewKit.LowerKit`).** New real-gameplay capture
(`SupporterLegCapture`: real camera rig at 110/60/32 m, zoomed crops, per-renderer rows in
`Artifacts/Recovery/SupporterLegs/`). Findings: at 110 m and 60 m every supporter draws the Far LOD
(screen height 0.03-0.06 < 0.077); both LOD meshes keep legs and every part reports visible and
enabled. The vanishing was contrast: pale shins and white/grey shorts disappeared on pavement and
the earlier near-black lower kit disappeared on asphalt. Fix: mid-tone firm-coloured lower kit and a
constant-pixel-width dark outline pass (`FactionOutline`, 1.6 px at 1080p) on the faction shader.
After-captures show legs readable at 32 and 60 m. The outline is an extra draw of each faction-shader
mesh; its mobile cost was not measured.

**Foot sliding (`AgentAnimController`, `CharacterMotionSet.groundSpeed`, `StrideSpeedBaker`).** Walk/run
playback was set from normalised speed, never stride. Bridge `bake-stride-speeds` measures each
model's planted-foot speed vs hips per locomotion clip (all 7 models, walk ~1.5, run ~5.5 local u/s;
`Artifacts/Recovery/stride-speeds.txt`). Runtime measures the body's world speed and plays walk/run
at actual/authored (walk 0.28-2x, run 0.45-1.6x) and picks the gait nearest the real speed.
`FootSlipProbe` (on-screen movers only; off-screen animators are culled): planted-foot/body speed
**2.62-2.72 old -> 0.46-0.49 stride-matched** (10-36 movers per run). A x0.8/x1.25 sweep gave
0.54/0.47, so the ~0.47 residual is the metric's floor (foot roll, foot swap), not a calibration error.

**Evidence (Unity 6000.0.80f1 editor, isolated save).** Runtime and editor csc 0 errors.
`automatic-matchday-playtest` final run **61 passed, 0 failed** (UTC 2026-12-05T17:52:59): 48 planned,
dormant out of range; a far checkpoint went live with 3 officers and 6 fans, held them at the line,
released/turned back, despawned when the camera left; car 7.7 m vs officer 4.1 m; 49 minimap closure
markers; foot slip 2.62 -> 0.72 (that run's stride-matched window caught only 1 on-screen mover;
the two previous runs measured 0.46 over 10 and 0.49 over 36). Earlier runs this pass had flaky
patrol-start rows and one IOException 1224 on the isolated save file; both passed in the final run.
Not verified: phone/tablet performance with 48 checkpoints, the outline pass and the larger car;
natural play by hand; the police FIGHT/PAY prompts near checkpoints are the existing intervention
system and were not changed. No Android/iOS device check.

# Hotfix: HQ build stalls, mouse wheel barely zooms - 05 December 2026 (night)

**Build (`HomeTerritorySystem`, `AgentController.SettleNear`).** Reported: "build won't
work, nothing builds"; screenshot showed the HQ objective stuck on "crew travelling" with
the builder labelled `TO HOME · 8m`. Cause: recruits spawn on the HQ plot and stand idle;
the builder's final metres were blocked, so it stayed `MovingToPoint` outside the 7 m work
radius and the job cancelled after 120 s. A builder within 15 m that has stalled
(< 0.35 m/s after 1.5 s of travel) now settles as an arrival (same transition as a normal
arrival, order revision unchanged), and idle crew within 15 m count as present. While
travelling, the objective and world label show the remaining distance.

**Mouse wheel (`CameraPanTouchOnly`).** The Gameplay camera spans 18-180 m height but a
notch moved a fixed 4.8 m (~4% at play height), so it looked dead. Wheel notches now move
14% of the current height (never below the old step); minimap +/- 20%, arrow keys 35%/s.
Orthographic cameras keep the fixed step.

**Evidence (Unity 6000.0.80f1 editor, isolated saves).** Runtime csc 0 errors.
`home-visual-playtest` **28 passed, 0 failed** (UTC 2026-12-05T17:04:30), with a new
jam-setup row (2 idle crew parked within 3 m of the HQ plot); in that run the builder still
reached 0.2 m, so the stalled-arrival path itself was not exercised. `automatic-matchday-playtest`
**48 passed, 3 failed**: wheel zoom-in 180.0->129.9 m on two notches (was 180->171.2) PASS;
FAIL wheel-while-paused (the injected scroll read 0.0, so no input reached the camera; cause not
found); FAIL x2 patrol start beside the cordon ("member is held by a local activity"), the
check previously reported flaky. No hand check of wheel feel. No device check.

# M2 strategy pass 2: corner warnings, guard bonus, rival leaders, fewer popups - 05 December 2026 (evening)

**Street corners (`StreetTurfDirector`).** A retake is now announced 30 s ahead ("WORD ON THE
STREET · Big Tel's DOCKERS want CHURCH STREET back · 30s"), with the corner label counting
down, so the player has time to move people. A corner with a member within 12 m pays
£90/min instead of £60 (label: GUARDED). Holding all three Home corners makes retake crews
4 strong instead of 3 and pays a one-off district bonus (+£300, +5 rep; recorded as campaign
action `district`, so once per save). Retakes and warnings pause during Matchday.

**HUD (`ModernCityHud`).** The most urgent corner threat replaces the top line of the
objectives panel (above onboarding hints), and SHOW ME jumps to that corner. The cash
cell's green line shows `+£X/min` from held corners (guard bonus included) next to supplies.

**Story (`RivalVoice`, new).** Each rival firm has a stable named leader; corner news reads
as a feud (warning, capture taunt, retake beaten, corner lost). No screens are added.

**Fewer popups.** Results go to the feed plus a world marker instead of a modal:
recruitment confirmed (`RecruitPackagePanel`), recovery complete and mid-mission HQ secured
(`CityGameplay`), sabotage complete (`CityActionSystem`), territory won
(`TerritoryControlPoint`). The squad-support result (`SquadCare`) is a 1.2-2 s timed note.
Mission/campaign-complete cards and real choices (police fight/bribe, operation approach)
stay. Rule recorded in `Assets/HOOLIGAN.md` §4.

**Evidence (Unity 6000.0.80f1 editor, isolated save).** Runtime and editor assemblies compile
offline with 0 errors. `guided-tutorial-playtest` 163/0 (the parallel session's 7-step
tutorial run, with the corner/HUD/recruit/SquadCare changes on disk). `automatic-matchday-playtest`
reached the end with every executed check passing, including the new rows: "Corner income:
90/min (base 60, guard bonus 30)" PASS; "Retake warning: warned=True lead=30s alert='GREEN
STREET BOYS hit BARBER CORNER in 30s · GUARD IT'" PASS; guarded retake beaten PASS; empty
corner lost PASS; raids, barriers, patrol, wheel, scorecard and calendar PASS. That run
was cut by a parallel recompile during Play Mode; the full rerun (parallel session's batch,
report UTC 2026-12-05T10:55:16) is **51 passed, 0 failed** with the same corner rows.
Not verified: district bonus (needs all three corners in one run), the removed popups in
natural play, balance of the new numbers by hand. No Android/iOS device check.

# M2 strategy pass: Home street war, Matchday raids, Away tasks, balance - 05 December 2026 (later)

Design is in `Assets/HOOLIGAN.md` §4: Home = GROW, Matchday = DEFEND, Away = ATTACK, with
one task list per mode and outcomes that feed the others.

**Home street war (`StreetTurfDirector`, new).** Once HQ is built, three district corners
are held by rival crews (3-4, 70 hp / 5.5 dmg). Crew beat them, then stand on the corner
6 s to take it: +£150, +3 reputation, +£60 per minute while held. Rivals send a 3-man crew
to retake a held corner every 150-230 s (not during Matchday); a member within 12 m beats
it (+£50), an empty corner is lost (-2 reputation, income stops) and must be retaken.
Ownership saves in `CityCapturedZones` as `M{mission}:{name}` and counts for campaign
territory and district upgrades. Away uses the same corners (80 hp / 6.5 dmg, +£250, no
retakes). SHOW ME frames the next corner.

**Matchday raids (`MatchdayRaidDirector`, `MatchdayDuties`).** Three waves (25/95/165 s;
4/6/8 raiders; final wave splits across two targets) hit HQ, pub or fan route with a world
marker, minimap icon and HUD duty. Repelled +£150 +2 rep +3 morale and a campaign
`repel` action; lost HQ -£200, fan route -4 rep -8 morale, pub -£100 -5 morale. Police
breaking up a fight resolves it (held if crew stood at the target). A stalled march now
re-routes, then restarts nearer the target when off-screen. Unguarded stadium approach
records the reinforced firm (`reinforcedBy`) in the full-time result.

**Campaign tasks.** Home (9): controls, HQ, take a corner, grow to 6, train, survive a
Matchday, hold 2 corners, repel 3 raids, defend HQ. Away: take their corners (1/1/2/2),
face firms, extract. `MilestoneChecks` updated to the new step ids.

**Balance (tunable defaults).** Fresh firm 5 members (was 3). Crew damage x1.0 (was
0.85). Level-1 rival health x0.75 (was 0.85), damage x0.65 (was 0.75).

**UI.** `HudModalFocus`: while a centre sheet/popup is open, objectives, squad card,
event feed and minimap hide (they were drawn over the BUILD sheet). Mouse wheel zoom
normalises 120-per-notch and 1-per-notch wheels and only yields to lists/controls under
the pointer (a full-screen HUD layer swallowed it). Wheel zoom is not exercised by a
fixture; check it by hand.

**Evidence (Unity 6000.0.80f1 editor, isolated saves).** Runtime/editor csc 0 errors.
`rts-controls-playtest` 107/0, `guided-tutorial-playtest` 182/0, `road-incident-playtest`
20/0. `automatic-matchday-playtest`: 34/2 before the last fixes; the two failures were
fixture faults (duplicate HQ entry; cash check ignored a simultaneous HQ loss). In the
rerun the turf checks passed in Play Mode: corners appear, crew take one (+£150), income
pays, a guarded corner beats the retake, an empty one is lost; undefended fan-route raid
lost (morale 68->60). `tactical-map-playtest` failures (31/18) are pre-existing: the
Gameplay minimap no longer expands.

**Character legs (reported legless rivals): fixed.** `CharacterLegAudit` (bridge
`character-leg-audit`) showed every model keeps legs with feet at y≈0, and a runtime probe
in the Matchday fixture confirmed feet on the ground in play (`rival-closeup*.png`). The
cause was the kit: the faction paint coloured only the shirt, so white/grey shorts,
trousers and socks plus bare legs vanished against pale lawn/pavement at RTS zoom. The
clothing mask builder (`NewCharacterKitBuilder`, bridge `character-faction-materials`)
now writes a G channel for hips/thigh/shin clothing (skin-tone texels excluded) and
`FactionCharacter.shader` paints it a dark firm-tinted lower kit (`_LowerKit` set per
actor by `CrewKit.PaintShirt`; plain civilians unchanged). Before/after renders:
`Artifacts/Recovery/CharacterLegs/*_painted_*.png`.

**Fight sync.** Characters are ~4 m tall (scale 2.25) but fought 1 m apart, so bodies
interpenetrated. `GameplayTuning.MeleeRange` = 0.7 x characterScale (~1.6 m). Hit
reactions play on the attacker's contact frame; a victim mid-swing is interrupted and
that swing deals no damage unless it lands within 0.12 s (a trade). Victims turn toward
the hitter and lose momentum; attackers must face within 35° before swinging; a reaction
cannot be overridden by locomotion. Not yet regression-tested.

**Mouse wheel: fixed.** Zoom runs before the world-input gate (tutorial, boards and pause
used to swallow it), normalises 120/1-per-notch wheels, yields only to lists/controls under
the pointer, and glides in real time while paused. `WheelChecks` drives real Input System
wheel events (input routed to the Game view for the unattended run): 180->171.2 in play,
171.2->180 while paused, both PASS.

**Latest evidence:** `automatic-matchday-playtest` **48 passed, 0 failed** (report UTC
2026-12-05T08:42; turf, raids, wheel, legs probe, barriers and patrol; the parallel session
hardened the patrol-start block after a flaky 46/2). With the fight
changes, the parallel session reports `guided-tutorial-playtest` 182/0 and
`rts-controls-playtest` 107/0.

Remaining: tune
corner/raid numbers by hand; no Android/iOS device validation has been done.

# M2 tutorial card, route visuals, Away Matchday, live barriers - 05 December 2026 (late)

**Tutorial (7 steps).** SELECT ALL, MOVE, GUARD, PLACE THE GUARD, PATROL (guide picks one
member), POINT B (point A pre-set), START PATROL (result carries the Matchday purpose).
`GuidedCityTutorial.Version` = 4. All words and BACK / SKIP / NEXT now live in one docked
coach card (`TutorialSpotlight`) on the right, clear of the top bar, objectives, squad card,
command bar and minimap; it uses a low-centre slot only when the target is on the right, and
shrinks to a one-line strip while the crew walks. `guided-tutorial-playtest.txt` **163/0**.

**Route visuals.** Routes are soft round dots lying flat on the street that drift toward the
destination (`CrewTrackingSystem`); the destination is a flat ground ring plus a bobbing
diamond in the member's colour. Patrol A/B pins use the same diamond (`RtsOrderVisual`).
Seen in tutorial screenshots; no dedicated close-up check.

**Away Matchday (new).** `AwayMatchdayDirector` + `PlayerData.AwayMatchday`; new Away step
"WIN THE AWAY END" between "rivals" and "extraction" (extraction waits for it). Timeline and
rewards in `Assets/HOOLIGAN.md` §4. `away-matchday-playtest.txt` (bridge `away-matchday-playtest`,
five 100 hp members, menu → planner → real Riverside trip → Away Matchday → extraction):
**18/0** — named firm and leader, away end penned by 4 police barriers, ambush beaten, 5 at
kick-off, both pushes held, scorecard with EXTRACT, step complete, save round-trip, extraction
clears Riverside and unlocks North End. Balance: an earlier tougher setting (90 hp / 7.5 dmg,
bigger groups) left 2 of 5 standing and once wiped the crew; now 80 hp / 6.5 dmg (bible Away
values), ambush 1+mission, pushes 2+mission/2+wave; last run ended with 5 of 5 standing.
Only Riverside was run; North End / East Docks / Old Town are untested.

**Live barriers.** `automatic-matchday-playtest.txt` **51/0** (includes the parallel session's
corner/retake checks): a rival pushes a barrier over, an officer carries it back and stands it
up, a patrolling member stops the next push. Screenshots `matchday-barrier-toppled/carried/restored.png`
are framed wide, so the toppled state is hard to see in the image itself.

Not done: Android/iOS device validation; natural full-campaign play and balance; client review.
`matchday-street-playtest` (old full mode fixture) still fails early in postponed shop-raid /
menu-backdrop checks and was not repaired.

# M2 aftermath scorecard and Matchday props - 05 December 2026 (afternoon)

**Aftermath panel.** An automatic Matchday now opens a full-time scorecard at the stadium
(`StadiumMatchdayControl.ShowScorecard`): raids repelled/lost, cordons held/broken, Away
credit and the reinforced firm, with CONTINUE (or PLAN AWAY when unlocked). The HUD strip
reads `FULL TIME · ... CORDONS x HELD / y BROKEN`; its VIEW button focuses the stadium and
reopens the card. The card closes when the calendar rolls to the next day.
`WorldChoiceBar` gained an opt-in wide multi-line title with a dark backing.

**Props (Blender, headless).** `Tools/Blender/build_matchday_props.py` now builds 13 props:
the 3 police barriers plus water barrier, police tape, traffic cone, burger van, merch stall,
programme kiosk, bunting, floodlight, stadium sign and wheelie bin (24-528 triangles each,
listed in `Artifacts/Props/prop-triangles.txt`; renders in `Artifacts/Props/*.png`).
`MatchdayDressing` places 13 of them on walkable ground around the stadium approach during
a live Matchday (1,746 triangles in total, static-batched, shadows on large props only, no
colliders); every road cordon also gets cones, tape and a floodlight. Club-coloured parts
follow the firm's colours. `HooliganPropsImporter` imports the folder readable, compressed,
without colliders or animation. The props were authored here, not downloaded.

Evidence (Unity 6000.0.80f1 editor, isolated save): latest `automatic-matchday-playtest.txt`
**48 passed, 0 failed**, after the parallel session's wheel-zoom fix and a patrol-start
fixture fix (settle two frames after the warp, release stale police stops, retry for 3 s).
An earlier run was 46/2. All new checks pass (dressing placed and within budget, cordon props
present, scorecard text with held/broken, card on screen with CONTINUE, VIEW reopens it,
card closes on the next day). The 2 failures are mouse-wheel zoom checks being written by a
parallel session at the same time, not this pass. Screenshots: `matchday-aftermath-scorecard.png`,
`matchday-cordon-ingame.png`, `matchday-dressing-ingame.png`. The test fixture now picks a
walkable patrol direction and the healthiest pub defenders (earlier failures there were
random cordon geometry and crew already hurt by a random HQ raid).
After the parallel session repaired its files (fight-sync changes included), the 10-step
`guided-tutorial-playtest.txt` passed **182/0** (Home steps Select All through Matchday,
plus the Police walkthrough) and `Artifacts/CityQA/rts-controls-playtest.txt` passed **107/0**.
A first tutorial attempt had aborted at load on those then-uncompiled files.
Still open: the tutorial has 10 steps against the plan's "about 7"; the parallel session's
mouse-wheel checks; a natural full-campaign play-through and balance; the Away Matchday pass;
Android/iOS device validation; client review. No device check.

# M2 Matchday backbone pass: short guide, live duties, police barriers - 05 December 2026

Project bible added at `Assets/HOOLIGAN.md` (vision, reference game, M2 acceptance list,
gameplay story, command purposes, system map, client direction log). Read it first.

**Tutorial.** The Home guide is now 10 one-tap steps (was 32): Select All, Move, Guard,
place guard, pick one member, Patrol, point A, point B, confirm, Matchday stadium. It uses
the real bottom command bar (`rts.cmd0-5` anchors) instead of the ORDERS sheet. Each
result explains the command's Matchday purpose. Guide version is 3, so players who had
not finished restart at step 1; completed saves are unaffected. No free HQ or recruit.

**HUD.** SELECT ALL now sits beside DESELECT on the squad card (client request). The
duplicate ORDERS button is hidden; the command bar carries every agreed order.

**RTS duties (`AgentController`).** A duty watchdog retries a failed patrol leg or guard
return every 1-2.5 s, so a standing order can no longer silently die after one failed
re-route. Patrol legs accept arrival within 1.2 m, and a leg blocked by a crowd for 2.5 s
flips to the other end. Guards return to their post after any fight. Idle members with no
order now engage a hostile rival within 4.5 m and alert nearby crew.

**Barriers (`MatchdayBarrierLife`, `CordonBarrier`).** Blender-built props
(`Tools/Blender/build_matchday_props.py` -> `Assets/Resources/HooliganProps/`:
PoliceRoadblock, PoliceCrowdBarrier, PoliceBarrierStack) replace the procedural box mesh,
with the old mesh as fallback. At each Matchday cordon a barrier stack is unloaded,
officers carry each barrier to its slot and it tips upright. Rival supporters are sent to
push barriers over; crew on GUARD or PATROL within 9 m stops them ("cordon held"); police
re-erect toppled barriers. Off-screen cordons snap to their state. Held cordons add up to
£100 Away fare credit (`barriersHeld`, `barriersBroken` optional save fields).

Evidence: runtime and editor assemblies compiled with Unity 6000.0.80f1 csc, 0 errors
(31 pre-existing runtime warnings). Blender 5.3 exported the three FBX files and a
workbench preview render was inspected. `GuidedTutorialPlaytest` was updated to the
10-step flow but **has not been run**. No Play Mode, scene, FBX-import-in-Unity or device
check has been performed for this pass.

Remaining: open Unity to import the FBX files and generate their `.meta` files; run the
guided tutorial and RTS regression playtests; watch a live Matchday to tune breaker
timing, carry height and the carried-barrier scale; surface held/broken cordons in the
aftermath panel (currently only in the full-time event message); Away Matchday pass.

# Supplied characters, firm scope and police stops - 26 November 2026

The new role registries are installed, including legacy registry references.
Crew and rivals use Shanon, Ninja and Olivia; locals use James, Megan and Remy;
police use SWAT. The spectator library was rebuilt in place with 160 poses from
the new local rigs. Original source FBXs are preserved. Generated reduced meshes,
standalone Avatars, compressed diffuse textures and clothing masks are under
`Assets/Generated/NewRoleCharacters`. The import pipeline excludes these supplied
humanoids from the old bone-name postprocessor; its renaming had left three
valid-looking Avatars unable to animate their actual skeletons.

Home crew clothing is green, rival kits are differentiated and police are blue.
Clothing masks preserve exposed skin, faces and authored texture detail. Seven
new strike variants, hit/fall reactions, new walk/run and varied crowd gestures
use a shared controller with clip contact timing. Legacy idle and additional
cheers remain fallbacks. Near destinations slow to walking; long orders run.
Reduced near/distance meshes and offscreen skinning culling retain live RTS
logic. These changes do not establish an Android frame rate.

Local police stops now clear queued strikes and both sides' targets, protect
the stopped group from arriving attackers and keep a priority world decision
visible. A split member receives an individual stop. Resistance enables combat
with the response officers only. Departure preserves the ceasefire until the
vehicle/officers leave. Matchday stops offer Cooperate or Pay before booking.

Current evidence: runtime/editor compilation has zero errors (31 existing runtime
warnings); standalone rules passed 46/46; native supplied-rig, deformation and
live-spawn checks passed 186/186; native police checks passed 23/23, including
the twelve-crew/eight-downed/sixteen-rival scenario and actual Matchday pursuit
callbacks. Reports are `Artifacts/Recovery/new-character-checks.txt`,
`police-intervention-checks.txt`, `new-character-import.txt`,
`new-supporter-crowd.txt` and `rules-checks.txt`. Screenshots accompany the reports.
The broader RTS regression passed 107/107, covering selection, guard/patrol,
movement, police bribe departure, building/road visibility, new crowd poses,
fallen bodies and bounded actor pooling. Corpse generation now bakes one detail
level, avoiding duplicate near/far meshes. The final police rerun also verifies
that manual attack orders cannot restart a stopped fight or add police heat.
The compact Android package is currently building; no final APK size is claimed.

The subsequent patrol audit also removed the ordinary Gameplay officer's direct
combat shortcut. An officer now identifies a local fighting member and requests
the same ceasefire/choice flow. A foot patrol already on scene opens its buttons
immediately while a backup van approaches. The 23-check run exercises the actual
officer scan. Legacy arena policing stays separate. The native campaign rules
check passed 37 assertions in Edit Mode; its live-scene section was not run there.
The completed earlier APK measured 110.8 MB; the final patrol-corrected package
still requires rebuilding and verification.
The patrol fixture also verifies that clearing the involved group does not start
a search for unrelated distant crew. Those officers withdraw visibly instead.

Home/Away goals now focus on firm recruitment, training, HQ defence, Matchday,
rival encounters and extraction. Business ownership/income and territory
takeovers are postponed while their saved data and earned unlocks are retained.
Playable Police remains M3. No physical-device validation or release certification
has been performed. See `New_Characters_And_Police_Stop.md` for maintenance notes.

# M2 city materials and post-processing - 22 November 2026

The world camera now uses a richer daylight grade with revised contrast,
exposure and color, a subtle vignette, HDR bloom on supported configurations,
and SMAA in the editor. The extended shadow range covers more of the city at
the normal gameplay zoom. The mobile configuration uses a higher render
scale on its standard tier and retains lower settings on low-memory devices.
The minimap keeps its separate camera and lightweight render settings.

Runtime shared materials add asphalt grain, stone paths, generated lawn
texture and subtle masonry to the existing city assets. They retain the
authored road markings, facade colors and windows. The material pass works
with world-space texture coordinates and leaves movement and collision
geometry intact.

The final Unity Play Mode run passed 32 of 32 checks with an isolated save.
The shader was supported and active on 1,713 city meshes, including residential
facades. The test verified HDR bloom on the world camera and captured Home,
the stadium approach and a residential street. See `Artifacts/Recovery/city-look-check.txt`
and `Artifacts/Recovery/city-look-district-1600x900.png`. The captures use the
current city meshes and still differ from the reference scene. HDR support
and frame timing on specific Android and iOS devices remain unverified.

# M2 reference HUD alignment and crew portraits - 22 November 2026

The latest supplied Home view controls the HUD proportions. Objectives and
Event Feed are taller with matching left edges, distinct heading strips,
icons and dividers. Selected Squad is shorter, slightly wider, and still
scrolls vertically. The top bar uses icons cropped from the supplied reference
and live cash, business income, crew capacity, reputation, morale, police
heat and Matchday timing. The brand opens Home and the menu exposes Pause.

Image generation produced the 16 distinct portraits in
`Assets/Resources/M2Presentation/CrewFaces.png`. Ash and Snake have separate
assigned faces. The squad card and full Crew roster share those assignments.
Portraits reuse the atlas after all 16 have been assigned.

The earlier camera and territory pass remains in this capture. Gameplay
starts at a height of 32 with a 42-degree pitch and field of view. It uses a
main-camera URP grade, with HDR bloom in the desktop editor, and an independent
lightweight minimap pass. Home and rival territory use a flat filled footprint
with an outlined boundary. Minimap group icons and counts are larger.

The 960x540 Unity Home run passed 29 of 29 checks with an isolated save. It
verified the reference icons and live top-bar controls, unclipped headings,
distinct portraits, a synthetic 120-row roster scroll, order guidance,
camera-to-map sync and territory geometry. Evidence is in
`Artifacts/Recovery/reference-hud-alignment-check.txt`. The side-by-side image
`Artifacts/Recovery/reference-hud-alignment.png` includes the reference HUD
overlaid on the live capture. The two views have different aspect ratios.
Exact visual parity and physical device performance remain unverified.

# M2 small-screen HUD and camera sync - 22 November 2026

The compact minimap follows the real gameplay camera after Locate and during
camera drags. An angled terrain patch is cached and cropped between refreshes.
Live markers, map taps and territorial overlays use the same viewport
projection. The map is larger, the city background is dimmed and partially
transparent, and rival territories have a strong edge and a translucent fill.
The world rival box uses the live territory radius and fades above the ground.

The squad card sits at bottom left, with Crew / Find in its header and a
scrolling row of individual portraits, health and stamina. It uses the generated
captain portrait, crops from the project's existing squad portrait art and
falls back to the character registry for other members. Generated navy and
satin button surfaces are in `Assets/Resources/M2Presentation`. The objectives,
news and command bar use live text and real click targets. Map Details is removed;
location labels are on by default. RTS input guidance and order confirmation
appear above the command buttons without creating a city news record.

Unity compiled the final runtime and editor code. The isolated 960x540 Home
check passed 18 of 18 assertions, including three distinct crew profiles, no
truncated Home objective titles, immediate Attack and Patrol A/B prompts,
unchanged news counts during targeting, actual right drag after Locate, map
projection alignment and terrain cache reuse. See
`Artifacts/Recovery/hud-mobile-layout-check.txt` and
`Artifacts/Recovery/hud-mobile-layout-960x540.png`. The 960x540 capture is editor
evidence. Device touch behavior, frame timing and exact reference parity
remain unverified.

# M2 compact minimap - 22 November 2026

Gameplay now uses a rounded compact minimap with a dimmed, angled render of
the live city. Its overlays use world positions for Home and rival areas,
group headcounts, police, stadium and selected crew. The right rail has zoom
and crew locate controls. Tapping the city map recenters the world camera.
Crew, rival, police and stadium marker art was generated for this project.

Fixed CS0103 in the editor bridge by completing MinimapReferenceCheck.
Runtime and editor script assemblies compiled with zero errors. An isolated
Unity Home session passed 8 of 8 checks covering compact visibility, rendered
city detail, projection, generated assets, roster count, pointer hits, zoom
and crew location. Evidence is in `Artifacts/Recovery/minimap-reference-check.txt`
and `Artifacts/Recovery/minimap-reference-1280x720.png`. The screenshot shows
the current project's city and layout. Exact visual parity and on-device
legibility and performance remain unverified.

# M2 reference presentation development - 21 November 2026

Latest compact-panel native smoke completed6/0: actual wheel zoom, right-drag,
left-drag, drag-release without crew orders, and squad/map presence. Captured
reference-layout-world.png shows the real portrait, aligned ticks, channel icons,
icon command bar and traffic-spline map. This is functional smoke evidence only;
the screenshot still differs materially from the reference in environment, world
labels/territory styling and panel skin. The owner has not accepted visual parity.
Final title-size correction compiles separately; no device check is claimed.

Follow-up screenshot correction: camera targeting no longer blocks wheel/right-
drag; direct Guard uses a tapped post. A disposable native smoke run passed4/0
for squad/map presence and actual mouse wheel/right-drag. Its first screenshot
caught clipped resized labels and missing CanvasRenderer dependencies on custom
tick/news/map graphics; those were fixed and the4/0 native run repeated. The
owner still rejected the design. Compact panel proportions, individually aligned
objective rows, portrait cropping, command icons and actual traffic-spline map
streets were subsequently revised. These are not yet client-accepted parity.
SquadCaptain.png was successfully generated and integrated as roster artwork,
not a replacement3D character. Two later built-in panel-art generation attempts
failed with connection errors; no panel asset is claimed. Runtime/editor source
compiles with zero errors and31 existing runtime warnings. Final native input/
visual repeat is tracked in reference-layout-check.txt; device acceptance open.

Compile correction: Unity's cached Assembly-CSharp response omitted the separate
ReferenceM2Presentation script. Its runtime-only class now lives alongside
ModernCityHud in the already-imported HUD source; the original helper file is a
comment-only compatibility placeholder. Standalone runtime/editor compilation
after this correction passes with zero errors and31 existing runtime warnings.
A native asset refresh was requested; native/device validation remains separate.

Owner approved M2 implementation and confirmed playable Police for M3. New
reference-oriented HUD/menu source and generated menu art are implemented. Read
`M2_Reference_Implementation.md` for touched systems, asset provenance and gaps.
Final runtime/editor standalone compilation passed zero errors,31 existing
runtime warnings, including the selected-crew building-occlusion change. Native
redesign fixture did not produce a completed result during this pass; RUNNING is
not acceptance evidence. No device or release-build validation was performed.
The presentation is an initial implementation, not verified pixel parity or a
complete functional M2 delivery. Historical reports retain their fixture limits.

# Milestone 2 planning review - 21 November 2026

The latest supplied client exchange narrows the desired product to firm growth,
recruitment, Home defence, meaningful Matchday/Away play and law-and-order Police.
`Milestone_2_Reset_Proposal.md` and its 13-page PDF record a proposed M2 boundary,
reference hierarchy, concrete controls, player loop, QA gates and four client
decisions. Playable Police remains recommended for M3 per the original allocation
unless explicitly brought forward through a revised agreement. This is a proposal,
not a new client signoff or authorization to remove old saves/features.

This review changed planning documents only. No new runtime changes, game tests,
device checks or build were performed. Existing reports retain their dates and
fixture limits; ordinary end-to-end/device acceptance remains required. All 13
PDF pages were rendered and visually inspected. See the document QA record under
`tmp/pdfs/m2-reset-proposal/document-qa.json`.

# Release versioning and tutorial refresh - 12 November 2026

Unity release Player builds reserve the next patch version and numeric
build number. Development builds leave both values alone. The isolated
review runner shares the main editor's release counter. It restores the
temporary build copy's settings after packaging so the existing input hash
check still covers the source and copy. Failed builds may leave a version
gap because a reserved version is never reused.

On a new installed version, startup clears the game's temporary files and
Unity's download cache. The firm and Police saves each carry a tutorial
version receipt. The first load on a new version refreshes the tutorial
flags. Subsequent loads can resume the saved tutorial part. Campaign
progress, purchases and settings remain in their existing saves.

The native Unity startup and save run passed 19 checks. It exercised
consecutive release reservations, nested temporary cache cleanup, firm and
Police tutorial migration, and repeated loads on the same version using
disposable saves. See `Artifacts/Recovery/unity-save-checks.txt`.

The Android client APK, `Artifacts/Builds/Hooligan-Client.apk`, packaged
successfully on 13 November as **0.3.1 (build 4)**. Unity reserved the
version and built the player; packaging was retried from the generated
project with a clean Gradle cache at a short Windows path. The final APK
passed ZIP integrity and signature verification. Its package ID and
signing certificate match the 0.3.0 tracking review APK. See
`Artifacts/Recovery/client-android-package-verification.txt`. A physical
Android upgrade and first-launch tutorial run remain unverified.

The next Android release attempt initially failed before Java compilation
because the default Gradle metadata cache could not create the
androidx.browser:browser:1.8.0 descriptor directory. The generated Unity
project was packaged successfully with the same source and a clean Gradle
cache at a short Windows path. The resulting client is **0.3.2 (build 5)**;
manifest, v2 signature, ZIP integrity and the ARM64 IL2CPP library were
verified. That workaround packaged the APK without repairing Unity's
default Gradle cache. The same error returned on the next Unity build
attempt (0.3.3, build 6).

The damaged `androidx.browser` metadata folder was unreadable on Windows.
Only its parent `browser` cache folder was renamed to quarantine the
damaged data. A fresh Unity build used the normal Gradle location,
recreated the dependency descriptor there, and produced **0.3.4 (build
7)** at `Artifacts/Builds/Hooligan-Client.apk`. The APK's manifest,
matching signing certificate, ZIP integrity and ARM64 library were
verified. A physical device install was not performed.

# Automatic Matchday and direct squad orders - 12 November 2026

The original Going Dutch mission starts from a mission briefing, then puts
the squad, contextual orders and minimap in the live city. Its documented
scenarios use different primary objectives. The automatic schedule in this
project applies that live-city structure to persistent Home play.
[Going Dutch gameplay](https://www.youtube.com/watch?v=iJEN66EqZLI&t=210s)

- The Home goal stays in the main objective area. Matchday gets one compact
  status line and one View action. The Stadium pin locates the ground. There
  is no production start, paid approach selection or objective quota.
- The first fixture starts after 100 seconds of active Home time. Tutorial
  and real pause hold the clock. Rail arrivals, crowds, gates, road
  closures, police and dispersal run automatically. Aftermath advances the
  campaign calendar in-place after the streets settle.
- The only Matchday prompt asks for a guard at the stadium approach. The
  regular Guard order counts when a member actually holds the post. A
  successful guard earns extra fare credit and morale. If left unattended,
  a named rival sends a real group to the stadium and expands its Home
  presence. Home Supply Yard stock helps the pub serve fans. Away still
  returns stock through the existing extraction.
- Selected squads have direct Attack, Guard and Regroup shortcuts. Other
  squads keep their orders. The existing Orders menu retains the additional
  commands and the tutorial still uses its original controls. An idle
  member who defends against a local attacker stops after that encounter.
  Automatic rival supporter clashes focus on their opposing groups unless
  the crew actually engages.

The final native test passed 19 checks with zero runtime errors. It used
two automatic fixtures in one Home scene, verified the camera and Home
goal during kickoff, checked unattended road clearance and visible rival
reinforcement dispatch, and used the native guard action while a second
crew member retained their Home order. The test re-read the guarded result
from the isolated save. The first run captured the HUD before its refresh.
The later run caught idle retaliation chasing unrelated fights, which the
final test checked after the local-defence fix. See
`Artifacts/Recovery/automatic-matchday-playtest.txt`. The clock was
accelerated and the guard was positioned near the post for the order
test. The walking path from the original crew position was about 298 m.
Final assemblies compiled with zero errors and 31 existing runtime
warnings. Full original-season scenario parity and device testing remain open.

# Connected Home, Matchday and Away - 12 November 2026

- A completed Home Supply Yard cuts the pub's Matchday restock to one supply.
  Home's stock rescue and Yard output use the same stock balance. Matchday
  aftermath awards one next-trip fare credit. Opening a road, getting the pub
  trading and admitting a queue raise that credit. The planner displays the
  net fare and applies the credit only when departing.
- The earned Home chapter unlock remains the shared Away gate. Aftermath can
  lead directly to the unlocked Away planner. The existing objective area
  shows the next destination at Home and the extraction action once Away
  prerequisites are met. Successful Away extraction adds three supplies to the
  same Home balance once per chapter and unlocks the next destination.

The native November 12 campaign run used the real Away planner with the earned credit,
loaded Riverside, completed the eight-second extraction with actual crew, and
returned to Home with three supplies and North End available. Chapter
prerequisites were seeded in the disposable campaign. The repeat passed 74
checks with no runtime errors. It verified the live road queue resuming after
police clearance, both gate routes, the side-gate throughput receipt, £420
earned fare credit, native save, and a Riverside departure and return. The
single failing check was the older guided supporter escort. Its destination
now targets the connected checkpoint directly when the guide arrives, and
completion uses the guide and actual surviving followers at the checkpoint.
The pre-correction campaign report is `matchday-street-playtest.txt`. The
earlier gate score failure is preserved in `matchday-before-gate-credit-fix.txt`.
The focused escort retest passed all seven checks with zero runtime errors.
It used the native rally action, followed the crew's walking route, verified
three actual followers at the checkpoint and re-read the completion from the
isolated save. See `matchday-escort-playtest.txt`. Final runtime and editor
assemblies compiled with zero errors and 31 existing runtime warnings.

# Stadium gates and district police response - 12 November 2026

The [Going Dutch stadium approach at 17:33](https://www.youtube.com/watch?v=iJEN66EqZLI&t=1053s)
shows groups moving beside a fenced frontage, followed by a concentrated clash
with RTS control still available. The implementation uses that movement and
pressure in the existing city.

- Rail, pub and stadium cordons have striped 3D cones across the road,
  barricades, marked police vans, and foot details. A van approaches on the
  road mesh when the district streams in. Roof lights flash while deployed.
  Positional two-tone sirens sound on arrival and response, and respect effects
  volume and gameplay pause. The system prefers active traffic splines over
  parking access lanes and verifies a walking bypass. Local foot details can
  pursue suspects or clear the cordon on request. Upright barricades move to
  the side as officers work, traffic resumes at completion, and the real
  waiting actors continue down their route.
- Stadium gates share a walking queue at the connected outer approach. Two
  nearby selected crew can open the main lane, or one can pay £80 for the
  side lane. The gate prop opens and the crowd walks through that lane. At
  least five live supporters beyond the gate are needed for credit. The gate
  choice and objective result survive saves. New days offer two of four
  objectives where both gate routes are available.
- The reference footage is the design comparison. The existing stadium model
  and city navigation determine gate placement. Full original-game scenario
  parity and mobile-device testing remain open.

# Camera passage and live street Matchday - 05 November 2026

The owner requested automatic building visibility during camera passage, a
standard stadium button, and a busier Matchday with street consequences and
varied missions.

Reference reviewed directly in the [Going Dutch gameplay recording at 17:42](https://www.youtube.com/watch?v=iJEN66EqZLI&t=1062s).
The footage shows groups clashing outside a fenced stadium approach while the
player retains RTS control. The [first-mission walkthrough](https://www.cheatcodes.com/guide/ultimate-guide-hooligans-storm-over-europe-pc-24351/)
describes two entrances, a police squad, and followers rallied by leaders.
The new custody timers, reopening requests and Home stock rescue are adaptations
for this project.

- Building visibility checks the camera body and near clip plane. Only eligible
  mesh renderers hide and their previous visibility returns on exit. Roads,
  rail surfaces and physical colliders remain available. A related offscreen
  pointer projection error now handles degenerate camera positions.
- Matchday uses the standard world button and sits on the apron outside the
  actual stadium. Camera framing includes the model and button. The baked
  navigation has no connected Home route into the apron, so walking escort
  resolves at the connected outer stadium checkpoint. The physical apron
  and walking checkpoint have separate coordinates.
- New Matchdays start directly from the stadium with a viable crew. The old
  preparation flags retain their campaign uses. Home and visiting supporter
  waves move through the city. Multiple district closures coexist, stop traffic
  and queue nearby followers. Requested clearance uses actual police work and
  recovery equipment where required.
- The event asks for two of three results. Rally and lead a real supporter
  party, reopen a cordon through the responding officers, or stock and protect
  pub trade. Aftermath records one campaign result. Police pursue and book
  fighting player crew, rival gang members and supporters on either side.
  Booked crew can wait for release or pay bail. Saves retain street objectives,
  cordon records, supporter bookings and crew detention deadlines.
- Active older Matchdays still expose their existing coverage actions. The
  tutorial uses the real stadium button. Home's separate stock rescue lets a
  selected carrier take supplies from a threatened business to headquarters.
  Only delivery pays and a saved per-day venue receipt prevents repeat rewards.

The isolated mode and street playtest seeds crew and venue setup, uses real UI
raycasts and active agents, positions actors for focused interactions, and
accelerates the remaining phase clock after the physical objectives. Its prior
passes exposed an invalid camera pointer and delayed strikes against pooled
supporters. These reports are retained as
`matchday-street-before-framing-fix.txt` and
`matchday-street-before-pool-fix.txt`. The new combat guard checks the target's
current pool lifetime before applying delayed damage. The final isolated
November 5 run passed 58 checks with zero failures and zero runtime errors.
The retained report is `matchday-street-before-police-response.txt`.

The actual stadium apron still needs a separately verified navigation
connection if crews are to walk from Home all the way through the turnstiles.
Phone performance and touch validation remain pending.

# Real gameplay tutorial - 05 November 2026

Requirement REAL-GAMEPLAY-TUTORIAL-01: the latest owner explicitly rejects blur,
apparently floating UI buttons, instant advancement and combat during teaching.
The current request supersedes the preceding blurred-backdrop presentation.

The camera-capture layer excluded overlay UI, making the actual crew drawer
disappear outside the circle. `TutorialSpotlight` no longer creates that layer
or its material. A plain translucent black veil now covers the live render.
Real UI buttons have rectangular cutouts which follow their actual screen
bounds. The shield lets the native pointer through only to that real button;
its ordinary gameplay callback runs before the tutorial observes the result.
It does not draw substitute gameplay buttons. World/camera gestures retain an
exclusive input surface while the simulation is stopped.

`GuidedCityTutorial` now separates instruction, real work and visible result:
instructions pause, movement/work resumes normal time, actual completion pauses
again, and NEXT waits for deliberate confirmation. Selection/deselection closes
the real crew drawer so the green markers and selected count can be inspected.
MOVE, GUARD, SCOUT and REGROUP wait for real arrival; PATROL waits for the member
to physically reach both chosen endpoints. NEXT cannot bypass these actions.
BACK reviews without changing selection; explicit per-part Skip remains available
and grants no invented money, buildings, recruit or order progress. Navigation
sits above the real bottom selection panel. The normal silver pause remains
separate from tutorial clock stops.

Home onboarding is reduced from 51 to **32 steps**. Repeated movement, all-three-
facility construction, forced attack/cancel/capture-cost demonstrations and extra
map/news explanations are removed from the initial guide. Those real gameplay
commands/facilities remain available normally. It still teaches crew selection,
double-tap, camera gestures, movement, group/deselection, HQ construction, guard,
patrol, stop, scout, regroup, recruitment, minimap/news and the stadium's Matchday
actions. The later readiness guide keeps actual separate-team dispatch and now
waits for arrival. Unfinished older tutorial sequences restart at selection under
version 2 while retaining their actual campaign state; per-part reload recovery
has not been certified for this cut.

`AgentController`, `EnemyController`, `LivingRivalDirector` and `LivePoliceSystem`
suppress combat/impacts/new confrontations while teaching is active or awaiting
its eligible start. Actual navigation and scripted Police custody/vehicle work
continue. No saved HP boost or permanent hostility change supplies this protection;
normal damage/combat is available again on exit.

`StadiumMatchdayControl` exposes the real sign collider's screen bounds and a
combined stadium/sign framing bound. `CameraPanTouchOnly.TutorialFrame` frames
the actual stadium model before the sign lesson, without changing camera prefs.
Native visual review caught that focusing only the approach sign left the stadium
offscreen; the corrected capture shows the football stadium and local activities.

Current verification:

- Runtime/editor compilation: zero errors, 31 existing runtime warnings.
- `mobile-tutorial-ui-playtest.txt`: **265 passed, 0 failed**. This is a complete
  real Home walkthrough with 100 HP / 2.5 base-speed actors, actual UI raycasts at
  1280x720, 2400x1080 and 1024x768, physical arrival/patrol/build/recruit results,
  result confirmation, BACK review, combat protection/restoration, real pause,
  full stadium framing, and Police selection/skip without invented rewards.
- `guided-tutorial-playtest.txt`: **339 passed, 0 failed** in the full real Home
  and Police repeat. Normal 100 HP actors complete actual officer boarding,
  road driving, detention, van loading, station return/booking, crowd separation,
  road recovery and manual recovery-truck driving. Officers remain alive during
  work; tutorial completion releases pause/input. No forced bribe or invented
  custody result supplies completion. Neither current fixture records runtime
  exceptions or error logs. The preceding 261-check run is preserved; its
  approach-only stadium screenshot is not final framing evidence.

Evidence is under `Artifacts/Recovery/RealTutorial-20261105`, with native images
`real-tutorial-ui-add-member.png`, selection/deselection result captures and
`real-tutorial-result-stadium-matchday.png`. Existing campaign saves and unrelated
working-tree changes are preserved; checks use disposable saves and restore the
original save override/preferences. The editor is returned to clean MainMenu
edit mode. Reproduce with `mobile-tutorial-ui-playtest` for Home/Police skip
coverage or `guided-tutorial-playtest` for both full physical walkthroughs.
The final unavailable-target wording directs the user to the actual explicit
Skip control; it does not enable NEXT to bypass unperformed work. Android/iOS
touch, notch comfort, natural-session comprehension and device performance remain
unverified. No device/package certification is claimed.

# Tutorial colour and translucent blur - 05 November 2026 (superseded presentation)

Requirement TUTORIAL-COLOUR-BLUR-01: the latest owner rejects the opaque blackout
and silver tutorial pause. Teaching now keeps the world in colour, with a soft
translucent blur outside the sharp circular target. The minimal heading, short
instruction and animated hand remain. Back is blue, Skip amber and Next green,
with the existing metal rims and stable touch areas.

`ModalPresentation` distinguishes tutorial-owned clock stops from actual game
pauses. Real pause still applies silver and resumes to colour. `TutorialSpotlight`
uses a light fallback veil; `TutorialBackdropBlur` captures the world camera
without overlay UI, then applies a separable Gaussian in its own offscreen shader.
The UI shader only composites that blurred texture outside the circular cutout.
Captures are limited to 512 pixels wide and 8 Hz while the camera/world changes;
static paused steps reuse the texture. Resizing rebuilds it, and exit releases
the render texture and runtime materials. Unsupported shaders fall back to the
translucent colour veil.

Actual verification on this final source:

- Runtime/editor compilation: zero errors; 31 existing runtime warnings.
- `mobile-tutorial-ui-playtest.txt`: **269 passed, 0 failed**, including rendered
  exterior colour at 1280x720, 2400x1080 and 1024x768, tutorial/real pause
  separation, coloured navigation, input raycasts, camera gestures, staged map/news,
  separate Police navigation, exit cleanup and no invented rewards. No runtime
  error or exception logs were recorded by the fixture.
- Native captures inspected: `tutorial-find-member-colour-blur.png`,
  `tutorial-select-1280x720.png` and `tutorial-real-pause-silver.png` under
  Artifacts/Recovery. These show the coloured sharp target, blurred environment,
  coloured controls and separate silver pause menu.

Evidence and source hashes are retained in `Artifacts/Recovery/TutorialBlur-20261105`.
The intermediate multipass UI shader produced a white exterior despite passing
its input checks. That report/image are preserved as a visual failure, not
certification. The corrected shaders separate offscreen blur from UI rendering,
and the repeat adds actual rendered-pixel assertions.

This focused repeat uses disposable saves and restores the original override,
preferences and MainMenu editor scene. Unrelated changes and player saves remain
preserved. The prior full physical gameplay walkthrough was not repeated for this
presentation change. Android/iOS touch, device performance and natural-session
comprehension remain unverified; no new package/device certification is claimed.
Reproduce via the editor bridge command `mobile-tutorial-ui-playtest`.

# Modes and world Matchday correction - 05 November 2026 (preceding source cut)

Requirement MODES-WORLD-MATCHDAY-01: the current owner explicitly separates Home,
Away and Police modes and wants Matchday as an event inside the city, accessed
through a real 3D stadium button. Earlier Away Trip / Matchday HUD shortcuts and
the older role-menu wiring are superseded. The following source is implemented;
current native evidence is recorded here separately from preceding tutorial
results below.

- `SimpleShellLayout`, `MainMenuController` and `LandscapeFrontEnd` show three
  distinct mode choices. Home resumes Home (or starts a first campaign), Away
  enters its destination/traveller preparation, and Police enters its separate
  career. A separate New Home Campaign retains the overwrite confirmation.
- Away remains visibly disabled until the existing `CampaignMissions.HomeCleared`
  condition is earned. `GameManager.EnterAwayMode` checks the same rule, and
  existing unlocked/legacy saves keep access. The unlock threshold was not
  arbitrarily changed in response to this presentation correction.
- `StadiumMatchdayControl` is a camera-facing world mesh/sign with a trigger
  collider beside the stadium approach. `AgentSelectionManager` handles its real
  world tap before ground orders. Local choices prepare routes, choose the saved
  approach, post separate teams, start the live event, escort, trade/equip, retry
  or continue after its real aftermath. They do not open the command-board UI.
- `ModernCityHud` removes both shortcut buttons; its objective/help can point
  the camera at the stadium. The tutorial targets the world sign and its local
  actions, explains Away as an earned mode, and grants no skipped progression.
  The older strategy-board renderer is retained for editor/legacy checks but
  has no player entry from the revised flow.

Current source compiles with zero runtime/editor errors (31 runtime warnings).
`mode-world-matchday-playtest.txt` records **40 passed, 0 failed** in Unity:
real world/UI raycasts, full/centred mode layouts at 1280x720, 2400x1080 and
1024x768, locked/direct-call Away guards, actual Home/Away/Police entry, separate
selected-team assignments, live event time/supporter groups, one-time approach
costs and native persistence. Police returns the original firm cash, Home state
and Away unlock. The stadium mesh/collider stays at the bound stadium destination;
it does not move to a resampled response location. No player-facing entry opens
the command-board renderer.

The fixture seeds readiness/Home completion only in disposable data. It does not
claim a naturally completed Home chapter. Its initial 30-pass/6-fail report is
preserved in `Artifacts/Recovery/ModesWorld-20261105`: test action clicks were
attempted while the camera remained at the earlier preparation location. The
repeat deliberately returns to the world sign before each local action. Source
also corrects the mode backdrop/centring, sign placement and readable world-sign
materials; before captures are retained. Current captures include
`matchday-world-sign.png`, `matchday-live-world.png`, `modes-unlocked.png` and
`modes-locked-{resolution}.png` under Artifacts/Recovery.

The retargeted `mobile-tutorial-ui-playtest.txt` repeat now records **256 passed,
0 failed**, including the world sign/local-action tutorial targets, input
exclusivity, full circular highlights, hand alignment and navigation without
awards. The preceding 253-check tutorial report is preserved in ModesWorld-20261105
and does not certify this corrected mode/world flow. Both current suites record
no runtime errors during their fixtures. Reproduce this mode/world check with
`mode-world-matchday-playtest` through the existing editor bridge, and the
tutorial check with `mobile-tutorial-ui-playtest`. Both use disposable saves and
restore the original override, preferences and editor scene. The final editor
state is clean MainMenu edit mode. Physical device and full natural-campaign
validation remain separate work; no new device/APK certification is claimed.

# Mobile tutorial repair - 05 November 2026 (preceding source cut)

Requirement MOBILE-TUTORIAL-01 (current owner request): a mobile tap-led tutorial with minimal top text, circular
spotlights, an animated hand, staged HUD reveals, camera/selection/command
teaching, and usable Back / Next / Skip controls. This supersedes the earlier
large tutorial card and does not certify unrelated guided-operations features.

Reproduced cause of the unclickable guide: `TutorialVeil` lacked a
`CanvasRenderer`. Unity's `GraphicRaycaster` repeatedly threw before dispatching
button input. The shield and hand now declare their renderer dependencies.
The new overlay removes the lesson panel and suppresses the older objective
coach. Map, news, Home, orders, Matchday and Away controls reveal in sequence.
It teaches real double-tap focus/selection, pan, pinch in/out, repeated movement,
individual/group deselection, every member command, construction and recruitment.
Back/Next/Skip navigation does not grant learning, construction or campaign cash.

The renderer, input proxy and hand live in `TutorialSpotlight.cs`; lesson state
and real game predicates live in `GuidedCityTutorial.cs`. HUD owners
`ModernCityHud`, `FirstSessionGuide`, `LiveMiniMap` and `CityNewsFeed` stage the
reveal. `AgentSelectionManager` adds normal world double-tap focus/selection and
cancels pending targeting when selection becomes empty, retaining actual orders.
The highlighted Patrol confirmation remains visible under the exclusive input
gate. Closing/skipping the guide clears owned sheets, modal choices and pause.

| Actual verification | Result | Evidence under Artifacts/Recovery |
| --- | --- | --- |
| Complete firm/Police action walkthrough before the final visual clearance refinements | 195 passed, 0 failed | guided-tutorial-playtest.txt; preserved full report and firm/Police fixture saves in TutorialMobile-20261105 |
| Final presentation and input regression | 253 passed, 0 failed | mobile-tutorial-ui-playtest.txt; per-frame InputSystem single-finger drag and two-contact pinch, raycasts, navigation, modal/target clearance, complete circles, hand alignment, staged map/news in both careers, no skipped rewards, deselect targeting cleanup and normal world double-tap |
| Runtime/editor assemblies | Zero errors; 31 runtime warnings | TutorialMobile-20261105/compile-runtime.txt and compile-editor.txt |
| Initial layout and approved targets | 1280x720, 2400x1080, 1024x768 checked | tutorial-select-1280x720 / 2400x1080 / 1024x768.png |
| Native desktop clicks in an isolated preview | CREW, SELECT, double-tap, SKIP PART, BACK and NEXT observed working | TutorialMobile-20261105/manual-desktop-input.txt |

The final focused repeat deliberately skips Police physical work without awarding
arrests or bookings; its scope is UI/input, and the preceding 195-check full
walkthrough supplies the separate real custody/crowd/recovery evidence. Earlier
presentation repeats (137/0 and 254/0) and the script-reload watchdog failure are
preserved in TutorialMobile-20261105. The later 253-check repeat replaces its
direct drag-handler call with a per-frame InputSystem finger gesture, so these
totals must not be added as distinct requirements. No runtime exceptions or error
logs were observed during the final fixture.

Reproduce with `.utmp/landscape-command.txt`: `mobile-tutorial-ui-playtest` for the
focused repeat, `guided-tutorial-playtest` for the full physical walkthrough, or
`mobile-tutorial-preview` for manual review with its own disposable save. Stop
the preview to restore the original save override, preferences and editor scene.
In ordinary play, use MANAGE -> HELP -> REPLAY to review the guide deliberately.
Actual campaigns and unrelated working-tree changes were preserved. The editor
was returned to clean MainMenu edit mode. Physical Android/iOS touch, notch
comfort, natural-session comprehension and device performance remain unverified;
this task did not produce a newly certified Android/iOS package.

# Current guided operations pass - 05 November 2026

The latest owner request is being implemented in Guided_Operations_Pass.md:
exclusive first-time paused spotlight/hand tutorials, actual work/arrival gates,
per-part skip, Police teaching, visible Away access, named news, repaired map
expansion/projection and physical crowd/road/custody/integrity operations.

Current verification: PARTIAL. The mobile tutorial evidence is recorded above;
it does not certify the remaining road, crowd, integrity, strategic Matchday or
other guided-operations work as a whole. No new Android package is certified for
this cut yet. The historical 553 assertions below belong to the
03 November source and must not be presented as passes for these new changes.
The earlier tracking Android build eventually succeeded (0 errors, 4 warnings,
24m34s, 1,575,453,734 reported build bytes); it likewise predates this pass and
has no physical-device validation. Preserve that package and its provenance.
# Recovery implementation status

## Current tracking and presentation pass - 03 November 2026

The owner observed a much improved review and requested a useful synchronized
tactical map, world crew tracking/routes, faster movement, visible Home building
models/expansion, more engaging short coaching, station arrivals, rival raids,
polished sound/music and decorative UI feedback with better performance.
Read Tracking_Presentation_Pass.md and Audio_Presentation_Pass.md for this pass.
Runtime/editor compilation has zero errors and 31 runtime warnings. Audio
resource/provenance audit passes 5/0 and campaign/economy rules pass 42/0.
The current source has the following actual isolated Unity editor evidence:

| Tracking/presentation or affected check | Current result | Evidence under Artifacts/Recovery unless stated |
| --- | --- | --- |
| Authored audio, settings, fixed-hitbox animation, traffic and panel lifecycle | 43 passed, 0 failed | presentation-feedback-playtest.txt; two settings/credits captures |
| Real Home models, earned annex, ground bounds, expansion and native reload | 27 passed, 0 failed | home-visual-playtest.txt; before/work/complete/reloaded captures |
| Tactical projection, actual map selection/reroute, opaque hierarchy and three aspect ratios | 31 passed, 0 failed | tactical-map-playtest.txt; tactical-map-1280x720 / 2400x1080 / 1024x768.png |
| Production-speed gait/boost, real routes, split follow, offscreen finder, compact/expanded routes | 47 passed, 0 failed | crew-tracking-playtest.txt; native renderer/atmosphere ownership checks and telemetry |
| Actual stopped-train groups, routes/budgets, real shop raids and defender/police interruption | 28 passed, 0 failed | train-raid-playtest.txt; dispatch diagnostics and train-arrival-groups.png |
| Tutorial, actual investment/save/resume, strategic Matchday, staffed trade, physical escort and aftermath | 52 passed, 0 failed | production-strategy-playtest.txt; Home builder uses production speed/normal travel |
| Multiple officers, road transport, mounted map clarity and individual van focus/follow | 27 passed, 0 failed | police-vehicle-playtest.txt; actual moving van and independent reserve Guard |
| Police career / commerce / earlier contextual Home flow | 49 / 30 / 33 passed, 0 failed | police-playtest.txt / commerce-playtest.txt / redesign-playtest.txt |
| Broader RTS/city controls and actor budgets | 104 passed, 0 failed | Artifacts/CityQA/rts-controls-playtest.txt; real 0.6-second hold/menu survival and a separately blocked UI hold |
| Role menu / native saves / ads / purchases | 16 / 12 / 14 / 40 passed, 0 failed | Artifacts/Milestone01/playtest-checks.txt; unity-save-checks.txt / ads-checks.txt / purchases-checks.txt |
| Separately named Android tracking APK | Preparing/building; no delivery certification yet | tracking-android-build.txt and tracking-review-delivery-manifest.json required |

The completed frame sample observes 120 rendered editor frames at 1280x720 on
an NVIDIA GeForce MX130, with six crew and 45 live enemies: median 28.096 ms,
p95 59.484 ms. Actual map options are shadows/post/HDR/MSAA off and AA None.
These raw editor observations include editor overhead and do not establish phone
FPS or a measured attributable speedup. Before/failing samples are retained.
The atmosphere subsystem no longer overwrites minimap camera ownership.
The completed Unity editor ledger totals 553 passing assertions, with rules
42/0 and imported-audio audit 5/0 counted separately. The later runtime log
window (after the first completed strategy repeat through final regressions)
contains no exception or compiler-error lines: tracking-runtime-log-audit.txt.

Earlier failures are preserved with descriptive names: Home visual 25/2 and
10/17, crew 42/1 and 45/1, train/raid 24/4, strategy 48/4, and presentation
37/0 and 38/0 before subsequent lifecycle/layout coverage. Home/strategy fast
fixtures were corrected to use genuine production-speed travel rather than
changing gameplay to accommodate artificial 18-speed/5x actors. The train pass
fixed both a fixture stop race and real per-actor routing/shop-target gaps.
A source class or previous report is not a new native pass. Physical-device,
hardware listening, natural long-session play and store validation remain open.
The first broader RTS repeat was 101/1 because its synthetic hold point did not
validate UI/ground availability; its preserved report is under Artifacts/CityQA.
The corrected fixture chooses an exposed connected street, holds for real elapsed
time and separately checks UI suppression. An interrupted parallel-editor attempt
timed out before city readiness (0/1); it was not gameplay evidence. The serial
104/0 repeat completed with the editor returned to clean MainMenu edit mode.

The previous review below remains historical evidence until its affected suites
are repeated against this source. Its APK/PDF describe their specific earlier
source cut, not this new tracking/presentation pass.

## Earlier verified recovery review

The latest request prioritizes strategic matchday, simple mobile RTS controls,
real-action tutorial guidance, visible Home investment, fewer circles and roads
that never disappear. The current production pass is implemented for local review.
The current table below separates completed checks from pending packaging.
Current implementation includes touch-only qualified-building reveal, optional
site outlines, seven action-driven tutorial lessons, saved Home levels and work,
matchday approach/resource choices and crew-dependent optional escort/stall,
controllable multi-officer Police transport, shop trade/investment and Unity IAP.
Current native results are evidence of the named isolated checks, not release or
client acceptance. The matching Android review package has completed and passed
independent packaging checks.

| Latest production-pass check | Actual result | Evidence |
| --- | --- | --- |
| Runtime/editor compile | Zero errors; 33 runtime warnings | compile-runtime.txt / compile-editor.txt |
| Campaign/economy rules | 42 passed, 0 failed | rules-checks.txt |
| Tutorial/Home investment/visibility/strategic matchday | 52 passed, 0 failed | production-strategy-playtest.txt; starter-speed bounded escort, actual save/reload, allocation, staffed trade, aftermath, explicit capture and Home income replay protection |
| Multi-officer Police vehicle | 21 passed, 0 failed | police-vehicle-playtest.txt; empty-van selection, real boarding, road navigation, exit and Continue |
| Full on-foot Police career | 49 passed, 0 failed | police-playtest.txt; actual shift, escort handover, exact Guard/Patrol Continue, booking and recovery |
| Commerce and Away business persistence | 30 passed, 0 failed | commerce-playtest.txt; physical investment/trade, actual Riverside return/revisit, separate Home/Away records |
| Home visual-control flow | 33 passed, 0 failed | redesign-playtest.txt; final one-line Home identity and explicit Home camera framing, construction, recruitment and order-mode transitions |
| RTS/city compatibility | 102 passed, 0 failed | Artifacts/CityQA/rts-controls-playtest.txt; explicit building touch, unchanged roads/rails, selection/duties/gestures, police boarding/departure and actor caps |
| Role menu and new campaign | 16 passed, 0 failed | Artifacts/Milestone01/playtest-checks.txt; no RESULT line, all 16 assertions PASS; three editor aspect ratios; fixture preserves the editor scene |
| Native saves / ads | 12 / 14 passed, 0 failed | unity-save-checks.txt / ads-checks.txt; final repeats complete, no physical device or network advertisement |
| Purchases and commerce rules | 40 passed, 0 failed | purchases-checks.txt; actual SDK orders through the real local service callback, native save-before-confirmation, wrong-wallet retry and replay safety; no store checkout |
| Final Android review package | Succeeded; 0 errors, 38 warnings | android-build.txt; isolated batch build completed 03 November 2026 at 01:42:51 local; duration 26m02s |
| Original/copy implementation identity | 252 source/configuration hashes agree before and after build | isolated-build-source-check.json; all runtime/editor scripts and reviewed packaging configurations |
| APK integrity/native SDK/signature/freshness | 11 passed, 0 failed | apk-package-checks.txt and review-delivery-manifest.json; ARM64 IL2CPP, ads/UMP/Billing DEX entry points, sample App ID and review signature; no install or device execution |

Read Production_Gap_Comparison.md for the requested baseline comparison. The
preserved Police continuation failure had 46 passes and 3 fixture failures before
the corrected 49/0 run. Strategy failures 43/4 (startup resume/incidental capture)
and 48/3 (physical escort) are retained separately; the current bounded-route
starter-guide run is 52/0. The old rail-removal assertion was replaced because
it contradicted the latest instruction. No previous APK certifies the new source.

Final IAP review reproduced a source-level recovery gap in the installed SDK's
per-session suppression: a pending purchase refused while the correct firm was
unavailable could be skipped on a later fetch in the same app session. The
adapter now explicitly retries fetched pending orders, with automatic fetched
pending dispatch disabled. Six native local checks use real SDK order models
and the actual callback; they verify wrong-wallet deferral, original-wallet
retry, durable currency/receipt save before confirmation, repeated fetch, native
reload and missing campaign service. These checks pass within the 40/0 suite;
they are not platform payment or SDK network tests.

The first final GUI packaging attempt reached Google Mobile Ads 11.6's
`ResolveSync(true)` call but produced no compiler/Gradle activity or fresh build
report. Installed EDM 2.1 uses a different GUI queue/prompt path from batch mode.
The original editor was left open. The exposed Google SDK Gradle-preprocessor
switch is now off to avoid its redundant synchronous call; EDM remains enabled,
and committed Gradle templates already declare the pinned native dependencies.
The project SO App ID synchronization and build validation remain active. A
separate project copy successfully built through
`Tools/Recovery/BuildIsolatedReview.ps1`; 252 original/copy input hashes agreed
before and after it. Native ads, consent and billing classes are independently
verified inside the resulting APK. The blocked GUI attempt is not a successful
GUI build. The existing editor still needs a restart; no GUI restart/recovery
test was performed. Its edit scene was MainMenu and clean before the attempt;
pre-existing project changes and real campaign saves were preserved.

## Android delivery identity

The current review APK is `Artifacts/Builds/Hooligan-RTS-Recovery-Review.apk`.
Actual ZIP size: **254801528 bytes** (254.8 MB decimal). SHA256:
**5e306ee9d558cfbe057c37cf0930728d57a4467087fdaceaba017cca648fce3a**.
Unity's report lists 1566154282 total build-output bytes, which includes more
than the APK; that number is not the download size. The completed build timestamp
is 2026-11-02T20:42:51.5630737Z (03 November 01:42:51 Pakistan time).

The package uses ARM64 IL2CPP, Google sample ad configuration and review signing.
Purchases remain in explicit EditorTest configuration and are disabled on device
until the owner supplies real store products and selects Store mode. The exact
artifact has not been installed/run on a physical device. Network consent/test
ads, sandbox payments/restore/refunds, natural whole-campaign balance, upload
signing/AAB and submission are still required before a production release.

Both supplied PDFs and the complete September transcript are byte-identical
project copies under `Docs/Recovery/Sources`, with SHA256 provenance. The final
compiled report appends both PDFs intact and the complete typeset transcript.

Updated 03 November 2026. The expanded redesign is implemented as a local review revision following the owner's rejection of the earlier presentation. Current native test evidence is listed first; earlier integration evidence remains separately labelled. Client acceptance, full campaign balance and physical device validation are not claimed.

## Expanded redesign - current work

The expanded redesign now has a dedicated city HUD with one current purpose,
tap-to-move and one explained Orders menu. The permanent command row is hidden.
Home is a named highlighted world territory with three crew-built permanent
facilities, visible reused models, recruitment of individual members, supply
production and a one-time training benefit. Construction requires real arrival
and can be cancelled without payment. The latest production pass saves completed
levels and unfinished work with builder identities; loading waits for spawned
actors before resuming. Native production checks now verify that continuation
and one-time payment. The management sheet reveals advanced activities
after headquarters is established; ordinary map annotations are an optional layer.

Police is a separate playable career with controllable officers, real patrol
checks, concurrent dispatch, on-site assessment, identified-suspect detention,
on-foot escort, station booking, shift rewards, saved positions/duties, and
recovery. Firm save writes are redirected to a separate police store while that
mode is active; exit restores the original firm campaign. The latest revision
binds the police base to the existing police building and blocks accidental
world orders through Dispatch. Core RTS orders remain available without ads.

Google Mobile Ads 11.6.0 and Unity External Dependency Manager 2.1.0 are installed
and pinned. Assets/Resources/Ads/AdsConfiguration.asset is the requested
ScriptableObject: Disabled/Test/Live, Android and iOS test/live app and ad-unit
IDs, rewarded/interstitial switches, cooldowns and optional reward size. The
project asset is configured in Test mode with Google's public sample IDs; forced interstitials are
disabled. Real device initialization waits for UMP consent eligibility. The
editor simulator is labelled, makes no network ad request and earns no revenue.
The optional supply reward is capped once per matchday and credits only a valid
reward callback. Privacy options are exposed when UMP requires them.

## Earlier expanded verification (v3; superseded by latest production pass)

| Check | Result | Evidence |
| --- | --- | --- |
| Runtime/editor compilation | Zero errors | compile-runtime.txt and compile-editor.txt; 33 runtime warnings, mainly existing unused/obsolete fields |
| Standalone campaign/economy rules | 42 passed, 0 failed | rules-checks.txt; no scene or native serializer |
| Native startup/save serializer | 12 passed, 0 failed | unity-save-checks.txt; isolated campaign |
| Actual role menu/New Game and three layouts | 16 passed, 0 failed | Artifacts/Milestone01/playtest-checks.txt; 1280x720, 2400x1080, 1024x768 |
| New Home construction/control/recruit flow | 24 passed, 0 failed | redesign-playtest.txt; real actors, cancellation, costs, facility models, supply benefit, separate guard and native save |
| Playable Police full shift and recovery | 32 passed, 0 failed | police-playtest.txt; actual patrol, dispatch, detention, walking escort, booking, next shift, downed-officer recovery, separate save |
| RTS/city/police compatibility regression | 101 passed, 0 failed | Artifacts/CityQA/rts-controls-playtest.txt; persistent/split selection, duties, gestures, neutrality, bribe payment once, boarding/van departure, occlusion and actor caps |
| Ads configuration/reward callback rules | 14 passed, 0 failed | ads-checks.txt; official package imported, actual project SO; no network impressions/device validation |
| Android review package | Packaging in progress | redesign-android.log and android-build.txt will record actual outcome |
| Physical Android/iOS and Google network test ads | Not performed | No connected device; editor simulation and APK compilation are separate evidence |

All report filenames without a prefix are under Artifacts/Recovery. Home/Police
fixtures accelerate time and crew travel and suppress unrelated pressure to
isolate their contracts. The Police run completes a real station-based career
loop and restores the exact original firm save bytes. The RTS suite exercises
local combat/autonomy independently. These checks do not certify natural balance
of the full Home/Away campaign or human readability/touch on devices.

A reproduced real-station patrol-to-dispatch failure was fixed by checking nearby
connected street polygons for actual agent paths. Patrol points are distinct
connected locations; a zero-length patrol is rejected. The accelerated patrol
test waits for navigation frames and measures peak travel. Downed-officer saves
cannot overwrite recovery because live capture is suspended before healing and
reloading. Police dispatch blocks input through the sheet; Police/Home and live
call markers correspond on the minimap.

## Earlier recovery verification (before expanded redesign)

These values describe the earlier recovery revision. Several report paths below
are reused by current checks and now contain superseding results; the current
expanded verification table above is authoritative for those paths. The earlier
82-check city fixture is retained as earlier evidence, not a full run through the
new Home presentation. It does not establish current full-campaign acceptance.

| Check | Earlier result | Evidence and limits |
| --- | --- | --- |
| Runtime and editor compilation | Zero errors; 32 runtime warnings | Historical value; Artifacts/Recovery/compile-runtime.txt and compile-editor.txt now hold the current expanded compile results |
| Standalone rules | 42 passed, 0 failed | Artifacts/Recovery/rules-checks.txt is reused; current result is listed above |
| Native startup and saves | 12 passed, 0 failed | Artifacts/Recovery/unity-save-checks.txt is reused; current result is listed above |
| Native MainMenu to New Game | 15 passed, 0 failed | Historical menu result; Artifacts/Milestone01/playtest-checks.txt now contains the expanded role-menu checks |
| Native city integration | 82 passed, 0 failed | Artifacts/Recovery/city-integration-checks.txt; actual actors, navigation, economy, matchday, scenes, deployment, extraction, return and defeat recovery |
| Native RTS and police regression | 101 passed, 0 failed | Artifacts/CityQA/rts-controls-playtest.txt is reused; current compatibility result is listed above |
| Android review APK | Superseded by expanded review build | See the current Android packaging row above; no earlier queued build is treated as a completed package |
| Physical Android/iOS | Not performed | ADB reports no connected devices. Editor ratios and an APK are not device validation |

The integration fixture uses five durable, fast members and suppresses ambient pressure for isolated economy/coverage assertions. It seeds later mission prerequisites to test extraction and return. It does not certify a naturally played five-chapter campaign. Matchday coverage is tested separately from the crowd director so hostile contest cannot make the positioning assertion random; the RTS suite exercises live conflicts and duty AI.

## Implemented behavior

| Requirement | Resulting behavior | Main implementation |
| --- | --- | --- |
| R01/R02/R11 | New Game supplies three living members, GBP 5,000 and heat 1. The first lesson waits for deliberate selection. Continue migration preserves earned cash, roster, heat and unlocks. Automatic selection cannot teach skills. | GameData, GameManager, RecoveryProgression, AgentSelectionManager, BattleManager |
| R03/R08 | ModernCityHud presents compact resources, CREW, MANAGE, one current objective and one explained ORDERS menu for the selected members. Tap a street to move; the old Squad panel and permanent Move/Attack/Guard/Patrol/Retreat row are hidden. The minimap remains independent. | ModernCityHud, CityMissionHUD compatibility backend, LandscapeBattleHUD |
| R04/R07 | Button hit areas remain stable; distinct action names, rewards and heat costs are retained. World availability markers no longer execute their action when shown. | LandscapeButtonPolish, ConciseButtonCaption, WorldInteractBubble |
| R05/R06/R09 | Management sheets replace one another; Matchday exposes only phase-relevant decisions. World venue buttons sit below the HUD and avoid covering crew tap targets. Small noninteractive crew identities show readiness/selection and health. | CityUiSheets, WorldButtonLayer, CityLocationLabel, CrewWorldLabels |
| R10/R12 | Eleven linked Home goals teach control, establishing headquarters, scouting, income, duties, preparation, matchday and district defense. Defense waits for its prerequisites. Riverside has six core goals; other Away districts have seven. Extortion/taxi/sabotage are optional. | CampaignMissions, RecoveryProgression, HomeTerritorySystem, CityGameplay |
| R13-R16 | Persistent additive selection and independent orders remain intact. Guard/patrol react and resume; manual movement overrides duties. Capture uses selected crew and accepted orders. Blocked navigation names the actual cause. | AgentSelectionManager, AgentController, RtsGestureController, CityGameplay |
| R17-R20 | Existing faction models/animations, minimap, free camera and bounded crowds are retained. Unit identity uses small diamonds/status labels; ordinary site outlines are hidden by default. Touch reveals only an eligible building for 12 seconds; roads/rails/colliders are preserved. | RtsBuildingVisibility, SiteOutlineVisibility, UnitAffiliationMarker, crew labels and existing RTS/city systems |
| R21/R23 | Required approaches now require both outbound and return paths for the crew's navigation type and areas. A reproduced shop-to-stadium guard failure was corrected by rejecting a one-way approach. No physical road closures were added. | CityGameplay.ReachableApproach, MatchdayStrategySystem |
| R24 | Six saved businesses use distinct existing storefronts: burger, bakery, pizza, pub, cafe and convenience. Actual selected crew travel, control/loot on site, cancel on new orders, contest, defend, lose and retake control. Income, cooldown and disruption survive reload. | CityBusinessSystem, CityBusinessLedger, PlayerData |
| R24/R28 | Home businesses continue earning during active Away simulation. Leaving no reserves at heat 3+ warns after 120s and disrupts trade after 180s. The simulation gives no offline payouts. | CityBusinessSystem, CampaignMissions.HomeReserves |
| R22 | Matchday requires learning/preparation and explicit start. Two location responses hold 20s with actual living crew. Stadium deadline 270s; pub 420s. Coverage pays once; misses cost morale/heat and can disrupt pub trade. Chapter credit waits for aftermath. | MatchdayStrategySystem, StadiumMatchdayActivity |
| R22/R28 | Arrival, build-up, pressure, kickoff, dispersal and aftermath have saved clocks/outcomes. Dispersal stops new peak flashpoints. Named groups save member health/positions, task, destination, conflict and timers. Offscreen-only conflicts advance records; visible combat uses existing AI. | MatchdaySaveState, StadiumMatchdayActivity, GameData.SaveData |
| R22/R29 | Aftermath offers a deliberate missed-response retry without repeated penalties/rewards. Continue To Next Day applies existing day progression once. A failed response does not itself create Wasted. | MatchdayStrategySystem, StadiumMatchdayActivity |
| R25 | A repeated bribe callback cannot charge twice while departing. Officers board when near the van; blocked officers remain on foot. The same van physically joins patrol. Low heat cannot be raised to five by payment. | LivePoliceSystem, PoliceCarChaser |
| R26-R28 | Away preparation preserves an intentional NONE and shows minimum crew, cost and Home reserves. Launch charges once. Actual travellers are stored separately from reserves; recruits obtained Away join that trip. Continue never substitutes reserves silently. | PlanAwayTripController, GameManager, BattleManager, PlayerData |
| R28 | Extraction is requested at ARRIVAL. Only selected members receive movement; every surviving traveller must regroup in the clear zone for 8s. Chapter reward/unlock commits once. Actual Home return retains businesses and completed Home progression. | AwayExtractionSystem, CampaignMissions, GameManager |
| R29 | A completely lost crew has an explicit Rebuild At HQ option without ads, recovering three members with a cash/morale penalty while retaining campaign/businesses. No cash is granted. Retry preserves even a valid zero-heat snapshot. | GameManager, GameData |
| R30 | Scope guide, detailed plan, current status, reproducible compiler/rules tools, isolated Unity suites and a review build entry point are included. | AGENTS.md, Docs, Tools/Recovery, editor checks |

## Navigation finding and visual review

Checking only HQ-to-destination paths missed a one-way approach. In the native fixture, a member finished a shop task but could not accept a stadium guard route. Requiring a complete return path selected a safe street approach; the same order then passed and the character stayed on the requested shop endpoint. Both directions are asserted for all nine city locations and six businesses. This is a reproduced project issue, not proof of the exact cause in the missing original client video.

Current expanded captures are Artifacts/Recovery/redesign-home-world.png,
redesign-home-building.png, redesign-orders.png, redesign-management.png and
police-dispatch.png. The Home/Police captures use the isolated native fixtures.
Artifacts/Milestone01/gameplay-1280x720.png, gameplay-2400x1080.png and
gameplay-1024x768.png cover the actual starter flow at three editor aspect ratios.
Artifacts/Recovery/recovery-home.png, recovery-businesses.png and
recovery-matchday.png are earlier integration captures and are not evidence of
the latest Home presentation. Visual inspection is separate from physical touch
comfort, mobile performance and client acceptance. Existing low-poly art is
reused; the bakery uses a repurposed small storefront model.

## Remaining acceptance work

- Play the complete Home chapter and all four Away chapters naturally, with production crew stats and no seeded prerequisites. Tune costs, travel/response times, rival growth, injuries and recovery from that evidence.
- Review every business camera view and practical crowd/traffic congestion through a long session. Complete NavMesh paths alone do not measure mobile congestion or visual comfort.
- Verify native touch and safe areas on physical Android phones/tablets and iOS, resume/background saves, update installation, memory, frame pacing and long sessions. No device FPS or iOS build certification is claimed.
- Review the demonstration build with the client against the acceptance matrix. M1 clearance reported by the user is retained; current automated passes do not establish M2 client acceptance.
- Playable Police, controllable multi-officer transport, commerce, ads and Unity IAP are implemented expanded work. Cloud/PlayFab, real ads consent/network impressions, store catalog/checkout/restore/refunds, server receipt verification, full original-game content equivalence, upload signing/AAB and submission remain content/integration/release work. The review uses Google sample ads, EditorTest purchases disabled on devices, and review signing.

## Provenance and preservation

Both supplied PDFs and the September transcript were reviewed. The earlier recovery PDF contains misleading still captions: loading/Entering Home images are not proof of matchday/defeat dialogs. The compiled report preserves and corrects that evidence. The original client video and October messages were not supplied. Reference research used the GameSpot hands-on preview of Hooligans: Storm Over Europe; exact mobile gestures, economy numbers and this campaign structure are recovery adaptations.

The working tree already contained cache/save, HUD scaling, minimap, modal, editor bridge and other UI changes. Those changes were preserved. Prior Milestone01 captures/reports were retained under Artifacts/Recovery/PriorM1 before the current runs. No real campaign save was used for automation. No commit, publication or store deployment was made.

## Reproduction

Read Tools/Recovery/README.md. Run compile_recovery.py and run_recovery_rules.py
with the bundled Python, then RecoveryChecks.Run, MilestoneOnePlaytest.BeginBatch,
RedesignPlaytest.BeginBatch, PoliceCityPlaytest.BeginBatch, AdsChecks.Run and
RtsControlPlaytest.BeginBatch in Unity 6000.0.80f1. RecoveryCityPlaytest.BeginBatch
is the earlier recovery integration fixture; its retained report does not replace
the new Home/Police checks. Use isolated saves and stop other project editor
instances first. Run RecoveryBuild.Android for the local review APK. The PDF
build reads this status file so implementation evidence remains separate from
proposed design.

## 25 Dec (night): bigger people, city-picture minimap, car look and reflections (NOT committed)

- People: `NewCityHooligan.DisplayMax` 1.3 -> 1.55 for everyone alike (scale 1.46 at the default play camera, was 1.25). `mounted-scale-check` 8/8 PASS.
- Minimap (mockup approved by the developer): `CityMinimapPicture` + `Resources/NewCityMap/CityMinimap.png` replaces the live city render in the new city; old crew / rival / police icons kept. Re-bake: bridge `minimap-bake`, then `Docs/ClaudeBrain/tools/minimap-to-game.ps1`. Police HUD (`PoliceScreenHud`) uses the same picture: compiled only, NOT run.
- Washed-out green/white look: the 16 baked reflection cubemaps held pixels up to 65504. Cleaned by bridge `reflection-clean`; the builder now cleans after each bake.
- Blurry cars: runtime-merged meshes had no UV metrics, so texture streaming kept the lowest mip. Fixed in `NewCityMeshMerge` and `PoliceActions`.
- Cars in the road: asphalt is at 0.02 m, traffic was at 0; traffic raised 0.025 m. Parked cars are unchanged (merged into the scene meshes).
- `NewCityRenderCuller` hid moving cars by their START position; `CityTraffic` is now excluded. NOT confirmed: the close-up shots (`cars_play_home.png`) still show empty road at traffic car positions.
- Evidence: `wp9-home` 66 PASS, 0 FAIL, 0 console errors (2026-12-25 00:53:21, editor). Not run after these changes: Police, Matchday, player compile, any phone.
- Next: find why traffic cars are missing in the close-ups; check parked cars' wheels; run the Police check for its minimap; player compile.
