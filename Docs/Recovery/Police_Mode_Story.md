# Police Mode: story plan and screenplay ("HOLD THE LINE")

Written 09 December 2026, after the owner rejected the 08 Dec police core
("walk to a marker, stand, get a message"). Status: **draft for owner approval**.
Animation list: `Docs/Recovery/Police_Mode_Animations.md`.

Sources combined here:
- the owner's 09 Dec direction (`Police_Mode_Handoff.md` §1);
- client requirements C1-C8 (`Police_Mode_Design.md` §1);
- the client chats (Nov-Dec);
- the Phase 2 proposal p3;
- the M3 checklist §2.

Client lines this design answers:
- "maintain law and order";
- "manage officers, vehicles and resources";
- "patrol, respond to incidents, control crowds, prevent violence";
- "not simply a menu with police missions";
- "same RTS command language … secure an area and arrest targeted firm members";
- "police adding barriers in streets while other supporters come and remove them";
- "fewer features working extremely well".

---

## 0. The five rules every task in this mode obeys

1. **No marker waits.** A task is never "stand near a marker for N seconds, then a message".
   Every task ends with an action the player watches. Examples: two officers lift a barrier
   and drop it across the road, the cuffs go on, the van door shuts, the crowd turns round.
2. **One tap to start, one decision to own.** The player chooses *where*, *how many*, *when* and
   *which verb*. The officers then perform the action, fully animated. The next useful button
   always pulses, so the player always knows what to do and how.
3. **The world does not wait.** Marches walk, pints get thrown and barriers get pulled down
   whether you are there or not. Two things always overlap from chapter 2 on, so splitting the
   force is the core strategy.
4. **Story lives in the world and on the radio.** There are no popups mid-action. Dialogue is a
   one-line radio bark (portrait + line, 3 s, never blocks input) and a feed entry. A short
   in-engine camera move (2-4 s, skippable) opens each chapter. It is not a video.
5. **Consequences carry.** A booked suspect gives up a tip that changes the next chapter, and a
   lost cordon makes the next march bigger. Injured officers miss the next shift unless the
   medical room is bought. The grade A-D sets the budget.

---

## 1. Premise

The borough has one stadium, two firms and one police station that nobody wants to run.
The last Inspector was moved out after the Ferry Road riot. That riot left a burnt-out car,
a closed pub and a firm leader who walked free.

**You are the new Inspector, call sign SILVER**, the officer who commands the ground on match
days. You have 3 officers, 1 marked car ("Police Car New") and a station with an empty second
garage. The season builds to the **Cup Derby** between the DOCKERS (Big Tel) and the CHURCH
STREET firm (Mad Dog Riley). Everyone at the station knows something will happen that day.
Nobody knows where.

Every shift, you keep the two firms apart, take the ringleaders off the street and learn a
little more about the Derby plan. If you keep the peace well enough, Derby Day becomes
something you are ready for. If you don't, it becomes the next Ferry Road.

**The player's verb is PROTECT:** PREPARE (place people and kit) → RESPOND (choose talk or
arrest) → RESTORE ORDER (escort, book, reopen the street).

---

## 2. Characters

| Character | Role in play | Voice / arc |
| --- | --- | --- |
| **SILVER** (the player) | Commands every unit; never on screen as a body | Silent. The radio talks *to* you. Your choices are the character. |
| **Sgt. Maggie Doyle** | The coach. Her radio barks explain the next task in one line. On the map she is a strong officer (arrests alone, calms crowds faster). | 24 years on the beat, dry, never panics. "Two of ours on a door, then we go in. Not before." She is the one who tells you what Ferry Road cost. |
| **PC Jamie Rowe** | The rookie, a normal officer with a name tag. | Eager and brave too early. In Ch1 he runs at the pub alone and gets shoved over. That is the lesson in *why you send two*. In Ch3 he is hurt if you leave him exposed. In Ch4 he leads the second car's team. The player should *care* whether Jamie is OK. |
| **Big Tel** (DOCKERS) | Rival firm leader (`RivalVoice` name, same as Hooligan mode) | Calm, organised, uses lieutenants and never throws the first punch. He is the Derby mastermind. You only get a clean arrest on him in Ch4 if you built the case. |
| **Mad Dog Riley** (CHURCH STREET) | Second firm leader | Loud and reckless. His lads pull barriers down and start fights at pubs. He is the hot head who sparks Big Tel's plan. |
| **"Specs" Kowalski** | Big Tel's lieutenant | The Ch1 target. Once booked, he gives the first tip ("Ask about the ferry."). |
| **The city** | Church Street, Ferry Road, High Street, Cathedral Lane, the stadium, the train station, the Anchor pub | Shopkeepers wave or shout. Supporters cheer when a march is turned. Traffic queues behind a closed road. The minimap shows every police unit, barrier and firm group. |

