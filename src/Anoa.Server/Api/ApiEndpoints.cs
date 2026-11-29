using Anoa.Connectors;
using Anoa.Core.Collection;
using Anoa.Core.History;
using Traffic = Anoa.Core.History.Traffic;
using Anoa.Core.Logs;
using Anoa.Core.Storage;

namespace Anoa.Server.Api;

public static class ApiEndpoints
{
    public const string Mask = "••••••";

    public static void MapAnoaApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/health", (IRouterConnector c) => Results.Ok(new { status = "ok", version = AppVersion, connector = c.Info, adminUrl = c.AdminUri }));

        // ---- collector control ----
        api.MapGet("/collector", (Collector c) => c.GetState());
        api.MapPost("/collector/pause", async (Collector c, int? minutes, CancellationToken ct) =>
        {
            await c.PauseAsync(minutes is > 0 ? TimeSpan.FromMinutes(minutes.Value) : null, "Paused from Anoa.", ct);
            return c.GetState();
        });
        api.MapPost("/collector/resume", async (Collector c, CancellationToken ct) => { await c.ResumeAsync(ct); return c.GetState(); });
        api.MapPost("/collector/boost", async (Collector c, int? minutes, CancellationToken ct) =>
        {
            await c.BoostAsync(minutes is > 0 ? TimeSpan.FromMinutes(minutes.Value) : null, ct);
            return c.GetState();
        });
        api.MapPut("/collector/interval", async (Collector c, int minutes, CancellationToken ct) =>
        {
            try { await c.SetIntervalAsync(TimeSpan.FromMinutes(minutes), ct); return Results.Ok(c.GetState()); }
            catch (ArgumentOutOfRangeException e) { return Results.BadRequest(new { error = e.Message }); }
        });
        api.MapGet("/collector/polls", (AnoaDatabase db, int? limit) => db.RecentPolls(Math.Clamp(limit ?? 20, 1, 200)));

