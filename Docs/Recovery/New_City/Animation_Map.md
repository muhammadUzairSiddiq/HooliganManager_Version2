# Animation map: role, state, clip (animation audit, 24 Dec 2026)

Top priority from the developer: character animation must look right. This is the full map of what each WP6b role plays, from the
generator (`NewCityCharacterSetup.cs`), the controllers (`AC_Fan`, `AC_Police`, `AC_Rider`, `AC_Horse`) and the drivers
(`AgentAnimController` for Hooligan mode, `PoliceBody` for Police mode, both using `GaitBlend`).
Status of the 24 Dec changes: **compiled, not yet played**. The controller rebuild (`NewCityCharacterSetup.BuildControllersAndPrefabs`) and the
`anim-shots` command (section 6) are for unity-lane in the final round. Nothing here is device-validated.

## 1. Findings

| # | Finding | Evidence | Fix (24 Dec) |
| --- | --- | --- | --- |
| 1 | The Locomotion tree is already the plain Mixamo clips: Idles 0, `MX_Walk` 1.4, `MX_Run` 3.5 and 6. `MX_Carry_Walk` is only the `Carrying` bool state (SEPARATE barrier carry). The old Blender `Walk` (read as a carry) is gone from AC_Fan and AC_Police | `AC_Fan.controller` Locomotion children = `MX_Walk.fbx`, `MX_Run.fbx` guids | none needed; the table below keeps it checkable |
| 2 | **A moving body played an idle-walk mix.** Hooligan mode sent `Speed = max(metres, 0.9)` (64 % walk, 36 % idle: arms hang, feet half-step). Police mode sent the raw NavMesh velocity (0.3 m/s = 20 % walk, 80 % idle: a tread in place) | `AgentAnimController.Tick`, `PoliceBody.Update` before the change | both drivers now use `GaitBlend`: a moving body is 100 % walk or 100 % run, idle only when it stands |
| 3 | **Foot sliding.** The Animator ran at rate 1 whatever the speed (Police), so a 0.8 m/s walk skated at 1.4 m/s clip speed | same | `GaitBlend.Rate` = real speed / authored speed (walk 0.55 to 1.45, run 0.75 to 1.45); the rate rides the Locomotion state only, every action keeps its own rate |
| 4 | Walk to run was a linear 1.4 to 3.5 blend of two different cadences (mushy legs between 2 and 3 m/s) | tree thresholds | pure walk up to 2.1 m/s, pure run from 2.9 m/s, a smoothstep blend between |
| 5 | Idle to walk and back popped (Speed jumped) | `SetFloat` without damping | `SetFloat(Speed, value, 0.09 s damping)`; hysteresis on the idle threshold (leave idle above 0.30 m/s, return below 0.15) so a hovering speed does not flicker |
| 6 | Hooligan fights played the **Blender** `Punch_Jab/Cross/Hook`, `Hit_Chest/Head`, `Cheer`, `Celebrate` (the same retarget family that read as a carry). The clip map 5.5 names the **Mixamo** set | `AC_Fan` states come from `HM_Anims.fbx` | `AC_Fan` now also carries `Punching, Cross Punch, Mma Kick, Hit To Body, Head Hit, Cheering, Clapping, Standing Fist Pump, Victory, Rallying, Bouncing Fight Idle` (Floreswa `male03_2@*.fbx`, Humanoid). `AgentAnimController` prefers them when present: combo Punching, Cross Punch (Punch Combo and Rib Hit are not in the project, so the combo is 2 long and the rib zone plays Hit To Body), finisher Mma Kick, reactions by zone, goal cheer = Cheering, win = Victory, Task Chant = Rallying, in a fight = Bouncing Fight Idle. Without a controller rebuild the Blender clips stay (fallback, unchanged) |
| 7 | Turn in place has no authored clip (no Mixamo turn clips in WP6b) | `Mixamo_Download_List.md` | Police mode fallback (24 Dec): a standing human turning more than 60 degrees via `PoliceBody.Face` steps round at 360 degrees per second while the walk plays at rate 0.45 (`GaitBlend.TurnRate`); smaller turns and teleports snap. Hooligan mode still turns on the NavMesh angular speed. Swap to Mixamo Left/Right Turn 90 when downloaded |
| 8 | Left-hand IK on arrest reported 0 samples earlier | `PoliceBody.PairHandIK` counts a sample only while the applied weight is above 0.95, and the weight is also scaled by the reach ramp (full only within 95 % of the arm) | not changed blind. `anim-shots` does not cover the arrest chain; wp10 still reports `HandGapSamples` and `HandIKWeight` peak. If samples stay 0, the reach ramp (not the target) is the cause and its start should be moved to 100 % of the arm |

