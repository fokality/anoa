using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Anoa.Connectors.Buffalo.Internal;

/// <summary>
/// HTTP protocol of the Buffalo/Arcadyan web UI. See research/buffalo-fw130/NOTES.md.
/// Only GETs, plus POST /login.cgi and POST /logout.cgi. Never logs secrets or tokens.
/// </summary>
internal sealed partial class BuffaloHttpClient : IDisposable
{
    internal static readonly Encoding EucJp;

    static BuffaloHttpClient()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        EucJp = Encoding.GetEncoding("euc-jp");
    }

    private readonly ConnectorOptions _options;
    private readonly HttpClient _http;
    private readonly Uri _base;
    private readonly CookieContainer _cookies = new();
    private bool _loggedIn;

    public BuffaloHttpClient(ConnectorOptions options, HttpMessageHandler? handler)
    {
        _options = options;
        _base = new Uri(options.BaseUri.ToString().TrimEnd('/') + "/");
        // Cookies and redirects are handled here, so behaviour is the same with any handler.
        handler ??= new SocketsHttpHandler { UseCookies = false, AllowAutoRedirect = false };
        _http = new HttpClient(handler, disposeHandler: true) { Timeout = options.RequestTimeout };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (compatible; Anoa)");
    }

    public bool IsLoggedIn => _loggedIn;

    private Uri U(string path) => new(_base, path.TrimStart('/'));

    private static string Ms() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var cookieHeader = _cookies.GetCookieHeader(request.RequestUri!);
        if (cookieHeader.Length > 0) request.Headers.TryAddWithoutValidation("Cookie", cookieHeader);
        try
        {
            var response = await _http.SendAsync(request, ct).ConfigureAwait(false);
            if (response.Headers.TryGetValues("Set-Cookie", out var setCookies))
                foreach (var sc in setCookies)
                    _cookies.SetCookies(request.RequestUri!, sc);
            return response;
        }
        catch (HttpRequestException e)
        {
            throw new RouterUnreachableException($"Could not reach the router at {_base}: {e.Message}", e);
        }
        catch (TaskCanceledException e) when (!ct.IsCancellationRequested)
        {
            throw new RouterUnreachableException($"The router at {_base} did not answer in time.", e);
        }
    }

    private async Task<string> GetAsync(string path, string? referer, bool isData, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, U(path));
        if (referer != null) request.Headers.Referrer = U(referer);
        using var response = await SendAsync(request, ct).ConfigureAwait(false);
        var bytes = await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
        var name = path.Split('?')[0];

        var code = (int)response.StatusCode;
        if (code is >= 300 and < 400)
        {
            var location = response.Headers.Location?.OriginalString ?? "";
            if (location.Contains("login", StringComparison.OrdinalIgnoreCase))
                throw new RouterSessionLostException($"{name} redirected to the login page.");
            throw new RouterProtocolException($"{name}: unexpected redirect {code}.");
        }
        // Data files answer 404 or an empty body when the token, Referer or session is invalid.
        if (isData && (response.StatusCode == HttpStatusCode.NotFound || bytes.Length == 0))
            throw new RouterSessionLostException($"{name} was refused (HTTP {code}).");
        if (response.StatusCode != HttpStatusCode.OK)
            throw new RouterProtocolException($"{name}: HTTP {code}.");
        return EucJp.GetString(bytes);
    }

    /// <summary>Token hidden in the first data: URI image of every page (characters 78+ are base64).</summary>
    internal static string ExtractToken(string html)
    {
        var m = TokenImage().Match(html);
        if (!m.Success || m.Groups[1].Value.Length <= 78)
            throw new RouterProtocolException("No page token found. The firmware may have changed.");
        try
        {
            return Encoding.UTF8.GetString(Convert.FromBase64String(m.Groups[1].Value[78..]));
        }
        catch (FormatException e)
        {
            throw new RouterProtocolException("The page token could not be decoded.", e);
        }
    }

    internal static IReadOnlyList<string> ExtractCgiNames(string html)
    {
        var m = CgiList().Match(html);
        return m.Success
            ? QuotedString().Matches(m.Groups[1].Value).Select(x => x.Groups[1].Value).ToList()
            : [];
    }

    public async Task LoginAsync(CancellationToken ct)
    {
        var loginHtml = await GetAsync("login.html", null, isData: false, ct).ConfigureAwait(false);
        var token = ExtractToken(loginHtml);

        var loginVars = await GetCgiAsync("login", token, "login.html", ct).ConfigureAwait(false);
        if (WstConnecting().IsMatch(loginVars))
            throw new RouterConnectorException("The router is busy with a WPS connection. Try again shortly.");

        var rsaJs = await GetCgiAsync("rsa", token, "login.html", ct).ConfigureAwait(false);
        var keyMatch = PublicKey().Match(rsaJs);
        if (!keyMatch.Success) throw new RouterProtocolException("No RSA public key in cgi_rsa.js.");
        string pws;
        using (var rsa = RSA.Create())
        {
            rsa.ImportFromPem(Encoding.UTF8.GetString(Convert.FromBase64String(keyMatch.Groups[1].Value)));
            pws = Convert.ToBase64String(rsa.Encrypt(Encoding.UTF8.GetBytes(_options.Password), RSAEncryptionPadding.Pkcs1));
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, U("login.cgi"))
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["name"] = _options.Username,
                ["pws"] = pws,
                ["url"] = "/",
                ["mobile"] = "0",
                ["httoken"] = token,
            }),
        };
        request.Headers.Referrer = U("login.html");
        using var response = await SendAsync(request, ct).ConfigureAwait(false);
        var location = response.Headers.Location?.OriginalString ?? "";
        var redirected = (int)response.StatusCode is >= 300 and < 400;
        if (!redirected || location.Contains("login", StringComparison.OrdinalIgnoreCase))
            throw new RouterAuthenticationException("The router rejected the login. Check ROUTER_USERNAME and ROUTER_PASSWORD.");

        if (await GetLoginStateAsync(ct).ConfigureAwait(false) != true)
            throw new RouterAuthenticationException("The router did not confirm the login.");
        _loggedIn = true;
    }

    /// <summary>LOGIN flag from /js/login_state.js for this client's session. Null if unreadable.</summary>
    public async Task<bool?> GetLoginStateAsync(CancellationToken ct)
    {
        var body = await GetAsync($"js/login_state.js?_={Ms()}", null, isData: false, ct).ConfigureAwait(false);
        var m = LoginState().Match(body);
        return m.Success ? m.Groups[1].Value == "1" : null;
    }

    private Task<string> GetCgiAsync(string name, string token, string page, CancellationToken ct)
    {
        var t = Ms();
        return GetAsync($"cgi/cgi_{name}.js?_tn={Uri.EscapeDataString(token)}&_t={t}&_={t}", page, isData: true, ct);
    }

    /// <summary>
    /// Loads advanced.html?req=<paramref name="page"/>, then the page itself, then every data file
    /// the page lists, the way the stock UI does. Returns the page HTML and the data files' source.
    /// </summary>
    public async Task<PageData> LoadPageAsync(string page, CancellationToken ct)
    {
        await GetAsync($"advanced.html?req={page}", "/", isData: false, ct).ConfigureAwait(false);
        var html = await GetAsync($"{page}.html", $"advanced.html?req={page}", isData: false, ct).ConfigureAwait(false);
        var token = ExtractToken(html);
        var names = ExtractCgiNames(html);
        if (names.Count == 0) names = [page];

        var scripts = new List<(string Name, string Source)>();
        foreach (var name in names)
            scripts.Add((name, await GetCgiAsync(name, token, $"{page}.html", ct).ConfigureAwait(false)));
        return new PageData(page, html, scripts);
    }

    public async Task LogoutAsync(CancellationToken ct)
    {
        if (!_loggedIn) return;
        _loggedIn = false;
        // logout.html is a stub whose onload POSTs logout.cgi with that page's token.
        var html = await GetAsync("logout.html", "advanced.html", isData: false, ct).ConfigureAwait(false);
        using var request = new HttpRequestMessage(HttpMethod.Post, U("logout.cgi"))
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["httoken"] = ExtractToken(html) }),
        };
        request.Headers.Referrer = U("logout.html");
        using var _ = await SendAsync(request, ct).ConfigureAwait(false);
    }

    public void Dispose() => _http.Dispose();

    [GeneratedRegex("""<img[^>]*\bsrc\s*=\s*["'](data:[^"']+)["']""", RegexOptions.IgnoreCase)]
    private static partial Regex TokenImage();

    [GeneratedRegex(@"var\s+CGIs\s*=\s*\[([^\]]*)\]")]
    private static partial Regex CgiList();

    [GeneratedRegex("\"([^\"]+)\"")]
    private static partial Regex QuotedString();

    [GeneratedRegex("""wst_connecting\s*=\s*"1"(?!\d)""")]
    private static partial Regex WstConnecting();

    [GeneratedRegex("publicKey_base64\\s*=\\s*\"([^\"]+)\"")]
    private static partial Regex PublicKey();

    [GeneratedRegex("""LOGIN\s*=\s*parseInt\(\s*"(\d+)"\s*\)""")]
    private static partial Regex LoginState();
}

internal sealed record PageData(string Page, string Html, IReadOnlyList<(string Name, string Source)> Scripts);
