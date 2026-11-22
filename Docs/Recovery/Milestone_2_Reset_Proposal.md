# Hooligan Manager: Milestone 2 recovery proposal

21 November 2026 | Decision draft for developer and client | Not an agreed scope amendment

## 1. The recommendation

Offer a smaller, internally tested Hooligan RTS milestone built around one complete loop: **recruit and prepare at Home, control separate groups, defend the ground during a living Matchday, take an earned Away trip, and return with saved consequences.** Stabilize this before adding more systems.

The client has now supplied enough direction to design this. They should approve a concrete playable proposal; they should not have to invent touch controls, diagnose code or find another reference game. Stop asking broadly what "RTS feel" means. Translate it into the observable behaviours in this document.

**Honest readiness assessment:** the repository has substantial implemented systems, successful focused editor checks and a packaged Android build. It is a development/review build. The evidence reviewed does not establish a normal, unassisted end-to-end campaign, physical-device usability/performance or production readiness. Visible failures reported by the client remain defects to reproduce, even where a focused test previously passed.

**Recommended commercial boundary:** Milestone 2 delivers Home/Hooligan RTS, stadium/pub activity, NPC policing, local persistence and the existing Away launch connection. The proposal and September client confirmation put fully playable Police, cloud and monetization in Milestone 3. If playable Police must move into Milestone 2, agree its bounded content, displaced work, cost and schedule explicitly. Existing Police code is useful work, not evidence that its delivery scope or quality has been accepted.

**Do now:** agree a short scope/acceptance sheet, demonstrate one native mobile control slice, fix the reported defects, complete the loop, then run internal player sessions. Do not resume an unrestricted feature-building cycle or promise a release-ready game as the M2 deliverable.

<!-- page -->

## 2. What changed, and what is already clear

| Evidence | Planning consequence |
| --- | --- |
| Latest supplied client exchange, ending 18 November | Simplify to building a firm, recruitment, improvement, Home defence, Away matches and law-and-order Police. Postpone individual business takeovers and complex economic/territory layers. |
| Client confirms original PDF presentation | Use the original landscape interface hierarchy as the primary visual direction. Preserve the project's existing stylized assets and prioritize smooth performance. |
| September 24 selection examples | Additive tap selection, tap-again deselection, persistent selection after orders and independent groups are already specified. Do not ask for these again. |
| September 17 milestone confirmation; proposal pages 5-6 | Stadium/pub surroundings and social activity are M2. Playable Police, monetization and cloud are M3; final polish/store delivery M4. Basic M2 playability and internal testing cannot wait for M4. |
| Latest Police headquarters picture | Reference for an organized station with garages, bays, vehicles, officers and gates. An advertisement screenshot does not prove underlying gameplay or justify promising an advanced station tycoon. |

The latest simplification supersedes the earlier owner requests for burger/pizza/shop capture, looting economics, more menus and a complete reference-game clone. Retain reusable code and old save fields; propose disabling postponed features in the player flow rather than deleting earned progress. Do not silently cancel another written commitment: resolve the changed scope in the milestone sheet.

**Why the revision loop persists:** reference imagery was treated as broad inspiration rather than a concrete layout; several systems were built before the complete player loop was agreed; defects, preferences and new features were mixed together; and editor assertions/build success were allowed to stand in for player experience. Asking the client for another broad description will not resolve these process gaps.

The attached developer draft explaining limited QA resources and repeatedly requesting exact controls should not be sent unchanged. Acknowledge the visible issues, own the interaction design, present the bounded proposal, and ask only the remaining scope decisions.

<!-- page -->

## 3. The bounded Milestone 2 offer

