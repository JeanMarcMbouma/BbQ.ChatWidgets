using System.Text.Json;
using System.Text.Json.Serialization;
using BbQ.ChatWidgets.Interactions;
using BbQ.ChatWidgets.Models;

namespace BbQ.ChatWidgets.AGUi;

/// <summary>AG-UI RunAgentInput subset. Conversation history and client state never confer authority.</summary>
public sealed record AgUiRun(string ThreadId, string RunId, JsonElement ForwardedProps,
    string? ParentRunId = null, JsonElement? Resume = null);

/// <summary>Wire events for a standalone AG-UI run or for embedding in an existing event producer.</summary>
public static class AgUiEvents
{
    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNameCaseInsensitive = false,
        NumberHandling = JsonNumberHandling.Strict
    };

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record Command(string? Workflow, string? Id, long? Revision, string? Action,
        string? Answer, string? RequestId);

    /// <summary>Forward all lifecycle event kinds with the original widget protocol version and revision.</summary>
    public static JsonElement Widget(WidgetStreamEvent update) =>
        Event(new { type = "CUSTOM", name = "bbq.widget", value = update });

    /// <summary>Replaces the state of a dedicated ChatWidgets AG-UI thread.</summary>
    public static JsonElement State(InteractionSnapshot interaction) =>
        Event(new { type = "STATE_SNAPSHOT", snapshot = new { interaction } });

    private static JsonElement Event(object value) => JsonSerializer.SerializeToElement(value, Wire);

    // Commands are explicit. Never infer a transition from user or model prose.
    internal static InteractionSnapshot Dispatch(AgUiRun run, IInteractionRuntime runtime, InteractionActor identity)
    {
        var actor = identity with { CanApprove = false, CanSupervise = false };
        if ((run.Resume is { } resume && (resume.ValueKind != JsonValueKind.Array || resume.GetArrayLength() > 0))
            || run.ForwardedProps.ValueKind != JsonValueKind.Object)
            throw InvalidRequest();

        var keys = new HashSet<string>(StringComparer.Ordinal);
        if (run.ForwardedProps.EnumerateObject().Any(p => !keys.Add(p.Name)))
            throw InvalidRequest();
        var command = run.ForwardedProps.Deserialize<Command>(Wire);
        return command switch
        {
            { Workflow: { Length: > 0 } workflow, Id: null, Revision: null, Action: null, Answer: null,
                RequestId: null } => runtime.Start(actor, workflow),
            { Workflow: null, Id: { Length: > 0 } id, Revision: null, Action: null, Answer: null,
                RequestId: null } => runtime.Inspect(actor, id),
            { Workflow: null, Id: { Length: > 0 } id, Revision: long revision, Action: { Length: > 0 } action,
                RequestId: { Length: > 0 } requestId } => runtime.Advance(actor, id, revision, action,
                    command.Answer, requestId),
            _ => throw InvalidRequest()
        };
    }

    private static InteractionException InvalidRequest() =>
        new("invalid_request", "Supply one start, inspect or advance command in forwardedProps.");

    internal static JsonElement Started(AgUiRun run) =>
        Event(new { type = "RUN_STARTED", run.ThreadId, run.RunId, run.ParentRunId });

    internal static JsonElement Error(string code, string message) =>
        Event(new { type = "RUN_ERROR", code, message });

    internal static IEnumerable<JsonElement> Completed(AgUiRun run, InteractionSnapshot interaction)
    {
        var messageId = Guid.NewGuid().ToString("N");
        var step = interaction.Step;
        var lines = new List<string> { step.Title, step.Content };
        if (!string.IsNullOrEmpty(step.Hint)) lines.Add(step.Hint);
        if (interaction.Receipt is not null) lines.Add($"Decision receipt {interaction.Receipt}");
        foreach (var choice in step.Choices)
        {
            var note = choice.RequiresApproval ? " (use the authenticated human review screen)"
                : choice.InputLabel is null ? "" : $" ({choice.InputLabel})";
            lines.Add($"- {choice.Label}{note}");
        }

        yield return State(interaction);
        yield return Event(new { type = "TEXT_MESSAGE_START", messageId, role = "assistant" });
        yield return Event(new { type = "TEXT_MESSAGE_CONTENT", messageId, delta = string.Join("\n", lines) });
        yield return Event(new { type = "TEXT_MESSAGE_END", messageId });
        yield return Event(new { type = "RUN_FINISHED", run.ThreadId, run.RunId });
    }
}
