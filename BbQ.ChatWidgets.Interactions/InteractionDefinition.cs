using System.Security.Cryptography;
using System.Text.Json;
using BbQ.ChatWidgets.Workflows;

namespace BbQ.ChatWidgets.Interactions;

public enum ApprovalGate { None, Human, Supervisor }

/// <summary>Next is a zero-based index strictly after the current step.</summary>
public sealed record InteractionRoute(
    string Action, string Label, int Next, string? InputLabel = null, ApprovalGate Gate = ApprovalGate.None);

public sealed record InteractionStep(
    string Key, string Content, IReadOnlyList<InteractionRoute> Routes, string? Hint = null, bool Cancelled = false);

/// <summary>Host-owned forward graph. Enable previews only if all reachable prompts can be disclosed.</summary>
public sealed record InteractionDefinition(
    string Name, string Title, IReadOnlyList<InteractionStep> Steps, bool EnablePreview = false);

internal sealed class RegisteredWorkflow
{
    private readonly InteractionDefinition definition;
    private readonly WorkflowWidget graph;

    public string Fingerprint { get; }

    public RegisteredWorkflow(InteractionDefinition source)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source.Name);
        ArgumentException.ThrowIfNullOrWhiteSpace(source.Title);
        definition = source with { Steps = source.Steps.Select(s => s with { Routes = s.Routes.ToArray() }).ToArray() };
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var step in definition.Steps)
        {
            if (string.IsNullOrWhiteSpace(step.Key) || !keys.Add(step.Key) || step.Cancelled && step.Routes.Count > 0)
                throw new ArgumentException("Use distinct step keys and mark only terminal steps as cancelled.", nameof(source));
            var actions = new HashSet<string>(StringComparer.Ordinal);
            foreach (var route in step.Routes)
            {
                if (string.IsNullOrWhiteSpace(route.Action) || !actions.Add(route.Action) || !Enum.IsDefined(route.Gate)
                    || route.InputLabel is not null && string.IsNullOrWhiteSpace(route.InputLabel))
                    throw new ArgumentException("Each step needs unique actions, valid gates and nonblank input labels.", nameof(source));
            }
        }
        // Reuse the core validator before traversing any edges. Old sessions cannot silently switch graphs.
        graph = new(definition.Title, "start_workflow", definition.Steps.Select(ToNode).ToArray());
        WorkflowPreview.Create(graph);
        // A delegated reviewer may receive a receipt but never an owner's next private prompt.
        if (definition.Steps.SelectMany(s => s.Routes)
            .Any(r => r.Gate == ApprovalGate.Supervisor && Step(r.Next).Routes.Count > 0))
            throw new ArgumentException("A supervisor choice must lead to a terminal step.", nameof(source));
        Fingerprint = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(definition)));
    }

    public InteractionStep Step(int index) => definition.Steps[index];

    public InteractionSnapshot Snapshot(string id, long revision, int index, string? receipt, string? reviewInput)
    {
        var step = Step(index);
        var status = step.Cancelled ? "cancelled" : step.Routes.Count == 0 ? "completed"
            : step.Routes.Any(r => r.Gate != ApprovalGate.None) ? "awaiting_approval" : "active";
        var choices = step.Routes.Select(route =>
            new WorkflowStepChoice(route.Action, route.Label, route.InputLabel)
            {
                RequiresApproval = route.Gate != ApprovalGate.None
            }).ToArray();
        var content = reviewInput is null ? step.Content : $"{step.Content}\nSubmitted answer: {reviewInput}";
        var state = new WorkflowStepState(id, definition.Title, checked((int)revision), content, step.Hint, choices)
        {
            StepKey = step.Key,
            Preview = definition.EnablePreview && choices.Length > 0 ? WorkflowPreview.Create(graph, index) : null
        };
        return new(id, revision, status, state, receipt);
    }

    private static WorkflowNode ToNode(InteractionStep step) => new(step.Content,
        step.Routes.Select(r => new WorkflowChoice(r.Label, r.Next, r.InputLabel)).ToArray(), step.Hint);
}