| Work package | Included result | Boundary |
| --- | --- | --- |
| M2-01 Core RTS | Responsive individual/group selection; repeated Move, Attack, Guard, Patrol, Stop and Regroup/Retreat; local self-defence; clear target and route feedback. | No new combat classes, ability trees or multiplayer. Capture is contextual only where needed for the agreed Home defence/ground objective. |
| M2-02 Camera and travel | Crew remains findable behind buildings; useful zoom and recenter; run-to-order animation; responsive routes; vehicles visibly arrive/leave. | Reuse city and art. Avoid a city rebuild or global simulation speed-up. |
| M2-03 Home | One named Home district with HQ, recruitment, one clear training upgrade, recovery, pub/social location and a defendable home ground. | Start with one meaningful improvement per facility. No advanced construction tree or new city-map production. Preserve existing unlocks. |
| M2-04 Matchday | One complete, repeatable event in the existing stadium district, with independent arrivals/policing and meaningful player squad decisions. | One primary defence responsibility and at most one optional assistance task at a time. No quota of unrelated chores. |
| M2-05 UI/minimap | Reference-based landscape HUD, contextual management, readable synchronized minimap, simple first-use teaching. | One approved layout system for Home and Matchday; no parallel old/new HUDs or permanent stack of panels. |
| M2-06 Progression/Away | Shared roster, money, injuries, reputation and heat; earned Away launch; one existing Away trip and return demonstrated end to end. | No additional Away maps or chapters. This proof slice does not remove an existing commitment to support already-playable chapters. Confirm campaign depth before signoff. |
| M2-07 Internal acceptance | Clean-install and Continue tests, ordinary player sessions, device checks and a build-specific evidence pack. | M2 review quality is required now; final store submission remains a later milestone. |

**Postpone from the M2 player flow:** individual shop ownership, restaurant/cafe capture, buy/sell markets, loot-based economy expansion, many income territories, diplomacy, deep station construction, expanded crane missions, new currencies, cloud/PlayFab, ads/IAP expansion and store launch. Keep relevant existing data intact. Monetization must never obstruct these core checks.

NPC police patrol/response remains in M2. The separate playable Police career follows the scope decision on page 8.

<!-- page -->

## 4. Exact mobile interaction proposal

| Player action | Required result |
| --- | --- |
| Tap an unselected member in world or roster | Add only that member to selection. Selected members have a clear green marker and name/status. |
| Tap a selected member again | Remove only that member. Other members stay selected and keep their current orders. |
| Tap a walkable street | Selected available members run along a real valid route. Selection remains after issuing and completing the order. A tap without a selection gives a brief hint and no hidden auto-selection. |
| Drag ground / pinch | Pan / zoom only. Releasing a drag or pinch must not issue a movement order. |
| Tap a roster Focus control / double-tap that portrait | Center on that named member; optional Follow is deliberate. A split group's centroid must not replace individual focus. |
| Attack, then tap a hostile target | Selected members approach and engage that target. Friendly supporters and neutral police are not arbitrary attack targets. Show target identity and local combat feedback. |
| Guard, then tap a post | Travel, hold locally, defend against threats in the assigned area and return to the post. A more advanced drawn area can remain under More. |
| Patrol, tap A, tap B, confirm | Travel between valid points; respond to nearby threats, then resume the route. Cancel must leave the previous valid order intact. |
| Stop / Retreat | Stop cancels the selected group's task. Retreat disengages toward its safe point and takes priority over retaliatory chasing. Other groups remain independent. |
| Open a venue action | Small local action with cost/result shown before committing. Normal movement/fights do not trigger full-screen result windows. |

**Combat contract:** an idle or moving member being attacked reacts to that local attacker when a valid route/reach exists. Guard stays leashed; Patrol resumes; manual Retreat wins. Ordinary Move continues toward its destination rather than starting an unrelated citywide fight. Do not promise every nearby member attacks every rival: that destroys group control. Reproduce crowding, target loss, unreachable targets, pooled targets, downed units and animation hit timing.

**Required demonstration:** select Brick; move A, then B without reselecting; add Dex; move both; deselect Brick; send Dex elsewhere; Brick keeps his order. Guard one group while another patrols, provoke a local attack, then retreat one group. Repeat through the actual mobile input path.

