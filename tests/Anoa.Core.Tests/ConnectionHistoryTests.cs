using Anoa.Connectors;
using Anoa.Core.History;

namespace Anoa.Core.Tests;

public sealed class ConnectionHistoryTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 28, 10, 0, 0, TimeSpan.Zero);

    private static PresenceSlot Poll(int minute, string? node, Band band = Band.Ghz5) =>
        new(T0.AddMinutes(minute), T0.AddMinutes(minute), 1, node == null ? 0 : 1, node, band);

    [Fact]
    public void Moves_between_routers_and_going_offline_start_new_runs()
    {
        var runs = ConnectionHistory.Build(
        [
            Poll(0, "main"), Poll(3, "main"), Poll(6, "sat"), Poll(9, null), Poll(12, null), Poll(15, "sat", Band.Ghz2_4), Poll(18, "sat", Band.Ghz2_4),
        ]);

        Assert.Equal(
            new[]
            {
                (0, 6, true, "main", Band.Ghz5),
                (6, 9, true, "sat", Band.Ghz5),
                (9, 15, false, (string?)null, Band.Unknown),
                (15, 18, true, "sat", Band.Ghz2_4),
            },
            runs.Select(r => ((int)(r.From - T0).TotalMinutes, (int)(r.To - T0).TotalMinutes, r.Online, r.NodeId, r.Band)));
        Assert.Equal(2, runs[0].Polls);
    }

    [Fact]
    public void Rollup_slots_merge_with_raw_polls_on_the_same_router()
    {
        var hour = new PresenceSlot(T0.AddHours(-1), T0, 20, 18, "main", Band.Ghz5);
        var runs = ConnectionHistory.Build([Poll(3, "main"), hour, Poll(0, "main")]);

        var run = Assert.Single(runs);
        Assert.Equal((T0.AddHours(-1), T0.AddMinutes(3), 22), (run.From, run.To, run.Polls));
    }

    [Fact]
    public void No_slots_give_no_runs() => Assert.Empty(ConnectionHistory.Build([]));
}
