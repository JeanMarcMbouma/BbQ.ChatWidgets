# Reporting with Angular, .NET and ChatWidgets

Run a built-in report or dashboard over sample orders, then build your own from the same dataset. A report has one tile and a dashboard can combine up to eight. Choose the widget, metric, grouping, and date range for each tile. Reorder the tiles before saving. Save a custom definition, reopen it, and edit it. The built-in definitions can be used as starting points.

ChatWidgets renders the dashboard, shared filters, charts, timelines, tables, metrics, and grids. Open **Reporting widget gallery** for examples. Tiles with the same query share one data source and can be filtered together. The sample scatter plot uses result position as its X coordinate. The timeline uses the dates from the day grouping. The sample uses Angular, ASP.NET Core, and the existing ChatWidgets packages. It requires no chart library, reporting server, database, AI provider, or API key.

## Run the sample

Open **Order value analysis** to see how the same daily order values look as a running total, a ranked contribution chart, and a frequency distribution. All three chart types are also available in the editor.

Open **Order value over time** to compare the same daily values as a time-series line, area, step, and column chart. Select a point or column to inspect its source row.

The sample opens **Order comparison** over the same 2,400 orders as the paged Warehouse operations grid. It includes clustered daily columns, a status doughnut, a warehouse target line, a bubble plot sized by order value, and an item-count histogram built from weighted bins.

Choose a warehouse, set the business date range, or change the value display scale to rerun the dashboard. Click or use Enter on a warehouse bar or bubble to filter the charts and order details together. The value scale leaves order counts and item-count bands unchanged. Use **Clear all filters** to restore the sample defaults.

Open **Edit dashboard** and add **Channel** under **Report filters**. Give it a display label, move it above or below Warehouse, and save a copy. Open the saved dashboard to see the same filters in that order. Choose a channel to update the charts and grid.

Open **Order fulfilment grid** for a 96-order register. Search by customer or order, group by warehouse or status, sort numerically by units or value, choose visible columns, select across pages, and export the matching rows. Review notes are editable for the current preview. The fixture resets those edits when the report runs again.

Open **Warehouse operations** for the server-paged variation. It has 2,400 orders in the default demo tenant. Search, sort, or filter by warehouse, channel, or status and page through the full result without loading all rows into the browser. Row selections follow stable order keys across pages.

Click a chart mark or click a grid row to open the host application's details dialog. The **View** button on the row offers the same action by keyboard. Row checkboxes still control selection.

Use the .NET 10 SDK, .NET 8 runtime and Node.js 22.12+ or 24. Build the workspace packages from the repository root.

```sh
npm --prefix js ci
npm --prefix js run build
npm --prefix js-angular ci
npm --prefix js-angular run build
```

From this sample directory, build the client and run the host.

```sh
npm --prefix ClientApp ci
npm --prefix ClientApp run build
dotnet run
```

