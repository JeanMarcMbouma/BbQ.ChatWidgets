using System.Text.Json;
using System.Text.Json.Serialization;

namespace BbQ.ChatWidgets.Models;

/// <summary>Places one existing field and optional action, or a group of label/value rows.</summary>
/// <param name="Kind">One of <c>inline</c>, <c>stack</c>, or <c>keyValue</c>.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FormLayoutBlock(string Kind)
{
    /// <summary>Name of the existing field for an inline or stacked block.</summary>
    public string? Field { get; init; }

    /// <summary>Optional field-scoped action, distinct from the form's footer actions.</summary>
    public FormFieldAction? Action { get; init; }

    /// <summary>Ordered display-only rows for a key/value block.</summary>
    public IReadOnlyList<FormKeyValueRow>? Rows { get; init; }

    /// <summary>Visual emphasis only: primary, supporting, or detail.</summary>
    public string? Priority { get; init; }
}

/// <summary>A button whose payload is limited to the current value of its block's field.</summary>
/// <param name="Name">Registered application action, distinct from the form's submit action.</param>
/// <param name="Label">Visible button label.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FormFieldAction(string Name, string Label);

/// <summary>An ordered, display-only key/value pair.</summary>
/// <param name="Label">Visible key.</param>
/// <param name="Value">Text to display exactly, including any leading zeroes.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FormKeyValueRow(string Label, string Value);

internal static class FormLayoutValidation
{
    public static (string Path, string Message)? Validate(FormWidget form)
    {
        if (form.Layout is null or { Count: 0 })
            return null;
        if (form.Layout.Count > 32)
            return ("/layout", "Use at most 32 form layout blocks.");

        var fields = new Dictionary<string, FormField>(StringComparer.Ordinal);
        foreach (var field in form.Fields ?? [])
        {
            if (field is null || string.IsNullOrWhiteSpace(field.Name) || !fields.TryAdd(field.Name, field))
                return ("/fields", "Form layout requires unique, nonempty field names.");
        }
        var used = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < form.Layout.Count; i++)
        {
            var block = form.Layout[i];
            var path = $"/layout/{i}";
            if (block is null)
                return (path, "A layout block is required.");
            if (block.Priority is not (null or "primary" or "supporting" or "detail"))
                return (path + "/priority", "Use primary, supporting, or detail for visual emphasis.");

            if (block.Kind == "keyValue")
            {
                if (block.Field is not null || block.Action is not null ||
                    block.Rows is not { Count: >= 1 and <= 16 } ||
                    block.Rows.Any(row => row is null || string.IsNullOrWhiteSpace(row.Label) || row.Value is null))
                    return (path, "A keyValue block needs 1 to 16 label/value rows and cannot reference a field or action.");
                continue;
            }

            if (block.Kind is not ("inline" or "stack"))
                return (path + "/kind", "Use inline, stack, or keyValue.");
            if (block.Field is null || !fields.TryGetValue(block.Field, out var field) || !used.Add(block.Field))
                return (path + "/field", "Reference each existing form field exactly once.");
            if (block.Rows is not null)
                return (path + "/rows", "Only a keyValue block can contain rows.");

            if (block.Action is { } action)
            {
                if (string.IsNullOrWhiteSpace(action.Name) || string.IsNullOrWhiteSpace(action.Label) ||
                    string.Equals(action.Name, form.Action, StringComparison.Ordinal))
                    return (path + "/action", "A field action needs a name and label and cannot be the form submit action.");
                if (field.Type != "input" ||
                    (field.ExtensionData?.TryGetValue("inputType", out var inputType) == true &&
                     inputType.ValueKind == JsonValueKind.String &&
                     string.Equals(inputType.GetString(), "password", StringComparison.OrdinalIgnoreCase)))
                    return (path + "/field", "Only non-password input fields can use a field action.");
            }
        }

        return used.Count != fields.Count
            ? ("/layout", "Every existing form field must be placed; do not hide any fields.")
            : null;
    }
}
