using System.Net;
using Anoa.Connectors;
using Anoa.Core.Logs;
using Anoa.Core.Storage;
using Microsoft.Data.Sqlite;

namespace Anoa.Core.Tests;

public sealed class LogReferenceTests : IDisposable
{
    private readonly SqliteConnection _keepAlive;
    private readonly AnoaDatabase _db;
    private static readonly DateTimeOffset T0 = new(2026, 11, 27, 10, 0, 0, TimeSpan.Zero);

    public LogReferenceTests()
    {
        _db = AnoaDatabase.InMemory($"anoa-logref-{Guid.NewGuid():N}", out _keepAlive);
        _db.Migrate();
    }

    public void Dispose() => _keepAlive.Dispose();

    [Fact]
    public void Finds_macs_and_ipv4_with_their_positions()
    {
        const string msg = "DHCPREQUEST for 192.168.11.6 (192.168.11.1) from ac:82:47:35:99:b4 (device-01) via br-lan";
        var refs = LogReferences.Find(msg);

        Assert.Equal(["192.168.11.6", "192.168.11.1", "ac:82:47:35:99:b4"], refs.Select(r => r.Text));
        Assert.All(refs, r => Assert.Equal(r.Text, msg.Substring(r.Start, r.Length)));
        Assert.Equal("AC:82:47:35:99:B4", refs[2].Mac);
        Assert.Equal(LogRefKind.Ipv4, refs[0].Kind);
    }

    [Theory]
    [InlineData("Unknown message type 36 from 2001:db8:0:1:8cae:2eff:fe28:53ae port 546", "8E:AE:2E:28:53:AE")]
    [InlineData("Sending Reply to fe80::8238:bcff:fe67:33bf port 546", "80:38:BC:67:33:BF")]
    [InlineData("Sending Reply to fe80::8f3f:9c50:61a:43e0 port 546", null)]
    public void Decodes_eui64_ipv6_addresses_back_to_the_mac(string msg, string? mac)
    {
        var r = Assert.Single(LogReferences.Find(msg));
        Assert.Equal(LogRefKind.Ipv6, r.Kind);
        Assert.Equal(mac, r.Mac);
    }

    [Fact]
    public void Eui64_suffix_matches_how_the_router_writes_it()
    {
        Assert.Equal("8cae:2eff:fe28:53ae", LogReferences.Eui64Suffix("8E:AE:2E:28:53:AE"));
        Assert.Equal("a00:ff:fe00:1", LogReferences.Eui64Suffix("08:00:00:00:00:01"));
        Assert.Equal("08:00:00:00:00:01".ToUpperInvariant(), LogReferences.MacFromEui64(IPAddress.Parse("fe80::a00:ff:fe00:1")));
    }

    [Theory]
    [InlineData("[DHCP|_I] Received DHCP server OUI 80:38:BC")]
    [InlineData("Listening on Socket/6/br-lan/2001:db8:0:1::/64")]
    [InlineData("probe_count=5  hostname=ntp.jst.mfeed.ad.jp   cycle_time=3")]
    public void Ignores_things_that_only_look_like_addresses(string msg) =>
        Assert.DoesNotContain(LogReferences.Find(msg), r => r.Kind == LogRefKind.Mac);

    [Fact]
    public void Resolves_an_ipv4_address_to_the_device_that_held_it_at_the_time()
    {
        var p1 = _db.StartPoll(T0, "normal", ["clients"]);
        _db.SaveClients(p1, T0, [new("AA:00:00:00:00:01", "laptop", IPAddress.Parse("192.168.11.20"), Band.Ghz5, 50, SignalUnit.Rssi, null, "n1", [])]);
        var p2 = _db.StartPoll(T0.AddDays(2), "normal", ["clients"]);
        _db.SaveClients(p2, T0.AddDays(2), [new("AA:00:00:00:00:02", "phone", IPAddress.Parse("192.168.11.20"), Band.Ghz5, 50, SignalUnit.Rssi, null, "n1", [])]);

        var dir = DeviceDirectory.Load(_db);

        Assert.Equal("AA:00:00:00:00:01", dir.MacFor("192.168.11.20", T0.AddHours(1)));
        Assert.Equal("AA:00:00:00:00:02", dir.MacFor("192.168.11.20", T0.AddDays(3)));
        Assert.Null(dir.MacFor("192.168.11.99", T0));
        Assert.Equal("laptop", DeviceDirectory.NameOf(dir.Device("aa:00:00:00:00:01")!));
    }

    [Fact]
    public void Log_query_filters_on_any_of_several_texts()
    {
        _db.SaveLogs([
            new(T0, "AUTH", LogSeverity.Notice, "ath1: Authenticated User - 8e:ae:2e:28:53:ae"),
            new(T0.AddSeconds(1), "DHCPS", LogSeverity.Info, "Sending Reply to fe80::8cae:2eff:fe28:53ae port 546"),
            new(T0.AddSeconds(2), "AUTH", LogSeverity.Notice, "ath0: Authenticated User - 02:00:00:00:00:01"),
        ]);

        var device = _db.Logs(new LogQuery { MinSeverity = LogSeverity.Debug, ContainsAny = [["8E:AE:2E:28:53:AE", "8cae:2eff:fe28:53ae"]] });
        Assert.Equal(2, device.Count);

        var deviceOn5 = _db.Logs(new LogQuery { MinSeverity = LogSeverity.Debug, ContainsAny = [["8E:AE:2E:28:53:AE"], ["ath1"]] });
        Assert.Single(deviceOn5);

        Assert.Empty(_db.Logs(new LogQuery { MinSeverity = LogSeverity.Debug, ContainsAny = [[]] }));
    }

    [Fact]
    public void Naming_a_device_seen_only_in_logs_adds_it()
    {
        _db.NameDevice("02:00:00:00:00:09", "Guest tablet", T0);
        Assert.Equal("Guest tablet", _db.Device("02:00:00:00:00:09")?.Nickname);
        _db.NameDevice("02:00:00:00:00:09", "Kids tablet", T0.AddDays(1));
        Assert.Equal(T0, _db.Device("02:00:00:00:00:09")?.FirstSeen);
        Assert.Equal("Kids tablet", _db.Device("02:00:00:00:00:09")?.Nickname);
    }
}