The project in this directory serves the Angular build from `wwwroot` and uses the reporting API from `BbQ.ChatWidgets` and the workspace from `@bbq-chat/widgets-angular`. The launch profile sets the Development environment and binds to loopback over HTTP. Open [http://127.0.0.1:5107](http://127.0.0.1:5107). If you override the URL with `dotnet run -- --urls`, set `REPORTING_SAMPLE_URL` to the same URL when running the API tests.

The host stops on startup outside Development. It uses fixture identities and stores saved definitions in memory for the life of the process. The browser sample sends the demo account header automatically. The reporting module gets identities from the ASP.NET Core principal.

## Integrate with an existing app

See the [reporting integration guide](../../docs_src/widgets/REPORTING.md) for service registration, mounting the packaged Angular workspace, and building a custom viewer. The sample's [Program.cs](Program.cs) and [main.ts](ClientApp/src/main.ts) show the application-specific data, persistence, and authentication setup.

Presets and saved definitions use the same query contract. Definitions contain stable dataset, metric, and grouping IDs and inclusive dates. The backend validates these against the caller's catalog. Snapshot execution caps requests at 366 days and results at 100 rows. Paged grids request bounded slices from the source.

### Add typed inputs to a dataset

The sample catalog advertises a Boolean `pending` filter and an integer `scale` parameter for Orders. It advertises a text `warehouse` filter and a business calendar for Order fulfilment. Define these with `ReportDataset.Inputs` and `ReportDataset.Calendar`. A query's optional `Inputs` array contains input IDs and typed scalar values. The source receives the validated selections and any advertised defaults when executing a query or page.

Use fixed options for values such as a display scale. Implement `IReportingInputSource` to resolve choices from the authenticated scope and date interval. The JavaScript and Angular reporting clients expose `inputOptions` for the scoped options endpoint. The workspace should show the option label and submit the value with its original type. Apply the effective filters when querying the data and apply display parameters when computing result values.

The backend supports up to 16 inputs per dataset and validates the submitted IDs, types and values. The options endpoint returns at most 200 choices. Use a date period that exposes a manageable number of choices. Implement `IReportingInputValidationSource` to check an exact scoped selection without enumerating the list during query execution. `ReportCalendar` can set a smaller inclusive date range and supply the source's current day for relative date presets.

### Compose a custom workspace

Use `ReportingClient` with a host-authenticated transport, or use the Angular `ReportingApi` with the host's HTTP interceptors. Keep the active view, shared inputs and dates in host state. Apply that state to the selected definition and compose widgets from the API calls.

```ts
import {
  ReportingClient, applyReportingState, composeReportingSnapshot,
  reportingDatePreset, setReportingInput,
} from '@bbq-chat/widgets';

const client = new ReportingClient();
const catalog = await client.catalog();
const dataset = catalog.datasets.find(item => item.id === 'fulfilment');
const warehouse = dataset?.inputs?.find(input => input.id === 'warehouse');
const preset = catalog.presets.find(item => item.id === 'fulfilment-grid');

if (!preset || !dataset?.calendar || !warehouse) {
  throw new Error('The order fulfilment report is unavailable.');
}

const dates = reportingDatePreset(dataset.calendar, 7);
if (!dates) throw new Error('Choose a report date range.');

const choices = await client.inputOptions({ dataset: dataset.id, input: warehouse.id, ...dates });
const state = setReportingInput({ dates }, warehouse, choices[0]?.value);
const definition = applyReportingState(preset.definition, catalog, state);
const snapshot = await composeReportingSnapshot(definition, catalog, query => client.run(query));
```

Render the snapshot using the widget host for your framework. For a server-paged grid, pass the effective tile query to the paged grid component and exclude that tile from snapshot composition. `applyReportingAction` can map a chart or grid action to a declared filter using its result field. Recompose from the original preset after the shared state changes so clearing a choice restores the authored selection. Custom layouts, view navigation and URL synchronization belong to the host.

Angular exports `ReportingControlsComponent` for a custom filter rail. Mount it with the catalog inputs, calendar and current state, then handle `stateChange`. The packaged workspace exposes `reportingState` and `selectedReport` inputs, with `reportingStateChange` and `selectionChange` outputs. A router host can restore these inputs from its route and write updated state back to the URL.

### Configure a tile's presentation

Set `ReportTile.Presentation` on the server, or `presentation` on the TypeScript definition, to bind the renderer to named result fields. Declare additional result fields in the selected metric or grouping's columns and return their scalar values in `ReportRow.Fields`. The standard `label`, `value`, `x` and `date` bindings are available by default.

| Visual | Presentation settings |
| --- | --- |
| Clustered bars or time columns | Use `seriesField` for one series value per result row, or use `series` to bind separate numeric fields with legend labels. |
| Date chart | Use `dateField` for the date coordinate and `dateAxisLabel` for a caption such as Business date. |
| Bubble plot | Use a scatter tile and bind `xField`, `valueField` and a nonnegative `sizeField`. |
| Doughnut | Use a pie tile with `pieHole` between 0.2 and 0.8. |
| Pre-aggregated distribution | Use a histogram with `xField` for the lower bin edge, `binWidth` for the uniform width and `valueField` for the observation count. |

Set `referenceLines` on a quantitative axis with a label and either a numeric `value` or a `field` that supplies the same numeric value across the plotted rows. A field-bound guide can reflect the caller's query parameters. The renderer also exposes chart data in text.

For example, a status share tile can be displayed as a doughnut without changing its query.

```ts
import type { ReportingTile } from '@bbq-chat/widgets';

const share: ReportingTile = {
  title: 'Order status share',
  view: 'pie',
  query: { dataset: 'orders', metric: 'count', groupBy: 'status', from: '2026-11-01', to: '2026-11-14' },
  presentation: { pieHole: 0.52 },
};
```

An optional `InputBinding` or `inputBinding` names an advertised filter and the result field that provides its typed value. A custom workspace can pass that binding and the emitted action to `applyReportingAction`.

## Verify

With the sample running, run `node --test tests/api.test.mjs`. The checks cover built-in definitions, scoped results, private saved dashboards, custom reports, and invalid queries.

Open **Reporting widget gallery**, filter orders by status, and check that the bar and pie update together. Search, sort, and page through the data grid. Create a custom dashboard with a filter and chart using the same query, reorder the tiles, save it, and reopen it.

### Layout walkthrough

Open **Order comparison**, then switch from **Overview** to **Warehouse analysis**. The value and trend card is shared, and the comparison card switches between grouped warehouse columns and a weighted histogram. Apply the Warehouse filter, inspect the paged order grid, then open the editor to rename a mode, reorder cards, and save as a new dashboard. Reopen the saved dashboard to see the authored layout.

## Live reporting with local SQLite

For a source checkout use the .NET 10 SDK and .NET 8 runtime. Build the Angular client as above. From this sample directory start the Development host with `dotnet run -- --LiveReporting=true`. Omit the switch for the default fixture. Live mode creates and seeds `bin/live-orders.sqlite` on first use. Open **Local order monitor**, note the chart count for Open and the grid total, then run this in a second terminal:

```sh
curl -X POST -H 'X-Demo-Account: demo' http://127.0.0.1:5107/demo/orders
```

Click **Refresh**. The Open bar and grid total each increase by one. Sort Order number descending to see the returned key first. The writer is registered only in Development live mode. The reporting handler opens read-only connections. It binds values, counts and pages within one read transaction, and uses the order ID to break sort ties. Scope comes from the authenticated principal. The demo account header selects a synthetic principal only in this Development sample.

Run `node --test tests/live.test.mjs` against live mode. The test inserts one synthetic order and checks differences, so it can be repeated. Run `node --test tests/api.test.mjs` against the default fixture host. To pack the optional NuGet, build the project under `BbQ.ChatWidgets.Reporting.Live` in Release and run `dotnet pack` on that project. Only hosts selecting this integration reference it. Register a scoped or singleton `LiveScopeResolver`, a definition store, and `AddLiveReporting<TDataset>()` for each dataset. The handler advertises its authorized catalog and implements aggregate queries, optionally paging and scoped input choices. The existing reporting endpoints validate requests before dispatch.

### Use the same host from React or Blazor

Forward same-origin `/api/reporting` requests from the React development server to the loopback sample. Construct one client per identity and mount the existing workspace:

```tsx
import { ReportingClient } from '@bbq-chat/widgets';
import { ReportingWorkspace } from '@bbq-chat/widgets-react';

const client = new ReportingClient({ fetch: (url, init) => {
  const headers = new Headers(init?.headers);
  headers.set('X-Demo-Account', 'demo');
  return fetch(url, { ...init, headers });
} });
export const LiveOrders = () => <ReportingWorkspace client={client} initialPresetId="local-orders" />;
```

In a Blazor Server host, register a scoped `IReportingWorkspaceClient` using `new ReportingHttpClient(http)` from `BbQ.ChatWidgets.Blazor.Reporting`. Set the host-owned HttpClient's BaseAddress to `http://127.0.0.1:5107` and its Development fixture header to the same account. Render `<ReportingWorkspace Client="@Client" InitialPreset="local-orders" />`. Switch client instances when identity changes. In either workspace, perform the insert above, refresh, select a status and verify that the chart and grid agree. Production hosts should supply their normal authenticated transport.

### Application-owned HTTP service recipe

For a second local example swap the aggregate handler for one backed by an HttpClient. Give the client a fixed loopback BaseAddress in host registration. Run the included stub with `node tests/local-service.mjs` (loopback port 5191). It exposes a POST route at `/local/order-counts`. The stub filters its synthetic orders by both scope fields, dates and selected status, groups and orders by status, and limits the returned rows. Inside the registered handler:

```cs
using var response = await client.PostAsJsonAsync("local/order-counts",
    new { scope.Tenant, scope.User, query.From, query.To,
          Status = query.Inputs?.FirstOrDefault(i => i.Id == "status")?.Value.Text, Limit = limit }, cancellation);
response.EnsureSuccessStatusCode();
return await response.Content.ReadFromJsonAsync<ReportRow[]>(cancellationToken: cancellation)
    ?? throw new InvalidDataException("Expected reporting rows.");
```

Advertise just the status aggregate for this recipe. Keep addresses, authentication and service-specific data mapping in the host. Register the handler with the same `AddLiveReporting<TDataset>()` used by SQLite. Verify a scoped count with each sample identity and stop the local service to exercise the workspace error and Refresh paths.

## Activity timeline and automatic refresh

Build the Angular client as above. To also build the React view, run these commands from the repository root **after** building the Angular sample (its build replaces the web root). The Blazor view builds with the .NET host.

```sh
npm --prefix js-react ci
npm --prefix js-react run build
node Sample/BbQ.ChatWidgets.Sample.Reporting/ActivityDemo/build-react.mjs
cd Sample/BbQ.ChatWidgets.Sample.Reporting
dotnet run -- --LiveReporting=true
```

Open the same Development server in [Angular](http://127.0.0.1:5107/?activity), [React](http://127.0.0.1:5107/activity/react/) or [Blazor](http://127.0.0.1:5107/activity/blazor). Choose **Open** in Report filters. In another terminal run:

```sh
curl -X POST -H 'X-Demo-Account: demo' http://127.0.0.1:5107/demo/ship
```

The next open order ships in a transaction that also appends its activity. Within the next poll, the timeline shows the returned order ID, and the Open chart and grid count both decrease by one. Use `POST /demo/orders` to create another open order. **Live order activity** stops or restarts the feed. The ordinary Angular URL and fixture mode keep their existing manual behavior. The three sample views share one reporting API, writer and database.

The live feature maps `GET /api/reporting/activity` separately from the existing reporting endpoints. Register Data Protection, `LiveScopeResolver`, and an `IReportingActivitySource`, then call `MapReportingActivity()`. All reads resolve the authenticated caller and pass the request cancellation token. Use standard host cookie or bearer authentication. A protected cursor is bound to the tenant and user. The renderer uses its existing authenticated client. Replace the client or recreate the Angular workspace on account changes.

Set the workspace's `activityInterval` (Angular/React) or `ActivityInterval` (Blazor) to 2000 milliseconds to opt in, or omit it to disable polling. Each subscription has one poll at a time. A batch coalesces dataset invalidations; affected charts and grids requery the reporting API with their applied settings. Background activity defers report reads during editing and preserves grid controls. A dropped connection retains the last timeline with a disconnected status and retries with bounded jitter; authorization failures clear the feed. Disposal cancels polling.

The sample retains 256 committed events per scope, displays the most recent 100, and returns at most 100 per poll. A fresh or reset response captures the timeline and continuation in one SQLite transaction. Activity IDs use AUTOINCREMENT and may have gaps. The highest deleted ID per scope records the replay floor, and a database epoch distinguishes recreated databases. A cursor at the floor can continue. Older cursors receive an explicit reset and fresh reports. Events outside retention are unavailable. Production replicas need shared event storage with atomic business writes, consistent retention and scope rules, and shared protected Data Protection keys and application identity.

From this sample directory, `dotnet build -c Release` followed by `python3 tests/activity-replay.py` tests replay, foreign cursors, pruning and database recreation in an isolated temporary database. With a running live host and Python Playwright plus Chromium, `python3 tests/activity-browser.py` verifies the three sample views against synthetic writes. Set `REPORTING_SAMPLE_URL` or `CHROMIUM` to override the default host or browser. This browser check adds synthetic orders to the running sample.

The issue 173 walkthrough ran all three views against one SQLite host. Each showed the shipped order once, advanced the filtered chart and grid together, retained descending page two, returned the displayed order key and chart status on activation, and kept an unsaved title through another event. Additional Angular and React browser checks disconnected the feed, committed three changes, and recovered each event once. An unrelated event issued zero aggregate queries, and a replay burst started one aggregate query before a newer filter superseded it. The Blazor component test also exercises cancellation during a background refresh. These checks cover a single local host.

## Embed the fulfillment dashboard in an application

[Watch the embedded live reporting demo (13-second GIF)](media/embedded-live-reporting.gif). A simulated shipment updates the KPIs, charts and order grid automatically while activity and diagnostics are hidden. The activity panel opens at the end.

The **Dispatch desk** sample embeds a live reporting workspace in a distribution application. Three warehouses book orders across early and late shifts over a fixed seven-day period. The KPIs count open, shipped and overdue open orders. An open order booked before November 12 is overdue in this synthetic scenario. The line groups shipped orders by their booking date, the bars show warehouse backlog, and the register pages through individual scoped orders. Warehouse, shift and status filters apply across the dashboard.

Build the clients as described above, then start the Development host from this directory:

```sh
dotnet run -- --LiveReporting=true --Fulfillment=true
```

Open `/?fulfillment=1` for Angular, `/activity/react/?fulfillment=1` for React, or `/activity/blazor?fulfillment=1` for Blazor. All three read one local SQLite file, `bin/fulfillment.sqlite`. On first use it seeds 10,000 orders for each of three synthetic identities. Fixture mode and the original live order monitor have separate data. Ship an open order with the authenticated Development-only `POST /demo/ship` shown above. The matching register row, KPI and charts update through the existing scoped report endpoints.

The embedded default enables interaction and automatic refresh. The feed and diagnostics panels start hidden. Open **Display settings** to change each independently. Append `&display=operator` to open activity, or `&display=wallboard` for a read-only display. The underlying dashboard and queries are the same. Hosts can use their own settings UI or set the inputs directly:

| Angular / React | Blazor | Effect |
| --- | --- | --- |
| `showActivity` | `ShowActivity` | Show the retained activity timeline. |
| `showDiagnostics` | `ShowDiagnostics` | Show a bounded local event count. |
| `showControls` | `ShowControls` | Enable workspace and grid interaction. |
| `liveRefresh` | `LiveRefresh` | Refresh visible results when the feed invalidates the dataset. |

Supply the existing activity interval when either the timeline or automatic refresh needs it. The sample uses two seconds. Omitting the interval keeps polling off. The host owns identity and presentation preferences. Visibility has no bearing on the server's tenant and owner predicates.

For repeatable browser verification, build the clients and run `dotnet build -c Release` in this directory. With Python Playwright and Chromium installed, run `python3 tests/fulfillment-browser.py`. Set `CHROMIUM` or `DOTNET` to use explicit executables. The check launches a temporary host and database and exercises all three routes on it. Production deployments with multiple hosts require the shared event storage and key configuration described above.

In the issue #175 Chromium walkthrough, a feed outage followed by 100 shipments produced five aggregate reads and one page read per renderer after recovery. The browser sampled every animation frame during recovery: no missing KPI or first grid row and zero pixels of vertical movement for that row in all three runs. Each UI retained ascending page two, recovered 100 distinct authorized order IDs, and kept an unsaved dashboard title through a later shipment. With a report read held open, changing the warehouse from Bristol to Leeds rendered the Leeds KPI and register. These are local single-host measurements.
