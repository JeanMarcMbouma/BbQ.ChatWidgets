using System.Globalization;
using BbQ.ChatWidgets.Abstractions;
using BbQ.ChatWidgets.Models;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Caching.Memory;

namespace BbQ.ChatWidgets.Workflows;

/// <summary>In-process sessions for interactive decisions generated during chat.</summary>
public sealed class GeneratedWorkflowSessions : IDisposable
{
    internal const string Prefix = "bbq.workflow/";
    private readonly MemoryCache sessions = new(new MemoryCacheOptions { SizeLimit = 4096 });

    private sealed class Session(WorkflowWidget definition, bool preview)
    {
        public WorkflowWidget Definition { get; } = definition;
        public int StepIndex { get; set; }
        public int StepNumber { get; set; } = 1;

        public WorkflowStepState Snapshot(string id, string? error = null) =>
            Snapshot(id, StepIndex, StepNumber, error);

        public WorkflowStepState Snapshot(string id, int stepIndex, int stepNumber, string? error = null)
        {
            var step = Definition.Steps[stepIndex];
            var choices = step.Choices.Select((choice, ordinal) => new WorkflowStepChoice(
                FormattableString.Invariant($"{id}/{stepIndex}/{ordinal}"),
                choice.Label,
                string.IsNullOrWhiteSpace(choice.InputLabel) ? null : choice.InputLabel)).ToArray();
            return new(id, Definition.Label, stepNumber, step.Content, step.Hint, choices, error)
            {
                Preview = preview && choices.Length > 0
                    ? WorkflowPreview.FromValidated(Definition.Steps, stepIndex)
                    : null
            };
        }
    }

    internal ChatTurn Start(ChatTurn turn, bool preview = false)
    {
        if (turn.Widgets is null || !turn.Widgets.Any(widget => widget is WorkflowWidget))
            return turn;

        var widgets = new List<ChatWidget>();
        var workflows = new List<WorkflowStepState>();
        var content = new List<string> { turn.Content };
        foreach (var widget in turn.Widgets)
        {
            if (widget is not WorkflowWidget definition)
            {
                widgets.Add(widget);
                continue;
            }

            if (definition.ValidationError() is { } error)
            {
                content.Add(error.Message);
                continue;
            }

            var id = Prefix + Guid.NewGuid().ToString("N");
            var session = new Session(definition, preview);
            sessions.Set((turn.ThreadId, id), session, new MemoryCacheEntryOptions()
                .SetSlidingExpiration(TimeSpan.FromHours(1)).SetSize(1));
            workflows.Add(session.Snapshot(id));
        }

        return turn with
        {
            Content = string.Join("\n\n", content.Where(text => !string.IsNullOrWhiteSpace(text))),
            Widgets = widgets,
            Workflows = workflows.Count > 0 ? workflows : null
        };
    }

    internal ChatTurn Advance(string threadId, string action, IReadOnlyDictionary<string, object?> payload, IThreadService threads)
    {
        var end = action.IndexOf('/', Prefix.Length);
        var id = end < 0 ? null : action[..end];
        if (id is null || !threads.ThreadExists(threadId) ||
            !sessions.TryGetValue((threadId, id), out Session? session) || session is null)
        {
            const string unavailable = "This workflow is unavailable. Start a new one to continue.";
            return new ChatTurn(ChatRole.Assistant, unavailable, [], threadId)
            {
                Workflows = id is null ? null : [new(id, "Workflow unavailable", 0, unavailable, null, [])]
            };
        }

        lock (session)
        {
            var choices = session.Definition.Steps[session.StepIndex].Choices;
            var stepActionPrefix = FormattableString.Invariant($"{id}/{session.StepIndex}/");
            if (!action.StartsWith(stepActionPrefix, StringComparison.Ordinal) ||
                !int.TryParse(action.AsSpan(stepActionPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var ordinal) ||
                ordinal >= choices.Count)
                return CreateTurn(threadId, session.Snapshot(id, "Choose an option from the current step."));

            var choice = choices[ordinal];
            if (!string.IsNullOrWhiteSpace(choice.InputLabel) && !WorkflowWidget.HasAnswer(payload))
                return CreateTurn(threadId, session.Snapshot(id, "Complete the required field to continue."));

            var turn = CreateTurn(threadId, session.Snapshot(id, choice.Next, session.StepNumber + 1));
            threads.AppendMessageToThread(threadId, turn with { Workflows = null });
            session.StepIndex = choice.Next;
            session.StepNumber++;
            return turn;
        }
    }

    private static ChatTurn CreateTurn(string threadId, WorkflowStepState step) =>
        new(ChatRole.Assistant, step.Content, [], threadId) { Workflows = [step] };

    /// <inheritdoc/>
    public void Dispose() => sessions.Dispose();
}
