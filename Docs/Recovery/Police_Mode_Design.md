# Police Mode: client requirements and M3 design

Written 08 December 2026 for Milestone 3. This doc first lists what the client and
developer actually said about Police, then gives the design built from it.

Existing code is a backend to reuse, not the spec:
- `PoliceCityMode`, `PoliceCampaignStore`, `PolicePatrolVehicle`, `PoliceCrowdOperations`,
  `PoliceRecoveryVehicle`;
- `CityRoadIncidentSystem`, `MatchdayBarrierLife`, `MatchdayPoliceResponse`.

## 1. What the client said (sources)

| # | Source | Requirement (condensed, client's words in quotes) |
| --- | --- | --- |
| C1 | Client chat, Nov 2026 ("simplify the concept") | "The police have one main purpose: **maintain law and order**." "Manage police **officers, vehicles and resources**." "**Patrol** areas, **respond to incidents**, **control crowds** and **prevent violence**." "A playable **RTS/management** experience, not just background characters." |
| C2 | Client chat with the HQ picture, 18 Nov (`Sources/November_18_References/police_hq.png`) | "A proper police headquarters with **garages, multiple police vehicles, officers, parking areas, security gates** and a clearly organised environment." "Use the graphics style … you are already developing." "Performance … must always come first." "The player manages **officers, vehicles, patrols, dispatch operations and the police station itself** – not simply a menu with police missions." |
| C3 | Phase 2 proposal p3 + p6 (contract) | "Control a small officer squad using the **same RTS command language**." "Patrol, respond to disorder, **secure an area** and **arrest targeted firm members**." "Dedicated objective/result flow connected to the existing police systems." Boundary: "advanced police campaign progression, online multiplayer and large-scale simulation remain future expansion items." M3 deliverable: "Android/iOS review builds demonstrating police, cloud save and monetization." |
| C4 | Client chat, Nov (Matchday / world) | Police "patrol, monitor groups, respond to incidents, control crowds and attempt to maintain order." Matchday has Preparation → Arrival → Matchday → Full-time → Aftermath. Several things happen at once. The minimap shows police units. |
| C5 | Client WhatsApp, Sept | "Police are another faction in the world." "One living city + multiple groups + multiple events at the same time + player-controlled camera + player-controlled units + strategic decisions." Interactions must not stop the whole game. Popups only for real decisions. Police vehicles never vanish without a reason. |
| C6 | Owner corrections, Nov (`AI_SCOPE_GUARDRAILS.txt`) | Police stop both sides of a fight. Police pursue and arrest fighting crew, rivals and supporters. Road closures use marked cars, foot officers, cones and barriers, and police work reopens them. Several officers board a player-controlled car (tap to drive, exit). Physical custody, van booking, and bribe/integrity/trust consequences. |
| C7 | Developer chats, Dec 2026 | "Nothing static or dummy … police do something useful." Police block roads to hold crowds back, place barriers, and supporters pull them down. Use only the "Police Car New" model, bigger than the characters. Show roadblocks on the minimap. |
| C8 | Client, Nov | "Fewer features working extremely well." Keep it simple. Matchday is the backbone. |

**Not wanted now** (C3, C8, Reset Proposal §8):
- a station tycoon or construction tree;
- many vehicle classes;
- a long police campaign;
- multiplayer;
- a forced corruption tutorial.

## 2. Design: one verb, PROTECT

**One sentence:** run the city's police station, send officers and cars where trouble
starts, keep the firms apart, and arrest the ringleaders. A shift ends graded on how much
violence you prevented.

The Hooligan loop is GROW → DEFEND → ATTACK. Police is **PREPARE → RESPOND → RESTORE ORDER**,
in the same city, and Matchday is its backbone too.

### 2.1 The station (C2: "the police station itself")
Built from the reference layout in our art style, with low poly and shared materials (Blender props):
- a gated entrance with a barrier arm;
- a parking yard with marked bays;
- a garage row;
- a muster point where officers stand in formation;
- a booking door.

Station management is light and has real effects. It is not a tycoon.

