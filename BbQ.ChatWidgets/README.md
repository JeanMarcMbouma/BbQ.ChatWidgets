# BbQ.ChatWidgets for ASP.NET Core

Add interactive widgets to an AI chat, or expose application data through the reporting API. This package targets .NET 8 and includes the widget models, serialization, server renderers, and ASP.NET Core services and endpoints.

## Install

```sh
dotnet add package BbQ.ChatWidgets
```

## Connect an AI chat

Register `AddBbQChatWidgets` with an application-provided `IChatClient`, then map `MapBbQChatEndpoints` in your ASP.NET Core host. Configure authentication, conversation storage, and the widget actions your application supports. See the [ASP.NET Core integration example](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/blob/master/docs_src/INTEGRATION_PATHS.md) and the [widget catalog](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/blob/master/docs_src/widgets/README.md).

[Decision Rehearsal](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/blob/master/docs_src/guides/DECISION_WORKFLOWS.md#rehearse-a-decision-before-submitting) lets people explore generated workflows before committing to a choice. Set `EnableWorkflowPreviews` on the chat options to include reachable future steps in generated workflow snapshots. Enable only when the viewer may read every branch. Use `WorkflowPreview.Create` for standalone analysis.

## Supply JSON contracts for custom widgets and actions

The built-in widgets, chat turns, and widget stream events use source-generated JSON metadata. For application-defined types, declare a context and pass it to the chat service and typed action registration.

```csharp
builder.Services.AddBbQChatWidgets(options =>
{
    options.WidgetRegistryConfigurator = registry => registry.Register(new ApprovalWidget("Approve", "approve"));
    options.WidgetJsonTypeInfoResolver = AppJsonContext.Default;
});
builder.Services.AddWidgetActionHandler<ApprovalAction, ApprovalPayload, ApprovalHandler>(
    ServiceLifetime.Scoped, AppJsonContext.Default.ApprovalPayload);

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    NumberHandling = JsonNumberHandling.AllowReadingFromString)]
[JsonSerializable(typeof(ApprovalWidget))]
[JsonSerializable(typeof(ApprovalPayload))]
internal partial class AppJsonContext : JsonSerializerContext { }
```

Use `Serialization.CreateOptions(registry, AppJsonContext.Default)` for standalone serialization with a specific registry. When JSON reflection is disabled, supply generated contracts for types carried through `object` values as well.

## Add a decision workflow

Ask the assistant to guide a user through a review. It can generate the steps during chat, and the server renders each choice as a button or a form. For business approvals, define the routes in C#, evaluate submitted payloads and persist the resulting decision in your application. [Decision workflow guide](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/blob/master/docs_src/guides/DECISION_WORKFLOWS.md)

## Expose reports and dashboards

Implement `IReportingSource` for the catalog, presets and queries, and `IReportingStore` for saved definitions. Apply the caller's scope in the data source and store. The reporting endpoints run independently of the chat services.

```csharp
using BbQ.ChatWidgets.Reporting;

// In the host's service registration.
builder.Services.AddBbQReporting<OrdersReportingSource, DatabaseReportStore>();

// After building the web app and configuring its authentication.
app.MapBbQReporting(policy: "CanUseReporting");
```

The default reporting route is `/api/reporting`. A dataset can declare typed inputs and a calendar. The API validates queries and tile bindings against the caller's catalog. Implement `IReportingInputSource` for scoped choices and `IReportingGridSource` for server paging.

## Choose a renderer

- [Blazor components](https://www.nuget.org/packages/BbQ.ChatWidgets.Blazor)
- [JavaScript and TypeScript](https://www.npmjs.com/package/@bbq-chat/widgets), [Angular](https://www.npmjs.com/package/@bbq-chat/widgets-angular), or [React](https://www.npmjs.com/package/@bbq-chat/widgets-react)

See the [reporting integration guide](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/blob/master/docs_src/widgets/REPORTING.md) and the [runnable reporting sample](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/tree/master/Sample/BbQ.ChatWidgets.Sample.Reporting).

### Authored reporting layouts

From 1.2.2, `ReportDefinition.Layout` describes optional named modes with ordered placements and card variants. Give each participating `ReportTile` a stable `Id`. The stock catalog advertises `capabilities.layouts`. The stock save API validates references and spans before calling the host store. Serialize the full definition to preserve these fields. Existing provider interfaces and constructors remain usable. An older editor cannot overwrite a saved layout by omitting it. Use the explicit `removeLayout=true` query option on an authorized update to remove the layout.
