using System.Text.Json;
using System.Text.Json.Serialization;
using BbQ.ChatWidgets.Models;

namespace BbQ.ChatWidgets.Workflows;

/// <summary>A model-authored decision graph. The server renders its first step immediately.</summary>
public sealed record WorkflowWidget(string Label, string Action, IReadOnlyList<WorkflowNode> Steps) : ChatWidget(Label, Action)
{
    internal const string StartAction = "start_workflow";

    /// <inheritdoc/>
    [JsonIgnore]
    public override string Purpose => "Create a branching workflow when the user wants a guided multi-step decision. Use action start_workflow. The first step opens immediately. Choices reference a later step by its zero-based index. End with choices: []. Set inputLabel on a choice to collect required text, and hint on a step to explain a decision before confirmation.";

    internal string? ValidationError()
    {
        if (Action != StartAction || Steps is not { Count: >= 2 and <= 32 })
            return "Use action start_workflow and provide 2 to 32 steps.";
        var reachable = new bool[Steps.Count];
        reachable[0] = true;
        for (var i = 0; i < Steps.Count; i++)
        {
            var step = Steps[i];
            if (!reachable[i] || step is null || string.IsNullOrWhiteSpace(step.Content) ||
                step.Choices is not { Count: <= 8 } || (i == 0 && step.Choices.Count == 0))
                return $"Step {i} must be reachable, contain text, and offer at most eight choices. The first step needs a choice.";
            foreach (var choice in step.Choices)
            {
                if (choice is null || string.IsNullOrWhiteSpace(choice.Label) || choice.Next <= i || choice.Next >= Steps.Count)
                    return $"Each choice in step {i} needs a label and a later destination step.";
                reachable[choice.Next] = true;
            }
        }
        return null;
    }

    internal DecisionWorkflow Compile(string prefix)
    {
        var steps = Steps.Select((step, index) => new DecisionStep(index.ToString(), step.Content,
            step.Choices.Select((choice, ordinal) =>
            {
                var action = $"{prefix}/{index}/{ordinal}";
                if (string.IsNullOrWhiteSpace(choice.InputLabel))
                    return new DecisionRoute(new ButtonWidget(choice.Label, action), choice.Next.ToString());

                var form = new FormWidget(choice.InputLabel, action,
                    [new FormField { Name = "answer", Label = choice.InputLabel, Type = "input", Required = true }],
                    [new FormAction("submit", choice.Label)]);
                return new DecisionRoute(form, choice.Next.ToString()) { AcceptsPayload = HasAnswer };
            }).ToArray(), step.Hint));
        return new DecisionWorkflow("0", steps);
    }

    private static bool HasAnswer(object payload) =>
        payload is IReadOnlyDictionary<string, object?> fields && fields.TryGetValue("answer", out var value)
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
