using System.Diagnostics;
using Microsoft.Data.Sqlite;

namespace Anoa.Core.Storage;

/// <summary>How long each level of detail is kept.</summary>
public sealed record RetentionPolicy
{
    /// <summary>Every poll is kept this long, then rolled up into hours.</summary>
    public TimeSpan FullDetail { get; init; } = TimeSpan.FromDays(31);

    /// <summary>Hourly rollups are kept this long, then rolled up into days (kept for good).</summary>
    public TimeSpan Hourly { get; init; } = TimeSpan.FromDays(365);

    /// <summary>Debug-level log lines (DHCP leases, NTP, NAT) are deleted after this. Other log lines are kept.</summary>
    public TimeSpan DebugLogs { get; init; } = TimeSpan.FromDays(31);
}

public sealed record RetentionResult(
    DateTimeOffset RanAt, TimeSpan Took, int HoursRolledUp, int DaysRolledUp, long RawRowsDeleted, long HourlyRowsDeleted, long LogsDeleted);

public sealed partial class AnoaDatabase
{
    private const long HourMs = 3_600_000;
    private const long DayMs = 24 * HourMs;

    /// <summary>
    /// Rolls raw samples older than <see cref="RetentionPolicy.FullDetail"/> into hourly rows, and hourly rows older than
    /// <see cref="RetentionPolicy.Hourly"/> into daily rows, deleting what was rolled up. Only whole buckets are rolled up,
    /// so running it often is cheap and running it twice changes nothing.
    /// </summary>
    public RetentionResult RunRetention(RetentionPolicy policy, DateTimeOffset now)
    {
        var sw = Stopwatch.StartNew();
        var rawCutoff = Ms(now - policy.FullDetail) / HourMs * HourMs;
        var hourCutoff = Ms(now - policy.Hourly) / DayMs * DayMs;
        var logCutoff = Ms(now - policy.DebugLogs);

        using var c = Open();
        int hours, days;
        long rawDeleted = 0, hourlyDeleted = 0, logsDeleted;

        using (var tx = c.BeginTransaction())
        {
            hours = (int)(Scalar<long?>(c, "SELECT COUNT(DISTINCT started_at / $h) FROM poll WHERE started_at < $cut", ("$h", HourMs), ("$cut", rawCutoff)) ?? 0);
            RollRawIntoHours(c, rawCutoff);
            // Samples belong to a poll; a poll that started just before the cutoff can own a sample just after it,
            // so samples of old polls go too (at most one sample per series at the boundary is not rolled up).
            foreach (var table in new[] { "client_sample", "counter_sample", "mesh_node_sample" })
                rawDeleted += Exec(c, $"DELETE FROM {table} WHERE ts < $cut OR poll_id IN (SELECT id FROM poll WHERE started_at < $cut)", ("$cut", rawCutoff));
            rawDeleted += Exec(c, "DELETE FROM poll WHERE started_at < $cut", ("$cut", rawCutoff));
            tx.Commit();
        }

        using (var tx = c.BeginTransaction())
        {
            days = (int)(Scalar<long?>(c, "SELECT COUNT(DISTINCT bucket / $d) FROM poll_rollup WHERE resolution = 'hour' AND bucket < $cut", ("$d", DayMs), ("$cut", hourCutoff)) ?? 0);
            RollHoursIntoDays(c, hourCutoff);
            foreach (var table in new[] { "client_rollup", "poll_rollup", "counter_rollup", "mesh_node_rollup" })
                hourlyDeleted += Exec(c, $"DELETE FROM {table} WHERE resolution = 'hour' AND bucket < $cut", ("$cut", hourCutoff));
            tx.Commit();
        }

        logsDeleted = Exec(c, "DELETE FROM log_entry WHERE severity = 'Debug' AND ts < $cut", ("$cut", logCutoff));
        if (rawDeleted + hourlyDeleted + logsDeleted > 0) Exec(c, "PRAGMA optimize;");

        return new RetentionResult(now, sw.Elapsed, hours, days, rawDeleted, hourlyDeleted, logsDeleted);
    }