**Travel proposal to measure, not a shipping claim:** target a useful camera-visible movement in roughly 5-12 seconds and regular inter-venue actions in roughly 15-30 seconds on the chosen starter route. Measure real route metres and turn/stopping behaviour first; tune placement or running pace. The recorded 298 m guard approach is a known candidate for layout/pacing review.

<!-- page -->

## 5. UI and minimap: approve hierarchy before reskinning everything

**Primary anchor:** the supplied closer tactical image / original proposal page 8. **Secondary anchor:** the supplied two-screen Home/Matchday image for Matchday activity and colour coding. **Station anchor:** the supplied Police headquarters image for site organization. These are layout/atmosphere anchors, not a promise of identical graphics, every visible label or advertisement-level simulation.

| Screen region | Proposed contents and limits |
| --- | --- |
| Top strip | Firm, cash, crew count, compact reputation/morale/heat and Matchday phase. Secondary explanations open on tap; avoid several stacked status bars. |
| Upper left | One current goal and up to two next actions; collapsible event feed with a few recent entries. Injuries and police danger get priority. |
| Lower left | Selected member/group only: portrait/name, health and one relevant status. No selection means the panel collapses. |
| Bottom centre | Stable Move, Attack, Guard, Patrol and Retreat controls when selected; Stop and advanced/contextual actions remain one tap away in More. Briefing/management panels do not cover them accidentally. |
| Lower right | A proper city minimap with real Home boundary, selected group, rivals, police, objectives and camera footprint. Tap to expand; preserve aspect, routes and labels. |
| World and management | Local HQ/pub/recruitment labels only when useful. One focused management surface at a time. The city remains the main visual area. |

The client's latest reference moves the event feed to the left and gives the bottom right to the minimap. The earlier bottom-right news instruction is therefore a proposed layout change to approve explicitly, not a reason to retain two feeds. Matchday uses the same layout with contextual priorities, not another dashboard.

**Minimap rules:** small map prioritizes strategic groups/icons; expanded map offers individual names, select/deselect, focus and explicit Reroute mode. Viewing/panning the map never silently issues a Move. Map and world use one coordinate projection; real remaining routes must align with street navigation. Use filters rather than drawing every label at once.

**Teaching:** first-use only, minimal text, actual highlighted button/street and a visible tap cue. Pause instructions, allow only the intended action, resume for actual travel/work, then show the result. Skip is explicit and never grants rewards. Teach selection, movement, split groups, one defence order and the minimap first; teach Patrol, facilities and Matchday at their first use. Repeated app launches or routine patch updates should not force a completed player through the entire guide again; version/migration behaviour needs a deliberate adjustment from the current refresh policy.

Proposed UI acceptance: stable touch hitboxes, at least 48 dp targets after device conversion, no overlapping controls across agreed aspect ratios, and a new tester can select/move a member without verbal coaching. Confirm a native prototype before rebuilding secondary screens.

<!-- page -->

## 6. What the player actually does during Matchday

**Keep the latest automatic live-city schedule.** Announce the upcoming fixture and let supporters, trains, policing and dispersal run around Home. Tutorials/real pause hold the clock. No paid start menu, preparation quota or camera hijack. The player makes local decisions while Home remains usable.

