using Anoa.Connectors;
using Anoa.Core.Storage;
using Microsoft.Data.Sqlite;

namespace Anoa.Core.Tests;

public sealed class QueryTests : IDisposable
{
    private readonly SqliteConnection _keepAlive;
    private readonly AnoaDatabase _db;
    private static readonly DateTimeOffset T0 = new(2026, 11, 27, 10, 0, 0, TimeSpan.Zero);

    public QueryTests()
    {
        _db = AnoaDatabase.InMemory($"anoa-query-{Guid.NewGuid():N}", out _keepAlive);
        _db.Migrate();
    }

    public void Dispose() => _keepAlive.Dispose();

    [Fact]
    public void Log_paging_by_timestamp_and_id_does_not_skip_entries_that_share_a_timestamp()
    {
        // 5 entries in the same second, then 5 more a second later.
        var entries = Enumerable.Range(0, 10)
            .Select(i => new LogEntry(T0.AddSeconds(i / 5), "DHCPS", LogSeverity.Info, $"message {i}"))
            .ToList();
        _db.SaveLogs(entries);

        var seen = new List<string>();
        StoredLog? last = null;
        for (int page = 0; page < 10; page++)
        {
            var batch = _db.Logs(new LogQuery { Limit = 3, Before = last?.Timestamp, BeforeId = last?.Id, MinSeverity = LogSeverity.Debug });
            if (batch.Count == 0) break;
            seen.AddRange(batch.Select(b => b.Message));
            last = batch[^1];
        }

        Assert.Equal(10, seen.Count);
        Assert.Equal(10, seen.Distinct().Count());
    }

    [Fact]
    public void Snapshot_versions_are_kept_only_when_the_value_changes()
    {
        ConfigSnapshot Config(string ssid) => new([new ConfigSection("wifi", "Wi-Fi", [new NamedValue("ssid", ssid), new NamedValue("psk", "secret", IsSecret: true)], [])]);

        _db.SaveSnapshot("config", T0, Config("home"));
        _db.SaveSnapshot("config", T0.AddMinutes(15), Config("home"));
        _db.SaveSnapshot("config", T0.AddMinutes(30), Config("home-2"));

        var versions = _db.SnapshotVersions<ConfigSnapshot>("config");
        Assert.Equal(2, versions.Count);
        Assert.Equal(T0, versions[0].FirstSeen);
        Assert.Equal(T0.AddMinutes(15), versions[0].LastSeen);
        Assert.Equal("home-2", versions[1].Value.Sections[0].Items[0].Value);
    }
}
