# BbQ.ChatWidgets.A2UI

Present ChatWidgets decisions and simple forms through the [A2UI 1.0 Basic Catalog](https://a2ui.org/specification/v1.0-a2ui/). This preview emits one `createSurface` envelope with an initial data model and consumes renderer `action` envelopes. It requires an A2UI 1.0 renderer.

## Workflow transport

The example assumes the host supplies a private SQLite path and the [draft definition](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/tree/master/BbQ.ChatWidgets.Interactions#register-a-workflow-and-review-a-submission) from the Interactions guide.

```csharp
using BbQ.ChatWidgets.A2UI;
using BbQ.ChatWidgets.Interactions;

builder.Services.AddSingleton<IInteractionRuntime>(new SqliteInteractionRuntime(privateSqlitePath, [draft]));
// Resolve the tenant and user from the authenticated request.
builder.Services.AddScoped<InteractionActor>(resolveActor);

// After building the app and configuring authentication and authorization
app.MapChatWidgetsA2UI("/a2ui").RequireAuthorization();
```

Enforce request size limits, origin checks and CSRF protections for cookie authentication. The adapter disables approval and supervision even for a privileged user. It shows human approvals as instructions and omits their controls. Route users to the host's trusted review screen.

1. Start a decision using the interaction runtime or another adapter.
2. GET `/a2ui/{id}` and render the JSON response. Keep its `surfaceId` intact. Dynamic `@path` bindings connect inputs to the corresponding button event context.
3. POST the renderer's resolved action as JSON to `/a2ui/action`. For example, cancelling the draft at the first step sends an envelope like this one.

```json
{
  "version": "1.0",
  "action": {
    "surfaceId": "<id>:1", "sourceComponentId": "choice1",
    "name": "choose", "timestamp": "2026-12-21T10:00:00Z", "context": {}
  }
}
```

For an input-bearing choice the resolved context contains `{"answer":"Updated the introduction"}`. The server checks the actor and revision, regenerates the current button map and validates the input. Replace the previous surface with the returned one. On HTTP 409 fetch the latest surface. Retire an already mounted surface before recreating the same ID. Domain errors use HTTP problem details. Terminal surfaces display the same decision receipt ID as the runtime. A receipt records the transition only.

## Standalone widgets

```csharp
var view = A2UiSurface.FromWidget(surfaceId, trustedWidget);
var wireMessage = view.Message;
// Keep the original server-side view or rebuild it from trusted state.
A2UiSubmission submission = view.ReadAction(rendererMessage);
```

This parses a selection and its text values. Authorize the action, apply domain validation, reject stale submissions and handle cancel separately before dispatching any operation. Do not bind authority to a client-supplied widget definition.

The supported subset uses Column, Text, TextField and Button components. It projects buttons, card text and actions, single-line and multiline text inputs and simple text-only forms with submit and cancel actions. Cards omit external images. Custom layouts, field extensions other than maxLength, passwords, files and unsupported widgets fall back to a read-only message. No function RPC, incremental patches, arbitrary inbound component trees or remote code execution are supported.