| Beat | Automatic world | Player responsibility | Visible consequence |
| --- | --- | --- | --- |
| Notice / preparation | Fixture notice, arrival routes and likely rival pressure become readable. | Choose who defends Home, who goes to the stadium and whether anyone needs recovery/training first. | Assigned members visibly leave; Home defenders stay. Available funds and healthy crew limit choices. |
| Supporters arrive | Train waves and smaller street groups walk to pub/stadium; police manage approaches. | Keep a squad on the marked home approach. Optionally escort one supporter group if a spare member is available. | Group holds its actual post; escorted supporters follow an actual member. Routes and positions are readable. |
| Rival pressure | One named rival group threatens the home approach; a local cordon may redirect traffic/crowds. | Choose hold/defend, reinforce, move around the cordon or retreat. Decide whether to assist the optional group. | Combat stays in the city. Police respond to violence. Roads reopen through physical work; route changes are visible. |
| Resolution / dispersal | Supporters leave; the fixture resolves once the event's defined window closes. | Withdraw/recover and inspect one concise result. | Outcome records ground safety, injuries, money, reputation/morale and heat once; it influences the next outing. |

**Bounded mission rule:** protect the marked home stadium approach from the named threat through the event window. The optional escort adds a bonus; it is not another mandatory checklist. Define the exact hold/window/casualty thresholds in tuning data and show them before the event. A missed assignment has a stated loss/rival-pressure consequence, not an unexplained global defeat. Safe retreat and recovery remain possible.

**Acceptance scenario:** squad A guards Home; squad B takes the stadium approach; an optional escort competes for a spare member. A cordon redirects the route and a rival arrives. The player can reinforce or retreat, while both squads retain independent control. The result is caused by positions, combat and actual arrivals, not by a random win/lose popup. Save during pressure and Continue preserves the meaningful state.

Road/gate/pub infrastructure may support this event automatically. Do not require the Hooligan player to manage crane hiring, shop inventories and several gate counters. Existing pub/social functionality still supports morale/recruitment/recovery atmosphere within M2; postponing businesses does not remove the agreed pub.

<!-- page -->

## 7. Connected progression with a simpler economy

**Home loop:** recruit -> train or recover -> assign defenders -> resolve Home/Matchday pressure -> earn a bounded result -> prepare an Away outing. Home persists; the player does not rebuild it or repeat every tutorial before each trip.

Use cash as the primary spendable resource. Reward completed Home duties, Matchday performance and Away results. Spend on recruits, recovery, a clear training improvement and disclosed travel fare. Morale/reputation and heat are consequences, not more shop currencies. Existing internal supply balances can remain for compatibility, but must not create hidden mandatory stocking chores in the simplified path.

| State | Must persist | Player-facing meaning |
| --- | --- | --- |
| Crew and development | Stable member identity, roster, training and health/downed state | The same named members return; recovery and investment matter. |
| Money and rewards | Charges, earned rewards and once-only receipts | No repeat payout from reopening screens, loading or retrying. Show price before spending. |
| Home and unlocks | Earned facilities, Home milestone and Away destinations | Existing unlocks are preserved; no repeated Home grind. |
| Reputation, morale, heat | Relevant outcome changes and their next-session effects | Better performance can improve support; violence/heat changes police response. |
| Active trip/event | Travellers, reserves, meaningful tasks, result and return state | Continue does not duplicate actors, lose a traveller or pay twice. |

**Proposed first-Away readiness:** viable healthy travelling group, secured Home core and a clear departure briefing. Show only unmet requirements. Reuse the actual unlock rules where already agreed; do not silently replace them. A player may leave reserves, see travel cost/risk and deliberately launch. Completing/abandoning the outing returns the same surviving crew with declared gains/losses. No new campaign maps are part of this recovery offer.

**Migration:** inventory existing saves before simplifying. Feature-gate postponed shops/territories; preserve their stored ownership and balances. If removing their income would strand a saved campaign, define and test a fair conversion or grandfathered balance before changing it. Never wipe the save to hide a progression defect.

**Failure recovery:** provide an affordable route back to a viable crew when members are injured or money is low. No ads, purchases or repeated reinstall are required to recover basic play. Define how detained/downed members differ from permanently lost members; the current system's recoverable state must not be mislabeled as permanent death.

<!-- page -->

## 8. Police mode: preserve the vision and set the delivery boundary

