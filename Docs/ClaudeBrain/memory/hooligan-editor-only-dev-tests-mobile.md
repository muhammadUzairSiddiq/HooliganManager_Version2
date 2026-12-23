---
name: hooligan-editor-only-dev-tests-mobile
description: "23 Dec: test in editor + Windows dev builds; always design/optimize for iOS AND Android; the developer tests on phones himself"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 3a4737e6-7f01-42f9-b23e-561d088191e9
  modified: 2026-12-23T08:58:16.345Z
---

23 Dec 2026, the developer: work in the editor; "for testing windows build bana liya karo, but zahen mein mobile rahe lazmi, iOS + Android both". He tests on phones himself, by hand.

**Why:** he wants speed. Windows builds give real (non-editor) numbers cheaply; the target is still mobile on both platforms.

**How to apply:**
- Verify in the editor, and use Windows development builds for real timings (streaming hitch, frame time).
- No Android/iOS builds unless he asks.
- Every decision (UI safe areas, texture formats, perf budgets, IAP/ads paths) must work for BOTH iOS and Android.
- Report editor/Windows results plainly; don't repeat "not tested on device" in every report (once in the client notes is enough).

See [[hooligan-global-quality-gates]], [[hooligan-usage-efficiency]].
