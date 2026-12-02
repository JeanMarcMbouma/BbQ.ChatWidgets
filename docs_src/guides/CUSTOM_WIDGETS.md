# Add a custom widget

A custom widget extends the server contract, the client model and the renderer. Use the same discriminator in all three. The weather sample uses `weather` and exposes city and stream ID as top-level properties.

```csharp
using BbQ.ChatWidgets.Models;

public sealed record WeatherWidget(string Label, string Action, string City, string StreamId)
    : ChatWidget(Label, Action)
{
    public override string Purpose => "Show weather updates for a city.";
}
```

Register a template inside your existing `AddBbQChatWidgets` configuration.

```csharp
options.WidgetRegistryConfigurator = registry =>
    registry.Register(new WeatherWidget("Weather", "weather_update", "London", "weather-stream"));
```

The registry derives `weather` from the record name. In strict mode the model emits the widget through `emit_widgets`. With registered-action validation enabled, register the widget's action with the host as well. [Action registration](CUSTOM_ACTION_HANDLERS.md)

## Render it in a browser

Register the corresponding TypeScript class once at client startup using `customWidgetRegistry.registerClass('weather', WeatherWidget)`. The class extends the client-side `ChatWidget` and implements `toObject()`. Then `ChatWidget.fromObject` can construct it from a response. [Client weather model](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/blob/master/Sample/BbQ.ChatWidgets.Sample.React/ClientApp/src/widgets/WeatherWidget.ts)

With the DOM renderer, give the manager an SSR renderer with a per-type override. This example displays the city as text.

```typescript
import { SsrWidgetRenderer, WidgetManager } from '@bbq-chat/widgets';

const manager = new WidgetManager();
manager.registerRenderer(new SsrWidgetRenderer({
  renderers: {
    weather(widget) {
      const city = document.createElement('p');
      city.textContent = String(widget.city);
      return city.outerHTML;
    }
  }
}));
```

For native components, use the framework's renderer registry. [Angular custom widget demo](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/blob/master/Sample/BbQ.ChatWidgets.Sample.Angular/ClientApp/src/app/pages/custom-widget-demo/custom-widget-demo.component.ts) · [Blazor clock component](https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/blob/master/Sample/BbQ.ChatWidgets.Sample.Blazor/Components/CustomWidgets/ClockWidgetComponent.razor)
