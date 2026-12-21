using BbQ.ChatWidgets.Workflows;

namespace BbQ.ChatWidgets.Interactions;

/// <summary>Host-authenticated identity for one operation. Never bind these flags from agent input.</summary>
public sealed record InteractionActor(string Scope, string UserId, bool CanApprove = false)
{
    /// <summary>May review another user's supervisor decision within this scope.</summary>
    public bool CanSupervise { get; init; }
}

public sealed record InteractionSnapshot(
    string Id, long Revision, string Status, WorkflowStepState Step, string? Receipt = null)
{
    /// <summary>Version of the portable interaction wire contract, independent of the current revision.</summary>
    public string SchemaVersion => "1.0";
}

public interface IInteractionRuntime
{
    IReadOnlyList<string> Workflows { get; }
    InteractionSnapshot Start(InteractionActor actor, string workflow);
    InteractionSnapshot Inspect(InteractionActor actor, string id);
    InteractionSnapshot Advance(InteractionActor actor, string id, long revision, string action, string? answer, string requestId);
}

public sealed class InteractionException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}