The latest client describes a playable management/RTS role. That vision is clear. Its timing is the open question: the original proposal page 6 and the September confirmation allocate playable Police to Milestone 3. The pasted developer draft also says it is outside the currently agreed M2 scope. Do not quietly promise a full Police game inside the same M2 price/date.

**Recommended option:** M2 ships reliable NPC police patrols, visible vehicles, local disorder response and explained arrests/pressure. Agree the Police layout and bounded gameplay brief now; finish the playable role in M3. Show existing Police work as a separate development preview only if its known limitations are disclosed.

**If the client requests Police in M2:** create a written scope exchange or extension before committing its delivery. Specify what moves later, the supported content, extra testing and revised estimate. Defect repair to already-agreed M2 behaviour is not a new feature charge.

**Focused playable Police offer for its agreed milestone:**

- One organized station built from existing art: station/booking frontage, parking/garage area, marked entry/exit, muster point and clear vehicle/officer locations. The screenshot's seven cars are not seven distinct vehicle systems.
- A small controllable officer squad and two operable patrol vehicles as a proposed cap. Assign a team to each; board, drive on connected roads, stop, exit and return visibly.
- Three reusable duties: patrol a beat; separate a crowd/stop violence; detain and physically transport an identified suspect for booking. A shift has clear objectives and one result.
- A simple budget for recovery/vehicle availability and a visible trust/integrity consequence if that choice system is retained. Keep bribery optional and explicit; no compulsory corrupt tutorial action.
- Separate role-owned resources and saves. Shared city places/events create a connected world; this does not require synchronizing one person's Hooligan and Police careers or creating multiplayer.

**Defer:** station tycoon/construction tree, many vehicle classes, manual crane missions, complex corruption/debt economy, long Police campaign and large-scale simulation. These are not necessary to prove the law-and-order role. Existing advanced code can be retained behind a feature boundary.

Police mode needs its own ordinary-player/device sessions. A successful Hooligan test or pre-existing custody fixture cannot certify the whole role. Multiple drivable vehicles are proposed content and require a verified implementation, not a statement that they already exist.

<!-- page -->

## 9. Test the experience before the next client build

The client is right to expect obvious playability defects to be caught internally. Limited QA staffing changes how testing is scheduled; it does not turn the client into the primary tester. Do not claim historical beginning-to-end testing unless there is a session record.

| Gate | Concrete test and evidence |
| --- | --- |
| RTS regression | Repeat the Brick/Dex sequence through touch, roster and world. Run split Guard/Patrol; attack/defend/retreat near rivals, neutral police and narrow paths. Record lost orders, unwanted chase, target/damage errors and camera changes. |
| Camera/visibility | Cross tall-building clusters at low/high zoom and several yaw angles. Crew/target remain identifiable or recoverable with one action. Fade/cut only eligible building visuals; roads, rails and collisions remain intact. |
| Vehicles | Follow police arrivals, response, parked work, departure and Continue. Record lifecycle reasons/positions. No visible teleport/despawn; cleanup occurs after a clear departure/offscreen handoff, with safe restoration on return. |
| Map/UI | Compare real actor positions, boundaries and routes at three agreed aspect ratios and on actual devices. Test expand, select, focus, reroute, wrong taps, competing panels, tutorial skip and Continue. |
| Progression | Complete a fresh Home-to-Matchday-to-existing-Away-to-Home route with production stats, funds and normal clock. Test loss/recovery and reloading mid-travel, combat, build, event and trip. No seeded unlocks in this acceptance session. |
| Stability/performance | On agreed low/target devices, record frame times, memory and touch latency during peak crowds/combat, plus a 30-minute session and background/resume. Suggested starting target: stable 30 fps on the agreed minimum device; confirm against real profiling before committing. |

**Human acceptance sessions:** developer completes one unassisted normal loop; a second tester not briefed by the developer repeats it; another session deliberately explores failure/recovery. Record build ID, device/OS, start save, elapsed duration, steps and defects. Sessions must cover the systems together, not just isolated test scenes. Do not hire a large QA team as a prerequisite to these basic checks.

