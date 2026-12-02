using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using BbQ.ChatWidgets.Endpoints;
using BbQ.ChatWidgets.Workflows;

namespace BbQ.ChatWidgets.Models;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    NumberHandling = JsonNumberHandling.AllowReadingFromString,
    GenerationMode = JsonSourceGenerationMode.Metadata)]
[JsonSerializable(typeof(ButtonWidget))]
[JsonSerializable(typeof(CardWidget))]
[JsonSerializable(typeof(InputWidget))]
[JsonSerializable(typeof(TextAreaWidget))]
[JsonSerializable(typeof(DropdownWidget))]
[JsonSerializable(typeof(SliderWidget))]
[JsonSerializable(typeof(ToggleWidget))]
[JsonSerializable(typeof(FileUploadWidget))]
[JsonSerializable(typeof(ThemeSwitcherWidget))]
[JsonSerializable(typeof(DatePickerWidget))]
[JsonSerializable(typeof(MultiSelectWidget))]
[JsonSerializable(typeof(ProgressBarWidget))]
[JsonSerializable(typeof(ImageWidget))]
[JsonSerializable(typeof(ImageCollectionWidget))]
[JsonSerializable(typeof(FormWidget))]
[JsonSerializable(typeof(ReportingWidget))]
[JsonSerializable(typeof(WorkflowWidget))]
[JsonSerializable(typeof(ChatTurn))]
[JsonSerializable(typeof(StreamChatTurn))]
[JsonSerializable(typeof(WidgetStreamEvent))]
[JsonSerializable(typeof(IReadOnlyList<WidgetJsonPatchOperation>))]
[JsonSerializable(typeof(StreamHeartbeatPayload))]
[JsonSerializable(typeof(StreamResyncPayload))]
[JsonSerializable(typeof(WidgetRevisionMismatchPayload))]
[JsonSerializable(typeof(UserMessageDto))]
[JsonSerializable(typeof(WidgetActionDto))]
[JsonSerializable(typeof(WidgetActionRequest))]
[JsonSerializable(typeof(IReadOnlyDictionary<string, object?>))]
[JsonSerializable(typeof(object[]))]
[JsonSerializable(typeof(JsonElement))]
[JsonSerializable(typeof(JsonNode))]
[JsonSerializable(typeof(JsonObject))]
[JsonSerializable(typeof(JsonArray))]
[JsonSerializable(typeof(JsonValue))]
[JsonSerializable(typeof(bool))]
[JsonSerializable(typeof(int))]
[JsonSerializable(typeof(long))]
[JsonSerializable(typeof(double))]
[JsonSerializable(typeof(decimal))]
[JsonSerializable(typeof(ChatEndpointError))]
[JsonSerializable(typeof(ChatVoiceTranscript))]
internal partial class WidgetJsonContext : JsonSerializerContext
{
    internal static JsonElement EmptyObject { get; } = CreateEmptyObject();

    private static JsonElement CreateEmptyObject()
    {
        using var document = JsonDocument.Parse("{}");
        return document.RootElement.Clone();
    }
}

internal readonly record struct StreamHeartbeatPayload(string ProtocolVersion, string StreamId, DateTimeOffset OccurredAtUtc);
internal readonly record struct StreamResyncPayload(string ProtocolVersion, string StreamId, string Reason, long CurrentRevision);
internal readonly record struct WidgetRevisionMismatchPayload(string Reason, long ExpectedRevision, long ReceivedBaseRevision);
