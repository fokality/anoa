using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace Anoa.Connectors.Buffalo.Internal;

/// <summary>Maps evaluated data files to Anoa models. Pure functions, unit-tested against fixtures.</summary>
internal static partial class BuffaloMappers
{
    private static readonly string[] DateFormats = ["yyyy/MM/dd HH:mm:ss", "yyyy/M/d H:mm:ss"];

    public static DeviceIdentity MapIdentity(CgiData info)
    {
        var fw = info.Str("FirmwareVersion") ?? "";
        var m = FirmwareLine().Match(fw);
        var model = m.Success ? m.Groups[1].Value.Trim() : fw;
        var version = m.Success ? m.Groups[2].Value.Trim() : info.CfgValue("FirmwareVersion") ?? "";

        return new DeviceIdentity(
            Vendor: "Buffalo",
            Model: model,
            FirmwareVersion: version,
            Hostname: Blank(info.Str("host_name")) ?? Blank(info.CfgValue("DeviceName")),
            OperatingMode: Blank(info.Str("switch_mode")) ?? Blank(info.Str("switchmode")),
            Extra: Extras(
                ("lan_mac", NormalizeMac(info.CfgValue("LANMACAddress"))),
                ("wan_mac", NormalizeMac(info.Str("WanMAC"))),
                ("easymesh_enabled", info.Str("easymesh_enable")),
                ("band_steering_enabled", info.Str("bandsteering_enable"))));
    }

    public static NetworkStatus MapStatus(CgiData info, TimeZoneInfo tz)
    {
        var dns = new List<IPAddress>();
        if (info.CfgValue("wan_dns_auto") == "0")
        {
            AddIp(dns, info.CfgValue("InternetDNS1"));
            AddIp(dns, info.CfgValue("InternetDNS2"));
        }
        foreach (var s in Split(info.CfgValue("wan_dhcp_dns"))) AddIp(dns, s);

        var obtained = ParseLocal(info.Str("get_ip_time"), tz);
        DateTimeOffset? expires = obtained is { } o && long.TryParse(info.Str("lease_time"), out var secs) && secs > 0
            ? o.AddSeconds(secs)
            : null;

        var wan = new WanStatus(
            Connected: info.Str("wan_status") == "1",
            ConnectionType: Blank(info.Str("detect_proto")),
            Address: Ip(info.Str("WanIP")),
            SubnetMask: Blank(info.Str("WanMask")),
            Gateway: Ip(info.Str("WanGateway")),
            DnsServers: dns.Distinct().ToList(),
            Mtu: int.TryParse(info.CfgValue("InternetMtu"), out var mtu) ? mtu : null,
            LeaseObtained: obtained,
            LeaseExpires: expires);

        var lan = new LanStatus(
            Address: Ip(info.CfgValue("LanIPAddr")),
            SubnetMask: Blank(info.CfgValue("LanNetmask")),
            DhcpServerEnabled: info.CfgValue("id_DHCPSEnable") switch { "1" => true, "0" => false, _ => null });

        Ipv6Status? ipv6 = null;
        var mode = Blank(info.Str("ipv6_proto"));
        if (mode != null)
        {
            var global = Blank(info.Str("ipv6_global_address"))?.ToLowerInvariant();
            var prefix = Blank(info.Str("ipv6_global_address_prefixlen"));
            var v6dns = new List<IPAddress>();
            foreach (var s in Split(info.Str("ipv6_dns_list"))) AddIp(v6dns, s);
            ipv6 = new Ipv6Status(
                Mode: mode,
                Connected: global != null && !string.Equals(info.Str("ipv6_connection_status"), "disconnected", StringComparison.OrdinalIgnoreCase),
                GlobalAddresses: global == null ? [] : [prefix == null ? global : $"{global}/{prefix}"],
                Gateway: Ip(info.Str("ipv6_gw")),
                DnsServers: v6dns);
        }

        return new NetworkStatus(wan, lan, ipv6, Extras(
            ("internet_detect_status", info.Str("auto_detect_status")),
            ("wan_link_up", info.Str("wan_wired_link")),
            ("wan_link_speed_code", info.Str("wan_wired_speed")),
            ("ipv6_connection_status", info.Str("ipv6_connection_status")),
            ("lan_ipv6_config_type", info.Str("lan_ipv6_config_type"))));
    }

