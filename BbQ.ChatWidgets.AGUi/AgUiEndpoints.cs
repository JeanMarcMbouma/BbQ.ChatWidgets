using System.Text.Json;
using BbQ.ChatWidgets.Interactions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;

namespace BbQ.ChatWidgets.AGUi;

public static class AgUiEndpoints
{
    /// <summary>Each accepted POST produces one text/event-stream run. Authenticate at the route boundary.</summary>
    public static RouteHandlerBuilder MapChatWidgetsAgUi(this IEndpointRouteBuilder routes, string path = "/ag-ui") =>
        routes.MapPost(path, RunAsync);

    private static async Task RunAsync(HttpContext context, [FromBody] AgUiRun input,
        [FromServices] IInteractionRuntime runtime, [FromServices] InteractionActor actor,
        [FromServices] ILogger<AgUiRun> logger, CancellationToken cancellationToken)
    {
        var response = context.Response;
        if (string.IsNullOrWhiteSpace(input.ThreadId) || string.IsNullOrWhiteSpace(input.RunId))
        {
            response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        response.ContentType = "text/event-stream; charset=utf-8";
        response.Headers.CacheControl = "no-store";
        await Send(AgUiEvents.Started(input));

        InteractionSnapshot snapshot;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            snapshot = AgUiEvents.Dispatch(input, runtime, actor);
        }
        catch (InteractionException e)
        {
            await Send(AgUiEvents.Error(e.Code, e.Message));
            return;
        }
        catch (JsonException)
        {
            await Send(AgUiEvents.Error("invalid_request", "Invalid forwardedProps."));
            return;
        }
        catch (Exception e) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(e, "Failed to process a ChatWidgets AG-UI command.");
            await Send(AgUiEvents.Error("internal_error", "Interaction unavailable."));
            return;
        }

        foreach (var item in AgUiEvents.Completed(input, snapshot))
            await Send(item);

        async Task Send(JsonElement item)
        {
            await response.WriteAsync($"data: {item.GetRawText()}\n\n", cancellationToken);
            await response.Body.FlushAsync(cancellationToken);
        }
    }
}
