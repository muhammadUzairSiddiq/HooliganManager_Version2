---
name: hooligan-global-quality-gates
description: "22 Dec developer rule - before any work check realistic movement, pavement/road-only paths (no walls), stable optimization, and Police exactly per client chat + ref images"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 3a4737e6-7f01-42f9-b23e-561d088191e9
  modified: 2026-12-22T17:51:11.518Z
---

On 22 Dec 2026 the developer asked for a global rule, checked before all work: realistic character movement and gameplay; well optimized with stable draw calls and FPS; characters walk only on footpaths and roads and never pass through walls; Police mode built exactly as the client said, following the reference images.

**Why:** these are the recurring bugs he keeps seeing (walking through houses, heavy scenes, unrealistic movement) and Police must match the client's request to get M3 accepted.

**How to apply:**
- The full rule is section 6 "Global quality gates" in `Docs/ClaudeBrain/GLOBAL_HANDOFF.md`; every lane brief points to it.
- Treat any violation as a bug to fix before new features; re-run the nav-wall check after NavMesh/path changes and `perf-render` before/after heavy changes.
- Police: client words in `Docs/Recovery/Sources/Client_Messages_December_09.md` and images `Docs/Recovery/Sources/December_09_References/police_ref_1..6.jpg`.
Related: [[hooligan-client-words-drive-design]], [[hooligan-mobile-quality-rules]], [[hooligan-priorities-autoresume-22dec]].
