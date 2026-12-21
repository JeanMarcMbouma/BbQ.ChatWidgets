using BbQ.ChatWidgets.Interactions;

namespace BbQ.ChatWidgets.Sample.Portable;

/// <summary>Fictional order. No inventory, payment or delivery operations are performed.</summary>
internal static class ShipmentDemo
{
    public static IInteractionRuntime Create(string databasePath) =>
        new SqliteInteractionRuntime(databasePath, [Definition]);

    public static InteractionDefinition Definition { get; } = new(
        "damaged-shipment", "Damaged shipment review",
        [
            new("resolution", "Order DEMO-1042 · £72 desk lamp. Choose a simulated resolution.",
            [
                new("replacement", "Request replacement", 1, "Delivery instructions"),
                new("credit", "Request £10 credit", 2),
                new("refund", "Request £72 refund", 3, "Refund reason")
            ], "Use fictional details. No money or inventory will move."),
            Review("replacement", "Replace the desk lamp at no cost?", 4),
            Review("credit", "Keep the lamp and receive a £10 credit?", 5),
            Review("refund", "Supervisor review required for a £72 refund.", 6, ApprovalGate.Supervisor),
            new("replaced", "Replacement approved in simulation. Nothing shipped.", []),
            new("credited", "Credit approved in simulation. No credit issued.", []),
            new("refunded", "Refund approved in simulation. No money moved.", []),
            new("cancelled", "Review cancelled. Order unchanged.", [], Cancelled: true)
        ], EnablePreview: true);

    private static InteractionStep Review(string key, string prompt, int next, ApprovalGate gate = ApprovalGate.Human) =>
        new(key, prompt,
        [
            new("approve", "Approve simulated " + key, next, Gate: gate),
            new("cancel", "Cancel review", 7)
        ], "An authorised person must approve this simulation.");
}