        // ---- data ----
        api.MapGet("/overview", Overview);
        api.MapGet("/status", (AnoaDatabase db) =>
        {
            var identity = db.LatestSnapshot<DeviceIdentity>("identity", out _);
            var status = db.LatestSnapshot<NetworkStatus>("status", out var seen);
            return status is null ? Results.NoContent() : Results.Ok(new { identity, status, asOf = seen });
        });
        api.MapGet("/devices", (AnoaDatabase db) => db.Devices());
        api.MapGet("/clients", Clients);
        api.MapGet("/clients/{mac}/history", ClientHistory);
        api.MapPut("/clients/{mac}/nickname", (AnoaDatabase db, TimeProvider time, string mac, NicknameDto body) =>
        {
            if (body.Nickname is { Length: > 64 }) return Results.BadRequest(new { error = "Nickname is too long (64 characters at most)." });
            var m = NormalizeMac(mac);
            if (db.SetNickname(m, body.Nickname)) return Results.NoContent();
            // A device seen only in the logs can be named too; that adds it.
            if (string.IsNullOrWhiteSpace(body.Nickname) || !MacPattern.IsMatch(m)) return Results.NotFound();
            db.NameDevice(m, body.Nickname, time.GetUtcNow());
            return Results.NoContent();
        });
        api.MapGet("/map", Map);
        api.MapGet("/units", Units);
        api.MapGet("/traffic", TrafficData);
        api.MapPut("/mesh/{key}", (AnoaDatabase db, TimeProvider time, string key, UnitLabelDto body) =>
        {
            if (body.Name is { Length: > 64 } || body.Location is { Length: > 64 })
                return Results.BadRequest(new { error = "Names and locations are 64 characters at most." });
            var nodes = db.MeshNodesInLatestPoll(out _);
            var unit = nodes.Select(AnoaDatabase.UnitKey).FirstOrDefault(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));
            if (unit == null) return Results.NotFound();
            db.SetUnitLabel(unit, body.Name, body.Location, time.GetUtcNow());
            return Results.NoContent();
        });
        api.MapGet("/logs", Logs);
        api.MapGet("/logs/categories", (AnoaDatabase db) => db.LogCategories().Select(c => new { category = c.Category, count = c.Count }));
        api.MapGet("/config", (AnoaDatabase db, IConfigCatalogue catalogue) =>
        {
            var config = db.LatestSnapshot<ConfigSnapshot>("config", out var seen);
            return ConfigView.Build(config, seen, catalogue);
        });
        api.MapGet("/config/history", ConfigHistory);

        // ---- storage ----
        api.MapGet("/storage", Storage);
        api.MapPost("/storage/retention", async (RetentionService r, AnoaDatabase db, RetentionPolicy p, CancellationToken ct) =>
        {
            await r.RunAsync(ct);
            return Storage(db, p, r);
        });
        api.MapPost("/storage/compact", async (AnoaDatabase db, RetentionPolicy p, RetentionService r, CancellationToken ct) =>
        {
            await Task.Run(db.Compact, ct);
            return Storage(db, p, r);
        });

        // ---- admin mode ----
        api.MapGet("/admin/session", (AdminAuth auth, HttpContext http) =>
        {
            var exp = auth.Check(http);
            return new AdminSessionDto(auth.Enabled, exp != null, exp);
        });
        api.MapPost("/admin/session", (AdminAuth auth, HttpContext http, AdminLoginDto body) =>
        {
            switch (auth.Login(body.Password, out var token))
            {
                case AdminAuth.LoginResult.Ok:
                    AdminAuth.SetCookie(http, token!);
                    return Results.Ok(new AdminSessionDto(true, true, DateTimeOffset.UtcNow + AdminAuth.SessionLifetime));
                case AdminAuth.LoginResult.Disabled:
                    return Results.Problem("Admin mode is not enabled. Set ANOA_ADMIN_PASSWORD.", statusCode: 404);
                case AdminAuth.LoginResult.LockedOut:
                    return Results.Problem("Too many attempts. Try again in a few minutes.", statusCode: 429);
                default:
                    return Results.Problem("Wrong password.", statusCode: 401);
            }
        });
        api.MapDelete("/admin/session", (AdminAuth auth, HttpContext http) => { auth.Logout(http); return Results.NoContent(); });
        api.MapGet("/admin/config/secret", (AdminAuth auth, HttpContext http, AnoaDatabase db, string section, string key) =>
        {
            if (auth.Check(http) == null) return Results.Unauthorized();
            var config = db.LatestSnapshot<ConfigSnapshot>("config", out _);
            var item = config == null ? null : ConfigView.Flatten(config.Sections).FirstOrDefault(s => s.Id == section)?.Items.FirstOrDefault(i => i.Key == key);
            return item == null ? Results.NotFound() : Results.Ok(new { section, key, value = item.Value });
        });
        api.MapGet("/admin/router-password", (AdminAuth auth, HttpContext http) =>
            auth.Check(http) == null
                ? Results.Unauthorized()
                : Results.Ok(new { username = Environment.GetEnvironmentVariable("ROUTER_USERNAME"), password = Environment.GetEnvironmentVariable("ROUTER_PASSWORD") }));
    }

    private static OverviewDto Overview(AnoaDatabase db, Collector collector, IRouterConnector connector, LogEnricher logs)
    {
        var identity = db.LatestSnapshot<DeviceIdentity>("identity", out _);
        var status = db.LatestSnapshot<NetworkStatus>("status", out var statusSeen);
        var latest = db.LatestClientPoll();
        var clients = latest is { } p ? db.ClientsInPoll(p.Id) : [];
        var mesh = MeshNodes(db, clients, collector);
        var counts = new ClientCountsDto(
            clients.Count,
            clients.GroupBy(c => c.Band.ToString()).ToDictionary(g => g.Key, g => g.Count()),
            clients.Where(c => c.NodeId != null).GroupBy(c => c.NodeId!).ToDictionary(g => g.Key, g => g.Count()));
        var events = logs.Enrich(db.Logs(new LogQuery { MinSeverity = LogSeverity.Notice, Limit = 8 }));

        return new OverviewDto(
            Max(statusSeen, latest?.At),
            new RouterInfoDto(identity?.Vendor, identity?.Model, identity?.FirmwareVersion, identity?.Hostname, identity?.OperatingMode,
                connector.AdminUri, connector.Info.DisplayName),
            status, mesh, counts, collector.GetState(), events);
    }

    /// <summary>The mesh in the latest poll, with the user's names and locations, and how many of <paramref name="online"/> each unit serves.</summary>
    private static List<MeshNodeDto> MeshNodes(AnoaDatabase db, IReadOnlyList<StoredClient> online, Collector? collector = null)
    {
        var labels = db.UnitLabels();
        var polling = (collector?.SatelliteStatus() ?? []).ToDictionary(u => u.Key, u => u.State, StringComparer.OrdinalIgnoreCase);
        return db.MeshNodesInLatestPoll(out _).Select(n =>
        {
            var key = AnoaDatabase.UnitKey(n);
            var label = labels.GetValueOrDefault(key);
            return new MeshNodeDto(n.Id, key, label?.Name ?? n.Name, n.Name, label?.Location, n.Role, n.Address?.ToString(), n.Mac,
                n.BackhaulBand, n.ParentId, online.Count(c => c.NodeId == n.Id),
                n.Role == MeshRole.Agent && polling.TryGetValue(key, out var st) ? st : null);
        }).ToList();
    }

    /// <summary>The main router and each satellite, with how polling it is going.</summary>
    private static List<UnitDto> Units(AnoaDatabase db, Collector collector, IRouterConnector connector)
    {
        var nodes = MeshNodes(db, [], collector);
        var state = collector.GetState();
        var main = nodes.FirstOrDefault(n => n.Role == MeshRole.Controller);
        var mainOk = state.LastOutcome is null ? UnitPollState.Waiting
            : state.LastOutcome is "ok" or "paused" ? UnitPollState.Ok
            : state.LastError?.Contains(nameof(RouterAuthenticationException)) == true ? UnitPollState.Rejected
            : state.LastError?.Contains(nameof(RouterUnreachableException)) == true ? UnitPollState.Unreachable : UnitPollState.Failed;
        var list = new List<UnitDto>
        {
            new(null, main?.Key, main?.Name, main?.Location, main?.Role ?? MeshRole.Standalone, connector.AdminUri.Host, mainOk, "ROUTER_PASSWORD",
                state.LastPollAt, null, state.LastOutcome == "failed" ? state.LastError : null, null, connector.AdminUri.ToString()),
        };
        var byKey = nodes.ToDictionary(n => n.Key, StringComparer.OrdinalIgnoreCase);
        foreach (var u in collector.SatelliteStatus())
        {
            var n = byKey.GetValueOrDefault(u.Key);
            list.Add(new UnitDto(u.Key, u.Key, n?.Name, n?.Location, MeshRole.Agent, u.Address, u.State, u.Setting, u.LastPollAt, u.LastOkAt,
                u.LastError, u.RetryAt, u.Address is { Length: > 0 } a ? $"http://{(a.Contains(':') ? $"[{a}]" : a)}/" : null));
        }
        return list;
    }

    private static TrafficDto TrafficData(AnoaDatabase db, int? hours)
    {
        var to = DateTimeOffset.UtcNow;
        var from = to - TimeSpan.FromHours(Math.Clamp(hours ?? 24, 1, 24 * 31));
        var t = Traffic.Build(db.CounterReadings(from), from, to, 288, TimeSpan.FromHours(2));
        return new TrafficDto(from, to, (int)t.BucketSize.TotalSeconds, t.Buckets, t.Interfaces.Select(i => new TrafficInterfaceDto(
            i.Unit == AnoaDatabase.MainUnit ? null : i.Unit, i.Interface, i.Band, Round(i.RxRate), Round(i.TxRate),
            i.RxPackets, i.TxPackets, i.RxErrors, i.TxErrors, i.Restarts)).ToList());
    }

    private static List<double?> Round(IReadOnlyList<double?> v) => v.Select(x => x is { } d ? Math.Round(d, 2) : (double?)null).ToList();

    /// <summary>Node id to the name shown for it (the user's name when set).</summary>
    private static Dictionary<string, string?> NodeNames(AnoaDatabase db) =>
        MeshNodes(db, []).ToDictionary(n => n.Id, n => n.Name);

    private static NetworkMapDto Map(AnoaDatabase db, RetentionPolicy policy, TimeProvider time, Collector collector)
    {
        var latest = db.LatestClientPoll();
        var online = latest is { } p ? db.ClientsInPoll(p.Id) : [];
        var units = MeshNodes(db, online, collector);
        var onlineMacs = online.Select(c => c.Mac).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var days = Math.Max(1, (int)Math.Round(policy.FullDetail.TotalDays));
        var offline = db.LastSightings(time.GetUtcNow() - TimeSpan.FromDays(days)).Where(c => !onlineMacs.Contains(c.Mac));
        var devices = online.Select(c => ToMapDevice(c, true)).Concat(offline.Select(c => ToMapDevice(c, false))).ToList();

        var status = db.LatestSnapshot<NetworkStatus>("status", out var statusSeen);
        UpstreamDto? upstream = status?.Wan is { Address: { } wan } w && IsPrivate(wan)
            ? new UpstreamDto(w.Gateway?.ToString(), wan.ToString(), w.Connected)
            : null;
        return new NetworkMapDto(Max(statusSeen, latest?.At), upstream, units, devices, days);
    }

    private static MapDeviceDto ToMapDevice(StoredClient c, bool online) => new(
        c.Mac, c.Nickname ?? c.Name ?? c.Mac, c.Address, c.Band, online ? c.Signal : null, c.NodeId, online, online ? c.At : c.LastSeen, IsRandomMac(c.Mac));

    /// <summary>RFC 1918 and carrier-grade NAT (100.64.0.0/10) IPv4 addresses: a WAN address like this means another router is in front.</summary>
    internal static bool IsPrivate(System.Net.IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        if (ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) return false;
        var b = ip.GetAddressBytes();
        return b[0] == 10 || (b[0] == 172 && b[1] is >= 16 and <= 31) || (b[0] == 192 && b[1] == 168) || (b[0] == 100 && b[1] is >= 64 and <= 127);
    }

    private static ClientsDto Clients(AnoaDatabase db, int? days)
    {
        var latest = db.LatestClientPoll();
        var nodes = NodeNames(db);
        var online = latest is { } p ? db.ClientsInPoll(p.Id) : [];
        var onlineMacs = online.Select(c => c.Mac).ToHashSet();
        var list = online.Select(c => ToDto(c, true, nodes)).ToList();

        var cutoff = DateTimeOffset.UtcNow - TimeSpan.FromDays(Math.Clamp(days ?? 7, 1, 365));
        foreach (var d in db.Devices().Where(d => !onlineMacs.Contains(d.Mac) && d.LastSeen >= cutoff))
            list.Add(new ClientDto(d.Mac, d.Nickname ?? d.Name ?? d.Mac, d.Name, d.Nickname, d.Address, Band.Unknown, null, null, null,
                false, d.FirstSeen, d.LastSeen, null, IsRandomMac(d.Mac), DeviceHintDto.For(d.Mac, d.Name)));
        return new ClientsDto(latest?.At, list);
    }

    private static IResult ClientHistory(AnoaDatabase db, string mac, int? hours)
    {
        mac = NormalizeMac(mac);
        if (db.Device(mac) is not { } device) return Results.NotFound();
        var to = DateTimeOffset.UtcNow;
        var from = to - TimeSpan.FromHours(Math.Clamp(hours ?? 24, 1, 24 * 366));
        var samples = db.ClientHistory(mac, from);
        var polls = db.ClientPollTimes(from);
        var rollups = db.ClientRollups(mac, from);
        var pollRollups = db.PollRollups(from);
        var nodes = NodeNames(db);

        // Slots: each raw client poll, plus each rolled-up hour or day (older data). Seen = polls in the slot that saw the client.
        var sampleAt = samples.GroupBy(s => s.At).ToDictionary(g => g.Key, g => g.Last());
        var rollupAt = rollups.GroupBy(r => r.Bucket).ToDictionary(g => g.Key, g => g.Last());
        var slots = pollRollups.Where(p => p.ClientPolls > 0)
            .Select(p => rollupAt.GetValueOrDefault(p.Bucket) is { } r
                ? new PresenceSlot(p.Bucket, p.End, p.ClientPolls, r.Samples, r.NodeId, r.Band)
                : new PresenceSlot(p.Bucket, p.End, p.ClientPolls, 0, null, Band.Unknown))
            .Concat(polls.Select(t => sampleAt.GetValueOrDefault(t) is { } s
                ? new PresenceSlot(t, t, 1, 1, s.NodeId, s.Band)
                : new PresenceSlot(t, t, 1, 0, null, Band.Unknown)))
            .OrderBy(s => s.Start).ToList();

        // Runs on one router and band, and offline gaps. Online segments are the online runs joined up.
        var runs = ConnectionHistory.Build(slots);
        var segments = new List<SegmentDto>();
        foreach (var r in runs.Where(r => r.Online))
        {
            if (segments.Count > 0 && segments[^1].To == r.From) segments[^1] = segments[^1] with { To = r.To };
            else segments.Add(new SegmentDto(r.From, r.To));
        }
        var connections = runs.Select(r => new ConnectionDto(r.From, r.To, r.Online, r.NodeId,
            r.NodeId != null && nodes.TryGetValue(r.NodeId, out var nn) ? nn : null, r.Band, r.Polls)).ToList();

        var history = rollups
            .Select(r => new ClientSampleDto(r.Bucket + (r.End - r.Bucket) / 2, r.Band, r.SignalAvg is { } a ? (int)Math.Round(a) : null, r.NodeId, r.Address))
            .Concat(to - from > TimeSpan.FromDays(7) ? HourlyAverages(samples) : samples.Select(s => new ClientSampleDto(s.At, s.Band, s.Signal, s.NodeId, s.Address)))
            .OrderBy(s => s.At).ToList();

        var latest = samples.LastOrDefault();
        var latestPoll = db.LatestClientPoll();
        var dto = latest != null
            ? ToDto(latest, latestPoll?.At == latest.At, nodes)
            : new ClientDto(device.Mac, device.Nickname ?? device.Name ?? device.Mac, device.Name, device.Nickname, device.Address,
                Band.Unknown, null, null, null, false, device.FirstSeen, device.LastSeen, null, IsRandomMac(device.Mac), DeviceHintDto.For(device.Mac, device.Name));
        return Results.Ok(new ClientHistoryDto(dto, from, to, history, segments, slots.Sum(s => s.Polls), slots.Sum(s => s.Seen), connections));
    }

    /// <summary>For long ranges: one point per hour (mid-hour, average signal, last band/node) so charts stay readable.</summary>
    private static IEnumerable<ClientSampleDto> HourlyAverages(IEnumerable<StoredClient> samples) =>
        samples.GroupBy(s => new DateTimeOffset(s.At.UtcTicks - s.At.UtcTicks % TimeSpan.TicksPerHour, TimeSpan.Zero))
            .Select(g =>
            {
                var last = g.Last();
                var signals = g.Where(s => s.Signal is > 0).Select(s => s.Signal!.Value).ToList();
                return new ClientSampleDto(g.Key.AddMinutes(30), last.Band, signals.Count > 0 ? (int)Math.Round(signals.Average()) : null, last.NodeId, last.Address);
            });

    /// <summary>The release version (without the +commit suffix the SDK appends).</summary>
    private static readonly string AppVersion =
        (typeof(ApiEndpoints).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
            .OfType<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion ?? "0.0.0").Split('+')[0];

    private static StorageDto Storage(AnoaDatabase db, RetentionPolicy p, RetentionService r)
    {
        var s = db.Stats();
        return new StorageDto(s.SizeBytes, s.Rows, s.OldestPoll, s.OldestHourly, s.OldestDaily, s.OldestLog,
            new RetentionPolicyDto((int)p.FullDetail.TotalDays, (int)p.Hourly.TotalDays, (int)p.DebugLogs.TotalDays), r.LastRun());
    }

    private static IResult Logs(AnoaDatabase db, LogEnricher logs, ILogInterpreter interpreter, string? category, string? severity, string? q,
        DateTimeOffset? before, long? beforeId, int? limit, string? device, string? band, string? unit)
    {
        string? unitKey = null;
        if (!string.IsNullOrWhiteSpace(unit))
        {
            unitKey = unit.Trim() == "main" ? AnoaDatabase.MainUnit : NormalizeMac(unit.Trim());
            if (unitKey != AnoaDatabase.MainUnit && !MacPattern.IsMatch(unitKey)) return Results.BadRequest(new { error = "unit must be \"main\" or a MAC address." });
        }
        var min = Enum.TryParse<LogSeverity>(severity, ignoreCase: true, out var s) ? s : LogSeverity.Info;
        var groups = new List<IReadOnlyList<string>>();
        if (!string.IsNullOrWhiteSpace(device))
        {
            var mac = NormalizeMac(device.Trim());
            if (!MacPattern.IsMatch(mac)) return Results.BadRequest(new { error = "device must be a MAC address." });
            // The MAC itself, or the EUI-64 IPv6 address derived from it (DHCPv6 lines).
            groups.Add([mac, LogReferences.Eui64Suffix(mac)]);
        }
        if (!string.IsNullOrWhiteSpace(band))
        {
            if (!Enum.TryParse<Band>(band, ignoreCase: true, out var b)) return Results.BadRequest(new { error = "Unknown band." });
            groups.Add(interpreter.BandMarkers(b));
        }
        return Results.Ok(logs.Enrich(db.Logs(new LogQuery
        {
            ContainsAny = groups.Count == 0 ? null : groups,
            Categories = string.IsNullOrWhiteSpace(category) ? null : category.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            MinSeverity = min,
            Text = q,
            Unit = unitKey,
            Before = before,
            BeforeId = before == null ? null : beforeId,
            Limit = limit ?? 200,
        })));
    }

    /// <summary>Config versions newest first, each with what changed from the one before. Secret values are never included.</summary>
    private static IEnumerable<ConfigVersionDto> ConfigHistory(AnoaDatabase db, IConfigCatalogue catalogue, int? limit)
    {
        var versions = db.SnapshotVersions<ConfigSnapshot>("config");
        var result = new List<ConfigVersionDto>();
        for (int i = 0; i < versions.Count; i++)
        {
            var v = versions[i];
            var changes = i == 0 ? [] : ConfigView.Diff(versions[i - 1].Value, v.Value, catalogue);
            // A stored version can differ only in metadata (e.g. an updated secret rule); fold it into the previous one.
            if (i > 0 && changes.Count == 0)
            {
                result[^1] = result[^1] with { LastSeen = v.LastSeen };
                continue;
            }
            result.Add(new ConfigVersionDto(v.Id, v.FirstSeen, v.LastSeen, ConfigView.Flatten(v.Value.Sections).Sum(s => s.Items.Count), changes));
        }
        result.Reverse();
        return result.Take(Math.Clamp(limit ?? 50, 1, 500));
    }

    private static ClientDto ToDto(StoredClient c, bool online, IReadOnlyDictionary<string, string?> nodes) => new(
        c.Mac, c.Nickname ?? c.Name ?? c.Mac, c.Name, c.Nickname, c.Address, c.Band, c.Signal, c.NodeId,
        c.NodeId != null && nodes.TryGetValue(c.NodeId, out var n) ? n : null, online, c.FirstSeen, c.LastSeen,
        c.Extra.FirstOrDefault(e => e.Key == "link_type")?.Value, IsRandomMac(c.Mac), DeviceHintDto.For(c.Mac, c.Name));


    /// <summary>Locally administered MACs (second hex digit 2, 6, A or E) are usually randomized by phones.</summary>
    private static bool IsRandomMac(string mac) => Anoa.Core.Identify.MacVendors.IsLocallyAdministered(mac);

    private static readonly System.Text.RegularExpressions.Regex MacPattern = new("^(?:[0-9A-F]{2}:){5}[0-9A-F]{2}$");

    private static string NormalizeMac(string mac) => mac.Replace('-', ':').ToUpperInvariant();

    private static DateTimeOffset? Max(DateTimeOffset? a, DateTimeOffset? b) => a == null ? b : b == null ? a : a > b ? a : b;
}
