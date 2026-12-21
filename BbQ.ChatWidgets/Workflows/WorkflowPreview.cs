using System.Globalization;
using System.Numerics;

namespace BbQ.ChatWidgets.Workflows;

/// <summary>One reachable terminal step and two ways to get there, expressed as zero-based choice ordinals.</summary>
/// <param name="Destination">Index of the terminal node in the preview.</param>
/// <param name="PathCount">Exact number of routes, encoded as decimal text for JavaScript clients.</param>
/// <param name="Shortest">Fewest choices, breaking ties by the number of required answers.</param>
/// <param name="FewestInputs">Fewest required answers, breaking ties by the number of choices.</param>
public sealed record WorkflowOutcome(int Destination, string PathCount,
    IReadOnlyList<int> Shortest, IReadOnlyList<int> FewestInputs);

/// <summary>Read-only rehearsal data. Nodes are relative to the current step and carry no action identifiers.</summary>
/// <param name="Nodes">Only steps reachable from the current step, starting at index zero.</param>
/// <param name="Outcomes">One entry per terminal node, even when several branches converge.</param>
public sealed record WorkflowPreview(IReadOnlyList<WorkflowNode> Nodes, IReadOnlyList<WorkflowOutcome> Outcomes)
{
    /// <summary>Analyse an entire generated workflow without starting a session or executing actions.</summary>
    /// <exception cref="ArgumentException">The graph fails the generated workflow validator.</exception>
    public static WorkflowPreview Create(WorkflowWidget workflow) => Create(workflow, 0);

    /// <summary>Analyse only the portion reachable from a zero-based current step.</summary>
    /// <exception cref="ArgumentException">The graph fails validation or the start index is out of range.</exception>
    public static WorkflowPreview Create(WorkflowWidget workflow, int start)
    {
        ArgumentNullException.ThrowIfNull(workflow);
        if (workflow.ValidationError() is { } error)
            throw new ArgumentException($"{error.Path} {error.Message}", nameof(workflow));
        ArgumentOutOfRangeException.ThrowIfNegative(start);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(start, workflow.Steps.Count);
        return FromValidated(workflow.Steps, start);
    }

    private sealed record Route(int[] Choices, int Inputs)
    {
        public Route Extend(int ordinal, bool required) =>
            new([.. Choices, ordinal], Inputs + (required ? 1 : 0));
    }

    // The validator requires forward edges. Keep just two witnesses per node,
    // even when a 32-step graph represents 8^31 different paths.
    internal static WorkflowPreview FromValidated(IReadOnlyList<WorkflowNode> steps, int start)
    {
        var counts = new BigInteger[steps.Count];
        var shortest = new Route[steps.Count];
        var fewest = new Route[steps.Count];
        var indexes = new int[steps.Count];
        var outcomes = new List<WorkflowOutcome>();
        counts[start] = BigInteger.One;
        shortest[start] = fewest[start] = new([], 0);
        var size = 0;
        for (var i = start; i < steps.Count; i++)
        {
            if (counts[i].IsZero) continue;
            indexes[i] = size++;
            var choices = steps[i].Choices;
            if (choices.Count == 0)
                outcomes.Add(new(indexes[i], counts[i].ToString(CultureInfo.InvariantCulture),
                    shortest[i].Choices, fewest[i].Choices));

            for (var ordinal = 0; ordinal < choices.Count; ordinal++)
            {
                var choice = choices[ordinal];
                var target = choice.Next;
                var required = !string.IsNullOrWhiteSpace(choice.InputLabel);
                var fast = shortest[i].Extend(ordinal, required);
                var light = fewest[i].Extend(ordinal, required);
                if (counts[target].IsZero || (fast.Choices.Length, fast.Inputs)
                    .CompareTo((shortest[target].Choices.Length, shortest[target].Inputs)) < 0)
                    shortest[target] = fast;
                if (counts[target].IsZero || (light.Inputs, light.Choices.Length)
                    .CompareTo((fewest[target].Inputs, fewest[target].Choices.Length)) < 0)
                    fewest[target] = light;
                counts[target] += counts[i];
            }
        }

        var nodes = new WorkflowNode[size];
        for (var i = start; i < steps.Count; i++)
        {
            if (counts[i].IsZero) continue;
            nodes[indexes[i]] = steps[i] with
            {
                Choices = steps[i].Choices.Select(choice => choice with
                {
                    Next = indexes[choice.Next],
                    InputLabel = string.IsNullOrWhiteSpace(choice.InputLabel) ? null : choice.InputLabel
                }).ToArray()
            };
        }
        return new(nodes, outcomes);
    }
}
