using System.Text.RegularExpressions;

namespace Anoa.Connectors.Buffalo;

/// <summary>
/// Log lines on fw 1.30: DHCP comes from ISC dhcpd, Wi-Fi joins from the Qualcomm driver as
/// "ath1: Authenticated User - aa:bb:..". The interface number gives the band: ath0x is 2.4 GHz,
/// ath1x is 5 GHz and ath2x is 6 GHz (x is the SSID or the mesh backhaul).
/// </summary>
public static class BuffaloLogInterpreter
{
    private static readonly Regex Joined = new(
        @"^(?<iface>ath(?<radio>\d)\d*): Authenticated User - (?<mac>(?:[0-9A-Fa-f]{2}:){5}[0-9A-Fa-f]{2})",
        RegexOptions.CultureInvariant);

    public static LogEvent? Interpret(string category, string message)
    {
        if (Joined.Match(message) is { Success: true } m)
        {
            var args = new Dictionary<string, string>(IscDhcpdLog.Args(Joined, m));
            args.Remove("radio");
            if (BandOf(m.Groups["radio"].Value) is { } band) args["band"] = band.ToString();
            return new LogEvent(LogEventKinds.WifiJoined, args);
        }
        return IscDhcpdLog.Interpret(message);
    }

    public static IReadOnlyList<string> BandMarkers(Band band) => band switch
    {
        Band.Ghz2_4 => ["ath0"],
        Band.Ghz5 => ["ath1"],
        Band.Ghz6 => ["ath2"],
        _ => [],
    };

    private static Band? BandOf(string radio) => radio switch
    {
        "0" => Band.Ghz2_4,
        "1" => Band.Ghz5,
        "2" => Band.Ghz6,
        _ => null,
    };
}
