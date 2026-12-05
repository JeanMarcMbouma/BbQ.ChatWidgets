using System.Globalization;
using BbQ.ChatWidgets.Reporting;
using BbQ.ChatWidgets.Reporting.Live;
using Microsoft.Data.Sqlite;

sealed partial class LocalOrderDatabase(string path) : IReportingActivitySource
{
    public SqliteConnection Open(bool writable = false)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder {
            DataSource = path, Mode = writable ? SqliteOpenMode.ReadWriteCreate : SqliteOpenMode.ReadOnly
        }.ToString());
        connection.Open();
        return connection;
    }

    public void Initialize()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var db = Open(true);
        using var tx = db.BeginTransaction();
        using var command = db.CreateCommand();
        command.Transaction = tx;
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS orders(id INTEGER PRIMARY KEY, tenant TEXT NOT NULL, owner TEXT NOT NULL,
                day TEXT NOT NULL, status TEXT NOT NULL);
            CREATE INDEX IF NOT EXISTS scope_date ON orders(tenant,owner,day);
            """;
        command.ExecuteNonQuery();
        command.CommandText = "SELECT COUNT(*) FROM orders";
        if ((long)command.ExecuteScalar()! == 0)
        {
            command.CommandText = """
                WITH RECURSIVE n(i) AS (VALUES(1) UNION ALL SELECT i+1 FROM n WHERE i<125)
                INSERT INTO orders(tenant,owner,day,status)
                SELECT tenant,owner,'2026-11-14',CASE WHEN i%2=0 THEN 'Open' ELSE owner||'-'||tenant END
                FROM n CROSS JOIN (SELECT 'north' tenant,'demo' owner UNION ALL SELECT 'north','colleague' UNION ALL SELECT 'south','demo')
                """;
            command.ExecuteNonQuery();
        }
        InitializeActivity(db, tx);
        tx.Commit();
    }

    public long Insert(ReportScope scope)
    {
        using var db = Open(true);
        using var tx = db.BeginTransaction();
        using var command = db.CreateCommand();
        command.Transaction = tx;
        command.CommandText = "INSERT INTO orders(tenant,owner,day,status) VALUES ($tenant,$owner,'2026-11-14','Open') RETURNING id";
        command.Parameters.AddWithValue("$tenant", scope.Tenant);
        command.Parameters.AddWithValue("$owner", scope.User);
        var id = (long)command.ExecuteScalar()!;
        Append(db, tx, scope, id, "Opened");
        tx.Commit();
        return id;
    }
}

sealed class LocalOrders(LocalOrderDatabase database) : ILiveGridDataset, ILiveInputDataset
{
    public string DatasetId => "orders";
    private const string Where = " FROM orders WHERE tenant=$tenant AND owner=$owner AND day BETWEEN $from AND $to";
    private static readonly ReportDataset Dataset = new("orders", "Local orders", [new("count","Orders")],
        [new("status","Status"), new("order","Order register", [new("label","Status"),new("value","Order number")],
            new(["label"], ["label","value"], ["label"]))])
        { Inputs = [new("status","Status",ReportInputRole.Filter,ReportInputType.Text)] };
    private static readonly ReportQuery Query = new("orders","count","status",new(2026,11,1),new(2026,11,30));
    private static readonly SavedReport Dashboard = new("local-orders",new("Local order monitor","dashboard",
        [new("Orders by status","bar",Query),new("Order register","grid",Query with { GroupBy = "order" })]));

    public ValueTask<ReportDataset?> GetDatasetAsync(ReportScope scope, CancellationToken cancellation) =>
        ValueTask.FromResult<ReportDataset?>(Dataset);
    public ValueTask<IReadOnlyList<SavedReport>> GetPresetsAsync(ReportScope scope, CancellationToken cancellation) =>
        ValueTask.FromResult<IReadOnlyList<SavedReport>>([Dashboard]);

    private static SqliteCommand Scoped(SqliteConnection db, ReportScope scope, DateOnly from, DateOnly to)
    {
        var command = db.CreateCommand();
        command.Parameters.AddWithValue("$tenant", scope.Tenant);
        command.Parameters.AddWithValue("$owner", scope.User);
        command.Parameters.AddWithValue("$from", from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$to", to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        return command;
    }

    private static string Conditions(SqliteCommand command, ReportQuery query)
    {
        if (query.Inputs?.FirstOrDefault(x => x.Id == "status")?.Value.Text is not { } value) return Where;
        command.Parameters.AddWithValue("$status", value);
        return Where + " AND status=$status";
    }

    public async ValueTask<IReadOnlyList<ReportRow>> RunAsync(ReportScope scope, ReportQuery query, int limit, CancellationToken cancellation)
    {
        using var db = database.Open();
        using var command = Scoped(db,scope,query.From,query.To);
        var where = Conditions(command,query);
        command.CommandText = query.GroupBy switch {
            "order" => "SELECT status,id" + where + " ORDER BY id LIMIT $limit",
            "status" => "SELECT status,count(*)" + where + " GROUP BY status ORDER BY status LIMIT $limit",
            null => "SELECT 'All',count(*)" + where + " HAVING count(*)>0 LIMIT $limit",
            _ => throw new InvalidOperationException("Unknown grouping.")
        };
        command.Parameters.AddWithValue("$limit",limit);
        List<ReportRow> rows = [];
        using var reader = await command.ExecuteReaderAsync(cancellation);
        while (await reader.ReadAsync(cancellation)) rows.Add(new(reader.GetString(0),reader.GetInt64(1)));
        return rows;
    }

    public async ValueTask<ReportGridPage> GetPageAsync(ReportScope scope, ReportGridPageRequest request, CancellationToken cancellation)
    {
        using var db = database.Open();
        using var tx = db.BeginTransaction(deferred:true);
        using var command = Scoped(db,scope,request.Query.From,request.Query.To);
        command.Transaction = tx;
        var where = Conditions(command,request.Query);
        if (request.Search is { Length: >0 } search)
        {
            where += " AND instr(lower(status),lower($search))>0";
            command.Parameters.AddWithValue("$search",search);
        }
        if (request.Filters?.FirstOrDefault() is { } filter)
        {
            where += " AND status=$filter";
            command.Parameters.AddWithValue("$filter",filter.Value);
        }
        command.CommandText = "SELECT count(*)" + where;
        var total = checked((int)(long)(await command.ExecuteScalarAsync(cancellation))!);
        var sort = request.SortField switch { "label" => "status", null or "value" => "id", _ => throw new InvalidOperationException("Unknown sort.") };
        command.CommandText = "SELECT id,status" + where + " ORDER BY " + sort + (request.Descending ? " DESC" : " ASC") + ",id LIMIT $limit OFFSET $offset";
        command.Parameters.AddWithValue("$limit",request.Limit);
        command.Parameters.AddWithValue("$offset",request.Offset);
        List<ReportGridRow> rows = [];
        using var reader = await command.ExecuteReaderAsync(cancellation);
        while (await reader.ReadAsync(cancellation))
        {
            var id = reader.GetInt64(0);
            rows.Add(new(id.ToString(CultureInfo.InvariantCulture),new(reader.GetString(1),id)));
        }
        return new(total,rows);
    }

    public async ValueTask<IReadOnlyList<ReportInputOption>> GetInputOptionsAsync(ReportScope scope, ReportInputOptionsRequest request,
        int limit,CancellationToken cancellation)
    {
        using var db = database.Open();
        using var command = Scoped(db,scope,request.From,request.To);
        command.CommandText = "SELECT DISTINCT status" + Where + " ORDER BY status LIMIT $limit";
        command.Parameters.AddWithValue("$limit",limit);
        List<ReportInputOption> options = [];
        using var reader = await command.ExecuteReaderAsync(cancellation);
        while (await reader.ReadAsync(cancellation))
            options.Add(new(ReportInputValue.FromText(reader.GetString(0)),reader.GetString(0)));
        return options;
    }
}
