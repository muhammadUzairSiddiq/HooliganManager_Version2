---
name: hooligan-tutorial-strict-lock
description: 25 Dec developer rule - while a tutorial step is on, only that step or Skip may react; idle/walk must look natural, outlines thin
metadata:
  type: feedback
---

While the tutorial is on, only the shown step works; everything else (orders, selection, camera, keys) is dead. The only other choice is Skip, visible all the time, and Skip must end the whole tutorial.
Also from the same day: idle and walk must be plain (no "carrying" pose), green/red character outlines thin and light, the rest of the atmosphere stays as it is.

**Why:** he saw the hand say "select all" while he could still tap the street and walk one lad there.
**How to apply:** every new raw-input path must ask `Wp15Ftue.BlocksTap` / `Locked`; test with real wrong taps (`tutorial-play`), not only UI hits. Send him a screenshot from inside the game, not only a sheet. See [[hooligan-log-changes-verify-playmode]], [[hooligan-simple-start-progression]].
