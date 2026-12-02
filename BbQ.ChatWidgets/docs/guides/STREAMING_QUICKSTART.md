# Streaming quick start

Configure the backend using the [getting started guide](../../../docs_src/GETTING_STARTED.md), start the React sample, and open its streaming chat page. Send a message and inspect the `POST /api/chat/stream/message` response in the browser network panel.

Use the [endpoint examples](STREAMING_ENDPOINTS.md) to inspect SSE frames with curl, or follow the [React streaming page](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/blob/master/Sample/BbQ.ChatWidgets.Sample.React/ClientApp/src/pages/StreamingChatPage.tsx) to handle them in a component. Widget lifecycle events have a separate subscription API. [Widget stream walkthrough](../../../docs_src/examples/CUSTOM_IMPLEMENTATION.md)