## 2. Locomotion (all humans)

| Role | Prefab | Controller | Idle (Speed 0) | Walk | Run |
| --- | --- | --- | --- | --- | --- |
| Hooligan crew (Home kit) | `WP6b_Remy/Brian/Josh/Megan_Home` | AC_Fan | `Idles` tree: Idle (IdleStyle 0), Idle_Talk, Idle_FoldArms, Idle_Phone, Idle_No, Crouch_Idle, Sit_Idle | `MX_Walk` (Mixamo Walking) | `MX_Run` (Mixamo Running); sprint also `MX_Run` |
| Rival firm (Rival kit) | `WP6b_*_Rival` | AC_Fan | as above | `MX_Walk` | `MX_Run`; the chase jog is the same clip at a lower rate |
| Friendly fans and civilians | `WP6b_*_Neutral`, `_Home` | AC_Fan | as above | `MX_Walk` | `MX_Run` |
| Stewards | `WP6b_Brian_Steward` | AC_Police | Idle, Idle_FoldArms, Idle_Talk, Idle_Phone | `MX_Walk` | `MX_Run` |
| Police foot | `WP6b_Police_Foot` | AC_Police | as above | `MX_Walk` | `MX_Run` (charge) |
| Police riot | `WP6b_Police_Riot` | AC_Police | `Shield` bool: `Shield_Idle` | `MX_Shield_Walk` (only while the shield is raised; otherwise `MX_Walk`) | `MX_Run` |
| Police handler | `WP6b_Police_Handler` | AC_Police | as foot | `MX_Walk`; with the dog: `PA_PoliceEscortWalk` (`Escorting` bool, lead arm) | `MX_Run` |
| Police mounted | `Police_Horse_Mounted` | AC_Horse (horse) + AC_Rider | `Horse_Idle` + `Ride_Idle` | `Horse_WalkSlow` 0.8, `Horse_Walk` 1.7 | `Horse_Gallop` 6; rider `Ride_Idle` rate 0.7 to 1.9 with the gait |

Gait rule (`GaitBlend`): standing below 0.15 m/s; moving above 0.30 m/s; Speed value 1.4 up to 2.1 m/s, 3.5 from 2.9 m/s; rate = speed / 1.4 or / 3.5.
The carry, shield, injured and cuffed variants (`MX_Carry_Walk`, `MX_Shield_Walk`, `MX_Injured_Walk`, `PA_SuspectCuffedWalk`) play only while their bool is set.

## 3. Hooligan mode (AC_Fan, `AgentAnimController`)

| State | Clip | Trigger |
| --- | --- | --- |
| Fight stance | `Bouncing Fight Idle` (Mixamo) | in a fight, not striking |
| Strike 1, 2 | `Punching`, `Cross Punch` (Mixamo, in combo order, no random pick); fallback `Punch_Jab`, `Punch_Cross`, `Punch_Hook` (Blender) | combo counter |
| Finisher | `Mma Kick` | target below 20 % health |
| Hit by zone | `Head Hit` (head), `Hit To Body` (body and ribs); fallback `Hit_Head`, `Hit_Chest` | zone of the blow |
| Heavy hit | `Hit_Knockback` | strong blow |
| Fall | `Fall`, then `MX_Writhe_Ground` until `GetUp` | death or knock-down |
| Get up | `GetUp` | trigger |
| Task Chant | `Rallying` (loop); fallback `Chant` | Chant task |
| Goal / task done / raid repelled | `Cheering` (event one-shot); fallback `Cheer` | event |
| Match won / push held | `Victory`; fallback `Celebrate` | event |
| Lost | `MX_Defeated` | event |
| Rival in range | `MX_Taunt` | event |
| Beaten group, RETREAT order | `MX_Run_LookBack` (rate follows the speed) | event or order |
| Stopped by police | `BL_Surrender` | held by police |
| Pub | `MX_Drink` | idle at the pub |
| Task Talk | `MX_Talk` | task |
| Task Watch | `MX_Look_Around` | task |
| Task Treat | `MX_Kneel_Down` then `MX_Kneel_Idle` | task |
| Task Pickup | `MX_Pick_Up` (2x) | task |
| Throw | `MX_Throw_Object` | event |
| Dismiss | `MX_Dismiss` | calm down |

## 4. Police mode (AC_Fan suspects and crowd, AC_Police officers)

