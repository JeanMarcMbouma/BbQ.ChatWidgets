using BbQ.ChatWidgets.Abstractions;
using BbQ.ChatWidgets.Interactions;
using BbQ.ChatWidgets.Services;
using BbQ.ChatWidgets.Workflows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ModelContextProtocol.Extensions.Apps;
using ModelContextProtocol.Server;

namespace BbQ.ChatWidgets.Mcp;

/// <summary>Register ChatWidgets tools on an existing MCP server, independent of transport.</summary>
public static class ChatWidgetsMcpExtensions
{
    public const string ResourceUri = "ui://chatwidgets/interaction.html";

    /// <summary>
    /// Resolve the caller from trusted services on every call. Optional HTML is a trusted, bundled
    /// MCP App. Only allow elicitation for choices that request non-sensitive information.
    /// </summary>
    public static IMcpServerBuilder WithChatWidgets(
        this IMcpServerBuilder builder,
        Func<IServiceProvider, InteractionActor> resolveActor,
        string? html = null,
        Func<WorkflowStepChoice, bool>? allowFormElicitation = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(resolveActor);
        if (html is not null) ArgumentException.ThrowIfNullOrWhiteSpace(html);
        builder.Services.TryAddSingleton<IWidgetRegistry, WidgetRegistry>();
        builder.Services.TryAddSingleton<IWidgetSchemaCatalogue>(sp =>
            new WidgetSchemaCatalogue(sp.GetRequiredService<IWidgetRegistry>()));

        var tools = new InteractionTools(resolveActor, allowFormElicitation, html is not null);
        var widgets = new WidgetTools();
        builder.WithTools([
            Tool("list_widgets", "Discover registered widget types, versions and MCP preview support.", widgets.List),
            Tool("describe_widget", "Get a widget schema and preview restrictions by type.", widgets.Describe),
            Tool("render_widget", "Validate a passive card or progressbar. Use action 'display' and no imageUrl.", widgets.Render, ui: true),
            Tool("list_workflows", "Discover workflows and the preferred presentation in this session.", tools.List),
            Tool("start_workflow", "Start one registered workflow. Use inspect_workflow to return to it.", tools.Start, readOnly: false, ui: true),
            Tool("inspect_workflow", "Read the current step, available choices and completion receipt.", tools.Inspect, ui: true),
            Tool("preview_outcomes", "Rehearse available outcomes without taking an action.", tools.Preview, ui: true),
            Tool("resume_workflow", "Submit an ordinary choice with its revision. Reuse requestId only for identical retries. Human approval requires the review host.", tools.Resume, readOnly: false, ui: true)
        ]);

#pragma warning disable MCPEXP003 // Isolate the SDK's experimental MCP Apps metadata from the public API.
        if (html is not null)
        {
            var app = McpServerResource.Create(() => html, new()
            {
                Name = "ChatWidgets",
                UriTemplate = ResourceUri,
                MimeType = McpApps.HtmlMimeType
            });
            builder.WithResources([app]).WithMcpApps();
        }
        return builder;

        McpServerTool Tool(string name, string description, Delegate handler, bool readOnly = true, bool ui = false)
        {
            var tool = McpServerTool.Create(handler, new()
            {
                Name = name,
                Description = description,
                ReadOnly = readOnly
            });
            if (ui && html is not null)
                McpApps.SetAppUi(tool, new() { ResourceUri = ResourceUri });
            return tool;
        }
#pragma warning restore MCPEXP003
    }
}
