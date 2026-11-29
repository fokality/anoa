using Anoa.Core.Collection;

namespace Anoa.Server;

/// <summary>
/// Satellite logins from environment variables (usually the .env file). Per unit, keyed by its MAC without separators:
/// <c>ROUTER_UNIT_A1B2C3D4E5F6_PASSWORD</c>, plus optional <c>_USERNAME</c> and <c>_URL</c>. <c>ROUTER_SATELLITE_PASSWORD</c>
/// (and <c>ROUTER_SATELLITE_USERNAME</c>) apply to every satellite without its own. The username defaults to ROUTER_USERNAME.
/// A satellite with no password is never contacted.
/// </summary>
internal sealed class EnvUnitLogins : IUnitLogins
{
    public static string Prefix(string unitKey) => "ROUTER_UNIT_" + new string(unitKey.Where(char.IsAsciiLetterOrDigit).ToArray()).ToUpperInvariant();

    public string PasswordSetting(string unitKey) => Prefix(unitKey) + "_PASSWORD";

    public UnitLogin? For(string unitKey)
    {
        var prefix = Prefix(unitKey);
        if ((Get(prefix + "_PASSWORD") ?? Get("ROUTER_SATELLITE_PASSWORD")) is not { } password) return null;
        var username = Get(prefix + "_USERNAME") ?? Get("ROUTER_SATELLITE_USERNAME") ?? Get("ROUTER_USERNAME") ?? "admin";
        var url = Get(prefix + "_URL") is { } u && Uri.TryCreate(u, UriKind.Absolute, out var parsed) ? parsed : null;
        return new UnitLogin(username, password, url);
    }

    private static string? Get(string key) => Environment.GetEnvironmentVariable(key) is { Length: > 0 } v ? v : null;
}
