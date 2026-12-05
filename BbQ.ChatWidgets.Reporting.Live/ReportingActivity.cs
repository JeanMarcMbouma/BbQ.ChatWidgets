using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace BbQ.ChatWidgets.Reporting.Live;

public sealed record ReportingActivity(long Sequence, string Dataset, string RecordId, string Timestamp, string Label);
public sealed record ActivityPosition(string Epoch, long Sequence);
public sealed record ActivityWindow(ActivityPosition Next, IReadOnlyList<ReportingActivity> Events, bool Reset);

/// <summary>Read an ordered snapshot or replay in a single consistent, caller-scoped transaction.</summary>
public interface IReportingActivitySource
{
    ValueTask<ActivityWindow> ReadAsync(ReportScope scope, ActivityPosition? after, int limit, CancellationToken cancellation);
}

public static class ReportingActivityEndpoints
{
    public static RouteHandlerBuilder MapReportingActivity(this IEndpointRouteBuilder app, string path = "/api/reporting/activity")
    {
        return app.MapGet(path, async (string? cursor, HttpContext http, LiveScopeResolver resolve,
            IReportingActivitySource source, IDataProtectionProvider protection) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            var ct = http.RequestAborted;
            var scope = await resolve(http.User, ct);
            if (scope is null) return Results.Forbid();
            var protector = protection.CreateProtector("BbQ.Reporting.Activity.v1", scope.Tenant, scope.User);
            ActivityPosition? position = null;
            if (cursor is not null)
            {
                if (cursor.Length > 2048) return Results.BadRequest();
                try { position = JsonSerializer.Deserialize<ActivityPosition>(protector.Unprotect(cursor)); }
                catch (CryptographicException) { return Results.BadRequest(); }
                catch (FormatException) { return Results.BadRequest(); }
                catch (JsonException) { return Results.BadRequest(); }
                if (position is null) return Results.BadRequest();
            }
            var batch = await source.ReadAsync(scope, position, 100, ct);
            var next = protector.Protect(JsonSerializer.Serialize(batch.Next));
            return Results.Ok(new { cursor = next, reset = batch.Reset, events = batch.Events.Select(e => new {
                id = e.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture), e.Dataset, e.RecordId, e.Timestamp, e.Label }) });
        }).RequireAuthorization();
    }
}
