# Python MCP smoke client

From the repository root with .NET 8 runtime, a recent .NET SDK and an activated Python 3.12+ virtual environment:

```sh
dotnet build Sample/BbQ.ChatWidgets.Sample.Portable -c Release
python -m pip install -r Sample/BbQ.ChatWidgets.Sample.Portable/python/requirements.txt
python Sample/BbQ.ChatWidgets.Sample.Portable/python/smoke.py Sample/BbQ.ChatWidgets.Sample.Portable/bin/Release/net8.0/BbQ.ChatWidgets.Sample.Portable.dll
```

The script uses the official Python MCP SDK over stdio. It discovers and starts a damaged shipment review, previews outcomes, shuts down the .NET process and resumes the same ID in another process. It requests credit twice using one request ID and verifies the same pending decision comes back. An attempted approval must be rejected without changing the revision.

Both processes share an isolated temporary SQLite file that is removed on exit, even if you already set `CHATWIDGETS_DB`. This checks the text and structured tool responses. It needs no browser or model account.

A successful run exits with code 0 and prints the following final line.

```text
Resumed after restart. Retry was idempotent and agent approval was blocked.
```
