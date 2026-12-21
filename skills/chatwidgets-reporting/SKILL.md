---
name: chatwidgets-reporting
description: Build or adapt BbQ.ChatWidgets reporting dashboards, data grids and scoped live datasets in ASP.NET Core, Angular, React or Blazor.
---

Use the [reporting contract](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/blob/master/docs_src/widgets/REPORTING.md) and the host's registered catalogue to find actual dataset names, metrics, dimensions, filters and paging bounds. Preserve the caller's authentication and derive tenant and user from the server.

For live reporting register the application's scope resolver, store and `AddLiveReporting<TDataset>()`. Apply scope to options and details as well as aggregates. Check that a second tenant cannot read the first tenant's data. Compare the summary count with the filtered grid total after refresh.

When presenting results in an agent harness, inspect renderer capabilities first. Use a text summary for unsupported charts. Keep reporting definitions and authoritative data in the application. Include units, filters and time range. Use an explicit action and independent approval for any downstream decision.
