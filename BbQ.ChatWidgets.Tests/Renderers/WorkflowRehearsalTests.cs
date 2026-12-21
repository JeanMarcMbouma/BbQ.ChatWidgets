using BbQ.ChatWidgets.Blazor.Components;
using BbQ.ChatWidgets.Tests.Models;
using BbQ.ChatWidgets.Workflows;
using Bunit;
using Xunit;

namespace BbQ.ChatWidgets.Tests.Renderers;

public sealed class WorkflowRehearsalTests
{
    [Fact]
    public void RehearsalCanRewindAndCompareWithoutAdvancingTheLiveStep()
    {
        using var context = new Bunit.TestContext();
        var preview = WorkflowPreview.Create(WorkflowPreviewTests.Definition());
        var root = preview.Nodes[0];
        var step = new WorkflowStepState("demo", "Shipment", 1, root.Content, root.Hint,
            root.Choices.Select((c, i) => new WorkflowStepChoice($"action-{i}", c.Label, c.InputLabel)).ToArray())
            { Preview = preview };
        var submissions = new List<(string Action, object? Payload)>();
        var view = context.RenderComponent<WorkflowWizard>(p => p
            .Add(w => w.Step, step)
            .Add(w => w.OnAction, (Action<(string Action, object? Payload)>)submissions.Add));
        void Click(string label) => view.FindAll("button")
            .First(b => b.TextContent.Trim().StartsWith(label, StringComparison.Ordinal)).Click();

        view.Find("input[type=radio]").Change(true);
        view.Find("input[name=answer]").Input("Fictional address");
        Click("Rehearse");
        Assert.Empty(view.FindAll(".rehearsal input"));
        Click("Fewest inputs");
        Click("Pin and compare");
        view.Find(".rehearsal article:last-child button").Click();
        Assert.Contains("Both routes reach the same outcome.", view.Markup);
        Assert.Contains("0 required answers", view.Markup);
        Assert.Contains("1 required answer", view.Markup);
        Assert.Contains("2 fewer choices", view.Markup);
        Click("Back one choice");
        Click("Request refund");
        Assert.Contains("different outcomes", view.Markup);
        Click("Return to live step");
        Assert.Empty(submissions);
        view.Find("form").Submit();
        var action = Assert.Single(submissions);
        Assert.Equal("action-0", action.Action);
        Assert.Equal("Fictional address", Assert.IsType<Dictionary<string, object?>>(action.Payload)["answer"]);
    }
}
