using System.Net;
using System.Text;

using Internal = Anoa.Connectors.Buffalo.Internal;

namespace Anoa.Connectors.Buffalo.Tests;

/// <summary>
/// Fake Buffalo router that serves the scrubbed fw 1.30 recordings and imitates the session
/// rules seen on the real device: cookie session, page token, Referer check, single session.
/// </summary>
internal sealed class FixtureRouter : HttpMessageHandler
{
    public const string Username = "admin";
    public const string Token = "1234567890";
    private static readonly string Root = Path.Combine(AppContext.BaseDirectory, "fixtures", "buffalo-fw130");

    private string? _session;
    private int _counter;

    public bool RejectLogin { get; set; }
    public bool Unreachable { get; set; }
    public int Logins { get; private set; }
    public int Logouts { get; private set; }
    public List<string> Requests { get; } = [];

    /// <summary>Simulates someone else logging in to the router admin.</summary>
    public void KickSession() => _session = null;

    public bool HasSession => _session != null;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        if (Unreachable) throw new HttpRequestException("No route to host");
        var path = request.RequestUri!.AbsolutePath.TrimStart('/');
        var query = System.Web.HttpUtility.ParseQueryString(request.RequestUri.Query);
        Requests.Add($"{request.Method} /{path}");
        var cookie = request.Headers.TryGetValues("Cookie", out var c) ? string.Join(";", c) : "";
        var authed = _session != null && cookie.Contains($"as_session={_session}");

        if (request.Method == HttpMethod.Post && path == "login.cgi")
        {
            var form = System.Web.HttpUtility.ParseQueryString(await request.Content!.ReadAsStringAsync(ct));
            var ok = !RejectLogin && form["name"] == Username && form["httoken"] == Token
                     && !string.IsNullOrEmpty(form["pws"]) && Convert.FromBase64String(form["pws"]!).Length == 256;
            if (!ok) return Redirect("/login.html");
            Logins++;
            _session = $"s{++_counter}";
            var r = Redirect("/");
            r.Headers.Add("Set-Cookie", $"as_session={_session}; path=/");
            return r;
        }
        if (request.Method == HttpMethod.Post && path == "logout.cgi")
        {
            if (!authed) return Redirect("/login.html");
            Logouts++;
            _session = null;
            return Redirect("/login.html");
        }
        if (path == "js/login_state.js")
            return Text($"var auto_state = {{}}; auto_state.LOGIN = parseInt(\"{(authed ? 1 : 0)}\");");

        var isPublic = path is "login.html" || path.StartsWith("js/") || path is "cgi/cgi_login.js" or "cgi/cgi_rsa.js";
        if (!isPublic && !authed) return Redirect("/login.html");

        if (path.StartsWith("cgi/"))
        {
            // The real router wants the token of the page named in Referer; here, the token of that fixture page.
            var referer = request.Headers.Referrer?.AbsolutePath.TrimStart('/');
            if (referer == null || query["_tn"] != PageToken(referer)) return new HttpResponseMessage(HttpStatusCode.NotFound);
            return File(path);
        }
        if (path == "logout.html")
        {
            var login = Encoding.GetEncoding("euc-jp").GetString(System.IO.File.ReadAllBytes(Path.Combine(Root, "login.html")));
            var img = System.Text.RegularExpressions.Regex.Match(login, "<img[^>]*src=\"data:[^\"]+\"[^>]*>").Value;
            return Text($"<html><body onload=\"logout()\">{img}</body></html>");
        }
        return File(path);
    }

    private static string? PageToken(string page)
    {
        var file = Path.Combine(Root, page);
        if (!System.IO.File.Exists(file)) return null;
        var html = Encoding.GetEncoding("euc-jp").GetString(System.IO.File.ReadAllBytes(file));
        return Internal.BuffaloHttpClient.ExtractToken(html);
    }

    private static HttpResponseMessage File(string path)
    {
        var file = Path.Combine(Root, path);
        if (!System.IO.File.Exists(file)) return new HttpResponseMessage(HttpStatusCode.NotFound);
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(System.IO.File.ReadAllBytes(file)) };
    }

    private static HttpResponseMessage Text(string s) =>
        new(HttpStatusCode.OK) { Content = new ByteArrayContent(Encoding.ASCII.GetBytes(s)) };

    private static HttpResponseMessage Redirect(string location)
    {
        var r = new HttpResponseMessage(HttpStatusCode.Found);
        r.Headers.Location = new Uri(location, UriKind.Relative);
        return r;
    }
}
