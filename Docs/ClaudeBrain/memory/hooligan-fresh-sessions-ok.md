---
name: hooligan-fresh-sessions-ok
description: 19 Dec — the developer authorizes starting fresh sessions (replacing long-context ones) without asking, whenever context is high or the producer judges it better
metadata:
  type: feedback
---

The developer (19 Dec): start new sessions yourself when a session's context gets very high, or whenever a fresh session seems better, without asking.

**Why:** long contexts burn usage and slow the work.

**How to apply:**
- Replace a long-context lane session with a fresh one, started from its handoff md (for example Docs/Recovery/New_City/Unity_Lane_Handoff.md). Use a cheaper model for code-only lanes.
- Stop the old session once the new one has taken over.
- Log the swap in Production_Plan.md.
- start_session is refused on a turn the developer didn't start while Remote Control or a cron is active. In that case, do the swap on the developer's next message, or remove the cron first.

Related: [[hooligan-usage-efficiency]], [[hooligan-producer-decides-no-waiting]].