    private static void RollRawIntoHours(SqliteConnection c, long cutoff)
    {
        var a = new (string, object?)[] { ("$h", HourMs), ("$cut", cutoff) };

        // Band, node and address come from the client's last sample in the hour.
        Exec(c, """
            INSERT INTO client_rollup (resolution, bucket, mac, samples, signal_avg, signal_min, signal_max, band, node_id, address)
            SELECT 'hour', b, mac, n, avg_s, min_s, max_s,
                   (SELECT band FROM client_sample x WHERE x.mac = g.mac AND x.ts = g.last_ts LIMIT 1),
                   (SELECT node_id FROM client_sample x WHERE x.mac = g.mac AND x.ts = g.last_ts LIMIT 1),
                   (SELECT address FROM client_sample x WHERE x.mac = g.mac AND x.ts = g.last_ts LIMIT 1)
            FROM (SELECT ts / $h * $h AS b, mac, COUNT(*) AS n, AVG(signal) AS avg_s, MIN(signal) AS min_s, MAX(signal) AS max_s, MAX(ts) AS last_ts
                  FROM client_sample WHERE ts < $cut GROUP BY b, mac) g
            WHERE true
            ON CONFLICT DO NOTHING
            """, a);

        Exec(c, """
            INSERT INTO poll_rollup (resolution, bucket, polls, failed, client_polls)
            SELECT 'hour', b, n, f,
                   (SELECT COUNT(DISTINCT ts) FROM client_sample s WHERE s.ts >= g.b AND s.ts < g.b + $h)
            FROM (SELECT started_at / $h * $h AS b, COUNT(*) AS n, SUM(outcome = 'failed') AS f FROM poll WHERE started_at < $cut GROUP BY b) g
            WHERE true
            ON CONFLICT DO NOTHING
            """, a);

        // SQLite takes bare columns from the row that holds MAX(ts): the last cumulative values in the hour.
        Exec(c, """
            INSERT INTO counter_rollup (resolution, bucket, unit, interface, band, samples, tx_packets, tx_errors, rx_packets, rx_errors, tx_bytes, rx_bytes)
            SELECT 'hour', b, unit, interface, band, n, tx_packets, tx_errors, rx_packets, rx_errors, tx_bytes, rx_bytes
            FROM (SELECT ts / $h * $h AS b, unit, interface, band, COUNT(*) AS n, MAX(ts),
                         tx_packets, tx_errors, rx_packets, rx_errors, tx_bytes, rx_bytes
                  FROM counter_sample WHERE ts < $cut GROUP BY b, unit, interface)
            WHERE true
            ON CONFLICT DO NOTHING
            """, a);

        Exec(c, """
            INSERT INTO mesh_node_rollup (resolution, bucket, node_id, samples, name, mac, address, role, parent_id, backhaul)
            SELECT 'hour', b, node_id, n, name, mac, address, role, parent_id, backhaul
            FROM (SELECT ts / $h * $h AS b, node_id, COUNT(*) AS n, MAX(ts), name, mac, address, role, parent_id, backhaul
                  FROM mesh_node_sample WHERE ts < $cut GROUP BY b, node_id)
            WHERE true
            ON CONFLICT DO NOTHING
            """, a);
    }

    private static void RollHoursIntoDays(SqliteConnection c, long cutoff)
    {
        var a = new (string, object?)[] { ("$d", DayMs), ("$cut", cutoff) };

        Exec(c, """
            INSERT INTO client_rollup (resolution, bucket, mac, samples, signal_avg, signal_min, signal_max, band, node_id, address)
            SELECT 'day', b, mac, n, avg_s, min_s, max_s,
                   (SELECT band FROM client_rollup x WHERE x.resolution = 'hour' AND x.mac = g.mac AND x.bucket = g.last_b),
                   (SELECT node_id FROM client_rollup x WHERE x.resolution = 'hour' AND x.mac = g.mac AND x.bucket = g.last_b),
                   (SELECT address FROM client_rollup x WHERE x.resolution = 'hour' AND x.mac = g.mac AND x.bucket = g.last_b)
            FROM (SELECT bucket / $d * $d AS b, mac, SUM(samples) AS n,
                         SUM(signal_avg * samples) / SUM(CASE WHEN signal_avg IS NOT NULL THEN samples END) AS avg_s,
                         MIN(signal_min) AS min_s, MAX(signal_max) AS max_s, MAX(bucket) AS last_b
                  FROM client_rollup WHERE resolution = 'hour' AND bucket < $cut GROUP BY b, mac) g
            WHERE true
            ON CONFLICT DO NOTHING
            """, a);

        Exec(c, """
            INSERT INTO poll_rollup (resolution, bucket, polls, failed, client_polls)
            SELECT 'day', bucket / $d * $d AS b, SUM(polls), SUM(failed), SUM(client_polls)
            FROM poll_rollup WHERE resolution = 'hour' AND bucket < $cut GROUP BY b
            ON CONFLICT DO NOTHING
            """, a);

        Exec(c, """
            INSERT INTO counter_rollup (resolution, bucket, unit, interface, band, samples, tx_packets, tx_errors, rx_packets, rx_errors, tx_bytes, rx_bytes)
            SELECT 'day', b, unit, interface, band, n, tx_packets, tx_errors, rx_packets, rx_errors, tx_bytes, rx_bytes
            FROM (SELECT bucket / $d * $d AS b, unit, interface, band, SUM(samples) AS n, MAX(bucket),
                         tx_packets, tx_errors, rx_packets, rx_errors, tx_bytes, rx_bytes
                  FROM counter_rollup WHERE resolution = 'hour' AND bucket < $cut GROUP BY b, unit, interface)
            WHERE true
            ON CONFLICT DO NOTHING
            """, a);

        Exec(c, """
            INSERT INTO mesh_node_rollup (resolution, bucket, node_id, samples, name, mac, address, role, parent_id, backhaul)
            SELECT 'day', b, node_id, n, name, mac, address, role, parent_id, backhaul
            FROM (SELECT bucket / $d * $d AS b, node_id, SUM(samples) AS n, MAX(bucket), name, mac, address, role, parent_id, backhaul
                  FROM mesh_node_rollup WHERE resolution = 'hour' AND bucket < $cut GROUP BY b, node_id)
            WHERE true
            ON CONFLICT DO NOTHING
            """, a);
    }

