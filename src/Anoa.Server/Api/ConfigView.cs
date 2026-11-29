using Anoa.Connectors;

namespace Anoa.Server.Api;

/// <summary>Shapes stored config for the config page: grouped, named and explained by the connector's catalogue.</summary>
public static class ConfigView
{
    /// <summary>Connectors may nest sections; the API treats them flat, with ids joined by "/".</summary>
    public static IEnumerable<ConfigSection> Flatten(IEnumerable<ConfigSection> sections, string? parent = null) =>
        sections.SelectMany(s =>
        {
            var id = parent == null ? s.Id : $"{parent}/{s.Id}";
            return new[] { s with { Id = id } }.Concat(Flatten(s.Sections, id));
        });

    public static string? Show(NamedValue? i, bool reveal = false) =>
        i == null ? null : i.IsSecret && !reveal ? (string.IsNullOrEmpty(i.Value) ? "" : ApiEndpoints.Mask) : i.Value;

    public static ConfigSetting Describe(IConfigCatalogue catalogue, ConfigSection section, NamedValue item)
    {
        var d = catalogue.Describe(section.Id, item.Key) ?? FallbackCatalogue.Describe(section, item);
        // An undescribed key still shows the router's own label, when it has one.
        return d.Undescribed && item.Label is { Length: > 0 } label ? d with { Label = LocalText.Same(label) } : d;
    }

    public static ConfigDto Build(ConfigSnapshot? config, DateTimeOffset? seen, IConfigCatalogue catalogue)
    {
        if (config == null) return new ConfigDto(null, []);
        var items = Flatten(config.Sections)
            .SelectMany(sec => sec.Items.Select(i => Describe(catalogue, sec, i) is var d ? (Setting: d, Item: ToDto(sec, i, d)) : default))
            .ToList();
        var groups = ConfigGroups.Order
            .Select(g => (Id: g, Items: items.Where(x => x.Setting.Group == g).ToList()))
            .Concat(items.Select(x => x.Setting.Group).Distinct().Where(g => !ConfigGroups.Order.Contains(g))
                .Select(g => (Id: g, Items: items.Where(x => x.Setting.Group == g).ToList())))
            .Where(g => g.Items.Count > 0)
            .Select(g =>
            {
                var described = g.Items.Where(x => !x.Setting.Undescribed)
                    .GroupBy(x => x.Setting.Subgroup?.En ?? "")
                    .Select(sg => new ConfigSubgroupDto(sg.First().Setting.Subgroup, false,
                        sg.OrderBy(x => x.Setting.Order).Select(x => x.Item).ToList()))
                    .OrderBy(sg => sg.Items.Min(i => i.Order));
                var raw = g.Items.Where(x => x.Setting.Undescribed).OrderBy(x => x.Item.Key, StringComparer.Ordinal).Select(x => x.Item).ToList();
                var subgroups = described.ToList();
                if (raw.Count > 0) subgroups.Add(new ConfigSubgroupDto(null, true, raw));
                return new ConfigGroupDto(g.Id, g.Items.Count, subgroups);
            })
            .ToList();
        return new ConfigDto(seen, groups);
    }

    private static ConfigItemDto ToDto(ConfigSection sec, NamedValue i, ConfigSetting s) => new(
        sec.Id, i.Key, Show(i), i.IsSecret, s.Label, s.Note, s.Format, s.Unit, s.Choices, s.Order, s.Undescribed);

    public static List<ConfigChangeDto> Diff(ConfigSnapshot before, ConfigSnapshot after, IConfigCatalogue catalogue)
    {
        static Dictionary<(string, string), (ConfigSection Section, NamedValue Item)> Index(ConfigSnapshot s) =>
            Flatten(s.Sections).SelectMany(sec => sec.Items.Select(i => (sec, i)))
                .GroupBy(x => (x.sec.Id, x.i.Key)).ToDictionary(g => g.Key, g => g.First());

        var a = Index(before);
        var b = Index(after);
        var changes = new List<ConfigChangeDto>();
        foreach (var key in a.Keys.Union(b.Keys))
        {
            a.TryGetValue(key, out var x);
            b.TryGetValue(key, out var y);
            if (x.Item?.Value == y.Item?.Value && x.Item != null && y.Item != null) continue;
            var sec = (y.Section ?? x.Section)!;
            var item = (y.Item ?? x.Item)!;
            var s = Describe(catalogue, sec, item);
            changes.Add(new ConfigChangeDto(sec.Id, sec.Label, item.Key, s.Label, s.Group, s.Subgroup, s.Format, s.Unit, s.Choices,
                Show(x.Item), Show(y.Item), item.IsSecret));
        }
        return changes
            .OrderBy(c => ConfigGroups.Order.ToList().IndexOf(c.Group) is var n and >= 0 ? n : int.MaxValue)
            .ToList();
    }
}

/// <summary>For connectors without a catalogue: the page a setting came from picks its group, and the router's label names it.</summary>
public static class FallbackCatalogue
{
    public static ConfigSetting Describe(ConfigSection section, NamedValue item)
    {
        var id = section.Id.ToLowerInvariant();
        var group = id switch
        {
            _ when id.Contains("wan") || id.Contains("internet") || id.Contains("ppp") => ConfigGroups.Internet,
            _ when id.Contains("wifi") || id.Contains("wlan") || id.Contains("wireless") => ConfigGroups.WiFi,
            _ when id.Contains("guest") => ConfigGroups.Guest,
            _ when id.Contains("lan") || id.Contains("dhcp") => ConfigGroups.Lan,
            _ when id.Contains("sys") || id.Contains("log") || id.Contains("info") => ConfigGroups.System,
            _ => ConfigGroups.Other,
        };
        return item.Label is { Length: > 0 } label
            ? new ConfigSetting(group, section.Label is { Length: > 0 } sl ? LocalText.Same(sl) : null, LocalText.Same(label))
            : new ConfigSetting(group, null, LocalText.Same(item.Key)) { Undescribed = true };
    }
}

public sealed class NoConfigCatalogue : IConfigCatalogue
{
    public ConfigSetting? Describe(string section, string key) => null;
}
