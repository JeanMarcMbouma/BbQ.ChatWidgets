using BbQ.ChatWidgets.Models;
using BbQ.ChatWidgets.Workflows;

namespace BbQ.ChatWidgets.Sample.Blazor.Components;

internal static class PurchaseReview
{
    internal static readonly DecisionWorkflow Workflow = new("review", [
        new("review", "The design team requested two monitors for £240.", [
            new(new ButtonWidget("Review approval", "review_approval"), "confirm"),
            new(new ButtonWidget("Request changes", "request_changes"), "returned")
        ]),
        new("confirm", "Approve £240 for two monitors?", [
            new(new ButtonWidget("Confirm approval", "confirm_approval"), "approved"),
            new(new ButtonWidget("Go back", "back"), "review")
        ], PreApprovalHint: "In this demo, confirmation marks the request ready for purchasing."),
        new("approved", "The sample request is ready for purchasing.", []),
        new("returned", "The sample request has been returned for changes.", [])
    ]);
}
