using Anoa.Connectors;
using Anoa.Core.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Anoa.Core.Collection;

/// <summary>How Anoa logs in to one satellite. <see cref="Url"/> overrides the address the main router reports for it.</summary>
public sealed record UnitLogin(string Username, string Password, Uri? Url = null);

/// <summary>Where satellite logins come from (the .env file in the server). Keyed by the unit's MAC, upper case with colons.</summary>
public interface IUnitLogins
{
    UnitLogin? For(string unitKey);

    /// <summary>The setting to add for <paramref name="unitKey"/>'s password, e.g. ROUTER_UNIT_A1B2C3D4E5F6_PASSWORD.</summary>
    string PasswordSetting(string unitKey);
}

public enum UnitPollState
{
    /// <summary>Not polled yet.</summary>
    Waiting,
    Ok,
    /// <summary>No password is set for it, so Anoa never tries to log in.</summary>
    NoPassword,
    /// <summary>The router rejected the password. Anoa stops trying until it restarts (after the .env file is fixed).</summary>
    Rejected,
    /// <summary>The router didn't answer. Anoa tries again later, waiting longer each time.</summary>
    Unreachable,
    /// <summary>Some other error. Anoa tries again later, waiting longer each time.</summary>
    Failed,
    /// <summary>The main router reports no address for it.</summary>
    NoAddress,
}

/// <summary>Where polling a satellite stands. <see cref="Setting"/> is the .env setting for its password.</summary>
public sealed record UnitStatus(string Key, string? Address, UnitPollState State, string Setting, DateTimeOffset? LastPollAt,
    DateTimeOffset? LastOkAt, string? LastError, DateTimeOffset? RetryAt);

/// <summary>
/// What one satellite returned in a poll. <see cref="OwnNodeId"/> is the satellite's id for itself in its own mesh view,
/// and <see cref="Mesh"/> is that view (its node ids differ from the main router's).
/// </summary>
public sealed record SatelliteData(string Key, string? OwnNodeId, IReadOnlyList<ClientSample>? Clients,
    IReadOnlyList<InterfaceCounters>? Counters, IReadOnlyList<LogEntry>? Logs, IReadOnlyList<MeshNode>? Mesh = null);

/// <summary>
/// Polls the satellites of an EasyMesh network. They are found in the main router's mesh list and keyed by MAC.
/// Each satellite has its own admin login (and its own single admin session), so each gets a short session per poll:
/// log in, read clients, counters and logs, log out. Satellites without a password are never contacted.
/// </summary>
/// <remarks>Each router reports signal only for the clients connected to it, so the satellites fill in the rest.</remarks>
public sealed class Satellites
{
    private readonly Func<Uri, UnitLogin, IRouterConnector> _connect;
    private readonly IUnitLogins _logins;
    private readonly TimeProvider _time;
    private readonly ILogger _log;
    private readonly Dictionary<string, Entry> _units = new(StringComparer.OrdinalIgnoreCase);
    private readonly Lock _lock = new();

    private sealed class Entry(string key)
    {
        public string Key { get; } = key;
        public string? Address;
        public UnitPollState State = UnitPollState.Waiting;
        public DateTimeOffset? LastPollAt, LastOkAt, RetryAt;
        public string? LastError;
        public int Failures;
    }

    public Satellites(Func<Uri, UnitLogin, IRouterConnector> connect, IUnitLogins logins, TimeProvider? time = null, ILogger<Satellites>? log = null)
    {
        _connect = connect;
        _logins = logins;
        _time = time ?? TimeProvider.System;
        _log = log ?? (ILogger)NullLogger.Instance;
    }

    private DateTimeOffset Now => _time.GetUtcNow();

    /// <summary>Longest wait between tries for a satellite that keeps failing.</summary>
    public static readonly TimeSpan MaxBackoff = TimeSpan.FromMinutes(30);

    /// <summary>The satellites in the latest mesh list, with how polling each one is going.</summary>
    public IReadOnlyList<UnitStatus> Status()
    {
        lock (_lock)
            return _units.Values.Select(e => new UnitStatus(e.Key, e.Address, e.State, _logins.PasswordSetting(e.Key),
                e.LastPollAt, e.LastOkAt, e.LastError, e.RetryAt)).ToList();
    }

    public UnitPollState? StateOf(string key)
    {
        lock (_lock) return _units.TryGetValue(key, out var e) ? e.State : null;
    }

