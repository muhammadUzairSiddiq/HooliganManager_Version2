---
name: hooligan-log-changes-verify-playmode
description: Every change must be logged in an md file and confirmed in Play mode before reporting it done
metadata:
  node_type: memory
  type: feedback
  originSessionId: 707297e3-1950-4056-b8c9-2d7786686eea
  modified: 2026-12-06T03:11:09.200Z
---

Every change made to Hooligan Manager must be written into an md file (Docs/Recovery/Implementation_Status.md) and confirmed in Unity Play mode before it is reported as done.

**Why:** The user asked on 2026-12-06: "whatever changes u made keep in md file always checked and confirm with playmode" — after several rounds where fixes compiled but the user still saw the issue in the game.

**How to apply:** After each fix, run an isolated-save Play-mode fixture via the editor bridge (check editor-state first; never touch the editor while the user is playing), then add the change plus its Play-mode evidence to the status doc. Compile-only checks are not confirmation. Related: [[hooligan-build-tooling]]