---

## 3. The verbs (same RTS language as M2, plus one contextual button)

Command bar: **MOVE · ARREST · GUARD · PATROL · RETREAT · STOP**.
When one suspect is selected, **TALK** replaces STOP.

| Verb | One tap / gesture | What the officers physically do (animated) |
| --- | --- | --- |
| MOVE | tap street | walk/jog there (stride-matched); a car pulls away with siren |
| **GUARD → CORDON** | GUARD, then **drag a line across a street** (tap = single post) | each officer jogs to a slot on the line, **takes a barrier off the stack or the car boot, carries it, sets it down**, then stands in a line stance. When a crowd presses: **push-back** shove |
| **ARREST** | ARREST, then tap a marked suspect (or just tap the suspect with officers selected) | **run in → grab arm → takedown/kneel → handcuff (2 s, visible cuffs) → stand him up → escort walk (suspect hands behind back)** |
| **TALK** (de-escalate) | select one amber suspect → TALK | officer walks up, **palms-down calming gesture → talks**, suspect **lowers hands → shrugs → walks home**. Works on amber (angry) suspects only; a red (fighting) suspect shoves the officer |
| PATROL | tap A, tap B | loop A↔B forever; **look-around** and **radio** at the ends; a patrolled street spawns calmer incidents |
| Car: BOARD / DRIVE / EXIT | select car → BOARD → tap road → EXIT | officers **open the door, get in**, the car drives with lights, officers **get out**; detainees are **put in the back seat** (hand on head) |
| RETREAT | tap | officers jog back to the station; hurt officers **limp** |
| BOOK | escorted suspect reaches the station door | **custody desk**: the officer walks him in, the door shuts, a "BOOKED" stamp in the feed |

The suspect colour ring tells the player which verb fits at a glance:
- **amber** = angry → TALK can work;
- **red** = fighting or a ringleader → ARREST (send 2);
- **white** = a normal supporter: leave him alone. An ARREST on a white supporter is refused,
  with one line from Doyle.

---

## 4. Campaign arc (light: four shifts, one per Matchday stage)

Proposal boundary: "advanced police campaign progression … future expansion". So this is
*not* a long campaign. It is the shift loop with an authored story layer: 4 chapters, about
6-10 minutes each, all in the existing city. After Ch4, free shifts repeat with random calls
(the existing `PoliceCampaignStore` loop).

| Ch | Title | Match context | New strategic idea | Story beat |
| --- | --- | --- | --- | --- |
| **1** | **First Shift** | Midweek friendly, low risk | Talk vs arrest · send two · cordon with barriers · escort and book | Big Tel tests the new Inspector at the Anchor. Specs is booked: "Ask about the ferry." |
| 2 | Arrival | League Matchday, arrival phase | **Split the force** (train station and Church Street at once) · the car as a roadblock (cones) | Riley's lads pull barriers down; DOCKERS escorted from the train. A tip from a booked suspect names a meeting at Ferry Road. |
| 3 | Final Whistle | Night match, full-time and dispersal | **Kettle** (surround and contain a group) · shield line · timed release · medical | A Riley ambush at full time. Jamie is hurt if he is left exposed. Doyle tells the Ferry Road story. |
| 4 | Derby Day | Cup Derby, all phases | Everything at once: two cars, cordons, kettle, the Big Tel arrest | The plan is a two-street pincer on the away end. Your earlier tips decide how early you see it. Arrest Big Tel in front of his firm. |

**Carry-over between chapters (saved in `PoliceCampaignStore`):**
- Tips from booked ringleaders (Ch1 → Ch2 → Ch4) reveal routes earlier.
- Cordons held vs lost change the march size in the next chapter (±2 marchers).
- Officer injuries carry over unless the MEDICAL room is bought.
- Budget comes from the grade and buys GARAGE 2 (the second car; needed comfortably by Ch4),
  MEDICAL and HIRE OFFICER.

---

## 5. Screenplay

