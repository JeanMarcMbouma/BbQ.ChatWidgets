# Add an approval step to a conversation

A draft release note can start with two choices. The author can return it for edits or review what publishing will do. Only the review step offers **Publish**. Each step produces a regular `ChatTurn`, so existing React, Angular, Blazor and JavaScript clients can render its text and controls.

```csharp
using BbQ.ChatWidgets.Models;
using BbQ.ChatWidgets.Workflows;

var workflow = new DecisionWorkflow("draft", [
    new("draft", "The release note is ready for review.", [
        new(new ButtonWidget("Review publication", "review"), "confirm"),
        new(new ButtonWidget("Return for edits", "revise"), "editing")
    ]),
    new("confirm", "Publish this release note?", [
        new(new ButtonWidget("Publish", "publish"), "published"),
        new(new ButtonWidget("Back to draft", "back"), "draft")
    ], PreApprovalHint: "The note will appear on the public changelog."),
    new("editing", "Returned to the author for edits.", []),
    new("published", "The release note is public.", [])
]);

var turn = workflow.Render(workflow.InitialStep, threadId);
```

Send the turn through your usual chat response. To customise a gate, change its copy, supply a different widget, or add another route. For example, a form can collect a reason for returning a draft. The route uses the widget's action identifier. Set `AcceptsPayload` on a route to evaluate submitted data before advancing. For example, a host that binds input to a `ChangeRequest` record can use this gate:

```csharp
var returnRoute = new DecisionRoute(reasonForm, "editing")
{
    AcceptsPayload = payload => payload is ChangeRequest request
        && !string.IsNullOrWhiteSpace(request.Reason)
};
```

Pass the bound record, JSON element, or form dictionary your handler receives. The predicate receives that same object. If the payload is missing or the predicate returns false, the workflow returns false and keeps the current step. Unguarded routes still accept the original action-only overload.

## Handle decisions on the server

1. Load the workflow instance and its current step and revision from your store. Check the caller's permission for this record and action.
2. Call `workflow.TryAdvance(currentStep, action, payload, out var nextStep)`. A false result means the action is unavailable or its gate rejected the payload. Render the stored step again if the client needs to refresh.
3. Validate the payload and perform the domain operation. Persist the transition using the expected revision. Couple side effects and state updates transactionally or through an idempotent outbox so duplicate clicks and stale tabs cannot repeat the operation.
4. Return `workflow.Render(nextStep, threadId)` after the transition succeeds. Terminal steps have an empty widget list.

The pre-approval hint is explanatory copy supplied by the host. A generated response can introduce the task. The host chooses the workflow and its permitted actions.

## Try the purchase review

Run `dotnet run --project Sample/BbQ.ChatWidgets.Sample.Blazor -- --OpenAI:ApiKey=playground-only` and open the printed URL. The placeholder satisfies sample startup. The playground itself makes no model calls. Choose **Make a decision** → **Review approval**. Use **Go back** to try the other branch, or confirm and inspect the terminal state. **Reset** starts a fresh example. The playground keeps its state in the component and performs no purchase.
