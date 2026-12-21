using System.Text.Json;
using System.Text.Json.Serialization;
using BbQ.ChatWidgets.Interactions;
using BbQ.ChatWidgets.Models;

namespace BbQ.ChatWidgets.A2UI;

/// <summary>Parsed values only. The host must authorize and validate the action before dispatch.</summary>
public sealed record A2UiSubmission(string Action, string Kind, IReadOnlyDictionary<string, string> Values);

/// <summary>A single A2UI 1.0 Basic Catalog surface and its trusted server-side input contract.</summary>
public sealed class A2UiSurface
{
    public const string CatalogId = "https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json";
    private readonly string surfaceId;
    private readonly List<object> components = [];
    private readonly List<string> children = [];
    private readonly Dictionary<string, string> dataModel = [];
    private readonly Dictionary<string, Button> buttons = [];

    private sealed record Field(string Key, string Name, string Label, bool Required, int MaxLength, bool Multiline = false);
    private sealed record Button(string Action, string Kind, IReadOnlyList<Field> Fields);
    private sealed record Binding([property: JsonPropertyName("@path")] string Path);

    private A2UiSurface(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        surfaceId = id;
        components.Add(new { id = "root", component = "Column", children });
    }

    public JsonElement Message => JsonSerializer.SerializeToElement(new
    {
        version = "1.0",
        createSurface = new { surfaceId, catalogId = CatalogId, components, dataModel }
    });

    public static A2UiSurface FromInteraction(InteractionSnapshot snapshot)
    {
        var surface = new A2UiSurface($"{snapshot.Id}:{snapshot.Revision}");
        var step = snapshot.Step;
        surface.Text(step.Title);
        surface.Text(step.Content);
        if (step.Hint is not null) surface.Text(step.Hint);
        if (step.Error is not null) surface.Text(step.Error);
        if (snapshot.Receipt is not null) surface.Text($"Decision receipt {snapshot.Receipt}");
        for (var i = 0; i < step.Choices.Count; i++)
        {
            var choice = step.Choices[i];
            if (choice.RequiresApproval)
            {
                surface.Text($"{choice.Label} requires the authenticated human review screen.");
                continue;
            }
            Field[] fields = choice.InputLabel is null ? []
                : [new($"answer{i}", "answer", choice.InputLabel, true, 240)];
            foreach (var field in fields) surface.Input(field);
            surface.AddButton($"choice{i}", choice.Label, choice.Action, "choose", fields);
        }
        return surface;
    }

    /// <summary>Build a fresh surface for a trusted widget. Unsupported widgets are display-only.</summary>
    public static A2UiSurface FromWidget(string id, ChatWidget widget)
    {
        var surface = new A2UiSurface(id);
        switch (widget)
        {
            case ButtonWidget button:
                surface.AddButton("submit", button.Label, button.Action, "submit", []);
                break;
            case CardWidget card:
                surface.Text(card.Title);
                if (card.Description is not null) surface.Text(card.Description);
                surface.AddButton("submit", card.Label, card.Action, "submit", []);
                break;
            case InputWidget input:
                Field field = new("input", "value", input.Label, true, input.MaxLength ?? 4096);
                surface.Input(field);
                surface.AddButton("submit", "Submit", input.Action, "submit", [field]);
                break;
            case TextAreaWidget area:
                Field notes = new("input", "value", area.Label, true, area.MaxLength ?? 4096, true);
                surface.Input(notes);
                surface.AddButton("submit", "Submit", area.Action, "submit", [notes]);
                break;
            case FormWidget form when Fields(form) is { } fields:
                surface.Text(form.Title);
                foreach (var item in fields) surface.Input(item);
                foreach (var action in form.Actions)
                    surface.AddButton(action.Type, action.Label, form.Action, action.Type,
                        action.Type == "submit" ? fields : []);
                break;
            default:
                surface.Text($"{widget.Label} requires the full application.");
                break;
        }
        return surface;
    }

