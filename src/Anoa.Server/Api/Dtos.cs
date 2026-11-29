using Anoa.Connectors;
using Anoa.Core.Collection;
using Anoa.Core.Storage;

namespace Anoa.Server.Api;

public sealed record RouterInfoDto(string? Vendor, string? Model, string? Firmware, string? Hostname, string? Mode, Uri AdminUrl, string Connector);

/// <summary>A router in the mesh. Name is the user's name for it, else what the router reports; Key is what <c>PUT /api/mesh/{key}</c> takes.</summary>
/// <param name="Polling">For a satellite: whether Anoa can log in to it to read its signal data and logs.</param>
public sealed record MeshNodeDto(string Id, string Key, string? Name, string? ReportedName, string? Location, MeshRole Role, string? Address, string? Mac,
    Band Backhaul, string? ParentId, int Clients, UnitPollState? Polling = null);

/// <summary>
/// A router Anoa polls. Unit is null for the main router (the one ROUTER_URL points to) and the MAC for a satellite;
/// it is what <c>/api/logs?unit=</c> and the traffic data use. Setting is the .env setting that holds its password.
/// </summary>
public sealed record UnitDto(string? Unit, string? Key, string? Name, string? Location, MeshRole Role, string? Address, UnitPollState State,
    string Setting, DateTimeOffset? LastPollAt, DateTimeOffset? LastOkAt, string? LastError, DateTimeOffset? RetryAt, string? AdminUrl);

/// <summary>Traffic per router and port: packets per second in each bucket (null for no data) and totals over the range.</summary>
public sealed record TrafficDto(DateTimeOffset From, DateTimeOffset To, int BucketSeconds, IReadOnlyList<DateTimeOffset> Buckets,
    IReadOnlyList<TrafficInterfaceDto> Interfaces);

public sealed record TrafficInterfaceDto(string? Unit, string Interface, Band Band, IReadOnlyList<double?> Rx, IReadOnlyList<double?> Tx,
    long RxPackets, long TxPackets, long RxErrors, long TxErrors, int Restarts);

public sealed record UnitLabelDto(string? Name, string? Location);

/// <summary>
/// The router the main unit's WAN port connects to. Only inferred: it is there when the WAN address is private
/// (another router does NAT in front of this one), and its address is the WAN gateway.
/// </summary>
public sealed record UpstreamDto(string? Address, string? WanAddress, bool Connected);

public sealed record MapDeviceDto(string Mac, string DisplayName, string? Address, Band Band, int? Signal, string? NodeId, bool Online,
    DateTimeOffset LastSeen, bool RandomMac);

/// <summary>Everything the network map draws. Offline devices are the ones seen in the last <c>OfflineDays</c> days, under the unit they were last on.</summary>
public sealed record NetworkMapDto(DateTimeOffset? AsOf, UpstreamDto? Upstream, IReadOnlyList<MeshNodeDto> Units, IReadOnlyList<MapDeviceDto> Devices,
    int OfflineDays);

public sealed record ClientCountsDto(int Online, IReadOnlyDictionary<string, int> ByBand, IReadOnlyDictionary<string, int> ByNode);

public sealed record OverviewDto(
    DateTimeOffset? AsOf,
    RouterInfoDto Router,
    NetworkStatus? Network,
    IReadOnlyList<MeshNodeDto> Mesh,
    ClientCountsDto Clients,
    CollectorState Collector,
    IReadOnlyList<LogDto> RecentEvents);

public sealed record ClientDto(
    string Mac,
    string DisplayName,
    string? Name,
    string? Nickname,
    string? Address,
    Band Band,
    int? Signal,
    string? NodeId,
    string? NodeName,
    bool Online,
    DateTimeOffset FirstSeen,
    DateTimeOffset LastSeen,
    string? LinkType,
    bool RandomMac,
    DeviceHintDto Hint);

