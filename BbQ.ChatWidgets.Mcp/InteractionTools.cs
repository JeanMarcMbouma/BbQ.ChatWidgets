using System.Text.Json;
using BbQ.ChatWidgets.Interactions;
using BbQ.ChatWidgets.Workflows;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Extensions.Apps;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using static BbQ.ChatWidgets.Mcp.ToolResponses;

namespace BbQ.ChatWidgets.Mcp;

internal static class ToolResponses
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    public static CallToolResult Success(string text, object data) => new()
    {
        Content = [new TextContentBlock { Text = text }],
        StructuredContent = JsonSerializer.SerializeToElement(data, Web)
    };

    public static CallToolResult Error(string code, string message) => new()
    {
        IsError = true,
        Content = [new TextContentBlock { Text = $"{code}: {message}" }],
        StructuredContent = JsonSerializer.SerializeToElement(new { code, message })
    };
}

internal sealed class InteractionTools(
    Func<IServiceProvider, InteractionActor> resolveActor,
    Func<WorkflowStepChoice, bool>? allowFormElicitation,
    bool appResource)
{
    private sealed record FormAnswer(string Answer);

    // Both identity and runtime may be scoped. Never capture either in the shared tool registrations.
    private InteractionActor Actor(IServiceProvider services) =>
        resolveActor(services) with { CanApprove = false, CanSupervise = false };

    private bool SupportsForms(McpServer server) =>
        allowFormElicitation is not null && server.ClientCapabilities?.Elicitation?.Form is not null;

    public CallToolResult List(IServiceProvider services, McpServer server)
    {
        var workflows = services.GetRequiredService<IInteractionRuntime>().Workflows;
#pragma warning disable MCPEXP003 // Discovery is per connection, independent of server registration.
        var clientApps = server.ClientCapabilities is { } client &&
            McpApps.GetUiCapability(client)?.MimeTypes?.Contains(McpApps.HtmlMimeType) == true;
#pragma warning restore MCPEXP003
        var formElicitation = SupportsForms(server);
        var presentation = appResource && clientApps ? "app" : formElicitation ? "form" : "text";
        var capabilities = new { schemaVersion = "1.0", appResource, clientApps, formElicitation, presentation };
        var text = $"Workflows: {string.Join(", ", workflows)}\nPreferred presentation: {presentation}";
        if (presentation == "app")
            text += "\nThe host can display workflow results directly, even when you only see text. " +
                "Use inspect_workflow to show an existing workflow. No render_widget call is needed.";
        return Success(text, new { workflows, capabilities });
    }

    public CallToolResult Start(IServiceProvider services, string workflow) =>
        Run(() => services.GetRequiredService<IInteractionRuntime>().Start(Actor(services), workflow));

    public CallToolResult Inspect(IServiceProvider services, string id) =>
        Run(() => services.GetRequiredService<IInteractionRuntime>().Inspect(Actor(services), id));

    public CallToolResult Preview(IServiceProvider services, string id) =>
        Run(() => services.GetRequiredService<IInteractionRuntime>().Inspect(Actor(services), id), preview: true);

    public async Task<CallToolResult> Resume(IServiceProvider services, McpServer server,
        string id, long revision, string action, string requestId, CancellationToken cancellationToken, string? answer = null)
    {
        try
        {
            var runtime = services.GetRequiredService<IInteractionRuntime>();
            var actor = Actor(services);
            var snapshot = runtime.Inspect(actor, id);
            if (snapshot.Revision == revision)
            {
                var choice = snapshot.Step.Choices.FirstOrDefault(c => c.Action == action);
                if (choice?.RequiresApproval == true)
                    return Error("approval_required", "Open this interaction in the authorised review host to approve it.");

                if (answer is null && choice?.InputLabel is { } label &&
                    SupportsForms(server) && allowFormElicitation?.Invoke(choice) == true)
                {
                    var input = await server.ElicitAsync<FormAnswer>($"{choice.Label}: {label}", cancellationToken: cancellationToken);
                    if (!input.IsAccepted || input.Content is null)
                        return Error("input_declined", "No choice was submitted.");
                    answer = input.Content.Answer;
                }
            }
            // Let the runtime distinguish an exact retry from a stale or conflicting request.
            return Result(runtime.Advance(actor, id, revision, action, answer, requestId), false);
        }
        catch (InteractionException ex)
        {
            return Error(ex.Code, ex.Message);
        }
    }

    private static CallToolResult Run(Func<InteractionSnapshot> operation, bool preview = false)
    {
        try { return Result(operation(), preview); }
        catch (InteractionException ex) { return Error(ex.Code, ex.Message); }
    }

    private static CallToolResult Result(InteractionSnapshot snapshot, bool preview)
    {
        var step = snapshot.Step;
        var lines = new List<string>
        {
            $"{step.Title} ({snapshot.Status})",
            $"ID: {snapshot.Id} | revision: {snapshot.Revision}",
            step.Content
        };
        if (step.Hint is { Length: > 0 }) lines.Add(step.Hint);
        foreach (var choice in step.Choices)
        {
            var input = choice.InputLabel is null ? "" : $" — required input: {choice.InputLabel}";
            var action = choice.RequiresApproval ? "human review required in the authorised host" : choice.Action;
            lines.Add($"- {choice.Label} ({action}){input}");
        }
        if (preview)
        {
            if (step.Preview is { } graph)
                foreach (var outcome in graph.Outcomes)
                    lines.Add($"Possible outcome: {graph.Nodes[outcome.Destination].Content} ({outcome.PathCount} paths)");
            else
                lines.Add("No preview is available for this step.");
        }
        if (snapshot.Receipt is not null) lines.Add($"Receipt: {snapshot.Receipt}");
        return Success(string.Join("\n", lines), snapshot);
    }
}
