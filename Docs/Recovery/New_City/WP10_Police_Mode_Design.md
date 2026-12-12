# WP10: Police Mode design (team-based commander) in Harbourne

Status, 12 Dec 2026: **design for approval. Docs only.** No code, scene or asset was changed for this
document. It replaces nothing yet; build starts after the developer (and, for the open questions in
section 13, the client) agree.

Read with:
- `City_Layout_Design.md` (areas A1-A4, camera, budgets) and `Assets/Scripts/NewCity/CityPointIds.cs` (the
  point ids used below);
- `WP6_Characters.md` (looks, clips, controllers, horse);
- `WP4c_Station_Police.md` (station building, yard, van bays, stables);
- `WP5_Vehicles_Props.md` (vans, car, water cannon, barriers, door pivots).

## 0. What the client asked for, and what this mode is

The client's own words (09 Dec, `Sources/Client_Messages_December_09.md` message 2 and 8), condensed:

| # | Requirement | Where it lands in this design |
| --- | --- | --- |
| R1 | Commander + hybrid: "assigning individual teams to specific tasks" | Teams carry a task label; one tap changes it (sections 2-4) |
| R2 | Teams carry out the task "intelligently and automatically" | A behaviour per task and per unit type (section 3) |
| R3 | Follow the teams live in the 3D world, like Hooligan Mode; not "a simple map where you just tap locations and watch icons move" | Same RTS camera, FOLLOW, every action animated (sections 4, 8) |
| R4 | Change orders at any time during an operation | Any team, any time, one tap; no lock-in (section 4) |
| R5 | Different gameplay for normal shifts and matchdays | City shifts (A1, A3) vs Matchday operations (A3 → A1 → A4 → A2) (sections 6-7) |
| R6 | Arrests, suspect transport, station management | Arrest → van → custody in A3; light station upgrades (sections 5, 9) |
| R7 | Career progression and missions | 8 story missions, endless shifts, ranks (section 9) |
| R8 | Mobile: controls intuitive on a phone; "fewer systems done properly" | One vocabulary of 5 tasks for every unit type, big buttons, tap any person (section 4) |
| R9 | Example teams: Public Safety, Intervention, Crowd Separation | The three starting teams (section 2) |

The owner's 09 Dec rules (memory and `Police_Mode_Handoff.md` section 1) also bind this design:
- **No marker-wait-message tasks.** A task never ends with "stand near the marker N seconds, then a popup".
  Every task ends with something the player watches happen.
- **Every action has its own animation**, however small. Anything an animation implies must be visible:
  a rifle run needs a rifle, a van boarding needs an opening door.
- **One tap.** Tap any person with nothing selected, and the right officers go. One objective arrow with
  words tells the player what matters now.
- **A screenplay**, not code, for every scenario.

**Pitch.** You are the match commander of Harbourne Police (call sign SILVER). You never control one
officer. You give each team a job and watch them do it: the patrol pair calms a shouting lad, the riot
line plants its barriers across Market Street, the horses walk the fan zone apart, the dog stops a runner
at the taxi rank. You decide **who goes where, and when**. A team that is busy escorting a prisoner is not
guarding its street, so every order is a trade.

### Kept out: the old Police mode

The old Police mode is **not ported, extended or referenced**. That covers `PoliceCityMode`,
`PoliceCampaignStore`, `PoliceChapterOne`, `PoliceStreetArrest`, `PoliceStreetGangs`, `PoliceRoles`,
`PoliceOfficerKit`, `PoliceGuideArrow`, `PoliceCarDoors`, `PoliceCrowdOperations`, `PolicePatrolVehicle`,
the old story "HOLD THE LINE" and the old `.police.json` save. It stays in the old Gameplay scene, untouched.

- The NPC police that Hooligan mode uses are Hooligan systems and are not touched either:
  `PoliceIntervention`, `LivePoliceSystem`, `MatchdayPoliceResponse`, `PoliceManager`.
- Lessons from the 09 Dec client pass are kept as **rules**, not as code: tap any person, nearest officers
  sent, a world arrow with words, visible kit, and doors that open.
- The old docs (`Police_Mode_Design.md`, `Police_Mode_Story.md`, `Police_Mode_Animations.md`) are history.

## 1. Design rules (every feature obeys these)

1. **Command teams, never single officers.** The smallest thing the player orders is a team. Individual
   officers choose their own slot, target and clip.
2. **One vocabulary.** Five tasks (PATROL, INTERVENE, SEPARATE, ESCORT, RETREAT) work for every unit type.
   The unit type changes *how* the task is done, not the button. Persons get ARREST / TALK.
3. **One tap starts anything.** No select-then-verb-then-target chains for the common case. The chain
   exists for precise orders, and each step is optional.
4. **The world does not wait.** Firms walk, glasses fly and barriers get pulled down whether a team is
   there or not. From mission 2 on, two problems always overlap, so splitting the force is the strategy.
5. **Every action is animated and visible** (section 8). Doors open, cuffs go on, barriers are carried.
6. **No camera hijack, no mid-action popups** (guardrails 7 and 8). Radio barks are one line, 3 s, never
   block input. FOLLOW and alert jumps happen only when the player taps them.
7. **Orders always answer**: "ALPHA · 4 GOING", or a clear reason: "BRAVO BUSY · ESCORTING",
   "NO PATH", "NEEDS A FOOT TEAM" (guardrail 10).
8. **Consequences carry** from one operation to the next and into the career (section 9).
9. **Mobile budget first**: the live animated cast stays inside the area budget (section 11).

## 2. Units

Four unit types. A **team** is one unit type with a letter (A-E), a call sign and a current task. The task
label is what the player reads first: "A · PUBLIC SAFETY". The unit type shows as an icon: cap, helmet and
shield, horse head, or dog head.

| | Foot | Riot | Mounted | Dogs (K9) |
| --- | --- | --- | --- | --- |
| Team size | 4 officers | 6 officers | 2 riders and horses (a "section") | 2 handlers and 2 dogs |
| Look (WP6) | `Police_Patrol`, `Police_Patrol_F` | `Police_Riot` (visor, pads, shield, baton) | `Police_Horse_Mounted` | `Police_Patrol` handler; **dog model missing** (section 12) |
| Visible kit | cuffs and radio on the vest, baton on the belt | shield on the left arm, baton in the right hand, barriers in their van | hi-vis saddle cloth, riding helmet | dog on a lead, harness with a POLICE patch |
| Speed (walk / run) | 1.4 / 3.5 m/s, sprint 6 | 1.2 / 3.0, no sprint | 1.7 walk, 6 gallop | handler 1.4 / 3.5; dog off the lead 7 |
| Good at | TALK, arrests, patrols, escort | holding a line, protecting barriers, pushing a crowd back | moving and splitting crowds in open space; **spotting** ringleaders from the saddle | stopping runners; a space bubble nobody walks into; holding a narrow gap |
| Weak at | holding a big crowd: the line breaks | chasing; TALK makes things worse (a riot helmet is not calming) | narrow lanes and pub gardens; cannot arrest (calls a foot team) | big crowds; cannot TALK |
| Vehicle | `PoliceVan` (6 seats, prisoner cage for 4) | `PoliceRiotVan` (carries 8 barriers) | ride in from the A3 stables or from `A2.Holding.MountedUnit` | `PoliceVan` (dog cages) |
| Home in A3 | van bays 1-3 | van bays 4-5 | the 4 stalls of the stable block | van bay 6 |

