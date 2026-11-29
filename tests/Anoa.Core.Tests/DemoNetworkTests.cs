using Anoa.Connectors;
using Anoa.Connectors.Demo;
using Anoa.Core.Collection;
using Anoa.Core.Storage;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Time.Testing;

namespace Anoa.Core.Tests;

public sealed class DemoNetworkTests
{
    private static readonly TimeZoneInfo Tokyo = TimeZoneInfo.FindSystemTimeZoneById("Asia/Tokyo");

    [Fact]
    public void Same_time_gives_the_same_data()
    {
        var t = new DateTimeOffset(2026, 11, 27, 12, 0, 0, TimeSpan.Zero);
        var a = new DemoNetwork(Tokyo).Clients(t);
        var b = new DemoNetwork(Tokyo).Clients(t);
        Assert.Equal(a.Select(c => (c.Mac, c.Signal)), b.Select(c => (c.Mac, c.Signal)));
    }

    [Fact]
    public void Devices_come_and_go_through_the_day_and_counters_only_grow()
    {
        var net = new DemoNetwork(Tokyo);
        var day = new DateTimeOffset(2026, 11, 25, 0, 0, 0, TimeSpan.FromHours(9)); // a Wednesday in Tokyo
        var noon = net.Clients(day.AddHours(12)).Select(c => c.Mac).ToHashSet();
        var evening = net.Clients(day.AddHours(20)).Select(c => c.Mac).ToHashSet();
        Assert.NotEqual(noon, evening);
        Assert.All(net.Clients(day.AddHours(12)).Where(c => c.Band != Band.Wired), c => Assert.InRange(c.Signal!.Value, 5, 70));

        var before = net.Counters(day);
        var after = net.Counters(day.AddMinutes(15));
        Assert.All(before.Zip(after), p => Assert.True(p.Second.RxPackets >= p.First.RxPackets));
    }

    [Fact]
    public async Task The_collector_can_poll_the_demo_connector()
    {
        var db = AnoaDatabase.InMemory($"anoa-demo-{Guid.NewGuid():N}", out var keepAlive);
        using var _ = keepAlive;
        db.Migrate();
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 11, 27, 12, 0, 0, TimeSpan.Zero));
        await using var collector = new Collector(new DemoConnector(Tokyo, time), db, time);

        await collector.RunDueAsync();

        Assert.Equal("ok", collector.GetState().LastOutcome);
        Assert.True(db.Count("client_sample") > 5);
        Assert.True(db.Count("log_entry") > 0);
    }
}
