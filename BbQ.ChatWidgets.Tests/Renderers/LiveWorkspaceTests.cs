using BbQ.ChatWidgets.Blazor.Components;
using BbQ.ChatWidgets.Blazor.Reporting;
using BbQ.ChatWidgets.Reporting;
using Bunit;
using Microsoft.AspNetCore.Components;
using Xunit;
using System.Threading.Channels;

namespace BbQ.ChatWidgets.Tests.Renderers;

public class LiveWorkspaceTests
{
    [Fact]
    public async Task SupersededFilterCannotReplaceNewChartOrGrid()
    {
        using var context = new Bunit.TestContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        var client = new DelayedClient();
        var view = context.RenderComponent<ReportingWorkspace>(parameters => parameters.Add(x => x.Client, client));
        var old = view.Find(".filter-editor select").ChangeAsync(new ChangeEventArgs { Value = "0" });
        await client.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await view.Find(".filter-editor select").ChangeAsync(new ChangeEventArgs { Value = "1" });
        Assert.True(client.OldToken.IsCancellationRequested);
        client.OldResult.SetResult([new("Obsolete",999)]);
        await old;
        Assert.DoesNotContain("Obsolete", view.Markup);
        Assert.Contains("B row",view.Markup);
        Assert.Contains("of 52",view.Markup);
        Assert.Contains("42",view.Markup);
    }

    [Fact]
    public async Task ActivityCoalescesAndNeverReplacesANewerFilter()
    {
        using var context = new Bunit.TestContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        var client = new DelayedClient();
        var view = context.RenderComponent<ReportingWorkspace>(parameters => parameters
            .Add(x => x.Client, client).Add(x => x.ActivityInterval, 250));
        client.Feed.Writer.TryWrite(new("start", false, []));
        view.WaitForAssertion(() => Assert.Equal(2, client.RunCount));
        var initial = client.RunCount;
        client.Feed.Writer.TryWrite(new("unrelated", false, [Entry(1, "other")]));
        view.WaitForAssertion(() => Assert.Contains("other-1", view.Markup));
        Assert.Equal(initial, client.RunCount);
        client.DelayNext = true;
        client.Feed.Writer.TryWrite(new("burst", false, Enumerable.Range(2, 12).Select(i => Entry(i, "orders")).ToArray()));
        await client.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await view.Find(".filter-editor select").ChangeAsync(new ChangeEventArgs { Value = "1" });
        Assert.True(client.OldToken.IsCancellationRequested);
        client.OldResult.SetResult([new("Obsolete", 999)]);
        view.WaitForAssertion(() => Assert.Contains("B row", view.Markup));
        Assert.DoesNotContain("Obsolete", view.Markup);
        Assert.Equal(initial + 2, client.RunCount);
        context.Renderer.DisposeComponents();
        Assert.True(client.PollToken.IsCancellationRequested);
    }

    private static ReportingActivityEntry Entry(int id, string dataset) =>
        new(id.ToString(), dataset, id.ToString(), "2026-12-05T12:00:00Z", $"{dataset}-{id}");

    private sealed class DelayedClient : IReportingWorkspaceClient, IReportingActivityClient
    {
        public readonly TaskCompletionSource Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly TaskCompletionSource<IReadOnlyList<ReportRow>> OldResult = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public CancellationToken OldToken;
        public CancellationToken PollToken;
        public int RunCount;
        public bool DelayNext;
        public readonly Channel<ReportingActivityBatch> Feed = Channel.CreateUnbounded<ReportingActivityBatch>();
        public ValueTask<ReportingActivityBatch> ReadActivityAsync(string? cursor, CancellationToken ct)
        {
            PollToken = ct;
            return Feed.Reader.ReadAsync(ct);
        }

        public ValueTask<ReportingCatalog> GetCatalogAsync(CancellationToken cancellationToken)
        {
            var query = new ReportQuery("orders","count","status",new(2026,11,1),new(2026,11,14));
            var choices = new ReportInput("site","Site",ReportInputRole.Filter,ReportInputType.Text) {
                Options = new[] { "A", "B" }.Select(x => new ReportInputOption(ReportInputValue.FromText(x),x)).ToArray()
            };
            ReportDataset dataset = new("orders","Orders",[new("count","Count")],
                [new("status","Status"), new("detail","Details",[new("label","Order")],new([],[],[]))]) { Inputs=[choices] };
            return ValueTask.FromResult(new ReportingCatalog([dataset],[new("demo",new("Orders","dashboard",
                [new("Count","metric",query), new("Details","grid",query with { GroupBy="detail" })]))]));
        }

        public ValueTask<IReadOnlyList<ReportRow>> RunAsync(ReportQuery query,CancellationToken cancellationToken)
        {
            RunCount++;
            if (DelayNext || query.Inputs?.First().Value.Text == "A")
            {
                DelayNext = false;
                OldToken = cancellationToken;
                Started.SetResult();
                return new(OldResult.Task);
            }
            return ValueTask.FromResult<IReadOnlyList<ReportRow>>([new("Count", query.Inputs is null ? 1 : 42)]);
        }

        public ValueTask<ReportGridPage> GetPageAsync(ReportGridPageRequest query,CancellationToken cancellationToken) =>
            ValueTask.FromResult(new ReportGridPage(52,Enumerable.Range(0,query.Limit)
                .Select(i => new ReportGridRow(i.ToString(),new((query.Query.Inputs?.First().Value.Text ?? "initial")+" row",i))).ToArray()));
        public ValueTask<IReadOnlyList<SavedReport>> ListAsync(CancellationToken cancellationToken) =>
            ValueTask.FromResult<IReadOnlyList<SavedReport>>([]);
        public ValueTask<SavedReport> CreateAsync(ReportDefinition definition,CancellationToken cancellationToken) => throw new NotSupportedException();
        public ValueTask UpdateAsync(string id,ReportDefinition definition,CancellationToken cancellationToken) => throw new NotSupportedException();
        public ValueTask DeleteAsync(string id,CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
