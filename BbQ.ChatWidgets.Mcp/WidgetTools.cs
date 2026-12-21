using System.Text.Json;
using BbQ.ChatWidgets.Abstractions;
using BbQ.ChatWidgets.Models;
using BbQ.ChatWidgets.Services;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Protocol;
using static BbQ.ChatWidgets.Mcp.ToolResponses;

namespace BbQ.ChatWidgets.Mcp;

internal sealed class WidgetTools
{
    private const string Restrictions = "Display only. Use the literal action 'display' and omit imageUrl.";
    private const int MaxLength = 16_384;

    private static bool CanRender(WidgetDefinition definition) =>
        definition.Type == "card" && definition.RuntimeType == typeof(CardWidget) ||
        definition.Type == "progressbar" && definition.RuntimeType == typeof(ProgressBarWidget);

    public CallToolResult List(IServiceProvider services)
    {
        var widgets = services.GetRequiredService<IWidgetSchemaCatalogue>().Definitions.Select(d =>
            new { d.Type, d.SchemaVersion, canRender = CanRender(d) }).ToArray();
        return Success(string.Join("\n", widgets.Select(w =>
            $"{w.Type} {w.SchemaVersion}" + (w.canRender ? " (passive preview)" : ""))), new { widgets });
    }

    public CallToolResult Describe(IServiceProvider services, string type)
    {
        if (!services.GetRequiredService<IWidgetSchemaCatalogue>().TryGetDefinition(type, out var definition))
            return Error("unknown_widget", "Choose a type returned by list_widgets.");
        var canRender = CanRender(definition);
        var guidance = canRender ? Restrictions : "Standalone preview via render_widget is unavailable for this type.";
        return Success($"{guidance}\n{definition.Schema.GetRawText()}",
            new { definition.Type, definition.SchemaVersion, definition.Schema, definition.Description, canRender, guidance });
    }

    public CallToolResult Render(IServiceProvider services, Dictionary<string, JsonElement> widget)
    {
        // A dictionary emits an object schema, required by MCP clients that reject boolean property schemas.
        var candidate = JsonSerializer.SerializeToElement(widget);
        var catalogue = services.GetRequiredService<IWidgetSchemaCatalogue>();
        if (candidate.ValueKind != JsonValueKind.Object || System.Text.Encoding.UTF8.GetByteCount(candidate.GetRawText()) > MaxLength ||
            !candidate.TryGetProperty("type", out var type) || type.ValueKind != JsonValueKind.String ||
            !catalogue.TryGetDefinition(type.GetString()!, out var definition) || !CanRender(definition))
            return Error("unsupported_widget", "Use a registered card or progressbar within 16 KiB.");

        if (!candidate.TryGetProperty("action", out var action) || action.ValueKind != JsonValueKind.String ||
            action.GetString() != "display" || candidate.TryGetProperty("imageUrl", out var url) && url.ValueKind != JsonValueKind.Null)
            return Error("invalid_widget", Restrictions);

        var validator = services.GetService<IWidgetValidator>() ?? new DefaultWidgetValidator();
        var validation = validator.Validate(candidate, new WidgetValidationContext(catalogue));
        if (!validation.IsValid)
            return Error("invalid_widget", validation.Diagnostics.First().Message);

        var label = candidate.GetProperty("label").GetString();
        string text;
        if (definition.Type == "progressbar")
        {
            if (candidate.GetProperty("value").ValueKind != JsonValueKind.Number ||
                candidate.GetProperty("max").ValueKind != JsonValueKind.Number ||
                !candidate.GetProperty("value").TryGetInt32(out var value) ||
                !candidate.GetProperty("max").TryGetInt32(out var max) || max <= 0 || value < 0 || value > max)
                return Error("invalid_widget", "Progress needs integers in the range 0 to a positive max.");
            text = $"{label}: {value}/{max}";
        }
        else
        {
            var body = candidate.TryGetProperty("description", out var description) ? description.GetString() : null;
            text = $"{candidate.GetProperty("title").GetString()} — {label}\n{body}".TrimEnd();
        }
        return Success(text, new { widget });
    }
}
