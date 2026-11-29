using System.Net;
using Anoa.Connectors;
using Anoa.Core.Storage;
using Microsoft.Data.Sqlite;

namespace Anoa.Core.Tests;

/// <summary>Unit names and locations, and the last-sighting query behind the network map.</summary>
public sealed class UnitTests : IDisposable
{
    private readonly SqliteConnection _keepAlive;
    private readonly AnoaDatabase _db;
    private static readonly DateTimeOffset T0 = new(2026, 11, 27, 10, 0, 0, TimeSpan.Zero);

    public UnitTests()
    {
        _db = AnoaDatabase.InMemory($"anoa-units-{Guid.NewGuid():N}", out _keepAlive);
        _db.Migrate();
    }

    public void Dispose() => _keepAlive.Dispose();

    [Fact]
    public void A_unit_is_keyed_by_its_mac_or_else_its_node_id()
    {
        Assert.Equal("02:A0:00:00:FF:01", AnoaDatabase.UnitKey(Node("1", "02-a0-00-00-ff-01")));
        Assert.Equal("id:7", AnoaDatabase.UnitKey(Node("7", null)));
    }

    [Fact]
    public void Labels_are_saved_trimmed_and_cleared_when_blank()
    {
        _db.SetUnitLabel("02:A0:00:00:FF:01", "  Main  ", "Upstairs · living room", T0);
        _db.SetUnitLabel("02:A0:00:00:FF:02", "Office", null, T0);

        var labels = _db.UnitLabels();
        Assert.Equal(new UnitLabel("Main", "Upstairs · living room"), labels["02:a0:00:00:ff:01"]);
        Assert.Equal(new UnitLabel("Office", null), labels["02:A0:00:00:FF:02"]);

        _db.SetUnitLabel("02:A0:00:00:FF:02", " ", "", T0.AddMinutes(1));
        Assert.False(_db.UnitLabels().ContainsKey("02:A0:00:00:FF:02"));
    }

    [Fact]
    public void Last_sightings_give_each_device_once_as_of_its_newest_sample_in_the_window()
    {
        var poll1 = _db.StartPoll(T0, "Normal", ["Clients"]);
        _db.SaveClients(poll1, T0, [Client("02:00:00:00:00:01", Band.Ghz5, "main"), Client("02:00:00:00:00:02", Band.Wired, "main")]);
        var t1 = T0.AddDays(2);
        var poll2 = _db.StartPoll(t1, "Normal", ["Clients"]);
        _db.SaveClients(poll2, t1, [Client("02:00:00:00:00:01", Band.Ghz2_4, "sat")]);

        var all = _db.LastSightings(T0.AddDays(-1));
        Assert.Equal(new[] { "02:00:00:00:00:01", "02:00:00:00:00:02" }, all.Select(c => c.Mac));
        Assert.Equal((Band.Ghz2_4, "sat", t1), (all[0].Band, all[0].NodeId, all[0].At));
        Assert.Equal((Band.Wired, "main", T0), (all[1].Band, all[1].NodeId, all[1].At));

        // The second device was last seen before the window starts.
        Assert.Equal(new[] { "02:00:00:00:00:01" }, _db.LastSightings(T0.AddDays(1)).Select(c => c.Mac));
    }

    private static MeshNode Node(string id, string? mac) =>
        new(id, null, mac, null, MeshRole.Controller, null, Band.Unknown, []);

    private static ClientSample Client(string mac, Band band, string node) =>
        new(mac, null, IPAddress.Parse("192.168.11.50"), band, band == Band.Wired ? null : 40, SignalUnit.Rssi, null, node, []);
}
