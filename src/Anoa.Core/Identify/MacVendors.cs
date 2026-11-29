using System.IO.Compression;
using System.Text.RegularExpressions;

namespace Anoa.Core.Identify;

/// <summary>The maker a MAC address was registered to, from the IEEE registries.</summary>
/// <param name="Name">A short form of the organisation's name, for display.</param>
/// <param name="Organization">The organisation's name as registered.</param>
/// <param name="Prefix">The registered prefix (6, 7 or 9 hex digits).</param>
public sealed record MacVendor(string Name, string Organization, string Prefix);

/// <summary>
/// Looks up the maker of a MAC address in the bundled IEEE OUI list (MA-L, MA-M and MA-S, longest prefix wins).
/// The list is refreshed with scripts/update-oui.py. Locally administered (randomised) addresses have no maker.
/// </summary>
public static partial class MacVendors
{
    private static readonly Lazy<Dictionary<string, string>> Table = new(Load);

    /// <summary>The number of prefixes in the bundled list.</summary>
    public static int Count => Table.Value.Count;

    public static MacVendor? Lookup(string? mac)
    {
        var hex = Hex(mac);
        if (hex is not { Length: 12 } || IsLocallyAdministered(hex)) return null;
        foreach (var len in (ReadOnlySpan<int>)[9, 7, 6])
            if (Table.Value.TryGetValue(hex[..len], out var org))
                // "IEEE Registration Authority": a block split into smaller assignments whose sub-prefix is not listed.
                // "Private": the maker paid to keep its name out of the public list.
                return org.StartsWith("IEEE Registration Authority", StringComparison.OrdinalIgnoreCase) || org.Equals("Private", StringComparison.OrdinalIgnoreCase)
                    ? null : new MacVendor(ShortName(org), org, hex[..len]);
        return null;
    }

    /// <summary>Bit 1 of the first octet: the address was not assigned by a maker (phones and PCs randomise these per network).</summary>
    public static bool IsLocallyAdministered(string? mac)
    {
        var hex = Hex(mac);
        return hex is { Length: >= 2 } && (Convert.ToInt32(hex[..2], 16) & 0x02) != 0;
    }

    private static string? Hex(string? mac)
    {
        if (string.IsNullOrEmpty(mac)) return null;
        Span<char> buf = stackalloc char[12];
        var n = 0;
        foreach (var ch in mac)
        {
            if (Uri.IsHexDigit(ch)) { if (n == 12) return null; buf[n++] = char.ToUpperInvariant(ch); }
            else if (ch is not (':' or '-' or '.')) return null;
        }
        return new string(buf[..n]);
    }

    /// <summary>"DAIKIN INDUSTRIES, LTD." → "Daikin Industries"; "Espressif Inc." → "Espressif".</summary>
    public static string ShortName(string org)
    {
        var s = Suffix().Replace(org.Trim(), "").Trim(' ', ',', '.');
        if (s.Length == 0) s = org.Trim();
        // Names registered in capitals read better in title case, apart from short acronyms (NEC, LG, TP-LINK).
        if (s.Any(char.IsLetter) && !s.Any(char.IsLower))
            s = string.Join(' ', s.Split(' ').Select(w => w.Length <= 3 || w.Contains('-') ? w : w[0] + w[1..].ToLowerInvariant()));
        return s;
    }

    [GeneratedRegex(@"(?:[\s,]+(?:co\.?|corp\.?|corporation|company|inc\.?|incorporated|ltd\.?|limited|llc|gmbh|s\.?a\.?|b\.?v\.?|n\.?v\.?|ag|pte\.?|pty\.?|plc|oy|ab|kk|k\.k\.|technologies|technology|electronics co|\(.*?\)))+\.?\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex Suffix();

    private static Dictionary<string, string> Load()
    {
        using var stream = typeof(MacVendors).Assembly.GetManifestResourceStream("Anoa.Core.Identify.oui.tsv.gz")
            ?? throw new InvalidOperationException("The bundled OUI list is missing.");
        using var reader = new StreamReader(new GZipStream(stream, CompressionMode.Decompress));
        var table = new Dictionary<string, string>(60_000, StringComparer.Ordinal);
        while (reader.ReadLine() is { } line)
        {
            var tab = line.IndexOf('\t');
            if (tab > 0) table[line[..tab]] = line[(tab + 1)..];
        }
        return table;
    }
}
