# WP6b: Mixamo characters, team kits and the clip map (MODELS lane) - 19 December 2026

**Status:** built in Blender. An isolated Unity batch check ran in HCVerify only; the main editor was not opened.
**20 Dec:** the paired arrest chain, the cell sit, the kneel fix, the WP6b mounted rider and the Brian Steward kit
were added (sections 3, 5.6, 6 and 7.1).
Nothing is committed. The Unity lane still has to wire the clips into `AC_*` and remove the random clip picks
from `AgentAnimController` (section 6).

**Developer's brief (19 Dec):**
- Use the downloads, and reuse what the project already has (WP6 `HM_Anims`, the old city's clips and characters) where it fits.
- Keep it optimised and organised.
- Every animation must match its gameplay context and never play at random.

## 1. Sources

**Mixamo downloads.** The developer downloaded these through their own Adobe account into
`D:/Tools/Mixamo_Downloads/WP6b/`. The terms are in Asset_Sources.md: royalty-free in games, and raw files are
not redistributed. The download covers:
- **5 characters:** T-pose, with skin.
- **26 clips:** `Swat@*.fbx`, without skin, in place.

**Character identification.** The files carry Mixamo codes, not names, so each one was named by its look:
- **Ch01** is a bald man in a white polo and jeans: **Brian**.
- **Ch22** is a woman in a white tee and jeans: **Megan**. The old project confirms it: `Assets/Generated/NewRoleCharacters/local_Guy_Megan` was built from Ch22.
- **Ch23** is a dark-haired man in a navy blazer, blue shirt and jeans: **Josh**.

**Not on Mixamo**, and what replaces each:

| Missing | Replacement |
| --- | --- |
| Shoving | Old project clip `Police Push Back` (officer) and WP6 `Push` (crowd) |
| Writing | Old project clip `Desk Write` |
| Horse Riding | WP6 `Ride_Idle` plus a vertical bob in code |
| Surrender | Authored in Blender as `BL_Surrender`: hands up, palms forward, slow breathing sway |

**Reused project clips:**
- **WP6** `Characters/Animations/HM_Anims.fbx`: 33 clips, wired in `AC_Fan`, `AC_Police`, `AC_Rider` and `AC_Horse`.
- **Old project** `Assets/Generated/PoliceActions/*.anim`: Humanoid muscle clips. These include the arrest chain, barrier, radio, desk and cell clips, in suspect and officer pairs.
- **Old Hooligan mode** `Assets/Generated/NewRoleCharacters/**/*.anim`: fight, hit, fall and cheer clips, used by `AgentAnimController`.

All of these are Humanoid, so every clip plays on every rig: the Mixamo rig (WP6b) and the Quaternius rig (WP6).
The isolated check proves this in section 7.

## 2. Build scripts (`Tools/Blender/NewCity/characters_wp6b/`)

| Script | What it does |
| --- | --- |
| `wp6b_chars.py [names] [--only-kit=X]` | The 8 characters (details below). `--only-kit` rebuilds one kit's texture and material without touching the FBX (used for Brian Steward) |
| `wp6b_clips.py "Waving=Waving (1)" "Soccer Tackle=Soccer Tackle (1)"` | The clips (details below) |
| `wp6b_arrest.py [--no-export]` | The paired arrest chain, the cuffed-kneel loop and the cell sit (section 5.6): 14 `BL_` clips, `arrest.json`, `arrest_contacts.txt`, storyboards |
| `wp6b_review.py` | Blender line-up renders (`blender_lineup_close.png`, `blender_lineup_rts.png`, `blender_heads.png`) |
| `wp6b_sheet.py <folder>` | The review sheet: police_ref_2 and police_ref_3 beside the isolated Unity renders (`review_sheet.png`) |
| `inspect.py`, `inspect2.py` | Inspected the downloads (meshes, materials, bones, the Swat helmet split) |
| `HCVerifyWP6b.cs.txt`, `HCVerifyArrest.cs.txt` | Copies of the isolated Unity checks (section 7) |

**`wp6b_chars.py`** does the following, in order:
- Imports each character without animation and normalises its height. Remy imports at 3.79 m and is set to 1.78 m.
- Cleans the skeleton from 65-69 bones down to the same **52 `mixamorig:` bones** on every character. It drops
  HeadTop_End, eyes, jaw, Neck1, the 4th finger joints and the toe ends, and merges their weights into the parent bone.
- Removes body skin under the clothes, and hair cards below 45 % opacity (28 % for Megan), because the city shader is opaque.
- Packs every texture into **one 1024 atlas per character**, then decimates to **LOD0 7000, LOD1 3000, LOD2 1000** tris.
- Writes, per character, `WP6b_<Name>.fbx` (with `_LOD0/1/2`), plus one `T_WP6b_<Name>_<Kit>.png` and one
  `M_WP6b_<Name>_<Kit>.mat` (HC_Lit, `_BaseMap` only) per kit. Texture metas: 1024 maximum, 512 on Android and iOS.

**`wp6b_clips.py`** does the following:
- Copies the Mixamo clips unchanged (the FBX bytes are as downloaded) to `Anims/MX_<Clip>.fbx`.
- Writes the Humanoid metas: one take, the loop flag, and root rotation, Y and XZ baked into the pose. Rotation is
  based on the body orientation: based on "Original", the Mixamo takes faced 180° backwards in the isolated check.
  Y and XZ are based on the original.
- Authors `BL_Surrender.fbx`.
- Writes `clips.json` and `clips_contact.png`.

## 3. Characters (`Assets/NewCity/Art/Characters/WP6b/Characters/`)

| File | Source | Look | Tris LOD0 / 1 / 2 | Height | Kits (one texture + material each) |
| --- | --- | --- | --- | --- | --- |
| `WP6b_Remy` | Remy | young lad, blond, tee, cargo shorts, trainers | 6999 / 3000 / 998 | 1.78 m | Neutral (grey tee), Home (red), Rival (blue) |
| `WP6b_Brian` | Ch01 | bald, polo, jeans | 7000 / 3000 / 999 | 1.76 m | Neutral (white polo), Home, Rival, **Steward** (orange polo, `(0.88, 0.46, 0.09)`) |
| `WP6b_Josh` | Ch23 | blazer, shirt, jeans | 6999 / 2999 / 998 | 1.77 m | Neutral (black blazer), Home (red blazer), Rival (blue blazer) |
| `WP6b_Megan` | Ch22 | woman, tee, jeans | 7000 / 3000 / 1000 | 1.74 m | Neutral (white tee), Home, Rival |
| `WP6b_Police_Foot` | Swat | black uniform, hi-vis vest, peaked cap with chequered band | 6998 / 2999 / 998 | 1.78 m | Patrol |
| `WP6b_Police_Riot` | Swat | navy uniform, hi-vis vest, navy helmet with visor, round-top shield (left forearm), baton (right hip) | 6999 / 2999 / 998 | 1.82 m | Riot |
| `WP6b_Police_Handler` | Swat | black uniform, hi-vis vest, navy baseball cap, lead coiled on the belt | 7000 / 3000 / 1000 | 1.77 m | Handler |
| `WP6b_Police_Mounted` | Swat | black uniform, hi-vis vest, navy riding helmet with a black peak (no visor) | 7000 / 3000 / 999 | 1.78 m | Mounted |

- **Kit colours.** Home is `(0.66, 0.08, 0.07)`, deep red. Rival is `(0.10, 0.27, 0.74)`, royal blue. Hi-vis is
  `(0.84, 0.93, 0.10)`. These match the WP12 home/rival tag hues: red home, blue rival, green police tag.
  Shading is kept: the kit is recoloured relative to the original texture's brightness, so folds stay.
- **One material per character instance.** Swap the kit by changing `sharedMaterial` to `M_WP6b_<Name>_<Kit>`.
  It is one draw call per LOD, the same as WP6.
- **Accessories** (cap, helmet, visor, shield, baton, lead) are skinned rigidly to one bone each: head, left
  forearm, hips. The shield was fitted in the `Sword And Shield Walk` pose, so it sits on the forearm in
  `Shield_Walk` and `Shield_Idle`.
- **Swat base.** The helmet is removed from the Swat head mesh, which leaves a clean bald head. The cap or helmet
  is then modelled on top.

### Roles (who wears what)

| Role | Mode | Model and kit |
| --- | --- | --- |
| Player's firm, home side | Hooligan | Brian Home (hard man), Remy Home (young lad), Megan Home; **Josh Home is the firm leader** (the blazer is the "casual" top-boy look) |
| Rival firm, away side | Hooligan, Police | same models in Rival; **Josh Rival is the rival leader** and the ringleader target (Police spotting, H5) |
| Home and away fans (matchday crowd, pub, march, turnstiles) | both | all 4 civilians in Home or Rival; mixed 50/50 by model, never by random clip |
| Neutral pedestrians (shift days, A5-A8, the station) | both | the 4 civilians in Neutral |
| Suspect | Police | the fan who is arrested keeps their model and kit through the whole arrest chain and the custody cell |
| Foot officer (PATROL, INTERVENE, ESCORT, arrest, custody desk, briefing) | Police | Police_Foot |
| Riot officer (SEPARATE, shield line, PUSH, water cannon crew) | Police | Police_Riot |
| Dog handler (with `Police_Dog`) | Police | Police_Handler |
| Mounted officer | Police | **WP6b `Police_Mounted` on WP6 `Police_Horse`**: same seat (`Point_RiderSeat`), same WP6 `Ride_Idle` through `AC_Rider` (section 7). `AC_Horse` stays as it is; WP6 `Police_Mounted` is the fallback |
| Steward | both | **Brian Steward** (orange polo). WP6 `Steward` is the fallback |
| Police in Hooligan mode | Hooligan | Police_Foot and Police_Riot (they replace the old city's Swat) |

**Old city characters.** `NEW ANIMATIONS & Characters` holds James (Ch06), Shanon (Ch38), Ninja (Ch24) and
Olivia (Ch11), and `Generated/NewRoleCharacters` holds Remy, Megan and Swat. They were **not rebuilt** in this
batch:
- WP6b supersedes Remy, Megan and Swat in the new city.
- The other 4 can be added later for more faces in the crowd. That is one `SPECS` line each in `wp6b_chars.py`, about 10 s per character.

**Style note.** The WP6b characters are textured Mixamo bodies. WP6 is flat vertex-colour Quaternius. Use one
style per scene: WP6b for every role above. WP6 is now only the horse and the dog, which have no Mixamo version.

## 4. Clips (`Assets/NewCity/Art/Characters/WP6b/Anims/`)

**Every clip** is a separate Humanoid FBX with no mesh and exactly one take, named after the file without its
prefix. Root rotation (based on the body orientation), Y and XZ (based on the original) are baked into the pose,
so the clips are in place and face forward.
**One-shot clips** freeze on their last frame: the code returns to locomotion. "Travel" is how far the body moves
across the clip, measured on the hips.

| File | Mixamo source | Length | Loop | Travel / notes |
| --- | --- | --- | --- | --- |
| `MX_Carry_Walk` | Carrying | 10.0 s | loop | in place; arms forward holding a load |
| `MX_Defeated` | Defeated | 6.7 s | one-shot | hands to head (frames 26-119), then still |
| `MX_Dismiss` | Dismissing Gesture | 2.2 s | one-shot | gesture in frames 8-42 |
| `MX_Drink` | Drinking | 8.9 s | loop | in place |
| `MX_Car_Enter` | Entering Car | 5.5 s | one-shot | **the body travels 1.85 m** into the seat (section 5, O16) |
| `MX_Car_Exit` | Exiting Car | 5.8 s | one-shot | **the body travels 1.89 m** out of the seat |
| `MX_Injured_Idle` | Injured Hurting Idle | 6.0 s | loop | in place |
| `MX_Injured_Walk` | Injured Walk | 1.6 s | loop | in place |
| `MX_Kneel_Down` | Kneeling Down | 2.8 s | one-shot | hips 0.96 to 0.37 m |
| `MX_Kneel_Idle` | Kneeling | 4.7 s | loop | hips at 0.39 m |
| `MX_Look_Around` | Looking Around | 6.3 s | one-shot | head and torso turn in frames 10-158 |
| `MX_Pick_Up` | Picking Up | 9.6 s | one-shot | bend at frame ~70, holding at chest from frame ~180. Play frames 17-189 at 1.5x |
| `MX_Pull_Heavy` | Pull Heavy Object | 1.1 s | loop | in place; two-hand drag step |
| `MX_Put_Down` | Putting Down | 10.3 s | one-shot | starts holding; bend at frame ~170. Play frames 43-249 at 1.5x |
| `MX_Run_LookBack` | Run Look Back | 2.2 s | loop | in place, body sway 0.5 m |
| `MX_Salute` | Salute | 2.8 s | one-shot | in place |
| `MX_Shield_Walk` | Sword And Shield Walk | 1.1 s | loop | in place |
| `MX_Tackle` | Soccer Tackle **(1)** | 2.3 s | one-shot | dive and recover, back to the start point; 0.6 m lunge |
| `MX_Talk` | Talking | 3.9 s | loop | in place |
| `MX_Taunt` | Taunt | 1.6 s | one-shot | arms out, "come on" |
| `MX_Throw_Object` | Throw Object | 4.9 s | one-shot | picks the object up off the floor (frame ~31), then throws (release at frame ~78) |
| `MX_Walk_Back` | Walking Backwards | 1.2 s | loop | in place |
| `MX_Wave` | Waving **(1)** | 4.7 s | one-shot | one-hand wave in frames 13-99 |
| `MX_Writhe_Ground` | Writhing In Pain | 5.7 s | loop | lying on the ground, hips at 0.1 m |
| `BL_Surrender` | Blender (`author_surrender`) | 2.0 s | loop | hands up, palms forward, breathing sway |

**Dedupe.** The two "(1)" files are **different clips, not copies**. `dupes_Waving.png` and
`dupes_Soccer_Tackle.png` show both of each.
- `Waving` raises both arms overhead, a signal. `Waving (1)` is a one-hand wave, which fits O7 (wave a straggler back). **Kept: `Waving (1)`.**
- `Soccer Tackle` dives 3.8 m and ends somewhere else. `Soccer Tackle (1)` dives and recovers in place, so a
  code-driven chase can use it. **Kept: `Soccer Tackle (1)`.**
- Each kept clip is named without the "(1)", and the other one is not shipped.

**Frame ranges.** The metas keep the full take. The play ranges above (Pick_Up, Put_Down) are for the Unity
lane's state, using the controller's speed and a trimmed copy of the clip. Nothing in the clip is cut.

## 5. Clip map: one clip per gameplay action

**Source keys:**

| Key | Location |
| --- | --- |
| **MX** | `WP6b/Anims/MX_<Clip>.fbx` |
| **BL** | `WP6b/Anims/BL_<Clip>.fbx` |
| **WP6** | `Characters/Animations/HM_Anims.fbx` take, already wired in `AC_*` |
| **PA** | `Assets/Generated/PoliceActions/<Name>.anim` (old project) |
| **NR** | `Assets/Generated/NewRoleCharacters/**/<Name>.anim` (old Hooligan mode) |

**Trigger rules:**
- **Loco** means the `Speed` blend tree (Idle, Walk, Run, Sprint): speed picks the clip, never chance.
- Every other row is one Animator trigger of the same name, fired by the named game event.
- **Crowd desync** is done with a per-agent start offset (agent id × 0.37 s), never with a different clip.

### 5.1 Officers (WP10 8.1)

| # | Action | Clip | Src | Loop | Trigger (game state, then Animator) |
| --- | --- | --- | --- | --- | --- |
| O1 | Stand on duty | Idle | WP6 | loop | no order, `Speed` 0 (Loco) |
| O2 | Patrol walk / run / sprint | Walk_Patrol / Run / Sprint | WP6 | loop | Loco by `Speed`: patrol walks, a move order runs, a chase sprints |
| O3 | Look around at a patrol end | MX_Look_Around | MX | one-shot | PATROL waypoint reached (end of a leg), then back to walk |
| O4 | Radio call | Police Radio | PA | one-shot | a radio bark line is shown for this officer (HUD bark event) |
| O5a | TALK: calm palms | Police Calm Palms | PA | one-shot | TALK starts on a target |
| O5b | TALK: talk | MX_Talk | MX | loop | TALK in progress until it resolves |
| O6 | Point, move along | Point | WP6 | one-shot | TALK succeeds ("move along"), or a PATROL move-on |
| O7 | Wave a straggler back | MX_Wave | MX | one-shot | ESCORT: a fan is more than 6 m from the column |
| O8 | Herd walk, arms out | Walk_Patrol + upper-body layer Police Line Stance | WP6 + PA | loop | ESCORT moving. An upper-body avatar mask layer; no new clip |
| O9 | Separate two fighters | Police Push Back | PA | one-shot | INTERVENE: the officer reaches two fighters in contact |
| O10 | Grab arm | BL_Arrest_Grab_Officer | BL | one-shot, 1.0 s | arrest step 1, paired with S7 (section 5.6): right hand on the suspect's upper arm, left hand on the wrist |
| O11 | Takedown to a knee | BL_Arrest_Takedown_Officer | BL | one-shot, 1.5 s | arrest step 2, paired with S8: holds the arm and the wrist, goes down on the right knee behind the suspect |
| O12 | Cuff | BL_Arrest_Cuff_Officer | BL | one-shot, 2.0 s | arrest step 3, paired with S9: kneeling, left hand works at the suspect's wrists. Cuffs prop on the suspect's wrists from frame 30 (code) |
| O13 | Stand him up | BL_Arrest_Stand_Officer | BL | one-shot, 1.8 s | arrest step 4, paired with S10: rises while holding the arm, ends standing in the escort hold |
| O14 | Escort walk, holding the arm | BL_Arrest_Escort_Officer | BL | loop, 1.2 s | arrest step 5, paired with S11. In place, authored for 0.8 m/s: the code moves both roots at 0.8 m/s (or scales the clip speed by speed / 0.8) |
| O15 | Hand on head, into the van | BL_Arrest_Van_Officer | BL | one-shot, 2.4 s | arrest step 6 at the van rear door, paired with S12: left hand on the suspect's head (frames 6-14), then lets go and steps back |
| O16 | Get into / out of a van or car | MX_Car_Enter / MX_Car_Exit | MX | one-shot | Muster boarding; arrival at an area. Code places the officer at the vehicle's `Point_ExitSide`. On exit it snaps the GameObject to the clip's end body position (1.9 m out), then Loco |
| O17 | Lift a barrier off the van | MX_Pick_Up (frames 17-189) | MX | one-shot | SEPARATE: the barrier team reaches the van; barrier to both hands at frame ~120 |
| O18 | Carry a barrier (2 officers) | MX_Carry_Walk | MX | loop | SEPARATE: carrying, `Speed` > 0 |
| O19 | Set the barrier down | MX_Put_Down (frames 43-249) | MX | one-shot | the barrier slot is reached; barrier to the world at frame ~170 |
| O20 | Push a crowd back (no shield) | Push | WP6 | loop | SEPARATE (foot line) while crowd pressure is above 0 |
| O21 | Shield stance | Shield_Idle | WP6 | loop | riot officer holding a line, `Speed` 0 |
| O22 | Shield walk, step forward | MX_Shield_Walk | MX | loop | riot officer moving (replaces Walk in the riot Loco blend) |
| O23a | Shield bash | Shield_Bash | WP6 | one-shot | a hostile touches the shield line |
| O23b | Short shield charge | Shield_Charge | WP6 | one-shot | the player's PUSH order |
| O24 | Baton strike (self-defence only) | Baton_Strike | WP6 | one-shot | the officer is attacked (automatic reaction) |
| O25a | Hit | Hit_Chest (body) / Hit_Head (head) / Hit_Knockback (thrown object, shield push or kick) | WP6 | one-shot | by the hit zone and type of the blow received |
| O25b | Fall | Fall | WP6 | one-shot | knocked down (health 0 or a heavy hit) |
| O25c | Down, hurt | MX_Writhe_Ground | MX | loop | lying down before treatment |
| O25d | Get up | GetUp | WP6 | one-shot | recovered or treated |
| O26 | Injured walk / idle | MX_Injured_Walk / MX_Injured_Idle | MX | loop | `Injured` status: replaces Walk and Idle in Loco (RETREAT, debrief) |
| O27 | Treat a hurt colleague | MX_Kneel_Down, then MX_Kneel_Idle | MX | one-shot, then loop | a TREAT order reaches the casualty, until treated |
| O28 | Foot chase to a tackle | Sprint, then MX_Tackle | WP6 + MX | one-shot | chasing a runner without a dog, within 2 m |
| O29 | Handler walk with the dog on a lead | Police Escort Walk | PA | loop | handler moving with the dog (left arm forward holds the lead); Loco for the handler |
| O30 | Briefing talk at the window | MX_Talk (briefer); Idle_FoldArms (listeners) | MX, WP6 | loop | Muster briefing |
| O31 | Custody desk writing | Desk Write | PA | loop | Custody: booking a suspect at the desk |
| O32 | Salute at the debrief | MX_Salute | MX | one-shot | Custody: debrief closes the day |

### 5.2 Mounted (WP10 8.2)

| # | Action | Clip | Src | Loop | Trigger |
| --- | --- | --- | --- | --- | --- |
| H1 | Horse stand / walk slow / walk / gallop | Horse_Idle / Horse_WalkSlow / Horse_Walk / Horse_Gallop | WP6 | loop | `AC_Horse` Loco by `Speed` |
| H2 | Rider moving with the gait | Ride_Idle + vertical bob in code (amplitude from horse `Speed`) | WP6 | loop | always while mounted ("Horse Riding" is not on Mixamo) |
| H3 | Sweep into a crowd | Horse_WalkSlow | WP6 | loop | INTERVENE with a mounted unit |
| H4 | Side-step to block a street | Horse_WalkSlow while the code strafes | WP6 | loop | SEPARATE with a mounted unit. Gap: `Horse_SideStep` is not authored |
| H5 | Rider points out a ringleader | Point | WP6 (`AC_Rider`) | one-shot | a ringleader is spotted |
| H6 | Rider radio | Police Radio on an upper-body layer over Ride_Idle | PA | one-shot | a radio bark from a rider |
| H7 | Leave the stall | Horse_Walk | WP6 | loop | Muster: the stall door is open |

### 5.3 Suspects, firms and fans (WP10 8.4)

| # | Action | Clip | Src | Loop | Trigger |
| --- | --- | --- | --- | --- | --- |
| S1a | Drink at the pub | MX_Drink | MX | loop | a pub slot with a pint (slot type is set in the layout, not by chance) |
| S1b | Talk at the pub, lean on the rail | MX_Talk | MX | loop | a pub slot without a pint |
| S2a | Chant | Chant | WP6 | loop | CHANT/RALLY order or a march |
| S2b | Cheer | Cheer | WP6 | one-shot | own team scores, kick-off |
| S2c | Celebrate | Celebrate | WP6 | loop | own team wins (final whistle) |
| S3a | Throw a glass or bottle | Throw | WP6 | one-shot | a hostile fan with a missile in hand, target in range |
| S3b | Pick up and throw a heavy object (bin, chair, barrier part) | MX_Throw_Object | MX | one-shot | a hostile fan next to a throwable object; release at frame ~78 |
| S4 | Taunt across a line | MX_Taunt | MX | one-shot | tension-rise event: a fan within 6 m of the opposing group or police line |
| S5 | Push on a barrier or line | Push | WP6 | loop | a crowd member pressed against a barrier or line (pressure above 0) |
| S6 | Drag a barrier off | MX_Pull_Heavy | MX | loop | fans removing a barrier (barrier breach) |
| S7 | Seized | BL_Arrest_Grab_Suspect | BL | one-shot, 1.0 s | paired with O10: flinches, the right arm is taken behind the back |
| S8 | Down to a knee | BL_Arrest_Takedown_Suspect | BL | one-shot, 1.5 s | paired with O11: right knee down, then the left; hands end behind the back |
| S9 | Cuffed, kneeling | BL_Arrest_Cuff_Suspect, then BL_Arrest_KneelCuffed_Suspect (loop, 2.0 s) while waiting | BL | one-shot, then loop | paired with O12 |
| S10 | Stood up | BL_Arrest_Stand_Suspect | BL | one-shot, 1.8 s | paired with O13: left foot forward, rises, cuffed hands stay behind the back |
| S11 | Cuffed walk | BL_Arrest_Escort_Suspect | BL | loop, 1.2 s | paired with O14 (same 0.8 m/s, in place) |
| S12 | Into the van | BL_Arrest_Van_Suspect | BL | one-shot, 2.4 s | paired with O15. Steps up onto the van floor (0.58 m) and ducks in. **The body travels 1.0 m forward and 0.58 m up**: place the pair 0.40 m behind the van's rear edge, facing in; at the end, parent or snap the suspect to the van floor (section 5.6) |
| S13 | Calm down and walk off | MX_Dismiss, then Walk | MX | one-shot | a TALK succeeds on this fan |
| S14 | Run, flee | MX_Run_LookBack | MX | loop | fleeing police or dogs (`Flee` state); a normal run stays Run |
| S15 | Hands up to a dog | BL_Surrender | BL | loop | a dog holds the suspect (D3) |
| S16 | Step back from a horse or line | MX_Walk_Back | MX | loop | pushed back by a horse sweep or an advancing shield line (moves away while facing it) |
| S17 | Fight | Punch_Jab, Punch_Cross, Punch_Hook in this order, then repeat. Hits by zone, Fall when knocked down, MX_Writhe_Ground while down, GetUp | WP6 + MX | one-shot each | in a fight: strike n uses clip n mod 3 (a combo counter, not chance) |
| S18 | Hold up a flare | Cheer | WP6 | one-shot, holding the last frame | the flare event (flare VFX in hand) |
| S19 | Sit in a cell | BL_Cell_Sit | BL | loop, 2.0 s | Custody: the suspect is in a cell. Bench seat 0.45 m high; put the root 0.10 m behind the bench's front edge, facing out |
| – | Fans lose (final whistle) | MX_Defeated | MX | one-shot | the losing side's fans at the final whistle |

### 5.4 Dogs (WP10 8.3)

| # | Action | Clip | Trigger |
| --- | --- | --- | --- |
| D1 | Idle at heel / alert | `Police_Dog` Dog_Idle; Dog_Alert | heel with no target; Dog_Alert when the handler has a target in sight (there is no sit clip) |
| D2 | Walk on the lead, trot, run | Dog_Walk / Dog_Trot / Dog_Run | the handler's `Speed` |
| D3 | Hold and bark | Dog_Bark | the dog reaches a suspect; the suspect plays S15 |
| D4 | Jump into the van cage | – (gap: no jump clip) | at the van rear door the dog is placed in the cage when the door closes |

The dog is our own Blender model and rig, from `Tools/Blender/NewCity/police_extra/`. It is generic, not
Humanoid, and has 6 clips.

### 5.5 Hooligan mode states (`AgentAnimController`, `SupporterGestureAnimation`)

These clips are for the old city's Hooligan characters and for any Humanoid in the new city. With WP6b fans
the states should use the clips below.

| State today | What the code does today | One clip from now on | Trigger |
| --- | --- | --- | --- |
| Locomotion | `Speed` blend | WP6 Loco (Idle, Walk, Run, Sprint) | `Speed` |
| BattleIdle | fight stance | NR `Bouncing Fight Idle` | in a fight, not striking |
| Strike | **random** from 11 clips | NR `Punching`, `Cross Punch`, `Punch Combo` in combo order; NR `Mma Kick` as the finisher | combo counter n mod 3; finisher when the target is below 20 % health |
| Reaction | by zone, with a **random** fallback | NR `Hit To Body` / `Rib Hit` / `Head Hit` | by the hit zone of the strike received; drop the random fallback |
| Fall | **random** from 6 | NR `Falling Back Death` (hit from the front), `DeathFallForward` (hit from behind), `Shoulder Hit And Fall` (heavy hit or kick) | by the hit direction and strength |
| Down | – | MX_Writhe_Ground | knocked down and hurt, before treatment or arrest |
| Cheers | **random every 2.2-5 s** from 11 | Task Chant: NR `Rallying` (loop). Goal: NR `Cheering`. Kick-off and walk-out: NR `Clapping`. Rival in range: MX_Taunt. Fight won: NR `Standing Fist Pump`. Match won: NR `Victory` | each by its event, once |
| Downtime | **random** from 4 | Idle (Loco) | no event |
| Task Talk (QUEUE, REGROUP) | `Happy Hand Gesture` | MX_Talk | the task is running |
| Task Watch (WATCH, PATROL, SCOUT) | `Standing Fist Pump` / `Relaxed Idle` | MX_Look_Around at each lookout point, otherwise Idle | the task reaches a lookout point |
| Task Treat (TREAT) | `Clapping` (**wrong context**) | MX_Kneel_Down, then MX_Kneel_Idle | the task is running |
| Task Pickup (PICKUP) | `Excited` / `Taunt Gesture` (**wrong context**) | MX_Pick_Up (frames 17-189) | the pick-up action |
| Police Watch | Idle | WP6 Idle; MX_Look_Around at patrol points | as O1 and O3 |
| Police Run | **random** (65 %) | NR `Police Run` when chasing a target, otherwise Run | chase target set |
| Match lost | `Disappointed` (random in Downtime) | MX_Defeated | final whistle, losing side |

### 5.6 Paired arrest chain (O10-O15 with S7-S12), authored in Blender

`Tools/Blender/NewCity/characters_wp6b/wp6b_arrest.py` builds the chain on two Swat skeletons in one scene. It does
not use the PA key poses any more, so their sinking and missing calibration (section 7) no longer matter for the arrest.

**How the pair lines up:**
- Both clips of a step have the **same length**, so they stay frame-matched when they start on the same frame.
- **Pair offset:** the suspect's root is the anchor. Snap the officer to
  `suspect.position + suspect.rotation * (0.42, 0, -0.20)`, with the officer's rotation set to `suspect.rotation`.
  The officer stands 0.42 m to the suspect's right and 0.20 m behind.
- **Start the paired states together.** On the same frame, call `Play(state, 0, 0)` on both Animators, with no
  crossfade into the paired state. Disable root motion and NavMesh steering on both until the step ends.
- **In place and grounded:**
  - Every clip except the van step keeps the root on the spot.
  - In Blender the feet sit on the floor and nothing else goes below it. Knees touch down where a key asks for it
    (0.004 m). The cell bench seat is 0.45 m.
- **Unity setting (required).** The metas set Root Transform Position (Y) "Based Upon: Feet".
  - **Tick Foot IK on every `BL_Arrest_*` and `BL_Cell_Sit` state.**
  - With both, the isolated check kept every clip within 0.05 m of the ground on the WP6b and the WP6 rig.
  - Based on the original with Foot IK off, the kneeling clips sat 0.11-0.15 m low.
- **Hand contact in Unity (WP6b pairs).** The arm grip and the hand on the head land within 0.03 m of the Blender
  distance. The cuffs grip lands 0.05-0.08 m wider: the officer's left hand to the suspect's right hand, in Cuff,
  Stand and Escort.
  - Fix it in code with an IK pass on the officer's left hand: `OnAnimatorIK`, `SetIKPosition(AvatarIKGoal.LeftHand, ...)`
    to the suspect's `RightHand` bone, at weight 1 during those three steps. This is the usual fix for paired clips on
    differing bodies.

| Step | Officer | Suspect | Frames (30 fps) | Contact the code can rely on |
| --- | --- | --- | --- | --- |
| 1 Grab | `BL_Arrest_Grab_Officer` | `BL_Arrest_Grab_Suspect` | 30 | at frame 30: officer right hand on the suspect's right forearm, officer left hand on the suspect's right hand |
| 2 Takedown | `BL_Arrest_Takedown_Officer` | `BL_Arrest_Takedown_Suspect` | 45 | both grips held; both end kneeling |
| 3 Cuff | `BL_Arrest_Cuff_Officer` | `BL_Arrest_Cuff_Suspect` | 60 | officer left hand at the suspect's wrists. Show the cuffs prop from frame 30 (bone `RightHand` of the suspect) |
| 3b Wait cuffed | - | `BL_Arrest_KneelCuffed_Suspect` (loop) | 60 | the suspect waits kneeling if the officer leaves |
| 4 Stand | `BL_Arrest_Stand_Officer` | `BL_Arrest_Stand_Suspect` | 54 | both grips held; both end standing in the escort hold |
| 5 Escort | `BL_Arrest_Escort_Officer` (loop) | `BL_Arrest_Escort_Suspect` (loop) | 36 | walk at 0.8 m/s. Move both roots together at 0.8 m/s along the path, or scale the clip speed by speed / 0.8 |
| 6 Van | `BL_Arrest_Van_Officer` | `BL_Arrest_Van_Suspect` | 72 | officer left hand on the suspect's head at frames 6-14. The suspect steps up and in |
| Custody | - | `BL_Cell_Sit` (loop) | 60 | seat 0.45 m, root 0.10 m behind the bench's front edge |

**Van step placement:**
- Stand the pair facing the open rear doors, with the suspect's root 0.40 m from the rear edge. This is
  `PoliceVan` `Door_Rear*`, floor 0.58 m.
- The suspect clip carries the body 1.0 m forward and 0.58 m up. At the end, either hide the suspect, or set the
  root to the body and parent it to the van.
- The officer clip stays in place.

**Chain timing:** 1.0 + 1.5 + 2.0 + 1.8 s puts the suspect cuffed and standing 6.3 s after the grab. The escort
then loops until the van, and the van step takes 2.4 s.

**Review images**, all in `Artifacts/NewCity/Art/characters_wp6b/`:
- `arrest_storyboard_chain.png`: steps 1-4 from the front-right, behind-left and top.
- `arrest_storyboard_more.png`: escort, van, cuffed kneel and cell sit.
- `arrest_contacts_closeup.png`: the hands at each contact frame.
- `unity_arrest_chain.png` and `unity_arrest_more.png`: the same steps retargeted in Unity on Police_Foot and Brian.

## 6. Code changes for the Unity lane

The models lane did not change any code.

1. **`AgentAnimController` random picks.** Remove `Choose(...)` for strikes, falls, cheers and downtime, and
   remove the `Random.value < .65f` Police Run pick. Replace them with the event rules in section 5.5: a combo
   counter, hit zone and direction, and one event, one clip.
2. **Task-to-clip tables.** `MixamoRolePipeline.cs:168` and `NewCharacterPipeline.cs:164`: Task Treat and Task
   Pickup point at the wrong clips. Use section 5.5.
3. **`AC_Fan` and `AC_Police`.** Add the MX, BL and PA states as triggers with the same names (the WP6 pattern).
   Add an upper-body avatar mask layer for O8 and H6. In the riot Loco blend, replace Walk with MX_Shield_Walk.
4. **Clip imports.** Already set in the metas: Humanoid, `mixamo.com` take, rotation baked based on the body
   orientation, Y and XZ baked based on the original. The exceptions are MX_Car_Enter and MX_Car_Exit, where the
   body travels 1.9 m (Car_Exit ends 1.96 m to the side, turned 90°): place the GameObject at `Point_ExitSide`
   and snap it to the body at the end of the clip.
   - **Foot IK.** Leave Foot IK off on the PA states. The PA clips are key poses without IK goals; with Foot IK on,
     their feet lift by up to 0.58 m.
   - **Kneel and sit poses (fixed, 20 Dec).** Suspect Kneel Cuffed and Suspect Bench Sit are replaced by
     `BL_Arrest_KneelCuffed_Suspect` and `BL_Cell_Sit`.
     - **Tick Foot IK on their states, on every `BL_Arrest_*` state, and on MX_Kneel_Idle.** The BL metas already
       have Y "Based Upon: Feet".
     - Measured in the isolated check, lowest vertex on WP6b Brian / WP6 Fan_Home_A, without the fix then with it:

       | Clip | Without | With |
       | --- | --- | --- |
       | MX_Kneel_Idle | -0.11 / -0.09 | -0.01 / -0.02 |
       | KneelCuffed | -0.11 / -0.06 | 0.00 / -0.01 |
       | Cell_Sit | -0.04 / -0.02 | -0.01 / -0.01 |

     - MX_Kneel_Down still ends 0.06-0.07 m low on Brian in every set-up (section 8).
   - **The four sinking PA clips** (Police Takedown, Police Cuff, Police Lift Up, Suspect Into Car) are no longer in
     the clip map. The paired BL clips of section 5.6 replace them, together with the layered work-arounds above.
5. **Characters.** Make prefabs with one LODGroup each, using the WP6 `EnsureLods` rule. Set kit materials by
   role (section 3).

## 7. Isolated check (HCVerify, Unity 6000.0.80f1, batch mode)

**Method** (`Tools/Blender/NewCity/characters_wp6b/HCVerifyWP6b.cs.txt`):
- The WP6b folder, WP6 `Fan_Home_A` and 16 PA clips were copied into HCVerify, then imported with the project's
  postprocessor.
- Every clip was sampled with a PlayableGraph at 0 %, 45 % and 100 % on **two rigs**: WP6b_Brian (Mixamo) and WP6
  Fan_Home_A (Quaternius).
- Each sample logs the lowest and highest skinned vertex, the body facing and the body travel. A clip passes if the
  lowest vertex is between -0.16 m and 0.3 m and the body faces forward at the start.

**Result: 181 ok, 10 FAIL** (`Artifacts/NewCity/Art/characters_wp6b/unity_import_check.txt`).

**Characters (7 of 7 ok):**
- Each has a valid Humanoid avatar, 52 bones and 3 LOD renderers.
- The import postprocessor gives each one a LODGroup at 0.25 / 0.125 / 0.01.
- Tris are as in section 3. Heights are 1.75-1.82 m.
- Each has one `HooliganCity/Lit` material per kit. Every kit texture is 1024, with 512 on Android and iOS.

**WP6b clips (25 of 25 import ok):**
- Each is Humanoid with a valid avatar, one take with the right name, the right loop flag and no mesh.
- They face forward and stand on the ground on both rigs, with the lowest vertex between -0.09 m and 0.0 m when standing.
- **One run found a real fault, now fixed:** with root rotation "based on Original", every MX clip faced 180°
  backwards on both rigs. The metas now use the body orientation, and the fix is also in `wp6b_clips.py`.

**The 10 FAILs** are real findings, not hidden by the checker:

| Clip | Rigs | Finding |
| --- | --- | --- |
| MX_Tackle | 2 | Mid-dive a hand reaches 0.16-0.17 m under the ground. Minor at the RTS camera; left as it is |
| PA Police Takedown, Police Cuff, Police Lift Up, Suspect Into Car | 4 × 2 | The kneeling and ducking key poses sink 0.11-0.27 m on both new rigs. Since 20 Dec they are not used: the paired BL clips replace them (section 5.6) |

**Reused PA clips that pass on both rigs:** Desk Write, Grab Arm, Escort Walk, Seat Suspect, Radio, Push Back,
Seized, Kneel Cuffed, Cuffed Stand, Cuffed Walk, Shove and Bench Sit.

**Renders**, all in `Artifacts/NewCity/Art/characters_wp6b/`:

| File | What it shows |
| --- | --- |
| `unity_lineup_close.png` | 12 fan kits, police foot, handler, riot, and WP6 Fan_Home_A for scale |
| `unity_crowd_mid.png` | A home crowd against a rival crowd, split by a riot shield line, with foot officers and a handler |
| `unity_crowd_game.png` | The same scene from the 60 m game camera |
| `unity_clip_sheet.png` | Every clip at 45 % on both rigs, with labels |
| `review_sheet.png` | police_ref_2 and police_ref_3 beside the renders |

Blender renders: `blender_lineup_close.png`, `blender_lineup_rts.png`, `blender_heads.png`, `clips_contact.png`,
`dupes_*.png`.

**What the renders show:**
- At game and mid distance the kits read like the refs: red home, blue rival, hi-vis police, riot shields.
- In the isolated test scene the ground is a plain grey material.

**Not checked:**
- The main project, its controllers and in-game play. The Unity lane wires those.
- Any device.

**HCVerify upkeep:**
- `Library/PackageCache` had been emptied again (only the `package.json` files were left). URP and the other
  built-in packages were refilled from the editor's `BuiltInPackages`.
- burst, collections, mathematics, collab-proxy, searcher, services.core, timeline, ugui and the test frameworks
  were copied from the main project's `Library/PackageCache`. This was read only; the main editor was not touched.

### 7.1 Arrest package check (20 Dec, `HCVerifyArrest.cs.txt`)

**Method:**
- The 14 BL clips, the Steward kit, WP6b_Police_Mounted, and WP6 `Police_Horse`, `Police_Mounted`, `Steward` and
  `HM_Anims` were copied into HCVerify. The main editor was not opened.
- For the variant test, each probed clip got a duplicate import with Y "Based Upon: Feet". Each clip was then
  sampled at 0/25/50/75/100 % in four set-ups: Y based on Original or Feet, each with Foot IK off and on.
- Rigs: officer clips on WP6b Police_Foot and WP6 Fan_Home_A; suspect clips on WP6b Brian and WP6 Fan_Home_A.
- Pair contacts: the suspect at the origin, the officer snapped by the pair offset. The distance between the named
  bones was compared with Blender for three pairs: Police_Foot + Brian, Police_Riot + Josh, Police_Foot + Fan_Home_A.

**Result: 4 FAIL**, in `Artifacts/NewCity/Art/characters_wp6b/unity_arrest_check.txt`.
- **Imports: 14 of 14 ok.**
  - Each is Humanoid with a valid avatar and no mesh.
  - Each has one take named after the clip (the FBX take is now named after the clip, not "Scene").
  - Frames are 30/45/60/54/36/72/60/60, and the loop flags are right. Every clip faces forward at 0 %.
- **Grounding** (worst lowest vertex over both rigs and all five samples):

  | Clip | Original Y, Foot IK off | Feet Y, Foot IK on (shipped) |
  | --- | --- | --- |
  | Cuff officer / suspect | 0.12 / 0.11 | 0.01 / 0.01 |
  | KneelCuffed | 0.11 | 0.01 |
  | Stand officer / suspect | 0.12 / 0.14 | 0.01 / 0.04 |
  | Takedown officer / suspect | 0.13 / 0.15 | 0.04 / 0.05 |
  | Grab, Escort, Van, Cell_Sit | 0.01-0.06 | 0.01-0.03 |
  | MX_Kneel_Idle | 0.11 | 0.02 |

  - The van suspect reaches the 0.58 m van floor by 50 %.
  - **FAIL 1:** MX_Kneel_Down ends 0.06-0.07 m low on Brian in every set-up. It is used only for O27 / Task Treat.
- **Pair contacts** (Unity minus Blender, in m):
  - The arm grip (officer RightHand to suspect RightForeArm) is within -0.02 to +0.03 on the WP6b pairs, and
    -0.05 to 0.00 on Fan_Home_A.
  - The hand on the head (Van, frame 10) is +0.016 / +0.029 on the WP6b pairs and -0.015 on Fan_Home_A.
  - The cuffs grip (officer LeftHand to suspect RightHand) is the weak point:

    | Step | Police_Foot + Brian | Police_Riot + Josh | Police_Foot + Fan_Home_A | Check |
    | --- | --- | --- | --- | --- |
    | Grab | 0.00 | -0.01 | +0.03 | ok |
    | Takedown | +0.02 | +0.03 | +0.07 | ok |
    | Cuff | +0.074 | +0.076 | +0.124 | **FAIL 2** |
    | Stand | +0.055 | +0.054 | +0.103 | **FAIL 3** |
    | Escort | +0.050 | +0.051 | +0.102 | **FAIL 4** |

  - These 3 FAILs fail the 0.08 m rule only on the WP6 Quaternius suspect. On the WP6b pairs the cuffs hand is
    0.05-0.08 m wider than in Blender: a visible gap close up, but not at the RTS camera. The fix is the left-hand
    IK pass in section 5.6.
- **Steward and mounted rider: all ok.**
  - WP6b_Police_Mounted: valid avatar, 52 bones, 7000 / 3000 / 999 tris, 1.78 m, one HC_Lit material, texture 1024
    (512 on mobile).
  - Brian Steward: HC_Lit, 1024 / 512, with 15 % of the atlas orange (the polo).
  - On the WP6 horse's `Point_RiderSeat` with WP6 `Ride_Idle`, the hips are 0.61 m over the seat and 0.26 m behind
    it, against 0.59 m and 0.30 m for the WP6 rider. The rider sits like the WP6 rider.

**Renders**, in the same folder:

| File | What it shows |
| --- | --- |
| `unity_arrest_chain.png` | Grab, takedown, cuff and stand on Police_Foot (Patrol) and Brian (Home) |
| `unity_arrest_more.png` | Escort, van and cell sit. The KneelCuffed panel shows a T-pose: a file-name bug in the check's render list, fixed in the script copy. The clip itself imports and grounds (above); the Blender storyboard shows it |
| `unity_steward_mounted.png`, `unity_mounted_close.png` | Both riders on the horse, and both stewards |

**Not checked:**
- The main project, the controllers and Play mode. Foot IK on a state and the IK pass are for the Unity lane.
- The shipped metas were changed to Feet Y after the run. They match the tested Feet variant setting for setting,
  but they were not re-imported.
- Any device.

## 8. Gaps

- **Mounted rider and steward:** built on 20 Dec (WP6b_Police_Mounted, Brian Steward). The horse stays WP6.
- **Not authored yet:**
  - `Horse_SideStep` (H4): the code strafes the horse with `Horse_WalkSlow` until it exists.
  - The PA arrest pairs need no calibration any more: the BL arrest chain (section 5.6) carries its own pair offset.
  - The cuffs grip needs a left-hand IK pass in code (section 5.6). The models lane cannot fix it for every body.
- **PA clips** are the old project's generated key poses. They are Humanoid and retarget onto both rigs, but they
  are simpler than Mixamo motion capture. They are the only arrest, cuff, radio and desk clips in the project.
  - Their four kneel and duck poses sink 0.11-0.27 m. They are no longer used: section 5.6 replaces the arrest,
    cuff, kneel and bench clips.
  - The radio and desk poses stay PA.
- **MX_Tackle** puts a hand 0.16 m under the ground mid-dive.
- **MX_Kneel_Down** ends 0.06-0.07 m low on Brian (O27 Treat). It is minor at the RTS camera.
- **Old city characters** (James, Shanon, Ninja, Olivia) are not rebuilt yet (section 3).
- **No Android or iOS device test.** This is an editor batch check only.