/// <summary>Clues to what a device is: the MAC's registered maker and a guess at its kind (from its name or maker).</summary>
public sealed record DeviceHintDto(string? Vendor, string? VendorOrganization, Anoa.Core.Identify.DeviceKind? Kind, Anoa.Core.Identify.HintSource? Source)
{
    public static DeviceHintDto For(string mac, string? reportedName)
    {
        var h = Anoa.Core.Identify.DeviceHints.For(mac, reportedName);
        return new DeviceHintDto(h.Vendor?.Name, h.Vendor?.Organization, h.Kind, h.Source);
    }
}

public sealed record ClientsDto(DateTimeOffset? AsOf, IReadOnlyList<ClientDto> Clients);

public sealed record ClientSampleDto(DateTimeOffset At, Band Band, int? Signal, string? NodeId, string? Address);

public sealed record SegmentDto(DateTimeOffset From, DateTimeOffset To);

/// <summary>A run of time on one router and band, or offline. NodeName is the name shown for the router now.</summary>
public sealed record ConnectionDto(DateTimeOffset From, DateTimeOffset To, bool Online, string? NodeId, string? NodeName, Band Band, int Polls);

public sealed record ClientHistoryDto(ClientDto Client, DateTimeOffset From, DateTimeOffset To, IReadOnlyList<ClientSampleDto> Samples,
    IReadOnlyList<SegmentDto> Online, int Polls, int SeenPolls, IReadOnlyList<ConnectionDto> Connections);

/// <param name="Unit">The satellite the line came from (its MAC); null for the main router.</param>
public sealed record LogDto(long Id, DateTimeOffset Timestamp, string Category, LogSeverity Severity, string Message,
    LogEventDto? Event = null, IReadOnlyList<LogRefDto>? Refs = null, string? Unit = null);

/// <summary>What the line means (see <see cref="LogEventKinds"/>), for phrasing it in the UI.</summary>
public sealed record LogEventDto(string Kind, IReadOnlyDictionary<string, string> Args);

/// <summary>An address in the message: its span, the device it points to and that device's name.</summary>
public sealed record LogRefDto(int Start, int Length, Anoa.Core.Logs.LogRefKind Kind, string Text, string? Mac, string? Name, bool Known);

/// <summary>One setting: where it came from, its value (masked when secret) and what the catalogue says about it.</summary>
public sealed record ConfigItemDto(string Section, string Key, string? Value, bool Secret, LocalText Label, LocalText? Note,
    ConfigFormat Format, string? Unit, IReadOnlyDictionary<string, LocalText>? Choices, int Order, bool Undescribed);

/// <summary>A card on the config page. <c>Raw</c> holds the settings the catalogue doesn't describe, shown as written.</summary>
public sealed record ConfigSubgroupDto(LocalText? Label, bool Raw, IReadOnlyList<ConfigItemDto> Items);

/// <summary>A group in the config page's menu (see <see cref="ConfigGroups"/>).</summary>
public sealed record ConfigGroupDto(string Id, int Count, IReadOnlyList<ConfigSubgroupDto> Subgroups);

public sealed record ConfigDto(DateTimeOffset? AsOf, IReadOnlyList<ConfigGroupDto> Groups);

public sealed record ConfigChangeDto(string Section, string? SectionLabel, string Key, LocalText Label, string Group, LocalText? Subgroup,
    ConfigFormat Format, string? Unit, IReadOnlyDictionary<string, LocalText>? Choices, string? Before, string? After, bool Secret);

public sealed record ConfigVersionDto(long Id, DateTimeOffset FirstSeen, DateTimeOffset LastSeen, int Items, IReadOnlyList<ConfigChangeDto> Changes);

public sealed record RetentionPolicyDto(int FullDetailDays, int HourlyDays, int DebugLogDays);

public sealed record StorageDto(long SizeBytes, IReadOnlyDictionary<string, long> Rows, DateTimeOffset? OldestPoll, DateTimeOffset? OldestHourly,
    DateTimeOffset? OldestDaily, DateTimeOffset? OldestLog, RetentionPolicyDto Policy, RetentionResult? LastRun);

public sealed record AdminSessionDto(bool Enabled, bool Active, DateTimeOffset? ExpiresAt);

public sealed record AdminLoginDto(string? Password);

public sealed record NicknameDto(string? Nickname);
