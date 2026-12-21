using System.Text.Json;
using BbQ.ChatWidgets.Interactions;
using BbQ.ChatWidgets.Sample.Portable;
using BbQ.ChatWidgets.Workflows;
using Xunit;

namespace Interactions.Tests;

public sealed class InteractionTests : IDisposable
{
    private const string Workflow = "damaged-shipment";
    private static readonly InteractionActor Agent = new("tenant", "user");
    private static readonly InteractionActor User = Agent with { CanApprove = true };
    private static readonly InteractionActor Supervisor = new("tenant", "other", true) { CanSupervise = true };
    private readonly string file = Path.Combine(Path.GetTempPath(), $"chatwidgets-{Guid.NewGuid():N}.db");

    private SqliteInteractionRuntime Runtime() => new(file, [ShipmentDemo.Definition]);
    public void Dispose() => File.Delete(file);

    [Theory]
    [InlineData("replacement", "Leave with reception", "replaced")]
    [InlineData("credit", null, "credited")]
    public void PersistedReviewCanResumeAndApprovalCanBeRetriedExactlyOnce(string action, string? answer, string destination)
    {
        var first = Runtime();
        Assert.Equal([Workflow], first.Workflows);
        var start = first.Start(Agent, Workflow);
        Assert.Equal(1, start.Revision);
        Assert.Equal("active", start.Status);
        var id = start.Id;
        var review = first.Advance(Agent, id, start.Revision, action, answer, "prepare");
        Assert.Equal("awaiting_approval", review.Status);
        Assert.True(review.Step.Choices.Single(c => c.Action == "approve").RequiresApproval);
        Assert.Null(review.Receipt);

        var second = Runtime();
        Assert.Equal(2, second.Inspect(User, id).Revision);
        if (answer is not null)
        {
            Assert.DoesNotContain(answer, review.Step.Content);
            Assert.Contains(answer, second.Inspect(User, id).Step.Content);
        }
        Reject("approval_required", () => first.Advance(Agent, id, 2, "approve", null, "confirm"));
        var result = second.Advance(User, id, 2, "approve", null, "confirm");
        Assert.Equal("completed", result.Status);
        Assert.Equal(destination, result.Step.StepKey);
        Assert.Empty(result.Step.Choices);
        Assert.NotNull(result.Receipt);
        Assert.Null(result.Step.Preview);
        Assert.Equal(result.Receipt, first.Inspect(Agent, id).Receipt);
        Assert.Equal(result.Receipt, first.Advance(User, id, 2, "approve", null, "confirm").Receipt);
        Reject("approval_required", () => second.Advance(Agent, id, 2, "approve", null, "confirm"));
        Reject("request_conflict", () => second.Advance(User, id, 2, "cancel", null, "confirm"));
        Reject("stale_revision", () => second.Advance(User, id, 2, "approve", null, "different"));
        Assert.Equal(2, second.Advance(Agent, id, 1, action, answer, "prepare").Revision);
        Assert.Equal(3, first.History(User, id).Count);
    }

    [Fact]
    public void SameIdentityInAnAgentChannelCannotReplayPrivilegedAnswersOrApproval()
    {
        var runtime = Runtime();
        var privileged = User with { CanSupervise = true };
        const string reason = "Private customer note";
        var id = runtime.Start(Agent, Workflow).Id;
        var pending = runtime.Advance(privileged, id, 1, "refund", reason, "prepare");
        Assert.Contains(reason, pending.Step.Content);
        var result = runtime.Advance(privileged, id, 2, "approve", null, "confirm");
        var agentView = Runtime();
        Reject("approval_required", () => agentView.Advance(Agent, id, 2, "approve", null, "confirm"));
        Reject("approval_required", () => agentView.Advance(User, id, 2, "approve", null, "confirm"));
        var replay = agentView.Advance(Agent, id, 1, "refund", reason, "prepare");
        Assert.DoesNotContain(reason, JsonSerializer.Serialize(replay));
        var receipt = agentView.Inspect(Agent, id);
        Assert.Equal(result.Receipt, receipt.Receipt);
        Assert.DoesNotContain(reason, JsonSerializer.Serialize(receipt));
        Assert.Equal(3, runtime.History(User, id).Count);
    }

