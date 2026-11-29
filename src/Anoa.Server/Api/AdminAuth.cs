using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace Anoa.Server.Api;

/// <summary>
/// Optional admin mode. With ANOA_ADMIN_PASSWORD set, a correct password gives a short-lived
/// HttpOnly cookie that allows revealing secrets. Without it, admin mode is unavailable.
/// </summary>
public sealed class AdminAuth(TimeProvider time)
{
    public const string CookieName = "anoa_admin";
    public static readonly TimeSpan SessionLifetime = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan LockoutWindow = TimeSpan.FromMinutes(5);
    private const int MaxFailures = 5;

    private readonly byte[]? _passwordHash = Environment.GetEnvironmentVariable("ANOA_ADMIN_PASSWORD") is { Length: > 0 } p
        ? SHA256.HashData(Encoding.UTF8.GetBytes(p)) : null;
    private readonly ConcurrentDictionary<string, DateTimeOffset> _sessions = new();
    private readonly ConcurrentQueue<DateTimeOffset> _failures = new();

    public bool Enabled => _passwordHash != null;

    public enum LoginResult { Ok, Wrong, Disabled, LockedOut }

    public LoginResult Login(string? password, out string? token)
    {
        token = null;
        if (_passwordHash == null) return LoginResult.Disabled;
        var now = time.GetUtcNow();
        while (_failures.TryPeek(out var f) && now - f > LockoutWindow) _failures.TryDequeue(out _);
        if (_failures.Count >= MaxFailures) return LoginResult.LockedOut;

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(password ?? ""));
        if (!CryptographicOperations.FixedTimeEquals(hash, _passwordHash))
        {
            _failures.Enqueue(now);
            return LoginResult.Wrong;
        }
        token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        _sessions[token] = now + SessionLifetime;
        return LoginResult.Ok;
    }

    /// <summary>Checks the request's admin cookie and extends the session (sliding expiry).</summary>
    public DateTimeOffset? Check(HttpContext http)
    {
        if (_passwordHash == null || http.Request.Cookies[CookieName] is not { } token) return null;
        var now = time.GetUtcNow();
        if (!_sessions.TryGetValue(token, out var expires) || expires <= now)
        {
            _sessions.TryRemove(token, out _);
            return null;
        }
        var next = now + SessionLifetime;
        _sessions[token] = next;
        return next;
    }

    public void Logout(HttpContext http)
    {
        if (http.Request.Cookies[CookieName] is { } token) _sessions.TryRemove(token, out _);
        http.Response.Cookies.Delete(CookieName);
    }

    public static void SetCookie(HttpContext http, string token) =>
        http.Response.Cookies.Append(CookieName, token, new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Strict,
            Secure = http.Request.IsHttps,
            Path = "/api",
            MaxAge = SessionLifetime,
        });
}