Format: scene heading, action (what the player sees), RADIO lines (one-line barks), then the
**TASK box**. Each TASK box gives the player verb, the animated outcome, the decision the player
owns and the soft fail. Nothing fails the whole shift: a missed task costs grade, trust or the
next chapter's difficulty.

---

### CHAPTER 1: FIRST SHIFT (implement first)

**Goal for the player:** learn the three things that make police different from the firm. You
**talk or arrest** (pick the right one), **send two, never one**, and **build a cordon with
your hands**, not with a button. Length about 7 minutes. Officers: Doyle, Rowe and Okoro (3).
Car: 1.

---

**SCENE 1.1 – EXT. BOROUGH POLICE STATION – YARD – DUSK**

*Opening camera (3 s, skippable).* High over the station. The gate arm lifts. The marked car is
parked in bay 1 and bay 2 is empty, with dust sheets over a garage door. Three officers stand at
the muster point. DOYLE **checks her radio**. ROWE **bounces on his heels**. OKORO **stretches his
neck**.

> RADIO – DOYLE: "Evening, Silver. Three of us, one car, one friendly. Should be quiet."
>
> RADIO – ROWE: "Should be, Sarge."
>
> RADIO – DOYLE: "That's what they said before Ferry Road."

> **TASK 1 – ROLL OUT**
> - **Verb:** SELECT ALL → MOVE (tap Church Street). The SELECT ALL button pulses.
> - **Animated outcome:** the three officers **put their caps on**, break formation and jog out
>   through the gate. The gate arm drops behind them.
> - **Decision:** none yet. This step teaches selection and movement only (tutorial steps 1-2).
> - **Fail:** none.

---

**SCENE 1.2 – EXT. CHURCH STREET – OUTSIDE THE ANCHOR PUB – CONTINUOUS**

Five DOCKERS spill out of the Anchor, pints in hand, singing. One lad, SPECS KOWALSKI (glasses,
red ring), stands on a bench pointing down the street. Two lads around him have **amber** rings
and are shouting. Two **white**-ring lads just drink.

> RADIO – DOYLE: "Big Tel's lot. That's Specs on the bench, he's Tel's mouthpiece. The two
> shouting are just loud. Calm the loud ones first, Silver. An arrest in front of his mates
> lights the fuse."

The pulsing hint moves to an amber suspect, and **TALK** appears on the command bar.

> **TASK 2 – CALM THE LOUD ONES (de-escalate)**
> - **Verb:** tap an amber lad → **TALK**. Repeat for the second one, or select two officers
>   and send them to both at once.
> - **Animated outcome:** the officer walks up and **raises both palms, then talks with hand
>   gestures** (3 s). The lad **lowers his arms, shrugs, finishes his pint and walks off down
>   Cathedral Lane**. He leaves the scene for real, and his ring turns white and fades.
> - **Decision:** TALK or ARREST. If the player ARRESTs an amber lad, Specs **pumps his fist**
>   and the remaining lads turn **red**. Task 3 then needs all 3 officers instead of 2.
> - **Fail:** ignoring them for 40 s turns one amber lad red ("He's thrown a glass!").

---

**SCENE 1.3 – SAME – MOMENTS LATER**

With the crowd thinned, Specs is alone on the bench with his two white-ring drinkers. He
**taunts** the officers.

ROWE breaks from the group on his own: the game makes him run in, unordered, if he is idle
near Specs. This is scripted once per career.

> RADIO – ROWE: "I've got him, Sarge!"

Specs **shoves** Rowe. Rowe **stumbles back and falls on his backside** (a comic fall, not an
injury). The drinkers **laugh and clap**.

> RADIO – DOYLE: "And that's why we go in pairs. Silver, give me two on him."

> **TASK 3 – ARREST SPECS (send two)**
> - **Verb:** select 2 officers → ARREST → tap Specs. The ARREST button pulses once 2 officers
>   are selected; with only 1 selected it shows "NEED 2".
> - **Animated outcome:**
>   1. Officer A **grabs his arm** and officer B takes the other side.
>   2. Specs is **turned and taken down to one knee**.
>   3. Officer A **kneels and handcuffs** him: the cuff prop appears on the wrists, with a
>      click sound.
>   4. Both officers **stand him up**.
>   5. Specs walks between them **with his hands behind his back**.
>
>   The drinkers **boo** (a jeer gesture) but stay white.
> - **Decision:** who to send. Doyle and Okoro is the safe pair. Rowe can be one of the two:
>   he redeems himself, and a feed line from Doyle says "Better."
> - **Fail:** one officer only gets the shove again, and Specs runs. Then CHASE: he flees down
>   Cathedral Lane, and any 2 officers who catch him finish the arrest with a **tackle**
>   variant.

