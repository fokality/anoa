using System.Text.Json;
using Anoa.Connectors;
using Microsoft.Data.Sqlite;

namespace Anoa.Core.Storage;

/// <summary>Read queries for the API.</summary>
public sealed partial class AnoaDatabase
{
    /// <summary>The newest successful poll that collected clients, or null.</summary>
    public (long Id, DateTimeOffset At)? LatestClientPoll()
    {
        using var c = Open();
        using var cmd = Cmd(c, "SELECT poll_id, MAX(ts) FROM client_sample WHERE poll_id = (SELECT MAX(poll_id) FROM client_sample)");
        using var r = cmd.ExecuteReader();
        return r.Read() && !r.IsDBNull(0) ? (r.GetInt64(0), FromMs(r.GetInt64(1))) : null;
    }

    /// <summary>The clients in one poll. A name or address the poll left out comes from the device table.</summary>
    public IReadOnlyList<StoredClient> ClientsInPoll(long pollId)
    {
        using var c = Open();
        using var cmd = Cmd(c, """
            SELECT s.ts, s.mac, COALESCE(s.name, d.name), COALESCE(s.address, d.address), s.band, s.signal, s.phy_rate, s.node_id, s.extra,
                   d.first_seen, d.last_seen, d.nickname
            FROM client_sample s JOIN device d ON d.mac = s.mac
            WHERE s.poll_id = $p
            """, ("$p", pollId));
        return ReadClients(cmd);
    }

    public IReadOnlyList<MeshNode> MeshNodesInLatestPoll(out DateTimeOffset? at)
    {
        using var c = Open();
        using var cmd = Cmd(c, """
            SELECT ts, node_id, name, mac, address, role, parent_id, backhaul, extra FROM mesh_node_sample
            WHERE poll_id = (SELECT MAX(poll_id) FROM mesh_node_sample) ORDER BY rowid
            """);
        using var r = cmd.ExecuteReader();
        var list = new List<MeshNode>();
        at = null;
        while (r.Read())
        {
            at = FromMs(r.GetInt64(0));
            list.Add(new MeshNode(r.GetString(1), Str(r, 2), Str(r, 3),
                System.Net.IPAddress.TryParse(Str(r, 4), out var ip) ? ip : null,
                Enum.Parse<MeshRole>(r.GetString(5)), Str(r, 6), Enum.Parse<Band>(r.GetString(7)), ExtraOf(Str(r, 8))));
        }
        return list;
    }

    public DeviceRecord? Device(string mac)
    {
        using var c = Open();
        using var cmd = Cmd(c, "SELECT mac, first_seen, last_seen, name, address, nickname FROM device WHERE mac = $m", ("$m", mac));
        using var r = cmd.ExecuteReader();
        return r.Read() ? new DeviceRecord(r.GetString(0), FromMs(r.GetInt64(1)), FromMs(r.GetInt64(2)), Str(r, 3), Str(r, 4), Str(r, 5)) : null;
    }

    public bool SetNickname(string mac, string? nickname)
    {
        using var c = Open();
        return Exec(c, "UPDATE device SET nickname = $n WHERE mac = $m",
            ("$n", string.IsNullOrWhiteSpace(nickname) ? null : nickname.Trim()), ("$m", mac)) > 0;
    }

    /// <summary>
    /// Names a device that may only have been seen in the logs: adds it, first and last seen at
    /// <paramref name="seen"/>, when it isn't known yet.
    /// </summary>
    public void NameDevice(string mac, string nickname, DateTimeOffset seen)
    {
        using var c = Open();
        Exec(c, """
            INSERT INTO device (mac, first_seen, last_seen, nickname) VALUES ($m, $t, $t, $n)
            ON CONFLICT (mac) DO UPDATE SET nickname = excluded.nickname
            """, ("$m", mac), ("$t", Ms(seen)), ("$n", nickname.Trim()));
    }

    /// <summary>Which device held which IPv4 address, and when, from the raw client samples.</summary>
    public IReadOnlyList<Logs.AddressLease> AddressLeases()
    {
        using var c = Open();
        using var cmd = Cmd(c, """
            SELECT address, mac, MIN(ts), MAX(ts) FROM client_sample
            WHERE address IS NOT NULL AND address <> '' GROUP BY address, mac
            """);
        using var r = cmd.ExecuteReader();
        var list = new List<Logs.AddressLease>();
        while (r.Read()) list.Add(new Logs.AddressLease(r.GetString(0), r.GetString(1), FromMs(r.GetInt64(2)), FromMs(r.GetInt64(3))));
        return list;
    }