    public static IReadOnlyList<MeshNode> MapMeshNodes(CgiData mesh)
    {
        var devList = DevList(mesh);
        var models = (mesh.Vars.GetValueOrDefault("getmodelname") as List<object?> ?? [])
            .OfType<List<object?>>().Where(r => r.Count >= 2)
            .Select(r => (Mac: S(r[0]), Model: S(r[1]))).ToList();

        var result = new List<MeshNode>();
        foreach (var n in Rows(mesh, "dump_topology", "topology information"))
        {
            var mac = NormalizeMac(S(n.GetValueOrDefault("mac")));
            var id = S(n.GetValueOrDefault("id")) ?? mac ?? "";
            var parent = S(n.GetValueOrDefault("parent_id"));
            var role = S(n.GetValueOrDefault("role")) switch { "1" => MeshRole.Controller, "2" => MeshRole.Agent, _ => MeshRole.Standalone };
            var name = Blank(S(n.GetValueOrDefault("name")))
                ?? devList.FirstOrDefault(d => SameNode(d.Mac, mac) || SameNode(d.Mac2, mac)).Name;
            var model = models.FirstOrDefault(x => SameNode(x.Mac, mac)).Model;
            result.Add(new MeshNode(
                Id: id,
                Name: Blank(name) ?? Blank(model),
                Mac: mac,
                Address: Ip(S(n.GetValueOrDefault("ip"))),
                Role: role,
                ParentId: parent is null or "0" or "" ? null : parent,
                BackhaulBand: role == MeshRole.Controller ? Band.Unknown : BandOf(S(n.GetValueOrDefault("conn_type"))),
                Extra: Extras(("model", model), ("client_count", S(n.GetValueOrDefault("client_cnt"))))));
        }
        return result;
    }

    public static IReadOnlyList<ClientSample> MapClients(CgiData mesh)
    {
        var nodes = Rows(mesh, "dump_topology", "topology information")
            .Select(n => (Id: S(n.GetValueOrDefault("id")), Mac: S(n.GetValueOrDefault("mac")))).ToList();
        var devList = DevList(mesh);
        var raw = Rows(mesh, "dump_client", "topology client").ToList();

        var result = new List<ClientSample>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // The stock UI shows a client once; a client listed both wired and on Wi-Fi is shown as Wi-Fi.
        foreach (var c in raw.OrderBy(c => IsWifi(S(c.GetValueOrDefault("type"))) ? 0 : 1))
        {
            var mac = NormalizeMac(S(c.GetValueOrDefault("mac")));
            if (mac == null || IsJunkMac(mac) || IsMeshUnit(mac, nodes) || !seen.Add(mac)) continue;
            var type = S(c.GetValueOrDefault("type"));
            var dev = devList.FirstOrDefault(d => Eq(d.Mac, mac) || Eq(d.Mac2, mac));
            var name = Blank(S(c.GetValueOrDefault("name"))) ?? dev.Name;
            if (string.Equals(name, "Unknown", StringComparison.OrdinalIgnoreCase)) name = null;
            var rssi = int.TryParse(S(c.GetValueOrDefault("rssi")), out var r) && r > 0 && IsWifi(type) ? r : (int?)null;
            var phy = int.TryParse(S(c.GetValueOrDefault("phyrate")), out var p) && p > 0 ? p : (int?)null;
            var node = nodes.LastOrDefault(n => SameNode(n.Mac, S(c.GetValueOrDefault("dev_mac")))).Id;

            result.Add(new ClientSample(
                Mac: mac,
                Name: Blank(name),
                Address: Ip(S(c.GetValueOrDefault("ip"))) ?? Ip(dev.Ip),
                Band: BandOf(type),
                Signal: rssi,
                SignalUnit: rssi == null ? SignalUnit.None : SignalUnit.Rssi,
                PhyRateMbps: phy,
                NodeId: Blank(node),
                Extra: Extras(("link_type", type), ("rate_tx", dev.RateTx), ("rate_rx", dev.RateRx))));
        }
        return result;
    }

    /// <summary>packet_info rows are [tx ok, tx errors, rx ok, rx errors]. Indexes from packet.html.</summary>
    private static readonly (int Index, string Name, Band Band)[] PacketRows =
    [
        (4, "wan", Band.Wired),
        (3, "lan1", Band.Wired),
        (2, "lan2", Band.Wired),
        (1, "lan3", Band.Wired),
        (5, "wifi-2.4ghz", Band.Ghz2_4),
        (6, "wifi-5ghz", Band.Ghz5),
        (23, "wifi-6ghz", Band.Ghz6),
        (7, "wifi-guest", Band.Unknown),
    ];