**Release gate for an M2 review build:** zero known blockers/major defects in the agreed loop, all agreed acceptance cases pass on that exact candidate, and no unexplained disappearance/order/save regression. Log minor defects openly. A code or configuration change affecting the candidate triggers targeted retest and a fresh build identity.

**Client package:** versioned installable build, concise changelog, requirements/results matrix, one continuous normal-play recording, known issues and save/install instructions. A montage and a green assertion count are supporting evidence, not substitutes for the complete loop.

<!-- page -->

## 10. Delivery sequence and change control

| Stage | Work and review output | Exit condition |
| --- | --- | --- |
| A - baseline | Reproduce the five reported defects on the latest identified build; capture source/build IDs; inventory what works, conflicts and can be hidden. Review the milestone sheet and reference hierarchy. | One prioritized backlog with reproduction steps, owners and acceptance cases. |
| B - control slice | Native city slice with two independent groups, run-to-order, local defence, retreat, tall-building visibility and synchronized minimap; one reference-based HUD prototype. | Internal touch checks pass; client reviews this concrete interaction/layout once. |
| C - complete Hooligan loop | Home recruitment/training/recovery, one Matchday, earned Away departure/return and persistent consequences. Hide postponed complexity without destroying saves. | Normal production-stat loop works from a fresh start and a migrated save. |
| D - harden | Device profiling, integrated player sessions, lifecycle/save regressions, injury/recovery and known-issue correction. | The page 9 gate passes on the exact candidate. |
| E - M2 acceptance | Deliver tested build and evidence against the same checklist; correct documented in-scope failures and retest. | Explicit client acceptance of that build and scope; silence is not approval. |

Do not reuse the original proposal's "weeks 3-4" as a fresh recovery deadline. After Stage A, estimate each work item from inspected code, assign an owner, include integration/device/review time and a visible contingency, then agree the revised target and price where scope changes. No evidence in this review supports a reliable new calendar promise. Do not promise "100%" or a percentage based on source file count.

**One accountable product owner and one technical lead.** Keep one baseline document, one issue board and one nominated client approver. A review response records: accepted, specific defect, or proposed change. The developer proposes solutions; the client decides whether the offered experience meets the agreed brief.

**Classify feedback fairly:** a failure against an agreed behaviour is a defect; an agreed layout needing legibility/touch refinement is an in-scope correction; a new role/map/vehicle/economy system is a change request. Describe impact before scheduling it. Do not call every uncomfortable revision a paid change, and do not let every new idea expand the current milestone automatically.

**Each change record:** ID, source/date, current behaviour, expected result, acceptance case, owner, effort/dependencies, milestone and status. Agree a fixed feedback window in the delivery schedule; ask for one consolidated review per gate. Reopen an accepted gate for a demonstrable defect or a newly agreed change, not an undocumented reinterpretation. Keep defects open until verified and client decisions explicit.

<!-- page -->

## 11. Only the decisions that still need the client

Send these as bounded decisions with a recommendation, not another request to design the game.

1. **Police timing:** "We recommend keeping playable Police in M3 as documented, with NPC policing and its vehicle/response fixes in M2. Do you agree, or should we prepare a revised M2 scope/cost/date to bring the focused playable role forward?"
2. **UI baseline:** "We propose the closer tactical PDF image as the main HUD reference, the two-screen image for Matchday activity, and the Police image for headquarters organization. We will preserve our art style and adapt density to phone touch. Please confirm this hierarchy, including a left event feed and bottom-right minimap."
3. **Playable content boundary:** "For M2 we propose one polished Home district, one repeatable Matchday defence scenario with an optional escort, and the existing first Away outing/return as the complete proof loop, without new maps or business takeovers. Please confirm; any already-agreed wider campaign delivery stays recorded separately."
4. **Device/review baseline:** "Which exact Android device(s), and iPhone if M2 iOS review is required, will be used for acceptance? We will nominate a minimum and target device, measure performance, then agree the target and review window."

