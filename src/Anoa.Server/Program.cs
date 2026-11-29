using System.Text.Json.Serialization;
using Anoa.Connectors;
using Anoa.Connectors.Buffalo;
using Anoa.Connectors.Demo;
using Anoa.Core.Collection;
using Anoa.Core.Storage;
using Anoa.Server;
using Anoa.Server.Api;

DotEnv.Load(Environment.GetEnvironmentVariable("ANOA_ENV_FILE") ?? ".env");

// `Anoa.Server --healthcheck` for the container HEALTHCHECK (the runtime image has no shell or curl).
if (args.Contains("--healthcheck"))
{
    var healthPort = Environment.GetEnvironmentVariable("ANOA_PORT") is { Length: > 0 } hp ? hp : "8080";
    try
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        using var res = await http.GetAsync($"http://127.0.0.1:{healthPort}/api/health");
        return res.IsSuccessStatusCode ? 0 : 1;
    }
    catch (Exception)
    {
        return 1;
    }
}

static string Required(string key) =>
    Environment.GetEnvironmentVariable(key) is { Length: > 0 } v ? v : throw new InvalidOperationException($"{key} is not set.");

IRouterConnectorFactory[] factories = [new BuffaloConnectorFactory(), new DemoConnectorFactory()];
var routerType = Environment.GetEnvironmentVariable("ROUTER_TYPE") is { Length: > 0 } t ? t : "buffalo";
var factory = factories.FirstOrDefault(f => f.Info.Id.Equals(routerType, StringComparison.OrdinalIgnoreCase))
    ?? throw new InvalidOperationException($"Unknown ROUTER_TYPE '{routerType}'. Available: {string.Join(", ", factories.Select(f => f.Info.Id))}");

static TimeZoneInfo routerTimeZone() => Environment.GetEnvironmentVariable("ROUTER_TIMEZONE") is { Length: > 0 } tz
    ? TimeZoneInfo.FindSystemTimeZoneById(tz)
    : TimeZoneInfo.Local;

var builder = WebApplication.CreateBuilder(args);
var port = Environment.GetEnvironmentVariable("ANOA_PORT") is { Length: > 0 } p ? int.Parse(p) : 8080;
// "*" listens on IPv6 and IPv4 (falling back to IPv4 only where IPv6 is off). IPv4-only breaks
// rootless Podman when the host has IPv6: pasta accepts the IPv6 connection, then resets it.
builder.WebHost.UseUrls($"http://*:{port}");

builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    o.SerializerOptions.Converters.Add(new IpAddressConverter());
    o.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
});

var isDemo = factory is DemoConnectorFactory;
builder.Services.AddSingleton(_ => factory.Create(new ConnectorOptions
{
    // The demo connector needs no router, so these may be left out.
    BaseUri = new Uri(isDemo ? "http://router.demo.invalid/" : Required("ROUTER_URL")),
    Username = isDemo ? "demo" : Required("ROUTER_USERNAME"),
    Password = isDemo ? "demo" : Required("ROUTER_PASSWORD"),
    RouterTimeZone = routerTimeZone(),
}));
builder.Services.AddSingleton(_ =>
{
    var dataDir = Environment.GetEnvironmentVariable("ANOA_DATA_DIR") is { Length: > 0 } d ? d : "data";
    var db = new AnoaDatabase(Path.Combine(dataDir, "anoa.db"));
    db.Migrate();
    if (isDemo) DemoSeeder.SeedIfEmpty(db, routerTimeZone(), Environment.GetEnvironmentVariable("ANOA_DEMO_DAYS") is { Length: > 0 } dd ? int.Parse(dd) : 45);
    return db;
});
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<ILogInterpreter>(factory as ILogInterpreter ?? new NoLogInterpreter());
builder.Services.AddSingleton<IConfigCatalogue>(factory as IConfigCatalogue ?? new NoConfigCatalogue());
builder.Services.AddSingleton<LogEnricher>();
builder.Services.AddSingleton<IUnitLogins, EnvUnitLogins>();
// Satellites are the same kind of router as the main one, at the address the main router's mesh list gives.
builder.Services.AddSingleton(sp => new Satellites(
    (url, login) => factory.Create(new ConnectorOptions { BaseUri = url, Username = login.Username, Password = login.Password, RouterTimeZone = routerTimeZone() }),
    sp.GetRequiredService<IUnitLogins>(), sp.GetRequiredService<TimeProvider>(), sp.GetRequiredService<ILogger<Satellites>>()));
builder.Services.AddSingleton<Collector>();
builder.Services.AddSingleton<AdminAuth>();
builder.Services.AddHostedService<CollectorService>();
builder.Services.AddSingleton(new RetentionPolicy());
builder.Services.AddSingleton<RetentionService>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<RetentionService>());

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();
app.MapAnoaApi();
// Client-side routes fall back to the SPA; unknown /api paths stay 404.
app.MapFallback("/api/{**path}", () => Results.NotFound());
app.MapFallbackToFile("index.html");

await app.RunAsync();
return 0;
