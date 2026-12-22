---
name: hooligan-claudebrain-in-repo
description: "20 Dec developer rule: all Claude memory/notes/state live in Docs/ClaudeBrain in the repo, kept current and pushed"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 0860f333-5fa2-467b-b637-80934e26adbf
  modified: 2026-12-22T16:21:45.373Z
---

On 20 Dec the developer asked for all memory, skills, md context, and pending, current and done work in one folder in the Unity repo, uploaded to GitHub. All future changes go there too, so a new machine or a clone loses nothing.

**Why:** if the system changes or the project is cloned, not a single line of Claude's context may be lost.

**How to apply:**
- After writing or editing any memory or session note, run `Docs/ClaudeBrain/tools/sync-brain.ps1`.
- Update `Docs/ClaudeBrain/PROJECT_STATE.md` whenever state changes.
- Commit both with the work. They push with the code under [[hooligan-push-at-limit]].
- Add new session-note groups to `session-notes/map.txt`.
- On a fresh machine, run `tools/restore-brain.ps1`.
- No secrets in the folder.
- 22 Dec (new PC, repeated firmly): "not even a single thing out" — every md, doc, handoff, session note and state file goes inside the repo. Also copy anything written in a scratchpad or outside the repo into `Docs/ClaudeBrain/` before the turn ends. See [[hooligan-senior-producer-usage-22dec]].
