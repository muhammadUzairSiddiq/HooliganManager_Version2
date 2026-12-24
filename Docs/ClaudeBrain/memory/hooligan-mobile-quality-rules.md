---
name: hooligan-mobile-quality-rules
description: "20 Dec developer rules - no floating 3D world text, only Mixamo/WP6b characters, mobile-optimized with no visible quality loss, realistic purposeful Mixamo anims"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 9059bb55-ece7-499d-afa5-51b1b43b0000
  modified: 2026-12-20T02:39:31.927Z
---

Developer's rules from 20 Dec 2026 (angry review of the A4 Away screen):
- No floating 3D world-space UI (location labels, task pins, "TAXI FAST TRAVEL"). Information belongs in the screen HUD.
- Only the Mixamo characters may appear (Remy, Brian, Josh, Megan, SWAT/police, all WP6b), including squad-panel faces and the crowd. Delete the unused old characters from the project too, but show the list first.
- It is a mobile game: use every optimization (draw calls, LODs, instancing, culling, small zoom-out). There must be **no visible quality loss**, so show before and after captures.
- Animations must be realistic Mixamo ones (walk, run, cheer or scream, taunt) and must have a game purpose. No carry-walk as the normal walk.

**Why:** He saw lag, odd characters and nonsense animations, and judges the game as a production mobile title.

**How to apply:** Check every change against these rules before calling it done. Restart point: Docs/ClaudeBrain/GLOBAL_HANDOFF.md. Related: [[hooligan-gameplay-focus]], [[hooligan-client-words-drive-design]].

24 Dec 14:35: NO character portraits anywhere in the UI (menus, cards, HUD, result). Use 3D icons, emblems and crests instead.
24 Dec 15:00: loading screen APPROVED (mockup 08). Background = the painted isometric dusk key art (M2Presentation/MainMenuBackground.png) plus 4 more in the same style, rotating randomly. In-game renders must match that look (high iso, dusk, warm lights), with no posterize filter.
24 Dec 15:40 clarification: the "no characters" rule is for the MENUS. Gameplay unit icons (squad rows, unit card, police teams) need REALISTIC rendered portraits of each real unit model. The developer called the old ones cheap.
