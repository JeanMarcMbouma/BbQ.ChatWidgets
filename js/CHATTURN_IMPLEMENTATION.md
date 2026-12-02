# Chat turns in TypeScript

Import the response type from the core package. Raw widget JSON needs deserialization when the consumer expects model instances.

```typescript
import { ChatWidget, type ChatTurn } from '@bbq-chat/widgets';

function readWidgets(turn: Pick<ChatTurn, 'content'> & { widgets?: unknown[] | null }) {
  return (turn.widgets ?? [])
    .map(value => ChatWidget.fromObject(value))
    .filter((widget): widget is ChatWidget => widget !== null);
}
```

Preserve the server-issued thread ID when posting the next message or action. [Working request and render example](../docs_src/GETTING_STARTED.md)
