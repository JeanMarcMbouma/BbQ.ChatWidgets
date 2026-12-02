using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using BbQ.ChatWidgets.Abstractions;

namespace BbQ.ChatWidgets.Models;

/// <summary>
/// Custom JSON converter for built-in and registered custom widgets.
/// </summary>
public sealed class ChatWidgetConverter(IWidgetRegistry widgetRegistry) : JsonConverter<ChatWidget>
{
    private static readonly ConditionalWeakTable<JsonSerializerOptions, ConcreteContracts> Contracts = new();
    private static readonly Func<object, object?> GetDiscriminator = static value => ((ChatWidget)value).Type;

    /// <inheritdoc/>
    public override bool CanConvert(Type typeToConvert) => typeof(ChatWidget).IsAssignableFrom(typeToConvert);

    /// <inheritdoc/>
    public override ChatWidget? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
            throw new JsonException("Expected JSON object.");

        // Scan a copy so deserialization can consume the original reader directly.
        // Remember the last top-level discriminator, matching JsonElement.TryGetProperty.
        var scan = reader;
        Utf8JsonReader discriminatorReader = default;
        while (scan.Read() && scan.TokenType != JsonTokenType.EndObject)
        {
            var isDiscriminator = scan.ValueTextEquals("type"u8);
            if (!scan.Read())
                throw new JsonException("Incomplete widget JSON.");
            if (isDiscriminator)
                discriminatorReader = scan;
            if (!scan.TrySkip())
                throw new JsonException("Incomplete widget JSON.");
        }

        if (discriminatorReader.TokenType == JsonTokenType.None)
            throw new JsonException("Widget JSON must contain 'type' field.");

        var discriminator = discriminatorReader.GetString();
        if (string.IsNullOrWhiteSpace(discriminator))
            throw new JsonException("Widget 'type' cannot be empty.");

        Type? targetType = widgetRegistry.GetInstance(discriminator)?.GetType();
        // Reporting definitions can be used without registering an AI tool template.
        if (targetType is null && discriminator == "reporting")
            targetType = typeof(ReportingWidget);
        if (targetType is null)
            throw new JsonException($"Unknown widget type: '{discriminator}'.");

        var contract = Contracts.GetValue(options, static source => new ConcreteContracts(source)).Read.GetTypeInfo(targetType);
        return (ChatWidget?)JsonSerializer.Deserialize(ref reader, contract);
    }

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, ChatWidget value, JsonSerializerOptions options)
    {
        var contracts = Contracts.GetValue(options, static source => new ConcreteContracts(source));
        var runtimeType = value.GetType();

        if (runtimeType.Assembly == typeof(ChatWidget).Assembly &&
            options.ReferenceHandler is null && !options.IgnoreReadOnlyProperties)
        {
            var contract = contracts.Write.GetTypeInfo(runtimeType);
            if (contract.Kind == JsonTypeInfoKind.Object &&
                contract.Properties.Count > 0 &&
                contract.Properties[0].Get == GetDiscriminator)
            {
                JsonSerializer.Serialize(writer, value, contract);
                return;
            }
        }

        // Custom contracts can own the entire JSON object. Preserve their output and
        // prepend the registry discriminator as in the original converter.
        var element = JsonSerializer.SerializeToElement(value, contracts.Read.GetTypeInfo(runtimeType));
        writer.WriteStartObject();
        writer.WriteString("type", value.Type);
        foreach (var property in element.EnumerateObject())
            property.WriteTo(writer);
        writer.WriteEndObject();
    }

    private sealed class ConcreteContracts
    {
        private readonly Lazy<JsonSerializerOptions> write;

        public ConcreteContracts(JsonSerializerOptions source)
        {
            Read = new JsonSerializerOptions(source);
            for (var index = Read.Converters.Count - 1; index >= 0; index--)
            {
                if (Read.Converters[index] is ChatWidgetConverter)
                    Read.Converters.RemoveAt(index);
            }
            Read.MakeReadOnly();

            write = new Lazy<JsonSerializerOptions>(() =>
            {
                var options = new JsonSerializerOptions(Read)
                {
                    TypeInfoResolver = Read.TypeInfoResolver!.WithAddedModifier(AddDiscriminator)
                };
                options.MakeReadOnly();
                return options;
            });
        }

        public JsonSerializerOptions Read { get; }

        public JsonSerializerOptions Write => write.Value;
    }

    private static void AddDiscriminator(JsonTypeInfo contract)
    {
        if (contract.Kind != JsonTypeInfoKind.Object ||
            contract.Type.Assembly != typeof(ChatWidget).Assembly ||
            !typeof(ChatWidget).IsAssignableFrom(contract.Type) ||
            contract.Properties.Any(static property => property.Name == "type" || property.IsExtensionData))
        {
            return;
        }

        var discriminator = JsonMetadataServices.CreatePropertyInfo(contract.Options, new JsonPropertyInfoValues<string?>
        {
            DeclaringType = contract.Type,
            Converter = JsonMetadataServices.StringConverter,
            IsProperty = true,
            IsPublic = true,
            PropertyName = "type",
            JsonPropertyName = "type"
        });
        discriminator.Get = GetDiscriminator;
        discriminator.Order = int.MinValue;
        contract.Properties.Insert(0, discriminator);
    }
}
