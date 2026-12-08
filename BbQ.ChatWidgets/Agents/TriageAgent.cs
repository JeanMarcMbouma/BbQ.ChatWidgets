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
    private readonly IClassifier<TCategory> _classifier;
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
            var category = await _classifier.ClassifyAsync(userMessage, cancellationToken);

            // Store classification result in metadata for agent-to-agent communication
            InterAgentCommunicationContext.SetClassification(request, category);
            InterAgentCommunicationContext.SetUserMessage(request, userMessage);

            // Route to appropriate agent
            stage = "resolution";
            var agentName = _routingMapping(category);
            var targetAgent = GetTargetAgent(agentName, activity);

            if (targetAgent == null)
            {
                activity?.SetTag("triage.outcome", "no_agent");
                return Outcome<ChatTurn>.FromError("NoAgent", $"No agent found for routing key: {agentName}");
            }

            // Store routing information for diagnostics
            stage = "pre_dispatch";
            InterAgentCommunicationContext.SetRoutedAgent(request, agentName ?? "unknown");
            if (_threadService is not null)
                if (request.ThreadId is null || !_threadService.ThreadExists(request.ThreadId))
                    request = request with { ThreadId = _threadService.CreateThread() };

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
        catch (Exception ex)
        {
            activity?.SetTag("triage.stage", stage);
            activity?.SetTag("triage.outcome", "exception");
            if (stage == "execution")
                activity?.SetTag("triage.execution", "exception");
            return Outcome<ChatTurn>.FromError("TriageFailed", $"Triage routing failed: {ex.Message}");
        }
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
