using System.Net;

namespace Anoa.Connectors.Demo;

/// <summary>
/// A pretend router for development and screenshots (ROUTER_TYPE=demo). It needs no network and no login, so it never
/// touches a real router. Everything it reports is a pure function of time, so history can be generated for any moment
/// with <see cref="DemoNetwork"/>, and a live poll at the same time returns the same values.
/// </summary>
public sealed class DemoConnectorFactory : IRouterConnectorFactory, ILogInterpreter, IConfigCatalogue
{
    public static readonly ConnectorInfo ConnectorInfo = new(
        Id: "demo",
        DisplayName: "Demo router (generated data)",
        Version: typeof(DemoConnectorFactory).Assembly.GetName().Version?.ToString(3) ?? "0.0.0",
        TestedModels: []);

    public ConnectorInfo Info => ConnectorInfo;

    /// <summary>
    /// The main router, or the demo satellite when <see cref="ConnectorOptions.BaseUri"/> is its address (192.168.11.2).
    /// The satellite accepts any password except "wrong", so the rejected-password state can be tried out too.
    /// </summary>
    public IRouterConnector Create(ConnectorOptions options, HttpMessageHandler? handler = null) =>
        options.BaseUri.Host == DemoNetwork.SatelliteAddress
            ? new DemoConnector(options.RouterTimeZone, unit: DemoNetwork.SatelliteNode, password: options.Password)
            : new DemoConnector(options.RouterTimeZone);

    // The demo writes its log lines in the same formats as a Buffalo router.
    private static readonly System.Text.RegularExpressions.Regex Joined = new(
        @"^(?<iface>ath(?<radio>\d)\d*): Authenticated User - (?<mac>(?:[0-9a-f]{2}:){5}[0-9a-f]{2})");

    public LogEvent? Interpret(string category, string message)
    {
        if (Joined.Match(message) is { Success: true } m)
            return new LogEvent(LogEventKinds.WifiJoined, new Dictionary<string, string>
            {
                ["iface"] = m.Groups["iface"].Value,
                ["mac"] = m.Groups["mac"].Value,
                ["band"] = (m.Groups["radio"].Value == "0" ? Band.Ghz2_4 : Band.Ghz5).ToString(),
            });
        return IscDhcpdLog.Interpret(message);
    }

    public IReadOnlyList<string> BandMarkers(Band band) => band switch
    {
        Band.Ghz2_4 => ["ath0"],
        Band.Ghz5 => ["ath1"],
        _ => [],
    };

    private static LocalText L(string en, string ja) => new(en, ja);
    private static readonly LocalText Networks = L("Networks", "ネットワーク");
    private static readonly LocalText Connection = L("Connection", "接続");
    private static readonly LocalText Dhcp = L("DHCP server", "DHCP サーバー");

    private static readonly IReadOnlyDictionary<string, ConfigSetting> Catalogue = new Dictionary<string, ConfigSetting>
    {
        ["ssid_24g"] = new(ConfigGroups.WiFi, Networks, L("2.4 GHz network name", "2.4 GHz のネットワーク名"),
            L("Reaches furthest, but is the slowest band.", "最も遠くまで届きますが、最も遅い帯域です。"), Order: 0),
        ["ssid_5g"] = new(ConfigGroups.WiFi, Networks, L("5 GHz network name", "5 GHz のネットワーク名"), Order: 1),
        ["ssid_6g"] = new(ConfigGroups.WiFi, Networks, L("6 GHz network name", "6 GHz のネットワーク名"),
            L("Fastest, for nearby devices that support Wi-Fi 6E or 7.", "近くの Wi-Fi 6E/7 対応機器向けの最速の帯域です。"), Order: 2),
        ["wpa_psk"] = new(ConfigGroups.WiFi, Networks, L("Wi-Fi password", "Wi-Fi のパスワード"), Order: 3),
        ["channel_5g"] = new(ConfigGroups.WiFi, L("Channels", "チャンネル"), L("5 GHz channel", "5 GHz のチャンネル"),
            Format: ConfigFormat.Number, Order: 10),
        ["lan_ip"] = new(ConfigGroups.Lan, L("Router address", "ルーターのアドレス"), L("Router address", "ルーターのアドレス"),
            L("Open this address to reach the router's own settings page.", "このアドレスでルーターの設定画面を開けます。"), ConfigFormat.Address, Order: 0),
        ["dhcp_start"] = new(ConfigGroups.Lan, Dhcp, L("First address handed out", "割り当て開始アドレス"), Format: ConfigFormat.Address, Order: 10),
        ["dhcp_count"] = new(ConfigGroups.Lan, Dhcp, L("Addresses handed out", "割り当て数"), Format: ConfigFormat.Number, Unit: "addresses", Order: 11),
        ["wan_mode"] = new(ConfigGroups.Internet, Connection, L("How the router gets its internet address", "インターネット側アドレスの取得方法"),
            Format: ConfigFormat.Choice, Choices: new Dictionary<string, LocalText>
            {
                ["dhcp"] = L("Automatic (DHCP)", "自動取得（DHCP）"),
                ["pppoe"] = L("PPPoE", "PPPoE"),
            }, Order: 0),
        ["ipv6_mode"] = new(ConfigGroups.Internet, Connection, L("IPv6", "IPv6"),
            L("ND proxy passes the provider's IPv6 addresses through to your devices.", "ND プロキシは、プロバイダーの IPv6 アドレスを機器へそのまま渡します。"),
            ConfigFormat.Choice, Choices: new Dictionary<string, LocalText> { ["nd-proxy"] = L("ND proxy", "ND プロキシ") }, Order: 1),
        ["ppp_password"] = new(ConfigGroups.Internet, L("PPPoE", "PPPoE"), L("PPPoE password", "PPPoE のパスワード"), Order: 10),
    };

