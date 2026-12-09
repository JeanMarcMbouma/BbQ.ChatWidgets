using System.Diagnostics;
using BbQ.ChatWidgets.Abstractions;
using BbQ.ChatWidgets.Agents.Abstractions;
using BbQ.ChatWidgets.Models;
using BbQ.Outcome;

namespace BbQ.ChatWidgets.Agents;

/// <summary>
/// Triage agent that classifies requests and routes to appropriate handlers.
/// </summary>
/// <remarks>
/// The triage agent acts as a router in the agent pipeline. It:
/// 1. Classifies incoming requests using an IClassifier
/// 2. Routes to specialized agents based on classification
/// 3. Ensures agent-to-agent communication through shared context
/// 4. Provides fallback handling for unclassified requests
/// 
/// The triage agent maintains the request in metadata for agent-to-agent interaction,
/// allowing subsequent agents to access classification results and routing context.
/// </remarks>
/// <typeparam name="TCategory">The enum type for request categories.</typeparam>
public sealed class TriageAgent<TCategory> : IAgent
    where TCategory : Enum
{
    private readonly IClassifier<TCategory>? _classifier;
    private readonly Func<RoutingInput, CancellationToken, Task<RouteDecision<TCategory>>>? _decide;
    private readonly Func<string?, CancellationToken, Task<string?>>? _readContext;
    private readonly string? _question;
    private readonly IAgentRegistry _agentRegistry;
    private readonly Func<TCategory, string?> _routingMapping;
    private readonly string? _fallbackAgentName;
    private readonly IAgent? _fallbackAgent;
    private readonly IThreadService? _threadService;
    private readonly IAgentEventDispatcher? _eventDispatcher;

    /// <summary>
    /// Initializes a new instance of the TriageAgent.
    /// </summary>
    /// <param name="classifier">The classifier for categorizing requests.</param>
    /// <param name="agentRegistry">Registry containing specialized agents.</param>
    /// <param name="routingMapping">Function to map category to agent name.</param>
    /// <param name="fallbackAgentName">Optional name of the fallback agent if routing fails.</param>
    /// <param name="fallbackAgent">Optional fallback agent if routing fails.</param>
    /// <param name="threadService">Optional thread service for managing conversation threads.</param>
    /// <param name="eventDispatcher">Optional dispatcher for agent lifecycle events.</param>
    public TriageAgent(
        IClassifier<TCategory> classifier,
        IAgentRegistry agentRegistry,
        Func<TCategory, string?> routingMapping,
        string? fallbackAgentName = null,
        IAgent? fallbackAgent = null,
        IThreadService? threadService = null,
        IAgentEventDispatcher? eventDispatcher = null)
    {
        _classifier = classifier ?? throw new ArgumentNullException(nameof(classifier));
        _agentRegistry = agentRegistry ?? throw new ArgumentNullException(nameof(agentRegistry));
        _routingMapping = routingMapping ?? throw new ArgumentNullException(nameof(routingMapping));
        _fallbackAgentName = fallbackAgentName;
        _fallbackAgent = fallbackAgent;
        _threadService = threadService;
        _eventDispatcher = eventDispatcher;
    }

    /// <summary>
    /// Creates a router that can clarify or select a host-allowed category. The supplied map is the
    /// allowlist and is copied at construction. Read context from authorized host
    /// state using the thread identifier. Adapters may report malformed output via JsonException.
    /// </summary>
    public static TriageAgent<TCategory> CreateStructured(
        Func<RoutingInput, CancellationToken, Task<RouteDecision<TCategory>>> decide,
        IAgentRegistry registry, IReadOnlyDictionary<TCategory, string> allowedRoutes, string clarificationQuestion,
        Func<string?, CancellationToken, Task<string?>>? readContext = null,
        IThreadService? threadService = null, IAgentEventDispatcher? eventDispatcher = null)
    {
        ArgumentNullException.ThrowIfNull(allowedRoutes);
        var routes = new Dictionary<TCategory, string>(allowedRoutes);
        if (routes.Count == 0 || routes.Values.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("Provide at least one route and a nonempty key for each category.", nameof(allowedRoutes));
        return new(decide, registry, category => routes.GetValueOrDefault(category), clarificationQuestion,
            readContext, threadService, eventDispatcher);
    }

    private TriageAgent(Func<RoutingInput, CancellationToken, Task<RouteDecision<TCategory>>> decide,
        IAgentRegistry registry, Func<TCategory, string?> routingMapping, string clarificationQuestion,
        Func<string?, CancellationToken, Task<string?>>? readContext,
        IThreadService? threadService, IAgentEventDispatcher? eventDispatcher)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clarificationQuestion);
        _question = clarificationQuestion;
        _decide = decide ?? throw new ArgumentNullException(nameof(decide));
        _agentRegistry = registry ?? throw new ArgumentNullException(nameof(registry));
        _routingMapping = routingMapping ?? throw new ArgumentNullException(nameof(routingMapping));
        _readContext = readContext;
        _threadService = threadService;
        _eventDispatcher = eventDispatcher;
    }

    /// <summary>
    /// <inheritdoc />
    /// </summary>
    public async Task<Outcome<ChatTurn>> InvokeAsync(ChatRequest request, CancellationToken cancellationToken)
    {
        using var activity = TriageDiagnostics.Source.StartActivity("triage");
        var stage = "input";
        activity?.SetTag("triage.execution", "not_started");
        try
        {
            // Extract user message from metadata or request context
            var userMessage = InterAgentCommunicationContext.GetUserMessage(request);
            if (string.IsNullOrWhiteSpace(userMessage))
            {
                activity?.SetTag("triage.outcome", "no_message");
                return Outcome<ChatTurn>.FromError("NoMessage", "No user message found in request context");
            }

            stage = "triaging_event";
            if (_eventDispatcher is not null)
                await _eventDispatcher.DispatchAsync(new AgentEvent(AgentEventType.Triaging, request.ThreadId), cancellationToken);

            // Classify the request
            stage = "classification";
            TCategory category;
            if (_decide is null)
            {
                category = await _classifier!.ClassifyAsync(userMessage, cancellationToken);
            }
            else
            {
                cancellationToken.ThrowIfCancellationRequested();
                stage = "context";
                var context = _readContext is null ? null : await _readContext(request.ThreadId, cancellationToken);
                if (context is { Length: > 512 })
                    context = context[..512];
                stage = "classification";
                var decision = await _decide(new RoutingInput(userMessage, context), cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                if (decision is RouteDecision<TCategory>.Clarify)
                {
                    stage = "pre_dispatch";
                    request = EnsureThread(request);
                    activity?.SetTag("triage.outcome", "clarified");
                    return Outcome<ChatTurn>.From(new ChatTurn(Microsoft.Extensions.AI.ChatRole.Assistant, _question!, ThreadId: request.ThreadId ?? ""));
                }
                if (decision is not RouteDecision<TCategory>.Route route ||
                    route.Category is null)
                    return Failure(activity, "invalid_decision", "InvalidDecision", "The classifier returned an invalid category.");
                category = route.Category;
            }

            // Store classification result in metadata for agent-to-agent communication
            InterAgentCommunicationContext.SetClassification(request, category);
            InterAgentCommunicationContext.SetUserMessage(request, userMessage);

            // Route to appropriate agent
            stage = "resolution";
            var agentName = _routingMapping(category);
            if (_decide is not null && string.IsNullOrWhiteSpace(agentName))
                return Failure(activity, "invalid_decision", "InvalidDecision", "The category is not allowed by the host.");
            var targetAgent = GetTargetAgent(agentName, activity);

            if (targetAgent == null)
            {
                if (_decide is not null)
                    return Failure(activity, "configuration_error", "RouteConfiguration", "The mapped agent is not registered.");
                activity?.SetTag("triage.outcome", "no_agent");
                return Outcome<ChatTurn>.FromError("NoAgent", $"No agent found for routing key: {agentName}");
            }

            // Store routing information for diagnostics
            stage = "pre_dispatch";
            InterAgentCommunicationContext.SetRoutedAgent(request, agentName ?? "unknown");
            request = EnsureThread(request);

            if (_eventDispatcher is not null)
                await _eventDispatcher.DispatchAsync(new AgentEvent(AgentEventType.TriageCompleted, request.ThreadId, agentName), cancellationToken);

            // Invoke the routed agent
            stage = "execution";
            var outcome = await targetAgent.InvokeAsync(request, cancellationToken);
            activity?.SetTag("triage.execution", outcome.IsSuccess ? "success" : "returned_error");
            activity?.SetTag("triage.outcome", outcome.IsSuccess ? "success" : "agent_error");
            return outcome;
        }
        catch (OperationCanceledException)
        {
            activity?.SetTag("triage.stage", stage);
            activity?.SetTag("triage.outcome", "cancelled");
            if (stage == "execution")
                activity?.SetTag("triage.execution", "cancelled");
            throw;
        }
        catch (System.Text.Json.JsonException) when (_decide is not null && stage == "classification")
        {
            return Failure(activity, "invalid_decision", "InvalidDecision", "Malformed classifier output.");
        }
        catch (Exception) when (_decide is not null && stage == "classification")
        {
            return Failure(activity, "provider_error", "ClassifierFailed", "The classifier failed.");
        }
        catch (Exception) when (_decide is not null && stage is "context" or "resolution")
        {
            return Failure(activity, "configuration_error", "RouteConfiguration", "The host could not resolve routing state.");
        }
        catch (Exception ex)
        {
            activity?.SetTag("triage.stage", stage);
            activity?.SetTag("triage.outcome", "exception");
            if (stage == "execution")
                activity?.SetTag("triage.execution", "exception");
            return Outcome<ChatTurn>.FromError("TriageFailed", $"Triage routing failed: {ex.Message}");
        }
    }

    private ChatRequest EnsureThread(ChatRequest request) =>
        _threadService is not null && (request.ThreadId is null || !_threadService.ThreadExists(request.ThreadId))
            ? request with { ThreadId = _threadService.CreateThread() } : request;

    private static Outcome<ChatTurn> Failure(Activity? activity, string outcome, string code, string message)
    {
        activity?.SetTag("triage.outcome", outcome);
        return Outcome<ChatTurn>.FromError(code, message);
    }

    private IAgent? GetTargetAgent(string? agentName, Activity? activity)
    {
        activity?.SetTag("triage.requested_key", agentName);
        if (!string.IsNullOrEmpty(agentName))
        {
            var agent = _agentRegistry.GetAgent(agentName);
            if (agent != null)
            {
                activity?.SetTag("triage.reason", "matched");
                activity?.SetTag("triage.effective_key", agentName);
                return agent;
            }
        }

        activity?.SetTag("triage.reason", string.IsNullOrEmpty(agentName) ? "no_mapping" : "unregistered_key");
        // A configured fallback name takes precedence even when it cannot be resolved.
        if (!string.IsNullOrEmpty(_fallbackAgentName))
        {
            var fallback = _agentRegistry.GetAgent(_fallbackAgentName);
            activity?.SetTag("triage.fallback", fallback is null ? "missing_named" : "named");
            if (fallback is not null)
                activity?.SetTag("triage.effective_key", _fallbackAgentName);
            return fallback;
        }

        activity?.SetTag("triage.fallback", _fallbackAgent is null ? "none" : "concrete");
        return _fallbackAgent;
    }
}

internal static class TriageDiagnostics
{
    internal static readonly ActivitySource Source = new("BbQ.ChatWidgets.Triage");
}