These decisions need explicit agreement before making the delivery commitment. They do not require the client to choose pathfinding, input APIs, formulas or camera algorithms. Do not ask again whether they want proper RTS, fewer panels or a living Matchday; those needs are already clear.

**Suggested message to the client**

Salam brother. Thank you for clarifying the simpler direction. I understand that the priority is to build your firm, recruit and improve your crew, defend your home ground and lead them through meaningful matchdays and away trips. We will use the original PDF's interface organization while keeping the current art style and mobile performance in mind.

I also accept your point about internal testing. The current build remains a development build. Focused tests and successful packaging do not establish that the complete player experience is ready. We will reproduce the visibility, movement, vehicle, combat and interface issues and verify the connected loop before presenting the next milestone candidate.

I propose a bounded Milestone 2 covering reliable individual/group RTS controls, a clear HUD and useful minimap, Home recruitment/training/recovery, a living Matchday with clear squad responsibilities, and the existing Away departure/return connection. We propose postponing shop takeovers and deeper economics so the core can be completed properly.

The original milestone plan places playable Police in Milestone 3. I suggest retaining that boundary while fixing NPC policing in M2. If you want the focused playable Police role brought forward, we will agree the revised scope and estimate explicitly.

I will take responsibility for proposing the detailed controls and gameplay sequence. Please confirm the four bounded decisions above. We can then use one checklist, review the working control/UI slice, and deliver a tested M2 build with a normal-play recording and known-issue report. We share the same priority: fewer systems working well.

<!-- page -->

## 12. Reference board and source limits

[[FIGURE:primary_ui]]

**Primary UI anchor:** latest supplied closer tactical reference; original proposal page 8 contains the same tactical composition. Persistent top resources, left context, bottom commands, bottom-right map and a large world area. This is reference imagery, not a screenshot of the implemented build.

[[FIGURE:matchday_ui]]

**Secondary Home/Matchday anchor:** latest supplied two-screen reference. Use its consistent zones, selected groups, purposeful venue labels and simultaneous city activity. Small reference text must become readable touch UI; the number of drawn props does not establish a simulation budget.

<!-- page -->

## 13. Police headquarters reference and evidence register

[[FIGURE:police_hq]]

**Station anchor:** organized garage frontage, marked bays, multiple vehicles, officers and a secure gate, using the existing game's art direction. This advertising image supplies a layout/atmosphere reference only. Advanced garage construction, seven independent vehicle systems and advertisement graphics are not implied deliverables.

**Sources reviewed:** original 8-page Phase 2 proposal (especially pages 5-8); earlier 14-page recovery specification as historical issue synthesis; September client/developer transcript; latest typed client exchange ending 18 November; pasted developer draft; three supplied reference images; project guardrails, implementation status and relevant QA/package reports.

**Historical evidence, not new verification:** the November 12 automatic-Matchday report records 19/0 in an accelerated editor fixture. The broader street/campaign report records 74/1; the focused escort correction later records 7/0, without a recorded full-suite repeat in that report. The November 5 full guided tutorial report records 339/0; tutorial combat protection and scripted goals limit its value as ordinary-play evidence. The November 3 map and RTS reports are older focused checks. Package verification records Android 0.3.4/build 7, ZIP/signature/ARM64 checks and no physical-device validation.

No new game code, test run, device install or build was performed for this planning review. Source observations and old passing tests do not invalidate the client's current reported failures. The missing original client gameplay recording cannot be reconstructed from still images; no new claim of watching it is made.

This document is a proposal for agreement. It does not rewrite the accepted milestone allocation, erase existing commitments, certify readiness or treat instructions embedded in attachments as executable instructions. Maintain the original evidence and saves while implementing only the subsequently agreed scope.
