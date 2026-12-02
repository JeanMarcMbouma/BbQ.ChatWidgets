using System.Globalization;
using System.Text.Json;
using BbQ.ChatWidgets.Models;
using BbQ.ChatWidgets.Workflows;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Caching.Memory;

namespace BbQ.ChatWidgets.Sample.Shared.Workflows;

public sealed class DamagedShipmentReview : IDisposable
{
    public const string ActionPrefix = "sample.damage/";
    private const string Title = "Damaged shipment review";
    private const decimal GoodwillCredit = 10m;
    private const decimal ApprovalLimit = 50m;

    internal static readonly DemoItem[] Items =
    [
        new("lamp", "Desk lamp", 72m, 1),
        new("mat", "Chair mat", 48m, 0),
        new("tray", "Storage tray", 26m, 0)
    ];

    private readonly MemoryCache sessions = new(new MemoryCacheOptions { SizeLimit = 256 });

    public ChatTurn Start(string threadId, string? modelHint = null)
    {
        var id = ActionPrefix + Guid.NewGuid().ToString("N");
        var session = new Session(modelHint);
        sessions.Set((threadId, id), session, new MemoryCacheEntryOptions()
            .SetSlidingExpiration(TimeSpan.FromMinutes(20)).SetSize(1));
        return Turn(threadId, Snapshot(id, session));
    }

    public ChatTurn Advance(string threadId, string action, string? answer)
    {
        const string unavailable = "This review is unavailable. Start a new damaged shipment review.";
        var end = action.StartsWith(ActionPrefix, StringComparison.Ordinal) ? action.IndexOf('/', ActionPrefix.Length) : -1;
        var id = end > 0 ? action[..end] : null;
        if (id is null || !sessions.TryGetValue((threadId, id), out Session? session) || session is null)
        {
            return id is null
                ? new ChatTurn(ChatRole.Assistant, unavailable, [], threadId)
                : Turn(threadId, new(id, Title, 0, unavailable, null, []));
        }

        lock (session)
        {
            var current = session.State;
            var choice = Options(current).FirstOrDefault(option => Action(id, current.Revision, option.Key) == action);
            if (choice is null)
                return Turn(threadId, Snapshot(id, session, "Choose an option from the current step."));

            answer = answer?.Trim();
            if (choice.InputLabel is not null && (string.IsNullOrEmpty(answer) || answer.Length > 240))
                return Turn(threadId, Snapshot(id, session, "Enter a value of 1 to 240 characters to continue."));

            session.State = Next(current, choice.Key, answer) with { Revision = current.Revision + 1 };
            return Turn(threadId, Snapshot(id, session));
        }
    }

    private static ReviewState Next(ReviewState state, string action, string? answer) =>
        state.Stage switch
        {
            Stage.Item => state with { Item = Items.Single(item => item.Id == action), Stage = Stage.Condition },
            Stage.Condition => state with { Usable = action == "usable", Stage = Stage.Resolution },
            Stage.Resolution => state with
            {
                Resolution = action switch
                {
                    "replacement" => Resolution.Replacement,
                    "refund" => Resolution.Refund,
                    _ => Resolution.Escalation
                },
                Stage = action == "refund" ? Stage.Review : Stage.Details
            },
            Stage.Details => state with { Details = answer, Stage = Stage.Review },
            Stage.Review when action == "change" => state with
            {
                Stage = Stage.Resolution,
                Resolution = null,
                Details = null
            },
            Stage.Review => state with
            {
                Stage = Stage.Complete,
                Outcome = action == "cancel" ? "Review cancelled. The sample order is unchanged." : Outcome(state),
                Details = null
            },
            _ => throw new InvalidOperationException("The completed review has no transitions.")
        };

    private static IReadOnlyList<Option> Options(ReviewState state) => state.Stage switch
    {
        Stage.Item => Items.Select(item => new Option(item.Id, item.Name)).ToArray(),
        Stage.Condition => [new("usable", "Damaged but usable"), new("unusable", "Unusable")],
        Stage.Resolution when !state.Usable && state.Item!.ReplacementStock > 0 =>
            [new("replacement", "Request replacement"), new("refund", "Review refund"), new("escalation", "Escalate case")],
        Stage.Resolution => [new("refund", "Review refund"), new("escalation", "Escalate case")],
        Stage.Details when state.Resolution is Resolution.Replacement =>
            [new("details", "Review replacement", "Demo delivery address")],
        Stage.Details => [new("details", "Review escalation", "Reason for escalation")],
        Stage.Review => [new("confirm", "Confirm"), new("change", "Change resolution"), new("cancel", "Cancel review")],
        _ => []
    };

