using Xunit;

namespace BbQ.ChatWidgets.Tests.Agents;

public class TriageDiagnosticsTests
{
    [Fact]
    public async Task OfflineReplayMatchesRouteAndExecutionDiagnostics()
    {
        await TriageReplay.RunAsync();
    }
}
