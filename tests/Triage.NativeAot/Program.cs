using BbQ.ChatWidgets.Sample.OfflineRouting;
using BbQ.ChatWidgets.Tests.Agents;

var count = await TriageReplay.RunAsync(Console.WriteLine);
Console.WriteLine($"Passed {count} offline triage cases.");
await RoutingSample.RunAsync();
