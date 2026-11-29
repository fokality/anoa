using System.Text.RegularExpressions;

namespace Anoa.Connectors;

/// <summary>
/// What a log line means, in a router-neutral vocabulary (<see cref="LogEventKinds"/>) the UI can phrase.
/// <see cref="Args"/> holds values exactly as they appear in the line: mac, ip, host, iface, band.
/// </summary>
public sealed record LogEvent(string Kind, IReadOnlyDictionary<string, string> Args);

public static class LogEventKinds
{
    public const string WifiJoined = "wifi.joined";
    public const string DhcpDiscover = "dhcp.discover";
    public const string DhcpOffer = "dhcp.offer";
    public const string DhcpRequest = "dhcp.request";
    public const string DhcpAck = "dhcp.ack";
    public const string DhcpNak = "dhcp.nak";
    public const string DhcpRelease = "dhcp.release";
    public const string Dhcp6InfoRequest = "dhcp6.info-request";
    public const string Dhcp6Reply = "dhcp6.reply";
    public const string Dhcp6Unknown = "dhcp6.unknown";
}

/// <summary>
/// Optional: a connector factory that knows its router's log format implements this,
/// so log lines can be shown in plain words and filtered by Wi-Fi band.
/// </summary>
public interface ILogInterpreter
{
    LogEvent? Interpret(string category, string message);

    /// <summary>Substrings that mark a line as being about <paramref name="band"/>; empty when unknown.</summary>
    IReadOnlyList<string> BandMarkers(Band band);
}

/// <summary>Messages written by ISC dhcpd, which many routers use for DHCP and DHCPv6.</summary>
public static partial class IscDhcpdLog
{
    private const string Mac = @"(?<mac>(?:[0-9A-Fa-f]{2}:){5}[0-9A-Fa-f]{2})";
    private const string Ip = @"(?<ip>\d{1,3}(?:\.\d{1,3}){3})";
    private const string Host = @"(?: \((?<host>[^)]*)\))?";
    private const string Ip6 = @"(?<ip>[0-9A-Fa-f:]+)";

    private static readonly (string Kind, Regex Pattern)[] Patterns =
    [
        (LogEventKinds.DhcpDiscover, new($@"^DHCPDISCOVER from {Mac}{Host} via (?<iface>\S+)", RegexOptions.CultureInvariant)),
        (LogEventKinds.DhcpOffer, new($@"^DHCPOFFER on {Ip} to {Mac}{Host} via (?<iface>\S+)", RegexOptions.CultureInvariant)),
        (LogEventKinds.DhcpRequest, new($@"^DHCPREQUEST for {Ip}(?: \([^)]*\))? from {Mac}{Host} via (?<iface>\S+)", RegexOptions.CultureInvariant)),
        (LogEventKinds.DhcpAck, new($@"^DHCPACK on {Ip} to {Mac}{Host} via (?<iface>\S+)", RegexOptions.CultureInvariant)),
        (LogEventKinds.DhcpNak, new($@"^DHCPNAK on {Ip} to {Mac}{Host} via (?<iface>\S+)", RegexOptions.CultureInvariant)),
        (LogEventKinds.DhcpRelease, new($@"^DHCPRELEASE of {Ip} from {Mac}{Host} via (?<iface>\S+)", RegexOptions.CultureInvariant)),
        (LogEventKinds.Dhcp6InfoRequest, new($@"^Information-request message from {Ip6} port", RegexOptions.CultureInvariant)),
        (LogEventKinds.Dhcp6Reply, new($@"^Sending Reply to {Ip6} port", RegexOptions.CultureInvariant)),
        (LogEventKinds.Dhcp6Unknown, new($@"^(?:Unknown message type \d+|Discarding unknown DHCPv6 message type \d+) from {Ip6}", RegexOptions.CultureInvariant)),
    ];

    public static LogEvent? Interpret(string message)
    {
        foreach (var (kind, pattern) in Patterns)
            if (pattern.Match(message) is { Success: true } m)
                return new LogEvent(kind, Args(pattern, m));
        return null;
    }

    /// <summary>The named groups that matched, as event arguments.</summary>
    public static IReadOnlyDictionary<string, string> Args(Regex pattern, Match m)
    {
        var args = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var name in pattern.GetGroupNames())
            if (!int.TryParse(name, out _) && m.Groups[name] is { Success: true, Value.Length: > 0 } g)
                args[name] = g.Value;
        return args;
    }
}