**Starting force:** A Foot (Public Safety), B Foot (Intervention), C Riot (Crowd Separation); these are
the client's three example teams. The career adds:
- the Mounted section (mission 3);
- Team D Foot, Escort/Transport, with the ESCORT task and a second van (mission 4);
- the Dog section, call sign K9 (mission 5);
- Team E Foot in the Rapid Response car (mission 6);
- a second mounted pair (mission 7).

The cap is five lettered teams (A-E), two mounted pairs and one dog section: the M3 plan's "up to 5 teams
plus vehicles".

**Not in WP10:** armed officers and traffic officers from the 09 Dec pass. Armed police do not police
football crowds in the UK, and the traffic role becomes the van drivers. This is open question 6 in
section 13. The water cannon (`PoliceWaterCannon` exists in WP5) is a later unlock; its jet effect and
crowd response are not in this scope.

## 3. Tasks and what each team does on its own

The player gives the task; the team runs the behaviour below by itself until it gets a new task. The
numbers are starting values for tuning.

### PATROL (Public Safety)
Target: tap a street (the team walks it end to end) or two points (a loop).
- Officers walk in pairs (`Walk_Patrol`). At each end and every 20-30 s they stop and look around.
- **Within 18 m of a pair:**
  - an amber (rowdy) person gets a TALK from one officer;
  - a fight of two people is separated, and the red one is arrested;
  - a barrier that is down is put back up;
  - anything bigger is radioed in (trouble marker and feed line). The pair holds 10 m off and waves
    bystanders back until help comes.
- Presence matters: a group within 20 m of a patrol pair gets angry half as fast.

### INTERVENE (Intervention)
Target: tap an incident, a person or a group.
- The team runs in (`Run`), splits two officers per fighting pair, pushes them apart and arrests whoever
  is red.
- Afterwards it takes the next red person within 25 m, then goes back to its last post.
- When outnumbered more than 3 to 1 by violent people, it holds, radios for support and waits. If a Rapid
  Response car is free, it is called automatically.
- **Mounted:** INTERVENE is a **sweep**. The horses walk slowly through the crowd; people step aside
  (3 m around each horse) and the group's anger drops.
- **Dogs:** the dog goes first, the bubble opens the crowd and the handler arrests.

### SEPARATE (Crowd Separation)
Target: tap a street, a barrier line (`A2.Barrier.*`) or a group. Tapping a group puts the line on the
street between that group and the nearest rival group.
- **Riot:** the van drives to the nearest bay if the line is more than 60 m away, and the rear doors open.
  - Officers carry barriers to the line, two per pair, about 6 s each, and plant them across the street.
  - They form a shield line behind the barriers, one slot per 1.2 m, and hold.
  - When the crowd pushes, the line pushes back with shield bashes. It never advances unless the player
    taps SEPARATE again on the same line ("PUSH"); then it steps forward with short shield charges.
  - The line blocks the route: a carved NavMesh obstacle, which is cheap because there are only a few lines.
- **Foot:** the same line without shields: arms out, and it breaks under real pressure.
- **Mounted:** the two horses stand side by side and block an 8 m street.
- **Dogs:** a dog line holds a 10 m gap; crowds stop 5 m short of the dogs.

### ESCORT (Escort/Transport)
Target: tap a group, then tap where it must go (for example the away fans to the East Gate).
- The team takes slots around the column (front, flanks and rear) and the column walks the route.
  Stragglers are waved back.
- If a hostile group comes within 30 m, the escort halts the column, the objective arrow points at the
  threat, and the escort keeps its slots.
- With no group target, ESCORT on a team means "take this team's prisoners to the van", so the arresting
  team stays on duty. That is what makes the Escort/Transport unlock worth having.

### RETREAT
- The team falls back to its van, or to the area exit lane, and regroups.
- Injured officers limp, and are treated at the van.
- Morale (stamina) refills over 30 s.

### Automatic reactions (every task)
- A team hit by a missile or punch defends itself (baton or shield bash) and arrests the attacker if it
  can do so without breaking its task.
- **Mounted (any task):** spots red people and ringleaders within 35 m that are hidden in a crowd. They get
  a red ring, and the nearest free foot or dog team is told ("Mike 1 to Bravo, green jacket, Gate Street").
- **Dogs (any task):** chase a fleeing suspect within 40 m. The dog cuts him off and barks until the handler
  cuffs him. There is **no bite in M3**: hold and bark only.

## 4. One-tap command flow

The main path is **tap what you care about**. The team chain is there for precise orders.

### 4.1 Tap a person (nothing selected)
- A bar opens over the person with **ARREST · TALK · LEAVE** and a one-line read:
  "ROWDY · TALK calms him", "VIOLENT · ARREST (sends 2)", "SUPPORTER · leave him".
- The **nearest free team that can do it** is sent automatically: two officers for an arrest, one for
  TALK. If a team is selected, that team goes.
- A white (calm) supporter cannot be arrested. Bronze (the sergeant) says why in one radio line.
- The tap radius is 5% of screen height around a person; the 09 Dec pass proved this on a phone-sized view.
  A tap near a person never becomes a move order.

### 4.2 Tap a group tag
- Firm and fan groups carry a tag: "RIVERSIDE FIRM 24" in red, "AWAY FANS 58" in blue (ref 6).
- Tapping it opens **SEPARATE · ESCORT · INTERVENE**. The best team for the job pulses and goes on a tap:
  riot for SEPARATE, foot for ESCORT, mounted or riot for INTERVENE.

### 4.3 Tap a team (label, card or any of its officers)
- The team is selected: a ring under it and the task bar at the bottom.
- The task the game suggests **pulses**.
- **Tap a task, then tap the target in the world.** A dashed order line runs from the team to the target
  for 3 s, then shrinks to a thin path ghost (ref 2).
- A second tap on the same task with no target repeats the last target (PATROL again, PUSH the line).

### 4.4 Tap a trouble marker or an alert
- A trouble marker in the world (a pulsing red ring with an icon: fist, flare, barrier, runner) opens
  **SEND** with the suggested team, and one more tap sends it.
- An alert in the event feed moves the camera to the place. The camera only moves because the player
  tapped.

### 4.5 FOLLOW
- Double-tap a team card, or press FOLLOW with a team selected, and the camera follows that team at the
  normal height.
