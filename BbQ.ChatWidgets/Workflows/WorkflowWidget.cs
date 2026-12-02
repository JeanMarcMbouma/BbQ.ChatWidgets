using System.Text.Json;
using System.Text.Json.Serialization;
using BbQ.ChatWidgets.Models;

namespace BbQ.ChatWidgets.Workflows;

/// <summary>A model-authored decision graph. The server renders its first step immediately.</summary>
public sealed record WorkflowWidget(string Label, string Action, IReadOnlyList<WorkflowNode> Steps) : ChatWidget(Label, Action)
{
    internal const string StartAction = "start_workflow";
    internal const int MinSteps = 2;
    internal const int MaxSteps = 32;
    internal const int MaxChoices = 8;

    /// <inheritdoc/>
    [JsonIgnore]
    public override string Purpose => "For a guided multi-step decision, emit one complete widget with type workflow and action start_workflow. The server presents the choices together in one wizard step. Use start_workflow only with type workflow. Put the opening question in steps[0] and include every requested choice. Create every destination in the steps array. Use zero-based indexes: with three steps, choices in step 0 can point to steps 1 and 2. Each next must be greater than the current step index and less than the number of steps. Every step must be reachable. Use choices: [] for terminal steps. Put confirmation and cancellation alternatives in the same step, and leave inputLabel null for choices that do not need an answer. Set inputLabel only on choices that need required text, and use hint for pre-approval context.";

    internal (string Path, string Message)? ValidationError()
    {
        if (Action != StartAction)
            return ("/action", $"Set the workflow action to '{StartAction}'.");
        if (Steps is not { Count: >= MinSteps and <= MaxSteps })
            return ("/steps", $"Provide {MinSteps} to {MaxSteps} steps.");

        var reachable = new bool[Steps.Count];
        reachable[0] = true;
        for (var i = 0; i < Steps.Count; i++)
        {
            var step = Steps[i];
            if (!reachable[i])
                return ($"/steps/{i}", $"Step {i} is unreachable. Add a choice from an earlier reachable step or remove this step and update the destination indexes.");
            if (step is null || string.IsNullOrWhiteSpace(step.Content))
                return ($"/steps/{i}/content", $"Step {i} needs non-empty content.");
            if (step.Choices is not { Count: <= MaxChoices })
                return ($"/steps/{i}/choices", $"Provide a choices array with at most {MaxChoices} entries.");
            if (i == 0 && step.Choices.Count == 0)
                return ("/steps/0/choices", "The opening step needs at least one choice.");

            for (var j = 0; j < step.Choices.Count; j++)
            {
                var choice = step.Choices[j];
                if (choice is null || string.IsNullOrWhiteSpace(choice.Label))
                    return ($"/steps/{i}/choices/{j}/label", "Provide a non-empty choice label.");
                if (choice.Next <= i || choice.Next >= Steps.Count)
                {
                    var range = i + 1 == Steps.Count
                        ? "This is the last step. Use an empty choices array."
                        : $"Use a zero-based destination from {i + 1} through {Steps.Count - 1}, or add a later destination step.";
                    return ($"/steps/{i}/choices/{j}/next", $"Destination {choice.Next} is invalid for step {i} in a {Steps.Count}-step workflow. {range}");
                }
                reachable[choice.Next] = true;
            }
        }
        return null;
    }

    internal static bool HasAnswer(IReadOnlyDictionary<string, object?> fields) =>
        fields.TryGetValue("answer", out var value)
        && !string.IsNullOrWhiteSpace(value switch
        {
            string text => text,
            JsonElement { ValueKind: JsonValueKind.String } json => json.GetString(),
            _ => null
        });
}

/// <summary>One prompt, its available choices, and optional pre-approval copy.</summary>
public sealed record WorkflowNode(string Content, IReadOnlyList<WorkflowChoice> Choices, string? Hint = null);

/// <summary>A local transition that can optionally require a text answer.</summary>
public sealed record WorkflowChoice(string Label, int Next, string? InputLabel = null);