    public static IReadOnlyList<InterfaceCounters> MapCounters(CgiData packet)
    {
        if (packet.Vars.GetValueOrDefault("packet_info") is not List<object?> rows)
            throw new RouterProtocolException("packet_info is missing from cgi_packet.js.");
        var result = new List<InterfaceCounters>();
        foreach (var (index, name, band) in PacketRows)
        {
            if (index >= rows.Count || rows[index] is not List<object?> r || r.Count < 4) continue;
            result.Add(new InterfaceCounters(name, band, L(r[0]), L(r[1]), L(r[2]), L(r[3]), null, null));
        }
        return result;
    }

    /// <summary>
    /// Until it reaches an NTP server after booting, the router's clock starts at 2025/01/01 00:00, so lines logged in that
    /// first minute or two carry that date. They would sort as ancient history, so they are dropped.
    /// </summary>
    private static readonly DateTimeOffset ClockSet = new(2025, 1, 2, 0, 0, 0, TimeSpan.Zero);

    public static IReadOnlyList<LogEntry> MapLogs(CgiData log, TimeZoneInfo tz, DateTimeOffset? since)
    {
        if (log.Vars.GetValueOrDefault("syslog") is not List<object?> rows)
            throw new RouterProtocolException("syslog is missing from cgi_log_disp.js.");
        var result = new List<LogEntry>(rows.Count);
        foreach (var row in rows.OfType<List<object?>>())
        {
            if (row.Count < 3) continue;
            if (ParseLocal(S(row[0]), tz) is not { } ts) continue;
            if (ts < ClockSet) continue;
            if (since is { } s && ts <= s) continue;
            var category = S(row[1])?.Trim() ?? "";
            var message = S(row[2])?.Trim() ?? "";
            result.Add(new LogEntry(ts, category, SeverityOf(category, message), message));
        }
        // Newest first; keep the router's order for entries with the same timestamp.
        return result.Select((e, i) => (e, i)).OrderByDescending(x => x.e.Timestamp).ThenBy(x => x.i).Select(x => x.e).ToList();
    }

    public static ConfigSnapshot MapConfig(IEnumerable<CgiData> pages)
    {
        // Data files repeat many settings, so each key is kept once, in the section that set it first.
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var sections = new List<ConfigSection>();
        foreach (var page in pages)
        {
            foreach (var group in page.Cfg.GroupBy(c => c.Script))
            {
                if (sections.Any(s => s.Id == group.Key)) continue;
                var items = new Dictionary<string, NamedValue>(StringComparer.Ordinal);
                foreach (var c in group)
                {
                    var key = c.Id is "" or "0" ? c.Name : c.Id;
                    if (items.ContainsKey(key) || seen.Add(key))
                        items[key] = new NamedValue(key, c.Value, Secrets.IsSecret(c.Name, c.Id), c.Name);
                }
                if (items.Count > 0)
                    sections.Add(new ConfigSection(group.Key, null, items.Values.OrderBy(i => i.Key, StringComparer.Ordinal).ToList(), []));
            }
        }
        return new ConfigSnapshot(sections);
    }

    private static LogSeverity SeverityOf(string category, string message)
    {
        if (ErrorWords().IsMatch(message)) return LogSeverity.Error;
        if (WarningWords().IsMatch(message)) return LogSeverity.Warning;
        return category switch
        {
            "DHCPS" or "DHCPC" or "NAT" or "NTP" => LogSeverity.Debug,
            "BOOT" or "CONFIGURE" or "AUTH" => LogSeverity.Notice,
            _ => LogSeverity.Info,
        };
    }

    // ---- helpers ----

    private readonly record struct DevRow(string? Name, string? Ip, string? Mac, string? Mac2, string? RateTx, string? RateRx);

    /// <summary>getdevlist rows: [index, name, ip, mac, mac2, tx rate, rx rate, ...].</summary>
    private static List<DevRow> DevList(CgiData mesh) =>
        (mesh.Vars.GetValueOrDefault("getdevlist") as List<object?> ?? [])
            .OfType<List<object?>>().Where(r => r.Count >= 5)
            .Select(r => new DevRow(S(r[1]), S(r[2]), NormalizeMac(S(r[3])), NormalizeMac(S(r[4])),
                r.Count > 5 ? S(r[5]) : null, r.Count > 6 ? S(r[6]) : null))
            .ToList();