---

**SCENE 1.4 – EXT. CHURCH STREET → STATION – CONTINUOUS**

> RADIO – DOYLE: "He walks or he rides. Walking takes two of us off the street for a while.
> The car's quicker."

> **TASK 4 – GET HIM TO THE CUSTODY DESK**
> - **Verb (choice):**
>   - **(a) Walk:** the escort is already in progress; tap the station or tap ESCORT.
>   - **(b) Ride:** select the car → DRIVE (tap Church Street) → the escort officers **open the
>     rear door, put a hand on Specs's head and seat him**, the door **shuts**, and they drive
>     back.
> - **Animated outcome at the station:**
>   1. Specs is **walked through the custody door**.
>   2. The desk officer (an idle station extra) **writes in the ledger**.
>   3. The door **closes**.
>
>   Feed: "BOOKED · Specs Kowalski."
> - **Decision:** this is a real trade-off. Walking keeps the car free for the next scene, but
>   2 officers are off the street for about 45 s. Riding is 15 s, but the car is at the
>   station when Scene 1.5 starts.
> - **Fail:** none. A slow escort only shortens the time you have to prepare in Scene 1.5.

Scene 1.5 starts the moment Specs is booked or 60 s after the arrest, whichever comes first.
Its march timer starts then, so the escort choice above matters.

---

**SCENE 1.5 – EXT. HIGH STREET / CHURCH STREET JUNCTION – NIGHT**

A chant rises off-screen. The minimap shows a group of 6 **DOCKERS marching** from the train
station along High Street toward Church Street, where the CHURCH STREET lads drink at the
Crown. A countdown sits on the coach strip: **"MARCH REACHES CHURCH ST · 0:50"**. A **barrier
stack** waits on the corner (the existing `PoliceBarrierStack` prop), and the car boot holds
cones.

> RADIO – DOYLE: "Tel's answer to us lifting Specs. Six of them, heading for the Crown. Put a
> line across High Street before they get there. Barriers are on the corner."

> **TASK 5 – BUILD THE CORDON**
> - **Verb:** select officers → GUARD → **drag a line across High Street** (a ghost line with
>   one slot per selected officer). The drag-hint arrow pulses over the street.
> - **Animated outcome, per officer:**
>   1. Jog to the stack.
>   2. **Bend and lift a barrier** (the barrier prop attaches to both hands).
>   3. **Carry it** with a heavier walk.
>   4. **Set it down** on the slot: the barrier snaps upright.
>   5. **Step behind it in a line stance** (feet wide, arms ready).
>
>   One barrier takes about 6 s. The car can also be **parked across the gap** (DRIVE to the
>   line). Then the officer **gets out, opens the boot and sets 2 cones**: the car becomes part
>   of the wall.
> - **Decision (the real strategy):**
>   - **How many?** The street is 3 slots wide. 3 officers or 2 officers + car seal it; fewer
>     leaves a gap the march walks through.
>   - **Where?** The closer to the Crown, the less time it takes to walk there, but you need it
>     sealed *before* contact.
>   - **Timing:** if you walked Specs in Task 4, only 1 officer may be free. Then you must use
>     the car, or pull an escort officer back once Specs is booked.
> - **Fail:** an unsealed gap. The march pours through to the Crown, and a clash starts
>   (existing `PoliceCrowdOperations`: send 2 to separate, grade −). Next chapter: march +2.

---

**SCENE 1.6 – SAME – THE MARCH ARRIVES**

The DOCKERS reach the line, chanting. The front three **push on the barriers**. A lad **tries to
lift a barrier off** (supporter "pull barrier" animation). This is the client's own example:
"police adding barriers in streets while supporters come and remove them".

> RADIO – DOYLE: "Hold. Hold. Push them back if they lean on it."

