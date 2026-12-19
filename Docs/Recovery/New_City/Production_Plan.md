# New city + rest of M3: production plan and tracker

Branch: `m3-new-city` (pushed to origin; `main` untouched). Started 11 Dec 2026.
Manager: Claude (level design + production), by the developer's instruction.
Design: `City_Layout_Design.md`. Art reading: `../M3_Art_Direction.md`.
Every finished step is logged with evidence in `../Implementation_Status.md`.

## Access and tools (11 Dec)

| Item | State |
| --- | --- |
| Unity 6000.0.80f1 editor, Unity Hub | Computer-use control granted (full) |
| Blender | Store build 5.3.1 cannot be started from scripts ("Access is denied"). Portable `blender-5.3.1-windows-x64.zip` from download.blender.org, approved, unpacked to `D:\Tools\Blender` |
| Downloads | Approved: blender.org, Poly Haven, ambientCG, Kenney, Quaternius (CC0), plus itch.io and Google Drive for Quaternius files (developer, 12 Dec), Mixamo characters/animations. Anything else needs the developer |
| Mixamo | Developer signed in to the built-in browser pane on 11 Dec (Adobe via Google) |
| Git | Commit + push to `m3-new-city` approved |
| Storage | D: 788 GB free, C: only 9 GB free (11 Dec). All downloads and Blender files go to D:. If space runs out, only remove unused files of this project; never touch other Unity projects or other software (developer, 11 Dec) |
| Accounts not available | PlayFab title, AppLovin MAX SDK key, Play Console / App Store Connect products. Wired in test mode until the developer or client provides them |

## Work packages

| WP | Package | Depends on | Who | State |
| --- | --- | --- | --- | --- |
| 1 | Persistent scene, area loader (one area at a time), reference camera rig, quality tiers, lighting presets | - | session city-framework | done 11 Dec: 71/71 editor checks, commits 6b3bae5c..279dc9d4 |
| 2 | Greybox A1-A4 with CityPoints, NavMesh, crowd routes | 1 | session city-framework | done 11 Dec: 71/71 editor checks, commits 6b3bae5c..279dc9d4 |
| 3 | CC0 asset library: download, licence register, import presets (ASTC, atlases) | - | session city-assets | done 12 Dec: 20 materials, vertex-tint shader, import postprocessor; Quaternius skipped (Google Drive/itch only) |
| 4 | Blender kits: terraces, pub, shops, HQ, stadium, station, police station + stables | 3 | session city-buildings | done 12 Dec: buildings 58, stadium 13, station + police 16 FBX with LODs; renders in Artifacts/NewCity/Art |
| 5 | Vehicles and props: Battenburg van/car, barriers, street furniture | 3 | session city-props | done 12 Dec: 14 vehicle + 26 prop FBX with LODs, door/light children; Unity LOD script staged, not installed |
| 6 | Characters and animation: supporter/police variants, mounted officer + horse, Mixamo set | Mixamo sign-in | side session | - |
| 7 | Dress A2 Stadium Quarter to reference quality, bake Day + Dusk, captures | 2, 4, 5 | session city-framework | first pass 12 Dec, commit 9e3d82d6; far from refs |
| 8 | Dress A1, A3, A4 | 7 | main session | - |
| 9 | Move Hooligan mode to the new city (Home, Matchday, Away arrival) | 2 | main session | - |
| 10 | New team-based Police mode (commander + hybrid, arrest to station, mounted unit) | 2, 6 | main session | - |
| 11 | World UI like the references (team labels, rings, order arrow, trouble markers) | 1 | side session | - |
| 12 | A6, A7, A8, A5 greybox + dressing | 8 | later | - |
| 13 | PlayFab cloud save, economy, Unity IAP, AppLovin MAX rewarded ads | 9, 10 | side sessions | ON HOLD (developer 11 Dec: new city first) |
| 14 | Performance pass, captures, docs, review build | all | main session | - |

Concurrency rule: only one session drives the Unity editor and edits scenes at a time. Side
sessions write only their own folders (`Tools/Blender/NewCity/`, `Assets/NewCity/Art/<kit>/`,
`Assets/NewCity/Downloads/`) and their own doc, and do not commit scenes.

## Decisions log

