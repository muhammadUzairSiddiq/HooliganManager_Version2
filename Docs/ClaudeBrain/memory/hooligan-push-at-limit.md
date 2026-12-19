---
name: hooligan-push-at-limit
description: 19 Dec — the developer authorized commit + push to GitHub (origin m3-new-city) when usage reaches ~98-99%; otherwise local commits only
metadata:
  type: feedback
---

Earlier rule: never push, local commits only. On 19 Dec the developer added: "jb usage 98-99% hojy tw github pe sara code commit + push krdo".

**Why:** the developer wants the work safe on GitHub before usage runs out.

**How to apply:**
- Push `m3-new-city` to origin (github.com/muhammadUzairSiddiq/HooliganManager_Version2) only when the 5-hour or weekly usage is about 95% or more. A session-only cron checks this every 20 minutes.
- Stage explicitly, never the "Never stage" list.
- At other times keep local commits only.

Related: [[hooligan-finish-before-weekly-limit]].
