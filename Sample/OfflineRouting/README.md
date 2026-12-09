# Offline routing sample

From the repository root, with the .NET 10 SDK and .NET 8 runtime:

```sh
dotnet run --project tests/Triage.NativeAot -c Release
```

The same program can be published and executed as a Linux x64 native binary:

```sh
dotnet publish tests/Triage.NativeAot -c Release -r linux-x64 -o /tmp/triage-native
/tmp/triage-native/Triage.NativeAot
```

Expected lines include:

```text
requested=missing effective=help reason=unregistered_key
data-thread / second -> data
help-thread / second -> help
new / second -> Which dataset or help topic do you mean?
data-thread / help instead -> help
This action is unavailable. Choose a current action. | Counted 17
```

[RoutingSample.cs](RoutingSample.cs) runs a deterministic adapter and an in-memory
host context lookup. In an application, register the result of
`TriageAgent<MyCategory>.CreateStructured(...)` as a scoped `IAgent` for
`/api/chat/agent`. Supply a category-to-key allowlist and a context reader that
looks up the authorized caller's thread. Client metadata is never used as the
context source by the router. The router takes at most 512 UTF-16 code units
of the supplied context. Keep it focused on the pending question. The current
message can change the topic. Use the generated JSON contract pattern for a
provider adapter and pass cancellation through to its request.

For example, a host with a scoped classifier and authorized thread store can wire
its existing services at startup:

```csharp
services.AddScoped<IAgent>(sp =>
    TriageAgent<Topic>.CreateStructured(
        sp.GetRequiredService<HostClassifier>().DecideAsync,
        sp.GetRequiredService<IAgentRegistry>(),
        new Dictionary<Topic, string> { [Topic.Data] = "data", [Topic.Help] = "help" },
        "Which dataset or help topic do you mean?",
        sp.GetRequiredService<AuthorizedThreadStore>().ReadPendingQuestionAsync,
        sp.GetRequiredService<IThreadService>()));
```

Here `HostClassifier` and `AuthorizedThreadStore` are application-defined.
Register the named specialists with the same keys as the allowlist.

The host supplies the clarification text, rendered as a normal assistant turn.
Invalid output, unavailable providers and unresolved configured keys yield
`InvalidDecision`, `ClassifierFailed` and `RouteConfiguration` respectively.
The existing constructor still runs the legacy classifier and fallback policy.

Set `BbQChatOptions.RejectUnknownWidgetActions = true` to reject unregistered
explicit actions submitted to `POST {RoutePrefix}/action` or
`ChatWidgetService.HandleActionAsync`. A rejected click returns a normal
recoverable turn without sending its payload to the model. Registered actions
and generated workflow choices keep their existing dispatch paths. The default
continues to send unknown actions to the conversation. This option is independent
of widget-generation validation.

Routing and strict dispatch do not grant permissions. The host authorizes the
caller and binds approval and idempotent execution to the reviewed revision.
See the [decision workflow guide](../../docs_src/guides/DECISION_WORKFLOWS.md).
