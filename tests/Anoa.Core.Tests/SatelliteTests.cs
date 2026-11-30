using System.Net;
using Anoa.Connectors;
using Anoa.Core.Collection;
using Anoa.Core.History;
using Anoa.Core.Storage;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Time.Testing;

namespace Anoa.Core.Tests;

public sealed class SatelliteTests : IAsyncDisposable
{
    private const string SatMac = "AA:BB:CC:00:00:EE";
    private static readonly MeshNode Controller = new("1", "Main", "AA:BB:CC:00:00:FF", IPAddress.Parse("192.168.11.1"), MeshRole.Controller, null, Band.Unknown, []);
    private static readonly MeshNode Agent = new("2", "Sat", SatMac, IPAddress.Parse("192.168.11.14"), MeshRole.Agent, "1", Band.Ghz6, []);

    private readonly SqliteConnection _keepAlive;
    private readonly AnoaDatabase _db;
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 29, 1, 0, 0, TimeSpan.Zero));
    private readonly FakeConnector _main = new();
    private readonly FakeConnector _sat = new();
    private readonly Logins _logins = new();
    private readonly List<Uri> _connected = [];
    private readonly Collector _collector;

    private sealed class Logins : IUnitLogins
    {
        public Dictionary<string, UnitLogin> Map { get; } = new(StringComparer.OrdinalIgnoreCase);
        public UnitLogin? For(string unitKey) => Map.GetValueOrDefault(unitKey);
        public string PasswordSetting(string unitKey) => "ROUTER_UNIT_" + unitKey.Replace(":", "") + "_PASSWORD";
    }

    public SatelliteTests()
    {
        _db = AnoaDatabase.InMemory($"anoa-sat-{Guid.NewGuid():N}", out _keepAlive);
        _db.Migrate();
        _main.Mesh = [Controller, Agent];
        // The main router lists the laptop on the satellite without signal; the satellite has it (and its own ids).
        _main.Clients = [FakeConnector.Client("AA:BB:CC:00:00:01", "laptop", Band.Ghz5, null, node: "2"), FakeConnector.Client("AA:BB:CC:00:00:02", "phone", Band.Ghz5, 50, node: "1")];
        _sat.Mesh = [Controller with { Id = "2" }, Agent with { Id = "1" }];
        _sat.Clients = [FakeConnector.Client("AA:BB:CC:00:00:01", "laptop", Band.Ghz5, 44, node: "1"), FakeConnector.Client("AA:BB:CC:00:00:02", "phone", Band.Ghz5, null, node: "2")];
        var satellites = new Satellites((url, _) => { _connected.Add(url); return _sat; }, _logins, _time);
        _collector = new Collector(_main, _db, _time, satellites: satellites);
    }

    public async ValueTask DisposeAsync()
    {
        await _collector.DisposeAsync();
        _keepAlive.Dispose();
    }

    /// <summary>The first poll finds the mesh; satellites are polled from the second one on.</summary>
    private async Task TwoPolls()
    {
        await _collector.RunDueAsync();
        _time.Advance(TimeSpan.FromMinutes(15));
        await _collector.RunDueAsync();
    }

    private UnitStatus Sat => Assert.Single(_collector.SatelliteStatus());

    [Fact]
    public async Task A_satellite_without_a_password_is_never_contacted()
    {
        await TwoPolls();
        _time.Advance(TimeSpan.FromMinutes(15));
        await _collector.RunDueAsync();

        Assert.Empty(_connected);
        Assert.Equal(0, _sat.Logins);
        Assert.Equal(UnitPollState.NoPassword, Sat.State);
        Assert.Equal("ROUTER_UNIT_AABBCC0000EE_PASSWORD", Sat.Setting);
        Assert.Equal("ok", _db.RecentPolls(1)[0].Outcome);
    }

    [Fact]
    public async Task Satellite_signal_fills_in_what_the_main_router_leaves_out()
    {
        _logins.Map[SatMac] = new UnitLogin("admin", "pw");
        await TwoPolls();

        Assert.Equal(new Uri("http://192.168.11.14/"), Assert.Single(_connected));
        Assert.Equal(UnitPollState.Ok, Sat.State);
        Assert.Equal(1, _sat.Logins);
        Assert.Equal(0, _sat.OpenSessions); // logged out again
        var clients = _db.ClientsInPoll(_db.LatestClientPoll()!.Value.Id).ToDictionary(c => c.Mac);
        Assert.Equal(44, clients["AA:BB:CC:00:00:01"].Signal);
        Assert.Equal("2", clients["AA:BB:CC:00:00:01"].NodeId); // the main router's node id stays
        Assert.Equal(50, clients["AA:BB:CC:00:00:02"].Signal);
    }

    [Fact]
    public async Task A_client_the_main_router_drops_stays_online_while_a_satellite_still_lists_it()
    {
        _logins.Map[SatMac] = new UnitLogin("admin", "pw");
        // Seen on fw 1.30: the main router's list loses its own 5 GHz clients, while the satellite still lists them on it.
        _sat.Clients = [.. _sat.Clients,
            FakeConnector.Client("AA:BB:CC:00:00:03", "pixel", Band.Ghz5, null, node: "2"),
            FakeConnector.Client("AA:BB:CC:00:00:04", "ghost", Band.Ghz5, null, node: "9")]; // on a unit nobody knows
        await TwoPolls();

        var clients = _db.ClientsInPoll(_db.LatestClientPoll()!.Value.Id).ToDictionary(c => c.Mac);
        Assert.Equal(3, clients.Count);
        var pixel = clients["AA:BB:CC:00:00:03"];
        Assert.Equal("1", pixel.NodeId); // the main router's id for itself
        Assert.Null(pixel.Address); // the satellite's address for another unit's client may be stale
        Assert.Null(pixel.Signal);
        Assert.False(clients.ContainsKey("AA:BB:CC:00:00:04"));
    }

    [Fact]
    public async Task A_client_listed_only_by_a_satellite_keeps_the_name_and_address_it_had()
    {
        _logins.Map[SatMac] = new UnitLogin("admin", "pw");
        await TwoPolls(); // the main router still lists the phone, with its name and address
        _main.Clients = [_main.Clients[0]];
        _sat.Clients = [_sat.Clients[0], FakeConnector.Client("AA:BB:CC:00:00:02", null, Band.Ghz5, null, node: "2")];
        _time.Advance(TimeSpan.FromMinutes(15));
        await _collector.RunDueAsync();

        var phone = _db.ClientsInPoll(_db.LatestClientPoll()!.Value.Id).Single(c => c.Mac == "AA:BB:CC:00:00:02");
        Assert.Equal("phone", phone.Name);
        Assert.Equal("192.168.11.10", phone.Address);
    }

    [Fact]
    public async Task Satellite_logs_and_counters_are_stored_under_its_mac()
    {
        _logins.Map[SatMac] = new UnitLogin("admin", "pw");
        var t = _time.GetUtcNow();
        _main.Logs = [new LogEntry(t.AddMinutes(-5), "NTP", LogSeverity.Info, "Time synchronized")];
        _sat.Logs = [new LogEntry(t.AddMinutes(-5), "NTP", LogSeverity.Info, "Time synchronized"), new LogEntry(t.AddMinutes(-4), "AUTH", LogSeverity.Notice, "ath1: Authenticated User - aa:bb:cc:00:00:01")];
        await TwoPolls();

        // The identical NTP line is kept once per router.
        Assert.Single(_db.Logs(new LogQuery { Unit = AnoaDatabase.MainUnit, MinSeverity = LogSeverity.Debug }));
        var sat = _db.Logs(new LogQuery { Unit = SatMac, MinSeverity = LogSeverity.Debug });
        Assert.Equal(2, sat.Count);
        Assert.All(sat, l => Assert.Equal(SatMac, l.Unit));
        Assert.Contains(_db.CounterReadings(t.AddHours(-1)), r => r.Unit == SatMac);

        // The next log poll asks the satellite only for what's new.
        _time.Advance(TimeSpan.FromMinutes(15));
        await _collector.RunDueAsync();
        Assert.Equal(2, _db.Logs(new LogQuery { Unit = SatMac, MinSeverity = LogSeverity.Debug }).Count);
    }

    [Fact]
    public async Task A_rejected_password_is_tried_once_and_then_left_alone()
    {
        _logins.Map[SatMac] = new UnitLogin("admin", "wrong");
        _sat.FailLoginWith = new RouterAuthenticationException("rejected");
        await TwoPolls();
        for (var i = 0; i < 5; i++) { _time.Advance(TimeSpan.FromMinutes(30)); await _collector.RunDueAsync(); }

        Assert.Single(_connected);
        Assert.Equal(UnitPollState.Rejected, Sat.State);
        Assert.Equal("ok", _db.RecentPolls(1)[0].Outcome); // the main router is still polled
    }

    [Fact]
    public async Task An_unreachable_satellite_is_retried_later_with_a_growing_wait()
    {
        _logins.Map[SatMac] = new UnitLogin("admin", "pw");
        _sat.FailLoginWith = new RouterUnreachableException("timeout");
        await TwoPolls();
        Assert.Equal(UnitPollState.Unreachable, Sat.State);
        Assert.Equal(_time.GetUtcNow() + TimeSpan.FromSeconds(30), Sat.RetryAt);

        _time.Advance(TimeSpan.FromMinutes(3));
        await _collector.RunDueAsync();
        Assert.Equal(2, _connected.Count);
        Assert.Equal(_time.GetUtcNow() + TimeSpan.FromMinutes(1), Sat.RetryAt);

        _sat.FailLoginWith = null;
        _time.Advance(TimeSpan.FromMinutes(3));
        await _collector.RunDueAsync();
        Assert.Equal(UnitPollState.Ok, Sat.State);
        Assert.Null(Sat.RetryAt);
    }

    [Fact]
    public async Task Pause_stops_satellite_polling_too()
    {
        _logins.Map[SatMac] = new UnitLogin("admin", "pw");
        await _collector.RunDueAsync();
        await _collector.PauseAsync();
        _time.Advance(TimeSpan.FromMinutes(10));
        await _collector.RunDueAsync();
        Assert.Empty(_connected);
    }

    [Fact]
    public void Migrating_a_version_3_database_keeps_logs_and_counters()
    {
        var db = AnoaDatabase.InMemory($"anoa-v3-{Guid.NewGuid():N}", out var keep);
        using var _ = keep;
        using (var cmd = keep.CreateCommand())
        {
            cmd.CommandText = """
                CREATE TABLE schema_version (version INTEGER NOT NULL); INSERT INTO schema_version VALUES (3);
                CREATE TABLE poll (id INTEGER PRIMARY KEY, started_at INTEGER NOT NULL, finished_at INTEGER, mode TEXT NOT NULL, jobs TEXT NOT NULL, outcome TEXT NOT NULL, error TEXT);
                CREATE TABLE log_entry (id INTEGER PRIMARY KEY, ts INTEGER NOT NULL, category TEXT NOT NULL, severity TEXT NOT NULL, message TEXT NOT NULL, seq INTEGER NOT NULL, UNIQUE (ts, category, message, seq));
                INSERT INTO log_entry VALUES (7, 1000, 'NTP', 'Info', 'synced', 1);
                CREATE TABLE counter_sample (poll_id INTEGER NOT NULL REFERENCES poll (id), ts INTEGER NOT NULL, interface TEXT NOT NULL, band TEXT NOT NULL,
                    tx_packets INTEGER, tx_errors INTEGER, rx_packets INTEGER, rx_errors INTEGER, tx_bytes INTEGER, rx_bytes INTEGER);
                CREATE TABLE counter_rollup (resolution TEXT NOT NULL, bucket INTEGER NOT NULL, interface TEXT NOT NULL, band TEXT NOT NULL, samples INTEGER NOT NULL,
                    tx_packets INTEGER, tx_errors INTEGER, rx_packets INTEGER, rx_errors INTEGER, tx_bytes INTEGER, rx_bytes INTEGER, PRIMARY KEY (resolution, bucket, interface));
                INSERT INTO counter_rollup VALUES ('hour', 0, 'wan', 'Wired', 3, 10, 0, 20, 0, NULL, NULL);
                """;
            cmd.ExecuteNonQuery();
        }
        db.Migrate();
        db.Migrate(); // a second start changes nothing

        var log = Assert.Single(db.Logs(new LogQuery { Unit = AnoaDatabase.MainUnit, MinSeverity = LogSeverity.Debug }));
        Assert.Equal(7, log.Id);
        Assert.Equal(1, db.Count("counter_rollup"));
        db.SaveLogs([new LogEntry(DateTimeOffset.FromUnixTimeMilliseconds(1000), "NTP", LogSeverity.Info, "synced")], SatMac);
        Assert.Equal(2, db.Count("log_entry"));
    }
}