| Date | Decision | Reason |
| --- | --- | --- |
| 11 Dec | Town named Harbourne; home club Riverside FC at Riverside Stadium | Keeps the client's reference names; Riverside no longer names a rival district |
| 11 Dec | No bridges, no river; railway at grade; sea on the south edge | Developer's rule; simpler navigation and streaming |
| 11 Dec | One area per scene, loaded through a travel map; no seamless streaming | Memory budget is one area on mobile |
| 11 Dec | Old Police mode is not ported; new team-based mode built in A2/A3 | Client rejected individual-officer control on 09 Dec |
| 11 Dec | Target 2022+ upper-mid/flagship phones, High and Medium tiers | Developer: "thori high ko target", no lag |
| 11 Dec | Ads: AppLovin MAX, rewarded only | Developer's pick 11 Dec; client allows only opt-in rewarded ads |
| 11 Dec | At most 2 sessions at once; resume paused ones one by one | Developer: do not overload, keep Claude usage in check (Pro plan; 5-hour window was 21% used at the time) |
| 11 Dec | IAP, ads and economy on hold; the new city matching the references comes first | Developer's priority, 11 Dec |
| 11 Dec | Open: character display scale (refs draw people ~1.7x true scale next to vans/buildings). Proposal A in Camera_Match.md: keep 60 m camera, scale character visuals with zoom | Needs a look in the dressed scene before deciding |
| 11 Dec | Paused new sessions: 5-hour usage window at 97% (resets ~20:50 UTC) | Usage rule |

## Gap list after A2 first pass (12 Dec, manager review of A2_reference_dusk_1672x941.png)

