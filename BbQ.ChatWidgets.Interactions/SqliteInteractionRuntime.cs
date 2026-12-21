using Microsoft.Data.Sqlite;

namespace BbQ.ChatWidgets.Interactions;

public sealed record InteractionEvent(
    long Revision, string UserId, string? Action, DateTimeOffset OccurredAt, string? Receipt);

/// <summary>
/// File-backed workflow journal. A decision records a transition only, never an external side effect.
/// Use the same private SQLite file and workflow definitions in each local host.
/// </summary>
public sealed class SqliteInteractionRuntime : IInteractionRuntime
{
    private readonly string connectionString;
    private readonly TimeProvider clock;
    private readonly TimeSpan lifetime;
    private readonly Dictionary<string, RegisteredWorkflow> workflows;

    public IReadOnlyList<string> Workflows { get; }

    public SqliteInteractionRuntime(string databasePath, IEnumerable<InteractionDefinition> definitions,
        TimeSpan? lifetime = null, TimeProvider? clock = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        this.clock = clock ?? TimeProvider.System;
        this.lifetime = lifetime ?? TimeSpan.FromDays(1);
        if (this.lifetime < TimeSpan.FromSeconds(1))
            throw new ArgumentOutOfRangeException(nameof(lifetime));

        workflows = definitions.ToDictionary(d => d.Name, d => new RegisteredWorkflow(d), StringComparer.Ordinal);
        Workflows = Array.AsReadOnly(workflows.Keys.Order(StringComparer.Ordinal).ToArray());
        connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = Path.GetFullPath(databasePath),
            Pooling = false,
            ForeignKeys = true
        }.ToString();
        using var db = Open();
        using var create = db.CreateCommand();
        create.CommandText = """
            CREATE TABLE IF NOT EXISTS bbq_interaction (
              id TEXT PRIMARY KEY, scope TEXT NOT NULL, owner TEXT NOT NULL, workflow TEXT NOT NULL,
              fingerprint TEXT NOT NULL, expires INTEGER NOT NULL
            );
            CREATE TABLE IF NOT EXISTS bbq_transition (
              id TEXT NOT NULL REFERENCES bbq_interaction(id) ON DELETE CASCADE, revision INTEGER NOT NULL,
              actor TEXT NOT NULL, request TEXT, action TEXT, answer TEXT, step INTEGER NOT NULL,
              occurred INTEGER NOT NULL, receipt TEXT,
              PRIMARY KEY(id, revision), UNIQUE(id, request)
            );
            """;
        create.ExecuteNonQuery();
    }

    public InteractionSnapshot Start(InteractionActor actor, string workflow)
    {
        Validate(actor);
        if (string.IsNullOrWhiteSpace(workflow) || !workflows.TryGetValue(workflow, out var definition))
            throw new InteractionException("not_found", "Unknown workflow.");

        using var db = Open();
        using var tx = db.BeginTransaction();
        var now = clock.GetUtcNow();
        var id = Guid.NewGuid().ToString("N");
        using var insert = db.CreateCommand();
        insert.Transaction = tx;
        insert.CommandText = """
            INSERT INTO bbq_interaction(id, scope, owner, workflow, fingerprint, expires)
            VALUES ($id, $scope, $owner, $workflow, $fingerprint, $expires);
            """;
        insert.Parameters.AddWithValue("$id", id);
        insert.Parameters.AddWithValue("$scope", actor.Scope);
        insert.Parameters.AddWithValue("$owner", actor.UserId);
        insert.Parameters.AddWithValue("$workflow", workflow);
        insert.Parameters.AddWithValue("$fingerprint", definition.Fingerprint);
        insert.Parameters.AddWithValue("$expires", (now + lifetime).ToUnixTimeMilliseconds());
        insert.ExecuteNonQuery();
        Append(tx, id, new(1, actor.UserId, null, null, null, 0, now, null));
        tx.Commit();
        return definition.Snapshot(id, 1, 0, null, null);
    }

    public InteractionSnapshot Inspect(InteractionActor actor, string id)
    {
        using var db = Open();
        using var tx = db.BeginTransaction(deferred: true);
        var session = Load(tx, actor, id);
        return session.Snapshot(actor, session.Current);
    }

    /// <summary>Owner-visible decision history. Omits answers and idempotency keys.</summary>
    public IReadOnlyList<InteractionEvent> History(InteractionActor actor, string id)
    {
        using var db = Open();
        using var tx = db.BeginTransaction(deferred: true);
        var session = Load(tx, actor, id);
        if (session.Owner != actor.UserId) throw Unavailable();
        return session.Entries.Select(e =>
            new InteractionEvent(e.Revision, e.Actor, e.Action, e.Occurred, e.Receipt)).ToArray();
    }

    /// <summary>Remove expired interactions and their answers. Hosts choose when to run this maintenance.</summary>
    public int PurgeExpired()
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "DELETE FROM bbq_interaction WHERE expires <= $now";
        cmd.Parameters.AddWithValue("$now", clock.GetUtcNow().ToUnixTimeMilliseconds());
        return cmd.ExecuteNonQuery();
    }

    public InteractionSnapshot Advance(InteractionActor actor, string id, long revision, string action,
        string? answer, string requestId)
    {
        if (string.IsNullOrWhiteSpace(requestId) || requestId.Length > 128 || revision < 1)
            throw new InteractionException("invalid_request", "Supply a revision and a request ID of 1 to 128 characters.");

        // BEGIN IMMEDIATE serializes the read/validate/append sequence across server processes.
        using var db = Open();
        using var tx = db.BeginTransaction(deferred: false);
        var session = Load(tx, actor, id);
        var previous = session.Entries.SingleOrDefault(e => e.Request == requestId);
        answer = answer?.Trim();
        if (previous is not null)
        {
            if (previous.Actor != actor.UserId || previous.Revision - 1 != revision
                || previous.Action != action || previous.Answer != answer)
                throw new InteractionException("request_conflict", "The request ID has already been used for a different submission.");
            // Re-authorize the original route even on an identical retry. The same user
            // may be calling from a less privileged agent channel this time.
            var source = session.Entries[(int)revision - 1];
            session.Authorize(actor, source, action);
            return session.Snapshot(actor, previous);
        }

        var current = session.Current;
        if (revision != current.Revision)
            throw new InteractionException("stale_revision", "Inspect the current revision before deciding.");
        var route = session.Authorize(actor, current, action);
        if (route.InputLabel is null && !string.IsNullOrEmpty(answer))
            throw new InteractionException("invalid_answer", "This choice accepts no answer.");
        if (route.InputLabel is not null && (string.IsNullOrEmpty(answer) || answer.Length > 240))
            throw new InteractionException("invalid_answer", "Supply an answer of 1 to 240 characters.");

        var receipt = session.Workflow.Step(route.Next).Routes.Count == 0 ? Guid.NewGuid().ToString("N") : null;
        var entry = new Entry(revision + 1, actor.UserId, requestId, action, answer, route.Next, clock.GetUtcNow(), receipt);
        Append(tx, id, entry);
        tx.Commit();
        return session.Snapshot(actor, entry);
    }

    private sealed record Entry(long Revision, string Actor, string? Request, string? Action, string? Answer,
        int Step, DateTimeOffset Occurred, string? Receipt);

    private sealed record Session(string Id, string Owner, RegisteredWorkflow Workflow, List<Entry> Entries)
    {
        public Entry Current => Entries[^1];

        public InteractionRoute Authorize(InteractionActor actor, Entry entry, string action)
        {
            var route = Workflow.Step(entry.Step).Routes.SingleOrDefault(r => r.Action == action)
                ?? throw new InteractionException("invalid_action", "Choose an action from the current step.");
            if (Owner != actor.UserId && route.Gate != ApprovalGate.Supervisor) throw Unavailable();
            if ((route.Gate != ApprovalGate.None && !actor.CanApprove) ||
                (route.Gate == ApprovalGate.Supervisor && !actor.CanSupervise))
                throw new InteractionException("approval_required", "This choice requires an authorised human reviewer.");
            return route;
        }

        public InteractionSnapshot Snapshot(InteractionActor actor, Entry entry)
        {
            var reviewer = actor.CanApprove && Workflow.Step(entry.Step).Routes.Any(r =>
                r.Gate == ApprovalGate.Human || r.Gate == ApprovalGate.Supervisor && actor.CanSupervise);
            var snapshot = Workflow.Snapshot(Id, entry.Revision, entry.Step, entry.Receipt, reviewer ? entry.Answer : null);
            if (actor.UserId == Owner) return snapshot;
            // A delegated reviewer sees only the current supervisor choices and no future graph.
            var allowed = Workflow.Step(entry.Step).Routes.Where(r => r.Gate == ApprovalGate.Supervisor)
                .Select(r => r.Action).ToHashSet(StringComparer.Ordinal);
            var choices = snapshot.Step.Choices.Where(c => allowed.Contains(c.Action)).ToArray();
            return snapshot with { Step = snapshot.Step with { Choices = choices, Preview = null } };
        }
    }

    private Session Load(SqliteTransaction tx, InteractionActor actor, string id)
    {
        Validate(actor);
        if (string.IsNullOrWhiteSpace(id)) throw Unavailable();
        using var cmd = tx.Connection!.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            SELECT i.owner, i.workflow, i.fingerprint, i.expires,
                   t.revision, t.actor, t.request, t.action, t.answer, t.step, t.occurred, t.receipt
            FROM bbq_interaction i JOIN bbq_transition t ON i.id = t.id
            WHERE i.id = $id AND i.scope = $scope AND (i.owner = $user OR $reviewer)
            ORDER BY t.revision
            """;
        cmd.Parameters.AddWithValue("$id", id);
        cmd.Parameters.AddWithValue("$scope", actor.Scope);
        cmd.Parameters.AddWithValue("$user", actor.UserId);
        cmd.Parameters.AddWithValue("$reviewer", actor.CanSupervise && actor.CanApprove);
        using var reader = cmd.ExecuteReader();
        if (!reader.Read()) throw Unavailable();
        var owner = reader.GetString(0);
        if (!workflows.TryGetValue(reader.GetString(1), out var workflow) || workflow.Fingerprint != reader.GetString(2))
            throw Unavailable();
        var expires = reader.GetInt64(3);
        var session = new Session(id, owner, workflow, []);
        do
        {
            session.Entries.Add(new(reader.GetInt64(4), reader.GetString(5), Optional(6), Optional(7),
                Optional(8), reader.GetInt32(9), DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(10)), Optional(11)));
        } while (reader.Read());

        if (actor.UserId != owner && !workflow.Step(session.Current.Step).Routes.Any(r => r.Gate == ApprovalGate.Supervisor)
            && !(session.Current.Actor == actor.UserId && session.Current.Receipt is not null))
            throw Unavailable();
        if (clock.GetUtcNow().ToUnixTimeMilliseconds() >= expires)
            throw new InteractionException("expired", "This interaction has expired.");
        return session;

        string? Optional(int column) => reader.IsDBNull(column) ? null : reader.GetString(column);
    }

    private static void Append(SqliteTransaction tx, string id, Entry entry)
    {
        using var cmd = tx.Connection!.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO bbq_transition(id, revision, actor, request, action, answer, step, occurred, receipt)
            VALUES ($id, $revision, $actor, $request, $action, $answer, $step, $occurred, $receipt)
            """;
        cmd.Parameters.AddWithValue("$id", id);
        cmd.Parameters.AddWithValue("$revision", entry.Revision);
        cmd.Parameters.AddWithValue("$actor", entry.Actor);
        cmd.Parameters.AddWithValue("$request", (object?)entry.Request ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$action", (object?)entry.Action ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$answer", (object?)entry.Answer ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$step", entry.Step);
        cmd.Parameters.AddWithValue("$occurred", entry.Occurred.ToUnixTimeMilliseconds());
        cmd.Parameters.AddWithValue("$receipt", (object?)entry.Receipt ?? DBNull.Value);
        cmd.ExecuteNonQuery();
    }

    private SqliteConnection Open()
    {
        var db = new SqliteConnection(connectionString);
        db.Open();
        return db;
    }

    private static void Validate(InteractionActor actor)
    {
        if (string.IsNullOrWhiteSpace(actor.Scope) || string.IsNullOrWhiteSpace(actor.UserId))
            throw new InteractionException("invalid_request", "The host must authenticate a user and scope.");
    }

    private static InteractionException Unavailable() => new("not_found", "Unknown interaction.");
}
