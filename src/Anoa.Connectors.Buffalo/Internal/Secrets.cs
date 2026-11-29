using System.Text.RegularExpressions;

namespace Anoa.Connectors.Buffalo.Internal;

internal static partial class Secrets
{
    /// <summary>
    /// True for config names that hold credentials: Wi-Fi keys, WEP keys, PSKs, WPS PINs,
    /// passwords and PPP account names. Deliberately broad: masking a harmless value is fine,
    /// leaking a key is not.
    /// </summary>
    public static bool IsSecret(params string?[] names) =>
        names.Any(n => !string.IsNullOrEmpty(n) && SecretName().IsMatch(n) && !NotSecret().IsMatch(n));

    [GeneratedRegex(@"key|psk|pass|pwd|secret|(^|[_\-.])pin($|[_\-.\d]|code)|wpspin|ppp\w*(user|account|_id$)|account", RegexOptions.IgnoreCase)]
    private static partial Regex SecretName();

    /// <summary>Settings about a key rather than the key itself (length, type, index, format, rekey interval).</summary>
    [GeneratedRegex(@"key_?(len|length|size|type|index|idx|mode|format|num|interval)(\d|_|$)|rekey", RegexOptions.IgnoreCase)]
    private static partial Regex NotSecret();
}
