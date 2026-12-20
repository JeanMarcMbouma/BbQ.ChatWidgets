# Decision workflows in chat

Use a decision workflow when the next control depends on a choice the user makes. For example, accepting a draft can finish a review while returning it opens a form asking what needs to change.

| Integration decision | Model-authored workflow | Host-authored workflow |
| --- | --- | --- |
| Who chooses the steps? | The assistant generates a graph in response to the prompt. | The application defines a `DecisionWorkflow` in C#. |
| What can guard a choice? | A generated form can require a nonblank text answer. | A route can evaluate its payload with a host-defined `AcceptsPayload` predicate. |
| Who owns progress? | The chat service advances its in-process session through the action endpoint. | The host stores the current step and calls `TryAdvance`. |
| What happens at approval? | The conversation moves to the selected step. | The host records the decision and owns any separate execution. |

## Rehearse a decision before submitting

Two routes can lead to the same outcome and ask for different information. In the offline demo, replacing a damaged lamp takes one choice if you type a delivery address. Reusing the order address takes three choices and asks for no new text.

Build the standalone demo from the repository root with Node and npm.

```sh
cd js
npm ci
npm run demo:rehearsal
```

Open `artifacts/Decision-Rehearsal.html` from the repository root. It works offline with fictional data and the library's JavaScript wizard.

1. Choose **Replace now** and **Pin and compare**.
2. Open **Find a route by outcome** and choose **Fewest inputs** for the replacement. Both paths end at the same node. The comparison shows the difference in choices and required answers.
3. Select **Start over**, then **Request refund** to compare a different outcome. The submission counter stays at zero.
4. Use **Return to live step** to submit a simulated choice. The demo includes a preview for its opening step only.

![Two routes for replacing a damaged lamp. One asks for the delivery address, the other reuses the original address.](../assets/decision-rehearsal.png)

### Enable previews on generated workflows

In the existing `AddBbQChatWidgets` configuration, set `options.EnableWorkflowPreviews = true`. It defaults to false. The React, Angular and Blazor samples enable it for model-authored workflows. A custom renderer can compose the default wizard or use the preview data directly.

**Check what the viewer may see.** Enabling previews sends all reachable future prompts, hints, field labels and outcomes to the client. Previously delivered snapshots can remain in history. Only enable this when the viewer may read every branch. The text describes the generated graph. The host must still check permissions, business rules and current data before any real operation.

The wizard lets people rewind, pin and compare without providing answers, invoking a model or calling the action handler. Returning to the live step preserves an unfinished answer. A new server snapshot resets the rehearsal. Each live choice still uses the current server-issued action and the normal validation rules. The server recalculates the remaining routes after advancing and omits the preview at completion. Arbitrary host predicates and external side effects are outside the simulation.

### Use the route data in your own UI

Call `WorkflowPreview.Create(workflowWidget)` in .NET to analyse a generated graph without starting a session. It uses the same validation rules as chat. Each terminal node is a distinct outcome, even if two have identical wording. Each choice is a distinct route segment, even when two choices have the same destination.

The optional `step.preview` contains `nodes` starting at the current step and `outcomes` with an exact decimal string `pathCount`. Each route is a list of zero-based choice positions local to consecutive nodes. `shortest` minimises choices, then required answers. `fewestInputs` prioritises required answers, then choices. The server counts paths in one forward pass and keeps two example routes per node. It never expands every combination.

```ts
import { traceWorkflowRoute, type WorkflowStepState } from '@bbq-chat/widgets';

function compareRoutes(step: WorkflowStepState) {
  const preview = step.preview;
  if (!preview) return [];
  return preview.outcomes.map(outcome => ({
    result: preview.nodes[outcome.destination].content,
    routes: outcome.pathCount,
    fastest: traceWorkflowRoute(preview, outcome.shortest),
    leastInput: traceWorkflowRoute(preview, outcome.fewestInputs),
  }));
}
```

Pass `{ startInRehearsal: true }` as the fourth argument to `renderWorkflowWizard` to open directly in preview mode. Steps with validation errors open on the live form so the user can correct them. Preview routes carry no action identifiers. Never post their ordinals to the action endpoint.

## Try order cancellation and refund review

Open **Basic Chat** in the React, Angular, or Blazor sample and select **Order cancellation and refund review**. The sample asks the model to generate a workflow for a fictional unshipped order with a £48 refund. **Keep order** ends the workflow. **Review refund** opens a confirmation step where the reviewer supplies a reason before confirming. All outcomes use sample data.

