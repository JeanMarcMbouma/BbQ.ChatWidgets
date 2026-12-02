# Basic chat setup

Follow the [getting started example](../GETTING_STARTED.md) to configure the OpenAI adapter, send a message, render its widgets, and submit an action. To see the same exchange in a running React app, open the [sample chat hook](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/blob/master/Sample/BbQ.ChatWidgets.Sample.React/ClientApp/src/hooks/useChat.ts).

## Request and response

With a handler registered for `greet`, an assistant can ask for a name in a form. The client sends the collected fields to `POST /api/chat/action`. Use the thread ID from the preceding response.

```json
{"threadId":"<returned thread ID>","action":"greet","payload":{"name":"Ada","message":"Welcome!"}}
```

The shared sample handler returns a confirmation and a follow-up button. The widget entry in the response has this shape:

```json
{"type":"button","label":"Say Goodbye","action":"farewell"}
```

The action identifier and label are properties of the widget itself. Render the response even when its widget list is empty so the previous controls are cleared.
