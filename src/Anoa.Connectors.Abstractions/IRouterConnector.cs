namespace Anoa.Connectors;

/// <summary>
/// Entry point of a router connector plugin. One instance per configured router.
/// </summary>
/// <remarks>
/// Many consumer routers allow only one admin session at a time, and a new login ends the
/// previous one. Anoa therefore opens a short-lived <see cref="IRouterSession"/> per poll
/// and disposes it (which logs out) as soon as the poll is done.
/// </remarks>
public interface IRouterConnector
{
    ConnectorInfo Info { get; }

    /// <summary>The kinds of data this connector can provide. Anoa only polls these.</summary>
    ConnectorCapabilities Capabilities { get; }

    /// <summary>URL of the router's own admin UI, for the "Open router admin" link.</summary>
    Uri AdminUri { get; }

    /// <summary>Logs in and returns a session. Disposing the session logs out.</summary>
    /// <exception cref="RouterAuthenticationException">The credentials were rejected.</exception>
    /// <exception cref="RouterUnreachableException">The router could not be reached.</exception>
    Task<IRouterSession> OpenSessionAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// A logged-in session with the router. Methods for capabilities the connector does not
/// declare throw <see cref="NotSupportedException"/>.
/// </summary>
/// <remarks>
/// Every call must return current data from the router. Anoa keeps a session open between polls
/// in boost mode, so a session must not cache responses for longer than a few seconds.
/// </remarks>
/// <exception cref="RouterSessionLostException">
/// Any method can throw this when the router ended the session, for example because
/// someone else logged in to the router admin.
/// </exception>
public interface IRouterSession : IAsyncDisposable
{
    Task<DeviceIdentity> GetIdentityAsync(CancellationToken cancellationToken = default);

    Task<NetworkStatus> GetStatusAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ClientSample>> GetClientsAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MeshNode>> GetMeshNodesAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<InterfaceCounters>> GetCountersAsync(CancellationToken cancellationToken = default);

    /// <summary>Log entries, newest first. When <paramref name="since"/> is set, only newer entries.</summary>
    Task<IReadOnlyList<LogEntry>> GetLogsAsync(DateTimeOffset? since = null, CancellationToken cancellationToken = default);

    Task<ConfigSnapshot> GetConfigAsync(CancellationToken cancellationToken = default);

    /// <summary>Logs out. Safe to call more than once. <see cref="IAsyncDisposable.DisposeAsync"/> calls it too.</summary>
    Task LogoutAsync(CancellationToken cancellationToken = default);
}
