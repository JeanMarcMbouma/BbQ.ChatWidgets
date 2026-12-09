using System.Text.Json;
using System.Text.Json.Serialization;
using BbQ.ChatWidgets.Abstractions;
using BbQ.ChatWidgets.Agents;
using BbQ.ChatWidgets.Agents.Abstractions;
using BbQ.ChatWidgets.Extensions;
using BbQ.ChatWidgets.Models;
using BbQ.ChatWidgets.Services;
using BbQ.Outcome;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace BbQ.ChatWidgets.Sample.OfflineRouting;

internal static class RoutingSample
{
    enum Topic { Data, Help, Private, Missing }
    public static async Task RunAsync()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddBbQChatWidgets(o =>
        {
            o.RejectUnknownWidgetActions = true;
            o.ChatClientFactory = _ => new OfflineClient();
        });
        services.AddWidgetActionHandler<Count, CountPayload, CountHandler>(ServiceLifetime.Scoped, SampleJson.Default.CountPayload);
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var registry = new Routes();
        var history = new Dictionary<string, string> { ["data-thread"] = "Which dataset?", ["help-thread"] = "Which help topic?",
            ["long"] = new string('a', 2048) };
        var router = TriageAgent<Topic>.CreateStructured(Decide, registry, new Dictionary<Topic, string>
        {
            [Topic.Data] = "data", [Topic.Help] = "help", [Topic.Missing] = "absent"
        }, "Which dataset or help topic do you mean?",
            (thread, _) => Task.FromResult(history.GetValueOrDefault(thread ?? "")));

        await Turn("data-thread", "second", "data");
        await Turn("help-thread", "second", "help");
        await Turn("new", "second", "Which dataset or help topic do you mean?");
        await Turn("data-thread", "help instead", "help");
        await Turn("long", "second", "Which dataset or help topic do you mean?");
        await Turn("new", "malformed", null, "InvalidDecision");
        await Turn("new", "private", null, "InvalidDecision");
        await Turn("new", "missing", null, "RouteConfiguration");
        await Turn("new", "provider error", null, "ClassifierFailed");
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        try
        {
            await Turn("new", "second", null, token: cancelled.Token);
            throw new InvalidOperationException("Cancellation was swallowed.");
        }
        catch (OperationCanceledException ex) when (ex.CancellationToken == cancelled.Token) { }
        if (registry.Agent.Calls != 3) throw new InvalidOperationException("Unexpected dispatch count.");

        var service = scope.ServiceProvider.GetRequiredService<ChatWidgetService>();
        var threadId = scope.ServiceProvider.GetRequiredService<IThreadService>().CreateThread();
        var rejected = await service.HandleActionAsync("obsolete", new Dictionary<string, object?>(), threadId, scope.ServiceProvider);
        var valid = await service.HandleActionAsync("count", new Dictionary<string, object?> { ["Total"] = 17 }, threadId, scope.ServiceProvider);
        if (rejected.Content != "This action is unavailable. Choose a current action." || valid.Content != "Counted 17")
            throw new InvalidOperationException("Unexpected strict dispatch results.");
        Console.WriteLine($"{rejected.Content} | {valid.Content}");

        async Task Turn(string thread, string text, string? expected, string? error = null, CancellationToken token = default)
        {
            var request = new ChatRequest(thread, scope.ServiceProvider);
            InterAgentCommunicationContext.SetUserMessage(request, text);
            request.Metadata["PriorQuestion"] = "Spoofed client context";
            var result = await router.InvokeAsync(request, token);
            if (error is null ? !result.IsSuccess || result.Value.Content != expected : result.IsSuccess || result.GetError<string>()?.Code != error)
                throw new InvalidOperationException($"Unexpected outcome for {thread}/{text}");
            Console.WriteLine($"{thread} / {text} -> {expected ?? error}");
        }
    }

    private static Task<RouteDecision<Topic>> Decide(RoutingInput input, CancellationToken ct)
    {
        if (input.Context?.Length > 512) throw new InvalidOperationException("Unbounded context.");
        RouteDecision<Topic> decision = input.Message switch
        {
            "help instead" => new RouteDecision<Topic>.Route(Topic.Help),
            "second" when input.Context == "Which dataset?" => ParseDecision("""{"route":"data"}"""),
            "second" when input.Context == "Which help topic?" => new RouteDecision<Topic>.Route(Topic.Help),
            "malformed" => ParseDecision("{"),
            "provider error" => throw new IOException(),
            "private" => new RouteDecision<Topic>.Route(Topic.Private),
            "missing" => new RouteDecision<Topic>.Route(Topic.Missing),
            _ => new RouteDecision<Topic>.Clarify()
        };
        return Task.FromResult(decision);
    }

    // A provider adapter can pass its response text through this same generated contract.
    private static RouteDecision<Topic> ParseDecision(string json)
    {
        var output = JsonSerializer.Deserialize(json, SampleJson.Default.ProviderDecision);
        return output switch
        {
            { Route: "data", Clarify: false } => new RouteDecision<Topic>.Route(Topic.Data),
            { Route: "help", Clarify: false } => new RouteDecision<Topic>.Route(Topic.Help),
            { Route: null, Clarify: true } => new RouteDecision<Topic>.Clarify(),
            _ => throw new JsonException("Expected exactly one allowed route or clarification.")
        };
    }

    private sealed class Routes : IAgentRegistry
    {
        internal Specialist Agent { get; } = new();
        public bool HasAgent(string name) => name is "data" or "help";
        public IAgent? GetAgent(string name) => HasAgent(name) ? Agent : null;
        public IEnumerable<string> GetRegisteredAgents() => ["data", "help"];
    }

    private sealed class Specialist : IAgent
    {
        public int Calls { get; private set; }
        public Task<Outcome<ChatTurn>> InvokeAsync(ChatRequest request, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(Outcome<ChatTurn>.From(new ChatTurn(ChatRole.Assistant,
                InterAgentCommunicationContext.GetRoutedAgent(request)!, ThreadId: request.ThreadId ?? "")));
        }
    }

    private sealed class Count : IWidgetAction<CountPayload>
    {
        public string Name => "count";
        public string Description => "Count";
        public string PayloadSchema => "{}";
    }
    private sealed class CountHandler : IActionWidgetActionHandler<Count, CountPayload>
    {
        public Task<ChatTurn> HandleActionAsync(CountPayload payload, string threadId, IServiceProvider services) =>
            Task.FromResult(new ChatTurn(ChatRole.Assistant, $"Counted {payload.Total}", ThreadId: threadId));
    }
    private sealed class OfflineClient : IChatClient
    {
        public void Dispose() { }
        public object? GetService(Type type, object? key = null) => null;
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            CancellationToken cancellationToken = default) => throw new InvalidOperationException("Unexpected model call.");
        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages,
            ChatOptions? options = null, CancellationToken cancellationToken = default) => throw new InvalidOperationException("Unexpected model call.");
    }
}

internal sealed record CountPayload(int Total);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal sealed record ProviderDecision([property: JsonPropertyName("route")] string? Route,
    [property: JsonPropertyName("clarify")] bool Clarify);

[JsonSerializable(typeof(ProviderDecision))]
[JsonSerializable(typeof(CountPayload))]
internal partial class SampleJson : JsonSerializerContext;
