---
name: hooligan-batch-then-test
description: "Developer wants large batches of work before testing/captures, not a test or screenshot after every small change (usage)"
metadata:
  node_type: memory
  type: feedback
  originSessionId: eb078194-f64e-490d-9bd0-42d4862a278d
  modified: 2026-12-18T15:10:47.764Z
---

Do a big chunk of work first, then one test round and one capture set at the end. No Play-mode check or screenshot after each small edit; compile-check only while working.

**Why:** 15 Dec developer: "ss bhjna ya choti choti cheezn pe test krna se behtr he pehle zada kaam krlo phr test karo taaky usage bhi thk se use ho" — usage (weekly limit) was being spent on per-step tests and captures.

18 Dec: also "usage 35% hgya aik sth sare session nhi chalao one by one" and "usage ka khas khayl rakho": run ONE session at a time, never parallel, unless the developer asks again.

**How to apply:** brief sessions to implement all queued items, then run checks + Play mode + one dusk capture set once, commit once. Send the developer screenshots per batch, not per step. Still never claim device validation from editor checks. Overrides the per-change part of [[hooligan-log-changes-verify-playmode]] — verification still happens, just batched.

19 Dec addition: send screenshots only when there is good, visible progress (a big batch landed in game). No captures for small steps — "usage waste nhi krna".

19 Dec evening: the developer said no screenshots for now ("ss choro filhal rehne do") — full focus on real gameplay work. Sessions take no captures except what a check needs; send none to the developer until they ask.

24 Dec 08:20 (again, firm): "ss choro filhal baad me aik sth unity me lga ke dikhana I can trust u and testing bhi chordo filhal". Do lots of work first, then ONE bulk test round + bug fixing + one showcase in Unity. While building: no Play tests, no captures, no Blender preview renders for review, compile gates only (player-compile/editor-compile). Small test-fix-test loops burn usage. The 24 Dec morning final-round chain was stopped for this.

24 Dec 14:00 (strongest form): "test sare band krdo pehle pura game 100% bnalo phr sare test aik sth unity ke andar final product ready karo". No tests at all until the whole game is built to 100% in Unity (editor BUILD steps are allowed, e.g. area builds and imports). Then one final test round of everything.
24 Dec 14:05 UI: he rejected the new UI ("tatti"). Rule: UI is now design-first. Build high-fidelity mockups (claude-artifacts design canvas) and get his approval, then implement 1:1 in Unity.