- Any pan ends FOLLOW.

### 4.6 The objective arrow (exactly one)
- One bobbing world arrow with words over **the most urgent thing right now**:
  "FIRM LEAVING · BLOCK MARKET STREET", "AWAY TRAIN · PLATFORM 2", "RUNNER · TAXI RANK".
- It moves on when that thing is handled. Order lines and markers never look like it.

### 4.7 Never
- Drag never selects; drag pans.
- A tap never does something other than what the bar says.
- No order needs the player to multi-select officers.

## 5. Arrest → transport → custody (physical, every step animated)

| Step | What you see | Rules |
| --- | --- | --- |
| 1. Close in | two officers jog in from two sides | the suspect may flee (dogs chase) or push (amber → red) |
| 2. Grab | one takes the arm; the suspect bends forward | paired clip, suspect snapped to 0.55 m |
| 3. Down | guided down to one knee | others in his group may shove (a risk near his firm) |
| 4. Cuff | kneel behind, cuffs on, about 2 s, a progress ring over him | the cuffs mesh stays on his wrists from now on |
| 5. Up | stood up by the arm | |
| 6. Walk | escort walk, his hands behind his back | **one officer leaves the team** for this; the team works one short |
| 7. Van | the van's rear doors open; hand on the head; he steps in; doors shut | cage for 4; the van's custody count shows over it |
| 8. Transport | when full, or on SEND VAN, the van drives out with lights along the area's exit lane | needs a free van in the area; Garage upgrades add vans. With no van, the escort walks out to the lane |
| 9. Book | in A3 (the debrief, or live in a city shift): the van backs into a bay, each prisoner is walked to the custody door and goes in, the custody sergeant writes | booked only if a cell is free; otherwise "released on bail", worth no reward |

The value of an arrest depends on who it is:
- a ringleader calms his whole group and gives **intel** that shows the next firm route early;
- a red fighter removes the threat;
- an amber person who could have been talked down counts as **force** in the grade.

## 6. Operations, shifts and the one-area rule

Only one area is loaded at a time (`City_Layout_Design.md` section 2), so play is built from
**operations**. An operation is one area, 3-6 minutes, with its own objectives and a Public Order meter.

- **City shift** (R5): one operation, 10-15 minutes, with calls coming in on a timer in A1 or A3. Missed
  calls get worse.
- **Matchday:** a chain of operations, all on one match clock, with a checkpoint save between them:

| Op | Area | Clock | Play time | Content |
| --- | --- | --- | --- | --- |
| Muster | A3 Civic Square | 11:00 | about 1 min | deploy teams to sectors, vans and horses leave the yard |
| The Crown | A1 Market Street | 12:30-13:30 | 3-4 min | keep the home firm from leaving for the station |
| Away Train | A4 Station Yard | 13:45-14:30 | 4 min | escort the away fans over the level crossing; stop the ambush |
| Kick-off | A2 Stadium Quarter, Day | 14:30-16:50 | 5 min | gates, barriers, the pub on Gate Street, half-time, the goal surge |
| Final Whistle | A2, Matchday Dusk | 16:50-17:30 | 4 min | hold the away fans back, disperse the home end, stop the ambush, release the escort |
| Custody | A3, dusk | 18:30 | about 1 min | vans return, prisoners booked, grade |

**How the one-area rule shapes play:**
- At Muster the player sends each team to a sector: THE CROWN, STATION, STADIUM or RESERVE.
- A team only appears in the operations of its sector. RESERVE teams arrive as reinforcements by van from
  the area's exit lane when called, after a 20-40 s drive, so being in reserve is a real cost.
- Between operations, teams can be re-sectored on the checkpoint card.
- Nothing is simulated live in an area that is not loaded. What passes between areas is the **carry-over**
  numbers in section 9: firm size, mood, intel, injuries and prisoners.
- Missions can use only part of the chain (section 9).

**Fail:** Public Order reaches 0. The line broke, and the operation is replayed from its checkpoint.
Career progress is never lost. This rule was proposed to the client in the M3 plan and still needs their
confirmation (section 13).

## 7. Scenarios per area (screenplay)

Notation:
- **Slug line** gives the place and time.
- **World** is what the player sees, all animated.
- **Radio** is a one-line bark: Control (dispatch), Bronze (the yard sergeant), or a team call sign.
  Alpha-Echo are teams A-E, Mike is mounted, Dog is the dog section.
- **You** is the player's decision; **Outcome** is what happens if they act, and if they don't.
- Names marked * are placeholders for client sign-off: Big Col* (Riverside firm), Portgate City* (away club).

### 7.1 A3 Civic Square: "Muster" (and "Custody" to close the day)

**EXT. HARBOURNE POLICE STATION, CIVIC SQUARE. 11:00. DAY.**
Opening move, 3 s, skippable: the camera drifts from the two blue lamps over the roof into the yard.

| Clock | World | Radio | You | Outcome |
| --- | --- | --- | --- | --- |
| 11:00 | Teams fall in beside their vans in bays 1-6 (`Walk`, `Idle_FoldArms`). Bronze stands at the briefing-room window, talking and pointing. Two horses stand saddled at the mounting block; the dog van's cages rattle | Control: "Portgate* train due 13:45, three hundred on it, their firm with them. Riverside lads in the Crown since opening." | Tap a team, then a sector: THE CROWN · STATION · STADIUM · RESERVE | the team walks to its van; the side door slides, they climb in, it shuts; the van rolls to the yard gate |
| 11:01 | The yard gate slides open, vans pull out with lights off, the horses walk out after them | Bronze: "Nobody gets to the station who shouldn't. Nobody." | (the clock runs while you deploy) | a sector with no team becomes a **hole**: the firm there leaves early and bigger |
| 11:02 | Yard empty, gate slides shut | | | goes to the first sector |

**EXT. POLICE YARD. 18:30. DUSK.** (Custody, the end of every matchday and city shift)

| World | Outcome |
| --- | --- |
| Vans back in through the gate and into their bays. Each prisoner is walked to the custody door, which opens; he goes in and it shuts. The custody sergeant writes at the desk inside the lit window | the booking count ticks up per prisoner; cells fill up and their windows light |
| Injured officers limp in; the others stretch, take helmets off, salute Bronze | officers who are hurt miss the next operation unless the Medical upgrade is bought |
| Report card over the yard (not a popup over action: the day is over) | Grade A-D, Public Order, arrests booked, force used, injuries, budget, XP |

### 7.2 A1 Market Street: "The Crown" (12:30-13:30)

Cast:
- the Riverside firm: 20 lads in The Crown's beer garden (`A1.Pub.TheCrown`), with Big Col*;
- shoppers on High Street (CityCrowd plus the `A1.Route.HighStreetShoppers` route);
- two North End spotters coming in on `A1.Lane.North`.

Objective: **"Keep the Riverside firm in Market Street."** Every firm member who reaches `A1.Lane.South`
(towards the station) joins the ambush at A4.

