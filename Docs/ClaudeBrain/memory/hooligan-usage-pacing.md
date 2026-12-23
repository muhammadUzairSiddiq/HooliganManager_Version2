---
name: hooligan-usage-pacing
description: "23 Dec developer rule - pace usage against the 5-hour window: slow when lots of time is left, push more work as the reset nears so nothing is wasted"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 3a4737e6-7f01-42f9-b23e-561d088191e9
  modified: 2026-12-23T16:04:01.187Z
---

Pace the 5-hour usage window smartly. Early in a window (lots of time left), work at a steady, slower pace. As the reset gets close, use whatever is left with more parallel work, so the window never resets with usage unused. Never burn it all early and then sit idle.

**Why:** the developer (23 Dec, 82% used, 3 h left): "jb time zada ho tw slow jb time km reh jy tw usage zada ... wrna 5hour wala zaya hojyga".

**How to apply:**
- Check `get_usage` (`percentUsed`, `resetsIn`) before dispatching batches.
- Target pace: spread the remaining % evenly over the remaining time.
- If the remaining % is high and less than about 1 hour is left, start extra lanes or batches.
- If the % is near 95% and time is still left, slow down and commit/push (see [[hooligan-push-at-limit]]).
- The weekly limit is the ceiling; don't blow it.

Related: [[hooligan-usage-efficiency]].
