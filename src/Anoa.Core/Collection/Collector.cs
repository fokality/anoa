using System.Globalization;
using Anoa.Connectors;
using Anoa.Core.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Anoa.Core.Collection;

/// <summary>
/// Polls the router through a connector and writes history to the database.
/// </summary>
/// <remarks>
/// Routers like the Buffalo allow only one admin session and the newest login wins, so:
/// <list type="bullet">
/// <item>Normal mode opens a session per poll and logs out straight after.</item>
/// <item>Boost mode keeps the session between polls. If it is lost between polls, someone else
/// logged in, and the collector pauses itself instead of kicking them out.</item>
/// <item>Pause logs out and stops polling until resumed or until the pause expires.</item>
/// </list>
/// </remarks>
public sealed class Collector : IAsyncDisposable
{
    internal const string IntervalKey = "collector.interval_seconds";
    internal const string ModeKey = "collector.mode";
    internal const string ModeUntilKey = "collector.mode_until";
    internal const string PauseReasonKey = "collector.pause_reason";

    public const string TakeoverReason = "Someone else logged in to the router admin.";

    private readonly IRouterConnector _connector;
    private readonly AnoaDatabase _db;
    private readonly TimeProvider _time;
    private readonly ILogger _log;
    private readonly CollectorOptions _options;
    private readonly Satellites? _satellites;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<CollectorJobs, DateTimeOffset> _lastRun = new();

    private IRouterSession? _held;
    private int _failures;
    private DateTimeOffset? _retryAt;
    private DateTimeOffset? _lastPollAt;
    private string? _lastOutcome;
    private string? _lastError;

    public Collector(IRouterConnector connector, AnoaDatabase db, TimeProvider? time = null,
        CollectorOptions? options = null, ILogger<Collector>? log = null, Satellites? satellites = null)
    {
        _connector = connector;
        _satellites = satellites;
        _db = db;
        _time = time ?? TimeProvider.System;
        _options = options ?? new CollectorOptions();
        _log = log ?? (ILogger)NullLogger.Instance;
    }

    private DateTimeOffset Now => _time.GetUtcNow();

    // ---- persisted settings ----

    public TimeSpan Interval =>
        int.TryParse(_db.GetSetting(IntervalKey), NumberStyles.Integer, CultureInfo.InvariantCulture, out var s)
            ? TimeSpan.FromSeconds(s) : _options.Interval;

    private (CollectorMode Mode, DateTimeOffset? Until, string? Reason) StoredMode()
    {
        var mode = Enum.TryParse<CollectorMode>(_db.GetSetting(ModeKey), out var m) ? m : CollectorMode.Normal;
        DateTimeOffset? until = long.TryParse(_db.GetSetting(ModeUntilKey), out var ms) ? AnoaDatabase.FromMs(ms) : null;
        return (mode, until, _db.GetSetting(PauseReasonKey));
    }

    private void StoreMode(CollectorMode mode, DateTimeOffset? until, string? reason)
    {
        _db.SetSetting(ModeKey, mode == CollectorMode.Normal ? null : mode.ToString());
        _db.SetSetting(ModeUntilKey, until is { } u ? AnoaDatabase.Ms(u).ToString(CultureInfo.InvariantCulture) : null);
        _db.SetSetting(PauseReasonKey, reason);
    }

    /// <summary>Current mode, after expiring a boost or pause that has run out.</summary>
    private (CollectorMode Mode, DateTimeOffset? Until, string? Reason) EffectiveMode()
    {
        var (mode, until, reason) = StoredMode();
        if (mode != CollectorMode.Normal && until is { } u && Now >= u)
        {
            _log.LogInformation("{Mode} ended at {Until}; back to normal polling.", mode, u);
            StoreMode(CollectorMode.Normal, null, null);
            return (CollectorMode.Normal, null, null);
        }
        return (mode, until, reason);
    }

    // ---- control ----

    public async Task SetIntervalAsync(TimeSpan interval, CancellationToken ct = default)
    {
        if (interval < CollectorOptions.MinInterval || interval > CollectorOptions.MaxInterval)
            throw new ArgumentOutOfRangeException(nameof(interval), $"Interval must be between {CollectorOptions.MinInterval} and {CollectorOptions.MaxInterval}.");
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try { _db.SetSetting(IntervalKey, ((int)interval.TotalSeconds).ToString(CultureInfo.InvariantCulture)); }
        finally { _gate.Release(); }
    }

