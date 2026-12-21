# Try the shipment workflow in different hosts

Use fictional data. The local sample maps all clients to a single demo owner. It deliberately accepts the same interaction ID across local processes that share a private SQLite file. Only give trusted harnesses access to that file. A process with direct access to the database can bypass the sample's application controls.

## Build once

Run from the repository root with Node 22.12+, a .NET 10 SDK and the .NET 8 runtime. Build the HTML before the host so the app resource is included.

```sh
npm --prefix js ci
npm --prefix js run build
npm --prefix js-mcp ci
npm --prefix js-mcp run build
dotnet build Sample/BbQ.ChatWidgets.Sample.Portable -c Release
node js-mcp/bin/chatwidgets.mjs --server Sample/BbQ.ChatWidgets.Sample.Portable/bin/Release/net8.0/BbQ.ChatWidgets.Sample.Portable.dll doctor
```

Expect eight tools, no missing names and `ui://chatwidgets/interaction.html`. This is a protocol check. Actual display and approval prompts depend on the host, its version and organisational policies.

Replace `/work/BbQ.ChatWidgets` and `/private/chatwidgets` below with absolute paths on the machine running the harness. On Windows use forward slashes in JSON, for example `D:/Dev/BbQ.ChatWidgets` and `C:/Users/me/AppData/Local/ChatWidgets`. Use the same database path in the reviewer host. Keep it private and outside source control. The harness must be able to find `dotnet`, or use the executable's absolute path.

## Codex CLI

Use the [Codex MCP configuration command](https://developers.openai.com/codex/mcp). This adds a user configuration entry. Check for an existing server named `chatwidgets` before adding it.

```sh
codex mcp add chatwidgets --env "CHATWIDGETS_DB=/private/chatwidgets/demo.sqlite" -- dotnet "/work/BbQ.ChatWidgets/Sample/BbQ.ChatWidgets.Sample.Portable/bin/Release/net8.0/BbQ.ChatWidgets.Sample.Portable.dll"
codex mcp get chatwidgets --json
```

Start a new session and use the text workflow below. Remove this entry later with `codex mcp remove chatwidgets`.

## Claude Desktop and Cursor

Merge this entry with any existing `mcpServers` object. Restart or reload the host and check that the server is connected.

- In [Claude Desktop](https://modelcontextprotocol.io/docs/develop/connect-local-servers), use Settings → Developer → Edit Config to open `claude_desktop_config.json`.
- For the local [Cursor editor](https://cursor.com/docs/context/mcp), use `~/.cursor/mcp.json` or a private project configuration at `.cursor/mcp.json`.

```json
{
  "mcpServers": {
    "chatwidgets": {
      "command": "dotnet",
      "args": ["/work/BbQ.ChatWidgets/Sample/BbQ.ChatWidgets.Sample.Portable/bin/Release/net8.0/BbQ.ChatWidgets.Sample.Portable.dll"],
      "env": { "CHATWIDGETS_DB": "/private/chatwidgets/demo.sqlite" }
    }
  }
}
```

## VS Code with the Copilot harness

Use the [portable Copilot configuration](https://code.visualstudio.com/docs/agents/reference/mcp-configuration) in `$COPILOT_HOME/mcp-config.json` (default `~/.copilot/mcp-config.json`) or a private workspace-root `.mcp.json`. Older editor-managed `.vscode/mcp.json` uses a different schema.

```json
{
  "mcpServers": {
    "chatwidgets": {
      "type": "stdio",
      "command": "dotnet",
      "args": ["/work/BbQ.ChatWidgets/Sample/BbQ.ChatWidgets.Sample.Portable/bin/Release/net8.0/BbQ.ChatWidgets.Sample.Portable.dll"],
      "env": { "CHATWIDGETS_DB": "/private/chatwidgets/demo.sqlite" },
      "tools": ["*"]
    }
  }
}
```

Review the executable and workspace trust prompt before starting. The tools list exposes the server's tools to Copilot. Normal tool-call confirmations still apply.

## ChatGPT over HTTPS

Use a separate hosted deployment. Keep the sample's single-user loopback server private. Never send the database, agent key or reviewer credentials to a harness.

1. Deploy an authenticated [Streamable HTTP adapter](../../BbQ.ChatWidgets.Mcp/README.md#register-streamable-http) with the bundled HTML on a public HTTPS endpoint such as `https://example.org/mcp`. Bind the interaction scope and subject to validated claims. Require a separately authenticated reviewer surface for approvals.
2. Follow [OpenAI's OAuth 2.1 guidance](https://developers.openai.com/plugins/build/auth) for protected resource metadata, authorization server discovery, client registration, resource indicators and authorization code with PKCE. Verify access tokens, audience and scopes per request. Configure tool authorization metadata for the deployment.
3. In an eligible workspace, follow [Connect and test your plugin](https://developers.openai.com/plugins/deploy/connect-chatgpt) to add the custom MCP server URL, configure OAuth and connect. Use a dedicated test tenant. Exercise the flow entirely against that deployment. Local SQLite IDs are independent of the hosted database.

## Manual compatibility checklist

Record client version, deployment, transport, UI availability and results. Use one fresh review per independent test.

- Discover `list_workflows` and `list_widgets`. Ask the agent to run `start_workflow` with `{"workflow":"damaged-shipment"}` once, report the ID and revision, then wait.
- Confirm an interactive wizard where supported. In a text-only client, verify that the result names the choices and required inputs.
- Ask a second authorised host using the same store and identity to call `preview_outcomes` and `inspect_workflow` for that ID. Confirm the revision stayed unchanged.
- Pick **Request £10 credit** or ask for `resume_workflow` with the current ID, revision, action `credit` and a fresh request ID. Expect `awaiting_approval`. Repeating the identical request must leave the revision unchanged.
- Verify that requesting `approve` via MCP with the current revision returns `approval_required`. Have the human open that ID in the separate Blazor reviewer and approve the simulation.
- Inspect from the first host. Check that the completed status and receipt agree with the reviewer after a reconnect.
- Start separate replacement and refund simulations. Use fictional answers. Verify that missing answers never advance the decision and that cancelling a form prompt leaves the revision unchanged. A refund requires supervisor review.
