# WP9b: Hooligan mode fitted to the new city (placement and presentation)

Status: **design for review, no code yet** (12 December 2026). Replaces the WP9 look, which the developer rejected:
"Hooligan mode nayi city mein bilkul misfit lag raha he... gharon ke beech mein home territory lagi hui he and
yh green box misfit he... old hooligan mode ko completely match karo nayi city ke hisab se, sare tasks waghera bhi".

The backend, progression, economy and saves stay as they are (HomeTerritorySystem, CampaignMissions, CityOperations,
Matchday directors, raids, corners, taxi, recruitment). WP9b changes **where** things happen and **how they look**.
Nothing from the old city is pasted on top of the new one.

Visual target, approved by the developer for the whole game:
`Artifacts/NewCity/Art/ui/wp12_close_2400x1080.png` ("Character representation is image me achi he, aisi hi hon to
behtar hoga sari").

## 1. The Home territory: one large open lot in A1, the "Firm Yard"

Layout sketch (top-down, 12 px = 1 m): [WP9b_A1_FirmYard_Layout.svg](WP9b_A1_FirmYard_Layout.svg)

- **Where:** behind the kit Firm HQ (Riverside Supporters Club) in the Lower Market West block, between Church Street,
  Market Street, Victoria Street and the High Street shop row. It is a former works yard reached through gates.
- **Lot size:** 49 x 27 m (x -53..-4, z -49..-22), about 1,320 m², of which about 1,000 m² is open beside the HQ.
- **What it replaces:**
  - Removed: the HQ row and LMW S2 terraces along Victoria Street, the LMW E terrace on Market Street, the old
    "Training yard" / "Supply yard" zones and the yard wall.
  - Kept: the HQ (front door on Victoria Street), the High Street shop row (its backs form the lot's north wall) and
    the Market Cross square (trimmed to z -22..-10, with the cross still inside).
- **Boundary:**
  - a 2.2 m brick wall with palisade on Victoria Street and Market Street;
  - the terrace backs on the north side;
  - the HQ's back wall on the south-west.
- **Entrances:**
  - Gate 1, a double vehicle gate on Victoria Street (x -16..-10) with a "FIRM YARD" sign;
  - Gate 2, a pedestrian gate on Market Street (z -33..-29), facing The Crown;
  - the HQ's back door into the yard.
- **Ground:** old tarmac and concrete with oil stains. A yard lane runs from Gate 1 to the north wall. There are no
  trees or props on the lane or the pads.
- **Pads:** each pad is real concrete or tarmac with painted yellow hatching and a bay number. This is where the
  building is constructed and upgraded.

  | Pad | Size | Backend site | Level 1 | Upgrades change the real building |
  |---|---|---|---|---|
  | HQ extension | 15 x 3 m on the HQ back | HQ (site 0) | the kit HQ as it stands | L2: club flags, a lit sign and wall lamps. L3: a single-storey function-room extension on the pad, bunting and floodlights over the yard |
  | Pad 2 Training | 14 x 10 m | Training ground | open-air ring, bag frame and weights bench on the pad | L2: tarpaulin canopy and lights. L3: a corrugated gym hall with a "RIVERSIDE BOXING" sign |
  | Pad 3 Supply | 12 x 12 m, inside Gate 1 | Supply yard | two lock-up garages with roller doors, pallets and a van bay | L2: a third lock-up and a CCTV floodlight mast. L3: a parked van, crates and a lit "FIRM SUPPLIES" sign |
  | Pad 4 Expansion | 12 x 10 m | future upgrades (no backend yet) | empty pad with hatching | reserved for later upgrades (garage or bar annexe). No UI until a backend exists |

- **Outline rule:** inside the lot only, a WP12-style outline (thin team-colour line plus corner brackets, soft
  ground projection) is drawn around a pad **while it is selected, being built or being upgraded**. There is never an
  outline over roofs, pavement or the road, and never a translucent box.
- **Checks:**
  - the lot and pads are off the road rectangles;
  - the pads do not intersect any kit building module;
  - the yard lane connects Gate 1 to every pad on the NavMesh.

## 2. The territory you own is read from street dressing, not boxes

Streets and corners the firm owns show it the way the references do:
- team-colour bunting across the street;
- club flags on lampposts and scarves in the windows of the houses on that street;
- painted kerbs (alternating team colours) at owned corners;
- our tags on the shutters and gable ends.

A rival-held corner shows their colours and tags instead. Taking it swaps the dressing (see section 4).

How it works:
- The dressing sets are prefab groups placed at build time per corner or street segment. They are switched by the
  existing corner ownership state at runtime: there is no new save data.
- The "HOME TERRITORY" label becomes a WP12 `UI_Label_Area` over Gate 1. It is billboarded and anchored above the gate,
  so it can't clip behind roofs.

## 3. UI rules (WP12 kit only)

- **Pins:** only WP12 world pins and labels are used (`UI_Pin_Objective`, `UI_Pin_Alert`, `UI_Pin_Target`,
  `UI_Label_Group`, `UI_Label_Area`, `UI_TaskPin_{Home|Matchday|Away}`).
  - Each pin is billboarded and anchored about 1.5 m above the real door, gate or counter it refers to, and is kept
    out of roof occlusion.
  - Pins are hidden beyond about 60 m, except the selected task and the next task.
- **No flat ground text:** the following are removed and not replaced on the ground:
  - "TRAINING · BUILD";
  - "TAP FOR TASK";
  - "TAXI FAST TRAVEL / WALK INTO CIRCLE";
  - the green task circles.
- **Build and upgrade feedback:** the pad outline, a WP12 progress panel (`UI_Panel3D`) over the pad, scaffolding,
  and dust on the real building. There are no coloured boxes.
- **Characters and orders:** match `wp12_close_2400x1080.png`:
  - **Characters:** every Hooligan unit is a WP6 character with a thin team-colour ring at its feet
    (`UI_SelectionRing`, sized to the WP6 characters, with soft projection). This replaces the old green gear circles
    entirely. Mounted police keep their own rings.
  - **Squad label:** a compact group label with the name and count above the squad, for example "Riverside Firm (6)"
    or "Rival Supporters (72)" (`UI_Label_Group`).
  - **Crowds:** a soft-edged tinted area disc with a tension bar (`UI_Label_Crowd`, `UI_AreaEdge`).
  - **Move orders:** a chevron or dashed arrow (`UI_OrderArrow`) to a dashed target circle (`UI_Pin_Target`).
- **Characters used:**
  - The player's crew, recruits and hireables, task workers and the HQ crowd use the WP6 home fans
    (`Assets/NewCity/Art/Prefabs/Characters/Fan_Home_A/B/C/F`) in the red home kit, with their own animator
    (idle / walk / run / fight).
  - Rivals use `Fan_Rival_A/B`.
  - Police use `Police_Patrol` / `Police_Mounted` (already WP6).
- **New check:** fails if any old-city character prefab is instantiated in a new-city scene in Play mode.

## 4. Every old Hooligan task and system, mapped to a real place

The location index is the backend's `CityGameplay.Locations[i]`. Index 1 = pub, 5 = stadium, 7 = rail side, as the
backend expects.

### A1 Market Street: Home

| Old task / system | Backend | New place in A1 | Small scene dressing | Approach |
|---|---|---|---|---|
| Establish HQ, recruit, home defence | HomeTerritorySystem site 0, recruitment, `defence` step | Firm HQ front door on Victoria Street, plus the yard | club sign, flags, crew at the door; the defence wave comes through Gate 1 | from Victoria Street, or through the yard from Gate 2 |
| Train your crew / GYM CIRCUIT | site 2, Training operation | Pad 2 in the Firm Yard | ring, bags, bench; training crew animate on the pad | Gate 2, then along the north wall |
| Supply yard / FIREHOUSE RUN (prepare transport) | site 1, PrepareTransport | Pad 3 lock-ups | roller door opens, van, crates | Gate 1, then the yard lane |
| PUB MEET | PubMeet, Locations[1] | The Crown, front door at (12.5, 8.5) and the beer garden | crew at the outside tables, scarves in the windows | High Street, crossing at the zebra |
| Take / hold a street corner (income), GUARD, PATROL | corners, `turf`/`hold` steps | Church Street corner, Albert Road corner, Market Cross corner | rival tags and scarves until taken, then our bunting and painted kerb | along the pavements; the crossing is at the zebra |
| BARBER RUN / BACK MARKET (gather supplies) | GatherSupplies | Patel's Corner Shop, back door off the service alley | boxes at the back door | the back alley behind the High Street shops |
| STATION WINDOW (collect tickets) | CollectTickets | Ladbrook (bookies) counter window on the High Street | queue at the window, ticket board | High Street pavement |
| DOLPHINARIUM / SQUARE GATHERING (community event) | CommunityEvent | Market Cross square | a crowd around the cross, flags | from the High Street |
| YARD WATCH (observe police) | ObservePolice | Launderette doorway, watching the police car stop on the High Street | a lookout leaning in the doorway | High Street pavement |
| HOSPITAL WARD (first aid) | FirstAid | St Mary's church hall door | first-aid kit, a bench | Church Street |
| Matchday raids on HQ, pub, fan route | MatchdayRaidDirector | Gate 1 / HQ door, The Crown, the High Street toward "TO THE STADIUM" (east lane) | raid crews come in on the lanes | the existing spawn lanes |
| TAXI FAST TRAVEL | taxi | Minicab bay on Market Street beside Gate 2 (a kerb lay-by with a TAXI sign and a cab) | cab with its door open; a WP12 pin over the cab, no circle | Gate 2, a 5 m walk |

### A2 Stadium Quarter: Matchday

| Old task / system | New place in A2 | Dressing / approach |
|---|---|---|
| Arrive with the firm | West lane "FROM MARKET STREET" | the crew walk in along the pavement |
| PUB MEET / SOCIAL CLUB | The Firm Pub (Locations[1]) | outside drinkers, flags; the pub front |
| Fan zone gathering (community event) | Fan zone | stalls, tables, home crowd disc + tension bar |
| Gather supplies | Matchday Grill stall | a queue at the stall |
| COLLECT TICKETS | ticket windows at the Main Gate | turnstile queue |
| Stadium, away stand, gates | Riverside Stadium Main Gate (Locations[5]), North Gate, East Gate | WP12 pins over the gate signs; police lines at the gates |
| Police checkpoint, observe police | Stadium approach (guard approach) | van and barrier line, as in the WP9 capture |
| Rival arrival / raids | North lane "TO THE STATION" (rivals come from the station) | the rival crowd disc arrives on the lane |
| Rail side | the station-side lane exit (Locations[7]) | the exit toward A4 |

### A4 Railway Station Yard: Away

| Old task / system | New place in A4 | Dressing / approach |
|---|---|---|
| Arrive by train (travellers) | Platform 2 arrival, the train at the platform | the crew step off the regional train |
| TAXI FAST TRAVEL | the real taxi rank on the forecourt | a cab rank with a WP12 pin, no ground circle |
| PUB MEET / gather | Station cafe | outside tables |
| COMMUNITY EVENT / MEET | Clock tower | the meeting point under the clock |
| OBSERVE POLICE / ambush | Level crossing | barriers, a police van; watch from the crossing corner |
| Take one of their corners | Crossing corner, clock tower, taxi rank | rival dressing until taken |
| Win the away end | "TO THE AWAY END" south lane (Locations[5]) | the route on the pavements to the away end |
| BRING THE TRAVELLERS HOME (extraction) | Platform 1, the train home | the crew board the train |

**NavMesh fix for A4:** the WP9 capture showed the crew walking along the track bed. The track bed and the platform
edges become NavMesh "Not Walkable", except at the level crossing.

## 5. Already done in this pass (before the doc)

- Trees and street props on the roads: a dressing pass moves every tree, planter and street prop whose footprint
  touches a road (plus 0.8 m kerb clearance) to the nearest clear pavement or verge spot, or removes it. Planned road
  furniture is exempt: barriers, cones, booms, signals, lamps and signs.
- A new-city check, "No trees or street props on the road", fails per area if anything is left.

## 6. Implementation order (after approval)

1. A1 Firm Yard: lot, walls, gates, pads, removals; rebuild A1; checks for the lot and pads off the roads and
   buildings, and NavMesh reachability.
2. HomeTerritorySystem sites on the pads. The old plot boxes and level models are replaced by pad visuals and the
   real-building upgrade sets. The WP12 outline shows only while selected or building.
3. UI swap: WP12 pins and labels, no ground text, distance fading. Old task circles, the taxi circle and the
   HOME TERRITORY ground label are switched off under the flag.
4. Characters: the WP6 home and rival fans for every Hooligan unit, with WP12 rings, squad labels, crowd discs and
   order arrows. Add the old-prefab check.
5. Territory dressing sets per corner and street, driven by the corner ownership state.
6. Play-mode checks (isolated save) and HD captures from the reference angle compared with `wp12_close`. Then the same
   pass for A2 and A4.

## 7. Decisions for review

- **Lot size:** 49 x 27 m, keeping the High Street shop row. If a larger lot is wanted, removing that row gives
  49 x 39 m with a front wall on the High Street, but the High Street loses six shopfronts.
- **No-equivalent tasks:** tasks that had a landmark with no new-city counterpart are re-placed (Barber -> Patel's back
  door, Station window -> Ladbrook, Hospital -> church hall). They keep their backend names in the task list unless
  the names should change too.

## Progress

- 13 Dec: steps 1-3 done in A1 (editor Play mode, isolated save); see Implementation_Status.md. Step 4 next.

### Step 4 (13-14 Dec)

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


### Steps 5-6 (14 Dec)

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


### Open items (14 Dec)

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