    /// <summary>Faster polling for troubleshooting. Ends by itself after <paramref name="duration"/> (default 30 minutes).</summary>
    public async Task BoostAsync(TimeSpan? duration = null, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            StoreMode(CollectorMode.Boost, Now + (duration ?? _options.BoostDuration), null);
            _retryAt = null;
        }
        finally { _gate.Release(); }
    }

    /// <summary>Logs out and stops polling, e.g. while someone uses the router's own admin UI.</summary>
    public async Task PauseAsync(TimeSpan? duration = null, string? reason = null, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            StoreMode(CollectorMode.Paused, Now + (duration ?? _options.PauseDuration), reason ?? "Paused from Anoa.");
            await ReleaseSessionAsync().ConfigureAwait(false);
        }
        finally { _gate.Release(); }
    }

    /// <summary>Back to normal polling; the next poll runs straight away.</summary>
    public async Task ResumeAsync(CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            StoreMode(CollectorMode.Normal, null, null);
            await ReleaseSessionAsync().ConfigureAwait(false);
            _lastRun.Clear();
            _retryAt = null;
        }
        finally { _gate.Release(); }
    }

    public CollectorState GetState()
    {
        var (mode, until, reason) = EffectiveMode();
        return new CollectorState(mode, until, reason, Interval, _lastPollAt, _lastOutcome, _lastError,
            NextPollAt(mode), _held != null);
    }

    /// <summary>How polling each satellite is going; empty when the network has none or satellites aren't set up.</summary>
    public IReadOnlyList<UnitStatus> SatelliteStatus() => _satellites?.Status() ?? [];

    // ---- scheduling ----

    private (TimeSpan Fast, TimeSpan Slow) Intervals(CollectorMode mode) => mode == CollectorMode.Boost
        ? (_options.BoostInterval, _options.BoostSlowInterval)
        : (Interval, _options.SlowInterval);

    internal CollectorJobs DueJobs(CollectorMode mode)
    {
        if (mode == CollectorMode.Paused) return CollectorJobs.None;
        if (_retryAt is { } retry && Now < retry) return CollectorJobs.None;
        var (fast, slow) = Intervals(mode);
        var due = CollectorJobs.None;
        foreach (var job in new[] { CollectorJobs.Status, CollectorJobs.Clients, CollectorJobs.Counters, CollectorJobs.Logs, CollectorJobs.Config })
        {
            var every = (CollectorJobs.Slow & job) != 0 ? slow : fast;
            // Small tolerance so a tick that fires a moment early still counts.
            if (!_lastRun.TryGetValue(job, out var last) || Now - last >= every - TimeSpan.FromSeconds(1)) due |= job;
        }
        return due;
    }

    private DateTimeOffset? NextPollAt(CollectorMode mode)
    {
        if (mode == CollectorMode.Paused) return StoredMode().Until;
        if (_retryAt is { } retry && retry > Now) return retry;
        var (fast, slow) = Intervals(mode);
        if (_lastRun.Count == 0) return Now;
        var next = new[] { CollectorJobs.Status, CollectorJobs.Clients, CollectorJobs.Counters, CollectorJobs.Logs, CollectorJobs.Config }
            .Select(j => _lastRun.TryGetValue(j, out var last) ? last + ((CollectorJobs.Slow & j) != 0 ? slow : fast) : Now)
            .Min();
        return next < Now ? Now : next;
    }

    /// <summary>Runs whatever is due. Call it on a short timer (every few seconds).</summary>
    /// <returns>The jobs that ran, or <see cref="CollectorJobs.None"/>.</returns>
    public async Task<CollectorJobs> RunDueAsync(CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var (mode, _, _) = EffectiveMode();
            if (mode != CollectorMode.Boost && _held != null) await ReleaseSessionAsync().ConfigureAwait(false);
            var due = DueJobs(mode);
            if (due == CollectorJobs.None) return CollectorJobs.None;
            await PollAsync(mode, due, ct).ConfigureAwait(false);
            return due;
        }
        finally { _gate.Release(); }
    }

    private async Task PollAsync(CollectorMode mode, CollectorJobs jobs, CancellationToken ct)
    {
        var started = Now;
        var pollId = _db.StartPoll(started, mode.ToString(), Split(jobs).Select(j => j.ToString()));
        var reusedSession = _held != null;
        IRouterSession? session = _held;
        string outcome = "ok";
        string? error = null;

        try
        {
            session ??= await _connector.OpenSessionAsync(ct).ConfigureAwait(false);
            var at = Now;
            // Satellites come from the mesh list of the previous poll, so a new unit is picked up one poll after it appears.
            // Their failures are recorded per unit and never fail this poll.
            IReadOnlyList<SatelliteData> satellites = _satellites == null ? [] :
                await _satellites.PollAsync(_db.MeshNodesInLatestPoll(out _), jobs, _db.NewestLogTimestamp, ct).ConfigureAwait(false);
            foreach (var job in Split(jobs))
            {
                ct.ThrowIfCancellationRequested();
                await RunJobAsync(session, job, pollId, at, satellites, ct).ConfigureAwait(false);
                _lastRun[job] = started;
            }
            _failures = 0;
            _retryAt = null;
        }
        catch (RouterSessionLostException e) when (reusedSession)
        {
            // We held the session since the last poll and lost it: someone else logged in. Step aside.
            outcome = "paused";
            error = e.Message;
            _log.LogWarning("Router session taken over ({Message}); pausing.", e.Message);
            session = null;
            _held = null;
            StoreMode(CollectorMode.Paused, Now + _options.PauseDuration, TakeoverReason);
        }
        catch (Exception e) when (e is RouterConnectorException or NotSupportedException)
        {
            outcome = "failed";
            error = $"{e.GetType().Name}: {e.Message}";
            _failures++;
            var backoff = TimeSpan.FromSeconds(Math.Min(Interval.TotalSeconds, 15 * Math.Pow(2, _failures)));
            _retryAt = Now + backoff;
            _log.LogWarning("Poll failed ({Error}); retrying in {Backoff}.", error, backoff);
            if (e is RouterSessionLostException) { session = null; _held = null; }
        }
        finally
        {
            if (session != null)
            {
                if (mode == CollectorMode.Boost && outcome == "ok") _held = session;
                else
                {
                    _held = null;
                    await DisposeQuietlyAsync(session).ConfigureAwait(false);
                }
            }
            _db.FinishPoll(pollId, Now, outcome, error);
            _lastPollAt = started;
            _lastOutcome = outcome;
            _lastError = error;
        }
    }

    private async Task RunJobAsync(IRouterSession s, CollectorJobs job, long pollId, DateTimeOffset at,
        IReadOnlyList<SatelliteData> satellites, CancellationToken ct)
    {
        var caps = _connector.Capabilities;
        switch (job)
        {
            case CollectorJobs.Status:
                if (caps.HasFlag(ConnectorCapabilities.Identity))
                    _db.SaveSnapshot("identity", at, await s.GetIdentityAsync(ct).ConfigureAwait(false));
                if (caps.HasFlag(ConnectorCapabilities.Status))
                    _db.SaveSnapshot("status", at, await s.GetStatusAsync(ct).ConfigureAwait(false));
                break;
            case CollectorJobs.Clients:
            {
                IReadOnlyList<MeshNode> mesh = caps.HasFlag(ConnectorCapabilities.MeshNodes) ? await s.GetMeshNodesAsync(ct).ConfigureAwait(false) : [];
                if (caps.HasFlag(ConnectorCapabilities.Clients))
                    _db.SaveClients(pollId, at, Satellites.Merge(await s.GetClientsAsync(ct).ConfigureAwait(false), mesh, satellites));
                if (caps.HasFlag(ConnectorCapabilities.MeshNodes))
                    _db.SaveMeshNodes(pollId, at, mesh);
                break;
            }
            case CollectorJobs.Counters:
                if (caps.HasFlag(ConnectorCapabilities.Counters))
                    _db.SaveCounters(pollId, at, await s.GetCountersAsync(ct).ConfigureAwait(false));
                foreach (var sat in satellites)
                    if (sat.Counters is { } counters) _db.SaveCounters(pollId, at, counters, sat.Key);
                break;
            case CollectorJobs.Logs:
                if (caps.HasFlag(ConnectorCapabilities.Logs))
                {
                    // Re-read the newest stored second so lines that arrived within it aren't missed; duplicates are ignored.
                    var since = _db.NewestLogTimestamp()?.AddSeconds(-1);
                    _db.SaveLogs(await s.GetLogsAsync(since, ct).ConfigureAwait(false));
                }
                foreach (var sat in satellites)
                    if (sat.Logs is { } logs) _db.SaveLogs(logs, sat.Key);
                break;
            case CollectorJobs.Config:
                if (caps.HasFlag(ConnectorCapabilities.Config))
                    _db.SaveSnapshot("config", at, await s.GetConfigAsync(ct).ConfigureAwait(false));
                break;
        }
    }

    private static IEnumerable<CollectorJobs> Split(CollectorJobs jobs) =>
        new[] { CollectorJobs.Status, CollectorJobs.Clients, CollectorJobs.Counters, CollectorJobs.Logs, CollectorJobs.Config }
            .Where(j => (jobs & j) != 0);

    private async Task ReleaseSessionAsync()
    {
        if (_held is { } s)
        {
            _held = null;
            await DisposeQuietlyAsync(s).ConfigureAwait(false);
        }
    }

    private async Task DisposeQuietlyAsync(IRouterSession s)
    {
        try { await s.DisposeAsync().ConfigureAwait(false); }
        catch (Exception e) { _log.LogDebug(e, "Logout failed; the session was probably gone already."); }
    }

    public async ValueTask DisposeAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try { await ReleaseSessionAsync().ConfigureAwait(false); }
        finally { _gate.Release(); }
    }
}