### See the review and the result

![The real ChatWidgets React sample reviewing a simulated £48 refund and asking for a cancellation reason.](../assets/refund-review.webp)

![The sample marks the review complete. No refund was issued.](../assets/refund-complete.webp)

[Watch the 27-second simulated refund walkthrough](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/releases/download/v1.3.0/ChatWidgets-refund-approval.mp4).

For a local model, point the sample backend at your running llama.cpp server.

```powershell
$env:OpenAI__Endpoint = 'http://127.0.0.1:8080/v1'
$env:OpenAI__ModelId = 'local-model'
$env:OpenAI__UseStructuredResponses = 'true'
# Set OpenAI__ApiKey to the server key, or a placeholder for an unauthenticated local server.
dotnet run --project Sample/BbQ.ChatWidgets.Sample.Blazor
```

For a hosted OpenAI model, use the hosted endpoint and a model that supports function calling. Supply its API key through configuration or a secret store.

```powershell
$env:OpenAI__Endpoint = 'https://api.openai.com/v1'
$env:OpenAI__UseStructuredResponses = 'false'
# Set OpenAI__ModelId to your hosted model.
dotnet run --project Sample/BbQ.ChatWidgets.Sample.Blazor
```

Either command can target `Sample/BbQ.ChatWidgets.Sample.React` or `Sample/BbQ.ChatWidgets.Sample.Angular` instead. Local structured responses and hosted tool calls enter the same workflow validator. The client sends the initial prompt to `/api/chat/message`, then sends each workflow choice and the same thread ID to `/api/chat/action`. The server advances the graph without another model call.

## Try a host-owned damaged shipment review

