using BbQ.ChatWidgets.Models;
using Microsoft.Extensions.AI;

namespace BbQ.ChatWidgets.Workflows;

/// <summary>A widget action available at this step and the step it leads to.</summary>
public sealed record DecisionRoute(ChatWidget Widget, string NextStep)
{
    /// <summary>Optional host-side predicate for the submitted payload. Guarded routes require a payload.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Func<object, bool>? AcceptsPayload { get; init; }
}

/// <summary>A decision gate. A step with zero routes ends the workflow.</summary>
public sealed record DecisionStep(string Id, string Content, IReadOnlyList<DecisionRoute> Routes,
    string? PreApprovalHint = null);

/// <summary>Renders host-authored decisions as chat turns. Each caller owns its current step.</summary>
public sealed class DecisionWorkflow
{
    private readonly Dictionary<string, DecisionStep> steps = new(StringComparer.Ordinal);

    /// <summary>The step to render for a new workflow instance.</summary>
    public string InitialStep { get; }

    /// <summary>Creates a workflow and validates its routes before the first turn.</summary>
    public DecisionWorkflow(string initialStep, IEnumerable<DecisionStep> steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        foreach (var step in steps)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(step.Id);
            var routes = step.Routes.ToArray();
            var actions = new HashSet<string>(StringComparer.Ordinal);
            foreach (var route in routes)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(route.NextStep);
                ArgumentException.ThrowIfNullOrWhiteSpace(route.Widget.Action);
                if (!actions.Add(route.Widget.Action))
                    throw new ArgumentException($"Duplicate action '{route.Widget.Action}' in step '{step.Id}'.", nameof(steps));
            }
            this.steps.Add(step.Id, step with { Routes = routes });
        }

        if (!this.steps.ContainsKey(initialStep))
            throw new ArgumentException($"Unknown initial step '{initialStep}'.", nameof(initialStep));

        foreach (var step in this.steps.Values)
            foreach (var route in step.Routes)
                if (!this.steps.ContainsKey(route.NextStep))
                    throw new ArgumentException($"Unknown destination '{route.NextStep}' in step '{step.Id}'.", nameof(steps));

        InitialStep = initialStep;
    }

    /// <summary>Returns an ordinary assistant turn with the hint above the available controls.</summary>
    public ChatTurn Render(string currentStep, string threadId = "")
    {
        var step = steps[currentStep];
        var content = string.IsNullOrWhiteSpace(step.PreApprovalHint)
            ? step.Content
            : $"{step.Content}\n\n{step.PreApprovalHint}";
        return new ChatTurn(ChatRole.Assistant, content, step.Routes.Select(route => route.Widget).ToArray(), threadId);
    }

    /// <summary>Resolves an offered action. An unavailable action leaves the current step in place.</summary>
    public bool TryAdvance(string currentStep, string action, out string nextStep)
        => TryAdvance(currentStep, action, null, out nextStep);

    /// <summary>Resolves the action only if its route accepts the submitted payload.</summary>
    public bool TryAdvance(string currentStep, string action, object? payload, out string nextStep)
    {
        nextStep = currentStep;
        if (!steps.TryGetValue(currentStep, out var step))
            return false;

        var route = step.Routes.FirstOrDefault(candidate => candidate.Widget.Action == action);
        if (route is null || (route.AcceptsPayload is { } accepts && (payload is null || !accepts(payload))))
            return false;

        nextStep = route.NextStep;
        return true;
    }
}
