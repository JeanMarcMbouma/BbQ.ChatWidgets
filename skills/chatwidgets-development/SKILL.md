---
name: chatwidgets-development
description: Integrate BbQ.ChatWidgets into a .NET chat service or a JavaScript, React, Angular or Blazor frontend. Use for application development and widget contracts.
---

Inspect the host's installed versions and existing chat endpoints. Prefer its existing model provider, widget registry and registered actions. Start from the [integration guide](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/blob/master/docs_src/INTEGRATION_PATHS.md).

- For ASP.NET Core configure `AddBbQChatWidgets` with the application's `IChatClient` and map `MapBbQChatEndpoints`. Preserve the host's authentication and thread ownership checks.
- Resolve the registered widget definition before generating an example. Use its discriminator, exact fields and an application-issued action. A valid layout does not grant permission to execute that action.
- Handle returned `widgets` and `workflows` separately. Replace workflow snapshots by ID. Use `widgetGeneration` diagnostics when present to distinguish rejected or missing UI from prose claiming success.
- For streaming, retain the existing revision reconciler. A gap requires a fresh snapshot. Test a normal submission and a rejected action. Verify that the consuming application loads the correct styles and that a stream update does not duplicate the wizard.
