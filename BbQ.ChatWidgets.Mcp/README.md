# BbQ.ChatWidgets.Mcp

Add widget discovery and durable interactions to an MCP server using the [official C# SDK](https://github.com/modelcontextprotocol/csharp-sdk). Requires .NET 8 or later. [Portable shipment sample and host setup](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/tree/master/Sample/BbQ.ChatWidgets.Sample.Portable).

## Register a local server

Use the host's private state directory for the SQLite file. Reserve stdout for MCP.

```csharp
using BbQ.ChatWidgets.Interactions;
using BbQ.ChatWidgets.Mcp;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

var builder = Host.CreateApplicationBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);
var path = Environment.GetEnvironmentVariable("CHATWIDGETS_DB")
    ?? throw new InvalidOperationException("Set CHATWIDGETS_DB to a private absolute path.");
var draft = new InteractionDefinition("draft", "Draft review",
[
    new("prepare", "Submit this draft for review?",
    [
        new("submit", "Submit", 1, "Summary of changes"),
        new("cancel", "Cancel", 3)
    ]),
    new("review", "Approve this draft?", [new("approve", "Approve", 2, Gate: ApprovalGate.Supervisor)]),
    new("approved", "Draft approved.", []),
    new("cancelled", "Draft unchanged.", [], Cancelled: true)
]);
builder.Services.AddSingleton<IInteractionRuntime>(new SqliteInteractionRuntime(path, [draft]));
builder.Services.AddMcpServer().WithStdioServerTransport()
    .WithChatWidgets(_ => new InteractionActor("local", Environment.UserName));
await builder.Build().RunAsync();
```

For embedded rendering, pass trusted self-contained HTML as the second argument to `WithChatWidgets`.
The adapter links the tools to `ui://chatwidgets/interaction.html` using the [experimental SDK Apps extension](https://github.com/modelcontextprotocol/csharp-sdk/blob/main/docs/concepts/apps/apps.md). Keep this resource static and free of secrets. Text and structured results work independently of HTML.

## Register Streamable HTTP

Add `ModelContextProtocol.AspNetCore` 2.1.0 to an ASP.NET Core host with an authenticated policy and a registered `IInteractionRuntime`.

```csharp
builder.Services.AddHttpContextAccessor();
builder.Services.AddMcpServer().WithHttpTransport(o => o.Stateless = true)
    .WithChatWidgets(sp =>
    {
        var user = sp.GetRequiredService<IHttpContextAccessor>().HttpContext!.User;
        return new InteractionActor(
            user.FindFirst("tenant")!.Value, user.FindFirst("sub")!.Value);
    }, html);

// After builder.Build(), authentication and authorization middleware
app.MapMcp("/mcp").RequireAuthorization("interaction-users");
```

Require validated tenant and subject claims in the policy. The runtime and actor are resolved per operation. Expose only workflows and schemas intended for everyone allowed through the endpoint. Enforce authorization and protect transport before exposing any tools or resources.

## Client contract

| Tool | Arguments | Result |
| --- | --- | --- |
| `list_widgets` | none | Types, versions and `canRender` |
| `describe_widget` | `type` | JSON Schema and preview restrictions |
| `render_widget` | `widget` | Schema-validated passive card or progressbar with `action: "display"`, no external image or action dispatch |
| `list_workflows` | none | Available workflow names and negotiated capabilities |
| `start_workflow` | `workflow` | New interaction snapshot |
| `inspect_workflow` | `id` | Current snapshot |
| `preview_outcomes` | `id` | Read-only snapshot and reachable outcomes when enabled |
| `resume_workflow` | `id`, `revision`, `action`, `requestId`, optional `answer` | Result of submitting an ordinary choice |

### Choose a presentation

Call `list_workflows` on each connection. A client that advertises the standard MCP Apps MIME type and connects to a server with bundled HTML receives a result like this.

```json
{
  "workflows": ["draft"],
  "capabilities": {
    "schemaVersion": "1.0",
    "appResource": true,
    "clientApps": true,
    "formElicitation": false,
    "presentation": "app"
  }
}
```

- `appResource` indicates that the server has an HTML resource. `clientApps` indicates the client advertised `text/html;profile=mcp-app` in the `io.modelcontextprotocol/ui` extension. Both are needed to prefer `app`.
- `formElicitation` requires server opt-in and a client that advertises forms. When an app is unavailable, prefer `form` if supported. Each choice still needs to pass the host's elicitation predicate.
- Otherwise prefer `text`. Text is always available, including when a stateless transport lacks client capability information. Presentation never changes authorization.

### Workflow results

Snapshots include `id`, `revision`, `status`, `step` and `receipt` in `structuredContent`. Read the displayed choices, send the current revision, and reuse a request ID only to retry identical input. After a stale revision or a lost elicitation response, inspect before proceeding. Expected tool errors have `isError: true`, a text explanation and structured `code` and `message`.

MCP callers cannot approve. The adapter clears review privileges on every workflow operation. Use a separately authenticated reviewer interface, then inspect for the outcome. Treat user-entered text as data. An optional `allowFormElicitation` predicate permits requesting missing non-sensitive input from a form-capable client on a bidirectional transport. Never enable [form elicitation](https://modelcontextprotocol.io/specification/2025-11-25/client/elicitation) for sensitive information. Declining leaves the revision untouched.
