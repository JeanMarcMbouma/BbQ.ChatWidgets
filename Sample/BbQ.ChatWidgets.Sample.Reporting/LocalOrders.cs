using System.Globalization;
using System.Text.Json;
using BbQ.ChatWidgets.Reporting;
using BbQ.ChatWidgets.Reporting.Live;
using Microsoft.Data.Sqlite;

sealed partial class LocalOrderDatabase(string path, bool fulfillment = false) : IReportingActivitySource
{
    public bool Fulfillment => fulfillment;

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
            if (fulfillment)
                command.CommandText = """
                    WITH RECURSIVE n(i) AS (VALUES(0) UNION ALL SELECT i+1 FROM n WHERE i<9999)
                    INSERT INTO orders(tenant,owner,day,status)
                    SELECT tenant,owner,date('2026-11-08','+'||(CASE WHEN i%28<3 THEN 0 WHEN i%28<7 THEN 1 WHEN i%28<13 THEN 2 WHEN i%28<15 THEN 3 WHEN i%28<20 THEN 4 WHEN i%28<25 THEN 5 ELSE 6 END)||' days'),
                        CASE WHEN i%11 < (3 + i%3) THEN 'Open' ELSE 'Shipped' END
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

    private const string Warehouse = "CASE (id / 3) % 3 WHEN 0 THEN 'Bristol' WHEN 1 THEN 'Leeds' ELSE 'Manchester' END";
    private const string Shift = "CASE (id / 9) % 2 WHEN 0 THEN 'Early' ELSE 'Late' END";
    private static readonly ReportField Register = Dataset.Dimensions[1] with
    {
        Columns = [new("value","Order number"),new("label","Status"),new("warehouse","Warehouse"),new("shift","Shift"),new("day","Booked")]
    };
    private static readonly ReportDataset FulfillmentDataset = Dataset with
    {
        Label = "Fulfillment operations",
        Metrics = [new("count","Order count"), new("open","Open orders"), new("shipped","Shipped orders"), new("overdue","Overdue open orders")],
        Dimensions = [Dataset.Dimensions[0], Register, new("warehouse","Warehouse"), new("day","Booking date") { DateField = "label" }],
        Inputs = [.. Dataset.Inputs!, new("warehouse","Warehouse",ReportInputRole.Filter,ReportInputType.Text),new("shift","Shift",ReportInputRole.Filter,ReportInputType.Text)]
    };
    private static readonly SavedReport FulfillmentDashboard = new("fulfillment", new("Fulfillment overview","dashboard",
        [
            new("Open orders","metric",Query with { Metric = "open", GroupBy = null }),
            new("Shipped orders","metric",Query with { Metric = "shipped", GroupBy = null }),
            new("Overdue orders","metric",Query with { Metric = "overdue", GroupBy = null }),
            new("Shipped by booking date","line",Query with { Metric = "shipped", GroupBy = "day" }),
            new("Backlog by warehouse","bar",Query with { Metric = "open", GroupBy = "warehouse" }),
            new("Order register","grid",Query with { GroupBy = "order" })
        ]) { Filters = [new("warehouse"),new("shift"),new("status")] });

    public ValueTask<ReportDataset?> GetDatasetAsync(ReportScope scope, CancellationToken cancellation) =>
        ValueTask.FromResult<ReportDataset?>(database.Fulfillment ? FulfillmentDataset : Dataset);
    public ValueTask<IReadOnlyList<SavedReport>> GetPresetsAsync(ReportScope scope, CancellationToken cancellation) =>
        ValueTask.FromResult<IReadOnlyList<SavedReport>>(database.Fulfillment ? [FulfillmentDashboard, Dashboard] : [Dashboard]);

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
        var where = Where;
        foreach (var input in query.Inputs ?? [])
        {
            if (input.Value.Text is not { } value) continue;
            if (input.Id == "status") { where += " AND status=$status"; command.Parameters.AddWithValue("$status", value); }
            if (input.Id == "shift") { where += " AND " + Shift + "=$shift"; command.Parameters.AddWithValue("$shift", value); }
            if (input.Id == "warehouse") { where += " AND " + Warehouse + "=$warehouse"; command.Parameters.AddWithValue("$warehouse", value); }
        }
        return where + (query.Metric switch
        {
            "open" => " AND status='Open'",
            "shipped" => " AND status='Shipped'",
            "overdue" => " AND status='Open' AND day < '2026-11-12'",
            "count" => "",
            _ => throw new InvalidOperationException("Unknown metric.")
        });
    }

    public async ValueTask<IReadOnlyList<ReportRow>> RunAsync(ReportScope scope, ReportQuery query, int limit, CancellationToken cancellation)
    {
        using var db = database.Open();
        using var command = Scoped(db,scope,query.From,query.To);
        var where = Conditions(command,query);
        command.CommandText = query.GroupBy switch {
            "order" => "SELECT status,id" + where + " ORDER BY id LIMIT $limit",
            "day" => "SELECT day,count(*)" + where + " GROUP BY day ORDER BY day LIMIT $limit",
            "warehouse" => "SELECT " + Warehouse + ",count(*)" + where + " GROUP BY 1 ORDER BY 1 LIMIT $limit",
            "status" => "SELECT status,count(*)" + where + " GROUP BY status ORDER BY status LIMIT $limit",
            null => "SELECT 'All',count(*)" + where + (database.Fulfillment ? "" : " HAVING count(*)>0") + " LIMIT $limit",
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
        command.CommandText = "SELECT id,status," + Warehouse + "," + Shift + ",day" + where + " ORDER BY " + sort + (request.Descending ? " DESC" : " ASC") + ",id LIMIT $limit OFFSET $offset";
        command.Parameters.AddWithValue("$limit",request.Limit);
        command.Parameters.AddWithValue("$offset",request.Offset);
        List<ReportGridRow> rows = [];
        using var reader = await command.ExecuteReaderAsync(cancellation);
        while (await reader.ReadAsync(cancellation))
        {
            var id = reader.GetInt64(0);
            Dictionary<string, JsonElement>? fields = database.Fulfillment ? new()
            {
                ["warehouse"] = JsonSerializer.SerializeToElement(reader.GetString(2)),
                ["shift"] = JsonSerializer.SerializeToElement(reader.GetString(3)),
                ["day"] = JsonSerializer.SerializeToElement(reader.GetString(4))
            } : null;
            rows.Add(new(id.ToString(CultureInfo.InvariantCulture),new(reader.GetString(1),id,fields)));
        }
        return new(total,rows);
    }

    public async ValueTask<IReadOnlyList<ReportInputOption>> GetInputOptionsAsync(ReportScope scope, ReportInputOptionsRequest request,
        int limit,CancellationToken cancellation)
    {
        using var db = database.Open();
        using var command = Scoped(db,scope,request.From,request.To);
        command.CommandText = "SELECT DISTINCT " + (request.Input switch { "warehouse" => Warehouse, "shift" => Shift, _ => "status" }) + Where + " ORDER BY 1 LIMIT $limit";
        command.Parameters.AddWithValue("$limit",limit);
        List<ReportInputOption> options = [];
        using var reader = await command.ExecuteReaderAsync(cancellation);
        while (await reader.ReadAsync(cancellation))
            options.Add(new(ReportInputValue.FromText(reader.GetString(0)),reader.GetString(0)));
        return options;
    }
}
