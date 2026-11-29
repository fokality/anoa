using System.Net;

namespace Anoa.Connectors;

/// <summary>
/// A named value, used for vendor-specific extras and for configuration items.
/// Secret values (Wi-Fi keys, PINs, passwords) are flagged so Anoa can mask them.
/// </summary>
public sealed record NamedValue(string Key, string? Value, bool IsSecret = false, string? Label = null)
{
    public override string ToString() => $"{Key} = {(IsSecret ? "••••••" : Value)}";
}

public enum Band
{
    Unknown,
    Wired,
    Ghz2_4,
    Ghz5,
    Ghz6,
}

public enum MeshRole
{
    Standalone,
    Controller,
    Agent,
}

public enum LogSeverity
{
    Debug,
    Info,
    Notice,
    Warning,
    Error,
}

public sealed record DeviceIdentity(
    string Vendor,
    string Model,
    string FirmwareVersion,
    string? Hostname,
    string? OperatingMode,
    IReadOnlyList<NamedValue> Extra);

public sealed record NetworkStatus(
    WanStatus Wan,
    LanStatus Lan,
    Ipv6Status? Ipv6,
    IReadOnlyList<NamedValue> Extra);

public sealed record WanStatus(
    bool Connected,
    string? ConnectionType,
    IPAddress? Address,
    string? SubnetMask,
    IPAddress? Gateway,
    IReadOnlyList<IPAddress> DnsServers,
    int? Mtu,
    DateTimeOffset? LeaseObtained,
    DateTimeOffset? LeaseExpires);

public sealed record LanStatus(
    IPAddress? Address,
    string? SubnetMask,
    bool? DhcpServerEnabled);

public sealed record Ipv6Status(
    string? Mode,
    bool Connected,
    IReadOnlyList<string> GlobalAddresses,
    IPAddress? Gateway,
    IReadOnlyList<IPAddress> DnsServers);

/// <summary>One observation of a client at poll time.</summary>
/// <param name="Mac">MAC address, uppercase, colon-separated.</param>
/// <param name="NodeId">Id of the <see cref="MeshNode"/> the client is attached to, if known.</param>
/// <param name="Signal">Signal strength as the router reports it. See <paramref name="SignalUnit"/>.</param>
public sealed record ClientSample(
    string Mac,
    string? Name,
    IPAddress? Address,
    Band Band,
    int? Signal,
    SignalUnit SignalUnit,
    int? PhyRateMbps,
    string? NodeId,
    IReadOnlyList<NamedValue> Extra);

public enum SignalUnit
{
    None,
    /// <summary>dBm (negative numbers).</summary>
    Dbm,
    /// <summary>Vendor-specific 0 to 100 scale, higher is better.</summary>
    Percent,
    /// <summary>Raw RSSI value as reported (vendor scale, higher is better).</summary>
    Rssi,
}

public sealed record MeshNode(
    string Id,
    string? Name,
    string? Mac,
    IPAddress? Address,
    MeshRole Role,
    string? ParentId,
    Band BackhaulBand,
    IReadOnlyList<NamedValue> Extra);

/// <summary>Cumulative counters since the router booted. Anoa computes deltas and handles resets.</summary>
public sealed record InterfaceCounters(
    string Interface,
    Band Band,
    long? TxPackets,
    long? TxErrors,
    long? RxPackets,
    long? RxErrors,
    long? TxBytes,
    long? RxBytes);

public sealed record LogEntry(
    DateTimeOffset Timestamp,
    string Category,
    LogSeverity Severity,
    string Message);

/// <summary>Router configuration as a generic tree, so Anoa can store, diff and show it for any vendor.</summary>
public sealed record ConfigSnapshot(IReadOnlyList<ConfigSection> Sections);

public sealed record ConfigSection(
    string Id,
    string? Label,
    IReadOnlyList<NamedValue> Items,
    IReadOnlyList<ConfigSection> Sections);
