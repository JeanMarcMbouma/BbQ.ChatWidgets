using System.Text.Json;
using BbQ.ChatWidgets.Interactions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace BbQ.ChatWidgets.A2UI;

public static class A2UiEndpoints
{
    /// <summary>Map a snapshot read and a renderer action endpoint. Authenticate at the route boundary.</summary>
    public static RouteGroupBuilder MapChatWidgetsA2UI(this IEndpointRouteBuilder routes, string prefix = "/a2ui")
    {
        var group = routes.MapGroup(prefix);
        group.MapGet("/{id}", (HttpContext context, string id, [FromServices] IInteractionRuntime runtime,
            [FromServices] InteractionActor actor) =>
            Execute(context, actor, user => runtime.Inspect(user, id)));
        group.MapPost("/action", (HttpContext context, [FromBody] JsonElement message,
            [FromServices] IInteractionRuntime runtime, [FromServices] InteractionActor actor) =>
            Execute(context, actor, user => Advance(runtime, user, message)));
        return group;
    }

    private static InteractionSnapshot Advance(IInteractionRuntime runtime, InteractionActor actor, JsonElement message)
    {
        var action = A2UiSurface.ReadEnvelope(message);
        var split = action.SurfaceId.LastIndexOf(':');
        if (split < 1 || !long.TryParse(action.SurfaceId.AsSpan(split + 1), out var revision))
            throw A2UiSurface.Invalid();
        var snapshot = runtime.Inspect(actor, action.SurfaceId[..split]);
        if (revision != snapshot.Revision)
            throw new InteractionException("stale_revision", "Refresh the surface before choosing.");
        var submission = A2UiSurface.FromInteraction(snapshot).ReadAction(action);
        return runtime.Advance(actor, snapshot.Id, revision, submission.Action,
            submission.Values.GetValueOrDefault("answer"), $"a2ui:{revision}:{action.SourceComponentId}");
    }

    private static IResult Execute(HttpContext context, InteractionActor actor,
        Func<InteractionActor, InteractionSnapshot> operation)
    {
        context.Response.Headers.CacheControl = "no-store";
        try
        {
            var snapshot = operation(actor with { CanApprove = false, CanSupervise = false });
            return Results.Json(A2UiSurface.FromInteraction(snapshot).Message);
        }
        catch (InteractionException error)
        {
            var status = error.Code switch
            {
                "not_found" => 404,
                "approval_required" => 403,
                "expired" => 410,
                "stale_revision" or "request_conflict" => 409,
                _ => 400
            };
            return Results.Problem(statusCode: status, title: error.Code, detail: error.Message);
        }
    }
}
