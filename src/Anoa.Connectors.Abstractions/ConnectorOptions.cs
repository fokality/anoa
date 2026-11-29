namespace Anoa.Connectors;

/// <summary>Settings passed to a connector factory. Bound from ROUTER_* environment variables.</summary>
public sealed class ConnectorOptions
{
    /// <summary>Base URL of the router, e.g. http://192.168.11.1 (ROUTER_URL).</summary>
    public required Uri BaseUri { get; init; }

    public required string Username { get; init; }

    public required string Password { get; init; }

    /// <summary>Time zone the router writes timestamps in. Defaults to the host's local zone.</summary>
    public TimeZoneInfo RouterTimeZone { get; init; } = TimeZoneInfo.Local;

    public TimeSpan RequestTimeout { get; init; } = TimeSpan.FromSeconds(15);

    /// <summary>Connector-specific settings (ROUTER_&lt;NAME&gt; variables), keyed case-insensitively.</summary>
    public IReadOnlyDictionary<string, string> Extra { get; init; } =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    public override string ToString() => $"{BaseUri} as {Username}";
}

/// <summary>Creates connectors. Anoa discovers factories and picks one by <see cref="ConnectorInfo.Id"/>.</summary>
public interface IRouterConnectorFactory
{
    ConnectorInfo Info { get; }

    IRouterConnector Create(ConnectorOptions options, HttpMessageHandler? handler = null);
}