    private static IEnumerable<Dictionary<string, object?>> Rows(CgiData data, string var, string key) =>
        data.Vars.GetValueOrDefault(var) is Dictionary<string, object?> d && d.GetValueOrDefault(key) is List<object?> list
            ? list.OfType<Dictionary<string, object?>>()
            : [];

    private static bool IsWifi(string? type) => type?.StartsWith("wifi", StringComparison.OrdinalIgnoreCase) == true;

    private static Band BandOf(string? type) => type?.ToLowerInvariant() switch
    {
        "wifi2" => Band.Ghz2_4,
        "wifi5" => Band.Ghz5,
        "wifi6" => Band.Ghz6,
        { } t when t.StartsWith("eth", StringComparison.Ordinal) => Band.Wired,
        _ => Band.Unknown,
    };

    /// <summary>The stock UI matches mesh nodes on characters 2..16 of the MAC (ignoring the first and last byte).</summary>
    private static bool SameNode(string? a, string? b)
    {
        if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b) || a.Length < 16 || b.Length < 16) return false;
        return string.Equals(a[2..16], b[2..16], StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Addresses no real client has, which the router lists anyway: all zeros, 00:00:00:12:34:56-style rows while it
    /// boots, and group addresses (the low bit of the first byte set), such as 33:33:00:00:00:01.
    /// </summary>
    internal static bool IsJunkMac(string mac) =>
        mac.StartsWith("00:00:00:", StringComparison.Ordinal) || (Convert.ToByte(mac[..2], 16) & 1) == 1;

    /// <summary>
    /// A mesh unit's own radio, listed as a client of another unit while it connects (its backhaul): same first five
    /// bytes as the unit's MAC, e.g. AA:BB:CC:00:20:16 for the unit AA:BB:CC:00:20:00.
    /// </summary>
    private static bool IsMeshUnit(string mac, IEnumerable<(string? Id, string? Mac)> nodes) =>
        nodes.Any(n => NormalizeMac(n.Mac) is { } unit && string.Equals(unit[..15], mac[..15], StringComparison.OrdinalIgnoreCase));

    private static bool Eq(string? a, string? b) =>
        !string.IsNullOrEmpty(a) && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    internal static string? NormalizeMac(string? mac)
    {
        if (string.IsNullOrWhiteSpace(mac)) return null;
        var hex = HexOnly().Replace(mac, "");
        return hex.Length == 12
            ? string.Join(':', Enumerable.Range(0, 6).Select(i => hex.Substring(i * 2, 2))).ToUpperInvariant()
            : null;
    }

    private static DateTimeOffset? ParseLocal(string? s, TimeZoneInfo tz)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        if (!DateTime.TryParseExact(s.Trim(), DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
            return null;
        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        if (tz.IsInvalidTime(local)) local = local.AddHours(1);
        return new DateTimeOffset(local, tz.GetUtcOffset(local));
    }

    private static string? S(object? v) => v switch
    {
        null => null,
        string s => s,
        double d => d.ToString(CultureInfo.InvariantCulture),
        bool b => b ? "true" : "false",
        _ => v.ToString(),
    };

    private static long? L(object? v) => v switch
    {
        double d => (long)d,
        string s when long.TryParse(s, out var l) => l,
        _ => null,
    };

    private static string? Blank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static IPAddress? Ip(string? s) =>
        IPAddress.TryParse(s?.Trim().Split('/')[0] ?? "", out var ip) ? ip : null;

    private static void AddIp(List<IPAddress> list, string? s)
    {
        if (Ip(s) is { } ip) list.Add(ip);
    }

    private static IEnumerable<string> Split(string? s) =>
        (s ?? "").Split([' ', ',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static IReadOnlyList<NamedValue> Extras(params (string Key, string? Value)[] items) =>
        items.Where(i => !string.IsNullOrWhiteSpace(i.Value)).Select(i => new NamedValue(i.Key, i.Value!.Trim())).ToList();

    [GeneratedRegex(@"^(.*?)\s+Version\s+(.*)$")]
    private static partial Regex FirmwareLine();

    [GeneratedRegex("[^0-9A-Fa-f]")]
    private static partial Regex HexOnly();

    [GeneratedRegex(@"\b(error|fail(ed|ure)?|cannot|can't|unable)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ErrorWords();

    [GeneratedRegex(@"\b(warn(ing)?|timeout|timed out|denied|refused|retry|down)\b", RegexOptions.IgnoreCase)]
    private static partial Regex WarningWords();
}