public sealed class TrafficTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 29, 0, 0, 0, TimeSpan.Zero);

    private static CounterReading R(int minute, long rx, long tx = 0, long rxErr = 0) =>
        new("", "wan", Band.Wired, T0.AddMinutes(minute), tx, 0, rx, rxErr);

    [Fact]
    public void Rates_are_packets_per_second_per_bucket()
    {
        var t = Traffic.Build([R(0, 0), R(5, 3000, 600), R(10, 9000, 1200, 2)], T0, T0.AddMinutes(10), 2, TimeSpan.FromHours(2));
        var wan = Assert.Single(t.Interfaces);
        Assert.Equal(TimeSpan.FromMinutes(5), t.BucketSize);
        Assert.Equal([10.0, 20.0], wan.RxRate);
        Assert.Equal([2.0, 2.0], wan.TxRate);
        Assert.Equal(9000, wan.RxPackets);
        Assert.Equal(2, wan.RxErrors);
    }

    [Fact]
    public void A_counter_that_goes_down_is_a_restart_not_negative_traffic()
    {
        var t = Traffic.Build([R(0, 5000), R(5, 8000), R(10, 100), R(15, 400)], T0, T0.AddMinutes(15), 3, TimeSpan.FromHours(2));
        var wan = Assert.Single(t.Interfaces);
        Assert.Equal(1, wan.Restarts);
        Assert.Equal(3300, wan.RxPackets);
        Assert.Null(wan.RxRate[1]);
    }

    [Fact]
    public void Long_gaps_are_left_empty()
    {
        var t = Traffic.Build([R(0, 0), R(300, 1000), R(305, 1300)], T0, T0.AddMinutes(305), 61, TimeSpan.FromHours(2));
        var wan = Assert.Single(t.Interfaces);
        Assert.Equal(300, wan.RxPackets);
        Assert.Single(wan.RxRate, r => r != null);
    }
}