| Role | State (bool / trigger) | Clip |
| --- | --- | --- |
| Officer | Shield (bool) | `Shield_Idle` / `MX_Shield_Walk`; `Shield_Bash`, `Shield_Charge` from it |
| Officer | Pushing (bool) | `Push` |
| Officer | Arresting (bool) | `Arrest_Kneel` |
| Officer | Baton_Strike / Baton_Swing / Point / Interact / Punch_Jab (triggers) | the same-named WP6 clips |
| Officer | Hit_Chest / Hit_Head / Hit_Knockback, Fall, GetUp | WP6 reactions, `MX_Writhe_Ground` after the fall |
| Officer | PA_PoliceGrabArm, MX_Tackle, PA_PoliceCalmPalms, MX_Wave, PA_PolicePushBack, PA_PoliceSeatSuspect, MX_Salute, MX_Car_Enter, MX_Car_Exit, MX_Look_Around (triggers) | one clip each, back to Locomotion |
| Officer | MX_Pick_Up, MX_Put_Down (triggers, 2x) | carry a barrier |
| Officer | Kneeling (bool) | `MX_Kneel_Down` then `MX_Kneel_Idle` |
| Officer | Talking (bool) | `MX_Talk` |
| Officer | Carrying (bool) | `MX_Carry_Walk` (only while carrying a barrier) |
| Officer | Escorting (bool) | `PA_PoliceEscortWalk` |
| Officer | Injured (bool) | `MX_Injured_Idle` / `MX_Injured_Walk` |
| Officer (upper layer) | PA_PoliceTakedown, PA_PoliceCuff, PA_PoliceLiftUp, PA_PoliceRadio (triggers), PA_PoliceLineStance (Herding bool) | over the Mixamo legs |
| Officer, paired | Arrest_Grab, Takedown, Kneel (cuff), Cuff, Stand, Escort, Van | `BL_Arrest_*_Officer` |
| Suspect / fan | Cuffed (bool) | `PA_SuspectCuffedStand` / `PA_SuspectCuffedWalk` |
| Suspect / fan | CuffedKneel, Benched, Surrender, Kneeling | `BL_Arrest_KneelCuffed_Suspect`, `BL_Cell_Sit`, `BL_Surrender`, `MX_Kneel_*` |
| Suspect / fan | Pushing, Chanting | `Push`, `Chant` (Blender) |
| Suspect / fan | Cheer, Celebrate, Throw, Point, Punch_*, Hit_* (triggers) | WP6 clips |
| Suspect / fan | PA_SuspectSeized, MX_Taunt, MX_Throw_Object, MX_Dismiss, MX_Defeated, MX_Wave, MX_Look_Around, MX_Pick_Up (triggers) | one clip each |
| Suspect / fan | Talking, Drinking, Dragging, Fleeing, BackingOff, Injured (bools) | `MX_Talk`, `MX_Drink`, `MX_Pull_Heavy`, `MX_Run_LookBack`, `MX_Walk_Back`, `MX_Injured_*` |
| Suspect / fan, paired | Arrest_* | `BL_Arrest_*_Suspect` |
| Mounted officer | Point | `Point` (AC_Rider) |
| Horse | Horse_Jump | trigger |

## 5. Rules kept

- No random clip pick anywhere in locomotion or fights; every action has its own trigger, bool or event.
- Crossfades: walk 0.16 s, run 0.14 s, idle 0.18 s (all inside 0.15 to 0.25 s), blend damping 0.09 s, actions 0.12 to 0.2 s.
- A clip missing from the controller is never played (`Has` guard), so a state can fall back but never shows a bind-pose T.
- The Blender HM clips remain only as fallbacks and for the clips that have no Mixamo equivalent (Throw, Point, Push, Chant, Fall, GetUp).

## 6. Final-round evidence: `anim-shots`

Bridge command `anim-shots` (unity-lane). Run **after** `NewCityCharacterSetup.BuildControllersAndPrefabs` has been rebuilt once (menu or `build`
step that regenerates the controllers), otherwise the Mixamo fight set is absent and the Blender fallback is filmed (the report says so by its tile list).
Output `Artifacts/NewCity/Anims/anim-shots.txt` and one `anim-<role>.png` contact sheet per role (hooligan-crew, rival, fan-home, civilian, steward,
police-foot, police-riot, police-handler, police-mounted). Tile 1 idle, 2 walk 1.4 m/s, 3 run 3.5 m/s, then every trigger, bool and fight state the controller has;
the txt lists the tile order. Measured and judged: planted-foot slide (limits 0.30 m/s walk, 0.45 m/s run) and T-pose frames (must be 0).
