---
title: BbQ.ChatWidgets Documentation
---

# BbQ.ChatWidgets Documentation

Welcome to the BbQ.ChatWidgets documentation hub. BbQ.ChatWidgets is a powerful, framework-agnostic library designed to bring interactive, rich-media widgets to your AI chat applications.

## What is BbQ.ChatWidgets?

BbQ.ChatWidgets bridges the gap between static AI text responses and interactive user interfaces. It allows LLMs to "render" UI components—like buttons, forms, sliders, and charts—directly within the chat stream, enabling a more engaging and functional user experience.

## Key Features

- **Framework Agnostic**: Works with any frontend framework (React, Vue, Svelte, or vanilla JS).
- **.NET 8 Backend**: Seamless integration with ASP.NET Core and `Microsoft.Extensions.AI`.
- **Rich Widget Catalog**: Built-in support for buttons, cards, forms, file uploads, and more.
- **Streaming Support**: Real-time response streaming via Server-Sent Events (SSE).
- **Triage Agent**: Intelligent request routing and intent classification.
- **Extensible**: Easily create and register your own custom widgets and action handlers.

## 🚀 Quick Start

Get a working button widget in under 30 seconds! See quick start examples for:
- [C# / .NET Server](README.md#30-second-demos)
- [JavaScript / TypeScript Client](README.md#30-second-demos)
- [Angular Client](README.md#30-second-demos)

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
- **[Changelog](../CHANGELOG.md)** - Version history and release notes
