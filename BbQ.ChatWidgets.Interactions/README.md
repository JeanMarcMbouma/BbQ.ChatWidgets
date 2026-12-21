# BbQ.ChatWidgets.Interactions

Register a host-defined decision graph once and resume the same interaction in multiple local .NET processes. The package uses ChatWidgets workflow snapshots and a file-backed SQLite journal. No model, browser or network service is required.

## Try a simulated approval

```csharp
using BbQ.ChatWidgets.Interactions;

var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ChatWidgets");
Directory.CreateDirectory(directory);
var path = Path.Combine(directory, "shipment-demo.sqlite");
var runtime = ShipmentDemo.Create(path);
var caller = new InteractionActor("demo", "alice");
var initial = runtime.Start(caller, "damaged-shipment");

var pending = runtime.Advance(caller, initial.Id, initial.Revision,
    "refund", "Lamp arrived broken", Guid.NewGuid().ToString("N"));

// In a separate, authenticated review channel
var reviewer = new InteractionActor("demo", "bob", CanApprove: true) { CanSupervise = true };
var reviewHost = ShipmentDemo.Create(path);
var review = reviewHost.Inspect(reviewer, pending.Id);
Console.WriteLine(review.Step.Content);

// Only after Bob has seen and explicitly approved this exact revision
var requestId = Guid.NewGuid().ToString("N");
var result = reviewHost.Advance(reviewer, review.Id, review.Revision, "approve", null, requestId);
Console.WriteLine(runtime.Inspect(caller, result.Id).Receipt);
```

The order and decisions are fictional. A receipt identifies a committed terminal decision, including a cancellation. No external payment, shipment or other side effect runs. If an application dispatches external work, it must supply its own transactional handoff, authorisation and deduplication.

## Register your own graph

```csharp
var request = new InteractionDefinition("draft", "Draft review",
[
    new("review", "Approve this draft?",
    [
        new("accept", "Approve", 1, Gate: ApprovalGate.Human),
        new("cancel", "Cancel", 2)
    ]),
    new("accepted", "Draft approved.", []),
    new("cancelled", "Draft unchanged.", [], Cancelled: true)
]);
var store = new SqliteInteractionRuntime(path, [request], TimeSpan.FromHours(4));
```

Destinations are zero-based forward indices. The core validator enforces reachability and limits graphs to 32 steps and eight choices per step. Action IDs must be unique within a step. An input label requires a trimmed answer of 1 to 240 characters. Approvers see the immediately preceding answer as plain text on the review step. Use `EnablePreview: true` only when **every** reachable prompt, label and outcome can be shown to the owner. Previews contain route ordinals without live action IDs.

## Hosting and retries

- Register trusted definitions and resolve `InteractionActor` from authenticated host context on **every** call. Never bind identity, scope, gate settings or approval flags to agent arguments. The host must determine which workflows a principal may start. Agent tools must always set both approval flags to false.
- Use stable, case-sensitive scope and user IDs. Ordinary choices are owner-only. Human gates also require `CanApprove`. Supervisor gates require both flags and allow a different reviewer in the same scope. The sample allows an authorised supervisor to review their own request. Enforce separation of duties in your host if needed. A delegated reviewer sees only current supervisor choices and the terminal receipt they issued.
- `Start` always creates a fresh interaction. Save its ID outside the process. `Inspect` is read-only. Each `Advance` takes the observed revision and a fresh request ID. On a transport retry, reuse the same request ID and arguments to receive the original revision and receipt. Reinspect before further edits. Changed arguments return `request_conflict`, competing requests return `stale_revision`, and approval attempts through ordinary channels return `approval_required`. Catch `InteractionException` and branch on `Code`.
- Use the same private local database and graph definitions in all processes. SQLite serializes writers. A definition fingerprint prevents accidentally resuming a different graph under the same name. Retain old definitions under their existing names until old sessions expire. Use versioned names for new graphs.
- SQLite stores actor IDs, actions, request IDs and supplied answers in plaintext. Restrict access to the database and its directory, apply suitable retention controls and never accept credentials. Owner-only `History` omits answers and request IDs. Expiry is absolute from creation, by default 24 hours. Call `PurgeExpired()` periodically to remove expired rows. Database administrators can modify journal entries. Use an independent audit sink if tamper resistance is required.
