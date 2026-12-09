namespace BbQ.ChatWidgets.Agents;

/// <summary>A provider-independent decision for free-text routing.</summary>
public abstract record RouteDecision<TCategory> where TCategory : Enum
{
    private RouteDecision() { }

    /// <summary>Select a category allowed by the host's routing map.</summary>
    public sealed record Route(TCategory Category) : RouteDecision<TCategory>;

    /// <summary>Return one ordinary clarification turn without invoking an agent.</summary>
    public sealed record Clarify : RouteDecision<TCategory>;
}

/// <summary>The current message and up to 512 UTF-16 code units of host-supplied conversation context.</summary>
public sealed record RoutingInput(string Message, string? Context);
