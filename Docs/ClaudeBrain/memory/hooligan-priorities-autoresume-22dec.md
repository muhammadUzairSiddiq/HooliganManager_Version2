---
name: hooligan-priorities-autoresume-22dec
description: 22 Dec developer direction - focus gameplay bugs + complete Police M3 + full Police tutorial; work must auto-resume after the 5-hour limit resets
metadata:
  node_type: memory
  type: project
  originSessionId: 3a4737e6-7f01-42f9-b23e-561d088191e9
  modified: 2026-12-22T18:35:48.703Z
---

On 22 Dec 2026 the developer said: get the game fully ready, manage everything yourself, keep md files updated, and when the 5-hour usage limit hits and resets, start work again automatically without him having to come back. UI is treated as mostly done (mockups approved), ads/IAP/shop are considered easy.

**Main focus now:** gameplay bugs, finishing the complete Police mode for M3, and a complete Police tutorial.

**Why:** he does not want to restart work by hand each time, and Police is the biggest open M3 deliverable.

**How to apply:**
- Scheduled task `hooligan-auto-resume` (every 3 h, Auto mode) reads the "## 22 Dec: new PC" lane list in `Docs/ClaudeBrain/PROJECT_STATE.md` and nudges idle/stalled lanes. Keep that lane list and its session ids current.
- Lane order for unity-lane: P0 loading -> integration round -> gameplay bugs (walls, old UI/characters, Away EXTRACT) -> Police (police-lane handover) -> new UI parts.
- 22 Dec ~23:30: the developer set the morning goal: client-ready, fully functional build (Police + Hooligan 100% in the new city, new UI with login/shop/IAP/ads/new loading, smooth optimized gameplay, only new characters, NEW tutorial UI in the WP15 style replacing the old one, hand-holding Police tutorial). Limit resets 02:00, 07:00, 12:00; the auto-resume task runs 02:05/07:05/12:05 and executes the NIGHT PLAN in PROJECT_STATE. Rule: all work first, then ONE big test-and-fix round; run more lanes in parallel when usage allows.
- 22 Dec night: the developer said "test nahi karo": no test suites while integrating; lanes only apply code, compile 0 errors, rebuild what is needed, commit. Testing only when he asks again.
- Police status 22 Dec (manager estimate): core loop done (team commander, one-tap arrest, escort, booking, shift grade), full M3 Police scope about 45-50%; police-lane writes the exact audit.
Related: [[hooligan-session-manager-22dec]], [[hooligan-police-full-rts-story]], [[hooligan-gameplay-focus]].
