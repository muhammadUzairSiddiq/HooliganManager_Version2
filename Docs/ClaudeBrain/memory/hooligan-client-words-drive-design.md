---
name: hooligan-client-words-drive-design
description: "Design Hooligan features from the client's own chat messages, not from the developer's existing code"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 47837eec-53cf-432f-8ffe-3df19fff56fa
  modified: 2026-12-11T15:58:26.793Z
---

When designing a feature (e.g. Police Mode, M3), start from what the client (O Kilic) actually wrote, then use the existing code only as a backend to reuse.

Where to find the client's words:
- the client messages pasted in earlier session transcripts (`~/.claude/projects/<project>/*.jsonl`; the Nov/18 Nov Police messages are in session 179f4da1);
- `Docs/Recovery/Sources` (September WhatsApp, proposal PDF; text in `tmp/pdfs/proposal/proposal.txt`, HQ picture);
- the owner corrections in `Docs/AI_SCOPE_GUARDRAILS.txt`.

**Why:** on 2026-12-08 the user said: "existing code ya system srf nahi dkhna, chats bhi prhna" and "current code system tw bs mera bana hua he, asal tw yh client ka project he". The existing code is the developer's own attempt, not the spec.

The user wants every new client chat saved into md (11 Dec: "md files me sb save rkho"): add it under `Docs/Recovery/Sources/Client_Messages_<date>.md` with a decisions table, and log work in Implementation_Status.md. Latest saved: 09 Dec.

**How to apply:** write the client requirements with their sources first (e.g. `Docs/Recovery/Police_Mode_Design.md`), design from them, and rework the existing systems where they don't match. Related: [[hooligan-project-bible]], [[hooligan-story-means-rts-tasks]].
