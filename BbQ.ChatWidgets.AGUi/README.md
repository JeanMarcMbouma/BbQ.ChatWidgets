# BbQ.ChatWidgets.AGUi

Stream one ChatWidgets workflow command per [AG-UI run](https://docs.ag-ui.com/concepts/events). This preview implements the classic RunAgentInput and SSE lifecycle with a dedicated state snapshot. It works with .NET 8 and ASP.NET Core.

## Register

The example assumes the host supplies a private SQLite path and the [draft definition](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/tree/master/BbQ.ChatWidgets.Interactions#register-a-workflow-and-review-a-submission) from the Interactions guide.

```csharp
using BbQ.ChatWidgets.AGUi;
using BbQ.ChatWidgets.Interactions;

builder.Services.AddSingleton<IInteractionRuntime>(new SqliteInteractionRuntime(privateSqlitePath, [draft]));
// resolveActor reads the authenticated tenant and user for this request.
builder.Services.AddScoped<InteractionActor>(resolveActor);

// After building the app and configuring authentication and authorization
app.MapChatWidgetsAgUi("/ag-ui").RequireAuthorization();
```

The host must supply a trusted actor, enforce origin and CSRF protections for cookie authentication, and cap request sizes. The adapter clears both approval flags. Human approval must happen in a separate authorized channel. The actor and runtime scope access to the interaction. A thread ID alone grants no permissions.

## Run

POST JSON to `/ag-ui` and consume `text/event-stream` using an AG-UI client or an SSE parser.

```json
{
  "threadId": "thread-1", "runId": "run-1",
  "state": {}, "messages": [], "tools": [], "context": [],
  "forwardedProps": { "workflow": "draft" }
}
```

Use a new run ID for each request. Replace `forwardedProps` with exactly one command.

| Command | Example |
| --- | --- |
| Start a new decision | `{"workflow":"draft"}` |
| Inspect a decision | `{"id":"<id>"}` |
| Advance a decision | `{"id":"<id>","revision":1,"action":"submit","answer":"Updated the introduction","requestId":"choice-19"}` |

Start creates a new decision on each call. Reuse the original request ID and payload when retrying an advance. Record the ID and revision from `STATE_SNAPSHOT.snapshot.interaction`. Use only current choices and collect an answer when `inputLabel` is present. The runtime rejects unauthorized approvals. Render user answers as untrusted text.

The adapter emits `RUN_STARTED`, a full `STATE_SNAPSHOT`, an assistant text message (start, content, end), then `RUN_FINISHED`. Command failures end with `RUN_ERROR`. Malformed HTTP input or missing run identifiers can fail before streaming. This profile uses explicit commands to continue durable workflows. It omits AG-UI interrupts, model execution, client tools and arbitrary state synchronization. Client history and state are ignored.

## Existing agent runtimes

Keep an existing [Microsoft Agent Framework AG-UI endpoint](https://learn.microsoft.com/en-us/agent-framework/integrations/by-component/ui/ag-ui/) for model runs. Map this workflow endpoint separately. In a host using the optional prerelease `Microsoft.Agents.AI.Hosting.AGUI.AspNetCore` package, the following fragment assumes a configured `AIAgent agent` and the trusted workflow services registered above.

```csharp
using BbQ.ChatWidgets.AGUi;
using Microsoft.Agents.AI.Hosting.AGUI.AspNetCore;

builder.Services.AddAGUIServer();
var app = builder.Build();
var authenticated = app.MapGroup("/api").RequireAuthorization();
authenticated.MapAGUIServer("/assistant", agent);
authenticated.MapChatWidgetsAgUi("/decisions");
```

Send assistant runs to `/api/assistant` and explicit interaction commands to `/api/decisions`. Keep session data separate and disclose only authorized decisions to the agent. Microsoft Agent Framework continues to own its own run and approval lifecycle.

With an existing AG-UI event producer, use `AgUiEvents.Widget(update)` to emit a `CUSTOM` event named `bbq.widget` with the original versioned `WidgetStreamEvent` in `value`. `AgUiEvents.State(snapshot)` produces a full state replacement for a dedicated thread. To retain other agent state, merge the interaction into the host's own snapshot before sending it.
