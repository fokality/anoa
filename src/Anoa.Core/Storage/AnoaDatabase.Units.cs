using Anoa.Connectors;

namespace Anoa.Core.Storage;

/// <summary>Names and locations for the routers in the mesh, and the data the network map needs.</summary>
public sealed partial class AnoaDatabase
{
    /// <summary>The key a unit's name and location are stored under: its MAC, which stays the same when the router renumbers its nodes.</summary>
    public static string UnitKey(MeshNode node) =>
        node.Mac is { Length: > 0 } mac ? mac.Replace('-', ':').ToUpperInvariant() : "id:" + node.Id;

    public IReadOnlyDictionary<string, UnitLabel> UnitLabels()
    {
        using var c = Open();
        using var cmd = Cmd(c, "SELECT key, name, location FROM mesh_unit");
        using var r = cmd.ExecuteReader();
        var map = new Dictionary<string, UnitLabel>(StringComparer.OrdinalIgnoreCase);
        while (r.Read()) map[r.GetString(0)] = new UnitLabel(Str(r, 1), Str(r, 2));
        return map;
    }

    /// <summary>Sets a unit's name and location; blank values clear them, and a unit with neither is forgotten.</summary>
    public void SetUnitLabel(string key, string? name, string? location, DateTimeOffset at)
    {
        name = string.IsNullOrWhiteSpace(name) ? null : name.Trim();
        location = string.IsNullOrWhiteSpace(location) ? null : location.Trim();
        using var c = Open();
        if (name == null && location == null)
        {
            Exec(c, "DELETE FROM mesh_unit WHERE key = $k", ("$k", key));
            return;
        }
        Exec(c, """
            INSERT INTO mesh_unit (key, name, location, updated_at) VALUES ($k, $n, $l, $t)
            ON CONFLICT (key) DO UPDATE SET name = excluded.name, location = excluded.location, updated_at = excluded.updated_at
            """, ("$k", key), ("$n", name), ("$l", location), ("$t", Ms(at)));
    }

    /// <summary>
    /// Each device seen since <paramref name="since"/>, as of the last poll that saw it: band, node, signal and when.
    /// Newest first. The device's nickname and first/last seen come from the device table.
    /// </summary>
    public IReadOnlyList<StoredClient> LastSightings(DateTimeOffset since)
    {
        using var c = Open();
        // SQLite returns the other columns from the row that holds MAX(ts).
        using var cmd = Cmd(c, """
            SELECT MAX(s.ts), s.mac, COALESCE(s.name, d.name), COALESCE(s.address, d.address), s.band, s.signal, s.phy_rate, s.node_id, s.extra,
                   d.first_seen, d.last_seen, d.nickname
            FROM client_sample s JOIN device d ON d.mac = s.mac
            WHERE s.ts >= $f GROUP BY s.mac ORDER BY 1 DESC
            """, ("$f", Ms(since)));
        return ReadClients(cmd);
    }
}

public sealed record UnitLabel(string? Name, string? Location);
