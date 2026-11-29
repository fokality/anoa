namespace Anoa.Connectors;

/// <param name="Id">Stable lowercase id used in configuration, e.g. "buffalo" (ROUTER_TYPE).</param>
/// <param name="DisplayName">Human-readable name, e.g. "Buffalo AirStation".</param>
/// <param name="Version">Connector version.</param>
/// <param name="TestedModels">Models and firmware versions the connector was tested with.</param>
public sealed record ConnectorInfo(
    string Id,
    string DisplayName,
    string Version,
    IReadOnlyList<string> TestedModels);

[Flags]
public enum ConnectorCapabilities
{
    None = 0,
    Identity = 1 << 0,
    Status = 1 << 1,
    Clients = 1 << 2,
    MeshNodes = 1 << 3,
    Counters = 1 << 4,
    Logs = 1 << 5,
    Config = 1 << 6,
}
