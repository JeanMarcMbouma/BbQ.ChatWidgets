using System.Diagnostics;
using BbQ.ChatWidgets.Agents;
using BbQ.ChatWidgets.Agents.Abstractions;
using BbQ.ChatWidgets.Models;
using BbQ.Outcome;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace BbQ.ChatWidgets.Tests.Agents;

internal static class TriageReplay
{
    internal static async Task<int> RunAsync(Action<string>? report = null)
    {
        using var replay = new Activity("offline replay").Start();
        Activity? trace = null;
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "BbQ.ChatWidgets.Triage",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = activity =>
            {
                if (activity.Parent == replay)
                    trace = activity;
            }
        };
        ActivitySource.AddActivityListener(listener);
        using var services = new ServiceCollection().BuildServiceProvider();

        var cases = new Replay[]
        {
            new("direct", "show totals", Intent.Data, "data", "data", "matched"),
            new("unknown", "help maybe?", Intent.Unknown, null, "help", "no_mapping", "named"),
            new("unregistered", "show totals", Intent.Data, "missing", "help", "unregistered_key", "named"),
            new("concrete", "help maybe?", Intent.Unknown, null, null, "no_mapping", "concrete", Named: null),
            new("missing named outranks concrete", "help", Intent.Unknown, null, null, "no_mapping", "missing_named",
                Named: "absent", Execution: "not_started", Outcome: "no_agent"),
            new("no fallback", "help", Intent.Unknown, null, null, "no_mapping", "none",
                Named: null, Concrete: false, Execution: "not_started", Outcome: "no_agent"),
            // Labelled desired continuations differ, but the legacy classifier sees the identical latest text.
            new("follow-up: select second dataset", "the second one", Intent.Unknown, null, "help", "no_mapping", "named",
                PriorQuestion: "Which dataset?", DesiredIntent: Intent.Data),
            new("follow-up: select second help topic", "the second one", Intent.Unknown, null, "help", "no_mapping", "named",
                PriorQuestion: "Which help topic?", DesiredIntent: Intent.Help),
            new("classifier throws", "test", Intent.Data, null, null, null, Fault: "classifier", Execution: "not_started", Outcome: "exception"),
            new("classifier cancels", "test", Intent.Data, null, null, null, Fault: "classifier", Execution: "not_started", Outcome: "cancelled"),
            new("pre-dispatch event fails", "test", Intent.Data, "data", "data", "matched", Fault: "pre_dispatch", Execution: "not_started", Outcome: "exception"),
            new("handler error", "test", Intent.Data, "data", "data", "matched", Execution: "returned_error", Outcome: "agent_error"),
            new("handler throws", "test", Intent.Data, "data", "data", "matched", Execution: "exception", Outcome: "exception"),
            new("handler cancels", "test", Intent.Data, "data", "data", "matched", Execution: "cancelled", Outcome: "cancelled"),
            new("empty", "", Intent.Unknown, null, null, null, Execution: "not_started", Outcome: "no_message")
        };
        foreach (var row in cases)
        {
            trace = null;
            var registry = new Registry(row);
            var concrete = new Handler(row, "concrete");
            var classifier = new Classifier(row);
            var router = new TriageAgent<Intent>(classifier, registry, _ => row.Requested, row.Named, row.Concrete ? concrete : null,
                eventDispatcher: row.Fault == "pre_dispatch" ? new FailingDispatcher() : null);
            var request = new ChatRequest("offline", services);
            InterAgentCommunicationContext.SetUserMessage(request, row.Message);
            if (row.PriorQuestion is not null)
                request.Metadata["PriorQuestion"] = row.PriorQuestion;

            using var cancellation = new CancellationTokenSource();
            if (row.Outcome == "cancelled")
                cancellation.Cancel();
            try
            {
                var result = await router.InvokeAsync(request, cancellation.Token);
                Check(row.Outcome != "cancelled" && result.IsSuccess == (row.Outcome == "success"), row, "returned outcome");
                if (result.IsSuccess)
                    Check(result.Value.Content == (row.Effective ?? "concrete"), row, "handler response");
            }
            catch (OperationCanceledException ex) when (row.Outcome == "cancelled" && ex.CancellationToken == cancellation.Token) { }

            Check(trace is not null, row, "missing activity");
            void Tag(string name, string? expected) =>
                Check((string?)trace!.GetTagItem("triage." + name) == expected, row, name);
            Tag("requested_key", row.Requested);
            Tag("effective_key", row.Effective);
            Tag("reason", row.Reason);
            Tag("fallback", row.Fallback);
            Tag("execution", row.Execution);
            Tag("outcome", row.Outcome);
            if (row.Outcome is "exception" or "cancelled")
                Tag("stage", row.Fault == "classifier" ? "classification" : row.Fault ?? "execution");
            if (row.Name == "unregistered")
                report?.Invoke($"requested={trace!.GetTagItem("triage.requested_key")} effective={trace.GetTagItem("triage.effective_key")} reason={trace.GetTagItem("triage.reason")}");
            var calls = registry.Data.Calls + registry.Help.Calls + concrete.Calls;
            Check(calls == (row.Execution == "not_started" ? 0 : 1), row, "handler call count");
            if (row.Execution != "not_started")
                Check(InterAgentCommunicationContext.GetRoutedAgent(request) == (row.Requested ?? "unknown"), row, "legacy metadata");
            if (row.DesiredIntent is not null)
                Check(classifier.Input == row.Message && row.Intent != row.DesiredIntent, row, "context-free baseline fixture");
        }
        return cases.Length;
    }

    private static void Check(bool condition, Replay row, string field)
    {
        if (!condition)
            throw new InvalidOperationException($"{row.Name}: unexpected {field}");
    }

    sealed class FailingDispatcher : IAgentEventDispatcher
    {
        public Task DispatchAsync(AgentEvent agentEvent, CancellationToken ct) =>
            agentEvent.EventType == AgentEventType.TriageCompleted ? Task.FromException(new InvalidOperationException()) : Task.CompletedTask;
    }

    enum Intent { Unknown, Data, Help }
    sealed record Replay(string Name, string Message, Intent Intent, string? Requested, string? Effective,
        string? Reason, string? Fallback = null, string? Named = "help", bool Concrete = true,
        string Execution = "success", string Outcome = "success", string? Fault = null,
        string? PriorQuestion = null, Intent? DesiredIntent = null);

    sealed class Classifier(Replay row) : IClassifier<Intent>
    {
        public string? Input { get; private set; }
        public Task<Intent> ClassifyAsync(string input, CancellationToken ct = default)
        {
            Input = input;
            if (row.Fault == "classifier")
            {
                ct.ThrowIfCancellationRequested();
                throw new InvalidOperationException();
            }
            return Task.FromResult(row.Intent);
        }
    }

    sealed class Registry(Replay row) : IAgentRegistry
    {
        public Handler Data { get; } = new(row, "data");
        public Handler Help { get; } = new(row, "help");
        public IAgent? GetAgent(string name) => name switch { "data" => Data, "help" => Help, _ => null };
        public IEnumerable<string> GetRegisteredAgents() => ["data", "help"];
        public bool HasAgent(string name) => GetAgent(name) is not null;
    }

    sealed class Handler(Replay row, string key) : IAgent
    {
        public int Calls { get; private set; }
        public Task<Outcome<ChatTurn>> InvokeAsync(ChatRequest request, CancellationToken ct)
        {
            Calls++;
            ct.ThrowIfCancellationRequested();
            if (row.Execution == "exception")
                throw new InvalidOperationException();
            return Task.FromResult(row.Execution == "returned_error"
                ? Outcome<ChatTurn>.FromError("Rejected", "offline failure")
                : Outcome<ChatTurn>.From(new ChatTurn(ChatRole.Assistant, key)));
        }
    }
}