    public ConfigSetting? Describe(string section, string key) => Catalogue.GetValueOrDefault(key);
}

/// <param name="unit">The mesh node this connector plays: the main router, or the satellite.</param>
public sealed class DemoConnector(TimeZoneInfo timeZone, TimeProvider? time = null, string unit = DemoNetwork.MainNode, string? password = null)
    : IRouterConnector
{
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    public ConnectorInfo Info => DemoConnectorFactory.ConnectorInfo;

    public ConnectorCapabilities Capabilities =>
        ConnectorCapabilities.Identity | ConnectorCapabilities.Status | ConnectorCapabilities.Clients | ConnectorCapabilities.MeshNodes |
        ConnectorCapabilities.Counters | ConnectorCapabilities.Logs | ConnectorCapabilities.Config;

    /// <summary>A reserved, never-resolving host: the demo has no admin UI.</summary>
    public Uri AdminUri { get; } = new("http://router.demo.invalid/");

    public Task<IRouterSession> OpenSessionAsync(CancellationToken cancellationToken = default) => password == "wrong"
        ? Task.FromException<IRouterSession>(new RouterAuthenticationException("The router rejected the login."))
        : Task.FromResult<IRouterSession>(new DemoSession(new DemoNetwork(timeZone), _time, unit));

    private sealed class DemoSession(DemoNetwork net, TimeProvider time, string unit) : IRouterSession
    {
        private DateTimeOffset Now => time.GetUtcNow();
        public Task<DeviceIdentity> GetIdentityAsync(CancellationToken ct = default) => Task.FromResult(DemoNetwork.Identity);
        public Task<NetworkStatus> GetStatusAsync(CancellationToken ct = default) => Task.FromResult(net.Status(Now));
        public Task<IReadOnlyList<ClientSample>> GetClientsAsync(CancellationToken ct = default) => Task.FromResult(net.Clients(Now, unit));
        public Task<IReadOnlyList<MeshNode>> GetMeshNodesAsync(CancellationToken ct = default) => Task.FromResult(DemoNetwork.MeshNodes);
        public Task<IReadOnlyList<InterfaceCounters>> GetCountersAsync(CancellationToken ct = default) => Task.FromResult(net.Counters(Now, unit));
        public Task<IReadOnlyList<LogEntry>> GetLogsAsync(DateTimeOffset? since = null, CancellationToken ct = default) =>
            Task.FromResult(net.Logs(since ?? Now.AddDays(-1), Now, unit));
        public Task<ConfigSnapshot> GetConfigAsync(CancellationToken ct = default) => Task.FromResult(DemoNetwork.Config);
        public Task LogoutAsync(CancellationToken ct = default) => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}

/// <summary>A small home network whose devices come and go on a daily rhythm. All addresses are documentation or private ranges.</summary>
public sealed class DemoNetwork(TimeZoneInfo timeZone)
{
    private sealed record Device(string Mac, string? Name, Band Band, string Node, int Ip, int BaseSignal, Func<double, DayOfWeek, bool> Online);

    // Hours are local time. Mostly locally administered MACs (x2:...) so nothing collides with real hardware. The last two
    // use real maker prefixes and send no name, like many appliances, so the device hints (maker, likely kind) have something to show.
    private static readonly Device[] Devices =
    [
        new("02:A0:00:00:00:01", "Living room TV", Band.Wired, "main", 10, 0, (_, _) => true),
        new("02:A0:00:00:00:02", "NAS", Band.Wired, "main", 11, 0, (_, _) => true),
        new("02:A0:00:00:00:03", "Desk PC", Band.Wired, "upstairs", 12, 0, (h, d) => !IsWeekend(d) ? h is >= 8 and < 23 : h is >= 10 and < 24),
        new("02:A0:00:00:00:04", "Laptop", Band.Ghz6, "upstairs", 20, 52, (h, d) => h is >= 7.5 and < 23.5),
        new("02:A0:00:00:00:05", "Kitchen speaker", Band.Ghz2_4, "main", 21, 38, (_, _) => true),
        new("02:A0:00:00:00:06", "Printer", Band.Ghz2_4, "upstairs", 22, 30, (h, _) => h is >= 6 and < 22),
        new("02:A0:00:00:00:07", "Robot vacuum", Band.Ghz2_4, "main", 23, 34, (h, d) => d is DayOfWeek.Monday or DayOfWeek.Thursday ? h is >= 10 and < 11.5 : h is >= 0 and < 24),
        new("02:A0:00:00:00:08", "Tablet", Band.Ghz5, "main", 24, 47, (h, _) => h is >= 18 and < 22.5),
        new("02:A0:00:00:00:09", "Game console", Band.Ghz5, "main", 25, 50, (h, d) => IsWeekend(d) ? h is >= 13 and < 23 : h is >= 19 and < 22),
        new("02:A0:00:00:00:0A", "Thermostat", Band.Ghz2_4, "upstairs", 26, 28, (_, _) => true),
        new("02:A0:00:00:00:0B", "Doorbell camera", Band.Ghz2_4, "main", 27, 25, (_, _) => true),
        new("0A:3B:00:00:00:0C", "Phone", Band.Ghz5, "main", 30, 45, (h, d) => IsWeekend(d) ? h is >= 0 and < 24 && !(h is >= 14 and < 17) : !(h is >= 8.5 and < 18.5)),
        new("1E:4C:00:00:00:0D", "Partner's phone", Band.Ghz5, "upstairs", 31, 42, (h, d) => !(h is >= 9 and < 17.5) || IsWeekend(d)),
        new("02:A0:00:00:00:0E", "Smart plug", Band.Ghz2_4, "upstairs", 28, 22, (_, _) => true),
        new("5A:5D:00:00:00:0F", "Guest phone", Band.Ghz5, "main", 40, 44, (h, d) => d == DayOfWeek.Saturday && h is >= 15 and < 21),
        new("00:80:4F:00:00:10", null, Band.Ghz2_4, "main", 29, 26, (_, _) => true),
        new("00:4B:12:00:00:11", null, Band.Ghz2_4, "upstairs", 33, 19, (_, _) => true),
    ];

    private static bool IsWeekend(DayOfWeek d) => d is DayOfWeek.Saturday or DayOfWeek.Sunday;

    public static readonly DeviceIdentity Identity = new("Anoa", "Demo Router", "1.0 (demo)", "demo-router", "router", []);

    public const string MainNode = "main";
    public const string SatelliteNode = "upstairs";
    public const string SatelliteAddress = "192.168.11.2";

    public static readonly IReadOnlyList<MeshNode> MeshNodes =
    [
        new(MainNode, "Living room", "02:A0:00:00:FF:01", IPAddress.Parse("192.168.11.1"), MeshRole.Controller, null, Band.Unknown, []),
        new(SatelliteNode, "Upstairs", "02:A0:00:00:FF:02", IPAddress.Parse(SatelliteAddress), MeshRole.Agent, MainNode, Band.Ghz6, []),
    ];

    public static readonly ConfigSnapshot Config = new(
    [
        new ConfigSection("wifi", "Wi-Fi",
        [
            new NamedValue("ssid_24g", "anoa-demo", Label: "2.4 GHz network name"),
            new NamedValue("ssid_5g", "anoa-demo", Label: "5 GHz network name"),
            new NamedValue("ssid_6g", "anoa-demo-6g", Label: "6 GHz network name"),
            new NamedValue("wpa_psk", "correct-horse-battery-staple", IsSecret: true, Label: "Wi-Fi password"),
            new NamedValue("channel_5g", "36", Label: "5 GHz channel"),
        ], []),
        new ConfigSection("lan", "LAN",
        [
            new NamedValue("lan_ip", "192.168.11.1", Label: "Router address"),
            new NamedValue("dhcp_start", "192.168.11.2", Label: "DHCP pool start"),
            new NamedValue("dhcp_count", "64", Label: "DHCP pool size"),
        ], []),
        new ConfigSection("wan", "Internet",
        [
            new NamedValue("wan_mode", "dhcp", Label: "Connection type"),
            new NamedValue("ipv6_mode", "nd-proxy", Label: "IPv6 mode"),
            new NamedValue("ppp_password", "", IsSecret: true, Label: "PPPoE password"),
        ], []),
    ]);

    private double LocalHour(DateTimeOffset t, out DayOfWeek day)
    {
        var local = TimeZoneInfo.ConvertTime(t, timeZone);
        day = local.DayOfWeek;
        return local.Hour + local.Minute / 60.0;
    }

    /// <summary>The WAN lease renews daily at 04:00 UTC, so status only changes once a day.</summary>
    private static DateTimeOffset LeaseStart(DateTimeOffset t)
    {
        var day = new DateTimeOffset(t.UtcDateTime.Date, TimeSpan.Zero).AddHours(4);
        return day > t ? day.AddDays(-1) : day;
    }

    public NetworkStatus Status(DateTimeOffset t) => new(
        new WanStatus(true, "DHCP", IPAddress.Parse("192.168.1.20"), "255.255.255.0", IPAddress.Parse("192.168.1.1"),
            [IPAddress.Parse("1.1.1.1"), IPAddress.Parse("1.0.0.1")], 1500, LeaseStart(t), LeaseStart(t).AddDays(1)),
        new LanStatus(IPAddress.Parse("192.168.11.1"), "255.255.255.0", true),
        new Ipv6Status("ND proxy", true, ["2001:db8:0:1::1/64"], IPAddress.Parse("fe80::1"), [IPAddress.Parse("2606:4700:4700::1111")]),
        []);

    /// <summary>
    /// Online clients. Like a Buffalo, a router reports signal and link rate only for clients connected to it, so
    /// <paramref name="view"/> (a node id) leaves them out for the others; null gives the full picture.
    /// </summary>
    public IReadOnlyList<ClientSample> Clients(DateTimeOffset t, string? view = null)
    {
        var hour = LocalHour(t, out var day);
        var list = new List<ClientSample>();
        foreach (var d in Devices)
        {
            if (!d.Online(hour, day)) continue;
            int? signal = null;
            if (d.Band != Band.Wired)
            {
                // A slow daily swing plus a little noise per poll.
                var swing = Math.Sin((hour / 24 + Noise(d.Mac, 0)) * 2 * Math.PI) * 4;
                signal = Math.Clamp((int)Math.Round(d.BaseSignal + swing + (Noise(d.Mac, t.ToUnixTimeSeconds() / 60) - 0.5) * 6), 5, 70);
            }
            int? rate = d.Band == Band.Wired ? 1000 : 300 + d.BaseSignal * 10;
            if (view != null && view != d.Node) signal = rate = null;
            list.Add(new ClientSample(d.Mac, d.Name, IPAddress.Parse($"192.168.11.{d.Ip}"), d.Band, signal,
                signal == null ? SignalUnit.None : SignalUnit.Rssi, rate, d.Node,
                [new NamedValue("link_type", d.Band == Band.Wired ? "wired" : "wifi")]));
        }
        return list;
    }

    /// <summary>Packet counters of the main router, or of the satellite when <paramref name="unit"/> is its node id.</summary>
    public IReadOnlyList<InterfaceCounters> Counters(DateTimeOffset t, string unit = MainNode)
    {
        // Cumulative since an arbitrary boot time, plus a daily swing (its integral, so totals never go down).
        var s = (t - new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)).TotalSeconds;
        var day = 86400.0;
        double Total(double pps) => pps * (s - 0.6 * day / (2 * Math.PI) * Math.Cos(2 * Math.PI * (s / day - 0.3)));
        InterfaceCounters C(string name, Band band, double pps, double errPerHour) =>
            new(name, band, (long)Total(pps), (long)(s / 3600 * errPerHour * 0.3), (long)Total(pps * 1.4), (long)(s / 3600 * errPerHour), null, null);
        if (unit == SatelliteNode)
            return
            [
                C("wan", Band.Wired, 0, 0), C("lan1", Band.Wired, 60, 0), C("lan2", Band.Wired, 0, 0), C("lan3", Band.Wired, 0, 0),
                C("wifi-2.4ghz", Band.Ghz2_4, 12, 3), C("wifi-5ghz", Band.Ghz5, 45, 0), C("wifi-6ghz", Band.Ghz6, 130, 0),
            ];
        return
        [
            C("wan", Band.Wired, 220, 0), C("lan1", Band.Wired, 140, 0), C("lan2", Band.Wired, 20, 0), C("lan3", Band.Wired, 0, 0),
            C("wifi-2.4ghz", Band.Ghz2_4, 35, 6), C("wifi-5ghz", Band.Ghz5, 120, 18), C("wifi-6ghz", Band.Ghz6, 60, 2),
        ];
    }

    /// <summary>Log lines between <paramref name="from"/> and <paramref name="to"/>, newest first: DHCP renewals every 30 min per wireless device, plus Wi-Fi joins.</summary>
    /// <remarks>
    /// Each router logs Wi-Fi joins on itself. Only the main router (<paramref name="unit"/> null or <see cref="MainNode"/>)
    /// hands out addresses, so the DHCP lines are all in its log.
    /// </remarks>
    public IReadOnlyList<LogEntry> Logs(DateTimeOffset from, DateTimeOffset to, string unit = MainNode)
    {
        var list = new List<LogEntry>();
        var slot = TimeSpan.FromMinutes(15);
        var start = new DateTimeOffset(from.UtcTicks - from.UtcTicks % slot.Ticks + slot.Ticks, TimeSpan.Zero);
        for (var t = start; t <= to; t += slot)
        {
            var hour = LocalHour(t, out var day);
            var prevHour = LocalHour(t - slot, out var prevDay);
            foreach (var d in Devices)
            {
                bool now = d.Online(hour, day), before = d.Online(prevHour, prevDay);
                var at = t.AddSeconds((int)(Noise(d.Mac, t.ToUnixTimeSeconds()) * 600));
                if (at <= from || at > to) continue;
                if (now && !before && d.Band != Band.Wired && d.Node == unit)
                    list.Add(new LogEntry(at, "AUTH", LogSeverity.Notice, $"ath{(d.Band == Band.Ghz2_4 ? 0 : 1)}: Authenticated User - {d.Mac.ToLowerInvariant()}"));
                if (now && t.Minute % 30 == 0 && unit == MainNode)
                    list.Add(new LogEntry(at, "DHCPS", LogSeverity.Debug, $"DHCPACK on 192.168.11.{d.Ip} to {d.Mac.ToLowerInvariant()}{(d.Name is null ? "" : $" ({d.Name})")} via br-lan"));
            }
            if (t.Hour == 3 && t.Minute == 0)
                list.Add(new LogEntry(t, "NTP", LogSeverity.Debug, "Time synchronized with ntp.nict.jp"));
        }
        list.Sort((a, b) => b.Timestamp.CompareTo(a.Timestamp));
        return list;
    }

    /// <summary>Deterministic value in [0, 1) for a key and a number.</summary>
    private static double Noise(string key, long n)
    {
        // FNV-1a of the key (string.GetHashCode changes per process), mixed with n.
        var h = 14695981039346656037UL;
        foreach (var ch in key) { h ^= ch; h *= 1099511628211UL; }
        h ^= (ulong)n * 0x9E3779B97F4A7C15UL;
        h ^= h >> 33; h *= 0xFF51AFD7ED558CCDUL; h ^= h >> 33; h *= 0xC4CEB9FE1A85EC53UL; h ^= h >> 33;
        return (h >> 11) / (double)(1UL << 53);
    }
}
