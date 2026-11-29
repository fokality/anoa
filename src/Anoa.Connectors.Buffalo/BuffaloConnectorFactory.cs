namespace Anoa.Connectors.Buffalo;

public sealed class BuffaloConnectorFactory : IRouterConnectorFactory, ILogInterpreter, IConfigCatalogue
{
    public static readonly ConnectorInfo ConnectorInfo = new(
        Id: "buffalo",
        DisplayName: "Buffalo AirStation",
        Version: typeof(BuffaloConnectorFactory).Assembly.GetName().Version?.ToString(3) ?? "0.0.0",
        TestedModels: ["WNR-5400XE6P firmware 1.30"]);

    public ConnectorInfo Info => ConnectorInfo;

    public IRouterConnector Create(ConnectorOptions options, HttpMessageHandler? handler = null) =>
        new BuffaloConnector(options, handler);

    public LogEvent? Interpret(string category, string message) => BuffaloLogInterpreter.Interpret(category, message);

    public IReadOnlyList<string> BandMarkers(Band band) => BuffaloLogInterpreter.BandMarkers(band);

    public ConfigSetting? Describe(string section, string key) => BuffaloConfigCatalogue.Describe(section, key);
}
