using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using BbQ.ChatWidgets.Models;
using BbQ.ChatWidgets.Services;
using BbQ.ChatWidgets.Workflows;
using Microsoft.Extensions.AI;
using Xunit;

namespace BbQ.ChatWidgets.Tests.Models;

public sealed class WorkflowPreviewTests
{
    private static string Fixture => File.ReadAllText(Path.Combine(AppContext.BaseDirectory,
        "test-fixtures", "workflow-preview.json"));

    internal static WorkflowWidget Definition() => new("Damaged shipment", "start_workflow",
        JsonSerializer.Deserialize<WorkflowPreview>(Fixture, WidgetJsonContext.Default.Options)!.Nodes);

    [Fact]
    public void SourceGeneratedContractMatchesBrowserFixture()
    {
        var preview = WorkflowPreview.Create(Definition());
        var actual = JsonSerializer.SerializeToNode(preview, WidgetJsonContext.Default.Options);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(Fixture), actual), actual!.ToJsonString());
    }

    [Fact]
    public void CountsMaximumGraphExactlyAndBreaksTiesDeterministically()
    {
        var nodes = Enumerable.Range(0, 32).Select(i => new WorkflowNode($"Step {i}", i == 31
            ? Array.Empty<WorkflowChoice>()
            : Enumerable.Range(0, 8).Select(j => new WorkflowChoice($"Route {j}", i + 1,
                j == 0 ? "Reason" : null)).ToArray())).ToArray();
        var result = Assert.Single(WorkflowPreview.Create(new("Stress", "start_workflow", nodes)).Outcomes);
        Assert.Equal(BigInteger.Pow(8, 31).ToString(), result.PathCount);
        Assert.Equal(Enumerable.Repeat(1, 31), result.Shortest);
        Assert.Equal(result.Shortest, result.FewestInputs);
    }

    [Fact]
    public void RejectsInvalidGraphsBeforeTraversal()
    {
        var error = Assert.Throws<ArgumentException>(() => WorkflowPreview.Create(new("Invalid", "start_workflow",
            [new("Question", [new("Loop", 0)]), new("End", [])])));
        Assert.Contains("/steps/0/choices/0/next", error.Message);
    }

    [Fact]
    public void SnapshotsOmitPreviewsByDefaultAndRebaseAfterActualChoices()
    {
        using var sessions = new GeneratedWorkflowSessions();
        var threads = new DefaultThreadService();
        var thread = threads.CreateThread();
        var turn = new ChatTurn(ChatRole.Assistant, "Demo", [Definition()], thread);
        var original = sessions.Start(turn);
        Assert.DoesNotContain("\"preview\"", JsonSerializer.Serialize(original, WidgetJsonContext.Default.ChatTurn));

        var start = Assert.Single(sessions.Start(turn, preview: true).Workflows!);
        Assert.NotNull(start.Preview);
        Assert.DoesNotContain("bbq.workflow/", JsonSerializer.Serialize(start.Preview, WidgetJsonContext.Default.Options));
        WorkflowStepState Choose(string action) => Assert.Single(sessions.Advance(thread, action,
            new Dictionary<string, object?>(), threads).Workflows!);

        var invalid = Choose(start.Choices[0].Action);
        Assert.NotNull(invalid.Error);
        Assert.Equal(3, invalid.Preview!.Outcomes.Count);
        var next = Choose(start.Choices[1].Action);
        Assert.Equal(next.Content, next.Preview!.Nodes[0].Content);
        Assert.Equal(4, next.Preview.Nodes.Count);
        Assert.Equal(2, next.Preview.Nodes[0].Choices[1].Next);
        Assert.DoesNotContain(next.Preview.Nodes, node => node.Content.Contains("refund"));
        Assert.All(next.Preview.Outcomes, outcome => Assert.Equal("1", outcome.PathCount));
        Assert.NotNull(Choose(start.Choices[1].Action).Error);
        Assert.Null(Choose(next.Choices[1].Action).Preview);
        Assert.Equal(2, threads.GetMessage(thread).Turns.Count);
    }
}
