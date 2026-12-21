---
name: chatwidgets-workflows
description: Start, rehearse or resume a BbQ.ChatWidgets decision across agent hosts and hand human-only actions to a trusted reviewer.
---

1. If an ID is supplied, call `inspect_workflow`. Otherwise discover the workflow via `list_workflows`; call `start_workflow` once when requested. Record the returned ID, revision and actual status.
2. Use `preview_outcomes` to compare paths without advancing. Distinguish a possible outcome from a completed one. Never submit a choice during rehearsal.
3. Present only current choices. For a user-selected ordinary action collect any required non-sensitive answer. Supply the current `id`, `revision`, exact `action`, a new unique `requestId` and the answer when required to `resume_workflow`. Reuse a request ID only for an identical retry. After a timeout or stale response inspect again before considering another submission.
4. For `requiresApproval` or `awaiting_approval`, identify the pending decision and give the reviewer its ID. Let the person use their authorised review interface. Do not call an approval action, request reviewer credentials or switch to a different transport to gain permissions.
5. Reinspect after a handoff. Report terminal status and receipt when present. Distinguish cancellation, simulation and external execution. An interaction receipt alone cannot establish whether a payment or shipment occurred.
