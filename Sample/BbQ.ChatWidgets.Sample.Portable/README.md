# Rehearse in chat, approve in Blazor

This local simulation uses a fictional £72 desk lamp. Start a damaged-shipment review from an MCP host. Compare replacement, credit and refund. Switch to a second client using the same interaction ID. A human can review the submitted answer separately, approve the exact revision and return a decision receipt to the agent. No model account or payment service is needed.

The sample defines and registers its own workflow in [ShipmentDemo.cs](ShipmentDemo.cs) and [Program.cs](Program.cs). The Interactions package supplies the runtime.

## Build from source

Use the .NET 10 SDK with the .NET 8 runtime, Node 22.12+ and npm. Run these commands from the repository root. The order matters because the .NET host copies the optional HTML from the npm build.

```sh
npm --prefix js ci
npm --prefix js run build
npm --prefix js-mcp ci
npm --prefix js-mcp run build
dotnet build Sample/BbQ.ChatWidgets.Sample.Portable -c Release
```

## Try a decision

Open PowerShell in the repository root. The CLI starts a fresh MCP server process for each command. The default database is `ChatWidgets/demo.sqlite` in the user's local application data directory. Set `CHATWIDGETS_DB` to the same private absolute path in each process if you want an isolated database.

```powershell
$dll = (Resolve-Path 'Sample/BbQ.ChatWidgets.Sample.Portable/bin/Release/net8.0/BbQ.ChatWidgets.Sample.Portable.dll').Path
$cli = 'js-mcp/bin/chatwidgets.mjs'
node $cli --server $dll doctor
node $cli --server $dll widgets
$decision = node $cli --server $dll --json start damaged-shipment | Out-String | ConvertFrom-Json
node $cli --server $dll preview $decision.id
'Broken shade' | node $cli --server $dll resume $decision.id $decision.revision refund --answer-stdin
Write-Output "http://127.0.0.1:5184/review/$($decision.id)"
```

Expect revision 2 and `awaiting_approval`. Rehearsal changes no state. For a different route use a new interaction. The `replacement` action needs delivery instructions and `credit` needs no answer. Only use fictional inputs.

In **another, private PowerShell terminal** start the loopback reviewer. Set the same database path if you overrode the default. Generate distinct disposable secrets. Keep this terminal and the review key outside your agent's context.

```powershell
$env:CHATWIDGETS_AGENT_KEY = [guid]::NewGuid().ToString('N')
$env:CHATWIDGETS_REVIEW_KEY = [guid]::NewGuid().ToString('N')
Write-Output "Local reviewer password $env:CHATWIDGETS_REVIEW_KEY"
dotnet Sample/BbQ.ChatWidgets.Sample.Portable/bin/Release/net8.0/BbQ.ChatWidgets.Sample.Portable.dll --web
```

Open the printed review URL in a browser. Use username `reviewer` and the local reviewer password. Check the selected action and the reason, then approve or cancel the simulation. Return to the first terminal to read the result.

```powershell
node $cli --server $dll inspect $decision.id
```

Compare the resulting status and receipt with the browser. A cancellation also has a receipt. Stop the web process with Ctrl+C and close the private shell when finished.

## Try a different harness

[Setup and manual checklist](HARNESSES.md) includes Codex CLI, Claude Desktop, VS Code Copilot, Cursor and hosted ChatGPT deployment requirements. [Python smoke test](python/README.md) starts two new servers with its own temporary database.

| Client or protocol | Endpoint or mode | What the automated checks exercise |
| --- | --- | --- |
| MCP text and CLI | stdio by default | Tool discovery, text, previews, separate processes, exact retries |
| MCP Apps | `ui://chatwidgets/interaction.html` | Official bridge in sandboxed Chromium, no network access from the frame |
| MCP Streamable HTTP | `/mcp` | Another process reading and changing the same decision |
| [AG-UI](../../BbQ.ChatWidgets.AGUi/README.md) | POST `/ag-ui` | Run events, snapshots and error responses |
| [A2UI 1.0](../../BbQ.ChatWidgets.A2UI/README.md) | GET `/a2ui/{id}`, POST `/a2ui/action` | Basic Catalog surfaces, ordinary actions and stale submissions |
| Blazor Server | `/review/{id}` | Separately authenticated review and matching receipt |

The web host listens on `127.0.0.1` port 5184 (override with `CHATWIDGETS_PORT`). Agent endpoints require `Authorization: Bearer <agent key>`. To test the CLI from another shell, provide only the agent key through `CHATWIDGETS_AGENT_KEY`, then run `node js-mcp/bin/chatwidgets.mjs --url http://127.0.0.1:5184/mcp doctor`. The reviewer uses a separate HTTP Basic credential. Stdio can request the non-sensitive fictional refund reason through form elicitation when supported. The stateless HTTP transport takes explicit answers.

## Run the cross-host tests

```sh
cd js-mcp
npx playwright install --only-shell chromium
npm test
```

The tests use temporary SQLite files, disposable credentials and ephemeral ports. Run the .NET suites with `dotnet test BbQ.ChatWidgets.slnx -c Release -p:SkipClientBuild=true` from the repository root.

## Deployment boundary

The sample models one local user with a separate supervisor interface. Anyone with direct access to the database or the reviewer process can change the simulation. Keep this sample on loopback. The SQLite journal stores answers in plaintext. Use fictional data and protect the directory. The default lifetime is one day. Expiry blocks access, while physical deletion requires the host to schedule `PurgeExpired()`.

For a deployed integration use [the MCP adapter](../../BbQ.ChatWidgets.Mcp/README.md), authenticated identities, tenant-scoped storage, TLS and a separately authorised reviewer. Only enable preview for graphs whose entire future prompts and outcomes the user may see. Keep rights out of request payloads. Use a shared service for geographically separate clients. SQLite here is for local file access. A receipt records a decision. Integrations that execute real actions own external authorisation, transaction handling and deduplication.
