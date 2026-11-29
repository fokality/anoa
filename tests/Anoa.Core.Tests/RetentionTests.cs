using Anoa.Connectors;
using Anoa.Core.Storage;
using Microsoft.Data.Sqlite;

namespace Anoa.Core.Tests;

public sealed class RetentionTests : IDisposable
{
    private readonly SqliteConnection _keepAlive;
    private readonly AnoaDatabase _db;
    private static readonly DateTimeOffset Now = new(2026, 11, 27, 12, 0, 0, TimeSpan.Zero);

    public RetentionTests()
    {
        _db = AnoaDatabase.InMemory($"anoa-retention-{Guid.NewGuid():N}", out _keepAlive);
        _db.Migrate();
    }

    public void Dispose() => _keepAlive.Dispose();

    /// <summary>Polls every 15 minutes from <paramref name="from"/> for <paramref name="hours"/> hours. The phone is seen in every other poll.</summary>
    private void Record(DateTimeOffset from, int hours)
    {
        for (var t = from; t < from.AddHours(hours); t = t.AddMinutes(15))
        {
            var poll = _db.StartPoll(t, "Normal", ["Clients", "Counters", "Mesh"]);
            var i = (int)((t - from).TotalMinutes / 15);
            var clients = new List<ClientSample> { new("AA:00:00:00:00:01", "laptop", null, Band.Ghz5, 50 + i % 3, SignalUnit.Rssi, null, "n1", []) };
            if (i % 2 == 0) clients.Add(new("AA:00:00:00:00:02", "phone", null, Band.Ghz2_4, 40, SignalUnit.Rssi, null, "n1", []));
            _db.SaveClients(poll, t, clients);
            _db.SaveCounters(poll, t, [new InterfaceCounters("wan", Band.Wired, i * 100, 0, i * 200, 0, null, null)]);
            _db.SaveMeshNodes(poll, t, [new MeshNode("n1", "main", null, null, MeshRole.Controller, null, Band.Unknown, [])]);
            _db.FinishPoll(poll, t.AddSeconds(5), "ok", null);
        }
    }

    [Fact]
    public void Raw_samples_older_than_31_days_become_hourly_rollups()
    {
        Record(Now.AddDays(-33), hours: 3);   // old: rolled up
        Record(Now.AddDays(-2), hours: 2);    // recent: kept

        var result = _db.RunRetention(new RetentionPolicy(), Now);

        Assert.Equal(3, result.HoursRolledUp);
        Assert.Equal(8, _db.Count("poll"));
        Assert.Equal(8 + 4, _db.Count("client_sample"));

        var laptop = _db.ClientRollups("AA:00:00:00:00:01", Now.AddDays(-40));
        Assert.Equal(3, laptop.Count);
        Assert.All(laptop, r => Assert.Equal(4, r.Samples));
        Assert.All(laptop, r => Assert.InRange(r.SignalAvg!.Value, 50, 52));
        Assert.Equal(2, _db.ClientRollups("AA:00:00:00:00:02", Now.AddDays(-40))[0].Samples);

        var polls = _db.PollRollups(Now.AddDays(-40));
        Assert.Equal(3, polls.Count);
        Assert.All(polls, p => Assert.Equal(4, p.ClientPolls));
        Assert.Equal(3, _db.Count("counter_rollup"));
        Assert.Equal(3, _db.Count("mesh_node_rollup"));
    }

    [Fact]
    public void Running_twice_changes_nothing()
    {
        Record(Now.AddDays(-33), hours: 3);
        _db.RunRetention(new RetentionPolicy(), Now);
        var rows = _db.Count("client_rollup");

        var second = _db.RunRetention(new RetentionPolicy(), Now);

        Assert.Equal(0, second.HoursRolledUp);
        Assert.Equal(0, second.RawRowsDeleted);
        Assert.Equal(rows, _db.Count("client_rollup"));
    }

    [Fact]
    public void Hourly_rollups_older_than_the_hourly_window_become_daily()
    {
        Record(Now.AddDays(-10).Date.AddHours(1), hours: 5);
        var policy = new RetentionPolicy { FullDetail = TimeSpan.FromDays(1), Hourly = TimeSpan.FromDays(5) };

        var result = _db.RunRetention(policy, Now);

        Assert.Equal(1, result.DaysRolledUp);
        var laptop = _db.ClientRollups("AA:00:00:00:00:01", Now.AddDays(-40));
        var day = Assert.Single(laptop);
        Assert.Equal(RollupResolution.Day, day.Resolution);
        Assert.Equal(20, day.Samples);
        Assert.Equal(Band.Ghz5, day.Band);
        Assert.Equal(20, Assert.Single(_db.PollRollups(Now.AddDays(-40))).ClientPolls);
        Assert.Equal(0, _db.Count("poll"));
    }

    [Fact]
    public void Old_debug_log_lines_are_deleted_and_others_kept()
    {
        _db.SaveLogs([
            new LogEntry(Now.AddDays(-40), "DHCPS", LogSeverity.Debug, "lease"),
            new LogEntry(Now.AddDays(-40), "AUTH", LogSeverity.Notice, "login"),
            new LogEntry(Now.AddDays(-1), "DHCPS", LogSeverity.Debug, "lease"),
        ]);

        var result = _db.RunRetention(new RetentionPolicy(), Now);

        Assert.Equal(1, result.LogsDeleted);
        Assert.Equal(2, _db.Count("log_entry"));
    }
}