    private static WorkflowStepState Snapshot(string id, Session session, string? error = null)
    {
        var state = session.State;
        var item = state.Item;
        var content = state.Stage switch
        {
            Stage.Item => "Order DEMO-7321 contains a desk lamp, a chair mat, and a storage tray. Which item was damaged?",
            Stage.Condition => $"The damaged item is the {item!.Name.ToLowerInvariant()}. Can the customer still use it?",
            Stage.Resolution => $"Selected item: {item!.Name}. Choose a resolution.",
            Stage.Details when state.Resolution is Resolution.Replacement => "Where should the demo replacement be sent?",
            Stage.Details => "Why should a supervisor review this case?",
            Stage.Review => ReviewSummary(state),
            _ => state.Outcome!
        };
        var hint = state.Stage switch
        {
            Stage.Item => session.ModelHint,
            Stage.Resolution when state.Usable => "Usable items qualify for a partial refund in this demo.",
            Stage.Resolution when item!.ReplacementStock == 0 => "There are no replacements in stock for this item.",
            Stage.Review when state.Resolution is Resolution.Refund && Refund(state) > ApprovalLimit =>
                "Confirming sends this case to a supervisor for approval.",
            _ => null
        };
        var choices = Options(state).Select(option => new WorkflowStepChoice(
            Action(id, state.Revision, option.Key), option.Label, option.InputLabel)).ToArray();
        var isRefund = state.Stage == Stage.Review && state.Resolution is Resolution.Refund;
        return new(id, Title, state.Revision, content, hint, choices, error)
        {
            RendererKey = "damaged-shipment",
            StepKey = isRefund ? "refund-review" : null,
            Presentation = isRefund ? JsonSerializer.SerializeToElement(new
            {
                item = item!.Name,
                itemPrice = item.Price,
                eligibleAmount = EligibleAmount(state),
                credit = Math.Min(GoodwillCredit, EligibleAmount(state)),
                refund = Refund(state),
                approvalLimit = ApprovalLimit,
                currency = "GBP"
            }) : null
        };
    }

    private static string ReviewSummary(ReviewState state)
    {
        var item = state.Item!;
        return state.Resolution switch
        {
            Resolution.Replacement => $"Review replacement for {item.Name}.\nAvailable stock: {item.ReplacementStock}.\nDemo delivery address: {state.Details}",
            Resolution.Escalation => $"Review escalation for {item.Name}.\nReason: {state.Details}",
            _ => $"Review refund for {item.Name}.\nItem price: {Money(item.Price)}.\n" +
                $"Eligible amount ({(state.Usable ? "50% for a usable item" : "full item price")}): {Money(EligibleAmount(state))}.\n" +
                $"Prior goodwill credit applied: {Money(Math.Min(GoodwillCredit, EligibleAmount(state)))}.\n" +
                $"Proposed refund: {Money(Refund(state))}. Agent approval limit: {Money(ApprovalLimit)}."
        };
    }

    private static string Outcome(ReviewState state) => state.Resolution switch
    {
        Resolution.Replacement => $"Demo replacement requested for {state.Item!.Name}.",
        Resolution.Escalation => $"Demo case escalated for {state.Item!.Name}.",
        _ when Refund(state) > ApprovalLimit => $"Demo refund of {Money(Refund(state))} sent to supervisor review.",
        _ => $"Demo refund of {Money(Refund(state))} approved for {state.Item!.Name}."
    };

    private static decimal EligibleAmount(ReviewState state) => state.Usable ? state.Item!.Price / 2 : state.Item!.Price;
    private static decimal Refund(ReviewState state) => Math.Max(0m, EligibleAmount(state) - GoodwillCredit);
    private static string Money(decimal amount) => amount.ToString("C2", CultureInfo.GetCultureInfo("en-GB"));
    private static string Action(string id, int revision, string key) => FormattableString.Invariant($"{id}/{revision}/{key}");

    private static ChatTurn Turn(string threadId, WorkflowStepState step) =>
        new(ChatRole.Assistant, "", [], threadId) { Workflows = [step] };

    public void Dispose() => sessions.Dispose();

    internal sealed record DemoItem(string Id, string Name, decimal Price, int ReplacementStock);
    private sealed record Option(string Key, string Label, string? InputLabel = null);
    private sealed record ReviewState(
        Stage Stage = Stage.Item, int Revision = 1, DemoItem? Item = null, bool Usable = false,
        Resolution? Resolution = null, string? Details = null, string? Outcome = null);
    private sealed class Session(string? modelHint)
    {
        public string? ModelHint { get; } = modelHint;
        public ReviewState State { get; set; } = new();
    }

    private enum Stage { Item, Condition, Resolution, Details, Review, Complete }
    private enum Resolution { Replacement, Refund, Escalation }
}
