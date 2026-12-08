using BbQ.ChatWidgets.Tests.Agents;

var count = await TriageReplay.RunAsync();
Console.WriteLine($"Passed {count} offline triage cases.");
