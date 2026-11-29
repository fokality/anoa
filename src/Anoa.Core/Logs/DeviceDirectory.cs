using Anoa.Core.Storage;

namespace Anoa.Core.Logs;

/// <summary>Who an address in a log line belongs to, from the devices Anoa has seen.</summary>
public sealed class DeviceDirectory
{
    private readonly Dictionary<string, DeviceRecord> _byMac;
    private readonly ILookup<string, AddressLease> _byAddress;

    public DeviceDirectory(IEnumerable<DeviceRecord> devices, IEnumerable<AddressLease> leases)
    {
        _byMac = devices.ToDictionary(d => d.Mac, StringComparer.OrdinalIgnoreCase);
        _byAddress = leases.ToLookup(l => l.Address, StringComparer.Ordinal);
    }

    public static DeviceDirectory Load(AnoaDatabase db) => new(db.Devices(), db.AddressLeases());

    public DeviceRecord? Device(string? mac) => mac != null && _byMac.TryGetValue(mac, out var d) ? d : null;

    /// <summary>The MAC that held <paramref name="address"/> at <paramref name="at"/>, or the nearest in time.</summary>
    public string? MacFor(string address, DateTimeOffset at)
    {
        var candidates = _byAddress[address].ToList();
        if (candidates.Count > 0)
            return candidates.MinBy(l => at < l.From ? l.From - at : at > l.To ? at - l.To : TimeSpan.Zero)!.Mac;
        return _byMac.Values.FirstOrDefault(d => d.Address == address)?.Mac;
    }

    /// <summary>The MAC a reference points to, resolving IPv4 addresses by time.</summary>
    public string? Resolve(LogRef r, DateTimeOffset at) => r.Mac ?? (r.Kind == LogRefKind.Ipv4 ? MacFor(r.Text, at) : null);

    /// <summary>What to call a device: its nickname, else the name it reports.</summary>
    public static string? NameOf(DeviceRecord d) => d.Nickname ?? d.Name;
}

/// <summary>A device held an IPv4 address between two sample times.</summary>
public sealed record AddressLease(string Address, string Mac, DateTimeOffset From, DateTimeOffset To);