    /// <summary>Samples of one client since <paramref name="from"/>, oldest first.</summary>
    public IReadOnlyList<StoredClient> ClientHistory(string mac, DateTimeOffset from)
    {
        using var c = Open();
        using var cmd = Cmd(c, """
            SELECT s.ts, s.mac, s.name, s.address, s.band, s.signal, s.phy_rate, s.node_id, s.extra,
                   d.first_seen, d.last_seen, d.nickname
            FROM client_sample s JOIN device d ON d.mac = s.mac
            WHERE s.mac = $m AND s.ts >= $f ORDER BY s.ts
            """, ("$m", mac), ("$f", Ms(from)));
        return ReadClients(cmd);
    }

    /// <summary>Times of successful client polls since <paramref name="from"/>, oldest first (to tell offline from not polled).</summary>
    public IReadOnlyList<DateTimeOffset> ClientPollTimes(DateTimeOffset from)
    {
        using var c = Open();
        using var cmd = Cmd(c, "SELECT DISTINCT ts FROM client_sample WHERE ts >= $f ORDER BY ts", ("$f", Ms(from)));
        using var r = cmd.ExecuteReader();
        var list = new List<DateTimeOffset>();
        while (r.Read()) list.Add(FromMs(r.GetInt64(0)));
        return list;
    }

    public IReadOnlyList<StoredLog> Logs(LogQuery q)
    {
        using var c = Open();
        var where = new List<string>();
        var args = new List<(string, object?)>();
        if (q.Before is { } b)
        {
            // Keyset paging: entries share timestamps, so (ts, id) is the cursor when BeforeId is given.
            where.Add(q.BeforeId is null ? "ts < $before" : "(ts < $before OR (ts = $before AND id < $bid))");
            args.Add(("$before", Ms(b)));
            if (q.BeforeId is { } bid) args.Add(("$bid", bid));
        }
        if (q.Since is { } s) { where.Add("ts >= $since"); args.Add(("$since", Ms(s))); }
        if (q.Categories is { Count: > 0 } cats)
        {
            var names = cats.Select((cat, i) => { args.Add(($"$c{i}", cat)); return $"$c{i}"; });
            where.Add($"category IN ({string.Join(',', names)})");
        }
        if (q.MinSeverity is { } min)
        {
            var allowed = Enum.GetValues<LogSeverity>().Where(v => v >= min).Select((v, i) => { args.Add(($"$s{i}", v.ToString())); return $"$s{i}"; });
            where.Add($"severity IN ({string.Join(',', allowed)})");
        }
        if (q.ContainsAny is { } groups)
            foreach (var (group, gi) in groups.Select((g, i) => (g, i)))
            {
                if (group.Count == 0) { where.Add("0"); continue; }
                var ors = group.Select((text, i) => { args.Add(($"$k{gi}_{i}", "%" + EscapeLike(text) + "%")); return $"message LIKE $k{gi}_{i} ESCAPE '\\'"; });
                where.Add("(" + string.Join(" OR ", ors) + ")");
            }
        if (q.Unit != null) { where.Add("unit = $unit"); args.Add(("$unit", q.Unit)); }
        if (!string.IsNullOrWhiteSpace(q.Text)) { where.Add("message LIKE $q ESCAPE '\\'"); args.Add(("$q", "%" + EscapeLike(q.Text.Trim()) + "%")); }
        args.Add(("$limit", Math.Clamp(q.Limit, 1, 1000)));
        using var cmd = Cmd(c, $"""
            SELECT id, ts, category, severity, message, unit FROM log_entry
            {(where.Count > 0 ? "WHERE " + string.Join(" AND ", where) : "")}
            ORDER BY ts DESC, id DESC LIMIT $limit
            """, args.ToArray());
        using var r = cmd.ExecuteReader();
        var list = new List<StoredLog>();
        while (r.Read())
            list.Add(new StoredLog(r.GetInt64(0), FromMs(r.GetInt64(1)), r.GetString(2), Enum.Parse<LogSeverity>(r.GetString(3)), r.GetString(4), r.GetString(5)));
        return list;
    }

    public IReadOnlyList<(string Category, long Count)> LogCategories()
    {
        using var c = Open();
        using var cmd = Cmd(c, "SELECT category, COUNT(*) FROM log_entry GROUP BY category ORDER BY COUNT(*) DESC");
        using var r = cmd.ExecuteReader();
        var list = new List<(string, long)>();
        while (r.Read()) list.Add((r.GetString(0), r.GetInt64(1)));
        return list;
    }

