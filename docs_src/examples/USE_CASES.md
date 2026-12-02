# Use cases and tutorials

## 1. Support/triage bot

Classify an incoming message, choose a registered agent and return its response in the current thread. The shared sample defines the intent categories, registers the classifier and maps each category to its agent. Follow the [triage setup](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/blob/master/Sample/BbQ.ChatWidgets.Sample.Shared/Agents/SharedTriageSetup.cs) alongside the [triage guide](../guides/TRIAGE_AGENT.md).

With the sample host running, set `CHAT_BASE_URL` to its printed URL and send a message to the agent pipeline.

```sh
curl "$CHAT_BASE_URL/api/chat/agent" -H 'Content-Type: application/json' \
  -d '{"message":"I need help getting started."}'
```

## 2. Form-based chat

In the sample chat, ask for a feedback form with a rating and comments. The form's `action` selects the handler and its field names become payload keys. The client submits the current thread ID with the fields. Start with the [feedback form JSON](../widgets/WIDGET_TYPES.md#collect-input-with-a-form), then implement the [typed feedback handler](../guides/CUSTOM_ACTION_HANDLERS.md). The [browser walkthrough](../GETTING_STARTED.md#render-a-turn-and-submit-the-next-choice) shows how to post the action and display its response.

A feedback submit carries the same action ID as the form. Replace the thread ID with the one received from the message endpoint.

```json
{
  "threadId": "<returned thread ID>",
  "action": "submit_feedback",
  "payload": { "rating": "good", "comments": "The walkthrough helped." }
}
```

## 3. Streaming and real-time updates

Open the sample's streaming chat page to watch an assistant reply arrive. Open the clock example for updates that originate on the server independently of a chat message. Use the [streaming walkthrough](CUSTOM_IMPLEMENTATION.md) for the two endpoints and their clients.

## 4. Widget actions and interactions

For a single decision, render a button carrying a registered action ID. For a sequence, ask for a draft-review workflow with **Accept** and **Return for edits** choices. The server opens the first step and evaluates each submitted choice. When business rules determine which transitions are allowed, define the steps in C# and evaluate the payload with `AcceptsPayload`. [Workflow tutorial and purchase review playground](../guides/DECISION_WORKFLOWS.md)
