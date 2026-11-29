namespace Anoa.Connectors.Buffalo.Internal;

internal sealed class BuffaloSession(BuffaloHttpClient client, ConnectorOptions options, TimeProvider? time = null) : IRouterSession
{
    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly Dictionary<string, (CgiData Data, long At)> _cache = new(StringComparer.Ordinal);
    private bool _disposed;

    /// <summary>
    /// How long a page is reused. Long enough that calls within one poll share a fetch (clients and
    /// mesh nodes come from the same page), short enough that a session kept open between polls
    /// always sees fresh data.
    /// </summary>
    internal static readonly TimeSpan CacheLifetime = TimeSpan.FromSeconds(5);

    private async Task<CgiData> PageAsync(string page, CancellationToken ct)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_cache.TryGetValue(page, out var cached) && _time.GetElapsedTime(cached.At) < CacheLifetime) return cached.Data;
        var data = await client.LoadPageAsync(page, ct).ConfigureAwait(false);
        var evaluated = CgiEvaluator.Evaluate(data.Scripts);
        _cache[page] = (evaluated, _time.GetTimestamp());
        return evaluated;
    }

    public async Task<DeviceIdentity> GetIdentityAsync(CancellationToken cancellationToken = default) =>
        BuffaloMappers.MapIdentity(await PageAsync("info", cancellationToken).ConfigureAwait(false));

    public async Task<NetworkStatus> GetStatusAsync(CancellationToken cancellationToken = default) =>
        BuffaloMappers.MapStatus(await PageAsync("info", cancellationToken).ConfigureAwait(false), options.RouterTimeZone);

    public async Task<IReadOnlyList<ClientSample>> GetClientsAsync(CancellationToken cancellationToken = default) =>
        BuffaloMappers.MapClients(await PageAsync("easymesh_show_device", cancellationToken).ConfigureAwait(false));

    public async Task<IReadOnlyList<MeshNode>> GetMeshNodesAsync(CancellationToken cancellationToken = default)
    {
        var nodes = BuffaloMappers.MapMeshNodes(await PageAsync("easymesh_show_device", cancellationToken).ConfigureAwait(false));
        // The mesh data has no name or model for the controller (this router); the stock UI shows its model.
        if (nodes.Any(n => n.Role == MeshRole.Controller && n.Name == null))
        {
            var model = BuffaloMappers.MapIdentity(await PageAsync("info", cancellationToken).ConfigureAwait(false)).Model;
            nodes = nodes.Select(n => n.Role == MeshRole.Controller && n.Name == null ? n with { Name = model } : n).ToList();
        }
        return nodes;
    }

    public async Task<IReadOnlyList<InterfaceCounters>> GetCountersAsync(CancellationToken cancellationToken = default) =>
        BuffaloMappers.MapCounters(await PageAsync("packet", cancellationToken).ConfigureAwait(false));

    public async Task<IReadOnlyList<LogEntry>> GetLogsAsync(DateTimeOffset? since = null, CancellationToken cancellationToken = default) =>
        BuffaloMappers.MapLogs(await PageAsync("log_disp", cancellationToken).ConfigureAwait(false), options.RouterTimeZone, since);

    public async Task<ConfigSnapshot> GetConfigAsync(CancellationToken cancellationToken = default)
    {
        var info = await PageAsync("info", cancellationToken).ConfigureAwait(false);
        var log = await PageAsync("log_log", cancellationToken).ConfigureAwait(false);
        return BuffaloMappers.MapConfig([info, log]);
    }

    public Task LogoutAsync(CancellationToken cancellationToken = default) => client.LogoutAsync(cancellationToken);

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await client.LogoutAsync(cts.Token).ConfigureAwait(false);
        }
        catch (Exception e) when (e is RouterConnectorException or OperationCanceledException)
        {
            // The session may already be gone (timeout or someone else logged in). Nothing to release.
        }
        finally
        {
            client.Dispose();
        }
    }
}
