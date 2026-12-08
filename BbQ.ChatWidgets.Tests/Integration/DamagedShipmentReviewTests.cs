using System.Text.Json;
using BbQ.ChatWidgets.Abstractions;
using BbQ.ChatWidgets.Extensions;
using BbQ.ChatWidgets.Models;
using BbQ.ChatWidgets.Sample.Shared.Workflows;
using BbQ.ChatWidgets.Workflows;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BbQ.ChatWidgets.Tests.Integration;

public sealed class DamagedShipmentReviewTests
{
    [Fact]
    public async Task ChatActionEndpointStartsAndAdvancesReviewOnTheSameThread()
    {
        var model = new DamageReportClient();
        var services = new ServiceCollection().AddLogging().AddDamagedShipmentSample();
        services.AddBbQChatWidgets(options => options.ChatClientFactory = _ => model);
        using var provider = services.BuildServiceProvider();
        var app = new ApplicationBuilder(provider);
        app.MapBbQChatEndpoints();
        var dispatch = app.Build();

        var start = await PostAction(null, new { });
        Assert.False(string.IsNullOrWhiteSpace(start.ThreadId));
        Assert.Contains("Model suggestion: Desk lamp, unusable", Step(start).Hint);
        var choice = Step(start).Choices.Single(option => option.Label == "Desk lamp").Action;
        var next = await PostAction(start.ThreadId, new { choice });
        Assert.Equal(start.ThreadId, next.ThreadId);
        Assert.Equal(Step(start).Id, Step(next).Id);
        Assert.Contains("desk lamp", Step(next).Content);
        Assert.Equal(1, model.Calls);
        Assert.Empty(provider.GetRequiredService<IThreadService>().GetMessage(start.ThreadId!).Turns);

        async Task<ChatTurn> PostAction(string? threadId, object payload)
        {
            using var scope = provider.CreateScope();
            using var request = new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(new
                { action = DamagedShipmentAction.ActionName, threadId, payload }));
            using var response = new MemoryStream();
            var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
            context.Request.Method = HttpMethods.Post;
            context.Request.Path = "/api/chat/action";
            context.Request.Body = request;
            context.Response.Body = response;
            await dispatch(context);
            Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
            response.Position = 0;
            return (await JsonSerializer.DeserializeAsync<ChatTurn>(response, Serialization.Default))!;
        }
    }

    [Fact]
    public void ChangingReplacementToRefundKeepsItemAndRoutesOverLimitToSupervisor()
    {
        using var review = new DamagedShipmentReview();
        const string thread = "customer";
        var start = Step(review.Start(thread, "Model suggestion: Desk lamp, unusable."));
        Assert.Contains("Model suggestion", start.Hint);
        var item = Choose(review, start, "Desk lamp", thread);
        var options = Choose(review, item, "Unusable", thread);
        var address = Choose(review, options, "Request replacement", thread);
        Assert.Equal("Demo delivery address", Assert.Single(address.Choices).InputLabel);

        var missing = Choose(review, address, "Review replacement", thread, "  ");
        Assert.Equal(address.StepNumber, missing.StepNumber);
        Assert.NotNull(missing.Error);

        var wrongThread = Choose(review, address, "Review replacement", "different", "1 Sample Street");
        Assert.Equal(0, wrongThread.StepNumber);
        Assert.DoesNotContain("Sample Street", wrongThread.Content);

        var confirmation = Choose(review, address, "Review replacement", thread, "1 Sample Street");
        Assert.Equal(start.Id, confirmation.Id);
        Assert.Contains("1 Sample Street", confirmation.Content);
        Assert.Equal(new[] { "Confirm", "Change resolution", "Cancel review" }, confirmation.Choices.Select(choice => choice.Label));
        Assert.All(confirmation.Choices, choice => Assert.Null(choice.InputLabel));

        var changed = Choose(review, confirmation, "Change resolution", thread);
        Assert.Contains("Desk lamp", changed.Content);
        var stale = Choose(review, confirmation, "Confirm", thread);
        Assert.Equal(changed.StepNumber, stale.StepNumber);
        Assert.NotNull(stale.Error);

        var refund = Choose(review, changed, "Review refund", thread);
        Assert.Equal("damaged-shipment", refund.RendererKey);
        Assert.Equal("refund-review", refund.StepKey);
        Assert.Equal(62m, refund.Presentation!.Value.GetProperty("refund").GetDecimal());
        Assert.Equal(50m, refund.Presentation.Value.GetProperty("approvalLimit").GetDecimal());
        Assert.Contains("£10.00", refund.Content);
        Assert.Contains("£62.00", refund.Content);
        Assert.DoesNotContain("Sample Street", refund.Content);
        Assert.Contains("supervisor", refund.Hint);
        var completed = Choose(review, refund, "Confirm", thread);

        var duplicate = Choose(review, refund, "Confirm", thread);
        Assert.Equal(completed.StepNumber, duplicate.StepNumber);
        Assert.NotNull(duplicate.Error);

        Assert.Equal(start.Id, completed.Id);
        Assert.Empty(completed.Choices);
        Assert.Contains("£62.00 sent to supervisor review", completed.Content);
    }

    [Theory]
    [InlineData("Chair mat", "Unusable", "£38.00")]
    [InlineData("Desk lamp", "Damaged but usable", "£26.00")]
    public void EligibleRefundsApplyCreditAndCanBeApproved(string itemName, string condition, string amount)
    {
        using var review = new DamagedShipmentReview();
        var start = Step(review.Start("customer"));
        var item = Choose(review, start, itemName, "customer");
        var options = Choose(review, item, condition, "customer");
        Assert.DoesNotContain(options.Choices, choice => choice.Label == "Request replacement");

        var refund = Choose(review, options, "Review refund", "customer");
        Assert.Contains(amount, refund.Content);
        Assert.Null(refund.Hint);
        var completed = Choose(review, refund, "Confirm", "customer");
        Assert.Contains(amount + " approved", completed.Content);
    }

    [Theory]
    [InlineData("Confirm", "Demo case escalated")]
    [InlineData("Cancel review", "Review cancelled")]
    public void EscalationAcceptsAReasonAndCanBeConfirmedOrCancelled(string finalChoice, string outcome)
    {
        using var review = new DamagedShipmentReview();
        var item = Choose(review, Step(review.Start("customer")), "Storage tray", "customer");
        var options = Choose(review, item, "Unusable", "customer");
        var reason = Choose(review, options, "Escalate case", "customer");
        Assert.Equal("Reason for escalation", Assert.Single(reason.Choices).InputLabel);

        var invalid = Choose(review, reason, "Review escalation", "customer", new string('x', 241));
        Assert.NotNull(invalid.Error);
        var confirmation = Choose(review, reason, "Review escalation", "customer", "Inspect the packaging.");
        Assert.Contains("Inspect the packaging.", confirmation.Content);
        Assert.Contains(outcome, Choose(review, confirmation, finalChoice, "customer").Content);
    }

    private static WorkflowStepState Choose(DamagedShipmentReview review, WorkflowStepState step,
        string choice, string thread, string? answer = null) =>
        Step(review.Advance(thread, step.Choices.Single(option => option.Label == choice).Action, answer));

    private static WorkflowStepState Step(ChatTurn turn)
    {
        Assert.Empty(turn.Widgets!);
        return Assert.Single(turn.Workflows!);
    }

    private sealed class DamageReportClient : IChatClient
    {
        public int Calls { get; private set; }
        public void Dispose() { }
        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages,
            ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant,
                """{"item":"lamp","condition":"unusable","summary":"The lamp is cracked."}""")));
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages,
            ChatOptions? options = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
