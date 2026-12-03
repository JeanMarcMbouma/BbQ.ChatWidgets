# Integration paths

Use the same ASP.NET Core chat endpoints with any of the following clients. The server returns text and widget states in a `ChatTurn`. Render ordinary widgets and workflow snapshots separately. Forward each action with the thread ID issued by the server. [Backend and browser setup](GETTING_STARTED.md)

| Client | Package | Rendering entry point | Runnable implementation |
| --- | --- | --- | --- |
| JavaScript or TypeScript | `@bbq-chat/widgets` | Deserialize each widget with `ChatWidget.fromObject`, then call `WidgetManager.renderInto`. | [Browser walkthrough](GETTING_STARTED.md#render-a-turn-and-submit-the-next-choice) |
| React | `@bbq-chat/widgets-react` and `@bbq-chat/widgets` | Render with `WidgetRenderer`. Pass actions to your chat handler. | [Basic chat](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/blob/master/Sample/BbQ.ChatWidgets.Sample.React/ClientApp/src/pages/BasicChatPage.tsx) |
| Angular 17+ | `@bbq-chat/widgets-angular` and `@bbq-chat/widgets` | Import the standalone `WidgetRendererComponent`. Bind `[widgets]` and handle `(widgetAction)`. | [Angular chat service](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/blob/master/Sample/BbQ.ChatWidgets.Sample.Angular/ClientApp/src/app/services/chat.service.ts) |
| Blazor | `BbQ.ChatWidgets.Blazor` | Render a `WidgetRenderer` for each widget and handle `OnAction` in an interactive component. | [Basic chat component](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/blob/master/Sample/BbQ.ChatWidgets.Sample.Blazor/Components/Pages/BasicChat.razor) |

## Existing applications

In an ASP.NET Core application, call `AddBbQChatWidgets` during service registration and `MapBbQChatEndpoints` on the built app. If DI already provides an `IChatClient`, the chat service can resolve it directly. When supplying `ChatClientFactory`, return the configured provider client. [Configuration](guides/CONFIGURATION.md)

For an application with a different backend, the TypeScript renderer also accepts locally constructed widgets. To consume .NET chat workflows, forward messages and actions to the ASP.NET Core service and preserve its thread ID. [Decision workflows](guides/DECISION_WORKFLOWS.md)

## Native AOT and trimming

[Set up source-generated JSON contracts](guides/NATIVE_AOT.md) for your application's custom widgets and action payloads. Validate the published host, not just a development build.
