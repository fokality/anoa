// anoa-cli: reads a router once through a connector and prints what it sees.
// Usage: dotnet run --project src/Anoa.Cli -- [--env PATH] [--only status,clients,mesh,counters,logs,config] [--show-secrets]
// Reads ROUTER_TYPE, ROUTER_URL, ROUTER_USERNAME, ROUTER_PASSWORD from the environment or a .env file.

using System.Globalization;
using Anoa.Connectors;
using Anoa.Connectors.Buffalo;

var envPath = ".env";
var only = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
var showSecrets = false;
for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--env" when i + 1 < args.Length: envPath = args[++i]; break;
        case "--only" when i + 1 < args.Length: only.UnionWith(args[++i].Split(',', StringSplitOptions.RemoveEmptyEntries)); break;
        case "--show-secrets": showSecrets = true; break;
        default:
            Console.Error.WriteLine($"Unknown argument: {args[i]}");
            return 2;
    }
}
bool Want(string part) => only.Count == 0 || only.Contains(part);

var env = DotEnv.Load(envPath);
string Setting(string key) =>
    Environment.GetEnvironmentVariable(key) is { Length: > 0 } v ? v
    : env.TryGetValue(key, out var f) && f.Length > 0 ? f
    : throw new InvalidOperationException($"{key} is not set (environment or {envPath}).");

IRouterConnectorFactory[] factories = [new BuffaloConnectorFactory()];
var type = Environment.GetEnvironmentVariable("ROUTER_TYPE") ?? env.GetValueOrDefault("ROUTER_TYPE") ?? "buffalo";
var factory = factories.FirstOrDefault(f => f.Info.Id.Equals(type, StringComparison.OrdinalIgnoreCase));
if (factory == null)
{
    Console.Error.WriteLine($"Unknown ROUTER_TYPE '{type}'. Available: {string.Join(", ", factories.Select(f => f.Info.Id))}");
    return 2;
}

var connector = factory.Create(new ConnectorOptions
{
    BaseUri = new Uri(Setting("ROUTER_URL")),
    Username = Setting("ROUTER_USERNAME"),
    Password = Setting("ROUTER_PASSWORD"),
    RouterTimeZone = (Environment.GetEnvironmentVariable("ROUTER_TIMEZONE") ?? env.GetValueOrDefault("ROUTER_TIMEZONE")) is { Length: > 0 } tzId
        ? TimeZoneInfo.FindSystemTimeZoneById(tzId)
        : TimeZoneInfo.Local,
});

if (!showSecrets) Console.SetOut(new MaskingWriter(Console.Out));
Console.WriteLine($"{connector.Info.DisplayName} connector {connector.Info.Version} -> {connector.AdminUri}");
Console.WriteLine("Note: the router allows one admin session; this run logs out anyone using the router's web UI.\n");

