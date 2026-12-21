using System.Text.Json;
using System.Text.Json.Serialization;

namespace BbQ.ChatWidgets.Workflows;

/// <summary>Server-owned snapshot of the current step in a workflow.</summary>
/// <param name="Id">Stable identifier used to update the same wizard across turns.</param>
/// <param name="Title">Display title for the workflow.</param>
/// <param name="StepNumber">One-based progress along the chosen path.</param>
/// <param name="Content">Question or outcome for the current step.</param>
/// <param name="Hint">Optional context for the decision.</param>
/// <param name="Choices">Actions offered at this step. An empty list ends the wizard.</param>
/// <param name="Error">Validation or availability feedback for the current step.</param>
public sealed record WorkflowStepState(
    string Id,
    string Title,
    int StepNumber,
    string Content,
    string? Hint,
    IReadOnlyList<WorkflowStepChoice> Choices,
    string? Error = null)
{
    /// <summary>Optional display-only graph for rehearsing choices before a live submission.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WorkflowPreview? Preview { get; init; }

    /// <summary>Optional host-selected key for choosing a full wizard renderer.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RendererKey { get; init; }

    /// <summary>Optional semantic step key for choosing a custom step layout.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? StepKey { get; init; }

    /// <summary>Optional structured display data supplied by the host.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? Presentation { get; init; }
}

/// <summary>A choice and its server-issued action identifier.</summary>
/// <param name="Action">Action to send back with the chat thread identifier.</param>
/// <param name="Label">Display label for the choice.</param>
/// <param name="InputLabel">Label of the text field required when this choice is selected.</param>
public sealed record WorkflowStepChoice(string Action, string Label, string? InputLabel)
{
    /// <summary>Only a trusted human approval channel may submit this choice.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool RequiresApproval { get; init; }
}
