---
name: chatwidgets-mcp
description: Discover ChatWidgets tools and present a widget inside an MCP host, or configure an existing ChatWidgets server for a new agent harness.
---

For configuration use the [host recipes](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/blob/master/Sample/BbQ.ChatWidgets.Sample.Portable/HARNESSES.md). Check whether the adapter is a source preview before suggesting a package install. Keep reviewer credentials outside agent configuration.

For an existing server, discover tools first. Use `list_workflows` for capabilities and `list_widgets` for the compact catalogue. Call `describe_widget` only for the requested type. Use `render_widget` for entries with `canRender` and follow the schema and restrictions it returns. A card or progress bar uses the literal passive action `display`. Avoid external images and invented buttons.

Use the server's tool results even if the host has no embedded view. Report available choices and current state in text. If a tool returned an error, surface the actual error and refresh state when needed. For an existing interaction, inspect its ID before offering choices. Only start a new session when the user wants a new decision.
