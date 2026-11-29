using Anoa.Connectors;
using Anoa.Core.Collection;
using Anoa.Core.Storage;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Time.Testing;

namespace Anoa.Core.Tests;

public sealed class CollectorTests : IAsyncDisposable
{
    private readonly SqliteConnection _keepAlive;
    private readonly AnoaDatabase _db;
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 27, 10, 0, 0, TimeSpan.Zero));
    private readonly FakeConnector _router = new();
    private readonly Collector _collector;

    public CollectorTests()
    {
        _db = AnoaDatabase.InMemory($"anoa-test-{Guid.NewGuid():N}", out _keepAlive);
        _db.Migrate();
        _collector = new Collector(_router, _db, _time);
    }

    public async ValueTask DisposeAsync()
    {
        await _collector.DisposeAsync();
        _keepAlive.Dispose();
    }

    private void Advance(TimeSpan by) => _time.Advance(by);

    [Fact]
    public async Task First_run_collects_everything_and_logs_out()
    {
        var ran = await _collector.RunDueAsync();

        Assert.Equal(CollectorJobs.All, ran);
        Assert.Equal(1, _router.Logins);
        Assert.Equal(0, _router.OpenSessions);
        Assert.Equal(2, _db.Count("client_sample"));
        Assert.Equal(1, _db.Count("mesh_node_sample"));
        Assert.Equal(1, _db.Count("counter_sample"));
        Assert.Equal(1, _db.CountSnapshots("status"));
        Assert.Equal(1, _db.CountSnapshots("config"));
        Assert.Equal("ok", _db.RecentPolls(1)[0].Outcome);
    }

    [Fact]
    public async Task Normal_mode_polls_every_3_minutes_and_slow_jobs_every_15()
    {
        await _collector.RunDueAsync();

        Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(CollectorJobs.None, await _collector.RunDueAsync());

        Advance(TimeSpan.FromMinutes(2));
        Assert.Equal(CollectorJobs.Fast, await _collector.RunDueAsync());

        for (var i = 0; i < 3; i++) { Advance(TimeSpan.FromMinutes(3)); await _collector.RunDueAsync(); }
        Assert.Equal(CollectorJobs.Fast, _db.RecentPolls(1)[0].Jobs.Aggregate(CollectorJobs.None, (a, j) => a | Enum.Parse<CollectorJobs>(j)));
        Advance(TimeSpan.FromMinutes(3)); // 15 minutes in
        Assert.Equal(CollectorJobs.All, await _collector.RunDueAsync());
        Assert.Equal(0, _router.OpenSessions);
    }

    [Fact]
    public async Task Interval_is_configurable_within_limits()
    {
        await _collector.SetIntervalAsync(TimeSpan.FromMinutes(5));
        await _collector.RunDueAsync();
        Advance(TimeSpan.FromMinutes(3));
        Assert.Equal(CollectorJobs.None, await _collector.RunDueAsync());
        Advance(TimeSpan.FromMinutes(2));
        Assert.NotEqual(CollectorJobs.None, await _collector.RunDueAsync());

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _collector.SetIntervalAsync(TimeSpan.FromSeconds(30)));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _collector.SetIntervalAsync(TimeSpan.FromMinutes(20)));
    }

    [Fact]
    public async Task Boost_polls_every_15_seconds_keeps_the_session_and_ends_by_itself()
    {
        await _collector.BoostAsync(TimeSpan.FromMinutes(2));
        await _collector.RunDueAsync();
        Assert.True(_collector.GetState().HoldingSession);

        for (var i = 0; i < 4; i++)
        {
            Advance(TimeSpan.FromSeconds(15));
            Assert.NotEqual(CollectorJobs.None, await _collector.RunDueAsync());
        }
        Assert.Equal(1, _router.Logins); // one login for the whole boost

        Advance(TimeSpan.FromMinutes(2));
        await _collector.RunDueAsync();
        var state = _collector.GetState();
        Assert.Equal(CollectorMode.Normal, state.Mode);
        Assert.False(state.HoldingSession);
        Assert.Equal(0, _router.OpenSessions);
    }

    [Fact]
    public async Task Pause_logs_out_stops_polling_and_resumes_by_itself()
    {
        await _collector.BoostAsync();
        await _collector.RunDueAsync();
        Assert.Equal(1, _router.OpenSessions);

        await _collector.PauseAsync(TimeSpan.FromMinutes(15));
        Assert.Equal(0, _router.OpenSessions);
        Assert.Equal(CollectorMode.Paused, _collector.GetState().Mode);

        Advance(TimeSpan.FromMinutes(10));
        Assert.Equal(CollectorJobs.None, await _collector.RunDueAsync());

        Advance(TimeSpan.FromMinutes(6));
        Assert.NotEqual(CollectorJobs.None, await _collector.RunDueAsync());
        Assert.Equal(CollectorMode.Normal, _collector.GetState().Mode);
    }

    [Fact]
    public async Task Resume_polls_straight_away()
    {
        await _collector.RunDueAsync();
        await _collector.PauseAsync();
        await _collector.ResumeAsync();
        Assert.Equal(CollectorJobs.All, await _collector.RunDueAsync());
    }

    [Fact]
    public async Task Pause_survives_a_restart()
    {
        await _collector.PauseAsync(TimeSpan.FromMinutes(15), "Using router admin");
        await using var restarted = new Collector(_router, _db, _time);
        var state = restarted.GetState();
        Assert.Equal(CollectorMode.Paused, state.Mode);
        Assert.Equal("Using router admin", state.PauseReason);
        Assert.Equal(CollectorJobs.None, await restarted.RunDueAsync());
    }

    [Fact]
    public async Task Losing_a_held_session_during_boost_pauses_instead_of_kicking_the_other_user()
    {
        await _collector.BoostAsync();
        await _collector.RunDueAsync();
        var loginsBefore = _router.Logins;

        _router.TakeOver();
        Advance(TimeSpan.FromSeconds(15));
        await _collector.RunDueAsync();

        var state = _collector.GetState();
        Assert.Equal(CollectorMode.Paused, state.Mode);
        Assert.Equal(Collector.TakeoverReason, state.PauseReason);
        Assert.Equal(loginsBefore, _router.Logins); // did not log back in
        Assert.Equal("paused", _db.RecentPolls(1)[0].Outcome);

        Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(CollectorJobs.None, await _collector.RunDueAsync());
    }

    [Fact]
    public async Task Failures_back_off_and_recover()
    {
        _router.FailLoginWith = new RouterUnreachableException("no route");
        await _collector.RunDueAsync();
        Assert.Equal("failed", _db.RecentPolls(1)[0].Outcome);
        Assert.Contains("RouterUnreachableException", _collector.GetState().LastError);

        Advance(TimeSpan.FromSeconds(5));
        Assert.Equal(CollectorJobs.None, await _collector.RunDueAsync()); // backing off

        _router.FailLoginWith = null;
        Advance(TimeSpan.FromSeconds(30));
        Assert.Equal(CollectorJobs.All, await _collector.RunDueAsync());
        Assert.Equal("ok", _db.RecentPolls(1)[0].Outcome);
    }

    [Fact]
    public async Task Status_and_config_are_stored_only_when_they_change()
    {
        await _collector.RunDueAsync();
        for (var i = 0; i < 5; i++) { Advance(TimeSpan.FromMinutes(3)); await _collector.RunDueAsync(); }
        Assert.Equal(1, _db.CountSnapshots("status"));

        _router.WanIp = "192.168.1.40";
        Advance(TimeSpan.FromMinutes(3));
        await _collector.RunDueAsync();
        Assert.Equal(2, _db.CountSnapshots("status"));
        var latest = _db.LatestSnapshot<NetworkStatus>("status", out var lastSeen);
        Assert.Equal("192.168.1.40", latest!.Wan.Address!.ToString());
        Assert.Equal(_time.GetUtcNow(), lastSeen);
    }

    [Fact]
    public async Task Secrets_are_stored_with_their_flag()
    {
        await _collector.RunDueAsync();
        var config = _db.LatestSnapshot<ConfigSnapshot>("config", out _);
        var psk = config!.Sections.Single().Items.Single(i => i.Key == "psk");
        Assert.True(psk.IsSecret);
        Assert.Equal("secret-1", psk.Value);
    }

    [Fact]
    public async Task Devices_track_first_and_last_seen()
    {
        await _collector.RunDueAsync();
        var start = _time.GetUtcNow();
        _router.Clients.RemoveAt(1);
        Advance(TimeSpan.FromMinutes(3));
        await _collector.RunDueAsync();

        var devices = _db.Devices().ToDictionary(d => d.Mac);
        Assert.Equal(start, devices["AA:BB:CC:00:00:02"].LastSeen);
        Assert.Equal(_time.GetUtcNow(), devices["AA:BB:CC:00:00:01"].LastSeen);
        Assert.Equal(start, devices["AA:BB:CC:00:00:01"].FirstSeen);
        Assert.Equal("laptop", devices["AA:BB:CC:00:00:01"].Name);
    }

    [Fact]
    public async Task Logs_are_collected_incrementally_without_duplicates()
    {
        var t0 = new DateTimeOffset(2026, 11, 27, 18, 0, 0, TimeSpan.FromHours(9));
        LogEntry L(int sec, string msg) => new(t0.AddSeconds(sec), "SYSTEM", LogSeverity.Info, msg);
        _router.Logs = [L(0, "a"), L(1, "b"), L(1, "b"), L(2, "c")];
        await _collector.RunDueAsync();
        Assert.Equal(4, _db.Count("log_entry"));

        // New lines arrive, including another one in the newest stored second.
        _router.Logs.AddRange([L(2, "c2"), L(3, "d")]);
        Advance(TimeSpan.FromMinutes(15));
        await _collector.RunDueAsync();
        Assert.Equal(6, _db.Count("log_entry"));

        Advance(TimeSpan.FromMinutes(15));
        await _collector.RunDueAsync();
        Assert.Equal(6, _db.Count("log_entry"));
    }

    [Fact]
    public async Task Unsupported_capabilities_are_skipped()
    {
        _router.Capabilities = ConnectorCapabilities.Status | ConnectorCapabilities.Clients;
        await _collector.RunDueAsync();
        Assert.DoesNotContain("logs", _router.Calls);
        Assert.DoesNotContain("counters", _router.Calls);
        Assert.Equal("ok", _db.RecentPolls(1)[0].Outcome);
    }
}
