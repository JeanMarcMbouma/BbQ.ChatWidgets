# @bbq-chat/widgets-mcp

This package bundles an MCP Apps view and a command-line client for the [ChatWidgets MCP server](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/tree/master/BbQ.ChatWidgets.Mcp). It requires Node 22.12 or newer and the core `@bbq-chat/widgets` 1.4.x or compatible 1.x package.

## Install the preview

```sh
npm install @bbq-chat/widgets@next @bbq-chat/widgets-mcp@next
```

## Use the view

Use a workflow name returned by `list_workflows`. This example assumes the host registered `draft`.

```js
import { createInteractionView } from '@bbq-chat/widgets-mcp';

const view = createInteractionView(root, (name, args) =>
  client.callTool({ name, arguments: args })
);
view.show(await client.callTool({
  name: 'start_workflow',
  arguments: { workflow: 'draft' }
}));
```

Create one view per tool display. Omit the callback for a read-only surface. The exported `interactionSchema` validates version 1.0 snapshots. Unknown versions fall back to tool text. The bundled view uses the host's MCP Apps bridge, detects server tool support and does not fetch resources directly. It renders workflow steps, local rehearsal, passive cards and progress bars. Human-only choices go to the review host.

Load the prebundled HTML in a server with `import.meta.resolve('@bbq-chat/widgets-mcp/interaction.html')` or copy `dist/interaction.html` to the host build. Serve this trusted file as `text/html;profile=mcp-app`. Keep tokens and credentials out of the resource.

## Use the CLI

Run `chatwidgets --help` from an installed package or `node js-mcp/bin/chatwidgets.mjs --help` from a checkout. The CLI launches a trusted local .NET assembly with `--server`, or connects to an HTTPS or IPv4 loopback MCP server with `--url`. Only send the agent key to a trusted endpoint. Supply answers on standard input using `--answer-stdin`. Each resume prints a request ID on stderr for exact retries.

The [portable sample](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/tree/master/Sample/BbQ.ChatWidgets.Sample.Portable) covers building, testing and reviewing a complete interaction.
