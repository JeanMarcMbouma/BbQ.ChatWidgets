# Portable interactions

Start a decision in an agent, let a person rehearse it, then hand the same decision to a separately authenticated reviewer. The agent can inspect the recorded outcome when the reviewer finishes. [Try the local shipment demo](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/tree/master/Sample/BbQ.ChatWidgets.Sample.Portable).

## Choose the right workflow

[Decision workflows](DECISION_WORKFLOWS.md) already support model-authored graphs and application-owned routes in a chat. Use those APIs for a conversation-local wizard. The portable runtime handles host-registered, forward-only decisions that must survive a restart or a switch of client. It does not import a model's suggested action as a privileged operation.

One host registers an `InteractionDefinition` with a stable name. Each adapter uses the same `IInteractionRuntime`. The included SQLite implementation coordinates processes sharing a private file. For geographically separate clients use a common service with authenticated identity. For multiple web replicas implement the runtime over a shared transactional store.

| Source preview | Responsibility |
| --- | --- |
| [BbQ.ChatWidgets.Interactions](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/tree/master/BbQ.ChatWidgets.Interactions) | Directed graph, atomic revision checks, journal, approval gates, expiry and receipts |
| [BbQ.ChatWidgets.Mcp](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/tree/master/BbQ.ChatWidgets.Mcp) | Catalogue discovery, passive previews, workflow tools and opt-in elicitation |
| [@bbq-chat/widgets-mcp](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/tree/master/js-mcp) | Sandboxed HTML, validated interaction view and text CLI |
| [BbQ.ChatWidgets.AGUi](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/tree/master/BbQ.ChatWidgets.AGUi) | A dedicated AG-UI run over SSE or state and widget events for an existing producer |
| [BbQ.ChatWidgets.A2UI](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/tree/master/BbQ.ChatWidgets.A2UI) | A2UI 1.0 Basic Catalog surfaces and server-validated actions |

## Follow a decision across clients

1. Call `list_workflows`. Its capabilities identify the configured resource, negotiated MCP Apps MIME support, optional form elicitation and preferred presentation. For standalone widgets, use `list_widgets` followed by `describe_widget` for the selected type. Only a display card or progress bar can be previewed through `render_widget`.
2. Call `start_workflow` with a registered name once. Save the returned ID. Repeating start creates a different interaction.
3. Call `inspect_workflow` from any client with access to the same identity and store. Use `preview_outcomes` for a read-only comparison. Enable previews only when every reachable prompt, choice and outcome can be shared.
4. Call `resume_workflow` with the current ID, revision, ordinary action, a unique request ID and any required answer. Reuse the request ID for an identical retry. If state might have changed, inspect again.
5. A `requiresApproval` choice belongs in the authenticated review application. The server rejects an agent's attempt even when the underlying host identity also has approval permissions. Bind the human decision to the displayed revision and issue a fresh request ID.
6. Inspect again. Distinguish completed and cancelled decisions. The receipt identifies a stored terminal decision. Any downstream payment, notification or shipment needs its own authorised and idempotent execution path.

## Interaction contract 1.0

This is a shortened example with preview disabled. **Schema version** describes the data shape. **Revision** advances with each committed transition. Do not substitute a client thread ID or AG-UI run ID for the interaction ID.

```json
{
  "schemaVersion": "1.0",
  "id": "example-123",
  "revision": 2,
  "status": "awaiting_approval",
  "step": {
    "id": "example-123",
    "title": "Damaged shipment review",
    "stepNumber": 2,
    "content": "Supervisor review required for a £72 refund.",
    "choices": [
      { "action": "approve", "label": "Approve simulated refund", "requiresApproval": true },
      { "action": "cancel", "label": "Cancel review" }
    ]
  }
}
```

MCP returns the snapshot in `structuredContent` alongside text. AG-UI supplies `STATE_SNAPSHOT.snapshot.interaction`. An A2UI surface carries the revision in its surface identifier and uses component IDs that the server resolves against the current graph. Unknown input fields cannot grant authority. The JavaScript view checks `schemaVersion` and uses text for incompatible results.

| Condition | Client behaviour |
| --- | --- |
| No UI support | Show the server text. Pass ordinary answers explicitly or respond to an allowed, non-sensitive form prompt. |
| Embedded UI without server tool access | Display the current step and available choices in read-only mode. |
| `stale_revision` or `request_conflict` | Inspect current state. Never replay a different action under the same request ID. |
| `approval_required` | Hand the ID to the reviewer without requesting credentials. |
| `not_found` or `expired` | Stop. Check scope and expiry before deliberately starting a new decision. |

## Verification boundaries

[CI](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/blob/master/.github/workflows/portable.yml) exercises SDK clients, an isolated browser bridge, HTTP, an actual Blazor review and process restarts. The AG-UI implementation handles explicit commands on a dedicated thread. The A2UI integration supports a subset of widgets. Neither claims full protocol coverage. A third-party host may limit tools, require different authentication or suppress embedded UI. Use the [host checklist](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/blob/master/Sample/BbQ.ChatWidgets.Sample.Portable/HARNESSES.md) before reporting compatibility with a specific product version.

The [portable skills](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/tree/master/skills) guide agents through development, discovery, reporting, workflow use and testing. Installing instructions does not connect a server or grant access.
