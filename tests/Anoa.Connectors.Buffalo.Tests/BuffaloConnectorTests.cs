using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Anoa.Connectors.Buffalo.Internal;

namespace Anoa.Connectors.Buffalo.Tests;

public class BuffaloConnectorTests
{
    static BuffaloConnectorTests() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    private static readonly TimeZoneInfo Tokyo = TimeZoneInfo.CreateCustomTimeZone("JST", TimeSpan.FromHours(9), "JST", "JST");

    private static (IRouterConnector Connector, FixtureRouter Router) Create(string password = "test-password")
    {
        var router = new FixtureRouter();
        var options = new ConnectorOptions
        {
            BaseUri = new Uri("http://192.168.11.1"),
            Username = FixtureRouter.Username,
            Password = password,
            RouterTimeZone = Tokyo,
        };
        return (new BuffaloConnectorFactory().Create(options, router), router);
    }

    [Fact]
    public void Factory_declares_buffalo_and_all_read_capabilities()
    {
        var (connector, _) = Create();
        Assert.Equal("buffalo", connector.Info.Id);
        Assert.True(connector.Capabilities.HasFlag(ConnectorCapabilities.Clients | ConnectorCapabilities.Logs | ConnectorCapabilities.Config));
        Assert.Equal(new Uri("http://192.168.11.1"), connector.AdminUri);
    }

