---
name: hooligan-usage-efficiency
description: "19 Dec — 25% of the 5h limit burned in 15 min; rules to do more work with less usage (context resets, no wake-up polling, few captures, 3-hourly cron)"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 2bdf7987-3a52-4baa-85bc-b04e89e74956
  modified: 2026-12-19T11:17:25.249Z
---

The developer (19 Dec): "usage well maintained rkho and zada kaam km usage mein efficiently krwao"; 25% of the 5-hour limit went in 15 min.

**Why:** at that burn rate the work never finishes. Most of the cost is a long-lived session re-reading a huge context on every turn, wake-up turns while tests run, and screenshots.

**How to apply:**
- One working session only.
- Reset a session's context after each committed batch, and restart it from a short handoff md (Docs/Recovery/New_City/Unity_Lane_Handoff.md).
- Tests run as one command with one turn at the end, not many wake-ups.
- Captures only at the batch end (3-4).
- The manager's turns stay minimal: rely on session notes; the cron is only a 3-hourly safety net.
- Brief each session in one message.

Related: [[hooligan-finish-before-weekly-limit]], [[hooligan-batch-then-test]].

19 Dec night: the developer said stop all tests for now ("sare tests ruk do filhal"); usage is near its end, so only gameplay code (compile-check only). Run tests again only when the developer asks or usage resets.
