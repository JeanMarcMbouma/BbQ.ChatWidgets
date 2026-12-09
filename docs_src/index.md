---
title: BbQ.ChatWidgets Documentation
---

# BbQ.ChatWidgets Documentation

Turn AI conversations into interactive forms, decisions and reports. Add the UI without replacing your application logic or AI provider.

![Illustration of a chat conversation leading to a human review card and a confirmation.](assets/chatwidgets-hero.webp)

## What is BbQ.ChatWidgets?

BbQ.ChatWidgets bridges the gap between static AI text responses and interactive user interfaces. It allows LLMs to "render" UI components—like buttons, forms, sliders, and charts—directly within the chat stream, enabling a more engaging and functional user experience.

## Key Features

- **Framework Agnostic**: Works with any frontend framework (React, Vue, Svelte, or vanilla JS).
- **.NET 8 Backend**: Seamless integration with ASP.NET Core and `Microsoft.Extensions.AI`.
- **Rich Widget Catalog**: Built-in support for buttons, cards, forms, file uploads, and more.
- **Streaming Support**: Real-time response streaming via Server-Sent Events (SSE).
- [Triage agent routing](guides/TRIAGE_AGENT.md#overview) — classify a message or [route or clarify a follow-up](guides/TRIAGE_AGENT.md#route-or-clarify-a-follow-up) using trusted thread context.
- **Extensible**: Easily create and register your own custom widgets and action handlers.

## Quickstart

Follow the [ASP.NET Core and browser quickstart](GETTING_STARTED.md) or choose a [client integration](INTEGRATION_PATHS.md). The [GitHub wiki](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/wiki) has the short guides; this site also hosts the complete generated API references.

### Shipping an approval flow?

The optional [ChatWidgets Approval Kit](https://kits.mbouma.com/) is for teams applying ChatWidgets to a real approval workflow. You can request the kit without checking out. The library, quickstart, and examples remain available separately.

## Navigation

### Getting Started
- **[Getting Started Guide](GETTING_STARTED.md)** - Complete setup walkthrough
- **[Integration Paths](INTEGRATION_PATHS.md)** - Choose the right approach for your stack
- **[Architecture Overview](ARCHITECTURE.md)** - Understand how the pieces fit together

### Tutorials & Examples

- [Decision workflows](guides/DECISION_WORKFLOWS.md) walks through a model-generated draft review and a host-managed approval.
- **[Use Cases & Tutorials](examples/USE_CASES.md)** - Real-world scenarios with step-by-step code
  - Support/Triage Bot
  - Form-Based Chat
  - Streaming/SSE Usage
  - Widget Actions & Interactions
- **[Examples](examples/README.md)** - Implementation patterns and code samples

### Widgets
- **[Widget Gallery](widgets/GALLERY.md)** - Visual showcase of all 14 built-in widgets
- **[Widget Catalog](widgets/README.md)** - Technical widget documentation
- **[Widget Types Reference](widgets/WIDGET_TYPES.md)** - Detailed widget specifications

### Advanced Guides
- **[Guides](guides/README.md)** - In-depth tutorials
  - Custom Widgets
  - Action Handlers
  - Chat History Summarization
  - Configuration Options

### API Reference
- **[.NET API Reference](api/README.md)** - Detailed .NET/C# API documentation
- **[JavaScript/TypeScript API](js/index.html)** - Client library documentation
- **[Quick Reference](QUICK_REFERENCE.md)** - Cheat sheet for endpoints and types

### Contributing
- **[Contributing Guide](contributing/README.md)** - How to contribute to the project
- **[Changelog](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/blob/master/CHANGELOG.md)** - Version history and release notes
