using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using BbQ.ChatWidgets.Abstractions;
using BbQ.ChatWidgets.Extensions;
using BbQ.ChatWidgets.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BbQ.ChatWidgets.Tests.Integration;

public class GeneratedActionTests
{
    [Theory]
    [InlineData("count", "17")]
    [InlineData("unknown", "This action is unavailable. Choose a current action.")]
    public async Task StrictEndpointDispatchesKnownActionAndRejectsUnknown(string action, string expected)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddBbQChatWidgets(options => { options.ChatClientFactory = _ => new UnusedChatClient(); options.RejectUnknownWidgetActions = true; });
        services.AddWidgetActionHandler<CountAction, GeneratedCountPayload, CountHandler>(
            ServiceLifetime.Scoped, GeneratedActionTestContext.Default.GeneratedCountPayload);
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        var history = scope.ServiceProvider.GetRequiredService<IThreadService>();
        var threadId = history.CreateThread();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Request.Method = HttpMethods.Post;
        context.Request.Path = "/api/chat/action";
        context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(
            $$$"""{"action":"{{{action}}}","threadId":"{{{threadId}}}","payload":{"total":"17"}}"""));
        context.Response.Body = new MemoryStream();
        var app = new ApplicationBuilder(provider);
        app.MapBbQChatEndpoints();

        await app.Build()(context);

        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
        context.Response.Body.Position = 0;
        using var response = await JsonDocument.ParseAsync(context.Response.Body);
        Assert.Equal(expected, response.RootElement.GetProperty("content").GetString());
        if (action == "unknown")
            Assert.Empty(history.GetMessage(threadId).Turns);
        else
            Assert.Equal("17", Assert.Single(history.GetMessage(threadId).Turns).Content);
    }

    private sealed class CountAction : IWidgetAction<GeneratedCountPayload>
    {
        public string Name => "count";
        public string Description => "Count";
        public string PayloadSchema => "{}";
    }

    private sealed class CountHandler : IActionWidgetActionHandler<CountAction, GeneratedCountPayload>
    {
        Task<ChatTurn> IActionWidgetActionHandler<CountAction, GeneratedCountPayload>.HandleActionAsync(
            GeneratedCountPayload payload, string threadId, IServiceProvider services) =>
            Task.FromResult(new ChatTurn(ChatRole.Assistant, payload.Count.ToString(), ThreadId: threadId));
    }

    private sealed class UnusedChatClient : IChatClient
    {
        public void Dispose() { }
        public object? GetService(Type type, object? key = null) => null;
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages,
            ChatOptions? options = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages,
            ChatOptions? options = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}

internal sealed record GeneratedCountPayload([property: JsonPropertyName("total")] int Count);

[JsonSourceGenerationOptions(NumberHandling = JsonNumberHandling.AllowReadingFromString)]
[JsonSerializable(typeof(GeneratedCountPayload))]
internal partial class GeneratedActionTestContext : JsonSerializerContext;
