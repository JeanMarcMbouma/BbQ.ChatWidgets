# Strongly typed action payloads

A form field's `name` becomes a property in the submitted payload. For the feedback example, the client sends the following request body to the action endpoint.

```json
{"action":"submit_feedback","threadId":"<returned thread ID>","payload":{"rating":"good","comments":"Quick delivery"}}
```

The host maps `FeedbackAction` to `FeedbackPayload` and `FeedbackHandler` with `RegisterHandler`. The handler receives the deserialized record, thread ID and service provider. Validate the values before performing the operation, then return the next `ChatTurn`. [Full implementation and DI registration](CUSTOM_ACTION_HANDLERS.md)

To evaluate a payload before advancing to another step, attach an `AcceptsPayload` predicate to a host-authored decision route. [Decision workflow example](DECISION_WORKFLOWS.md)
