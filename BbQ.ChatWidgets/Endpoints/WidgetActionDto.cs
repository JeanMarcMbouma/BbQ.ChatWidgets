using System.Text.Json;

namespace BbQ.ChatWidgets.Endpoints;

/// <summary>
/// Data transfer object for user message requests.
/// </summary>
/// <param name="Message">The user's message text.</param>
/// <param name="ThreadId">Optional conversation thread ID.</param>
/// <param name="Persona">Optional persona override. Empty string clears any thread persona.</param>
/// <remarks>
/// This DTO is used for the POST /api/chat/message endpoint.
/// It contains the user's message and optional conversation thread ID.
/// </remarks>
public sealed record UserMessageDto(
    string Message,
    string? ThreadId,
    string? Persona = null)
{
    /// <summary>Require at least one widget in schema-constrained chat responses.</summary>
    public bool RequireWidgets { get; init; }
}

/// <summary>
/// Data transfer object for widget action requests.
/// </summary>
/// <param name="ThreadId">The conversation thread ID.</param>
/// <param name="Action">The action identifier from the widget.</param>
/// <param name="Payload">Optional payload data associated with the action.</param>
/// <remarks>
/// This DTO is used for the POST /api/chat/action endpoint.
/// It contains the action identifier, optional payload data, and conversation thread ID.
/// </remarks>
public sealed record WidgetActionDto(
    string Action,
    Dictionary<string, object?>? Payload,
    string ThreadId);

internal sealed record WidgetActionRequest(string Action, JsonElement Payload, string? ThreadId);

internal sealed record ChatEndpointError(string Error);

internal sealed record ChatVoiceTranscript(string? Transcript);
