# Police Mode: animation list and retarget plan

Written 09 December 2026, alongside `Police_Mode_Story.md`. Status: **draft for owner approval**.

**Rule (owner, 09 Dec): every action, however small, has its own real animation.** No task may
complete by a timer while an officer stands idle.

## 1. Rigs we already have (checked in the project, 09 Dec)

- **Officer:** `Assets/NEW ANIMATIONS & Characters/Swat.fbx`, a Mixamo character on the
  `mixamorig:*` skeleton.
  - It is imported as a **Unity Humanoid** by `Editor/Landscape/NewCharacterPipeline.cs`.
  - It uses the shared controller in `Assets/Generated/NewRoleCharacters`.
  - It is painted blue by `CrewKit`.
- **Suspects / supporters:** the Gang Guy and Local Guy rigs, Mixamo `mixamorig` skeletons,
  Humanoid.
- Because every rig is Mixamo **and** Humanoid, any Mixamo clip retargets to every character
  with no Blender step. Blender is needed only for actions Mixamo does not have, and for paired
  two-person moves.
- **Existing clips** we reuse: Walking, Running, Police Run, Relaxed Idle ("Police Watch"),
  Punching/kicks, Hit To Body, Rib Hit, Head Hit, Shoulder Hit And Fall, Dying set, Taunt,
  Taunt Gesture, Clapping, Cheering, Rallying, Standing Fist Pump, Disappointed, Happy Hand
  Gesture, Fence Entry.
- **Police Car New** (`ithappy/Megacity/Traffic/Prefabs/Cars/Police Car New.prefab`): only the
  wheels are separate meshes. There are **no separate doors or boot lid**. Blender work is
  listed in §4.

## 2. Sources and legend

| Code | Source | How we get it |
| --- | --- | --- |
| **E** | Existing in the project | already imported |
| **M** | Mixamo (free, Adobe login) | download "FBX for Unity, **Without Skin**, 30 fps, In Place", save to `Assets/NEW ANIMATIONS & Characters/Police/` |
| **B** | Authored in Blender on the `mixamorig` skeleton | `Tools/Blender/author_police_actions.py` (headless Blender 5.3), key poses, export FBX |
| **B+M** | A Mixamo base with a Blender layer on top | for example a Mixamo walk with the arms keyed behind the back for a cuffed walk |
| Q | Fallback: Quaternius *Universal Animation Library* (CC0) | only if a Mixamo clip is missing; it is Humanoid too, so it retargets the same way |

**Mixamo login:** Mixamo needs an Adobe account sign-in. Safety rules stop Claude from typing
that password. The owner (or developer) either:
- downloads the "M" list below (about 25 files, roughly 20 minutes), or
- signs in to Mixamo in the browser pane, after which Claude does the searching and downloads.

The search terms are Mixamo's names as we know them. Each one is checked at download time; if
it is missing, the B or Q fallback in the table is used.

## 3. The list

Columns: Unity state name (used in code) · action · who · source · loop · prop/socket ·
chapter.

### 3.1 Officer: movement and posture

| # | State | Action | Src | Loop | Prop | Ch |
| --- | --- | --- | --- | --- | --- | --- |
| O1 | Walking / Running / Police Run | walk, jog, sprint (stride-matched) | E | ✔ | – | all |
| O2 | Police Watch | relaxed idle on duty | E | ✔ | – | all |
| O3 | Police Look Around | scan the street at patrol ends | M "Look Around" (fallback B) | – | – | all |
| O4 | Police Radio | hand to shoulder radio, speak (plays with each radio bark) | B | – | radio on the left shoulder | all |
| O5 | Police Cap On | put on the cap / adjust (roll-out) | M "Adjusting Hat" (fallback B) | – | cap | 1 |
| O6 | Police Line Stance | feet wide, arms ready behind a barrier | B (pose plus breathing) | ✔ | – | 1,2,4 |
| O7 | Police Injured Walk / Idle | limp, hold ribs | M "Injured Walk", "Injured Idle" | ✔ | – | 3 |
| O8 | Police Salute | salute (chapter end) | M "Salute" | – | – | 4 |
| O9 | Police Wipe Brow | relief after a held line | B | – | cap in hand | 1 |