    /// <summary>The agents in <paramref name="mesh"/> (the main router's view), keyed by MAC.</summary>
    public static IEnumerable<MeshNode> Agents(IReadOnlyList<MeshNode> mesh) =>
        mesh.Where(n => n.Role == MeshRole.Agent && n.Mac is { Length: > 0 });

    /// <summary>
    /// Polls every satellite in <paramref name="mesh"/> that has a password and isn't waiting to retry.
    /// <paramref name="logsSince"/> gives, per unit, the newest log time already stored.
    /// Failures are recorded per unit and never thrown, so a satellite can't fail the main poll.
    /// </summary>
    public async Task<IReadOnlyList<SatelliteData>> PollAsync(IReadOnlyList<MeshNode> mesh, CollectorJobs jobs,
        Func<string, DateTimeOffset?> logsSince, CancellationToken ct)
    {
        jobs &= CollectorJobs.Clients | CollectorJobs.Counters | CollectorJobs.Logs;
        var due = new List<(Entry Entry, Uri Url, UnitLogin Login)>();
        lock (_lock)
        {
            var agents = Agents(mesh).ToList();
            // Forget units that left the mesh; keep the state of the rest (a rejected password stays rejected).
            foreach (var gone in _units.Keys.Where(k => !agents.Any(a => AnoaDatabase.UnitKey(a) == k)).ToList()) _units.Remove(gone);
            foreach (var node in agents)
            {
                var key = AnoaDatabase.UnitKey(node);
                if (!_units.TryGetValue(key, out var e)) _units[key] = e = new Entry(key);
                var login = _logins.For(key);
                e.Address = login?.Url?.Host ?? node.Address?.ToString();
                if (login == null) { Set(e, UnitPollState.NoPassword, null); continue; }
                if (e.State == UnitPollState.NoPassword) e.State = UnitPollState.Waiting; // a password appeared
                if (e.State == UnitPollState.Rejected) continue;
                if (jobs == CollectorJobs.None || e.RetryAt is { } r && Now < r) continue;
                var url = login.Url ?? (node.Address is { } ip ? new Uri($"http://{(ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6 ? $"[{ip}]" : ip.ToString())}/") : null);
                if (url == null) { Set(e, UnitPollState.NoAddress, "The main router reports no address for this unit."); continue; }
                due.Add((e, url, login));
            }
        }

        var results = await Task.WhenAll(due.Select(d => PollOneAsync(d.Entry, d.Url, d.Login, jobs, logsSince, ct))).ConfigureAwait(false);
        return results.OfType<SatelliteData>().ToList();
    }

    private async Task<SatelliteData?> PollOneAsync(Entry e, Uri url, UnitLogin login, CollectorJobs jobs,
        Func<string, DateTimeOffset?> logsSince, CancellationToken ct)
    {
        var started = Now;
        try
        {
            var connector = _connect(url, login);
            var caps = connector.Capabilities;
            await using var s = await connector.OpenSessionAsync(ct).ConfigureAwait(false);
            IReadOnlyList<ClientSample>? clients = null;
            IReadOnlyList<InterfaceCounters>? counters = null;
            IReadOnlyList<LogEntry>? logs = null;
            string? own = null;
            IReadOnlyList<MeshNode>? mesh = null;
            if (jobs.HasFlag(CollectorJobs.Clients) && caps.HasFlag(ConnectorCapabilities.Clients))
            {
                clients = await s.GetClientsAsync(ct).ConfigureAwait(false);
                if (caps.HasFlag(ConnectorCapabilities.MeshNodes))
                {
                    mesh = await s.GetMeshNodesAsync(ct).ConfigureAwait(false);
                    own = mesh.FirstOrDefault(n => string.Equals(AnoaDatabase.UnitKey(n), e.Key, StringComparison.OrdinalIgnoreCase))?.Id;
                }
            }
            if (jobs.HasFlag(CollectorJobs.Counters) && caps.HasFlag(ConnectorCapabilities.Counters))
                counters = await s.GetCountersAsync(ct).ConfigureAwait(false);
            if (jobs.HasFlag(CollectorJobs.Logs) && caps.HasFlag(ConnectorCapabilities.Logs))
                logs = await s.GetLogsAsync(logsSince(e.Key)?.AddSeconds(-1), ct).ConfigureAwait(false);
            lock (_lock)
            {
                e.Failures = 0;
                e.RetryAt = null;
                e.LastPollAt = e.LastOkAt = started;
                Set(e, UnitPollState.Ok, null);
            }
            return new SatelliteData(e.Key, own, clients, counters, logs, mesh);
        }
        catch (RouterAuthenticationException ex)
        {
            _log.LogWarning("Satellite {Unit} rejected the login; not trying again until Anoa restarts. Check {Setting}.", e.Key, _logins.PasswordSetting(e.Key));
            lock (_lock) { e.LastPollAt = started; e.RetryAt = null; Set(e, UnitPollState.Rejected, ex.Message); }
        }
        catch (Exception ex) when (ex is RouterConnectorException or HttpRequestException or NotSupportedException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            lock (_lock)
            {
                e.Failures++;
                var backoff = TimeSpan.FromSeconds(Math.Min(MaxBackoff.TotalSeconds, 30 * Math.Pow(2, e.Failures - 1)));
                e.RetryAt = Now + backoff;
                e.LastPollAt = started;
                Set(e, ex is RouterUnreachableException or HttpRequestException or TaskCanceledException ? UnitPollState.Unreachable : UnitPollState.Failed,
                    $"{ex.GetType().Name}: {ex.Message}");
                _log.LogWarning("Satellite {Unit} poll failed ({Error}); trying again in {Backoff}.", e.Key, e.LastError, backoff);
            }
        }
        return null;
    }

