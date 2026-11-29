using Anoa.Connectors;
using Anoa.Connectors.Demo;
using Anoa.Core.Storage;

namespace Anoa.Server;

/// <summary>Fills an empty database with generated history so every page has something to show (ROUTER_TYPE=demo).</summary>
internal static class DemoSeeder
{
    private static readonly string Satellite = AnoaDatabase.UnitKey(DemoNetwork.MeshNodes[1]);

    public static void SeedIfEmpty(AnoaDatabase db, TimeZoneInfo tz, int days)
    {
        if (days <= 0 || db.Count("poll") > 0 || db.Count("poll_rollup") > 0) return;

        var net = new DemoNetwork(tz);
        var step = TimeSpan.FromMinutes(15);
        var now = DateTimeOffset.UtcNow;
        var from = new DateTimeOffset(now.UtcTicks - now.UtcTicks % step.Ticks, TimeSpan.Zero).AddDays(-days);

        db.SaveSnapshot("identity", from, DemoNetwork.Identity);
        db.SaveSnapshot("config", from, DemoNetwork.Config);
        for (var t = from; t < now - step; t += step)
        {
            var poll = db.StartPoll(t, "Normal", ["Status", "Clients", "MeshNodes", "Counters"]);
            db.SaveClients(poll, t, net.Clients(t));
            db.SaveMeshNodes(poll, t, DemoNetwork.MeshNodes);
            db.SaveCounters(poll, t, net.Counters(t));
            db.SaveCounters(poll, t, net.Counters(t, DemoNetwork.SatelliteNode), Satellite);
            db.SaveSnapshot("status", t, net.Status(t));
            db.FinishPoll(poll, t.AddSeconds(2), "ok", null);
        }
        db.SaveLogs(net.Logs(from, now - step));
        db.SaveLogs(net.Logs(from, now - step, DemoNetwork.SatelliteNode), Satellite);

        // Names and locations, as a user would have set them on the mesh card.
        db.SetUnitLabel(AnoaDatabase.UnitKey(DemoNetwork.MeshNodes[0]), "Main router", "Ground floor · living room", now);
        db.SetUnitLabel(AnoaDatabase.UnitKey(DemoNetwork.MeshNodes[1]), "Study", "Upstairs · study", now);

        // Roll what is older than the full-detail window into hourly rows, as a long-running instance would have.
        db.RunRetention(new RetentionPolicy(), now);
    }
}
