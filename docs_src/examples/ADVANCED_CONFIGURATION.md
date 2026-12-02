# Advanced Configuration Example

This example shows how to use the various extension points in `BbQChatOptions` to customize the library's behavior, including registering custom widgets and action handlers.

This configuration uses the types from the [custom widget](../guides/CUSTOM_WIDGETS.md), [action handler](../guides/CUSTOM_ACTION_HANDLERS.md), and [instruction provider](../guides/CONFIGURATION.md) examples. Register the chat client in DI before building the host.

## Server-Side Configuration

```csharp
using BbQ.ChatWidgets.Extensions;
using BbQ.ChatWidgets.Models;

builder.Services.AddBbQChatWidgets(options =>
{
    // 1. Change the API route prefix
    options.RoutePrefix = "/api/v1/chat";

    // 3. Register custom widget templates
    options.WidgetRegistryConfigurator = registry =>
    {
        registry.Register(new WeatherWidget("Weather", "weather_update", "London", "weather-stream"));
    };

    // 4. Register custom action handlers
    options.WidgetActionRegistryFactory = (sp, registry, resolver) =>
    {
        // Register a typed handler
        registry.RegisterHandler<FeedbackAction, FeedbackPayload, FeedbackHandler>(resolver);
    };

    // 5. Customize AI instructions
    options.AIInstructionProviderFactory = sp => new MyCustomInstructionProvider();
});

// Don't forget to register your handlers in DI
builder.Services.AddScoped<FeedbackHandler>();
```

## Key Extension Points Explained

### `WidgetRegistryConfigurator`
This is where you tell the library about your custom widgets. By registering a template instance, the library includes its schema in the model-facing widget catalogue.

### `WidgetActionRegistryFactory`
This is where you map widget actions (sent from the client) to server-side handlers. Using `RegisterHandler` ensures that the library can correctly deserialize the incoming payload and route it to the right class.

### `RoutePrefix`
Useful if you need to avoid collisions with other APIs in your application or if you want to version your chat API.

### `AIInstructionProviderFactory`
Allows you to completely override the system prompt sent to the LLM. This is useful for adding global constraints, changing the "personality" of the assistant, or providing additional context about your application's domain.