    // ---- reads over rollups ----

    /// <summary>Hourly and daily rollups of one client since <paramref name="from"/>, oldest first.</summary>
    public IReadOnlyList<ClientRollup> ClientRollups(string mac, DateTimeOffset from)
    {
        using var c = Open();
        using var cmd = Cmd(c, """
            SELECT resolution, bucket, samples, signal_avg, signal_min, signal_max, band, node_id, address
            FROM client_rollup WHERE mac = $m AND bucket >= $f ORDER BY bucket
            """, ("$m", mac), ("$f", Ms(from) / HourMs * HourMs));
        using var r = cmd.ExecuteReader();
        var list = new List<ClientRollup>();
        while (r.Read())
            list.Add(new ClientRollup(Resolution(r.GetString(0)), FromMs(r.GetInt64(1)), r.GetInt32(2),
                r.IsDBNull(3) ? null : r.GetDouble(3), r.IsDBNull(4) ? null : r.GetInt32(4), r.IsDBNull(5) ? null : r.GetInt32(5),
                Enum.Parse<Anoa.Connectors.Band>(r.GetString(6)), Str(r, 7), Str(r, 8)));
        return list;
    }

    /// <summary>Polls that collected clients, per rollup bucket, since <paramref name="from"/>.</summary>
    public IReadOnlyList<PollRollup> PollRollups(DateTimeOffset from)
    {
        using var c = Open();
        using var cmd = Cmd(c, "SELECT resolution, bucket, polls, failed, client_polls FROM poll_rollup WHERE bucket >= $f ORDER BY bucket",
            ("$f", Ms(from) / HourMs * HourMs));
        using var r = cmd.ExecuteReader();
        var list = new List<PollRollup>();
        while (r.Read())
            list.Add(new PollRollup(Resolution(r.GetString(0)), FromMs(r.GetInt64(1)), r.GetInt32(2), r.GetInt32(3), r.GetInt32(4)));
        return list;
    }

    /// <summary>Row counts and oldest timestamps, for the settings page.</summary>
    public StorageStats Stats()
    {
        using var c = Open();
        var tables = new[] { "poll", "client_sample", "counter_sample", "mesh_node_sample", "client_rollup", "poll_rollup", "counter_rollup",
            "mesh_node_rollup", "log_entry", "snapshot", "device" };
        var counts = tables.ToDictionary(t => t, t => Scalar<long>(c, $"SELECT COUNT(*) FROM {t}"));
        DateTimeOffset? At(string sql) => Scalar<long?>(c, sql) is { } ms ? FromMs(ms) : null;
        long size = 0;
        if (FilePath != null)
            foreach (var f in new[] { FilePath, FilePath + "-wal", FilePath + "-shm" })
                if (File.Exists(f)) size += new FileInfo(f).Length;
        return new StorageStats(size, counts,
            At("SELECT MIN(started_at) FROM poll"),
            At("SELECT MIN(bucket) FROM poll_rollup WHERE resolution = 'hour'"),
            At("SELECT MIN(bucket) FROM poll_rollup WHERE resolution = 'day'"),
            At("SELECT MIN(ts) FROM log_entry"));
    }

    /// <summary>Rewrites the file to give space freed by retention back to the disk.</summary>
    public void Compact()
    {
        using var c = Open();
        Exec(c, "PRAGMA wal_checkpoint(TRUNCATE);");
        Exec(c, "VACUUM;");
    }

    private static RollupResolution Resolution(string s) => s == "day" ? RollupResolution.Day : RollupResolution.Hour;
}

public enum RollupResolution { Hour, Day }

public sealed record ClientRollup(RollupResolution Resolution, DateTimeOffset Bucket, int Samples, double? SignalAvg, int? SignalMin, int? SignalMax,
    Anoa.Connectors.Band Band, string? NodeId, string? Address)
{
    public DateTimeOffset End => Bucket + (Resolution == RollupResolution.Day ? TimeSpan.FromDays(1) : TimeSpan.FromHours(1));
}

public sealed record PollRollup(RollupResolution Resolution, DateTimeOffset Bucket, int Polls, int Failed, int ClientPolls)
{
    public DateTimeOffset End => Bucket + (Resolution == RollupResolution.Day ? TimeSpan.FromDays(1) : TimeSpan.FromHours(1));
}

public sealed record StorageStats(long SizeBytes, IReadOnlyDictionary<string, long> Rows, DateTimeOffset? OldestPoll,
    DateTimeOffset? OldestHourly, DateTimeOffset? OldestDaily, DateTimeOffset? OldestLog);