    private static void Set(Entry e, UnitPollState state, string? error)
    {
        e.State = state;
        e.LastError = error;
    }

    /// <summary>
    /// Fills in signal and link rate that the main router doesn't report, from the satellite each client is connected to.
    /// The main router stays in charge of where its clients are; satellites only add detail for their own clients,
    /// and add clients the main router left out (see below).
    /// </summary>
    /// <remarks>
    /// On firmware 1.30 the main router can drop clients from its own list while they stay connected: once, after its
    /// 5 GHz radio re-associated, every 5 GHz client of the main unit vanished from it for hours. The satellites' mesh
    /// view kept listing them on the main unit, so a client a satellite lists on a known unit is kept online, on the
    /// main router's id for that unit. Clients on units the main router doesn't know are ignored.
    /// </remarks>
    public static IReadOnlyList<ClientSample> Merge(IReadOnlyList<ClientSample> main, IReadOnlyList<MeshNode> mesh,
        IEnumerable<SatelliteData> satellites)
    {
        var sats = satellites.ToList();
        var detail = new Dictionary<string, ClientSample>(StringComparer.OrdinalIgnoreCase);
        foreach (var sat in sats)
            foreach (var c in sat.Clients ?? [])
                // Only the satellite's own clients: it reports the others without signal, like the main router does.
                if ((sat.OwnNodeId == null || c.NodeId == sat.OwnNodeId) && (c.Signal != null || c.PhyRateMbps != null))
                    detail.TryAdd(c.Mac, c);
        var result = detail.Count == 0 ? main.ToList() : main.Select(c => detail.TryGetValue(c.Mac, out var d) && (c.Signal == null || c.PhyRateMbps == null)
            ? c with
            {
                Signal = c.Signal ?? d.Signal,
                SignalUnit = c.Signal != null ? c.SignalUnit : d.SignalUnit,
                PhyRateMbps = c.PhyRateMbps ?? d.PhyRateMbps,
            }
            : c).ToList();

        var listed = new HashSet<string>(main.Select(c => c.Mac), StringComparer.OrdinalIgnoreCase);
        var mainIds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var n in mesh) mainIds.TryAdd(AnoaDatabase.UnitKey(n), n.Id);
        foreach (var sat in sats)
        {
            if (sat.Clients == null || sat.Mesh == null) continue;
            var satKeys = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var n in sat.Mesh) satKeys.TryAdd(n.Id, AnoaDatabase.UnitKey(n));
            foreach (var c in sat.Clients)
            {
                if (c.NodeId is not { } satId || !satKeys.TryGetValue(satId, out var unit) || !mainIds.TryGetValue(unit, out var nodeId)) continue;
                if (!listed.Add(c.Mac)) continue;
                result.Add(c with
                {
                    NodeId = nodeId,
                    // A satellite keeps old addresses for clients of other units; better none than a wrong one.
                    Address = satId == sat.OwnNodeId && c.Address is { } a && !a.Equals(System.Net.IPAddress.Any) ? a : null,
                    Extra = [.. c.Extra, new NamedValue("listed_by", sat.Key)],
                });
            }
        }
        return result;
    }
}
