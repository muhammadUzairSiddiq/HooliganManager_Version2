---
name: hooligan-project-bible
description: "Hooligan Manager vision, client direction, reference game and milestone scope live in Assets/HOOLIGAN.md — read it first; M2 approved, M3 now"
metadata:
  node_type: memory
  type: project
  originSessionId: 179f4da1-acc0-4a56-b7e7-2a5f6d9f567b
  modified: 2026-12-11T16:04:50.637Z
---

User is the developer (Uzair) building Hooligan Manager (Unity 6000.0.80f1 mobile landscape RTS) for a client (O Kilic). Reference game: Hooligans: Storm Over Europe (2002 PC RTS), adapted to touch. Matchday is the backbone.

On 2026-12-08 the user reported that the client approved M2 and released payment. Current work is **Milestone 3**: playable Police Mode, PlayFab/cloud save, ads/rewarded ads and IAP. The checklist is in `Docs/Milestone-03-checklist.md`. Existing Police/ads/IAP code from the Nov 2026 expanded pass is not accepted; PlayFab is absent. M4 is polish, device QA and store delivery.

11 Dec 2026: user reported the client approved the M3 plan (funding OK); work starts with §0 M2 quality. Art reading in `Docs/Recovery/M3_Art_Direction.md`.

**Why:** the client repeatedly rejected cluttered UI, dummy RTS commands and long tutorials, and wants fewer features working very well. The same bar applies to M3.
**How to apply:**
- Read `Assets/HOOLIGAN.md` and the M3 checklist before work, and keep to the current milestone's scope.
- Blender props go through headless scripts in `Tools/Blender/` → `Assets/Resources/HooliganProps/`.

See [[hooligan-build-tooling]].
