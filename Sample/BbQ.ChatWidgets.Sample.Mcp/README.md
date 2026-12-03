# ChatWidgets refund approval as an MCP App

Run the existing £48 simulated order review in an MCP Apps window. The app uses the same React wrapper and ChatWidgets workflow renderer as the web sample. No AI account, API key, payment account, or external service is needed.

## Try it locally

From this directory with Node.js 20.19 or later:

```sh
npm ci --ignore-scripts
npm run build
```

In a local MCP client that supports the MCP Apps extension and stdio servers, register the command `node` with one argument: the absolute path to this directory's `server.mjs`. Use the host's normal local server configuration. Then ask it to run `refund_demo_review` and choose **Review refund**, enter a cancellation reason, and confirm. The example only updates in-memory state for a fictional order.

A text-only client can run the same review tool and see the order summary. It cannot record a decision through that tool. This local example does not include a remote transport or a ChatGPT deployment.

## How the bridge works

- The review tool points to a bundled `ui://` resource and returns the server's workflow step in `structuredContent`.
- The embedded React view renders that step using the existing workflow wizard. Button actions call an app-only MCP tool instead of the web sample's HTTP action endpoint.
- The server owns each simulation's current step and revision. It rejects invalid actions, blank reasons, stale steps and duplicate approval. The in-memory reviews expire after 30 minutes.

App-only tool visibility is a UI/discovery setting, not authorization. A production implementation must authenticate the reviewer, authorize each decision against the exact action, persist decisions, and protect side effects against replay. This example intentionally does none of the real payment work.

## Test

```sh
npx playwright install --with-deps chromium
npm test
```

The tests exercise the real stdio server and a local browser host using the official MCP Apps bridge. They check the text fallback, invalid and repeated choices, and the full approval flow in a sandboxed iframe with direct network access blocked.