    private static Field[]? Fields(FormWidget form)
    {
        if (form.Layout is { Count: > 0 } || form.Fields.Count == 0 ||
            !form.Actions.Select(a => a.Type).Order().SequenceEqual(["cancel", "submit"])) return null;

        var fields = new List<Field>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var f in form.Fields)
        {
            if (string.IsNullOrWhiteSpace(f.Name) || f.Name is "__proto__" or "prototype" or "constructor"
                || !names.Add(f.Name) || f.Type is not ("input" or "textarea")
                || f.ExtensionData?.Keys.Any(k => k != "maxLength") == true)
                return null;

            // Reuse ChatWidgets limits, including limits derived from validation hints.
            int? limit = f.ToWidget() switch
            {
                InputWidget input => input.MaxLength,
                TextAreaWidget area => area.MaxLength,
                _ => null
            };
            if (limit is not > 0) return null;
            fields.Add(new($"input{fields.Count}", f.Name, f.Label, f.Required, limit.Value, f.Type == "textarea"));
        }
        return fields.ToArray();
    }

    private void Text(string value)
    {
        var id = $"text{components.Count}";
        components.Add(new { id, component = "Text", text = EscapeMarkdown(value) });
        children.Add(id);
    }

    // Basic Catalog Text supports Markdown. Treat all domain content as literal text.
    private static string EscapeMarkdown(string value)
    {
        var output = new System.Text.StringBuilder();
        foreach (var c in value)
        {
            if ("\\`*_{}[]<>()#+!|~".Contains(c)) output.Append('\\');
            output.Append(c);
        }
        return output.ToString();
    }

    private void Input(Field field)
    {
        dataModel.Add(field.Key, "");
        components.Add(new { id = field.Key, component = "TextField", label = field.Label,
            value = new Binding("/" + field.Key), variant = field.Multiline ? "longText" : "shortText" });
        children.Add(field.Key);
    }

    private void AddButton(string id, string label, string action, string kind, Field[] fields)
    {
        buttons.Add(id, new(action, kind, fields));
        var child = id + "Label";
        var context = fields.ToDictionary(f => f.Name, f => new Binding("/" + f.Key));
        components.Add(new { id = child, component = "Text", text = EscapeMarkdown(label) });
        components.Add(new { id, component = "Button", child, action = new { @event = new { name = kind, context } } });
        children.Add(id);
    }

    /// <summary>Resolve the action against the trusted surface, never a client-supplied action ID.</summary>
    public A2UiSubmission ReadAction(JsonElement message) => ReadAction(ReadEnvelope(message));

    internal A2UiSubmission ReadAction(RendererAction action)
    {
        if (action.SurfaceId != surfaceId || !buttons.TryGetValue(action.SourceComponentId, out var button)
            || button.Kind != action.Name)
            throw Invalid();

        var values = new Dictionary<string, string>();
        foreach (var entry in action.Context.EnumerateObject())
        {
            var field = button.Fields.FirstOrDefault(f => f.Name == entry.Name);
            if (field is null || entry.Value.ValueKind != JsonValueKind.String ||
                entry.Value.GetString() is not { } text || text.Length > field.MaxLength ||
                !values.TryAdd(field.Name, text))
                throw Invalid();
        }
        foreach (var field in button.Fields)
            if (field.Required && string.IsNullOrWhiteSpace(values.GetValueOrDefault(field.Name)))
                throw Invalid();
        return new(button.Action, button.Kind, values);
    }

    internal sealed record RendererAction(string Name, string SurfaceId, string SourceComponentId,
        DateTimeOffset Timestamp, JsonElement Context);

    internal static RendererAction ReadEnvelope(JsonElement message)
    {
        if (message.ValueKind != JsonValueKind.Object || message.EnumerateObject().Count() != 2 ||
            !message.TryGetProperty("version", out var version) || version.ValueKind != JsonValueKind.String ||
            !version.ValueEquals("1.0") || !message.TryGetProperty("action", out var action) ||
            action.ValueKind != JsonValueKind.Object)
            throw Invalid();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        if (action.EnumerateObject().Any(p => !keys.Add(p.Name)))
            throw Invalid();
        try
        {
            if (action.Deserialize<RendererAction>(Wire) is { Name.Length: > 0, SurfaceId.Length: > 0,
                SourceComponentId.Length: > 0, Context.ValueKind: JsonValueKind.Object } parsed &&
                parsed.Timestamp != default)
                return parsed;
        }
        catch (JsonException) { throw Invalid(); }
        throw Invalid();
    }

    private static readonly JsonSerializerOptions Wire = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    internal static InteractionException Invalid() => new("invalid_request", "Invalid A2UI action or field values.");
}