### 3.2 Officer: de-escalate (TALK)

| # | State | Action | Src | Loop | Ch |
| --- | --- | --- | --- | --- | --- |
| O10 | Police Calm Palms | both palms down, "easy, easy" | M "Calming" / "Hands Forward Gesture" (fallback B) | – | 1+ |
| O11 | Police Talk | talking with hand gestures | M "Talking" | ✔ | 1+ |
| O12 | Police Point Away | point down the street, "go home" | M "Pointing" | – | 1+ |
| O13 | Police Herd | arms out to the side, walking with a column | B+M (walk plus arms) | ✔ | 2 |
| O14 | Police Wave Back | wave a straggler back to the column | M "Waving" | – | 2 |

### 3.3 Officer: arrest chain (paired with the suspect clips in §3.6)

| # | State | Action | Src | Loop | Prop | Ch |
| --- | --- | --- | --- | --- | --- | --- |
| O15 | Police Grab Arm | grab the suspect's arm and twist | **B (paired)** | – | – | 1+ |
| O16 | Police Takedown Kneel | guide the suspect down to one knee | **B (paired)** | – | – | 1+ |
| O17 | Police Cuff | kneel behind and cuff (2 s, "click") | **B (paired)** | – | cuffs (right hand → suspect wrists) | 1+ |
| O18 | Police Lift Up | stand the suspect up by the arm | **B (paired)** | – | – | 1+ |
| O19 | Police Escort Walk | walk holding the suspect's upper arm | B+M (walk plus arm) | ✔ | – | 1+ |
| O20 | Police Tackle | running tackle when a suspect flees | M "Tackle" / "Football Tackle" (fallback B) | – | – | 1+ |
| O21 | Police Shoved Fall | knocked onto his backside (Rowe's lesson) | M "Stumble Backwards" / "Falling To Sit" (fallback: E Shoulder Hit And Fall) | – | – | 1 |
| O22 | Police Get Up | get up from sitting | M "Getting Up" / "Stand Up" | – | – | 1 |

### 3.4 Officer: cordon, barrier, cones, shield

| # | State | Action | Src | Loop | Prop | Ch |
| --- | --- | --- | --- | --- | --- | --- |
| O23 | Police Lift Barrier | bend and lift a barrier off the stack | M "Lifting" / "Picking Up" (fallback B) | – | barrier → both hands | 1+ |
| O24 | Police Carry Barrier | heavy carry walk | M "Carry Walk" / "Walk With Box" (fallback B+M) | ✔ | barrier | 1+ |
| O25 | Police Set Barrier | lower the barrier and plant it | M "Putting Down" / "Put Back Item" (fallback B) | – | barrier → world | 1+ |
| O26 | Police Push Back | shove the crowd off the barrier | M "Pushing" / "Shoving" | – | – | 1+ |
| O27 | Police Raise Barrier | tilt a fallen barrier back upright | B | – | barrier | 1+ |
| O28 | Police Place Cone | crouch and place a cone | M "Picking Up" reversed / "Crouch Place" (fallback B) | – | cone → right hand → world | 2 |
| O29 | Police Open Boot | lift the boot lid and take a cone | B | – | boot lid (car) | 2 |
| O30 | Police Shield Up | raise the riot shield | M "Sword And Shield Block Idle" (pack: "Sword and Shield") | ✔ | shield (left forearm) | 3,4 |
| O31 | Police Shield Walk | step forward behind the shield | M "Sword And Shield Walk" | ✔ | shield | 3,4 |
| O32 | Police Shield Push | shield bash/push | M "Sword And Shield Bash" | – | shield | 3,4 |
| O33 | Police Step Aside Wave | open a kettle slot and wave people through | B | – | – | 3 |

### 3.5 Officer: vehicle and station

| # | State | Action | Src | Loop | Prop | Ch |
| --- | --- | --- | --- | --- | --- | --- |
| O34 | Police Enter Car | open the door and sit in | M "Entering Car" (fallback B) | – | door pivot (car) | 1+ |
| O35 | Police Exit Car | get out and shut the door | M "Exiting Car" (fallback B) | – | door pivot | 1+ |
| O36 | Police Seat Suspect | open the rear door, hand on the head, push the suspect in | **B (paired)** | – | rear door | 1+ |
| O37 | Police Medic Kneel | kneel and treat a downed colleague | E "Task Treat" (Clapping alias, poor) → M "Kneeling Idle" + B hands | ✔ | – | 3 |
| O38 | Police Help Up | pull a colleague up and put his arm over the shoulder | **B (paired)** | – | – | 3 |
| O39 | Desk Write | custody desk officer writes in the ledger | M "Writing" / "Typing" | ✔ | pen | all |
| O40 | Police Stack Barrier | put a barrier back on the stack | = O25 at the stack | – | barrier | 1+ |

### 3.6 Suspect / supporter actions

| # | State | Action | Src | Loop | Prop | Ch |
| --- | --- | --- | --- | --- | --- | --- |
| S1 | Suspect Drink | drink a pint, chat | M "Drinking" | ✔ | pint glass | 1 |
| S2 | Suspect Shout | angry yelling (amber) | M "Yelling" / "Angry" | ✔ | – | 1+ |
| S3 | Taunt / Taunt Gesture | taunt the officers (Specs on the bench) | E | ✔ | – | 1+ |
| S4 | Suspect Throw | throw a glass (amber → red) | M "Throwing" | – | glass | 1 |
| S5 | Suspect Calm Down | lower the arms, shrug, turn away | E "Disappointed" + M "Shrugging" | – | – | 1+ |
| S6 | Suspect Shove | shove an officer | M "Shoving" / "Pushing" | – | – | 1 |
| S7 | Suspect Seized | arm twisted, bend forward | **B (paired with O15)** | – | – | 1+ |
| S8 | Suspect Kneel Cuffed | down on one knee, hands behind the back | **B (paired with O16/O17)** | ✔ | cuffs | 1+ |
| S9 | Suspect Cuffed Walk | walk with the hands cuffed behind the back | B+M (walk plus arms) | ✔ | cuffs | 1+ |
| S10 | Suspect Flee | sprint away, looking back | M "Running Look Back" (fallback E Running) | ✔ | – | 1 |
| S11 | Suspect Tackled | fall from a tackle | M "Tackled" / E "Shoulder Hit And Fall" | – | – | 1 |
| S12 | Suspect Into Car | duck and get in the back seat | **B (paired with O36)** | – | – | 1+ |
| S13 | Suspect Bench Sit | slumped on the custody bench (chapter tag) | M "Sitting Idle" | ✔ | – | 1+ |
| S14 | Supporter Push Barrier | lean and push on a barrier | M "Pushing" (loop) | ✔ | – | 1+ |
| S15 | Supporter Pull Barrier | grab a barrier and drag it aside (client example) | B (two-hand drag) + M "Pulling" | – | barrier → hands → falls | 1,2 |
| S16 | March Chant | arm pump while walking (march) | B+M (walk plus Rallying arms) | ✔ | – | 1+ |
| S17 | Leader Wave Off | "leave it, come on": wave the group back | M "Waving" / "Come Here Gesture" | – | – | 1+ |
| S18 | Supporter Boo / Jeer | jeer at an arrest | E Taunt / M "Booing" | – | – | 1 |
| S19 | Supporter Clap | street clap for a turned march | E Clapping | ✔ | – | 1+ |
| S20 | Kettled Mill | mill about, contained | E Disappointed / Relaxed Idle mix | ✔ | – | 3 |

**Totals:**
- Officer: 40.
- Suspect/supporter: 20.
- Of these 60:
  - about 14 already exist (E);
  - about 30 come from Mixamo (M);
  - about 16 are authored or layered in Blender (B, B+M), 9 of them paired.

**Chapter 1 needs** 47 clips: 28 officer clips (O1-O6, O9-O12, O15-O27, O34-O36, O39-O40)
and 19 suspect/supporter clips (S1-S19). The rest (O7-O8, O13-O14, O28-O33, O37-O38, S20)
are Ch2-4.

## 4. Props and model work (Blender, `Tools/Blender/`)

| Prop | Status | Socket |
| --- | --- | --- |
| Crowd barrier, barrier stack, roadblock, tape, cone | exist (`Resources/HooliganProps`) | barrier: both hands (right hand plus offset); cone: right hand |
| Handcuffs | new, very low poly | right hand → suspect wrists (between the two hand bones) |
| Shoulder radio | new | left shoulder (`mixamorig:LeftShoulder`) |
| Police cap | new, or part of Swat | head |
| Riot shield | new | left forearm |
| Pint glass | new | right hand |
| Ledger / pen (desk) | new | right hand |
| **Police Car New: doors and boot** | **model edit:** split the rear-left door, the driver door and the boot lid into child meshes with hinge pivots; save as a variant prefab and keep the original | doors/boot animated in code (a 0.35 s hinge tween) |

## 5. Retarget and import plan

1. **Mixamo clips (M):** use the same importer settings as `NewCharacterPipeline.ConfigureMotion`:
   - Humanoid, Avatar = Create From This Model;
   - auto humanoid mapping, loop flags per the table;
   - In Place, so code owns the motion; `keepOriginalPositionXZ`.

   A new `PoliceMotionPipeline` editor script (separate from the other session's files):
   - adds the states to the shared controller under the exact names above;
   - registers each clip in `CharacterMotionSet` (seconds, contact fraction) so code knows the
     clip length and its contact frame (cuff click, barrier set-down frame, shove contact).
2. **Blender clips (B):**
   - `author_police_actions.py` loads `Swat.fbx` (the `mixamorig` rest pose), keys the poses
     in the table at 30 fps and exports animation-only FBX files to
     `Assets/NEW ANIMATIONS & Characters/Police/Authored/`.
   - Unity imports them as Humanoid with **Avatar = Copy From Other Avatar (Swat)**, so they
     retarget to every rig.
3. **Layered clips (B+M):**
   - In Blender, import the Mixamo base walk and overwrite only the arm/shoulder/hand bone
     channels (arms behind the back, holding an arm, arms out).
   - Re-export as one clip. There are no runtime layers, so the controller stays simple and
     mobile-cheap.
4. **Paired clips** (arrest, seat suspect, help up):
   - The officer and suspect clips are authored **in one Blender scene** with two `mixamorig`
     armatures at a fixed offset (suspect 0.55 m in front), so the contact frames line up.
   - At runtime, code snaps the suspect to that offset and starts both clips on the same frame.
5. **Props:** a `PoliceHandProps` component finds the sockets with
   `Animator.GetBoneTransform(HumanBodyBones.RightHand …)` and attaches or detaches props on the
   clip's contact fraction (no animation events, same as the current combat code).
6. **Action lock:** a long clip (cuff, carry, set) must not be overridden by the per-frame
   idle/walk crossfade. This needs a small additive `PlayAction(name, seconds)` lock in
   `AgentAnimController`. That file has the client-pass session's uncommitted edits, so the
   change stays additive and is logged separately.
7. **Performance:** clips are compressed Optimal, and props are shared low-poly materials.
   Off-screen actors keep the existing culling (`CullCompletely`), and their action timers run in
   code, so a hidden arrest still completes.
8. **Verification (editor only, no device claim):**
   - `CharacterProductionChecks` is extended so every state in this list exists in the
     controller and is Humanoid.
   - The Ch1 playtest asserts that each task passes through its animation states.
   - Screenshots of each action go to `Artifacts/Recovery/PoliceCh1/`.
