---
name: hooligan-manager-authority
description: "11 Dec 2026 the user made Claude the manager (senior level designer + producer) of the new-city rebuild and the rest of M3; decide, split into sessions, log everything in md"
metadata:
  node_type: memory
  type: feedback
  originSessionId: eb078194-f64e-490d-9bd0-42d4862a278d
  modified: 2026-12-11T16:25:00.364Z
---

11 Dec 2026 the user said: act as a senior (15+ yr) level designer and game producer, own the decisions, "jb zaroorat pare new session bana liya karo, tum manager ho hr cheez manage karo", and "sb cheezen md files me daal lo".

Scope given that day, in order:
1. New city scene from scratch in Unity (old city is not understood or controlled). AAA-like quality aimed at higher-end mobile with no lag: reference-image roads/houses/buildings, baked lighting, URP post. Named areas, one area loaded at a time. NO bridge. Stadium, shops, restaurants, beach, railway placed by us. Camera angle/height/FOV to match the 09 Dec references. Blender for missing models, free downloads allowed, Mixamo/Blender animations, police horses.
2. Move Hooligan mode to the new city. Do not port the old Police mode; build the client's team-based commander Police mode there.
3. Remake the 3D world buttons/labels like the references (HUD is mostly fine).
4. Then the rest of M3: PlayFab, economy, IAP, ads with AppLovin MAX. ON HOLD (11 Dec): new city like the references comes first.

Mobile rule (12 Dec): optimisation is critical with no visible quality loss; check LODs, atlases, bones, impostors, per-area budgets every pass (recorded in New_City/Production_Plan.md).

Usage rule: Pro plan. At most 2 sessions at once. Never git push (developer pushes manually); local commits only. 12 Dec: developer wants work to continue past 80% and resume after every limit reset (recurring check every 2 h).

**Why:** the user is leaving the work to Claude and wants a manager, not a step-by-step assistant.

**How to apply:** make design calls and record them with the reason in `Docs/Recovery/New_City/` and Implementation_Status.md; start sessions for independent work packages (e.g. Blender asset batches, SDK wiring) without asking. Prohibited/permission rules still apply (downloads outside approved sources, real keys, store accounts). Related: [[hooligan-log-changes-verify-playmode]], [[hooligan-client-words-drive-design]], [[hooligan-project-bible]].
