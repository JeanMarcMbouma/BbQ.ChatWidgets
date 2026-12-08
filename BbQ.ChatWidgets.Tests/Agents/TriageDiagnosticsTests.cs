using Xunit;

namespace BbQ.ChatWidgets.Tests.Agents;

public class TriageDiagnosticsTests
{
    [Fact]
    public Task StructuredRoutingAndStrictActionsRunOffline() =>
        BbQ.ChatWidgets.Sample.OfflineRouting.RoutingSample.RunAsync();

    [Fact]
    public async Task OfflineReplayMatchesRouteAndExecutionDiagnostics()
    {
        await TriageReplay.RunAsync();
    }
}