try
{
    await using var session = await connector.OpenSessionAsync();

    if (Want("status"))
    {
        var id = await session.GetIdentityAsync();
        var s = await session.GetStatusAsync();
        Section("Device");
        Console.WriteLine($"  {id.Vendor} {id.Model}, firmware {id.FirmwareVersion}, mode {id.OperatingMode}, host {id.Hostname}");
        Section("Internet (WAN)");
        Console.WriteLine($"  connected={s.Wan.Connected} type={s.Wan.ConnectionType} ip={s.Wan.Address}/{s.Wan.SubnetMask} gw={s.Wan.Gateway} mtu={s.Wan.Mtu}");
        Console.WriteLine($"  dns={string.Join(", ", s.Wan.DnsServers)} lease {s.Wan.LeaseObtained:yyyy-MM-dd HH:mm} -> {s.Wan.LeaseExpires:yyyy-MM-dd HH:mm}");
        Section("LAN");
        Console.WriteLine($"  ip={s.Lan.Address}/{s.Lan.SubnetMask} dhcp={s.Lan.DhcpServerEnabled}");
        if (s.Ipv6 is { } v6)
        {
            Section("IPv6");
            Console.WriteLine($"  mode={v6.Mode} connected={v6.Connected} addr={string.Join(", ", v6.GlobalAddresses)} gw={v6.Gateway} dns={string.Join(", ", v6.DnsServers)}");
        }
    }

    if (Want("mesh"))
    {
        var nodes = await session.GetMeshNodesAsync();
        Section($"Mesh nodes ({nodes.Count})");
        foreach (var n in nodes)
            Console.WriteLine($"  #{n.Id} {n.Role,-10} {n.Name,-16} {n.Address,-15} {Mask(n.Mac)} backhaul={n.BackhaulBand} parent={n.ParentId ?? "-"}");
    }

    if (Want("clients"))
    {
        var clients = await session.GetClientsAsync();
        Section($"Clients ({clients.Count}: {string.Join(", ", clients.GroupBy(c => c.Band).Select(g => $"{g.Key} {g.Count()}"))})");
        foreach (var c in clients.OrderBy(c => c.NodeId).ThenBy(c => c.Band).ThenBy(c => c.Name))
            Console.WriteLine($"  {c.Name ?? "(unknown)",-22} {c.Address,-15} {Mask(c.Mac)} {c.Band,-7} signal={c.Signal?.ToString(CultureInfo.InvariantCulture) ?? "-",-4} node=#{c.NodeId}");
    }

    if (Want("counters"))
    {
        var counters = await session.GetCountersAsync();
        Section("Packet counters (since boot)");
        foreach (var c in counters)
            Console.WriteLine($"  {c.Interface,-12} tx={c.TxPackets,12} (err {c.TxErrors})  rx={c.RxPackets,12} (err {c.RxErrors})");
    }

    if (Want("logs"))
    {
        var logs = await session.GetLogsAsync();
        Section($"Logs ({logs.Count} entries, newest 15, DHCPS hidden)");
        foreach (var l in logs.Where(l => l.Category != "DHCPS").Take(15))
            Console.WriteLine($"  {l.Timestamp:yyyy-MM-dd HH:mm:ss} {l.Category,-9} {l.Severity,-7} {Trim(l.Message, 90)}");
        Console.WriteLine($"  by category: {string.Join(", ", logs.GroupBy(l => l.Category).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}"))}");
    }

    if (Want("config"))
    {
        var config = await session.GetConfigAsync();
        var items = config.Sections.SelectMany(s => s.Items).ToList();
        Section($"Config ({config.Sections.Count} sections, {items.Count} items, {items.Count(i => i.IsSecret)} secret)");
        foreach (var sec in config.Sections)
            Console.WriteLine($"  [{sec.Id}] {sec.Items.Count} items, e.g. {string.Join("; ", sec.Items.Where(i => !string.IsNullOrEmpty(i.Value)).Take(3).Select(i => showSecrets ? $"{i.Key} = {i.Value}" : i.ToString()))}");
        Console.WriteLine($"  secret keys: {string.Join(", ", items.Where(i => i.IsSecret).Select(i => i.Key).Take(12))}{(items.Count(i => i.IsSecret) > 12 ? ", ..." : "")}");
    }

    Console.WriteLine("\nLogging out.");
    return 0;
}
catch (RouterConnectorException e)
{
    Console.Error.WriteLine($"{e.GetType().Name}: {e.Message}");
    return 1;
}

static void Section(string title) => Console.WriteLine($"\n== {title} ==");
static string Trim(string s, int n) => s.Length <= n ? s : s[..n] + "…";
static string Mask(string? mac) => mac ?? "-";

/// <summary>
/// Masks identifiers in everything the CLI prints so output can be pasted into issues:
/// MAC addresses, MACs embedded in IPv6 addresses (EUI-64) and in AirStation names, and public IPv6 prefixes.
/// </summary>
sealed class MaskingWriter(TextWriter inner) : TextWriter
{
    private static readonly System.Text.RegularExpressions.Regex[] Patterns =
    [
        new("(?i)\\b([0-9a-f]{2}[:-][0-9a-f]{2}[:-][0-9a-f]{2})[:-][0-9a-f]{2}[:-][0-9a-f]{2}[:-][0-9a-f]{2}\\b"),
        new("(?i)\\b[0-9a-f]{1,4}:[0-9a-f]{0,2}ff:fe[0-9a-f]{2}:[0-9a-f]{1,4}\\b"),
        new("(?i)\\b(AP[0-9a-f]{6})[0-9a-f]{6}\\b"),
        new("(?i)\\b([23][0-9a-f]{3}:[0-9a-f]{1,4}):[0-9a-f]{1,4}:[0-9a-f]{1,4}(?=:)"),
    ];

    public override System.Text.Encoding Encoding => inner.Encoding;
    public override void Write(char value) => inner.Write(value);
    public override void WriteLine(string? value) => inner.WriteLine(Mask(value));
    public override void Write(string? value) => inner.Write(Mask(value));

    private static string? Mask(string? s)
    {
        if (s == null) return s;
        s = Patterns[0].Replace(s, "$1:xx:xx:xx");
        s = Patterns[1].Replace(s, "xxxx:xxff:fexx:xxxx");
        s = Patterns[2].Replace(s, "$1xxxxxx");
        return Patterns[3].Replace(s, "$1:xxxx:xxxx");
    }
}

static class DotEnv
{
    public static Dictionary<string, string> Load(string path)
    {
        var d = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!File.Exists(path)) return d;
        foreach (var raw in File.ReadAllLines(path))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            var i = line.IndexOf('=');
            if (i <= 0) continue;
            var v = line[(i + 1)..].Trim();
            if (v.Length >= 2 && (v[0] == '"' || v[0] == '\'') && v[^1] == v[0]) v = v[1..^1];
            d[line[..i].Trim()] = v;
        }
        return d;
    }
}
