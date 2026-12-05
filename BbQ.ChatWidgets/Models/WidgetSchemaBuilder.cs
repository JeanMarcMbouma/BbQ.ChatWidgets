using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using BbQ.ChatWidgets.Workflows;

namespace BbQ.ChatWidgets.Models;

/// <summary>
/// Produces canonical schemas for registered widget runtime types.
/// </summary>
internal static class WidgetSchemaBuilder
{
    private const string JsonSchemaDialect = "https://json-schema.org/draft/2020-12/schema";
    private const string SchemaBaseUri = "https://schemas.bbq.chat/widgets";

    public static JsonElement Build(string typeId, Type runtimeType, string schemaVersion)
    {
        if (string.IsNullOrWhiteSpace(typeId))
            throw new ArgumentException("Widget type cannot be empty.", nameof(typeId));
        ArgumentNullException.ThrowIfNull(runtimeType);
        if (string.IsNullOrWhiteSpace(schemaVersion))
            throw new ArgumentException("Widget schema version cannot be empty.", nameof(schemaVersion));

        // Export the concrete runtime contract without the polymorphic ChatWidget
        // converter. That converter is correct for wire serialization, but schema
        // exporters must inspect the derived widget properties directly.
        var exporterOptions = new JsonSerializerOptions(Serialization.Current);
        var widgetConverter = exporterOptions.Converters
            .FirstOrDefault(converter => converter is ChatWidgetConverter);
        if (widgetConverter is not null)
            exporterOptions.Converters.Remove(widgetConverter);

        var generated = exporterOptions.GetJsonSchemaAsNode(runtimeType, new JsonSchemaExporterOptions
        {
            TransformSchemaNode = (_, node) =>
            {
                // AllowReadingFromString exports numeric string patterns using \d.
                // Grammar-based providers (including llama.cpp) do not support that
                // shorthand and silently fall back to accepting any string. Spell
                // out the equivalent JSON-number digits without loosening validation.
                if (node is JsonObject numericSchema &&
                    numericSchema["type"] is JsonArray types &&
                    types.Any(type => type?.GetValue<string>() is "integer" or "number") &&
                    numericSchema["pattern"] is JsonValue pattern &&
                    pattern.TryGetValue<string>(out var expression))
                {
                    numericSchema["pattern"] = expression.Replace(@"\d", "[0-9]", StringComparison.Ordinal);
                }

                return node;
            }
        });
        if (generated is not JsonObject schema)
            throw new InvalidOperationException($"Schema generation for '{runtimeType}' did not produce an object schema.");

        schema["$schema"] = JsonSchemaDialect;
        schema["$id"] = $"{SchemaBaseUri}/{Uri.EscapeDataString(typeId)}/{Uri.EscapeDataString(schemaVersion)}";
        schema["title"] = typeId;
        schema["type"] = "object";
        schema["additionalProperties"] = false;

        var properties = schema["properties"] as JsonObject;
        if (properties is null)
        {
            properties = new JsonObject();
            schema["properties"] = properties;
        }

        properties["type"] = new JsonObject
        {
            ["type"] = "string",
            ["const"] = typeId,
            ["description"] = "Registered widget type discriminator."
        };

        var required = schema["required"] as JsonArray;
        if (required is null)
        {
            required = [];
            schema["required"] = required;
        }

        if (!required.Any(node => string.Equals(node?.GetValue<string>(), "type", StringComparison.Ordinal)))
            required.Insert(0, "type");

        if (runtimeType == typeof(FormWidget) && typeId == "form" &&
            properties["layout"] is JsonObject layout &&
            layout["items"] is JsonObject block &&
            block["properties"] is JsonObject blockProperties)
        {
            layout["maxItems"] = 32;
            blockProperties["kind"]!["enum"] = new JsonArray("inline", "stack", "keyValue");
            blockProperties["priority"]!["enum"] = new JsonArray(
                JsonValue.Create("primary"), JsonValue.Create("supporting"), JsonValue.Create("detail"), null);
            blockProperties["rows"]!["minItems"] = 1;
            blockProperties["rows"]!["maxItems"] = 16;
        }

        if (runtimeType == typeof(WorkflowWidget) && typeId == "workflow")
        {
            properties["action"]!["const"] = WorkflowWidget.StartAction;
            var steps = properties["steps"]!.AsObject();
            steps["minItems"] = WorkflowWidget.MinSteps;
            steps["maxItems"] = WorkflowWidget.MaxSteps;
            var step = steps["items"]!.AsObject();
            step["type"] = "object";
            var choices = step["properties"]!["choices"]!.AsObject();
            choices["maxItems"] = WorkflowWidget.MaxChoices;
            choices["items"]!["type"] = "object";
        }

        return JsonSerializer.SerializeToElement(schema, WidgetJsonContext.Default.JsonObject);
    }
}
