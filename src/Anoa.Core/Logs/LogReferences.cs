using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace Anoa.Core.Logs;

public enum LogRefKind { Mac, Ipv4, Ipv6 }

/// <summary>
/// An address found in a log line. <see cref="Mac"/> is the hardware address it identifies, uppercase:
/// the MAC itself, or one decoded from an EUI-64 IPv6 interface id. Null when it can't be known from the text.
/// </summary>
public sealed record LogRef(int Start, int Length, LogRefKind Kind, string Text, string? Mac);

public static class LogReferences
{
    private static readonly Regex MacPattern = new(@"(?<![0-9A-Fa-f:])(?:[0-9A-Fa-f]{2}:){5}[0-9A-Fa-f]{2}(?![0-9A-Fa-f:])", RegexOptions.CultureInvariant);
    private static readonly Regex Ipv4Pattern = new(@"(?<![\d.])\d{1,3}(?:\.\d{1,3}){3}(?![\d.]*\d)", RegexOptions.CultureInvariant);
    private static readonly Regex Ipv6Pattern = new(@"(?<![0-9A-Fa-f:])[0-9A-Fa-f]{0,4}(?::[0-9A-Fa-f]{0,4}){2,7}(?![0-9A-Fa-f:])", RegexOptions.CultureInvariant);

    /// <summary>MACs, IPv4 and IPv6 addresses in <paramref name="message"/>, in order of position.</summary>
    public static IReadOnlyList<LogRef> Find(string message)
    {
        var refs = new List<LogRef>();
        foreach (Match m in MacPattern.Matches(message))
            refs.Add(new LogRef(m.Index, m.Length, LogRefKind.Mac, m.Value, m.Value.ToUpperInvariant()));
        foreach (Match m in Ipv4Pattern.Matches(message))
            if (IPAddress.TryParse(m.Value, out var ip) && ip.AddressFamily == AddressFamily.InterNetwork && !Overlaps(refs, m))
                refs.Add(new LogRef(m.Index, m.Length, LogRefKind.Ipv4, m.Value, null));
        foreach (Match m in Ipv6Pattern.Matches(message))
            if (!Overlaps(refs, m) && IPAddress.TryParse(m.Value, out var ip) && ip.AddressFamily == AddressFamily.InterNetworkV6)
                refs.Add(new LogRef(m.Index, m.Length, LogRefKind.Ipv6, m.Value, MacFromEui64(ip)));
        refs.Sort((a, b) => a.Start.CompareTo(b.Start));
        return refs;
    }

    /// <summary>The MAC behind an EUI-64 interface id (…xxff:fexx…), or null for random or privacy addresses.</summary>
    public static string? MacFromEui64(IPAddress ip)
    {
        var b = ip.GetAddressBytes();
        if (b.Length != 16 || b[11] != 0xFF || b[12] != 0xFE) return null;
        var mac = new[] { (byte)(b[8] ^ 0x02), b[9], b[10], b[13], b[14], b[15] };
        return string.Join(':', mac.Select(x => x.ToString("X2")));
    }

    /// <summary>The EUI-64 interface id for <paramref name="mac"/> as it appears in a written IPv6 address, e.g. "8cae:2eff:fe28:53ae".</summary>
    public static string Eui64Suffix(string mac)
    {
        var m = mac.Split(':', '-').Select(h => Convert.ToByte(h, 16)).ToArray();
        if (m.Length != 6) throw new ArgumentException("Not a MAC address.", nameof(mac));
        int[] words = [((m[0] ^ 0x02) << 8) | m[1], (m[2] << 8) | 0xFF, 0xFE00 | m[3], (m[4] << 8) | m[5]];
        return string.Join(':', words.Select(w => w.ToString("x")));
    }

    private static bool Overlaps(List<LogRef> refs, Match m) =>
        refs.Any(r => m.Index < r.Start + r.Length && r.Start < m.Index + m.Length);
}
