---
name: chatwidgets-testing
description: Verify a ChatWidgets interaction adapter, harness integration or portable workflow change with the repository's cross-process tests.
---

Use a disposable absolute SQLite path and fictional answers. Build in this order from the repository root.

```sh
npm --prefix js ci
npm --prefix js run build
npm --prefix js-mcp ci
npm --prefix js-mcp run build
dotnet build Sample/BbQ.ChatWidgets.Sample.Portable -c Release
npm --prefix js-mcp test
```

Use the Playwright version installed in js-mcp to install Chromium headless shell if needed. Run the focused .NET test projects under tests/Interactions.Tests, tests/Mcp.Tests and tests/Adapters.Tests. The Python smoke client exercises a second process.

Verify discovery, a text fallback, rehearsal without mutation, stale revisions, reviewer isolation, and matching terminal receipts. A passing local sandbox establishes bridge compatibility only. Record the host, version, transport, interaction ID and observed outcome for each live check. Avoid real purchases, refunds or outbound messages during testing.
