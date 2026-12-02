# Handle a widget action

For a form that submits feedback, give the widget the action ID `submit_feedback`. A client submits that ID, the current thread ID and an object such as `{"rating":"good","comments":"Quick delivery"}` to `POST /api/chat/action`.

## Define the payload, action and handler

```csharp
using BbQ.ChatWidgets.Abstractions;
using BbQ.ChatWidgets.Models;
using Microsoft.Extensions.AI;

public sealed record FeedbackPayload(string Rating, string? Comments);

public sealed class FeedbackAction : IWidgetAction<FeedbackPayload>
{
    public string Name => "submit_feedback";
    public string Description => "Receive a rating and optional comments.";
    public string PayloadSchema => """{"type":"object","properties":{"rating":{"type":"string"},"comments":{"type":"string"}},"required":["rating"]}""";
}

public sealed class FeedbackHandler : IActionWidgetActionHandler<FeedbackAction, FeedbackPayload>
{
    public Task<ChatTurn> HandleActionAsync(FeedbackPayload payload, string threadId, IServiceProvider serviceProvider)
    {
        var message = string.IsNullOrWhiteSpace(payload.Rating)
            ? "Please choose a rating."
            : $"Thank you for your {payload.Rating} rating.";
        return Task.FromResult(new ChatTurn(ChatRole.Assistant, message, ThreadId: threadId));
    }
}
```

Register the handler in DI. Inside your existing chat configuration, map the action type and payload to that handler.

```csharp
using BbQ.ChatWidgets.Extensions;

builder.Services.AddScoped<FeedbackHandler>();
builder.Services.AddBbQChatWidgets(options =>
{
    options.WidgetActionRegistryFactory = (_, registry, resolver) =>
        registry.RegisterHandler<FeedbackAction, FeedbackPayload, FeedbackHandler>(resolver);
});
```

The server deserializes the payload, invokes the handler, and appends its returned turn to the thread. Use a form for submitted fields. A plain button is suitable when its action takes an empty payload. [Shared sample actions](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/blob/master/Sample/BbQ.ChatWidgets.Sample.Shared/SampleActions.cs)
