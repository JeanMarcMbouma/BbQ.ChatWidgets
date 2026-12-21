using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BbQ.ChatWidgets.A2UI;
using BbQ.ChatWidgets.AGUi;
using BbQ.ChatWidgets.Interactions;
using BbQ.ChatWidgets.Models;
using BbQ.ChatWidgets.Sample.Portable;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Adapters.Tests;

public sealed class ProtocolTests
{
    private static JsonElement Action(string surfaceId, string sourceComponentId, object context, string name = "choose") =>
        JsonSerializer.SerializeToElement(new
        {
            version = "1.0",
            action = new { surfaceId, sourceComponentId, context, name, timestamp = "2026-01-01T12:00:00Z" }
        });

    [Fact]
    public void FormRoundTripUsesOriginalFieldNamesAndServerSideAction()
    {
        FormWidget form = new("Lookup", "lookup-invoice", [new("reference", "Reference", "input", true)],
            [new("submit", "Search"), new("cancel", "Cancel")]);
        var view = A2UiSurface.FromWidget("invoice", form);
        var create = view.Message.GetProperty("createSurface");
        Assert.Equal("1.0", view.Message.GetProperty("version").GetString());
        Assert.Equal(A2UiSurface.CatalogId, create.GetProperty("catalogId").GetString());
        var components = create.GetProperty("components").EnumerateArray()
            .ToDictionary(item => item.GetProperty("id").GetString()!);
        Assert.Equal("Column", components["root"].GetProperty("component").GetString());
        Assert.Equal("", create.GetProperty("dataModel").GetProperty("input0").GetString());
        Assert.Equal("/input0", components["input0"].GetProperty("value").GetProperty("@path").GetString());
        var submit = components["submit"].GetProperty("action").GetProperty("event");
        Assert.Equal("/input0", submit.GetProperty("context").GetProperty("reference").GetProperty("@path").GetString());
        var command = view.ReadAction(Action("invoice", "submit", new { reference = "009" }, "submit"));
        Assert.Equal("lookup-invoice", command.Action);
        Assert.Equal("009", command.Values["reference"]);
        Assert.Empty(view.ReadAction(Action("invoice", "cancel", new { }, "cancel")).Values);
        Assert.Throws<InteractionException>(() => view.ReadAction(Action("invoice", "submit", new { }, "submit")));
        Assert.Throws<InteractionException>(() => view.ReadAction(Action("invoice", "submit", new { reference = "009", extra = "x" }, "submit")));
        Assert.Throws<InteractionException>(() => view.ReadAction(Action("other", "submit", new { reference = "009" }, "submit")));
        Assert.Throws<InteractionException>(() => view.ReadAction(Action("invoice", "submit", new { reference = "009" }, "approve")));
    }

    [Fact]
    public void TextAreaEnforcesWidgetLimitAndBindsToLongText()
    {
        var form = new FormWidget("Feedback", "send",
            [new("note", "Note", "textarea", true) { ExtensionData = new() { ["maxLength"] = JsonSerializer.SerializeToElement(5) } }],
            [new("submit", "Submit"), new("cancel", "Cancel")]);
        var view = A2UiSurface.FromWidget("notes", form);
        Assert.Contains("longText", view.Message.GetRawText());
        var result = view.ReadAction(Action("notes", "submit", new { note = "hello" }, "submit"));
        Assert.Equal("hello", result.Values["note"]);
        Assert.Throws<InteractionException>(() =>
            view.ReadAction(Action("notes", "submit", new { note = "hello!" }, "submit")));
    }

    [Fact]
    public void UnsupportedFieldsNeverBecomeOrdinaryTextInputsOrPartialForms()
    {
        var form = new FormWidget("Login", "login", [new("secret", "Secret", "password", true)],
            [new("submit", "Submit"), new("cancel", "Cancel")]);
        var view = A2UiSurface.FromWidget("login", form);
        Assert.DoesNotContain("Button", view.Message.GetRawText());
        Assert.DoesNotContain("TextField", view.Message.GetRawText());
        Assert.Throws<InteractionException>(() => view.ReadAction(Action("login", "submit", new { }, "submit")));
    }

    [Fact]
    public void CustomEventPreservesWidgetEnvelope()
    {
        var heartbeat = new WidgetStreamEvent("1.0", "event-7", "stream", null, null, null,
            WidgetStreamEventKind.Heartbeat, DateTimeOffset.UtcNow, JsonSerializer.SerializeToElement(new { }));
        var envelope = AgUiEvents.Widget(heartbeat);
        Assert.Equal("CUSTOM", envelope.GetProperty("type").GetString());
        Assert.Equal("bbq.widget", envelope.GetProperty("name").GetString());
        Assert.Equal("event-7", envelope.GetProperty("value").GetProperty("eventId").GetString());
    }

