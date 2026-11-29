using System.Net;
using Anoa.Connectors;

namespace Anoa.Core.Tests;

internal sealed class FakeConnector : IRouterConnector
{
    public int Logins { get; private set; }
    public int Logouts { get; private set; }
    public int OpenSessions => Logins - Logouts;
    public Exception? FailLoginWith { get; set; }
    public List<ClientSample> Clients { get; set; } = [Client("AA:BB:CC:00:00:01", "laptop", Band.Ghz5, 60), Client("AA:BB:CC:00:00:02", "tv", Band.Wired, null)];
    public List<LogEntry> Logs { get; set; } = [];
    public List<MeshNode> Mesh { get; set; } = [new MeshNode("1", "R1", "AA:BB:CC:00:00:FF", null, MeshRole.Controller, null, Band.Unknown, [])];
    public string WanIp { get; set; } = "192.168.1.39";
    public string WifiKey { get; set; } = "secret-1";
    public long WanTx { get; set; } = 1000;
    public List<string> Calls { get; } = [];
    private FakeSession? _current;

    public ConnectorInfo Info { get; } = new("fake", "Fake router", "1.0", ["test"]);
    public ConnectorCapabilities Capabilities { get; set; } = (ConnectorCapabilities)0x7F;
    public Uri AdminUri { get; } = new("http://192.168.11.1/");

    /// <summary>Someone else logs in to the router: the current session stops working.</summary>
    public void TakeOver()
    {
        if (_current != null) _current.Lost = true;
    }

    public Task<IRouterSession> OpenSessionAsync(CancellationToken cancellationToken = default)
    {
        Calls.Add("login");
        if (FailLoginWith != null) throw FailLoginWith;
        if (_current != null) _current.Lost = true; // newest login wins
        Logins++;
        _current = new FakeSession(this);
        return Task.FromResult<IRouterSession>(_current);
    }

    public static ClientSample Client(string mac, string? name, Band band, int? signal, string node = "1") =>
        new(mac, name, IPAddress.Parse("192.168.11.10"), band, signal, signal == null ? SignalUnit.None : SignalUnit.Rssi, null, node, []);

    private sealed class FakeSession(FakeConnector c) : IRouterSession
    {
        public bool Lost { get; set; }
        private bool _disposed;

        private T Get<T>(string call, Func<T> f)
        {
            c.Calls.Add(call);
            if (Lost) throw new RouterSessionLostException("redirected to login");
            return f();
        }

        public Task<DeviceIdentity> GetIdentityAsync(CancellationToken ct = default) =>
            Task.FromResult(Get("identity", () => new DeviceIdentity("Fake", "R1", "1.0", "ap", "router", [])));

        public Task<NetworkStatus> GetStatusAsync(CancellationToken ct = default) =>
            Task.FromResult(Get("status", () => new NetworkStatus(
                new WanStatus(true, "DHCP", IPAddress.Parse(c.WanIp), "255.255.255.0", IPAddress.Parse("192.168.1.1"), [], 1500, null, null),
                new LanStatus(IPAddress.Parse("192.168.11.1"), "255.255.255.0", true), null, [])));

        public Task<IReadOnlyList<ClientSample>> GetClientsAsync(CancellationToken ct = default) =>
            Task.FromResult(Get("clients", () => (IReadOnlyList<ClientSample>)c.Clients.ToList()));

        public Task<IReadOnlyList<MeshNode>> GetMeshNodesAsync(CancellationToken ct = default) =>
            Task.FromResult(Get("mesh", () => (IReadOnlyList<MeshNode>)c.Mesh.ToList()));

        public Task<IReadOnlyList<InterfaceCounters>> GetCountersAsync(CancellationToken ct = default) =>
            Task.FromResult(Get("counters", () => (IReadOnlyList<InterfaceCounters>)[new InterfaceCounters("wan", Band.Wired, c.WanTx, 0, 2000, 0, null, null)]));

        public Task<IReadOnlyList<LogEntry>> GetLogsAsync(DateTimeOffset? since = null, CancellationToken ct = default) =>
            Task.FromResult(Get("logs", () => (IReadOnlyList<LogEntry>)c.Logs.Where(l => since == null || l.Timestamp > since)
                .OrderByDescending(l => l.Timestamp).ToList()));

        public Task<ConfigSnapshot> GetConfigAsync(CancellationToken ct = default) =>
            Task.FromResult(Get("config", () => new ConfigSnapshot([new ConfigSection("wifi", null,
                [new NamedValue("ssid", "home"), new NamedValue("psk", c.WifiKey, IsSecret: true)], [])])));

        public Task LogoutAsync(CancellationToken ct = default)
        {
            if (!_disposed && !Lost) { c.Logouts++; c.Calls.Add("logout"); }
            _disposed = true;
            return Task.CompletedTask;
        }

        public async ValueTask DisposeAsync() => await LogoutAsync();
    }
}
