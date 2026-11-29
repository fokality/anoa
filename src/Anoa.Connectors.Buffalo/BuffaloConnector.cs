using Anoa.Connectors.Buffalo.Internal;

namespace Anoa.Connectors.Buffalo;

/// <summary>
/// Connector for Buffalo AirStation routers with the Arcadyan-based web UI
/// (tested on WNR-5400XE6P firmware 1.30). Read-only.
/// </summary>
public sealed class BuffaloConnector : IRouterConnector
{
    private readonly ConnectorOptions _options;
    private readonly HttpMessageHandler? _handler;
    private readonly TimeProvider _time;

    public BuffaloConnector(ConnectorOptions options, HttpMessageHandler? handler = null, TimeProvider? time = null)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _handler = handler;
        _time = time ?? TimeProvider.System;
    }

    public ConnectorInfo Info => BuffaloConnectorFactory.ConnectorInfo;

    public ConnectorCapabilities Capabilities =>
        ConnectorCapabilities.Identity | ConnectorCapabilities.Status | ConnectorCapabilities.Clients |
        ConnectorCapabilities.MeshNodes | ConnectorCapabilities.Counters | ConnectorCapabilities.Logs |
        ConnectorCapabilities.Config;

    public Uri AdminUri => _options.BaseUri;

    public async Task<IRouterSession> OpenSessionAsync(CancellationToken cancellationToken = default)
    {
        var client = new BuffaloHttpClient(_options, _handler);
        try
        {
            await client.LoginAsync(cancellationToken).ConfigureAwait(false);
            return new BuffaloSession(client, _options, _time);
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }
}
