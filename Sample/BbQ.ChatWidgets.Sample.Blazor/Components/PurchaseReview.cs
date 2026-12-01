using BbQ.ChatWidgets.Models;
using BbQ.ChatWidgets.Workflows;

namespace BbQ.ChatWidgets.Sample.Blazor.Components;

internal static class PurchaseReview
{
    internal static readonly DecisionWorkflow Workflow = new("review", [
        new("review", "The design team requested two monitors for £240.", [
            new(new ButtonWidget("Review approval", "review_approval"), "confirm"),
            new(new ButtonWidget("Request changes", "request_changes"), "reason")
        ]),
        new("confirm", "Approve £240 for two monitors?", [
            new(new ButtonWidget("Confirm approval", "confirm_approval"), "approved"),
            new(new ButtonWidget("Go back", "back"), "review")
        ], PreApprovalHint: "In this demo, confirmation marks the request ready for purchasing."),
        new("reason", "What should the requester change?", [
            new(new FormWidget("Reason for return", "submit_reason", [
                new FormField { Name = "reason", Label = "Reason (at least 10 characters)", Type = "input", Required = true }
            ], [new FormAction("submit", "Return to requester")]), "returned")
            {
                AcceptsPayload = payload => payload is IReadOnlyDictionary<string, object?> fields
                    && fields.TryGetValue("reason", out var value)
                    && value is string reason && reason.Trim().Length >= 10
            },
            new(new ButtonWidget("Go back", "back"), "review")
        ]),
        new("approved", "The sample request is ready for purchasing.", []),
        new("returned", "The sample request has been returned for changes.", [])
    ]);
}
