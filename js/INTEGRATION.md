# Integrate the JavaScript renderer

The framework-independent renderer accepts `ChatWidget` instances. To connect it to a .NET chat, deserialize wire objects with `ChatWidget.fromObject`, render a turn into a dedicated element and supply an action handler that posts the selected action, payload and thread ID. [Working browser example](../docs_src/GETTING_STARTED.md#render-a-turn-and-submit-the-next-choice)

## Mount a widget view

Applications that already own their message transport can supply a callback. Return a cleanup function so the host component can detach listeners when it unmounts.

```typescript
import { ChatWidget, WidgetManager } from '@bbq-chat/widgets';
import '@bbq-chat/widgets/styles/light';

export function mountTurn(
  element: Element,
  wireWidgets: unknown[],
  submit: (action: string, payload: unknown) => Promise<void>
) {
  const manager = new WidgetManager({ container: element, actionHandler: { handle: submit } });
  const widgets = wireWidgets.map(value => ChatWidget.fromObject(value))
    .filter((widget): widget is ChatWidget => widget !== null);
  manager.renderInto(element, widgets);
  return () => manager.detachHandlers(element);
}
```

A Vue component can mount this view after the container ref becomes available and call the returned function during unmount. In plain JavaScript, run cleanup before removing the container. To replace a turn within an existing manager, call `renderInto` on the same container with the new list, including an empty list for a terminal step.

## Use a native framework renderer

- React applications can use `WidgetProvider` and `WidgetRenderer`, including native forms and action callbacks. [React examples](../js-react/README.md)
- Angular applications can import the standalone `WidgetRendererComponent` and bind `[widgets]` and `(widgetAction)`. [Angular examples](../js-angular/README.md)
- For real-time widget updates, use `WidgetSseManager` with the mounted manager. [Streaming walkthrough](../docs_src/examples/CUSTOM_IMPLEMENTATION.md)