Open **Basic Chat** in the React, Angular, or Blazor sample and select **Damaged shipment review**. The same [local and hosted model settings](#try-order-cancellation-and-refund-review) apply. A model that supports structured JSON interprets a predefined fictional report and suggests the affected item and condition. Check that suggestion in the wizard before choosing. The sample can continue with the original report if the model is unavailable.

1. Choose **Desk lamp**, then **Unusable**. The wizard offers a replacement because one is in stock.
2. Choose **Request replacement**, enter a demo address, and review the summary.
3. Select **Change resolution** and then **Review refund**. The lamp stays selected and the address is cleared. The host subtracts the £10 prior credit from the £72 item price and shows a £62 proposed refund.
4. Confirm to send the simulated case to supervisor review because the agent limit is £50. Start another review with **Chair mat** and **Unusable** to see a £38 refund within the limit. Choose **Escalate case** to see the required-reason branch.

The shared sample backend owns the order data, stock rules, calculations, and transitions. The launch button and wizard choices post to `POST /api/chat/action`, where `ChatWidgetService` dispatches the registered `review_damaged_shipment` handler. The handler calls the configured model at launch to interpret the damage report. Later choices carry the current server-issued token and any required answer. Each update is a `ChatTurn.workflows` snapshot, so the wizard stays in place. All outcomes are simulated.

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

The server validates the graph and opens its first step in the same response. Each entry in `ChatTurn.workflows` is a server-owned step snapshot with a stable `id`, the step number, question, hint, and available choices. Render each snapshot in a wizard outside the chat transcript and replace it by ID when the next turn arrives. The JavaScript package exposes `renderWorkflowWizard` and `mergeWorkflowSteps`. Blazor provides the `WorkflowWizard` component.

In a Blazor host, load the application's generated scoped stylesheet (`<AppAssembly>.styles.css`) to include the wizard styles. The Blazor sample links this stylesheet in `App.razor`.

### Submit a choice

Post to `/api/chat/action` using the same chat route prefix as the message endpoint. Copy `threadId` from the returned turn and `action` from the selected wizard choice. Submit only the selected choice and its required text. These two placeholders represent values supplied by the server.

```json
{
  "threadId": "<threadId from the turn>",
  "action": "<action from the Return for edits choice>",
  "payload": { "answer": "Please add the release date." }
}
```

| Interaction | Payload | What to render from the returned turn |
| --- | --- | --- |
| Click a button | `{}` | The destination prompt and its controls |
| Submit a choice with an `inputLabel` | `{"answer":"Please add the release date."}` | The destination after the server accepts a nonblank string |
| Submit missing input or click a stale choice in an active session | The submitted payload | The current step and guidance for retrying |
| Finish a branch | The final choice's payload | The completed wizard with an empty choices list |
| Use an expired session or a different thread | Any payload | The unavailable wizard with an empty choices list |

Each accepted choice advances the server session without another model call. In the example, the server checks the reason and records the destination turn in the chat history. An application that needs the reason on a ticket must capture it in its own handler or integration.

### Graph and session limits

A generated graph has 2–32 reachable steps. Each step has nonblank content and at most eight choices. The first step needs a choice. Each `next` is a zero-based index pointing to a later step. An empty choices array ends the branch.

The built-in session store holds up to 4,096 workflows per application process. An hour of inactivity expires a session, and a restart clears it. In a multi-instance deployment, route subsequent decisions to the process that started the workflow. For a durable approval or an operation such as publishing, the host-authored API below lets your application own the state and the business operation.

## Author a custom workflow renderer

A host can set `rendererKey` for the workflow, `stepKey` for the current step, and `presentation` for structured display data. The damaged shipment sample uses `damaged-shipment` and `refund-review`, with the calculated refund and its breakdown in `presentation`. The same sample uses a full renderer for the completed case receipt.

In JavaScript, pass `renderStep` and `renderWizard` in the fourth argument to `renderWorkflowWizard`. Return a DOM node to replace that part of the view, or return no node to use the default. In Blazor, use the corresponding `StepRenderer` and `WizardRenderer` properties on `WorkflowWizard`. They return render fragments.

- A step renderer replaces the body. The wizard keeps progress, hints, validation messages, and choice controls.
- A full renderer owns the view. It can render the default wizard inside its layout, including the custom step body, or supply its own markup. A replacement should show the step error and provide accessible navigation and controls where applicable.
- For custom controls, call `submit(action, answer)` in JavaScript or `SubmitAsync(action, answer)` in Blazor. Use the action from the current snapshot. The shared callback checks the choice and required input and guards against duplicate in-flight submissions. The server still validates and applies the transition.

## Define a workflow in .NET

A draft release note can start with two choices. The author can return it for edits or review what publishing will do. Only the review step offers **Approve for publication**. This example records approval; it does not publish. Each step produces a regular `ChatTurn`, so existing React, Angular, Blazor and JavaScript clients can render its text and controls.

```csharp
using BbQ.ChatWidgets.Models;
using BbQ.ChatWidgets.Workflows;

var workflow = new DecisionWorkflow("draft", [
    new("draft", "The release note is ready for review.", [
        new(new ButtonWidget("Review publication", "review"), "confirm"),
        new(new ButtonWidget("Return for edits", "revise"), "editing")
    ]),
    new("confirm", "Publish this release note?", [
        new(new ButtonWidget("Approve for publication", "approve"), "approved"),
        new(new ButtonWidget("Back to draft", "back"), "draft")
    ], PreApprovalHint: "The note will appear on the public changelog."),
    new("editing", "Returned to the author for edits.", []),
    new("approved", "Approved for publication. Not yet published.", [])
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

## Bind approval to the exact draft

For an outbound post, show the exact copy, destination account, link and media before the reviewer decides. Store the approved revision (or a fingerprint of those fields) in the host. If any reviewed field changes, ask for a fresh approval. Recheck the revision at dispatch; a client button or a successful `TryAdvance` is not authorization to publish.

Track the two steps separately:

| State | What happened |
| --- | --- |
| **Approved** | An authorized reviewer approved the current draft. Nothing has been sent yet. |
| **Awaiting receipt** | The host submitted that approved revision to the destination. |
| **Published** | A destination acknowledgment matches that dispatch attempt and confirms publication. If it only acknowledges queueing, remain pending until publication is confirmed. |

Use a distinct ID for each dispatch attempt. A missing or mismatched acknowledgment leaves publication unconfirmed; a delayed receipt for an earlier attempt must not mark a newer attempt published. Start testing with a fake destination, not a live account. Verify that changing the link blocks the old approval, that a fresh approval can be dispatched, and that a matching receipt is required before the UI shows **Published**.

## Try the purchase review

Run `dotnet run --project Sample/BbQ.ChatWidgets.Sample.Blazor -- --OpenAI:ApiKey=playground-only` and open the printed URL. The placeholder satisfies sample startup. The playground itself makes no model calls. Choose **Make a decision** → **Review approval**. Use **Go back** to try the other branch, or confirm and inspect the terminal state. **Reset** starts a fresh example. The playground keeps its state in the component and performs no purchase.
