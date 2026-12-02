# Add a callable AI tool

Implement `IAIToolsProvider.GetAITools()` to expose a function to the chat client. This provider adds a unit conversion tool.

```csharp
using BbQ.ChatWidgets.Abstractions;
using Microsoft.Extensions.AI;

public sealed class ConversionTools : IAIToolsProvider
{
    public IReadOnlyList<AITool> GetAITools() => [
        AIFunctionFactory.Create(
            (double kilometres) => kilometres / 1.609344,
            new AIFunctionFactoryOptions {
                Name = "kilometres_to_miles",
                Description = "Convert a distance in kilometres to miles."
            })
    ];
}
```

Set `options.ToolProviderFactory = _ => new ConversionTools();` inside your chat configuration. The default provider contributes an empty list of application tools. In strict tool-call mode the service supplies `emit_widgets` separately and adds the application's tools. A function-invoking chat client executes calls. Structured-response mode uses the response schema and clears the tool list. [Generation modes](../SCHEMA_FIRST_MIGRATION.md)
