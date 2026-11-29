using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Anoa.Connectors;
using Microsoft.Data.Sqlite;

namespace Anoa.Core.Storage;

/// <summary>Thin data access over SQLite. One instance per process; connections are opened per call.</summary>
public sealed partial class AnoaDatabase
{
    private readonly string _connectionString;

    /// <summary>The unit column's value for the main router: the one ROUTER_URL points to. Satellites use their MAC.</summary>
    public const string MainUnit = "";

    /// <summary>The database file, or null for an in-memory database.</summary>
    public string? FilePath { get; }

    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(), new IpAddressConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public AnoaDatabase(string path)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        _connectionString = new SqliteConnectionStringBuilder { DataSource = path, Pooling = true }.ToString();
        FilePath = Path.GetFullPath(path);
    }

    /// <summary>For tests: a named in-memory database that lives while <paramref name="keepAlive"/> is open.</summary>
    public static AnoaDatabase InMemory(string name, out SqliteConnection keepAlive)
    {
        var cs = new SqliteConnectionStringBuilder { DataSource = name, Mode = SqliteOpenMode.Memory, Cache = SqliteCacheMode.Shared }.ToString();
        keepAlive = new SqliteConnection(cs);
        keepAlive.Open();
        return new AnoaDatabase(cs, inMemory: true);
    }

    private AnoaDatabase(string connectionString, bool inMemory) => _connectionString = connectionString;

    internal SqliteConnection Open()
    {
        var c = new SqliteConnection(_connectionString);
        c.Open();
        using var pragma = c.CreateCommand();
        pragma.CommandText = "PRAGMA foreign_keys = ON; PRAGMA busy_timeout = 5000;";
        pragma.ExecuteNonQuery();
        return c;
    }

    public void Migrate()
    {
        using var c = Open();
        Exec(c, "PRAGMA journal_mode = WAL;");
        Exec(c, Schema.V1);
        Exec(c, Schema.V2);
        Exec(c, Schema.V3);
        var version = Scalar<long?>(c, "SELECT MAX(version) FROM schema_version") ?? 0;
        if (version < Schema.Version)
        {
            using var tx = c.BeginTransaction();
            if (version < 4) Exec(c, Schema.V4);
            Exec(c, "INSERT INTO schema_version (version) VALUES ($v)", ("$v", Schema.Version));
            tx.Commit();
        }
    }

    // ---- settings ----

    public string? GetSetting(string key)
    {
        using var c = Open();
        return Scalar<string>(c, "SELECT value FROM setting WHERE key = $k", ("$k", key));
    }

    public void SetSetting(string key, string? value)
    {
        using var c = Open();
        if (value == null) Exec(c, "DELETE FROM setting WHERE key = $k", ("$k", key));
        else Exec(c, "INSERT INTO setting (key, value) VALUES ($k, $v) ON CONFLICT (key) DO UPDATE SET value = excluded.value",
            ("$k", key), ("$v", value));
    }

    // ---- polls ----

    public long StartPoll(DateTimeOffset at, string mode, IEnumerable<string> jobs)
    {
        using var c = Open();
        return Scalar<long>(c, "INSERT INTO poll (started_at, mode, jobs, outcome) VALUES ($t, $m, $j, 'running') RETURNING id",
            ("$t", Ms(at)), ("$m", mode), ("$j", string.Join(',', jobs)));
    }

    public void FinishPoll(long pollId, DateTimeOffset at, string outcome, string? error)
    {
        using var c = Open();
        Exec(c, "UPDATE poll SET finished_at = $t, outcome = $o, error = $e WHERE id = $id",
            ("$t", Ms(at)), ("$o", outcome), ("$e", error), ("$id", pollId));
    }

    public IReadOnlyList<PollRecord> RecentPolls(int limit)
    {
        using var c = Open();
        using var cmd = Cmd(c, "SELECT id, started_at, finished_at, mode, jobs, outcome, error FROM poll ORDER BY id DESC LIMIT $n", ("$n", limit));
        using var r = cmd.ExecuteReader();
        var list = new List<PollRecord>();
        while (r.Read())
            list.Add(new PollRecord(r.GetInt64(0), FromMs(r.GetInt64(1)), r.IsDBNull(2) ? null : FromMs(r.GetInt64(2)),
                r.GetString(3), r.GetString(4).Split(',', StringSplitOptions.RemoveEmptyEntries), r.GetString(5), r.IsDBNull(6) ? null : r.GetString(6)));
        return list;
    }

    // ---- writes from a poll ----

    public void SaveClients(long pollId, DateTimeOffset at, IReadOnlyList<ClientSample> clients)
    {
        using var c = Open();
        using var tx = c.BeginTransaction();
        foreach (var s in clients)
        {
            Exec(c, """
                INSERT INTO client_sample (poll_id, ts, mac, name, address, band, signal, phy_rate, node_id, extra)
                VALUES ($p, $t, $mac, $name, $addr, $band, $sig, $rate, $node, $extra)
                """,
                ("$p", pollId), ("$t", Ms(at)), ("$mac", s.Mac), ("$name", s.Name), ("$addr", s.Address?.ToString()),
                ("$band", s.Band.ToString()), ("$sig", s.Signal), ("$rate", s.PhyRateMbps), ("$node", s.NodeId), ("$extra", Extra(s.Extra)));
            Exec(c, """
                INSERT INTO device (mac, first_seen, last_seen, name, address) VALUES ($mac, $t, $t, $name, $addr)
                ON CONFLICT (mac) DO UPDATE SET
                    last_seen = MAX(last_seen, excluded.last_seen),
                    name = COALESCE(excluded.name, device.name),
                    address = COALESCE(excluded.address, device.address)
                """,
                ("$mac", s.Mac), ("$t", Ms(at)), ("$name", s.Name), ("$addr", s.Address?.ToString()));
        }
        tx.Commit();
    }

    public void SaveMeshNodes(long pollId, DateTimeOffset at, IReadOnlyList<MeshNode> nodes)
    {
        using var c = Open();
        using var tx = c.BeginTransaction();
        foreach (var n in nodes)
            Exec(c, """
                INSERT INTO mesh_node_sample (poll_id, ts, node_id, name, mac, address, role, parent_id, backhaul, extra)
                VALUES ($p, $t, $id, $name, $mac, $addr, $role, $parent, $bh, $extra)
                """,
                ("$p", pollId), ("$t", Ms(at)), ("$id", n.Id), ("$name", n.Name), ("$mac", n.Mac), ("$addr", n.Address?.ToString()),
                ("$role", n.Role.ToString()), ("$parent", n.ParentId), ("$bh", n.BackhaulBand.ToString()), ("$extra", Extra(n.Extra)));
        tx.Commit();
    }

    /// <param name="unit">The satellite's MAC, or "" for the main router.</param>
    public void SaveCounters(long pollId, DateTimeOffset at, IReadOnlyList<InterfaceCounters> counters, string unit = MainUnit)
    {
        using var c = Open();
        using var tx = c.BeginTransaction();
        foreach (var k in counters)
            Exec(c, """
                INSERT INTO counter_sample (poll_id, ts, unit, interface, band, tx_packets, tx_errors, rx_packets, rx_errors, tx_bytes, rx_bytes)
                VALUES ($p, $t, $u, $if, $band, $txp, $txe, $rxp, $rxe, $txb, $rxb)
                """,
                ("$p", pollId), ("$u", unit), ("$t", Ms(at)), ("$if", k.Interface), ("$band", k.Band.ToString()),
                ("$txp", k.TxPackets), ("$txe", k.TxErrors), ("$rxp", k.RxPackets), ("$rxe", k.RxErrors), ("$txb", k.TxBytes), ("$rxb", k.RxBytes));
        tx.Commit();
    }

    /// <summary>Stores a snapshot if it differs from the latest one of its kind; otherwise extends that one's last_seen.</summary>
    /// <returns>True when a new snapshot row was written (the value changed).</returns>
    public bool SaveSnapshot<T>(string kind, DateTimeOffset at, T value)
    {
        var json = JsonSerializer.Serialize(value, Json);
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
        using var c = Open();
        using var tx = c.BeginTransaction();
        using var cmd = Cmd(c, "SELECT id, hash FROM snapshot WHERE kind = $k ORDER BY first_seen DESC, id DESC LIMIT 1", ("$k", kind));
        long? lastId = null; string? lastHash = null;
        using (var r = cmd.ExecuteReader())
            if (r.Read()) { lastId = r.GetInt64(0); lastHash = r.GetString(1); }

        bool changed = lastHash != hash;
        if (changed)
            Exec(c, "INSERT INTO snapshot (kind, first_seen, last_seen, hash, json) VALUES ($k, $t, $t, $h, $j)",
                ("$k", kind), ("$t", Ms(at)), ("$h", hash), ("$j", json));
        else
            Exec(c, "UPDATE snapshot SET last_seen = $t WHERE id = $id", ("$t", Ms(at)), ("$id", lastId));
        tx.Commit();
        return changed;
    }

    public T? LatestSnapshot<T>(string kind, out DateTimeOffset? lastSeen)
    {
        using var c = Open();
        using var cmd = Cmd(c, "SELECT json, last_seen FROM snapshot WHERE kind = $k ORDER BY first_seen DESC, id DESC LIMIT 1", ("$k", kind));
        using var r = cmd.ExecuteReader();
        if (!r.Read()) { lastSeen = null; return default; }
        lastSeen = FromMs(r.GetInt64(1));
        return JsonSerializer.Deserialize<T>(r.GetString(0), Json);
    }

    public int CountSnapshots(string kind)
    {
        using var c = Open();
        return (int)Scalar<long>(c, "SELECT COUNT(*) FROM snapshot WHERE kind = $k", ("$k", kind));
    }

    public DateTimeOffset? NewestLogTimestamp(string unit = MainUnit)
    {
        using var c = Open();
        var ms = Scalar<long?>(c, "SELECT MAX(ts) FROM log_entry WHERE unit = $u", ("$u", unit));
        return ms is { } v ? FromMs(v) : null;
    }

    /// <summary>Inserts log entries, skipping ones already stored. Identical lines in the same second are kept apart by a sequence number.</summary>
    /// <returns>Number of new entries.</returns>
    /// <param name="unit">The satellite's MAC, or "" for the main router.</param>
    public int SaveLogs(IReadOnlyList<LogEntry> entries, string unit = MainUnit)
    {
        using var c = Open();
        using var tx = c.BeginTransaction();
        var seqs = new Dictionary<(long, string, string), int>();
        int added = 0;
        // Oldest first, so sequence numbers are stable between polls.
        foreach (var e in entries.Reverse())
        {
            var key = (Ms(e.Timestamp), e.Category, e.Message);
            var seq = seqs[key] = seqs.GetValueOrDefault(key) + 1;
            added += Exec(c, """
                INSERT OR IGNORE INTO log_entry (unit, ts, category, severity, message, seq) VALUES ($u, $t, $c, $s, $m, $q)
                """, ("$u", unit), ("$t", key.Item1), ("$c", e.Category), ("$s", e.Severity.ToString()), ("$m", e.Message), ("$q", seq));
        }
        tx.Commit();
        return added;
    }

    // ---- reads used by tests and the API (more come with the API milestone) ----

    public IReadOnlyList<DeviceRecord> Devices()
    {
        using var c = Open();
        using var cmd = Cmd(c, "SELECT mac, first_seen, last_seen, name, address, nickname FROM device ORDER BY last_seen DESC");
        using var r = cmd.ExecuteReader();
        var list = new List<DeviceRecord>();
        while (r.Read())
            list.Add(new DeviceRecord(r.GetString(0), FromMs(r.GetInt64(1)), FromMs(r.GetInt64(2)),
                r.IsDBNull(3) ? null : r.GetString(3), r.IsDBNull(4) ? null : r.GetString(4), r.IsDBNull(5) ? null : r.GetString(5)));
        return list;
    }

    public long Count(string table)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(table, "^[a-z_]+$")) throw new ArgumentException("Bad table name.", nameof(table));
        using var c = Open();
        return Scalar<long>(c, $"SELECT COUNT(*) FROM {table}");
    }

    // ---- helpers ----

    internal static long Ms(DateTimeOffset t) => t.ToUnixTimeMilliseconds();
    internal static DateTimeOffset FromMs(long ms) => DateTimeOffset.FromUnixTimeMilliseconds(ms);

    private static string? Extra(IReadOnlyList<NamedValue> extra) =>
        extra.Count == 0 ? null : JsonSerializer.Serialize(extra, Json);

    private static SqliteCommand Cmd(SqliteConnection c, string sql, params (string Name, object? Value)[] args)
    {
        var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (n, v) in args) cmd.Parameters.AddWithValue(n, v ?? DBNull.Value);
        return cmd;
    }

    private static int Exec(SqliteConnection c, string sql, params (string Name, object? Value)[] args)
    {
        using var cmd = Cmd(c, sql, args);
        return cmd.ExecuteNonQuery();
    }

    private static T? Scalar<T>(SqliteConnection c, string sql, params (string Name, object? Value)[] args)
    {
        using var cmd = Cmd(c, sql, args);
        var v = cmd.ExecuteScalar();
        if (v is null or DBNull) return default;
        var target = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
        return (T)Convert.ChangeType(v, target, CultureInfo.InvariantCulture);
    }
}

public sealed record PollRecord(long Id, DateTimeOffset StartedAt, DateTimeOffset? FinishedAt, string Mode,
    IReadOnlyList<string> Jobs, string Outcome, string? Error);

public sealed record DeviceRecord(string Mac, DateTimeOffset FirstSeen, DateTimeOffset LastSeen, string? Name, string? Address, string? Nickname);

/// <summary>Serializes <see cref="System.Net.IPAddress"/> as a string (the default serializer throws on ScopeId).</summary>
public sealed class IpAddressConverter : JsonConverter<System.Net.IPAddress>
{
    public override System.Net.IPAddress? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.GetString() is { } s && System.Net.IPAddress.TryParse(s, out var ip) ? ip : null;

    public override void Write(Utf8JsonWriter writer, System.Net.IPAddress value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString());
}
