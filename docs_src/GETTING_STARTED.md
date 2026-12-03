# Getting Started

This guide walks you through the steps to integrate BbQ.ChatWidgets into your application, covering both the .NET backend and the JavaScript frontend.

## Prerequisites

- **ASP.NET Core targeting .NET 8 or later**. Use the .NET 10 SDK to build the repository samples.
- **Node.js 20.19** or later (for the frontend components).
- An API key for an AI provider (e.g., OpenAI, Azure OpenAI) supported by `Microsoft.Extensions.AI`.

## 1. Backend Setup (.NET)

### Install the Package

Add the BbQ.ChatWidgets NuGet package to your ASP.NET Core project:

```powershell
dotnet add package BbQ.ChatWidgets
dotnet add package Microsoft.Extensions.AI.OpenAI
```

### Register Services and Endpoints

In your `Program.cs`, configure the chat client and register the BbQ services. It is crucial to use `ChatClientBuilder` with `.UseFunctionInvocation()` to allow the LLM to use the widget tools.

```csharp
using Microsoft.Extensions.AI;
using BbQ.ChatWidgets.Extensions;

var builder = WebApplication.CreateBuilder(args);

// 1. Configure your underlying AI service
IChatClient openaiClient = new OpenAI.Chat.ChatClient(
    "gpt-4o-mini",
    builder.Configuration["OpenAI:ApiKey"] ?? throw new InvalidOperationException("Set OpenAI__ApiKey")
).AsIChatClient();

// 2. Wrap it with function invocation support
IChatClient chatClient = new ChatClientBuilder(openaiClient)
    .UseFunctionInvocation()
    .Build();

// 3. Register BbQ ChatWidgets
builder.Services.AddBbQChatWidgets(options =>
{
    options.ChatClientFactory = _ => chatClient;
    // This demo uses workflow choices handled by the built-in runtime.
});

var app = builder.Build();

// 4. Map the API endpoints (/api/chat/message, /api/chat/action, etc.)
app.MapBbQChatEndpoints();

app.Run();
```

## 2. Frontend Setup (JavaScript/TypeScript)

### Install the Package

Install the `@bbq-chat/widgets` npm package:

```bash
npm install @bbq-chat/widgets
```

### Render a turn and submit the next choice

Add these elements to your page and run the module below through your bundler. Serve the frontend and API on the same origin, or proxy `/api/chat` to the .NET backend.

```html
<p id="reply" aria-live="polite"></p>
<div id="widgets"></div>
<div id="workflows"></div>
```

Ordinary controls arrive in `turn.widgets`. Model-authored workflows arrive separately in `turn.workflows`; rendering only `turn.widgets` won't show their choices. This example retains workflow panels by ID and replaces each panel with its latest state.

```javascript
import { ChatWidget, WidgetManager, renderWorkflowWizard } from '@bbq-chat/widgets';
import '@bbq-chat/widgets/styles/light';

const container = document.querySelector('#widgets');
const reply = document.querySelector('#reply');
const workflowList = document.querySelector('#workflows');
const panels = new Map();
let threadId;

const manager = new WidgetManager({
  container,
  actionHandler: {
    async handle(action, payload) {
      await requestTurn('action', { action, payload, threadId });
    }
  }
});

async function requestTurn(endpoint, body) {
  const response = await fetch('/api/chat/' + endpoint, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body)
  });
  if (!response.ok) throw new Error(await response.text());
  const turn = await response.json();
  threadId = turn.threadId;
  reply.textContent = turn.content;
  const widgets = (turn.widgets ?? []).map(value => ChatWidget.fromObject(value)).filter(Boolean);
  manager.renderInto(container, widgets);

  for (const step of turn.workflows ?? []) {
    let panel = panels.get(step.id);
    if (!panel) {
      panel = document.createElement('div');
      workflowList.append(panel);
      panels.set(step.id, panel);
    }
    // Bind the choice to the thread that owns this workflow.
    renderWorkflowWizard(panel, step, (action, payload) =>
      requestTurn('action', { action, payload, threadId: turn.threadId }));
  }
}

await requestTurn('message', {
  message: 'Create a review workflow with choices to accept a draft or return it for edits.',
  requireWidgets: true
});
```

Choose **Return for edits**, fill in the reason, and submit. The same panel should show the completed step. This is a chat review, not a publish operation. Reuse the returned `threadId` for follow-up messages. When the view is removed, call `manager.detachHandlers(container)`. For a domain action such as submitting feedback, register its handler on the server. [Action handler guide](guides/CUSTOM_ACTION_HANDLERS.md)

## Next Steps

- **[Architecture Overview](ARCHITECTURE.md)**: Learn about the internal flow and major components.
- **[Widget Catalog](widgets/WIDGET_TYPES.md)**: See all available built-in widgets.
- **[Custom Widgets](guides/CUSTOM_WIDGETS.md)**: Learn how to build your own interactive components.
- **[Action Handlers](guides/CUSTOM_ACTION_HANDLERS.md)**: Handle user interactions with widgets on the server.
