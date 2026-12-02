# Chat and widget streaming

The chat service implements `StreamResponseAsync`. The ASP.NET Core middleware writes each returned turn as an SSE data frame. Client applications consume the stream using HTTP POST. For widgets that update independently, use `WidgetSseManager` with a GET subscription to the widget stream.

- [HTTP endpoints and curl example](guides/STREAMING_ENDPOINTS.md)
- [Rendering a stream in a client](../../docs_src/examples/CUSTOM_IMPLEMENTATION.md)
- [Server implementation](../Services/ChatWidgetService.cs)
