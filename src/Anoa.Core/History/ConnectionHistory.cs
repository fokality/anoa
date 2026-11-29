using Anoa.Connectors;

namespace Anoa.Core.History;

/// <summary>
/// A stretch of time the device was polled for: a raw poll (<c>Start == End</c>), or a rolled-up hour or day.
/// <c>Seen</c> is how many of its <c>Polls</c> saw the device; <c>NodeId</c> and <c>Band</c> are where it was (the last place, for a rollup).
/// </summary>
public readonly record struct PresenceSlot(DateTimeOffset Start, DateTimeOffset End, int Polls, int Seen, string? NodeId, Band Band);

/// <summary>A run of time on one router and band, or offline (<c>Online</c> false, no node or band).</summary>
public sealed record ConnectionRun(DateTimeOffset From, DateTimeOffset To, bool Online, string? NodeId, Band Band, int Polls);

public static class ConnectionHistory
{
    /// <summary>
    /// Turns slots (in any order) into runs, oldest first: a new run starts when the device goes offline, comes back,
    /// or moves to another router or band. A run lasts until the slot that starts the next one, so runs touch.
    /// The last run ends at its last slot's end.
    /// </summary>
    public static IReadOnlyList<ConnectionRun> Build(IEnumerable<PresenceSlot> slots)
    {
        var runs = new List<ConnectionRun>();
        (DateTimeOffset From, DateTimeOffset LastEnd, bool Online, string? Node, Band Band, int Polls)? cur = null;
        foreach (var s in slots.OrderBy(s => s.Start))
        {
            var online = s.Seen > 0;
            var node = online ? s.NodeId : null;
            var band = online ? s.Band : Band.Unknown;
            if (cur is { } c && c.Online == online && c.Node == node && c.Band == band)
            {
                cur = c with { LastEnd = s.End, Polls = c.Polls + s.Polls };
                continue;
            }
            if (cur is { } done) runs.Add(new ConnectionRun(done.From, s.Start, done.Online, done.Node, done.Band, done.Polls));
            cur = (s.Start, s.End, online, node, band, s.Polls);
        }
        if (cur is { } tail) runs.Add(new ConnectionRun(tail.From, tail.LastEnd, tail.Online, tail.Node, tail.Band, tail.Polls));
        return runs;
    }
}