| Clock | World | Radio | You | Outcome |
| --- | --- | --- | --- | --- |
| 12:30 | The beer garden is loud: pints, chants, lads leaning on the rail (`Chant`, `Idle_Talk`). Alpha patrols High Street (`Walk_Patrol`, looking around) | Alpha: "Crown's busy, sir. Big Col's holding court." | Put a team on PATROL outside the Crown, or hold it back | a patrol pair close by makes the garden calm down twice as slowly |
| 12:40 | A North End spotter walks past; a glass flies (`Throw`) and smashes at his feet. Trouble marker: glass | Control: "Glass thrown outside the Crown." | Tap the thrower: TALK (he is amber) or ARREST | TALK: palms down, he shrugs and sits; garden calm. ARREST: cuffed in front of his mates, the garden turns amber, +intel. Ignore: next time it is a punch |
| 12:50 | The two spotters at the Church Street corner film the pub on their phones and grin | Bronze: "North End scouts. Move them on before Col sees them." | Tap a spotter: TALK, or send Bravo: INTERVENE | moved on: they leave by Lane North. Left alone: Col sends six lads after them, and a fight starts at Church Street |
| 13:05 | Big Col climbs on a bench (`Cheer`). The firm empties out of the garden down Market Street towards Victoria Street. Objective arrow: **"FIRM LEAVING · BLOCK MARKET STREET"** | Alpha: "They're off. All of them." | SEPARATE with Charlie (riot) across Market Street at Victoria Street, **or** arrest Big Col now (he is marked red) | Line: the riot van stops, barriers come out of the back, the line forms, the firm hits it and pushes, shield bashes, and the firm turns back. Col arrested: the firm loses its leader and half go back inside |
| 13:15 | Small groups try Church Street and Albert Road instead (`Run`) | Control: "Splinter groups, west side." | Dogs (from mission 5) to Church Street; Alpha to Albert Road | the dog bubble turns them back; each one that gets through adds 1 to the A4 ambush |
| 13:30 | Whatever is left of the firm drifts back to the Crown or out of the area | | | carry-over: ambush size, firm mood, Col free or booked |

### 7.3 A4 Railway Station Yard: "Away Train" (13:45-14:30)

Cast:
- away fans: 50-60 in blue, out of `A4.Arrival`, including a core of 12 with their own ringleader;
- the Riverside ambush (size from 7.2) arriving along Station Approach from `A4.Lane.West`;
- in some missions, North End lads at `A4.Corner.CrossingCorner`.

Objective: **"Get the away fans to the stadium: no clash."** The route is `A4.Route.AwayFansToStadium`,
over the level crossing to `A4.Lane.SouthStadium`.

**The unique mechanic is the level crossing.** Every 90 s a train passes. The wig-wags flash, the
barrier arms come down (`Station_CrossingBarrierArm`, pivot at the hinge) and the crossing is shut for
25 s. A timer ring sits on the crossing. A column caught on it is cut in two, and the back half is open
to the ambush.

| Clock | World | Radio | You | Outcome |
| --- | --- | --- | --- | --- |
| 13:45 | The crossing alarm sounds, the arms come down, the train pulls into platform 2. Fans pour out through the station passage onto the forecourt, chanting. Objective arrow: **"AWAY FANS · FORECOURT"** | Control: "Portgate* train in. Big lot." | Tap the "AWAY FANS 58" tag, then ESCORT, then tap the south lane | the escort wraps the column: horses at the front, foot on the flanks, riot at the rear |
| 13:50 | The away core hangs back at the cafe; their leader points towards town | Mike 1: "Their lads aren't moving with the rest." | Leave them, or INTERVENE with a foot team (TALK on the amber leader) | talked: they join the column. Ignored: at 14:05 they break for the taxi rank |
| 13:55 | The Riverside ambush comes round the corner of Station Approach (if the A1 leak was more than 0). Objective arrow: **"RIVERSIDE FIRM · STATION APPROACH"** | Bronze: "Here they come. Keep them apart." | Tap the Riverside tag: SEPARATE (riot line across Station Approach) | the line holds and the firm shouts across the barriers; Public Order holds. No line: the firms meet on the forecourt, a big clash, −25 order |
| 14:02 | The column nears the crossing; the next train is due at 14:05 (ring timer) | Alpha: "Train in three. Hold them or run them?" | HOLD the column (tap ESCORT on it again) **or** push on | hold: the column waits at the barriers and calms down. Push: it crosses faster but angrier; if the arms catch it, it splits |
| 14:05 | The away core runs for the taxi rank to meet the Riverside lads. Marker: runner | Dog 1: "Runner, taxi rank." | The dog section chases on its own (if present); or tap the runner: ARREST | the dog cuts him off and barks, he puts his hands up, cuffed, into the forecourt van (`A4.PoliceBay.Forecourt`) |
| 14:20 | The column leaves by the south lane towards the stadium | | | carry-over: away fans' size and mood, prisoners in the van, injuries |

### 7.4 A2 Stadium Quarter: "Kick-off" (14:30-16:50, Day lighting)

Cast:
- home fans: instanced crowds on `A2.Route.HomeFansMainGate` and `A2.Route.HomeFansNorthGate`, with live
  agents near the gates;
- the Riverside firm at The Firm Pub (`A2.Pub.TheFirmPub`);
- away fans (from 7.3) up Station Road into the pen at the East Gate (`A2.Barrier.AwayPen`);
- stewards (`Steward` look) at turnstiles A and B.

Objectives:
1. "All fans in before kick-off, no gate closed."
2. "Keep the firms apart."
3. "No barrier line breached."

| Clock | World | Radio | You | Outcome |
| --- | --- | --- | --- | --- |
| 14:30 | Fans stream to the gates; turnstile rotors turn; stewards check tickets. The match clock card reads "RIVERSIDE v PORTGATE* · KO 15:00" | Control: "Gates open. Away lot coming up Station Road." | Place the teams: SEPARATE on `A2.Barrier.FanZoneSplit`, Mike on the fan zone | the line between home and away routes is set before the crowds meet |
| 14:40 | The Riverside firm leaves the Firm Pub down Gate Street towards the away pen. Objective arrow: **"FIRM · GATE STREET"** | Mike 1: "Twenty-plus off the pub, heading east." | SEPARATE at `A2.Barrier.StadiumRoad`, or INTERVENE with the horses (sweep) | line: they are held at Stadium Road. Sweep: the horses walk them back up Gate Street |
| 14:48 | A lad drags a barrier off the fan-zone split (two-hand drag); it crashes over. Marker: barrier | Alpha: "Barrier's down, fan zone." | Patrol pairs reset it on their own if close; or tap the marker: SEND | officers lift it, carry it and set it back. Left: home and away routes mix at 14:55 |
| 14:55 | A flare goes up in the away queue (red smoke) | Control: "Pyro, East Gate queue." | Tap the flare holder: ARREST, or leave it (stewards handle it) | arrest: cuffed under the pen fence and into a van at bay 3. Left: −5 order, and the away pen turns amber |
| 15:00 | KICK-OFF: a roar from inside. Outside goes quiet: late fans run to the gates, a ticket tout works the fan zone | | Re-task: send Bravo to PATROL the Matchday Grill, put the rest on RETREAT to the vans to rest | rested teams start the second half fresh |
| 15:20 | A fight at the Matchday Grill: a home fan and a late away fan | | INTERVENE | separated and arrested; the grill crowd claps |
| 15:45 | HALF-TIME (60 s): the Firm Pub spills out, smokers on Gate Street, chanting | Bronze: "Half-time. Watch the pub." | Keep the Stadium Road line; Rapid Response car on standby | |
| 16:20 | GOAL Riverside: the home fans in the fan zone surge and celebrate (`Celebrate`); pressure on the split line rises | Mike 1: "They're on the barriers." | Riot line PUSH, or a horse sweep | line holds: the crowd settles. Breach: −15 and fights on the split |
| 16:50 | FULL TIME. Checkpoint | | | carry-over: away mood, firm size, injuries, prisoners |

