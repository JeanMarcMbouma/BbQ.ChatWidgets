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

    private sealed class Session(DecisionWorkflow workflow)
    {
        public DecisionWorkflow Workflow { get; } = workflow;
        public string Step { get; set; } = workflow.InitialStep;
    }

    internal ChatTurn Start(ChatTurn turn)
    {
        if (turn.Widgets is null || !turn.Widgets.Any(widget => widget is WorkflowWidget))
            return turn;

        var widgets = new List<ChatWidget>();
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
                content.Add(error);
                continue;
            }

            var key = Prefix + Guid.NewGuid().ToString("N");
            var session = new Session(definition.Compile(key));
            sessions.Set((turn.ThreadId, key), session, new MemoryCacheEntryOptions()
                .SetSlidingExpiration(TimeSpan.FromHours(1)).SetSize(1));
            var first = session.Workflow.Render(session.Step, turn.ThreadId);
            widgets.AddRange(first.Widgets!);
            content.Add(first.Content);
        }
        return turn with { Content = string.Join("\n\n", content.Where(text => !string.IsNullOrWhiteSpace(text))), Widgets = widgets };
    }

    internal ChatTurn Advance(string threadId, string action, IReadOnlyDictionary<string, object?> payload, IThreadService threads)
    {
        var end = action.IndexOf('/', Prefix.Length);
        if (end < 0 || !threads.ThreadExists(threadId) ||
            !sessions.TryGetValue((threadId, action[..end]), out Session? session) || session is null)
            return new ChatTurn(ChatRole.Assistant, "This workflow is unavailable. Start a new one to continue.", [], threadId);

        lock (session)
        {
            if (!session.Workflow.TryAdvance(session.Step, action, payload, out var next))
            {
                var current = session.Workflow.Render(session.Step, threadId);
                return current with { Content = "Choose a current option and complete any required input.\n\n" + current.Content };
            }
            var turn = session.Workflow.Render(next, threadId);
            threads.AppendMessageToThread(threadId, turn);
            session.Step = next;
            return turn;
        }
    }

    /// <inheritdoc/>
    public void Dispose() => sessions.Dispose();
}
