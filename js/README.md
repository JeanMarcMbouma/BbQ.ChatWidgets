# @bbq-chat/widgets

Turn AI conversations into forms, choices and useful actions. A framework-independent TypeScript library with built-in renderers, custom widget support and live SSE updates. Pair it with `BbQ.ChatWidgets` on .NET or your own backend.

[Decision Rehearsal](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/blob/master/docs_src/guides/DECISION_WORKFLOWS.md#rehearse-a-decision-before-submitting) lets people explore generated workflows before committing to a choice. Use `renderWorkflowWizard` with a preview-enabled step to compare routes before submitting. Custom renderers can inspect a sequence of choice positions with `traceWorkflowRoute(preview, path)`.

```sh
npm install @bbq-chat/widgets
```

```ts
import { ButtonWidget, WidgetManager } from '@bbq-chat/widgets';
import '@bbq-chat/widgets/styles/light';

const container = document.querySelector('#widgets');
if (container) {
  const manager = new WidgetManager({
    container,
    actionHandler: {
      async handle(action, payload) {
        // Send to your application. Validate permissions and payloads on the server.
        console.log(action, payload);
      },
    },
  });
  manager.renderInto(container, new ButtonWidget('Track my delivery', 'track_delivery'));
  // On disposal: manager.detachHandlers(container);
}
```

Supports native ESM, CommonJS and the `/models`, `/renderers`, `/handlers` subpaths. Import themes from `/styles`, `/styles/light`, `/styles/dark` or `/styles/corporate` through your bundler. Use `ChatWidget.fromObject` to deserialize JSON contracts. Custom renderers are trusted code; escape any untrusted content they emit.

Try booking, support and approval examples in the [local playground](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/blob/master/docs_src/guides/PRODUCTION.md). No API key is needed.

[Getting started](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/blob/master/docs_src/GETTING_STARTED.md) · [Widget gallery](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/blob/master/docs_src/widgets/GALLERY.md) · [Production guide](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/blob/master/docs_src/guides/PRODUCTION.md)

### Authored reporting layouts

`resolveReportingLayout(document, state)` resolves selected mode and variant IDs to stable tile indices. `composeReportingSnapshot` accepts the same state through `layoutState` and queries only the selected tiles. Shared queries are deduplicated, and snapshot settings expose resolved placements. Use the native `column` view for categorical columns. Set `presentation.colors` using a series field or category as the key and a six-digit hex color. An optional `darkColor` follows the host's CSS color scheme.
