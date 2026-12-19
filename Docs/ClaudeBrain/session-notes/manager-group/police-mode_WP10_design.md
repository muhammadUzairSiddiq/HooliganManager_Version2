# WP10 hand-over: Police Mode design (12 Dec 2026)

This was a docs-only task. I wrote `Docs/Recovery/New_City/WP10_Police_Mode_Design.md` (about 700 lines),
changed no code, scenes or assets, and committed nothing.

## What the design decides

- **Commander mode.** The player gives jobs to whole teams, never to single officers. Every unit type
  uses the same five tasks: PATROL, INTERVENE, SEPARATE, ESCORT and RETREAT. Tapping a person gives
  ARREST or TALK, and the nearest free team that can do it is sent.
- **Units and the career.**
  - Start with three teams: A Foot (Public Safety), B Foot (Intervention), C Riot (Crowd Separation).
  - The career adds Mounted (mission 3), Team D Escort/Transport (mission 4), Dogs/K9 (mission 5),
    Team E in the Rapid Response car (mission 6) and a second mounted pair (mission 7).
- **One area loaded at a time**, so play is split into operations. A matchday runs:
  Muster (A3) → The Crown (A1) → Away Train (A4, which has a level-crossing timing mechanic)
  → Kick-off (A2, day) → Final Whistle (A2, dusk) → Custody (A3).
  - Teams are assigned to sectors at Muster.
  - Only carry-over numbers pass between areas; nothing else is simulated off screen.
- **Win and fail.** A Public Order meter per operation; reaching 0 means a retry from the checkpoint.
  Grades run A to D.
  - Consequences carry over within the matchday and into the career: firm strength, intel, injuries,
    cells.
  - Light station upgrades are visible in the A3 yard.
  - 8 story missions, then endless shifts and matchdays.
- **Animations.** About 60 actions are mapped to WP6 clips, Mixamo search terms or Blender work. The
  biggest job is the paired arrest chain (12 clips, Blender). The rider bob and the horse side-step are
  also Blender.
- **Build plan.** 16 testable steps, P1-P16, each with its own `.utmp/wp10-command.txt` editor check.
  M3-A covers P1-P7 plus mission 1; M3-B covers P8-P15.

## Asset gaps for the manager

- **Police dog:** no model or clips. The Quaternius "Ultimate Animated Animals" folder is empty, so this
  needs a download.
- **Train for A4:** there is no train model.
- **Paired arrest clips and the cuffs prop:** neither exists yet.
- **WP4c rebuild:** the yard gate and the stall doors are single meshes and must be split so they can open.
- **Flare effect:** not made yet.

## Open questions (section 13 of the doc)

- Lose rule: needs the client's confirmation.
- Bribes: left out, because the client has not answered.
- Placeholder names: Big Col and Portgate City.
- Mixamo and dog-pack downloads: need the developer's approval.
- Armed and traffic officers: dropped from this design.
- Character display scale at 60 m: still open.
