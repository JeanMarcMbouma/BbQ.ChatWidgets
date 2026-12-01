using BbQ.ChatWidgets.Models;
using BbQ.ChatWidgets.Workflows;
using Xunit;

namespace BbQ.ChatWidgets.Tests.Models;

public class DecisionWorkflowTests
{
    private static readonly DecisionStep Review = new("review", "Review the draft.", [
        new(new ButtonWidget("Continue", "continue"), "confirm"),
        new(new ButtonWidget("Return", "return"), "returned")
    ]);
    private static readonly DecisionStep Confirm = new("confirm", "Confirm publication?", [
        new(new ButtonWidget("Publish", "publish"), "published"),
        new(new ButtonWidget("Back", "back"), "review")
    ], "The post will be public.");

    [Fact]
    public void RoutesOnlyFromCurrentStepAndStopsAtTerminal()
    {
        var flow = new DecisionWorkflow("review", [Review, Confirm, new("returned", "Returned.", []), new("published", "Published.", [])]);
        Assert.False(flow.TryAdvance(flow.InitialStep, "publish", out var step));
        Assert.Equal("review", step);
        Assert.True(flow.TryAdvance(step, "return", out var returned));
        Assert.Empty(flow.Render(returned).Widgets!);
        Assert.True(flow.TryAdvance(step, "continue", out var confirm));
        var turn = flow.Render(confirm, "thread-1");
        Assert.Equal("thread-1", turn.ThreadId);
        Assert.Contains("The post will be public.", turn.Content);
        Assert.Equal(new[] { "publish", "back" }, turn.Widgets!.Select(widget => widget.Action));
        Assert.True(flow.TryAdvance(confirm, "back", out var review));
        Assert.Equal(flow.InitialStep, review);
        Assert.True(flow.TryAdvance(confirm, "publish", out var published));
        Assert.Empty(flow.Render(published).Widgets!);
        Assert.False(flow.TryAdvance(published, "publish", out _));
    }

    [Fact]
    public void RejectsUndefinedDestinationsAndAmbiguousActions()
    {
        Assert.Throws<ArgumentException>(() => new DecisionWorkflow("review", [Review]));
        var duplicate = new DecisionStep("review", "Choose", [Review.Routes[0], Review.Routes[0]]);
        Assert.Throws<ArgumentException>(() => new DecisionWorkflow("review", [duplicate, new("confirm", "Done", [])]));
    }
}
