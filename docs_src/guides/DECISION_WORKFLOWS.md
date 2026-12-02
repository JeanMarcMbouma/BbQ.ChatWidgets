# Decision workflows in chat

Use a decision workflow when the next control depends on a choice the user makes. For example, accepting a draft can finish a review while returning it opens a form asking what needs to change.

| Integration decision | Model-authored workflow | Host-authored workflow |
| --- | --- | --- |
| Who chooses the steps? | The assistant generates a graph in response to the prompt. | The application defines a `DecisionWorkflow` in C#. |
| What can guard a choice? | A generated form can require a nonblank text answer. | A route can evaluate its payload with a host-defined `AcceptsPayload` predicate. |
| Who owns progress? | The chat service advances its in-process session through the action endpoint. | The host stores the current step and calls `TryAdvance`. |
| What happens at approval? | The conversation moves to the selected step. | The host can authorize and execute an operation before returning the next turn. |

## Let the assistant create a workflow during chat

Ask the assistant, “Walk me through reviewing a draft announcement. Let me accept it or send it back with a reason.” The built-in `workflow` type lets the model author the steps, prompts, hints, and destinations in that response. With the chat endpoints mapped and a model configured, send that prompt to `POST /api/chat/message`. Both strict tool calls and structured responses support the graph. The following is one example of a model-generated widget.

```json
{
  "type": "workflow", "action": "start_workflow", "label": "Draft review",
  "steps": [
    {"content": "How should we handle this draft?", "hint": "Read the wording before you decide.", "choices": [
      {"label": "Accept", "next": 1, "inputLabel": null},
      {"label": "Return for edits", "next": 2, "inputLabel": "What should change?"}
    ]},
    {"content": "Draft accepted in this review.", "choices": [], "hint": null},
    {"content": "Draft marked for revision in this review.", "choices": [], "hint": null}
  ]
}
```

The server validates the graph and opens step zero in the same response. Its `ChatTurn` contains the first prompt and hint in `content`, plus ordinary buttons and forms in `widgets`. Render those controls with the existing client renderer.

### Submit a choice

Post to `/api/chat/action` using the same chat route prefix as the message endpoint. Copy `threadId` from the returned turn and `action` from the **clicked widget**. These two placeholders represent values supplied by the server.

```json
{
  "threadId": "<threadId from the turn>",
  "action": "<action from the Return for edits form>",
  "payload": { "answer": "Please add the release date." }
}
```

| Interaction | Payload | What to render from the returned turn |
| --- | --- | --- |
| Click a button | `{}` | The destination prompt and its controls |
| Submit a choice with an `inputLabel` | `{"answer":"Please add the release date."}` | The destination after the server accepts a nonblank string |
| Submit missing input or click a stale choice in an active session | The submitted payload | The current step and guidance for retrying |
| Finish a branch | The final choice's payload | The terminal message and its empty widget list |
| Use an expired session or a different thread | Any payload | An unavailable message and an empty widget list |

Each accepted choice advances the server session without another model call. In the example, the server checks the reason and records the destination turn in the chat history. An application that needs the reason on a ticket must capture it in its own handler or integration.

### Graph and session limits

A generated graph has 2–32 reachable steps. Each step has nonblank content and at most eight choices. The first step needs a choice. Each `next` is a zero-based index pointing to a later step. An empty choices array ends the branch.

The built-in session store holds up to 4,096 workflows per application process. An hour of inactivity expires a session, and a restart clears it. In a multi-instance deployment, route subsequent decisions to the process that started the workflow. For a durable approval or an operation such as publishing, the host-authored API below lets your application own the state and the business operation.

## Define a workflow in .NET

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

var turn = workflow.Render(workflow.InitialStep, threadId: "release-review");
```

Send the turn through your usual chat response. To customise a gate, change its copy, supply a different widget, or add another route. A form can collect a reason for returning a draft. The route uses the widget's action identifier. Set `AcceptsPayload` on a route to evaluate submitted data before advancing. For example, a host that binds input to a `ChangeRequest` record can use this gate on its form route.

```csharp
var reasonForm = new FormWidget("Return for edits", "revise", [
    new FormField { Name = "reason", Label = "Reason", Type = "input", Required = true }
], [new FormAction("submit", "Return draft")]);

var returnRoute = new DecisionRoute(reasonForm, "editing")
{
    AcceptsPayload = payload => payload is ChangeRequest request
        && !string.IsNullOrWhiteSpace(request.Reason)
};

// Declare this DTO in the host application.
public sealed record ChangeRequest(string Reason);
```

Use this route in place of the draft step's return button and bind the submitted `reason` field to the DTO before calling `TryAdvance`. Pass the bound record, JSON element, or form dictionary your handler receives. The predicate receives that same object. If the payload is missing or the predicate returns false, the workflow returns false and keeps the current step. Unguarded routes still accept the original action-only overload.

## Handle decisions on the server

1. Load the workflow instance and its current step and revision from your store. Check the caller's permission for this record and action.
2. Call `workflow.TryAdvance(currentStep, action, payload, out var nextStep)`. A false result means the action is unavailable or its gate rejected the payload. Render the stored step again if the client needs to refresh.
3. Validate the payload and perform the domain operation. Persist the transition using the expected revision. Couple side effects and state updates transactionally or through an idempotent outbox so duplicate clicks and stale tabs cannot repeat the operation.
4. Return `workflow.Render(nextStep, threadId)` after the transition succeeds. Terminal steps have an empty widget list.

In this flow the host supplies the pre-approval hint and owns the current step. A gate evaluates submitted input. The application authorizes the caller and commits the business operation.

## Try the purchase review

Run `dotnet run --project Sample/BbQ.ChatWidgets.Sample.Blazor -- --OpenAI:ApiKey=playground-only` and open the printed URL. The placeholder satisfies sample startup. The playground itself makes no model calls. Choose **Make a decision** → **Review approval**. Use **Go back** to try the other branch, or confirm and inspect the terminal state. **Reset** starts a fresh example. The playground keeps its state in the component and performs no purchase.
