using Anoa.Connectors;
using Anoa.Core.Logs;
using Anoa.Core.Storage;

namespace Anoa.Server.Api;

/// <summary>Adds what each log line means and which devices it mentions. The stored text is never changed.</summary>
public sealed class LogEnricher(AnoaDatabase db, ILogInterpreter interpreter)
{
    public IReadOnlyList<LogDto> Enrich(IReadOnlyList<StoredLog> logs)
    {
        if (logs.Count == 0) return [];
        var directory = DeviceDirectory.Load(db);
        return logs.Select(l => Enrich(l, directory)).ToList();
    }

    private LogDto Enrich(StoredLog l, DeviceDirectory directory)
    {
        var ev = interpreter.Interpret(l.Category, l.Message);
        var refs = LogReferences.Find(l.Message).Select(r =>
        {
            var mac = directory.Resolve(r, l.Timestamp);
            var device = directory.Device(mac);
            // A DHCP line names the host itself; use that for a device Anoa hasn't seen.
            var name = device is not null ? DeviceDirectory.NameOf(device)
                : ev?.Args.GetValueOrDefault("host") is { Length: > 0 } host && mac != null
                  && string.Equals(ev.Args.GetValueOrDefault("mac"), mac, StringComparison.OrdinalIgnoreCase) ? host : null;
            return new LogRefDto(r.Start, r.Length, r.Kind, r.Text, mac, name, device is not null);
        }).ToList();
        return new LogDto(l.Id, l.Timestamp, l.Category, l.Severity, l.Message,
            ev is null ? null : new LogEventDto(ev.Kind, ev.Args), refs.Count == 0 ? null : refs,
            l.Unit == AnoaDatabase.MainUnit ? null : l.Unit);
    }
}

/// <summary>For connectors that don't know their log format: no events, no band markers.</summary>
public sealed class NoLogInterpreter : ILogInterpreter
{
    public LogEvent? Interpret(string category, string message) => null;
    public IReadOnlyList<string> BandMarkers(Band band) => [];
}
