using System.IO.Pipelines;
using System.Text.Json;
using BbQ.ChatWidgets.Interactions;
using BbQ.ChatWidgets.Mcp;
using BbQ.ChatWidgets.Sample.Portable;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Xunit;

namespace Mcp.Tests;

public sealed class McpToolTests
{
    private const string Html = "<html><body>Local test</body></html>";
    private InteractionActor _actor = new("demo", "owner", true) { CanSupervise = true };

    private async Task WithServer(Func<McpClient, Task> test, string? html = null, McpClientOptions? options = null)
    {
        var input = new Pipe();
        var output = new Pipe();
        var directory = Directory.CreateTempSubdirectory("chatwidgets-mcp-");
        try
        {
            var builder = Host.CreateApplicationBuilder();
            builder.Logging.ClearProviders();
            builder.Services.AddSingleton(ShipmentDemo.Create(Path.Combine(directory.FullName, "test.db")));
            builder.Services.AddMcpServer()
                .WithStreamServerTransport(input.Reader.AsStream(), output.Writer.AsStream())
                .WithChatWidgets(_ => _actor, html, choice => choice.Action == "refund");
            using var host = builder.Build();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            await host.StartAsync(timeout.Token);
            await using (var client = await McpClient.CreateAsync(
                new StreamClientTransport(input.Writer.AsStream(), output.Reader.AsStream()),
                options, cancellationToken: timeout.Token))
            {
                await test(client).WaitAsync(timeout.Token);
            }
            await host.StopAsync(timeout.Token);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static Task<CallToolResult> Call(McpClient client, string tool, object args) =>
        client.CallToolAsync(tool, JsonSerializer.Deserialize<Dictionary<string, object?>>(JsonSerializer.Serialize(args))).AsTask();

    private static JsonElement Data(CallToolResult result)
    {
        Assert.NotNull(result.StructuredContent);
        Assert.False(result.IsError == true, Text(result));
        return result.StructuredContent!.Value;
    }

    private static string Text(CallToolResult result) => Assert.IsType<TextContentBlock>(result.Content.Single()).Text!;

    [Theory]
    [InlineData(true, "text/html;profile=mcp-app", true, "app")]
    [InlineData(true, "text/html", false, "text")]
    [InlineData(false, "text/html;profile=mcp-app", true, "text")]
    public Task PresentationDependsOnBothServerAndClient(
        bool hasHtml, string mime, bool clientApps, string presentation)
    {
        var options = new McpClientOptions
        {
            Capabilities = JsonSerializer.Deserialize<ClientCapabilities>($$$"""
                {"extensions":{"io.modelcontextprotocol/ui":{"mimeTypes":["{{{mime}}}"]} } }
                """)
        };
        return WithServer(async client =>
        {
            var result = await Call(client, "list_workflows", new { });
            var capabilities = Data(result).GetProperty("capabilities");
            Assert.Equal("1.0", capabilities.GetProperty("schemaVersion").GetString());
            Assert.Equal(hasHtml, capabilities.GetProperty("appResource").GetBoolean());
            Assert.Equal(clientApps, capabilities.GetProperty("clientApps").GetBoolean());
            Assert.False(capabilities.GetProperty("formElicitation").GetBoolean());
            Assert.Equal(presentation, capabilities.GetProperty("presentation").GetString());
            Assert.Contains($"Preferred presentation: {presentation}", Text(result));
            Assert.Equal(presentation == "app", Text(result).Contains("inspect_workflow"));
        }, hasHtml ? Html : null, options);
    }

    [Fact]
    public Task ResourceAndSchemaAreDiscoverable() => WithServer(async client =>
    {
        var tools = await client.ListToolsAsync();
        Assert.Equal(8, tools.Count);
        var render = tools.Single(t => t.Name == "render_widget").ProtocolTool;
        var widget = render.InputSchema.GetProperty("properties").GetProperty("widget");
        Assert.Equal("object", widget.GetProperty("type").GetString());
        Assert.Contains("standalone", render.Description);
        Assert.Contains("inspect_workflow", render.Description);
        foreach (var name in new[] { "start_workflow", "inspect_workflow", "preview_outcomes", "resume_workflow" })
        {
            var tool = tools.Single(t => t.Name == name).ProtocolTool;
            Assert.Equal(ChatWidgetsMcpExtensions.ResourceUri, tool.Meta!["ui"]!["resourceUri"]!.ToString());
            Assert.Contains("host can display", tool.Description);
            Assert.Contains("without calling render_widget", tool.Description);
        }
        var resume = tools.Single(t => t.Name == "resume_workflow").ProtocolTool;
        var properties = resume.InputSchema.GetProperty("properties").EnumerateObject().Select(p => p.Name);
        Assert.Equal(["action", "answer", "id", "requestId", "revision"], properties.Order());
        var resource = await client.ReadResourceAsync(ChatWidgetsMcpExtensions.ResourceUri);
        var contents = Assert.IsType<TextResourceContents>(Assert.Single(resource.Contents));
        Assert.Equal("text/html;profile=mcp-app", contents.MimeType);
        Assert.Equal(Html, contents.Text);
        var widgets = Data(await Call(client, "list_widgets", new { })).GetProperty("widgets");
        Assert.Equal(["card", "progressbar"], widgets.EnumerateArray()
            .Where(x => x.GetProperty("canRender").GetBoolean()).Select(x => x.GetProperty("type").GetString()));
        var schema = Data(await Call(client, "describe_widget", new { type = "card" })).GetProperty("schema");
        Assert.False(schema.GetProperty("additionalProperties").GetBoolean());
    }, Html);

    [Fact]
    public Task HeadlessClientsCanRehearseAndRequestButNeverApprove() => WithServer(async client =>
    {
        var tools = await client.ListToolsAsync();
        Assert.All(tools, t =>
        {
            Assert.Null(t.ProtocolTool.Meta?["ui"]);
            Assert.DoesNotContain("host can display", t.ProtocolTool.Description);
        });
        var listing = await Call(client, "list_workflows", new { });
        Assert.Contains("damaged-shipment", Text(listing));
        Assert.Equal("text", Data(listing).GetProperty("capabilities").GetProperty("presentation").GetString());
        var first = await Call(client, "start_workflow", new { workflow = "damaged-shipment" });
        var id = Data(first).GetProperty("id").GetString();
        var revision = Data(first).GetProperty("revision").GetInt64();
        Assert.Contains("credit", Text(first));
        var preview = await Call(client, "preview_outcomes", new { id });
        Assert.Contains("Possible outcome", Text(preview));
        Assert.Equal(revision, Data(preview).GetProperty("revision").GetInt64());
        var credit = new { id, revision, action = "credit", requestId = "request-1" };
        var review = await Call(client, "resume_workflow", credit);
        Assert.Contains("human review required", Text(review));
        var current = Data(review).GetProperty("revision").GetInt64();
        Assert.Equal(revision + 1, current);
        Assert.Equal(current, Data(await Call(client, "resume_workflow", credit)).GetProperty("revision").GetInt64());
        var denied = await Call(client, "resume_workflow", new { id, revision = current, action = "approve", requestId = "request-2" });
        Assert.True(denied.IsError);
        Assert.Contains("approval_required", Text(denied));
        Assert.Equal("awaiting_approval", Data(await Call(client, "inspect_workflow", new { id })).GetProperty("status").GetString());
        _actor = new("demo", "other");
        Assert.True((await Call(client, "inspect_workflow", new { id })).IsError);
    });

    [Fact]
    public Task FormElicitationOnlyForAllowedChoices()
    {
        var prompts = 0;
        var options = new McpClientOptions
        {
            Capabilities = new() { Elicitation = new() { Form = new() } },
            Handlers = new()
            {
                ElicitationHandler = (request, token) =>
                {
                    prompts++;
                    return ValueTask.FromResult(new ElicitResult
                    {
                        Action = prompts == 1 ? "decline" : "accept",
                        Content = new Dictionary<string, JsonElement> { ["answer"] = JsonSerializer.SerializeToElement("Damaged") }
                    });
                }
            }
        };
        return WithServer(async client =>
        {
            var listing = await Call(client, "list_workflows", new { });
            Assert.DoesNotContain("inspect_workflow", Text(listing));
            var capabilities = Data(listing).GetProperty("capabilities");
            Assert.True(capabilities.GetProperty("formElicitation").GetBoolean());
            Assert.Equal("form", capabilities.GetProperty("presentation").GetString());
            var first = Data(await Call(client, "start_workflow", new { workflow = "damaged-shipment" }));
            var id = first.GetProperty("id").GetString();
            var revision = first.GetProperty("revision").GetInt64();
            var denied = await Call(client, "resume_workflow", new { id, revision, action = "replacement", requestId = "ask1" });
            Assert.True(denied.IsError);
            Assert.Equal(0, prompts);
            var declined = await Call(client, "resume_workflow", new { id, revision, action = "refund", requestId = "ask2" });
            Assert.Contains("input_declined", Text(declined));
            var result = await Call(client, "resume_workflow", new { id, revision, action = "refund", requestId = "ask3" });
            Assert.Equal(2, prompts);
            Assert.Equal("awaiting_approval", Data(result).GetProperty("status").GetString());
        }, options: options);
    }

    [Fact]
    public Task PassiveWidgetPreviewValidatesSchemaAndRejectsActionsAndExternalImages() => WithServer(async client =>
    {
        Task<CallToolResult> Render(object widget) => Call(client, "render_widget", new { widget });
        var card = new { type = "card", label = "Order", title = "Desk lamp", action = "display" };
        Assert.Equal("card", Data(await Render(card)).GetProperty("widget").GetProperty("type").GetString());
        Assert.True((await Render(card with { action = "approve" })).IsError);
        Assert.True((await Render(new { card.type, card.label, card.title, card.action, imageUrl = "https://example.com" })).IsError);
        Assert.True((await Render(new { card.type, card.label, card.title, card.action, unexpected = true })).IsError);
        var progress = new { type = "progressbar", label = "Progress", value = 3, max = 5, action = "display" };
        Assert.Contains("3/5", Text(await Render(progress)));
        Assert.True((await Render(progress with { value = 6 })).IsError);
        var bad = await Render(new { progress.type, progress.label, value = "2", progress.max, progress.action });
        Assert.Contains("invalid_widget", Text(bad));
    });
}