    /// <summary>Every stored version of a snapshot kind, oldest first.</summary>
    public IReadOnlyList<SnapshotVersion<T>> SnapshotVersions<T>(string kind)
    {
        using var c = Open();
        using var cmd = Cmd(c, "SELECT id, first_seen, last_seen, json FROM snapshot WHERE kind = $k ORDER BY first_seen, id", ("$k", kind));
        using var r = cmd.ExecuteReader();
        var list = new List<SnapshotVersion<T>>();
        while (r.Read())
            if (JsonSerializer.Deserialize<T>(r.GetString(3), Json) is { } v)
                list.Add(new SnapshotVersion<T>(r.GetInt64(0), FromMs(r.GetInt64(1)), FromMs(r.GetInt64(2)), v));
        return list;
    }

    // ---- helpers ----

    private static IReadOnlyList<StoredClient> ReadClients(SqliteCommand cmd)
    {
        using var r = cmd.ExecuteReader();
        var list = new List<StoredClient>();
        while (r.Read())
            list.Add(new StoredClient(FromMs(r.GetInt64(0)), r.GetString(1), Str(r, 2), Str(r, 3), Enum.Parse<Band>(r.GetString(4)),
                r.IsDBNull(5) ? null : r.GetInt32(5), r.IsDBNull(6) ? null : r.GetInt32(6), Str(r, 7), ExtraOf(Str(r, 8)),
                FromMs(r.GetInt64(9)), FromMs(r.GetInt64(10)), Str(r, 11)));
        return list;
    }

    private static string? Str(SqliteDataReader r, int i) => r.IsDBNull(i) ? null : r.GetString(i);

    private static IReadOnlyList<NamedValue> ExtraOf(string? json) =>
        json == null ? [] : JsonSerializer.Deserialize<List<NamedValue>>(json, Json) ?? [];

    private static string EscapeLike(string s) => s.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}

public sealed record StoredClient(
    DateTimeOffset At, string Mac, string? Name, string? Address, Band Band, int? Signal, int? PhyRateMbps, string? NodeId,
    IReadOnlyList<NamedValue> Extra, DateTimeOffset FirstSeen, DateTimeOffset LastSeen, string? Nickname);

public sealed record SnapshotVersion<T>(long Id, DateTimeOffset FirstSeen, DateTimeOffset LastSeen, T Value);

/// <param name="Unit">The router the line came from: a satellite's MAC, or "" for the main router.</param>
public sealed record StoredLog(long Id, DateTimeOffset Timestamp, string Category, LogSeverity Severity, string Message, string Unit = "");

public sealed record LogQuery
{
    public DateTimeOffset? Before { get; init; }
    /// <summary>With <see cref="Before"/>: also include entries at exactly that time with a smaller id.</summary>
    public long? BeforeId { get; init; }
    public DateTimeOffset? Since { get; init; }
    public IReadOnlyList<string>? Categories { get; init; }
    public LogSeverity? MinSeverity { get; init; }
    public string? Text { get; init; }
    /// <summary>Each group must match: the message contains at least one of the group's texts (case-insensitive). An empty group matches nothing.</summary>
    public IReadOnlyList<IReadOnlyList<string>>? ContainsAny { get; init; }
    /// <summary>Only lines from this router: a satellite's MAC, or "" for the main router.</summary>
    public string? Unit { get; init; }
    public int Limit { get; init; } = 200;
}

public sealed partial class AnoaDatabase
{
    /// <summary>
    /// Packet counter readings since <paramref name="from"/>, oldest first: every poll where full detail is kept, and the
    /// hourly rollups (last reading in each hour) before that.
    /// </summary>
    public IReadOnlyList<History.CounterReading> CounterReadings(DateTimeOffset from)
    {
        using var c = Open();
        using var cmd = Cmd(c, """
            SELECT unit, interface, band, ts, tx_packets, tx_errors, rx_packets, rx_errors FROM counter_sample WHERE ts >= $f
            UNION ALL
            SELECT unit, interface, band, bucket + 3599999, tx_packets, tx_errors, rx_packets, rx_errors FROM counter_rollup
            WHERE resolution = 'hour' AND bucket >= $f - 3600000
              AND bucket + 3600000 <= COALESCE((SELECT MIN(ts) FROM counter_sample), 9223372036854775807)
            ORDER BY 4
            """, ("$f", Ms(from)));
        using var r = cmd.ExecuteReader();
        var list = new List<History.CounterReading>();
        long? L(int i) => r.IsDBNull(i) ? null : r.GetInt64(i);
        while (r.Read())
            list.Add(new History.CounterReading(r.GetString(0), r.GetString(1), Enum.Parse<Band>(r.GetString(2)), FromMs(r.GetInt64(3)),
                L(4), L(5), L(6), L(7)));
        return list;
    }
}