> **TASK 6 – HOLD THE LINE**
> - **Verb:** tap the **lad pulling the barrier** (red ring) → TALK or ARREST, *or* do nothing:
>   an officer at full line stance automatically **shoves him back** (push-back animation) if
>   the slot is manned.
> - **Animated outcome:**
>   - **Held:** after about 12 s of pushing, the march leader **waves an arm ("come on, leave
>     it")**, the group **turns and walks back** toward the train station, and the street-side
>     supporters **clap**. Feed: "MARCH TURNED · High Street."
>   - **Barrier pulled:** if a slot is unmanned, the lad **drags the barrier aside** (it tips
>     over) and the gap reopens. The player re-sends an officer to **lift it back up** (lift
>     plus set-down again).
> - **Decision:** whether to arrest the puller. An arrest takes 2 officers off the line while
>   they cuff him, which leaves a gap. Talking him down takes one officer for 3 s. Arresting
>   gives a bonus booking and a second tip in Ch2.
> - **Fail:** the line breaks (see Task 5 fail).

---

**SCENE 1.7 – EXT. HIGH STREET → STATION – LATER**

The street empties. Shopkeepers **wave**. Doyle **removes her cap and wipes her brow**.

> RADIO – DOYLE: "Clear the street, Silver. Barriers back on the stack, everyone home."

> **TASK 7 – REOPEN AND RETURN**
> - **Verb:** select all → RETREAT (to the station). Officers on the line auto-run "lift
>   barrier, carry, stack it" on their way.
> - **Animated outcome:**
>   - The barriers are **carried back and stacked**, and the cones go **back in the boot**.
>   - The car **reverses into bay 1**.
>   - The officers **walk in through the gate**. The gate arm drops.
> - **Shift report** (feed and the existing shift sheet, a chapter end so a sheet is allowed):
>   grade A-D, people calmed, arrests booked, march turned, officers hurt, budget earned.

**END OF CHAPTER 1 – TAG**

INT. CUSTODY DESK. Specs, cuffed, leans back on the bench.

> FEED – SPECS (booked): "You think that was Tel? Tel wasn't even trying. Ask about the ferry."

The first **TIP** is saved: "FERRY ROAD" (it reveals the Ch2 meeting point 30 s early). The
station sheet unlocks **GARAGE 2** for purchase.

---

### CHAPTER 2: ARRIVAL (outline + key scenes)

**New idea: split the force.** Two incidents run at once, on opposite sides of the map, from
minute one.

- **2.1 EXT. TRAIN STATION – DAY.** The DOCKERS arrive by train (40 travellers). **TASK – ESCORT
  THE COLUMN:**
  - **Verb:** select 2 officers → GUARD the column (tap it).
  - **Outcome:** the officers **walk alongside it, arms out to herd** it, at the column's
    speed. Stragglers who wander get a **point-and-wave back** gesture.
  - **Decision:** 2 officers here means only 1 is left elsewhere.
- **2.2 EXT. CHURCH STREET – SAME TIME.** Riley's lads **pull down the barriers** that were set up
  before the match. **TASK – RESET AND DETER:**
  - **Verb:** PATROL Church Street.
  - **Outcome:** a patrolling officer **lifts fallen barriers back up** each pass. Pullers see
    the patrol and back off (a deterrence radius, already in `MatchdayBarrierLife`).
  - **Decision:** patrol here, or arrest the puller (2 officers, a tip, but the escort weakens).
- **2.3 EXT. FERRY ROAD.** The Ch1 tip shows this marker 30 s early. **TASK – ROADBLOCK:**
  - **Verb:** car → DRIVE → park across Ferry Road.
  - **Outcome:** officers **get out, take cones from the boot and place 3 cones**. Traffic
    queues, and the DOCKERS meeting car **turns round** (a vehicle U-turn).
  - **Decision:** using the car here means no car for a fast escort.
- **RADIO beat** (Rowe): "Sarge, the column's splitting!". Doyle: "Then so do we." The player must
  re-assign.
- **Tag:** a booked puller says "Riley wants the full-time crowd. Tel wants Riley." The
  Ch3 ambush point is revealed early.

### CHAPTER 3: FINAL WHISTLE (outline + key scenes)

**New idea: the KETTLE** (surround and contain) **and timing the release.**

- **3.1 EXT. STADIUM EXIT – NIGHT.** Full time. The DOCKERS end empties into the street where
  Riley waits. **TASK – KETTLE:**
  - **Verb:** select 4 officers → GUARD → **drag a circle around the group** (4 slots).
  - **Outcome:** officers **jog to the slots and raise shields** (shield prop, from the riot kit
    bought at the station or issued for this chapter), then **step in** to tighten the circle.
    Contained members **mill about** inside.
- **3.2 TASK – TIMED RELEASE.**
  - **Verb:** tap one slot → **OPEN** (one button).
  - **Outcome:** the slot officer **steps aside and waves 3 out** toward the train.
  - **Decision:** release too early and they meet Riley; too late and the crowd turns red and
    pushes the shields (shield push-back).
- **3.3 EXT. CATHEDRAL LANE.** Riley's ambush hits whichever side has fewest officers. If Rowe is
  alone, he **takes a hit and goes down** (injured, limps). **TASK – MEDIC:**
  - **Verb:** select an officer → MOVE to Rowe.
  - **Outcome:** the officer **kneels and treats** him, and Rowe **is helped up** and limps to the
    car.
- **RADIO beat** (Doyle, after it settles): "Ferry Road. I was the one left on my own. Don't do
  that to him."

### CHAPTER 4: DERBY DAY (outline + key scenes)

**Everything at once.** Two cars (if GARAGE 2 was bought), cordons, kettle, talk vs arrest.

- Big Tel's plan is a **pincer**: two groups of 6 converge on the away end via Ferry Road and
  High Street.
  - Each tip earned in Ch1-3 reveals one route **20 s earlier**.
  - With no tips, the player sees them at the normal 20 s warning.
- Rowe leads car 2's team ("Silver, I've got the High Street side.").
- **FINAL TASK – ARREST BIG TEL:** Tel only shows himself once both prongs are turned. He has 4
  red guards. The task needs:
  - a cordon behind him to cut the escape;
  - **2 officers** for the arrest;
  - a car ready for the **ride**: walking him past his own firm turns them all red.

  This is the arrest animation chain from Ch1 at full scale.
- **Closing camera.** The car pulls through the station gate with Big Tel in the back. Doyle
  **salutes** the player's camera.
- **Ending lines** (Doyle):
  - grade A/B: "Quiet day, Silver. Told you."
  - grade C/D: "We're still standing. That's something."

---

## 6. How Chapter 1 maps onto the existing code (implementation plan after approval)

| Need | Reuse | New |
| --- | --- | --- |
| Chapter director (scenes, radio barks, task order, hints) | `PoliceCityMode` HUD/coach strip, feed | `PoliceChapterOne` (state machine; tasks complete on animation events, never on timers near markers) |
| Officers / suspects | `AgentController` officers, `EnemyController` suspects with `PoliceCallData` | ring colour (amber/red/white) and the TALK verb |
| Arrest chain | `ArrestTarget`/`ArrestTick` (today it is a 5 s detain timer) | replace the timer with the clip chain grab → kneel → cuff → stand → escort |
| Cordon | `PoliceBarrierStack`, `PoliceCrowdBarrier` props, `MatchdayBarrierLife` | drag-line slots, carry-barrier attach, push-back |
| Car | `PolicePatrolVehicle` (board/exit, capacity 6), "Police Car New" | door/seat animations, park-as-wall, cones from the boot |
| Booking | station door / `Escort` → book | custody door + desk-writer extra |
| Roof rule | `RtsBuildingVisibility` | Play-mode check during Ch1 runs |
| Save | `PoliceCampaignStore` | chapter index, tips, march modifier |
| Tests | `PoliceCorePlaytest` bridge | `police-chapter1-playtest` (isolated save): each task completes through its animation state, plus screenshots |

Technical note: `AgentAnimController` today re-crossfades idle/walk every frame, so a long
action clip (cuffing, carrying) needs a small **action lock**. That file holds the client-pass
session's uncommitted edits; the change is additive (one method plus one guard) and will be
listed separately in the log.

---

## Implementation status (09 Dec 2026)

Chapter 1 is built and playable: `Assets/Scripts/Battle/Police/PoliceChapterOne.cs`, with hooks in
`PoliceCityMode`. Clips come from `Assets/Generated/PoliceActions` (authored in Unity Humanoid muscle space, see
`Police_Mode_Animations.md`). The editor Play-mode playtest `ch1-playtest` passes 28/0. Evidence and the
remaining items are in `Implementation_Status.md` (09 Dec entry).

Deviations from the screenplay, decided during the build:
- The Anchor is the first street about 60 m out of the yard toward the pub district, not the city's LOCAL PUB
  (450 m away), so Task 1 is a short roll-out.
- The car's rear door and boot are not animated (the car mesh has no separate door or boot). Seating plays the
  officer "seat suspect" and suspect "into car" clips beside the car. Cones appear when the car fills a slot.
- The cordon uses the solid water-filled barrier, because the thin crowd railing is invisible from the top view.
- Chapters 2-4 are not built yet. After Chapter 1, NEXT SHIFT continues the existing shift loop.
