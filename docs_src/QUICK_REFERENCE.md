# Quick Reference

This page provides a concise summary of the most common endpoints, types, and configuration options in BbQ.ChatWidgets.

## API Endpoints

All endpoints are prefixed with the `RoutePrefix` (default: `/api/chat`).

| Endpoint | Method | Description |
| --- | --- | --- |
| `/message` | `POST` | Send a user message and get a `ChatTurn` response. |
| `/action` | `POST` | Execute a widget action (e.g., button click, form submit). |
| `/agent` | `POST` | Route a message through the Triage Agent system. |
| `/stream/message` | `POST` | Stream a `ChatTurn` response via Server-Sent Events (SSE). |
| `/widgets/streams/{id}/events` | `GET` | Subscribe to server-pushed widget updates (SSE). |
| `/widgets/streams/{id}/events` | `POST` | Publish a server-pushed widget update. |

## Core Types

### ChatTurn
The standard response object for chat interactions.
- `Role`: The role of the message sender (usually "assistant").
- `Content`: The text content of the response.
- `Widgets`: Ordinary controls.
- `Workflows`: Optional server-owned step snapshots; render them with the workflow wizard and update by ID.
- `ThreadId`: The unique identifier for the conversation thread.

### ChatWidget
Metadata for a single UI component.
- `Type`: The unique identifier for the widget type (e.g., "button", "form").
- `Label` and `Action` are base properties. Type-specific properties such as `title`, `fields` and `imageUrl` appear directly on the JSON object.

## Built-in Widgets

| Type | Description |
| --- | --- |
| `button` | A simple clickable button that triggers an action. |
| `card` | A title, optional description and image, and a call to action. |
| `input` | A single-line text input field. |
| `dropdown` | A selectable list of options. |
| `slider` | A numeric range selector. |
| `toggle` | A boolean switch. |
| `fileupload` | A component for uploading files. |
| `datepicker` | A date selection component. |
| `multiselect` | A component for selecting multiple options from a list. |
| `progressbar` | A visual indicator of progress. |
| `form` | A container for grouping input-like widgets. |
| `textarea` | A multi-line text input field. |

## Common Configuration

```csharp
builder.Services.AddBbQChatWidgets(options => {
    options.RoutePrefix = "/api/chat"; // Change the base API path
});
```

Supply a configured `IChatClient` through DI or `ChatClientFactory`. [Backend setup](GETTING_STARTED.md) · [Custom widget registration](guides/CUSTOM_WIDGETS.md) · [Action registration](guides/CUSTOM_ACTION_HANDLERS.md)