    [Fact]
    public void Extracts_token_from_data_uri_image()
    {
        var html = Encoding.GetEncoding("euc-jp").GetString(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "fixtures/buffalo-fw130/login.html")));
        Assert.Equal(FixtureRouter.Token, BuffaloHttpClient.ExtractToken(html));
    }

    [Fact]
    public async Task Reads_identity_and_status()
    {
        var (connector, _) = Create();
        await using var session = await connector.OpenSessionAsync();

        var id = await session.GetIdentityAsync();
        Assert.Equal("Buffalo", id.Vendor);
        Assert.Equal("WNR-5400XE6P", id.Model);
        Assert.StartsWith("1.30", id.FirmwareVersion);
        Assert.Equal("router", id.OperatingMode);

        var status = await session.GetStatusAsync();
        Assert.True(status.Wan.Connected);
        Assert.Equal(IPAddress.Parse("192.168.1.39"), status.Wan.Address);
        Assert.Equal(IPAddress.Parse("192.168.1.1"), status.Wan.Gateway);
        Assert.Equal(["1.1.1.1", "1.0.0.1", "192.168.1.1"], status.Wan.DnsServers.Select(d => d.ToString()));
        Assert.Equal(1500, status.Wan.Mtu);
        Assert.Equal(new DateTimeOffset(2026, 11, 27, 17, 20, 14, TimeSpan.FromHours(9)), status.Wan.LeaseObtained);
        Assert.Equal(status.Wan.LeaseObtained!.Value.AddDays(1), status.Wan.LeaseExpires);
        Assert.Equal(IPAddress.Parse("192.168.11.1"), status.Lan.Address);
        Assert.True(status.Lan.DhcpServerEnabled);
        Assert.NotNull(status.Ipv6);
        Assert.Equal("proxy", status.Ipv6!.Mode);
        Assert.True(status.Ipv6.Connected);
        Assert.Single(status.Ipv6.GlobalAddresses);
        Assert.EndsWith("/64", status.Ipv6.GlobalAddresses[0]);
    }

    [Fact]
    public async Task Reads_mesh_nodes_and_clients()
    {
        var (connector, router) = Create();
        await using var session = await connector.OpenSessionAsync();

        var nodes = await session.GetMeshNodesAsync();
        Assert.Equal(2, nodes.Count);
        Assert.Equal(MeshRole.Controller, nodes[0].Role);
        Assert.Null(nodes[0].ParentId);
        Assert.Equal(MeshRole.Agent, nodes[1].Role);
        Assert.Equal(nodes[0].Id, nodes[1].ParentId);
        Assert.Equal(Band.Ghz6, nodes[1].BackhaulBand);
        Assert.Equal("WNR-5400XE6P", nodes[0].Name); // controller: no name in the data, falls back to the model

        var clients = await session.GetClientsAsync();
        Assert.Equal(14, clients.Count);
        Assert.Equal(6, clients.Count(c => c.Band == Band.Ghz2_4));
        Assert.Equal(5, clients.Count(c => c.Band == Band.Ghz5));
        Assert.Equal(3, clients.Count(c => c.Band == Band.Wired));
        Assert.Equal(11, clients.Count(c => c.NodeId == nodes[0].Id));
        Assert.Equal(3, clients.Count(c => c.NodeId == nodes[1].Id));
        Assert.All(clients, c => Assert.Matches("^([0-9A-F]{2}:){5}[0-9A-F]{2}$", c.Mac));
        Assert.All(clients.Where(c => c.Band == Band.Wired), c => Assert.Null(c.Signal));
        Assert.Contains(clients, c => c.Name == "device-01" && c.Signal > 0 && c.SignalUnit == SignalUnit.Rssi);
        Assert.Contains(clients, c => c.Name == null); // "Unknown" in the stock UI

        // Clients and mesh nodes come from the same page, fetched once per session.
        Assert.Single(router.Requests, r => r == "GET /easymesh_show_device.html");
    }

    [Fact]
    public async Task A_session_kept_open_refetches_after_a_few_seconds()
    {
        var router = new FixtureRouter();
        var time = new Microsoft.Extensions.Time.Testing.FakeTimeProvider();
        var connector = new BuffaloConnector(new ConnectorOptions
        {
            BaseUri = new Uri("http://192.168.11.1"), Username = FixtureRouter.Username, Password = "x", RouterTimeZone = Tokyo,
        }, router, time);
        await using var session = await connector.OpenSessionAsync();

        await session.GetCountersAsync();
        await session.GetCountersAsync();
        Assert.Single(router.Requests, r => r == "GET /packet.html");

        time.Advance(TimeSpan.FromSeconds(15)); // next boost poll
        await session.GetCountersAsync();
        Assert.Equal(2, router.Requests.Count(r => r == "GET /packet.html"));

        router.KickSession(); // and a takeover is noticed
        time.Advance(TimeSpan.FromSeconds(15));
        await Assert.ThrowsAsync<RouterSessionLostException>(() => session.GetCountersAsync());
    }

    [Fact]
    public async Task Reads_counters()
    {
        var (connector, _) = Create();
        await using var session = await connector.OpenSessionAsync();
        var counters = await session.GetCountersAsync();

        var wan = Assert.Single(counters, c => c.Interface == "wan");
        Assert.Equal(7838233, wan.TxPackets);
        Assert.Equal(23283856, wan.RxPackets);
        Assert.Equal(1567131, Assert.Single(counters, c => c.Interface == "lan1").TxPackets);
        Assert.Equal(3861, Assert.Single(counters, c => c.Interface == "wifi-5ghz").TxErrors);
        Assert.Equal(339, Assert.Single(counters, c => c.Interface == "wifi-6ghz").TxPackets);
    }

    [Fact]
    public async Task Reads_logs_newest_first_and_filters_by_time()
    {
        var (connector, _) = Create();
        await using var session = await connector.OpenSessionAsync();
        var logs = await session.GetLogsAsync();

        Assert.InRange(logs.Count, 100, 300);
        Assert.True(logs.Zip(logs.Skip(1)).All(p => p.First.Timestamp >= p.Second.Timestamp));
        Assert.All(logs, l => Assert.Equal(TimeSpan.FromHours(9), l.Timestamp.Offset));
        Assert.Contains(logs, l => l.Category == "DHCPS");
        Assert.All(logs, l => Assert.False(l.Message.StartsWith(' ')));

        var cutoff = logs[logs.Count / 2].Timestamp;
        var newer = await session.GetLogsAsync(cutoff);
        Assert.NotEmpty(newer);
        Assert.All(newer, l => Assert.True(l.Timestamp > cutoff));
    }

    [Fact]
    public async Task Config_flags_every_credential_as_secret()
    {
        var (connector, _) = Create();
        await using var session = await connector.OpenSessionAsync();
        var config = await session.GetConfigAsync();

        var items = config.Sections.SelectMany(s => s.Items).ToList();
        Assert.True(items.Count > 100);
        Assert.Contains(config.Sections, s => s.Id == "lan");
        Assert.Contains(items, i => i.Key == "ARC_LAN_0_IP4_Addr" && i.Value == "192.168.11.1" && !i.IsSecret);

        var credentialName = new Regex("key|psk|pass|pwd|secret", RegexOptions.IgnoreCase);
        var aboutAKey = new Regex(@"key_?(len|length|size|type|interval)(\d|_|$)|rekey", RegexOptions.IgnoreCase); // key length/type, not the key
        var credentials = items.Where(i => (credentialName.IsMatch(i.Key) || credentialName.IsMatch(i.Label ?? "")) && !aboutAKey.IsMatch(i.Key)).ToList();
        Assert.NotEmpty(credentials);
        Assert.All(credentials, i => Assert.True(i.IsSecret, $"{i.Key} should be secret"));
        Assert.DoesNotContain("dummy", string.Join("\n", items.Where(i => !i.IsSecret).Select(i => i.Value)));
        Assert.Equal(items.Count, items.Select(i => i.Key).Distinct().Count()); // each key once
    }

    [Fact]
    public async Task Catalogue_places_every_setting_and_describes_the_main_ones()
    {
        var (connector, _) = Create();
        await using var session = await connector.OpenSessionAsync();
        var config = await session.GetConfigAsync();
        var items = config.Sections.SelectMany(s => s.Items.Select(i => (Section: s.Id, i.Key))).ToList();

        var described = items.Select(x => (x.Key, Setting: BuffaloConfigCatalogue.Describe(x.Section, x.Key))).ToList();
        Assert.All(described, d => Assert.Contains(d.Setting.Group, ConfigGroups.Order));
        Assert.All(described.Where(d => !d.Setting.Undescribed), d =>
        {
            Assert.False(string.IsNullOrWhiteSpace(d.Setting.Label.En), d.Key);
            Assert.False(string.IsNullOrWhiteSpace(d.Setting.Label.Ja), d.Key);
            Assert.NotNull(d.Setting.Subgroup);
        });

        ConfigSetting Of(string key) => described.Single(d => d.Key == key).Setting;
        Assert.Equal(ConfigGroups.Internet, Of("ARC_WAN_0_IP4_Proto").Group);
        Assert.Equal(ConfigGroups.Lan, Of("ARC_LAN_0_IP4_Addr").Group);
        Assert.False(Of("ARC_LAN_0_IP4_Addr").Undescribed);
        // Most of what people look at should be explained, not shown as raw keys.
        var share = described.Count(d => !d.Setting.Undescribed) / (double)described.Count;
        Assert.True(share > 0.5, $"only {share:P0} described");
    }

    [Fact]
    public async Task Disposing_the_session_logs_out()
    {
        var (connector, router) = Create();
        await using (var session = await connector.OpenSessionAsync())
        {
            Assert.True(router.HasSession);
            await session.GetStatusAsync();
        }
        Assert.False(router.HasSession);
        Assert.Equal(1, router.Logouts);
    }

    [Fact]
    public async Task Someone_else_logging_in_ends_the_session()
    {
        var (connector, router) = Create();
        await using var session = await connector.OpenSessionAsync();
        router.KickSession();
        await Assert.ThrowsAsync<RouterSessionLostException>(() => session.GetStatusAsync());
    }

    [Fact]
    public async Task Rejected_login_throws_authentication_error()
    {
        var (connector, router) = Create();
        router.RejectLogin = true;
        await Assert.ThrowsAsync<RouterAuthenticationException>(() => connector.OpenSessionAsync());
    }

    [Fact]
    public async Task Network_failure_throws_unreachable()
    {
        var (connector, router) = Create();
        router.Unreachable = true;
        await Assert.ThrowsAsync<RouterUnreachableException>(() => connector.OpenSessionAsync());
    }

    [Theory]
    [InlineData("ARC_WLAN_24G_SSID_0_WPAPSK", true)]
    [InlineData("ARC_WLAN_5G_SSID_1_WEPKey1", true)]
    [InlineData("ARC_WPS_PIN", true)]
    [InlineData("ARC_WAN_0_PPP_Password", true)]
    [InlineData("ARC_WAN_0_PPP_Username", true)]
    [InlineData("ARC_LAN_0_IP4_Addr", false)]
    [InlineData("ARC_WLAN_24G_Channel", false)]
    [InlineData("ARC_SYS_Ping_Enable", false)]
    [InlineData("ARC_WLAN_24G_SSID_1_WEP_KeyLen", false)]
    [InlineData("keysize3", false)]
    [InlineData("keysize3_5g", false)]
    [InlineData("ARC_WLAN_5G_SSID_2_WPA_GroupRekey", false)]
    [InlineData("guest_keyinterval1", false)]
    [InlineData("guest_pskkey1", true)]
    [InlineData("ARC_WLAN_5G_SSID_1_WEP_Key1", true)]
    [InlineData("ARC_WLAN_24G_SSID_1_WEP_KeyType", false)]
    [InlineData("ARC_WAN_0_PPP_Hostname", false)]
    [InlineData("ARC_WAN_0_PPPOE_ServiceName", false)]
    public void Secret_names(string name, bool secret) => Assert.Equal(secret, Secrets.IsSecret(name));

    [Theory]
    [InlineData("ath1: Authenticated User - 8e:ae:2e:28:53:ae", LogEventKinds.WifiJoined, "Ghz5")]
    [InlineData("ath01: Authenticated User - 8e:ae:2e:28:53:ae", LogEventKinds.WifiJoined, "Ghz2_4")]
    [InlineData("ath2: Authenticated User - 8e:ae:2e:28:53:ae", LogEventKinds.WifiJoined, "Ghz6")]
    public void Wifi_joins_carry_the_band_from_the_interface(string message, string kind, string band)
    {
        var ev = BuffaloLogInterpreter.Interpret("AUTH", message);
        Assert.Equal(kind, ev?.Kind);
        Assert.Equal(band, ev?.Args["band"]);
        Assert.Equal("8e:ae:2e:28:53:ae", ev?.Args["mac"]);
    }

    [Fact]
    public async Task Interprets_the_common_lines_in_a_real_log()
    {
        var (connector, _) = Create();
        await using var session = await connector.OpenSessionAsync();
        var logs = await session.GetLogsAsync();

        var ack = BuffaloLogInterpreter.Interpret("DHCPS", "DHCPACK on 192.168.11.6 to ac:82:47:35:99:b4 (device-01) via br-lan");
        Assert.Equal(LogEventKinds.DhcpAck, ack?.Kind);
        Assert.Equal("192.168.11.6", ack?.Args["ip"]);
        Assert.Equal("device-01", ack?.Args["host"]);

        var request = BuffaloLogInterpreter.Interpret("DHCPS", "DHCPREQUEST for 192.168.11.6 (192.168.11.1) from ac:82:47:35:99:b4 (device-01) via br-lan");
        Assert.Equal(LogEventKinds.DhcpRequest, request?.Kind);
        Assert.Equal("192.168.11.6", request?.Args["ip"]);

        // Wi-Fi joins and DHCP make up most of the log; the rest stays as written.
        var interpreted = logs.Count(l => BuffaloLogInterpreter.Interpret(l.Category, l.Message) != null);
        Assert.True(interpreted > logs.Count * 0.6, $"{interpreted} of {logs.Count}");
        Assert.All(logs.Where(l => l.Category == "AUTH"), l => Assert.Equal(LogEventKinds.WifiJoined, BuffaloLogInterpreter.Interpret(l.Category, l.Message)?.Kind));
    }

    [Fact]
    public void Drops_lines_logged_before_the_clock_was_set()
    {
        var data = Internal.CgiEvaluator.Evaluate([("log_disp", """
            var syslog = [["2026/11/29 00:37:49", "AUTH", " ath1: Authenticated User - 02:00:00:00:00:01"],
                          ["2025/01/01 00:00:12", "BOOT", " System boot"]];
            """)]);
        var logs = Internal.BuffaloMappers.MapLogs(data, TimeZoneInfo.FindSystemTimeZoneById("Asia/Tokyo"), null);
        Assert.Equal("AUTH", Assert.Single(logs).Category);
    }

    [Theory]
    [InlineData("00:00:00:00:00:00", true)]
    [InlineData("00:00:00:12:34:56", true)] // listed once while the router boots
    [InlineData("33:33:00:00:00:01", true)] // group address
    [InlineData("02:11:22:33:44:55", false)] // private (randomized) address: a real phone
    [InlineData("AA:BB:CC:00:00:01", false)]
    public void Junk_client_addresses_are_recognised(string mac, bool junk) => Assert.Equal(junk, BuffaloMappers.IsJunkMac(mac));

    [Fact]
    public void Junk_clients_and_mesh_units_own_radios_are_not_clients()
    {
        static Dictionary<string, object?> Row(params (string K, object? V)[] kv) => kv.ToDictionary(x => x.K, x => x.V);
        var data = new CgiData
        {
            Vars = new Dictionary<string, object?>
            {
                ["dump_topology"] = new Dictionary<string, object?>
                {
                    ["topology information"] = new List<object?>
                    {
                        Row(("id", "1"), ("parent_id", "0"), ("mac", "AA:BB:CC:00:10:00"), ("role", "1")),
                        Row(("id", "2"), ("parent_id", "1"), ("mac", "AA:BB:CC:00:20:00"), ("role", "2")),
                    },
                },
                ["dump_client"] = new Dictionary<string, object?>
                {
                    ["topology client"] = new List<object?>
                    {
                        Row(("mac", "02:11:22:33:44:55"), ("ip", "192.168.11.23"), ("dev_mac", "AA:BB:CC:00:10:00"), ("type", "wifi5"), ("rssi", "67")),
                        Row(("mac", "AA:BB:CC:00:20:16"), ("ip", "0.0.0.0"), ("dev_mac", "AA:BB:CC:00:10:00"), ("type", "wifi5"), ("rssi", "0")),
                        Row(("mac", "00:00:00:12:34:56"), ("ip", "0.0.0.0"), ("dev_mac", "AA:BB:CC:00:10:00"), ("type", "wifi2"), ("rssi", "0")),
                        Row(("mac", "00:00:00:00:00:00"), ("ip", "0.0.0.0"), ("dev_mac", "AA:BB:CC:00:10:00"), ("type", "wifi5"), ("rssi", "0")),
                    },
                },
            },
            Cfg = [],
            Errors = [],
        };

        var client = Assert.Single(BuffaloMappers.MapClients(data));
        Assert.Equal("02:11:22:33:44:55", client.Mac);
        Assert.Equal("1", client.NodeId);
    }
}