1. No people: the refs are mostly crowds (red home fans, blue rivals, police lines). Need crowd characters + instanced crowd at gates/fan zone. Biggest gap.
2. Stadium is a flat red box with a text banner. Needs a real stadium kit: stand bays, roof, floodlight towers, gates with turnstiles, banners/crests, lit concourse.
3. Fan zone is empty paving: needs trees, planters, barrier pens, food trucks, flags, litter, more lamps; tighter spacing.
4. Lighting: dusk reads muddy brown. Need baked lightmaps, bloom on lamps/floodlights, bluer sky ambient vs warm lamps, grading LUT like ref 3/4.
5. Camera framing still tighter than ref 3/4; shows one plaza, not a junction + stadium edge.
Next order: stadium kit (Blender) + lighting/grading pass, then crowds (characters WP6), then fan-zone density.
| 12 Dec | Mobile optimisation is a hard requirement with no visible quality loss: LODs on everything, shared atlases/one material per character, SRP Batcher + GPU instancing, baked lighting, crowd impostors beyond 50 m (done in A2), <= 60 bones per character, ASTC textures, per-area budgets from City_Layout_Design.md section 7 checked each pass | Developer, 12 Dec |
| 12 Dec | PAUSED all new-city sessions and the 2-hour auto-resume until the developer says the Truco project APK is done. Then resume: city-framework (dress A3/A4 with station + police kits), city-props (WP6 characters/horse fixes), then WP6 into A2, dress A1, Hooligan mode, Police mode | Developer: save usage for the Truco APK |
| 12 Dec | WP9 look REJECTED: Hooligan mode overlays (green plot boxes over houses/road, clipped HOME TERRITORY label, flat ground text, old green units) misfit the new city. Redesign as WP9b_Hooligan_City_Fit.md: every old building/task mapped to a real new-city place, territory shown with flags/kerbs/bunting, WP12 pins only, upgrades change real buildings, WP6 home fans. Backend/progression unchanged. Matchday/Away wait for WP9b | Developer: "nayi city me old hooligan mode ko completely match karo nayi city ke hisab se, sare tasks bhi" |
| 12 Dec | Home territory goes in a LARGE OPEN AREA in A1 (walled works yard / cleared lot behind the Firm HQ, gated from the street) so the territory and plots never overlap buildings or roads; plots are real pads. Also: trees/props must never stand on roads (new check) | Developer: "Home territory aik large open area mein hona chahiye taaky building se green box overlap na ho"; "Trees road pe lge hue nazr araha hen" |
| 12 Dec | Unit/crowd presentation APPROVED: the WP12 test render style (wp12_close_2400x1080.png): WP6 characters with thin team-colour foot rings, compact squad label with count, crowds in soft tinted area disc with tension bar, chevron move arrow to dashed target. Apply to all Hooligan (and later Police) units; old green gear circles removed | Developer: "Character representation is image me achi he aesi hen hi hon tw behtr hga sari" |
| 13 Dec | WP6 characters REJECTED by the developer. Chosen: WP6b, Mixamo characters (Adobe account, built-in browser) reskinned to the team kits, decimated to ≤8k tris with LODs, same prefab names so scenes/code are unchanged. Old-city characters not reused | Developer: "current character bilkul bhi theek nahi lg rhe"; chose "Mixamo se behtar" |
| 15 Dec | Character display scale DECIDED: Camera_Match option A (1.0 at 38 m rising to ~1.7 at 60 m+, visual only) plus a readability pass (saturated team colours, cheap rim term, rings/labels resized). Quality upgrade still via WP6b Mixamo (waits for the developer's yes in the city-props session) | Developer: "bht chote hen clear visibility bhi nhi arahi and na hi quality wise maza de rhe hen" |
| 15 Dec | Default environment = evening (Matchday Dusk preset) in all areas and modes; Day kept as an option. Captures in dusk from now on | Developer: "main hamara env mjhe evening mode wala chahiye wo acha lga" |
| 15 Dec | Camera REFRAME: default pitch ~38-42 deg, vFOV 30-35, wider distance to show 3-4 blocks + stadium like police_ref_1 (ours read top-down and too close). Combined with character scale option A; budgets must hold. After the weekly reset (17 Dec 22:00): full Police mode (WP10) and finish Hooligan mode at full flow | Developer: "camera view FOV bhi reference jese nhi lg rha"; "police wala pora mode and hooligan ka pora mode bhi le ao jld se jld" |
| 15 Dec | LOOK-DEV pass: Dusk becomes a BRIGHT golden-hour evening (high exposure/ambient, lifted shadows, warm grading, slight saturation, MSAA/aniso/sharpen, brighter ground materials) to get the clean, clear, bright, realistic read of the refs. Better tree set queued after the weekly reset | Developer: "ref game me cheezn bht clean and clear he saf nazar arahi he bright and nice realistic hamare me abhi yh cheez missing he" |
| 15 Dec | Vehicles get a display scale too (~1.4 at 60 m, fitted to lanes/bays). NAVIGATION RULE: no character or crowd ever passes through a building, wall, fence or gate; NavMesh rebaked with all buildings/walls/props as obstacles, openings only at gates/doors, new checks (no NavMesh in footprints, Play-mode cross-area squad test, Firm Yard reachable only via its gates) | Developer: "cars and characters dono bare karo... koi bhi character kisi bhi house building ke andar se bypass nahi hga... dewar ke aar par nhi jyga proper navigation" |
| 15 Dec | Bright-dusk look REJECTED. Default back to DAY, regraded to match police_ref_1..6 (high sun, sky fill, natural saturated palette, light asphalt, crisp AA); Dusk only as option, revisited later. Camera wider to show stadium + 3-4 blocks. Ref-quality tree set (WP6c). All sessions in parallel at the developer's request despite weekly 96% | Developer: "mjhe ref game images wali lighting chahiye and evening wala filhal hata do... sara sessions chalado aik sath" |
| 18 Dec | Weekly reset: full flow, 4 sessions at the developer's request. city-framework: WP10 Police mode + density pass (reopens Unity); city-assets: WP6c trees; city-buildings: WP4e building quality pass to the refs; city-props: WP5b vehicles/props quality pass (WP6b Mixamo waits: Mixamo logged out, developer must log in). Batch-then-test rule | Developer: "sara kaam resume karo jldi se jldi sare 3d models banao and unity mein lagao" |
| 18 Dec | USAGE RULE changed: ONE session at a time, models first, in order: restore original evening (pre-02412a59) as default; WP6c trees; WP4e buildings; WP5b vehicles/props; WP6b Mixamo (needs developer login); then place models + one test round. WP10 Police mode paused. The Day and bright-dusk regrades were rejected: the original evening was better | Developer: "usage 35% hgya aik sth sare session nhi chalao one by one models complete karo srf"; "pehle jo evening banaya tha wo behtr tha... tmne aur kharab krdiya"; "usage ka khas khayl rakho" |
| 18 Dec | WORKING MODEL: Claude acts as a 15+ yr senior game producer/designer/developer, autonomous, work never stops. Two lanes: (1) MODELS lane, one Blender package at a time (WP4e buildings, then WP5b vehicles/props, then WP6b Mixamo once logged in, then A5-A8 detail); (2) UNITY lane = city-framework only: evening/camera/zoom batch, then COMPLETE POLICE SYSTEM (WP10) in the new city = top M3 priority, then place each finished model set area by area. Batch then one test round | Developer: "senior game producer designer and devloepr 15+ year exp ki trhan act karoge... 1by1 models complete krte jao and aik session me unity side sambhal ke rkho dono end se kaam... complete police ka nizam add krna new city me most important he" |
| 19 Dec | Producer rule: do not wait on the developer; decide and reroute blocked work (WP5b moved from city-props, blocked on a stop it thought was the developer's, to city-assets). Mixamo: developer signs in once in the browser pane; Claude does all WP6b downloads itself in one go | Developer: "tum wait nhi kiya karo... tum khud aik producer ho faisla liya karo khud se"; "bar bar q krna prta he" |
| 19 Dec | WP6b: developer downloaded 5 Mixamo characters (T-pose) and 26 in-place clips (no skin, on Swat) into D:/Tools/Mixamo_Downloads/WP6b. city-assets does LODs, kits and a clip map, reusing the project's own clips and characters; city-framework then wires every clip to its gameplay state (none random) | Developer: "all animations must also be matched the gameplay context not randomly played"; "make thing well optimized and organized" |
| 19 Dec | Focus change: stop vehicles, props, dressing and lighting polish; A5-A8 detail deferred. The models lane does characters and animations only; the Unity lane does gameplay (Police, Hooligan), story tasks, management and presentation to the client requirements | Developer: "gaariyan props yh sb itna imp nhi he... focus sara ab gameplay characters animations and coding game ke story and management" |
| 19 Dec | WP5b street furniture done (city-props): 7 new props plus the Bus_Stop upgrade, isolated check 33/0; vehicles half with city-assets. Art polish now closed per the focus change | city-props report |
| 19 Dec | WP5b vehicles closed (city-assets, check 0 problems). WP6b done: 7 Mixamo characters with kits and LODs, 24 MX clips plus BL_Surrender, and a clip map in WP6b_Characters_Anims.md (isolated check 181 ok / 10 known foot-height issues) | city-assets report |
| 19 Dec | The developer's 3 major goals, in this order: (1) Police mode complete; (2) new WP6b characters installed in game with all old ones removed; (3) Hooligan mode perfect in the new city. Nothing else gets usage | Developer: "yh most major kaam hen abhi ke liye inpe zada focus krna he" |

## Weekly-limit finish plan (19 Dec, the developer's hard rule)

The developer's rule: "hume har haal me weekly limit 100% se pehle kaam finish krna he". On 19 Dec at ~12:00 the weekly limit is at 51% and resets 24 Dec 22:00 PKT. The remaining ~49% must finish the three major goals.

| Goal | Weekly budget | Done when |
|---|---|---|
| 1. Police mode 100%, on the WP6b characters | ~20% | Police runs on A1-A4 with the full flow (briefing to debrief and campaign consequences), under 250 draw calls, only WP6b characters, every clip per the clip map, test round green |
| 2. All old characters removed from the new city | ~8% | Hooligan agents and crowds use WP6b; a check finds zero old characters in any new-city scene or spawn |
| 3. Hooligan mode perfect in the new city | ~15% | Every task, story beat and management flow works and is presentable against the client requirements; Home, Matchday and Away test rounds green |
| Buffer: fixes and the manager | ~6% | – |

Rules until the goals are done:
- After the paired arrest clips land (city-assets), **only one session works**: city-framework (Unity). No art, props or dressing work.
- Each batch is large, with one test round and local commits only; never push.
- The manager's turns stay very short. Captures go out only when big visible progress lands.
- At about 90% weekly with goals still open, cut scope to the minimum that completes goal 1 and then goal 3, and log what is left.
- Phone/device testing is the developer's job on a real device; editor checks are never reported as device validation.
| 19 Dec | Screen UI: the old city's objectives panel, minimap, crew panel and top panel stay unchanged in the new city (Hooligan and Police); the 3D world-space UI stays approved. Horse and rider at 50% scale, always animated by speed | Developer: "UI jo pehle OLD me lgi thi wohi rehgi new me bhi"; "horse bht bara he 50% chota karo" |
| 19 Dec | WP6b arrest chain (city-assets): 12 paired, frame-matched officer/suspect clips plus KneelCuffed and Cell_Sit; Feet-based root with Foot IK; mounted rider and steward kit. Isolated check: 4 known fails (cuff hand 5-8 cm, needs hand IK in code; MX_Kneel_Down 7 cm low). Models lane now idle; one Unity session only | city-assets report |

## Usage efficiency rules (19 Dec)

The developer: "usage well maintained rkho and zada kaam km usage mein efficiently krwao". About 25% of the 5-hour limit went in 15 minutes.
- **One working session only** (city-framework). The other sessions stay idle.
- **Context reset after every committed batch.** The session writes a short `Unity_Lane_Handoff.md` and restarts from it. Long-lived contexts are the biggest cost.
- **No wake-up turns while tests run.** A test round is one command with one turn at the end.
- **Captures only at the batch end**, 3-4 of them, and screenshots go to the developer only for big visible progress.
- **No exploratory reruns or re-reading of big files.** Edit and compile once per batch.
- **The manager stays minimal:** the keep-working cron is now every 3 hours, and session notes do the rest.
| 19 Dec | WP13 Hooligan spec written (T0-T12). T0 decided by the producer: the client rule "Home crew always green" (guardrails, 26 Nov) wins, so the home kit becomes green and the rival stays blue (material/texture only, done in the Unity lane with T1). Goal-3 order: T0, then T1-T3, then T4/T10/T11, then T7/T12, then one test round | Client guardrail; WP13 spec |
| 19 Dec | Speed x2 at low usage: targeted test rounds (only the touched suites; full round every third batch); two Sonnet sessions write the next code in the scratchpad while the Unity round runs; the manager copies it in between rounds so the editor never idles | Developer: "isko 2x tez karo kaam ki speed" |
| 19 Dec | Target is now Sunday 20 Dec, using usage while it lasts. Second Unity lane: a git worktree on D: (branch m3-hooligan-lane, Library copied) where hooligan-spec Play-tests Hooligan WP13 while city-framework does Police in the main project; the manager merges locally, never pushes | Developer: "hamara target kaam 1-2 din sunday tk finish krna he"; "jga banao" |
| 19 Dec | Second Unity editor cancelled by the developer: one editor only (city-framework). T9 goes in through the Unity lane | Developer: "2nd unity editor wala rok do"; "aik pe hi krenge" |
| 19 Dec | Scope added by the developer: PlayFab login scene first, then Main Menu, then mode select (Hooligan/Police), then New/Continue; a Shop scene with daily free rewards and IAP; the full economy connected to the shop. PlayFab/IAP/economy are no longer on hold. PlayFab IDs come later, so the code runs offline behind a PLAYFAB_SDK define with an empty config | Developer: "Playfab ka login scene sb se pehle ayga... Shop ka bhi proper complete scene... Full game economy shop se connect" |
| 19 Dec | The developer's 3 issues from play, top priority: (1) old characters still visible; (2) old 3D world-space buttons still showing; (3) gameplay extremely laggy. Fix all three: WP6b everywhere including baked crowds, only WP12 world UI, and a performance pass (agent cap, pooling, animator culling, LOD update rates, no per-frame allocations), with profiler numbers before and after | Developer: "clean the noise cut the garbage makes the gameplay much more smoother" |
| 19 Dec | WP14 written (front-end, monetization, economy, pro UI, settings, music, responsive). It starts at the next 5-hour reset. GitHub push FAILS: 4 generated combined dressing meshes (`Assets/NewCity/Dressing/Combined/*.asset`, 126-193 MB) are over the 100 MB limit in the unpushed commits. They need removing from those commits plus a .gitignore (they rebuild from the dresser), or Git LFS; the developer must approve the history rewrite | Developer: "yh sare kaam next usage on pe krne hen" |
| 19 Dec | Standing permission: the producer starts fresh sessions without asking when a session's context is high or a fresh start is better. The new session starts from the handoff md and the old one is stopped | Developer: "yh sessions new banaliya karo jb context bht high hojy... without asking me" |
