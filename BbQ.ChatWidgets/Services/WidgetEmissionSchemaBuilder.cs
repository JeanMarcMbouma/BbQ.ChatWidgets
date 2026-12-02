using System.Text.Json;
using System.Text.Json.Nodes;
using BbQ.ChatWidgets.Models;

namespace BbQ.ChatWidgets.Services;

/// <summary>
/// Builds the strict input contract for the emit-widgets function.
/// </summary>
internal static class WidgetEmissionSchemaBuilder
{
    public static JsonElement BuildResponse(JsonElement emissionSchema)
    {
        var schema = JsonNode.Parse(emissionSchema.GetRawText())!.AsObject();
        schema["properties"]!.AsObject().Insert(0, "content", new JsonObject { ["type"] = "string" });
        schema["required"]!.AsArray().Add((JsonNode?)"content");
        return JsonSerializer.SerializeToElement(schema, WidgetJsonContext.Default.JsonObject);
    }

    public static JsonElement Build(WidgetValidationContext context, bool allowEmpty)
    {
        var registeredActions = context.RequireRegisteredActions
            ? (context.ActionRegistry?.GetActions() ?? []).Select(action => action.Name).ToHashSet(StringComparer.Ordinal)
            : null;

        var oneOf = new JsonArray();
        foreach (var definition in context.Catalogue.Definitions)
        {
            var branch = JsonNode.Parse(definition.Schema.GetRawText()) as JsonObject
                ?? throw new InvalidOperationException(
                    $"Widget schema '{definition.Type}' version '{definition.SchemaVersion}' is not an object.");

            // Keep the embedded schema self-contained and emit the discriminator first
            // so grammar providers choose a widget before its branch-specific fields.
            branch.Remove("$schema");
            branch.Remove("$id");
            if (branch["properties"] is JsonObject properties)
            {
                if (registeredActions is not null && definition.Type != "workflow" &&
                    properties["action"] is JsonObject action && !RestrictAction(action, registeredActions))
                    continue;

                if (properties.ContainsKey("type"))
                {
                    var discriminator = properties["type"];
                    properties.Remove("type");
                    properties.Insert(0, "type", discriminator);
                }
            }

            MakeStrict(branch);
            oneOf.Add((JsonNode)branch);
        }

        var widgets = new JsonObject
        {
            ["type"] = "array",
            ["description"] = "Complete desired widget states. Never include instance IDs, revisions, lifecycle state, permissions, or transport patches.",
            ["items"] = oneOf.Count == 0 ? JsonValue.Create(false) : new JsonObject { ["oneOf"] = oneOf },
            ["minItems"] = oneOf.Count == 0 || allowEmpty ? 0 : 1
        };
        if (oneOf.Count == 0)
            widgets["maxItems"] = 0;

        var schema = new JsonObject
        {
            ["$schema"] = "https://json-schema.org/draft/2020-12/schema",
            ["type"] = "object",
            ["additionalProperties"] = false,
            ["properties"] = new JsonObject { ["widgets"] = widgets },
            ["required"] = new JsonArray("widgets")
        };

        return JsonSerializer.SerializeToElement(schema, WidgetJsonContext.Default.JsonObject);
    }

    private static bool RestrictAction(JsonObject action, HashSet<string> registeredActions)
    {
        if (action.TryGetPropertyValue("const", out var constant))
            return constant is JsonValue value && value.TryGetValue<string>(out var name) && registeredActions.Contains(name);

        var allowed = action["enum"] is JsonArray declared
            ? declared.OfType<JsonValue>().Where(value => value.TryGetValue<string>(out var name) && registeredActions.Contains(name))
                .Select(value => value.GetValue<string>())
            : registeredActions;
        var choices = allowed.Order(StringComparer.Ordinal).Select(name => JsonValue.Create(name)).ToArray();
        if (choices.Length == 0)
            return false;

        action["enum"] = new JsonArray(choices);
        return true;
    }

    private static void MakeStrict(JsonNode? node)
    {
        if (node is JsonArray array)
        {
            foreach (var item in array)
                MakeStrict(item);
            return;
        }

        if (node is not JsonObject obj)
            return;

        // Recurse over a snapshot because the schema object may be updated below.
        foreach (var child in obj.Select(property => property.Value).ToArray())
            MakeStrict(child);

        if (obj["properties"] is not JsonObject properties)
            return;

        obj["additionalProperties"] = false;
        obj["required"] = new JsonArray(
            properties.Select(property => JsonValue.Create(property.Key)).ToArray());
    }
}
