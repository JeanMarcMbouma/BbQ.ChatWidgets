using System.Text.Json;
using System.Text.Json.Serialization;
using BbQ.ChatWidgets.Abstractions;
using BbQ.ChatWidgets.Extensions;
using BbQ.ChatWidgets.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace BbQ.ChatWidgets.Sample.Shared.Workflows;

public sealed record DamagedShipmentInput(string? Choice, string? Answer);

public sealed class DamagedShipmentAction : IWidgetAction<DamagedShipmentInput>
{
    public const string ActionName = "review_damaged_shipment";
    public string Name => ActionName;
    public string Description => "Start the fictional damaged shipment review. The wizard supplies its current choice token for subsequent actions.";
    public string PayloadSchema => """
        {"type":"object","properties":{"choice":{"type":["string","null"]},"answer":{"type":["string","null"]}},"additionalProperties":false}
        """;
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(DamagedShipmentInput))]
internal sealed partial class DamagedShipmentJsonContext : JsonSerializerContext;

public static class DamagedShipmentServiceCollectionExtensions
{
    public static IServiceCollection AddDamagedShipmentSample(this IServiceCollection services) => services
        .AddHttpContextAccessor()
        .AddSingleton<DamagedShipmentReview>()
        .AddWidgetActionHandler<DamagedShipmentAction, DamagedShipmentInput, DamagedShipmentHandler>(
            ServiceLifetime.Scoped, DamagedShipmentJsonContext.Default.DamagedShipmentInput);
}

public sealed class DamagedShipmentHandler(DamagedShipmentReview review, IChatClient model,
    IThreadService threads, IHttpContextAccessor httpContext)
    : IActionWidgetActionHandler<DamagedShipmentAction, DamagedShipmentInput>
{
    private const string Report = "The desk lamp in my three-item order arrived cracked and will not turn on.";
    private const string Fallback = "Sample report: " + Report + " Select the affected item and its condition.";
    private static readonly JsonElement InterpretationSchema = JsonSerializer.Deserialize<JsonElement>(
        """
        {
          "type":"object","additionalProperties":false,
          "properties":{
            "item":{"type":"string","enum":["lamp","mat","tray","unknown"]},
            "condition":{"type":"string","enum":["usable","unusable","unknown"]},
            "summary":{"type":"string"}
          },
          "required":["item","condition","summary"]
        }
        """);

    public async Task<ChatTurn> HandleActionAsync(DamagedShipmentInput payload, string threadId, IServiceProvider serviceProvider)
    {
        if (payload.Choice is { } choice)
        {
            if (!choice.StartsWith(DamagedShipmentReview.ActionPrefix, StringComparison.Ordinal) ||
                choice.IndexOf('/', DamagedShipmentReview.ActionPrefix.Length) < 0)
                throw new BadHttpRequestException("Use a choice token from the damaged shipment wizard.");
            return review.Advance(threadId, choice, payload.Answer);
        }

        if (!threads.ThreadExists(threadId))
            threadId = threads.CreateThread();

        var ct = httpContext.HttpContext?.RequestAborted ?? default;
        return review.Start(threadId, await InterpretReportAsync(model, ct));
    }

    internal static async Task<string> InterpretReportAsync(IChatClient model, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            var response = await model.GetResponseAsync(
                [new ChatMessage(ChatRole.User, Report)],
                new ChatOptions
                {
                    Instructions = "Interpret the fictional damage report. Use item codes lamp (desk lamp), mat (chair mat), or tray (storage tray). " +
                        "Provide a brief summary of what the customer reported and explain that selecting the item and condition shows available remedies. " +
                        "Leave stock, refund amounts, and approval decisions to the application.",
                    ResponseFormat = ChatResponseFormat.ForJsonSchema(InterpretationSchema, "damage_report")
                },
                timeout.Token);
            using var document = JsonDocument.Parse(response.Text);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("item", out var itemCode) || itemCode.ValueKind != JsonValueKind.String ||
                !root.TryGetProperty("condition", out var conditionCode) || conditionCode.ValueKind != JsonValueKind.String ||
                !root.TryGetProperty("summary", out var summaryValue) || summaryValue.ValueKind != JsonValueKind.String)
                return Fallback;

            var item = DamagedShipmentReview.Items.FirstOrDefault(candidate => candidate.Id == itemCode.GetString());
            var condition = conditionCode.GetString() switch
            {
                "usable" => "damaged but usable",
                "unusable" => "unusable",
                _ => null
            };
            var summary = summaryValue.GetString()?.Trim();
            if (item is null || condition is null || string.IsNullOrWhiteSpace(summary) || summary.Length > 300)
                return Fallback;

            return $"Sample report: {Report}\n\nModel suggestion: {item.Name}, {condition}. {summary}\nCheck the suggestion before choosing.";
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            return Fallback;
        }
    }
}