    [Fact]
    public async Task SameDecisionAcrossBothEndpointsCannotApproveEvenWithPrivilegedHost()
    {
        var path = Path.GetTempFileName();
        try
        {
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            var runtime = ShipmentDemo.Create(path);
            var actor = new InteractionActor("demo", "user", true) { CanSupervise = true };
            builder.Services.AddSingleton(runtime);
            builder.Services.AddSingleton(actor);
            await using var app = builder.Build();
            app.MapChatWidgetsAgUi();
            app.MapChatWidgetsA2UI();
            await app.StartAsync();
            using var http = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };

            var start = await Run(http, new { workflow = "damaged-shipment" });
            Assert.Equal(["RUN_STARTED", "STATE_SNAPSHOT", "TEXT_MESSAGE_START", "TEXT_MESSAGE_CONTENT",
                "TEXT_MESSAGE_END", "RUN_FINISHED"], start.Select(item => item.GetProperty("type").GetString()));
            Assert.Equal("thread", start[0].GetProperty("threadId").GetString());
            Assert.Equal(start[0].GetProperty("runId").GetString(), start[^1].GetProperty("runId").GetString());
            Assert.All(start[2..5], e => Assert.Equal(start[2].GetProperty("messageId").GetString(), e.GetProperty("messageId").GetString()));
            var id = Snapshot(start).GetProperty("id").GetString()!;
            var view = await http.GetFromJsonAsync<JsonElement>("/a2ui/" + id);
            var firstId = view.GetProperty("createSurface").GetProperty("surfaceId").GetString()!;
            Assert.Equal($"{id}:1", firstId);

            var choose = Action(firstId, "choice2", new { answer = "Wrong item" });
            using var next = await http.PostAsJsonAsync("/a2ui/action", choose);
            next.EnsureSuccessStatusCode();
            Assert.True(next.Headers.CacheControl?.NoStore);
            var review = (await next.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("createSurface");
            var reviewId = review.GetProperty("surfaceId").GetString()!;
            Assert.Equal($"{id}:2", reviewId);
            Assert.DoesNotContain("choice0", review.GetRawText());
            Assert.DoesNotContain("Wrong item", review.GetRawText());
            Assert.Contains("choice1", review.GetRawText());
            using var forged = await http.PostAsJsonAsync("/a2ui/action", Action(reviewId, "choice0", new { }));
            Assert.Equal(HttpStatusCode.BadRequest, forged.StatusCode);
            using var stale = await http.PostAsJsonAsync("/a2ui/action", choose);
            Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);

            var status = Snapshot(await Run(http, new { id }));
            Assert.Equal("awaiting_approval", status.GetProperty("status").GetString());
            Assert.DoesNotContain("Wrong item", status.GetRawText());
            var blocked = await Run(http, new { id, revision = 2, action = "approve", requestId = "r2" });
            Assert.Equal(["RUN_STARTED", "RUN_ERROR"], blocked.Select(item => item.GetProperty("type").GetString()));
            Assert.Equal("approval_required", blocked[^1].GetProperty("code").GetString());
            var extra = await Run(http, new { id, canApprove = true });
            Assert.Equal("invalid_request", extra[^1].GetProperty("code").GetString());
            Assert.Equal(2, runtime.Inspect(actor, id).Revision);

            var cancel = new { id, revision = 2, action = "cancel", requestId = "r3" };
            var cancelled = await Run(http, cancel);
            Assert.Equal("cancelled", Snapshot(cancelled).GetProperty("status").GetString());
            var receipt = Snapshot(cancelled).GetProperty("receipt").GetString()!;
            Assert.Contains(receipt, cancelled[3].GetProperty("delta").GetString());
            var final = await http.GetFromJsonAsync<JsonElement>("/a2ui/" + id);
            Assert.Contains(receipt, final.GetRawText());
            Assert.DoesNotContain("Button", final.GetRawText());
            Assert.Equal(3, Snapshot(await Run(http, cancel)).GetProperty("revision").GetInt64());
            await app.StopAsync();
        }
        finally { File.Delete(path); }
    }

    private static JsonElement Snapshot(JsonElement[] events) => events[1].GetProperty("snapshot").GetProperty("interaction");

    private static async Task<JsonElement[]> Run(HttpClient client, object forwardedProps)
    {
        using var response = await client.PostAsJsonAsync("/ag-ui", new
        {
            threadId = "thread", runId = Guid.NewGuid(), state = new { canApprove = true },
            tools = Array.Empty<object>(), messages = Array.Empty<object>(), context = Array.Empty<object>(), forwardedProps
        });
        response.EnsureSuccessStatusCode();
        Assert.Equal("text/event-stream", response.Content.Headers.ContentType?.MediaType);
        var data = await response.Content.ReadAsStringAsync();
        return data.Split("\n\n", StringSplitOptions.RemoveEmptyEntries).Select(line =>
        {
            Assert.StartsWith("data: ", line);
            return JsonSerializer.Deserialize<JsonElement>(line[6..]);
        }).ToArray();
    }
}