    [Fact]
    public void ScopedSupervisorOnlySeesTheirReviewAndReceipt()
    {
        var runtime = Runtime();
        var id = runtime.Start(Agent, Workflow).Id;
        Reject("not_found", () => runtime.Inspect(Supervisor, id));
        var pending = runtime.Advance(Agent, id, 1, "refund", "Wrong shipment", "request");
        Assert.DoesNotContain("Wrong shipment", pending.Step.Content);
        Reject("not_found", () => runtime.Inspect(Agent with { Scope = "another" }, id));
        Reject("not_found", () => runtime.Inspect(Supervisor with { Scope = "another" }, id));
        Reject("not_found", () => runtime.Inspect(Supervisor with { CanApprove = false }, id));
        Reject("not_found", () => runtime.Inspect(Supervisor with { CanSupervise = false }, id));
        Reject("approval_required", () => runtime.Advance(User, id, 2, "approve", null, "confirm"));
        var delegated = runtime.Inspect(Supervisor, id);
        Assert.Equal("approve", Assert.Single(delegated.Step.Choices).Action);
        Assert.Contains("Wrong shipment", delegated.Step.Content);
        Assert.Null(delegated.Step.Preview);
        Reject("not_found", () => runtime.Advance(Supervisor, id, 2, "cancel", null, "deny"));
        var final = Runtime().Advance(Supervisor, id, 2, "approve", null, "confirm");
        Assert.Equal("refunded", final.Step.StepKey);
        Assert.Equal(final.Receipt, runtime.Advance(Supervisor, id, 2, "approve", null, "confirm").Receipt);
        Assert.Equal(final.Receipt, runtime.Inspect(Agent, id).Receipt);
        Reject("not_found", () => runtime.Inspect(Supervisor with { UserId = "third" }, id));
        Reject("not_found", () => runtime.History(Supervisor, id));
        var audit = runtime.History(User, id);
        Assert.Equal(Supervisor.UserId, audit[^1].UserId);
        Assert.DoesNotContain("Wrong shipment", JsonSerializer.Serialize(audit));
    }

