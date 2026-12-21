# BbQ.ChatWidgets

[![NuGet Version](https://img.shields.io/nuget/v/BbQ.ChatWidgets.svg)](https://www.nuget.org/packages/BbQ.ChatWidgets/)
[![npm Version](https://img.shields.io/npm/v/@bbq-chat/widgets.svg)](https://www.npmjs.com/package/@bbq-chat/widgets)

**Turn AI conversations into useful actions.** Give your assistant forms, choices and cards so people can book, decide and resolve problems inside the conversation.

**Can I get the same result without sharing my address again?** [Decision Rehearsal](docs_src/guides/DECISION_WORKFLOWS.md#rehearse-a-decision-before-submitting) lets people try a generated workflow, pin an outcome and compare the shortest route with the one that asks for the fewest answers. Try it offline with `cd js && npm ci && npm run demo:rehearsal`, then open `artifacts/Decision-Rehearsal.html` from the repository root.

Try the [local playground](docs_src/guides/PRODUCTION.md#try-the-product-without-an-ai-account): booking, customer support and approval flows run with the real widget library and sample responses, without an API key.
**Multi-harness preview** ? [Start a shipment review](Sample/BbQ.ChatWidgets.Sample.Portable/README.md) from an MCP tool, rehearse it in an embedded wizard and confirm the decision in Blazor. A second process can resume from the same ID and read the receipt. [Connect a harness](Sample/BbQ.ChatWidgets.Sample.Portable/HARNESSES.md) ? [Agent skills](skills/README.md) ? [Protocol and test coverage](docs_src/guides/PORTABLE_INTERACTIONS.md)

For the standalone Node and React example, try the [simulated refund review](Sample/BbQ.ChatWidgets.Sample.Mcp/).

Let the assistant create a branching workflow during chat, or define approval steps and payload gates in C#. Both paths use the existing button and form renderers. [Decision workflow guide](docs_src/guides/DECISION_WORKFLOWS.md)

Build on .NET, TypeScript, React, Angular or Blazor. Keep your application logic and AI provider; ChatWidgets supplies the interactive layer.

Shipping an approval flow? Take a look at the optional [ChatWidgets Approval Kit](https://kits.mbouma.com/). You can build with the library and examples without it.

This repository contains these packages:

- NuGet: [`BbQ.ChatWidgets`](BbQ.ChatWidgets/README.md) for ASP.NET Core services, renderers and endpoints
- npm: `@bbq-chat/widgets` (the JavaScript/TypeScript client library: widgets, client helpers)
- npm: `@bbq-chat/widgets-angular` (Angular-native components and services)
- npm: `@bbq-chat/widgets-react` (React-native components, forms and streaming; [usage and Angular feature parity](js-react/README.md))
- NuGet: [`BbQ.ChatWidgets.Blazor`](BbQ.ChatWidgets.Blazor/README.md) for Blazor components and reporting workspaces
- NuGet: [`BbQ.LlamaCpp`](BbQ.LlamaCpp/README.md) for verified local llama.cpp installation and startup

> Note: the .NET package no longer bundles the JavaScript client or theme CSS. Install the npm package (or bring your own UI) to render widgets in a browser.

## 🚀 30-Second Demos

Start with a button widget. The server example requires an AI provider key; the local playground works without one.

### C# / .NET (Server)

Install `BbQ.ChatWidgets` and `Microsoft.Extensions.AI.OpenAI` in the web project. Set `OpenAI__ApiKey` in the host environment.

```csharp
using Microsoft.Extensions.AI;
using BbQ.ChatWidgets.Extensions;

var builder = WebApplication.CreateBuilder(args);

// 1. Create chat client with function invocation
var apiKey = builder.Configuration["OpenAI:ApiKey"] 
    ?? throw new InvalidOperationException("OpenAI:ApiKey not configured");
    
IChatClient chatClient = new ChatClientBuilder(
    new OpenAI.Chat.ChatClient("gpt-4o-mini", apiKey).AsIChatClient())
    .UseFunctionInvocation()
    .Build();

// 2. Register BbQ services
builder.Services.AddBbQChatWidgets(options =>
{
  options.ChatClientFactory = _ => chatClient;
  options.EnablePersona = true; // opt-in: enable request/thread/default persona behavior
  options.DefaultPersona = "You are a concise assistant."; // optional
});

var app = builder.Build();

// 3. Map endpoints
app.MapBbQChatEndpoints();
app.Run();
```

### JavaScript / TypeScript (Client)

```typescript
import { ButtonWidget, WidgetManager } from '@bbq-chat/widgets';
import '@bbq-chat/widgets/styles/light';

const container = document.querySelector('#chat-container');
if (container) {
  const manager = new WidgetManager({
    container,
    actionHandler: { async handle(action) { console.log(action); } }
  });
  manager.renderInto(container, new ButtonWidget('Review draft', 'review_draft'));
}
```

This local button logs its action. To render a server response and submit choices to the same conversation, follow the [complete client example](docs_src/GETTING_STARTED.md#render-a-turn-and-submit-the-next-choice).

### Angular (Client)

```typescript
import { Component } from '@angular/core';
import { ButtonWidget } from '@bbq-chat/widgets';
import { WidgetRendererComponent } from '@bbq-chat/widgets-angular';

@Component({
  selector: 'app-chat',
  standalone: true,
  imports: [WidgetRendererComponent],
  template: `<bbq-widget-renderer [widgets]="widgets" (widgetAction)="onAction($event)" />`
})
export class ChatComponent {
  widgets = [new ButtonWidget('Review draft', 'review_draft')];

  onAction(event: { actionName: string; payload: unknown }) {
    console.log(event.actionName, event.payload);
  }
}
```

[Full quickstart](docs_src/GETTING_STARTED.md) · [Widget gallery](docs_src/widgets/GALLERY.md) · [Integration paths](docs_src/INTEGRATION_PATHS.md) · [Native AOT](docs_src/guides/NATIVE_AOT.md)

## Features

- **Interactive Chat Widgets**: Buttons, forms, cards, dropdowns, sliders, toggles, file uploads, and more
- **Server-Driven UI**: The LLM decides which widgets to show based on conversation context
- **Automatic Chat History Summarization**: Efficiently manages long conversations by summarizing older turns
- **SSE Support**: Real-time server-pushed widget updates
- **Triage Agents**: Route conversations to specialized agents based on classification
- **Type-Safe Widget Actions**: Strongly-typed handlers for widget interactions
- **Extensible Architecture**: Swap out components via dependency injection

## Install

### NuGet (.NET)

```powershell
dotnet add [YOUR_PROJECT] package BbQ.ChatWidgets
```

### npm (JS/TS client + themes)

```bash
npm install @bbq-chat/widgets
```

### npm (Angular native components)

```bash
npm install @bbq-chat/widgets-angular @bbq-chat/widgets
```

### npm (React native components)

```bash
npm install @bbq-chat/widgets-react @bbq-chat/widgets
```

See the [React package guide](js-react/README.md) for forms, custom renderers and streaming.

## Blazor Widget Overrides

Use component overrides to replace built-in widget components without writing `switch`/`if` logic.

### Local (per renderer instance)

```razor
<WidgetRenderer Widget="widget" OnAction="HandleWidgetAction">
  <Overrides>
    <WidgetOverride Type="typeof(InputWidget)" Template="typeof(MyCustomInputComponent)" />
    <WidgetOverride TypeId="clock" Template="typeof(MyClockWidgetComponent)" />
  </Overrides>
</WidgetRenderer>
```

### Global (DI registration)

```csharp
services.AddBbQChatWidgetsBlazor(overrides =>
{
  overrides.Add<InputWidget, MyCustomInputComponent>();
  overrides.Add(typeof(MyClockWidgetComponent), widgetTypeId: "clock");
});
```

Resolution order is: local exact type -> local type id -> local assignable type -> global exact type -> global type id -> global assignable type -> built-in fallback.

## Form layout

Place an input beside or above its own action, and align label/value rows across a shared grid. Existing forms are unchanged until they opt in. See the [form layout guide](docs_src/widgets/FORM_LAYOUT.md).

## Reporting

Build reports and dashboards with the standard ChatWidgets renderers. ASP.NET Core hosts can opt into the reporting API with their own authorization, dataset providers, and definition store. Angular, React, and Blazor include a workspace for authoring reports, viewing results, and handling custom interactions. Custom frontends can use the TypeScript client and snapshot composer. See the [reporting integration guide](docs_src/widgets/REPORTING.md) and the [embedded live reporting sample](Sample/BbQ.ChatWidgets.Sample.Reporting/README.md#embed-the-fulfillment-dashboard-in-an-application) for Angular, React, and Blazor using one .NET backend.

## 📖 Documentation

[GitHub wiki](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/wiki) · [Full documentation and generated API reference](https://jeanmarcmbouma.github.io/BbQ.ChatWidgets/)

- **[Production Deployment](docs_src/guides/PRODUCTION.md)** - Authorization, request limits, hosting and release verification
- **[Getting Started](docs_src/GETTING_STARTED.md)** - Complete setup guide
- **[Widget Gallery](docs_src/widgets/GALLERY.md)** - Visual showcase of all widgets
- **[Integration Paths](docs_src/INTEGRATION_PATHS.md)** - Choose the right approach for your stack
- **[Use Cases & Tutorials](docs_src/examples/USE_CASES.md)** - Step-by-step scenarios
- **[API Reference](https://jeanmarcmbouma.github.io/BbQ.ChatWidgets/#api-reference)** - Generated API docs
- **[Contributing Guide](.github/CONTRIBUTING.md)** - How to contribute

### Build Documentation Locally

```powershell
./docs/generate-docs.ps1
```

## 🧪 Tests

- .NET: `dotnet test`
- JS/TS: `npm test` and `npm run test:package` (run from `js`)
- Angular: `npm test` (run from `js-angular`)
- React library: `npm test` and `npm run test:package` (run from `js-react`, after building `js`)
- Playground: `npm run test:e2e` (run from `Sample/BbQ.ChatWidgets.Sample.React/ClientApp`, after building and installing Playwright Chromium)

## 📋 Changelog

See **[CHANGELOG.md](CHANGELOG.md)** for version history and release notes.

## 📄 License

See `LICENSE`.

## External listings 

[![XERJ Corpus Hub contributor](https://hub.xerj.org/contributors/JeanMarcMbouma/badge.svg)](https://hub.xerj.org/contributors/JeanMarcMbouma)
