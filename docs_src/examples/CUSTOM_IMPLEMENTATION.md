# Stream chat and widget updates

## Stream a chat reply

Send the same message body used for chat to `POST /api/chat/stream/message`. Read complete SSE frames before parsing JSON. A network read can end in the middle of a UTF-8 character, a JSON value or a frame. Display intermediate content as it arrives, then render the widgets on the final turn. Structured-response mode buffers the model's JSON until validation completes. [React streaming page](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/blob/master/Sample/BbQ.ChatWidgets.Sample.React/ClientApp/src/pages/StreamingChatPage.tsx)

## Subscribe to a widget stream

A widget stream uses a separate GET endpoint. In a view that already owns a `WidgetManager`, attach a stream manager to it.

```typescript
import { WidgetManager, WidgetSseManager } from '@bbq-chat/widgets';

const container = document.querySelector('#widgets');
if (container) {
  const manager = new WidgetManager({ container });
  const stream = new WidgetSseManager(manager);
  stream.connect('/api/chat/widgets/streams/clock-stream/events');
  // Call stream.disconnect() when the view unmounts.
}
```

Use `IWidgetSseService.PublishEventAsync` with a protocol event for snapshot and revision-based updates. For a custom payload stream, the clock sample calls `PublishAsync(streamId, payload, validator)` and its client handles the payload. [Clock publisher](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/blob/master/Sample/BbQ.ChatWidgets.Sample.Shared/Services/ClockPublisher.cs) · [Clock client](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/blob/master/Sample/BbQ.ChatWidgets.Sample.React/ClientApp/src/pages/SseClockPage.tsx)
