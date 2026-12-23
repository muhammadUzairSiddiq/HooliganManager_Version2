---
name: hooligan-simple-start-progression
description: "23 Dec developer decision - game must start simple (basic tasks, few buttons) and unlock features level by level in both modes"
metadata:
  node_type: memory
  type: project
  originSessionId: 3a4737e6-7f01-42f9-b23e-561d088191e9
  modified: 2026-12-23T15:51:10.351Z
---

23 Dec 2026, developer after playing: gameplay feels "too much, messy, a new user won't understand". Decision: basic tasks first so controls and story are clear, then slowly more advanced, with progress growing over time. Applies to Hooligan AND Police.

Plan given to the lanes:
- `PlayerProgression` is owned by ui-crowd-lane. It tracks a level per mode, `IsUnlocked`, and `UnlockAll` for playtests. Old saves stay fully unlocked.
- Each level has one objective, lasts 1-3 min and teaches one new thing. Locked systems do not run in the background.
- The HUD starts nearly empty and grows with unlocks: a tile flies in, plus one coach line, and no popup. Only one message is shown at a time.
- The Police start is the A1 First Shift with one team, not the A3 protest with 5 teams. The A3 protest comes at L7.

**Why:** the client likes simple things, fewer popups, and learning through action ([[hooligan-client-words-drive-design]]). The developer judged the current build overwhelming.

**How to apply:** check every new feature for which level unlocks it. Never show locked UI greyed out; hide it. Keep the existing A1-A4 scenarios and tests working with UnlockAll.