| Station item | What it does | Cost |
| --- | --- | --- |
| Officers (start 3 → max 6) | More people to split between duties | Budget per hire |
| Garage bay 2 → second patrol car | Two teams can drive at once (proposal cap: 2 cars) | One-off budget |
| Holding cells (2 → 4) | How many suspects you can book per shift before transfers | One-off budget |
| Recovery truck | Clears crashed or blocked roads | Hire per use |
| Medical room | Heals injured officers between shifts | Free, but takes time |

Budget comes from the shift grant plus the grade bonus. Trust and integrity gate backup.
Bribes stay optional and are never taught as a forced step.

### 2.2 RTS control (C3: same command language)
- Same HUD as M2: tasks top-left, squad bottom-left, commands bottom-centre, minimap
  bottom-right.
- Commands: **MOVE · ARREST · GUARD · PATROL · RETREAT · STOP**. ARREST replaces ATTACK.
  Tapping a marked suspect with officers selected also arrests.
- **Secure an area** = GUARD (tap a post or drag an area). Officers hold it and push
  anyone fighting inside it apart.
- Cars: select the car → BOARD → tap a road to drive → EXIT at the curb.
  Both cars use the "Police Car New" model.

### 2.3 Incidents (C1/C4: patrol, respond, control crowds, prevent violence)
Dispatch receives incidents over the shift. Each one has:
- a place;
- a timer;
- the officers it needs;
- a clear result.

**SEND n** sends the nearest free officers.

| Incident | What the player does | Win | Lose (no game over) |
| --- | --- | --- | --- |
| **Firm ringleader** (fight brewing outside a pub) | Get there, ARREST the marked ringleader, walk or drive them to booking | Booked: trust +, grade + | Late: it becomes a clash |
| **Clash** (two firms fighting) | Send 2+ officers; they separate both sides (`PoliceCrowdOperations`) | Separated: violence prevented | Injuries, trust − |
| **Firm march** (a group heading for the away end or stadium) | GUARD a cordon point on its route before it arrives | Turned back | Reaches the end → clash |
| **Barrier down** (supporters pulled a barrier) | Officer re-sets it (`MatchdayBarrierLife`) | Road closed again | Crowd spills onto the road |
| **Road blocked** (crash) | Officers cover the site plus the recovery truck | Road reopens | Traffic jam keeps growing |
| **Minor call** (shoplifting) | Assess, arrest, book | Small trust + | Small trust − |

Patrols matter: an incident is less likely to spawn, or starts calmer, on a street that
is being patrolled. That turns "nothing static" (C7) into a strategy: where do I keep
officers patrolling, and who stays free for calls?

### 2.4 Shift = one Matchday from the police side (C4)
1. **Preparation**: at the station, choose who patrols, who guards the stadium approach
   and who stays free; place barriers on the marked routes.
2. **Arrival**: supporters and firms come by train and street. Firm marches are
   announced 20 s ahead, like Hooligan raids.
3. **Match**: pub ringleaders, barrier pull-downs, a clash.
4. **Full time**: dispersal; keep the exits flowing and the firms apart.
5. **Aftermath**: the shift report shows the grade A-D, incidents prevented, arrests
   booked, officers hurt, budget and trust.

Normal (non-Matchday) shifts are shorter patrol-and-calls shifts. They teach the loop and
earn budget.

### 2.5 Progression (C3 boundary: light)
- Career: shift number, grade history, trust, integrity, budget, roster and station items.
- Saved separately from the Hooligan firm. A shift is never lost by failure: officers
  recover and the grade drops.

## 3. Delivery order

1. **Core slice (this pass):**
   - police entry in the menu;
   - M2-layout HUD with the command bar and ARREST;
   - timed incidents with SEND n and timers;
   - shift grade;
   - 7-step guide.
   Uses existing calls (shoplifting, route hold) plus the pub ringleader.
2. **Station:**
   - HQ layout props (gate, bays, garages, muster point);
   - station sheet (hire, second car, cells, medical);
   - second patrol car.
3. **Police Matchday:**
   - shift phases;
   - firm marches and cordons;
   - barrier pull-downs;
   - clash incidents;
   - patrol effect on incident spawns.
4. **Balance and QA:** natural play sessions, isolated-save Play-mode suites, then a
   device check on Android.
