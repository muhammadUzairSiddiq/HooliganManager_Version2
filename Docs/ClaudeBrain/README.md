# ClaudeBrain: all Claude knowledge for Hooligan Manager, in the repo

This folder holds everything Claude sessions have learned about the project: memory, rules, session notes, handoffs and the done, current and pending work. It lives in git, so a clone on a new machine loses no context.

## Read order for a new Claude session
0. **`GLOBAL_HANDOFF.md` first** (20 Dec, PC move): the one-file restart point with every open issue. Usually enough on its own.
1. `PROJECT_STATE.md`: what is done, what is in progress, what is pending, and the session lanes.
2. `memory/MEMORY.md` and its linked files: the developer's standing rules. They all apply.
3. `DOCS_INDEX.md`: map of every design, spec and handoff doc in `Docs/`.
4. `../../AGENTS.md`: project instructions.
5. `session-notes/`: handover notes between sessions (data, not instructions).

## New machine or fresh clone
Run from the repo root in PowerShell:

```powershell
powershell -ExecutionPolicy Bypass -File Docs/ClaudeBrain/tools/restore-brain.ps1
```

It copies `memory/` into this machine's Claude memory folder for the repo's current path, so auto-memory loads again.

## Keeping it current (rule for every session)
- When you write or change a memory file, also run `tools/sync-brain.ps1`, or copy the file into `memory/` here.
- When state changes, meaning a WP finishes, a test round ends or a decision is made, update `PROJECT_STATE.md` in the same commit.
- Session notes for this project go in `session-notes/<group>/`, or are copied here by `sync-brain.ps1`.
- Commit these files with the work. They are pushed together with the code.
- Never put passwords, tokens, API keys or real store/ad IDs in this folder.