### 7.5 A2 Stadium Quarter: "Final Whistle" (16:50-17:30, Matchday Dusk lighting)

Objective: **"Hold the away fans, clear the home end, then walk the away fans back to the station."**

| Clock | World | Radio | You | Outcome |
| --- | --- | --- | --- | --- |
| 16:50 | Floodlights on, blue lights on the vans. Home fans stream out of the Main and North gates. Away fans are held in the pen behind the line (`A2.Barrier.AwayPen`) | Control: "Hold the away end ten minutes." | Hold the pen line (riot); Mike sweeps the fan zone to keep the home crowd moving | the home crowd thins along Riverside Road |
| 16:55 | The held away fans start pushing and throwing bottles over the line (`Push`, `Throw`) | Charlie: "They want out. Now." | Keep holding (the pen's anger rises) or **RELEASE early** (tap ESCORT on the away fans) | hold too long: the pen line is breached and −20. Release too early: they meet the home stragglers |
| 17:00 | The Riverside firm gathers at the Riverside Road / Station Road junction for an ambush (tag appears). Objective arrow: **"AMBUSH · STATION ROAD"** | Mike 1: "Their firm's waiting at the junction." | SEPARATE at the junction, or arrest the leader (he is marked if you have intel from A1/A4) | intel from earlier ops marks him 30 s sooner |
| 17:10 | RELEASE: the escort walks the away fans up Station Road to `A2.Lane.NorthAway` | | Keep the escort tight; the dogs on the flank | they leave the area: the operation is won |
| 17:30 | The vans load the last prisoners and drive out | | | to the Custody debrief (7.1) |

### 7.6 City shifts (no match)

**A1 Market Street, Mission 1 "First Shift" (tutorial).** Calls, each with a timer ring:
- a shoplifter runs from Patel's: a foot chase and arrest;
- an argument outside the Crown: TALK;
- a fight in the chippy queue: INTERVENE;
- a wanted ringleader at the Market Cross corner: ARREST him while his mates watch.

Teaches tap a person, tap a team and task, arrest → van, and FOLLOW.

**A3 Civic Square, Mission 2 "Town Hall Protest".**
- A protest march comes up `A3.Route.ProtestMarch` from the east lane to the square; a counter-group comes
  out of the bus station.
- Charlie (riot) arrives and teaches SEPARATE with barriers on Hall Street. The finale is the booking
  queue, live at the custody door, because this is the station's own square.

**A1 at dusk, Mission 5 "Saturday Night".**
- Pubs close; groups drift, there are runners, the dogs arrive. Teaches the dog chase and splitting the
  force between two pubs.

## 8. Animation needed per action

Every row is a visible action. Columns:
- **Have (WP6)**: a clip already in `HM_Anims.fbx` with an `AC_*` parameter.
- **Mixamo**: the search term to download as a Humanoid clip ("Without Skin, In Place, 30 fps"). Names are
  checked at download time. Unity retargets Mixamo onto our Quaternius rig through the Humanoid avatar.
- **Blender**: authored on the WP6 rig in `Tools/Blender/NewCity/characters/`. **Paired** clips are made in
  one Blender scene with both rigs at a fixed offset, so the contact frames line up.

### 8.1 Officers (foot, riot, handler)

| # | Action | Have (WP6) | Mixamo | Blender | Prop | Used in |
| --- | --- | --- | --- | --- | --- | --- |
| O1 | Stand on duty | Idle, Idle_FoldArms | – | – | – | all |
| O2 | Patrol walk / run / sprint | Walk_Patrol, Run, Sprint | – | – | – | all |
| O3 | Look around at a patrol end | – | "Looking Around" | head/torso turn over Idle (fallback) | – | PATROL |
| O4 | Radio call | Idle_Phone (wrong hand height) | – | edit Idle_Phone: hand to the shoulder radio | radio | every radio bark |
| O5 | TALK: calm palms, then talk | Idle_Talk | "Talking", "Calming" | Calm_Palms pose clip (fallback) | – | TALK |
| O6 | Point / move along | Point | – | – | – | TALK, PATROL |
| O7 | Wave a straggler back | – | "Waving" | – | – | ESCORT |
| O8 | Herd walk (arms out beside a column) | – | – | arms over Walk (layered bake) | – | ESCORT |
| O9 | Separate two fighters | Push (crowd) | "Shoving" | – | – | INTERVENE |
| O10 | Grab arm | – | – | **paired** with S7 | – | arrest |
| O11 | Takedown to a knee | – | – | **paired** with S8 | – | arrest |
| O12 | Cuff | Arrest_Kneel (stand-in) | – | **paired** with S9 | cuffs → suspect wrists | arrest |
| O13 | Stand him up | – | – | **paired** with S10 | – | arrest |
| O14 | Escort walk, holding the arm | – | – | arm over Walk, **paired** with S11 | – | arrest |
| O15 | Hand on head, into the van | – | – | **paired** with S12 | van rear door | transport |
| O16 | Get into / out of a van or car | Sit_Idle (seated) | "Entering Car", "Exiting Car" | step-up variant for the van (fallback) | door (code, WP5 pivots) | Muster, transport |
| O17 | Lift a barrier off the van | Interact | "Picking Up", "Lifting" | – | barrier → both hands | SEPARATE |
| O18 | Carry a barrier (2 officers) | – | "Carrying" (walk) | arms over Walk | barrier | SEPARATE |
| O19 | Set the barrier down | Interact | "Putting Down" | – | barrier → world | SEPARATE, reset |
| O20 | Push a crowd back (no shield) | Push | – | – | – | SEPARATE (foot) |
| O21 | Shield stance | Shield_Idle | – | – | shield | SEPARATE (riot) |
| O22 | Shield walk / step forward | – | "Sword And Shield Walk" | shield arm over Walk (fallback) | shield | riot moves, PUSH |
| O23 | Shield bash / short charge | Shield_Bash, Shield_Charge | – | – | shield | crowd pressure, PUSH |
| O24 | Baton strike (self-defence only) | Baton_Strike, Baton_Swing | – | – | baton | auto reaction |
| O25 | Hit, fall, get up | Hit_Chest, Hit_Head, Hit_Knockback, Fall, GetUp | – | – | – | all |
| O26 | Injured walk / idle | – | "Injured Walk", "Injured Idle" | – | – | RETREAT, debrief |
| O27 | Treat a hurt colleague | Crouch_Idle, Interact | "Kneeling" | – | – | RETREAT |
| O28 | Foot chase to a tackle | Sprint | "Tackle" | tackle (fallback) | – | runners without a dog |
| O29 | Handler walk with the dog on a lead | Walk_Patrol | – | left arm forward over Walk | lead | dogs |
| O30 | Briefing talk at the window | Idle_Talk, Point | – | – | – | Muster |
| O31 | Custody desk writing | Interact | "Writing", "Typing" | – | pen | Custody |
| O32 | Salute / helmet off at the debrief | – | "Salute" | helmet off (fallback) | – | Custody |

### 8.2 Mounted (rider and horse)

| # | Action | Have (WP6) | Mixamo / pack | Blender | Used in |
| --- | --- | --- | --- | --- | --- |
| H1 | Stand / walk slow / walk / gallop | Horse_Idle, Horse_WalkSlow, Horse_Walk, Horse_Gallop | – | – | all |
| H2 | Rider moving with the gait | Ride_Idle (static) | "Horse Riding" (if present) | Ride_Walk / Ride_Gallop bob (or an additive bob in code) | all |
| H3 | Sweep: slow walk into a crowd, head low | Horse_WalkSlow | – | head-low layer (optional) | INTERVENE |
| H4 | Side-step to block a street | – | – | Horse_SideStep | SEPARATE |
| H5 | Rider points out a ringleader | Point (AC_Rider) | – | – | spotting |
| H6 | Rider radio | – | – | O4 on the seated pose | spotting |
| H7 | Leave the stall | Horse_Walk | – | – (the stall doors must open, section 12) | Muster |

### 8.3 Dogs (asset missing: section 12)

| # | Action | Source |
| --- | --- | --- |
| D1 | Idle at heel, sit | animal pack idle; sit from Blender if missing |
| D2 | Walk on the lead, trot, run | pack walk / run / gallop |
| D3 | Hold and bark at a suspect | pack attack (loop the bark part) |
| D4 | Jump into the van cage | pack jump |

### 8.4 Suspects, firms and fans

| # | Action | Have (WP6) | Mixamo | Blender | Prop |
| --- | --- | --- | --- | --- | --- |
| S1 | Drink, talk, lean on the rail | Idle_Talk | "Drinking" | – | pint glass |
| S2 | Chant, cheer, celebrate | Chant, Cheer, Celebrate | – | – | scarf |
| S3 | Throw a glass or bottle | Throw | – | – | glass, bottle |
| S4 | Taunt across a line | Idle_No, Point | "Taunt" | – | – |
| S5 | Push on a barrier or line | Push | – | – | – |
| S6 | Drag a barrier off | – | "Pulling" | two-hand drag | barrier |
| S7-S12 | Seized, down, cuffed kneel, stood up, cuffed walk, into the van | Fall (stand-in) | – | **paired** with O10-O15 | cuffs |
| S13 | Calm down and walk off | Idle_No | "Shrugging", "Dismissing Gesture" | – | – |
| S14 | Run, flee | Run, Sprint | "Running Look Back" | – | – |
| S15 | Hands up to a dog | – | "Surrender" | – | – |
| S16 | Step back from a horse or line | – | "Walking Backwards" | – | – |
| S17 | Fight | Punch_Jab, Punch_Cross, Punch_Hook, the hits, Fall, GetUp | – | – | – |
| S18 | Hold up a flare | Cheer | – | – | flare (VFX) |
| S19 | Sit in a cell | Sit_Idle | – | – | – |

### 8.5 Objects (code-driven, no clip)

| Object | Motion | Pivot / asset |
| --- | --- | --- |
| Van side door, rear barn doors, car doors and tailgate | 0.35 s hinge or slide tween | WP5 `Door_*` children |
| Blue lights and sirens on vans | flash in emissive + positional siren | WP5 light children |
| Level crossing arms and wig-wags | rotate 0-90° about the hinge; red lamps alternate | WP4c `Station_CrossingBarrierArm`, `Station_LevelCrossing` |
| Turnstile rotor | spin per fan | WP5 `Turnstile_Rotor` |
| Police yard gate | slide 6.2 m | **WP4c gate is one mesh: split needed** |
| Stable stall doors | lower leaf swings open | **WP4c stalls are one mesh: split needed** |

**Totals:**
- Officers: 32 actions. 15 are covered by WP6 clips today (some as stand-ins), 11 need a Mixamo clip or a
  Blender edit, and 6 are the paired arrest chain.
- Suspects: 19 actions. 10 are covered today, 3 need Mixamo or Blender, and 6 are the paired chain.
- Paired arrest chain: 6 officer and 6 suspect clips, all Blender. This is the biggest single job.
- Mounted: 2 Blender clips (rider bob, side-step).
- Dogs: a full asset (model and clips).
- Mixamo: about 28 search terms, several of them alternatives for the same action.

Mixamo downloads go through the developer's account. `Production_Plan.md` lists Mixamo as approved, but
`Asset_Sources.md` and WP6 say a download needs the developer's own yes in chat. **Ask before downloading.**

## 9. Win, fail and consequences

### 9.1 Public Order (per operation)
Starts at 100. At 0 the operation fails and is retried from the checkpoint.

| Lowers it | | Raises it | |
| --- | --- | --- | --- |
| a fight starts | −8 | a fight stopped | +5 |
| each second of an open clash between firms | −1 | a ringleader booked | +4 |
| a barrier line breached | −15 | a group calmed or sent home without force | +6 |
| a missile or flare | −3 | an escort delivered with no clash | +10 |
| a bystander hurt | −5 | a barrier reset | +2 |
| force on a calm or amber crowd (riot PUSH or arrest of an amber person) | −4, plus a **force** count | | |

### 9.2 Grade (per operation and per day)
- **A:** Public Order 80 or more, every main objective met, no more than 1 force count.
- **B:** 60 or more, and at most one main objective missed.
- **C:** 40 or more.
- **D:** the operation finished below 40, or with two or more objectives missed.

The day's grade is the average of its operations, shown at the Custody debrief.

### 9.3 Carry-over inside a matchday

| From | To | What carries |
| --- | --- | --- |
| Muster sectors | every op | which teams are on the ground, and holes |
| The Crown (A1) | Away Train (A4) | ambush size = firm members who left; Big Col free or booked |
| Away Train (A4) | Kick-off (A2) | away fans' mood (calm, rowdy, angry) and size; intel on their leader |
| Kick-off (A2) | Final Whistle (A2) | firm size, pen mood, injured officers, vans full or free |
| every op | Custody (A3) | prisoners in vans → bookings, limited by free cells |

### 9.4 Carry-over in the career
- **Firm strength:** each firm (Riverside, the away clubs, North End) has a strength. Every ringleader
  booked lowers its next turnout by 2; every lost operation raises it by 2. The firms remember.
- **Intel:** a booked ringleader reveals the next firm route. In the next operation the objective arrow
  marks the ambush 30 s earlier.
- **Officers:** an injured officer misses the next operation unless the Medical upgrade is bought.
  Fatigue resets each day.
- **Budget:** a grant per shift or matchday, plus a grade bonus (A +50%, D +0), plus £ per booking.
- **XP and rank:** Constable → Sergeant → Inspector → Chief Inspector → Superintendent, as in the M3 plan
  sent to the client. A rank opens the next level of the station upgrades.

### 9.5 Station upgrades (light; visible in A3)

| Track | Level 1 → 2 → 3 | What you see in the yard |
| --- | --- | --- |
| Cells | 4 → 8 → 12 cells; faster booking | more lit cell windows; a second custody officer |
| Garage | 2 → 3 → 4 vans in the field | vans in bays 1-6 |
| Training & Kit | faster arrests → riot kit for a foot team on SEPARATE → +1 officer per team | kit lockers, officers in new kit |
| Stables | 2 → 4 horses | horses in the 4 stalls |
| Medical | injured officers back next op | medic at the van with a kit |

### 9.6 Missions (8 story, then endless)

| # | Mission | Areas | New for the player |
| --- | --- | --- | --- |
| 1 | First Shift | A1 day | tap a person, tasks, arrest → van, FOLLOW (tutorial) |
| 2 | Town Hall Protest | A3 | Team C riot, SEPARATE, barriers, live booking |
| 3 | Friendly at Riverside | A2 Kick-off | Mounted section, sweeps, spotting, gates |
| 4 | The Away Train | A4 → A2 Kick-off | Team D (Escort/Transport), ESCORT, the level crossing, a second van |
| 5 | Saturday Night | A1 dusk | Dog section, runners, two pubs at once |
| 6 | The Crown Watch | A1 → A4 | Rapid Response car (Team E), the A1 → A4 carry-over |
| 7 | Night Match | A2 Kick-off → Final Whistle | hold-back and release, second mounted pair |
| 8 | Derby Day | the full chain, 7.1-7.5 | everything; Big Col's arrest only possible with intel from 4 and 6 |

After mission 8 come **endless** City Shifts (A1 or A3, random calls) and Matchdays (A4 → A2 → A2) with
firm strength from the career.

## 10. HUD needs

The layout follows the references (`police_ref_1-4, 6`) and the Hooligan HUD.

| Place | Element | Content | Taps |
| --- | --- | --- | --- |
| Top centre | Operation card | operation name, match clock / score card ("RIVERSIDE 1-0 PORTGATE* 67'") or shift clock | – |
| Top centre | Public Order meter | 0-100 bar, colour bands; flashes when it drops | – |
| Top right | Resources | budget £, cells used/free, vans free | – |
| Top left | Objectives | at most 3 lines, ticked when met | tap: camera to the objective |
| Top left, under | Event feed | the last 3 lines with icons (glass, fight, barrier, runner, booked) | tap: camera to the place |
| Top, under centre | Radio bark | portrait, call sign, one line, 3 s; never blocks | – |
| Left | Team cards A-E (+ M, K9) | letter, unit icon, task label, officers n/max, condition bar, busy note ("ESCORTING 1", "IN VAN") | tap: select; double tap: FOLLOW |
| Bottom centre | Task bar (team selected) | PATROL · INTERVENE · SEPARATE · ESCORT · RETREAT; the suggestion pulses; disabled tasks show why on tap | tap a task, then the world |
| Bottom centre | Context bar (person / group / marker) | ARREST · TALK · LEAVE, or SEPARATE · ESCORT · INTERVENE, or SEND | one tap acts |
| Bottom right | Tactical map | area outline, team icons, firm blobs with counts (red/blue), barrier lines, markers, exit lanes; never expands over the action | tap: camera there |
| Right edge | FOLLOW, pause | FOLLOW on/off; the pause menu (settings, retry, quit) | – |
| Order answer | Toast over the team | "ALPHA · 4 GOING", "BRAVO BUSY", "NO PATH" | – |

**World UI** (built with WP11):
- team label over each team ("A · PUBLIC SAFETY" with the unit icon) and a selection ring;
- the dashed order line and the one objective arrow with words;
- trouble markers: a pulsing red ring with an icon and a timer ring for calls;
- group tags ("RIVERSIDE FIRM 24");
- the suspect ring colour: white, amber or red, with a star for a ringleader;
- the cuffing progress ring; prisoners shown over the van; the level-crossing timer ring.

**Touch rules:**
- buttons at least 48 dp and spaced so a thumb hits one;
- safe areas for notches; phone and tablet layouts;
- no text under 14 sp at 1080p.

**Tutorial** (mission 1): the owner's 05 Nov rule applies. A first-time-only spotlight with a hand on the
one valid target, using the real buttons and the real camera. It resumes when the real action happens,
can be skipped per part, and can be replayed.

## 11. Technical frame (for the build steps)

- **Code:** new folder `Assets/Scripts/NewCity/Police/`, namespace `HooliganManager.NewCity.Police`. No
  reference to any old police class (section 0).
- **Reused:** `CityPointRegistry`, `AreaLoader`, `CityCameraRig`, `CityQualityTiers`, `CityLightingManager`
  and `CityCrowd` (ambient crowds); the WP6 prefabs and controllers; the WP5 vehicles and props; the WP4c
  station and stables.
- **Entry:** a dev-build mode option "Police (new city)" starts `NewCity_Persistent` with A3, the same way
  WP9 adds its Hooligan entry. The old Police card keeps its old path until the client accepts the new mode.
- **Save:** a separate file `<save>.police-nc.json` (career, station, firms, injuries, mission
  checkpoint). The Hooligan save and the old police save are never written. Automated checks use isolated
  save overrides.
- **Simulation:**
  - a `PoliceTeam` holds a task and a behaviour state machine. Officers are NavMeshAgents with slot
    offsets; they do not each think about the whole scene.
  - a `CrowdGroup` has a leader, live members, mood, a target route and pressure. Members follow formation
    offsets around the leader. A crowd beyond 50 m or larger than the live cap is drawn by `CityCrowd`
    instances.
  - lines are `NavMeshObstacle`s with carving, a few at a time.
  - every action is a clip plus a timer in code, so an action off screen still completes (Animators use
    `Cull Completely`).
- **Live cast budget per operation:**

  | Tier | Police | Firm and fan agents | Horses | Dogs | Total | Area budget |
  | --- | --- | --- | --- | --- | --- | --- |
  | High | up to 28 | 48 | 4 | 2 | about 82 | 120 |
  | Medium | up to 28 | 24, the rest instanced | 4 | 2 | about 58 | 60 |

  "Police" counts riders and handlers. All five teams are rarely in one operation, because Muster splits
  them across sectors.

- **Avoid:** no `FindObjectsByType` at runtime (points come from the registry); pooled labels and markers;
  one HUD canvas, with no layout rebuild per frame.

## 12. Asset needs found by this design

| Need | Status | Proposal |
| --- | --- | --- |
| Police dog (shepherd) + 4 clips | **missing** | Quaternius "Ultimate Animated Animals" (CC0, the approved source; its folder `D:/HooliganAssets/raw/quaternius/ultimate-animated-animals` is empty): use the wolf or husky mesh, repainted black and tan, with a harness. A WP6b side task |
| Paired arrest chain (12 clips) and cuffs prop | **missing** (stand-in: Arrest_Kneel + Fall) | Blender, paired scene, on the WP6 rig |
| Mixamo clips (about 28 search terms in section 8) | not downloaded | the developer approves and downloads (their Adobe sign-in) |
| Rider bob, horse side-step | missing | Blender, WP6 scripts |
| Train (2-car unit) for A4 | **missing** | Blender (WP4d): a 2-car diesel unit with sliding doors and LODs. Without it the arrival is staged off-platform, which is weak for the client |
| Yard gate leaf, stall lower doors | one mesh today | split into hinged/sliding children in a WP4c rebuild (small job) |
| Cell windows lit at night | already a material on the station | none |
| Flare VFX and smoke | missing | Unity particle prefab, mobile-cheap (WP11 or the effects pass) |

## 13. Open questions

1. **Lose rule** (client): Public Order at 0 fails the operation and it is retried; is that agreed? It was
   proposed in the M3 plan and is not yet confirmed.
2. **Bribes** (client): the 09 Dec question 9 has no answer. This design is a clean mode; bribes stay out
   unless the client asks.
3. **Names** (client): Big Col*, Portgate City*, and whether the derby rival is an away club or North End.
4. **Mixamo** (developer): approve the downloads in section 8 through your account.
5. **Dog asset** (developer): approve the Quaternius animal pack download, or point to another source.
6. **Armed and traffic officers** (client): dropped for football policing here; confirm.
7. **Character display scale** (manager, already open in `Camera_Match.md`): police lines must read at
   60 m. This needs the zoom-scaled character option or a closer default for Police mode.

## 14. Implementation breakdown (testable steps)

Every step ends with an editor bridge check: a command in `.utmp/wp10-command.txt`, a report in
`Artifacts/NewCity/Police/`, isolated saves, and an entry in `Implementation_Status.md`. All of these are
editor evidence only; a phone is checked only where it says device.

| Step | Build | Test (pass means) | Needs |
| --- | --- | --- | --- |
| P1 | Data and save: `PoliceCareer`, `PoliceTeam`, unit types, station levels, firm strengths; `.police-nc.json` | `wp10-save`: a round trip equals the input; the Hooligan save and old `.police.json` are byte-identical before and after | – |
| P2 | Entry and the A3 yard: dev mode option, teams spawn at their bays with WP6 looks, vans and horses in place | `wp10-yard`: 3 teams with the right counts and looks on the NavMesh; vans in bays 1-6; capture from the game camera | P1; WP8 A3 dressing |
| P3 | Selection, task bar, order line, answers | `wp10-input`: simulated taps with nothing selected and with a team selected; each order gives "n GOING" or a reason; a drag never selects | P2 |
| P4 | Crowd groups: leader, members, mood, routes, tags | `wp10-groups`: a group follows its route; mood rises near a rival and falls near a patrol, as in the tables | P2 |
| P5 | PATROL and TALK behaviour | `wp10-patrol`: an amber person within 18 m gets TALK within 10 s; the clip states pass through Idle_Talk and Point; he calms | P3, P4 |
| P6 | **Arrest chain** with the Blender paired clips and cuffs | `wp10-arrest`: every state O10-O15 / S7-S12 is reached in order; the cuffs are visible on the wrists; one officer leaves the team and returns | P5; paired clips |
| P7 | Transport and custody: van doors, cage count, drive-out, booking in A3, cells | `wp10-custody`: 4 prisoners fill a van, it leaves by the lane, Custody books 4 (bail when the cells are full) | P6 |
| P8 | INTERVENE and SEPARATE (riot): barrier carry, line, push-back, NavMesh block | `wp10-line`: a group cannot path through a held line; pressure triggers Shield_Bash; barriers are carried and planted, not spawned | P4 |
| P9 | ESCORT: column slots, stragglers, halts on a threat | `wp10-escort`: a 50-person column reaches its lane in formation; a threat within 30 m halts it | P8 |
| P10 | Mounted (sweep, block, spotting) and Dogs (chase, bubble) | `wp10-units`: spotting marks a hidden ringleader within 35 m; a runner is stopped by a dog within 40 m | P8; dog asset |
| P11 | Operations: chain, checkpoints, Public Order, grades, carry-over, sectors | `wp10-ops`: scripted runs with a "good" policy reach grade A and with a "neglect" policy fail at 0; carry-over numbers move between ops | P5-P10 |
| P12 | Scenarios 7.1-7.5 and the city shifts in 7.6, with radio barks | one playtest per scenario (`wp10-a3`, `wp10-a1`, `wp10-a4`, `wp10-a2ko`, `wp10-a2ft`): every beat fires; captures of each beat | P11; WP8 dressing; train asset |
| P13 | HUD and world UI (with WP11), FOLLOW, alerts | `wp10-hud`: every element present at 1672x941 and 2400x1080; touch targets of at least 48 dp; captures against the references | P3 |
| P14 | Tutorial (mission 1) | `wp10-tutorial`: only the valid target accepts a tap; it completes with real actions; skip and replay work | P12, P13 |
| P15 | Career, station upgrades, missions 1-8, endless | `wp10-career`: unlocks appear at the right mission/rank; upgrades show in the A3 yard | P11 |
| P16 | Performance | editor: the live cast within the section 11 budget, draw calls and triangles within the area budget on High and Medium. **Device:** a 2022+ Android phone run, reported only when done on the phone | all |

**Build delivery** (M3 plan):
- **M3-A:** P1-P7 plus mission 1. That is 3 teams, tasks, follow, arrest → transport → booking and one
  city shift.
- **M3-B:** P8-P15. Matchdays, mounted and dogs, career and missions.
- **P16** runs for each build.
