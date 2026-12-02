# Streaming endpoints

| Request | Response |
| --- | --- |
| `POST /api/chat/stream/message` | SSE frames containing a conversation turn. Intermediate turns carry `isDelta: true` and cumulative display text. The final turn carries the resolved widgets. |
| `GET /api/chat/widgets/streams/{id}/events` | Server-pushed events from a widget stream. |
| `POST /api/chat/widgets/streams/{id}/events` | Publishes to a widget stream subject to the host's stream rules. |
| `POST /api/chat/agent` | A JSON response from the configured agent pipeline. |

These paths use the default route prefix. To inspect the message stream, substitute your sample host and port.

```sh
curl -N "$CHAT_BASE_URL/api/chat/stream/message" \
  -H 'Content-Type: application/json' \
  -d '{"message":"Show me a draft review workflow."}'
```

Process complete SSE frames and render the final turn even when it has an empty widget list. In structured-response mode the server buffers the model output and publishes the validated final turn. [Streaming tutorial](../../../docs_src/examples/CUSTOM_IMPLEMENTATION.md)
