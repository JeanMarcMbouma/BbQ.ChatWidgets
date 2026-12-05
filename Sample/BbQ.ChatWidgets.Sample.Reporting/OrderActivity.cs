using System.Globalization;
using BbQ.ChatWidgets.Reporting;
using BbQ.ChatWidgets.Reporting.Live;
using Microsoft.Data.Sqlite;

sealed partial class LocalOrderDatabase
{
    private static void InitializeActivity(SqliteConnection db, SqliteTransaction tx)
    {
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS activity_epoch(id INTEGER PRIMARY KEY CHECK(id=1), epoch TEXT NOT NULL);
            INSERT OR IGNORE INTO activity_epoch VALUES(1, lower(hex(randomblob(16))));
            CREATE TABLE IF NOT EXISTS activity(seq INTEGER PRIMARY KEY AUTOINCREMENT, tenant TEXT NOT NULL,
                owner TEXT NOT NULL, order_id INTEGER NOT NULL, instant TEXT NOT NULL, label TEXT NOT NULL);
            CREATE INDEX IF NOT EXISTS activity_scope ON activity(tenant, owner, seq);
            CREATE TABLE IF NOT EXISTS activity_floor(tenant TEXT NOT NULL, owner TEXT NOT NULL, seq INTEGER NOT NULL,
                PRIMARY KEY(tenant, owner));
            CREATE TRIGGER IF NOT EXISTS activity_pruned AFTER DELETE ON activity BEGIN
              INSERT INTO activity_floor VALUES(old.tenant,old.owner,old.seq)
                ON CONFLICT(tenant,owner) DO UPDATE SET seq=max(seq,excluded.seq);
            END;
            """;
        cmd.ExecuteNonQuery();
    }

    public long? Ship(ReportScope scope)
    {
        using var db = Open(true);
        using var tx = db.BeginTransaction();
        using var cmd = Command(db, tx, scope);
        cmd.CommandText = """
            UPDATE orders SET status='Shipped' WHERE id=(
                SELECT id FROM orders WHERE tenant=$tenant AND owner=$owner AND status='Open' ORDER BY id LIMIT 1)
            RETURNING id
            """;
        if (cmd.ExecuteScalar() is not long id) return null;
        Append(db, tx, scope, id, "Shipped");
        tx.Commit();
        return id;
    }

    private static SqliteCommand Command(SqliteConnection db, SqliteTransaction tx, ReportScope scope)
    {
        var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.Parameters.AddWithValue("$tenant", scope.Tenant);
        cmd.Parameters.AddWithValue("$owner", scope.User);
        return cmd;
    }

    private static void Append(SqliteConnection db, SqliteTransaction tx, ReportScope scope, long id, string status)
    {
        using var cmd = Command(db, tx, scope);
        cmd.CommandText = """
            INSERT INTO activity(tenant,owner,order_id,instant,label)
            VALUES($tenant,$owner,$id,$instant,$label);
            DELETE FROM activity WHERE tenant=$tenant AND owner=$owner AND seq <= (
                SELECT seq FROM activity WHERE tenant=$tenant AND owner=$owner ORDER BY seq DESC LIMIT 1 OFFSET 256);
            """;
        cmd.Parameters.AddWithValue("$id", id);
        cmd.Parameters.AddWithValue("$instant", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$label", $"Order {id}: {status}");
        cmd.ExecuteNonQuery();
    }

    public async ValueTask<ActivityWindow> ReadAsync(ReportScope scope, ActivityPosition? after, int limit, CancellationToken ct)
    {
        using var db = Open();
        using var tx = db.BeginTransaction(deferred: true);
        using var cmd = Command(db, tx, scope);
        cmd.CommandText = "SELECT epoch FROM activity_epoch WHERE id=1";
        var epoch = (string)(await cmd.ExecuteScalarAsync(ct))!;
        cmd.CommandText = "SELECT seq FROM activity_floor WHERE tenant=$tenant AND owner=$owner";
        var floor = await cmd.ExecuteScalarAsync(ct) as long? ?? 0;
        var reset = after is not null && (after.Epoch != epoch || after.Sequence < floor);
        var snapshot = after is null || reset;
        cmd.CommandText = "SELECT seq,order_id,instant,label FROM activity WHERE tenant=$tenant AND owner=$owner AND seq>$after ORDER BY seq "
            + (snapshot ? "DESC" : "ASC") + " LIMIT $limit";
        cmd.Parameters.AddWithValue("$after", snapshot ? floor : after!.Sequence);
        cmd.Parameters.AddWithValue("$limit", limit);
        List<ReportingActivity> events = [];
        using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            events.Add(new(reader.GetInt64(0), "orders", reader.GetInt64(1).ToString(CultureInfo.InvariantCulture),
                reader.GetString(2), reader.GetString(3)));
        if (snapshot) events.Reverse();
        var next = events.Count > 0 ? events[^1].Sequence : snapshot ? floor : after!.Sequence;
        return new(new(epoch, next), events, reset);
    }
}
