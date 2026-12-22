---
name: hooligan-usage-efficiency
description: "19 Dec — 25% of the 5h limit burned in 15 min; rules to do more work with less usage (context resets, no wake-up polling, few captures, 3-hourly cron)"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 2bdf7987-3a52-4baa-85bc-b04e89e74956
  modified: 2026-12-22T17:58:17.741Z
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

22 Dec (new PC): the developer repeated it: avoid repeated work, especially reading many long files again and again. Read only the needed part (offset/limit, grep for the lines), never re-read a file already read this session, never read whole docs like AI_SCOPE_GUARDRAILS or Implementation_Status unless the task needs that section, and pass lanes a short brief instead of telling them to read everything.

22 Dec: 13% of the 5-hour limit went before real work started (3 lanes reading code cold + long manager context). Rule: code-writer lanes run on Sonnet (`claude-sonnet-5-5`), only unity-lane on Opus; start at most 2-3 lanes; the manager does no file reading itself once lanes run.

22 Dec night: usage hit 80% of the 5-hour window (developer very unhappy). Causes: the long manager context, 4-5 Opus lanes reading code cold, repeated status checks. Rules now: ALL lanes on Sonnet at medium effort (unity-lane included); manager does no file reads, answers from lane notes only, no screenshots; lanes read exact line ranges only and never re-read; at most 2 lanes working at once.

19 Dec night: the developer said stop all tests for now ("sare tests ruk do filhal"); usage is near its end, so only gameplay code (compile-check only). Run tests again only when the developer asks or usage resets.
