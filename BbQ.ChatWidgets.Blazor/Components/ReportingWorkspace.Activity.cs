using System.Net;
using System.Text.Json;
using BbQ.ChatWidgets.Models;
using BbQ.ChatWidgets.Blazor.Reporting;
using BbQ.ChatWidgets.Reporting;
using Microsoft.AspNetCore.Components;

namespace BbQ.ChatWidgets.Blazor.Components;

public partial class ReportingWorkspace
{
    [Parameter] public bool LiveRefresh { get; set; } = true;
    [Parameter] public bool ShowActivity { get; set; } = true;
    [Parameter] public bool ShowDiagnostics { get; set; }
    [Parameter] public bool ShowControls { get; set; } = true;
    /// <summary>Set to 2000 for the default two-second feed, or null to opt out.</summary>
    [Parameter] public int? ActivityInterval { get; set; }
    private int? configuredInterval;
    private IReportingWorkspaceClient? activityClient;
    private CancellationTokenSource? activitySubscription;
    private CancellationTokenSource? backgroundRead;
    private string activityStatus = "Connecting";
    private List<ReportingActivityEntry> activityEvents = [];
    private ReportingWidget? activityTimeline;
    private ReportDefinition? applied;
    private readonly Dictionary<string, long> gridVersions = new(StringComparer.Ordinal);

    private void ConfigureActivity()
    {
        if (ReferenceEquals(activityClient, Client) && configuredInterval == ActivityInterval) return;
        StopActivity();
        activityClient = Client;
        configuredInterval = ActivityInterval;
        if (ActivityInterval is not int period || Client is not IReportingActivityClient source) return;
        activityStatus = "Connecting";
        activitySubscription = new();
        _ = PollActivityAsync(source, Math.Clamp(period, 250, 60000), activitySubscription.Token);
    }

    private void StopActivity()
    {
        activitySubscription?.Cancel();
        activitySubscription?.Dispose();
        activitySubscription = null;
        activityEvents = [];
        activityTimeline = null;
        gridVersions.Clear();
    }

    private async Task PollActivityAsync(IReportingActivityClient source, int period, CancellationToken ct)
    {
        string? cursor = null;
        bool reset = true;
        var dirty = new HashSet<string>(StringComparer.Ordinal);
        var failures = 0;
        try
        {
            while (!ct.IsCancellationRequested)
            {
                var delay = period;
                try
                {
                    var batch = await source.ReadActivityAsync(cursor, ct);
                    ct.ThrowIfCancellationRequested();
                    if (batch.Reset) { activityEvents.Clear(); reset = true; }
                    foreach (var item in batch.Events)
                    {
                        if (activityEvents.All(e => e.Id != item.Id)) activityEvents.Add(item);
                        if (dirty.Count < 100) dirty.Add(item.Dataset);
                        else reset = true;
                    }
                    activityEvents = activityEvents.TakeLast(100).ToList();
                    if (batch.Reset || batch.Events.Length > 0)
                        activityTimeline = activityEvents.Count == 0 ? null : new ReportingWidget("Order activity", "order-activity", "timeline",
                            Rows: activityEvents.Select(e => (IReadOnlyDictionary<string, JsonElement>)new Dictionary<string, JsonElement> {
                                ["label"] = JsonSerializer.SerializeToElement(e.Label), ["date"] = JsonSerializer.SerializeToElement(e.Timestamp),
                                ["eventId"] = JsonSerializer.SerializeToElement(e.Id), ["recordId"] = JsonSerializer.SerializeToElement(e.RecordId)
                            }).ToArray());
                    cursor = batch.Cursor;
                    activityStatus = failures > 0 ? "Recovered" : "Live";
                    failures = 0;
                    if ((reset || dirty.Count > 0) && await RefreshActivityAsync(reset ? null : dirty, ct))
                    {
                        reset = false;
                        dirty.Clear();
                    }
                }
                catch (Exception error) when (!ct.IsCancellationRequested)
                {
                    if (error is HttpRequestException { StatusCode: HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.BadRequest })
                    {
                        cursor = null;
                        reset = true;
                        activityEvents.Clear();
                        activityTimeline = null;
                        dirty.Clear();
                    }
                    activityStatus = "Disconnected";
                    delay = (int)(Math.Min(30000, period * (1 << Math.Min(++failures, 5))) * (0.8 + Random.Shared.NextDouble() * 0.2));
                }
                ct.ThrowIfCancellationRequested();
                StateHasChanged();
                await Task.Delay(delay, ct);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
    }

    private async Task<bool> RefreshActivityAsync(IReadOnlySet<string>? dirty, CancellationToken ct)
    {
        if (!LiveRefresh || editing || busy || applied is not { } definition || catalog is null) return false;
        var visible = activeLayout?.Placements.SelectMany(p => p.TileIndices).ToHashSet();
        bool Affected(string id) => dirty is null || dirty.Contains(id);
        if (!definition.Tiles.Where((_, i) => visible is null || visible.Contains(i)).Any(t => Affected(t.Query.Dataset))) return true;
        using var owner = CancellationTokenSource.CreateLinkedTokenSource(ct);
        backgroundRead = owner;
        ReportingWidget? result;
        try
        {
            result = await ReportingSnapshotComposer.ComposeAsync(definition, catalog, Client, paged.Select(p => p.Index).ToHashSet(),
                owner.Token, activeLayout, snapshot, dirty);
            if (owner.IsCancellationRequested) return false;
        }
        catch (OperationCanceledException) when (owner.IsCancellationRequested) { return false; }
        finally { if (ReferenceEquals(backgroundRead, owner)) backgroundRead = null; }
        ct.ThrowIfCancellationRequested();
        if (editing || busy || !ReferenceEquals(applied, definition)) return false;
        snapshot = result;
        foreach (var id in paged.Select(p => p.Tile.Query.Dataset).Distinct().Where(Affected))
            gridVersions[id] = gridVersions.GetValueOrDefault(id) + 1;
        return true;
    }
}
