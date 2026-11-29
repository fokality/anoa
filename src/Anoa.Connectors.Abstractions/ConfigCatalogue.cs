namespace Anoa.Connectors;

/// <summary>Text in the languages the UI offers.</summary>
public sealed record LocalText(string En, string Ja)
{
    public static LocalText Same(string text) => new(text, text);
}

/// <summary>The fixed groups the config page shows, in this order. Connectors place their settings in these.</summary>
public static class ConfigGroups
{
    public const string Internet = "internet";
    public const string Lan = "lan";
    public const string WiFi = "wifi";
    public const string Guest = "guest";
    public const string System = "system";
    public const string Other = "other";

    public static readonly IReadOnlyList<string> Order = [Internet, Lan, WiFi, Guest, System, Other];
}

public enum ConfigFormat
{
    /// <summary>Shown as written.</summary>
    Text,
    /// <summary>"1"/"0" shown as on/off.</summary>
    OnOff,
    /// <summary>Shown through <see cref="ConfigSetting.Choices"/>; unknown codes as written.</summary>
    Choice,
    /// <summary>A number, with <see cref="ConfigSetting.Unit"/> when set.</summary>
    Number,
    /// <summary>An IP address, MAC or host name, shown in a fixed-width font.</summary>
    Address,
}

/// <summary>What a raw setting is, for people: where it goes, its name, a short note and how to show the value.</summary>
public sealed record ConfigSetting(
    string Group,
    LocalText? Subgroup,
    LocalText Label,
    LocalText? Note = null,
    ConfigFormat Format = ConfigFormat.Text,
    string? Unit = null,
    IReadOnlyDictionary<string, LocalText>? Choices = null,
    int Order = 0)
{
    /// <summary>True for a setting the catalogue only places in a group, without describing it.</summary>
    public bool Undescribed { get; init; }
}

/// <summary>
/// Optional: a connector factory that knows its router's settings implements this, so the config
/// page can group them and explain them. Settings it doesn't know stay visible, as written.
/// </summary>
public interface IConfigCatalogue
{
    ConfigSetting? Describe(string section, string key);
}
