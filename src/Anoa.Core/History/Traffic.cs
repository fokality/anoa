using Anoa.Connectors;

namespace Anoa.Core.History;

/// <summary>A stored cumulative counter reading. Unit is a satellite's MAC, or "" for the main router.</summary>
public sealed record CounterReading(string Unit, string Interface, Band Band, DateTimeOffset At,
    long? TxPackets, long? TxErrors, long? RxPackets, long? RxErrors);

/// <summary>Packets per second in each time bucket (null where there is no data), and totals over the whole range.</summary>
public sealed record InterfaceTraffic(string Unit, string Interface, Band Band, IReadOnlyList<double?> RxRate, IReadOnlyList<double?> TxRate,
    long RxPackets, long TxPackets, long RxErrors, long TxErrors, int Restarts);

public sealed record TrafficSeries(IReadOnlyList<DateTimeOffset> Buckets, TimeSpan BucketSize, IReadOnlyList<InterfaceTraffic> Interfaces);

/// <summary>Turns cumulative packet counters into rates and totals.</summary>
public static class Traffic
{
    /// <summary>
    /// Buckets <paramref name="readings"/> between <paramref name="from"/> and <paramref name="to"/> into at most
    /// <paramref name="maxBuckets"/> slots. A counter that goes down means the router restarted: that step is skipped
    /// and counted in <see cref="InterfaceTraffic.Restarts"/>. Steps longer than <paramref name="maxGap"/> (Anoa was
    /// stopped or paused) are skipped too, so they show as gaps instead of a flat average.
    /// </summary>
    public static TrafficSeries Build(IEnumerable<CounterReading> readings, DateTimeOffset from, DateTimeOffset to, int maxBuckets, TimeSpan maxGap)
    {
        var span = to - from;
        var size = TimeSpan.FromMinutes(Math.Max(5, Math.Ceiling(span.TotalMinutes / Math.Max(1, maxBuckets) / 5) * 5));
        var count = (int)Math.Ceiling(span / size);
        var buckets = Enumerable.Range(0, count).Select(i => from + size * i).ToList();

        var result = new List<InterfaceTraffic>();
        foreach (var g in readings.GroupBy(r => (r.Unit, r.Interface)).OrderBy(g => g.Key.Unit).ThenBy(g => g.Key.Interface, StringComparer.Ordinal))
        {
            var list = g.OrderBy(r => r.At).ToList();
            var rx = new double[count]; var tx = new double[count]; var secs = new double[count];
            long rxTotal = 0, txTotal = 0, rxErr = 0, txErr = 0;
            int restarts = 0;
            for (int i = 1; i < list.Count; i++)
            {
                var (a, b) = (list[i - 1], list[i]);
                var dt = (b.At - a.At).TotalSeconds;
                if (dt <= 0 || b.At <= from || b.At > to) continue;
                if (Down(a.RxPackets, b.RxPackets) || Down(a.TxPackets, b.TxPackets)) { restarts++; continue; }
                if (b.At - a.At > maxGap) continue;
                long dRx = Delta(a.RxPackets, b.RxPackets), dTx = Delta(a.TxPackets, b.TxPackets);
                // A step that starts before the range counts only for its part inside it.
                var start = a.At < from ? from : a.At;
                var inside = (b.At - start).TotalSeconds / dt;
                rxTotal += (long)Math.Round(dRx * inside); txTotal += (long)Math.Round(dTx * inside);
                rxErr += (long)Math.Round(Math.Max(0, Delta(a.RxErrors, b.RxErrors)) * inside);
                txErr += (long)Math.Round(Math.Max(0, Delta(a.TxErrors, b.TxErrors)) * inside);
                // Spread the step over the buckets it covers, so polls further apart than a bucket leave no holes.
                for (var slot = Math.Max(0, (int)((start - from) / size)); slot < count; slot++)
                {
                    var lo = from + size * slot;
                    var hi = lo + size;
                    if (lo >= b.At) break;
                    var overlap = ((hi < b.At ? hi : b.At) - (lo > start ? lo : start)).TotalSeconds;
                    if (overlap <= 0) continue;
                    rx[slot] += dRx * overlap / dt; tx[slot] += dTx * overlap / dt; secs[slot] += overlap;
                }
            }
            result.Add(new InterfaceTraffic(g.Key.Unit, g.Key.Interface, list[^1].Band,
                rx.Select((v, i) => secs[i] > 0 ? v / secs[i] : (double?)null).ToList(),
                tx.Select((v, i) => secs[i] > 0 ? v / secs[i] : (double?)null).ToList(),
                rxTotal, txTotal, rxErr, txErr, restarts));
        }
        return new TrafficSeries(buckets, size, result);
    }

    private static bool Down(long? a, long? b) => a is { } x && b is { } y && y < x;
    private static long Delta(long? a, long? b) => a is { } x && b is { } y ? y - x : 0;
}
