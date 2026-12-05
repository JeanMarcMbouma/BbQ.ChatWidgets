# BbQ.ChatWidgets.Reporting.Live

Add this package to an ASP.NET Core host to dispatch reporting queries to registered datasets. Register a `LiveScopeResolver` that maps the authenticated principal to a tenant and user, an `IReportingStore`, and `services.AddLiveReporting<TDataset>()` for each handler. Call `app.MapBbQReporting()` to map the existing authenticated endpoints.

Implement `ILiveDataset` for aggregates, `ILiveGridDataset` for server paging, and `ILiveInputDataset` for dynamic choices. Return a null catalog entry when the caller cannot access the dataset. Apply the resolved tenant and user to every data and option query. Advertise only operations the handler implements. Count and sort the complete filtered grid before paging, use a unique tie-breaker, and honor the supplied bounds and cancellation token.

The repository includes [SQLite and local HTTP integration examples](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/tree/master/Sample/BbQ.ChatWidgets.Sample.Reporting). Existing reporting consumers can continue using their current providers.
