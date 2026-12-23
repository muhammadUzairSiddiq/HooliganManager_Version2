---
name: hooligan-editor-only-dev-tests-mobile
description: "23 Dec: lanes work and test in the Unity editor only; the developer tests on mobile himself by hand"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 3a4737e6-7f01-42f9-b23e-561d088191e9
  modified: 2026-12-23T08:56:55.780Z
---

23 Dec 2026, the developer (angry): "bs editor pe kaam karna he mobile ke hisab se, mobile pe test main khud manually karonga".

**Why:** he wants speed; device/Windows builds and repeated "no device validation" caveats waste time and usage.

**How to apply:** no Windows/Android dev builds unless he asks; design and optimize for mobile but verify in the editor only; in reports, state editor results plainly and do not keep repeating "not tested on device" (one mention in the final client notes is enough). See [[hooligan-global-quality-gates]], [[hooligan-usage-efficiency]].