    [Fact]
    public void InspectAndRehearsalAreReadOnlyAndRelativeToTheCurrentStep()
    {
        var runtime = Runtime();
        var start = runtime.Start(Agent, Workflow);
        Assert.Equal(4, start.Step.Preview!.Outcomes.Count);
        var preview = runtime.Inspect(Agent, start.Id).Step.Preview!;
        Assert.DoesNotContain("action", JsonSerializer.Serialize(preview, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        Assert.Single(runtime.History(Agent, start.Id));
        var review = runtime.Advance(Agent, start.Id, 1, "credit", null, "go");
        Assert.Equal(2, review.Step.Preview!.Outcomes.Count);
        Assert.Equal(review.Step.Content, review.Step.Preview.Nodes[0].Content);
        Assert.DoesNotContain(review.Step.Preview.Nodes, n => n.Content.Contains("Refund"));
        var cancelled = runtime.Advance(Agent, start.Id, 2, "cancel", null, "stop");
        Assert.Equal("cancelled", cancelled.Status);
        Reject("invalid_action", () => runtime.Advance(User, start.Id, 3, "approve", null, "oops"));
    }

    [Fact]
    public void InvalidInputsAndStaleOrAlteredReplaysNeverAdvanceTheInteraction()
    {
        var runtime = Runtime();
        Reject("invalid_request", () => runtime.Start(Agent with { UserId = "" }, Workflow));
        Reject("not_found", () => runtime.Start(Agent, "unregistered"));
        var id = runtime.Start(Agent, Workflow).Id;
        Reject("invalid_request", () => runtime.Advance(Agent, id, 1, "credit", null, ""));
        Reject("invalid_answer", () => runtime.Advance(Agent, id, 1, "credit", "surprise", "1"));
        Reject("invalid_action", () => runtime.Advance(Agent, id, 1, "approve", null, "1"));
        Reject("invalid_answer", () => runtime.Advance(Agent, id, 1, "refund", "   ", "1"));
        Reject("invalid_answer", () => runtime.Advance(Agent, id, 1, "refund", new string('x', 241), "1"));
        Assert.Single(runtime.History(Agent, id));
        runtime.Advance(Agent, id, 1, "refund", "Broken", "1");
        Reject("request_conflict", () => runtime.Advance(Agent, id, 1, "refund", "Other", "1"));
        Reject("stale_revision", () => runtime.Advance(Agent, id, 1, "credit", null, "2"));
        Assert.Equal(2, runtime.Inspect(Agent, id).Revision);
    }

    [Fact]
    public async Task ConcurrentServersCanOnlyRecordOneTerminalChoice()
    {
        var a = Runtime();
        var b = Runtime();
        var id = a.Start(Agent, Workflow).Id;
        b.Advance(Agent, id, 1, "credit", null, "go");

        var results = await Task.WhenAll(
            Task.Run(() => Submit(a, "approve")),
            Task.Run(() => Submit(b, "cancel")));
        Assert.Single(results, r => r == "stale_revision");
        Assert.Single(results, r => r is "completed" or "cancelled");
        Assert.Equal(3, a.History(User, id).Count);

        string Submit(IInteractionRuntime runtime, string action)
        {
            try { return runtime.Advance(User, id, 2, action, null, action).Status; }
            catch (InteractionException ex) { return ex.Code; }
        }
    }

    [Fact]
    public void CustomDefinitionsDefaultToPrivatePreviewsAndChangedDefinitionsFailClosed()
    {
        var custom = new InteractionDefinition("test", "Test",
            [new("start", "Finish?", [new("ok", "Yes", 1)]), new("done", "Done", [])]);
        var runtime = new SqliteInteractionRuntime(file, [custom]);
        var start = runtime.Start(Agent, "test");
        Assert.Null(start.Step.Preview);
        var changed = new SqliteInteractionRuntime(file, [custom with { Title = "Changed" }]);
        Reject("not_found", () => changed.Inspect(Agent, start.Id));
        Assert.Throws<ArgumentException>(() => new SqliteInteractionRuntime(file, [custom, custom]));
        Assert.Throws<ArgumentException>(() => new SqliteInteractionRuntime(file, [custom with
        {
            Steps = [new("start", "Finish?", [new("ok", "Yes", 0)]), new("done", "Done", [])]
        }]));
        Assert.Throws<ArgumentException>(() => new SqliteInteractionRuntime(file, [custom with
        {
            Steps =
            [
                new("start", "Review?", [new("review", "Approve", 1, Gate: ApprovalGate.Supervisor)]),
                new("private", "Private follow-up", [new("ok", "Finish", 2)]),
                new("done", "Done", [])
            ]
        }]));
    }

    [Fact]
    public void ExpiryIsAbsoluteAndCleanupRemovesExpiredHistory()
    {
        var clock = new Clock();
        var runtime = new SqliteInteractionRuntime(file, [ShipmentDemo.Definition], TimeSpan.FromMinutes(1), clock);
        var id = runtime.Start(Agent, Workflow).Id;
        clock.Now += TimeSpan.FromSeconds(55);
        runtime.Advance(Agent, id, 1, "credit", null, "go");
        clock.Now += TimeSpan.FromSeconds(5);
        var current = runtime.Start(Agent, Workflow);
        Reject("expired", () => runtime.Inspect(Agent, id));
        Reject("expired", () => runtime.Advance(Agent, id, 1, "credit", null, "go"));
        Reject("expired", () => runtime.Advance(User, id, 2, "approve", null, "sign"));
        Assert.Equal(1, runtime.PurgeExpired());
        Reject("not_found", () => runtime.History(User, id));
        Assert.Equal(1, runtime.Inspect(Agent, current.Id).Revision);
    }

    private static void Reject(string code, Action operation) =>
        Assert.Equal(code, Assert.Throws<InteractionException>(operation).Code);

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch;
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
