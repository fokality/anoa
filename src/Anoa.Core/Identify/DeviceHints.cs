using System.Text.RegularExpressions;

namespace Anoa.Core.Identify;

/// <summary>What kind of thing a device probably is. A guess, shown to help the user name it.</summary>
public enum DeviceKind
{
    Phone,
    Computer,
    Tablet,
    Tv,
    Console,
    Speaker,
    Printer,
    Camera,
    Network,
    /// <summary>Home appliances: air conditioners, ovens, fridges, water heaters, robot vacuums.</summary>
    Appliance,
    /// <summary>A Wi-Fi chip or module maker. The device could be a smart plug, an appliance's adapter, a sensor and so on.</summary>
    WifiModule,
    /// <summary>Phones and computers, when the maker makes both.</summary>
    PhoneOrComputer,
}

/// <summary>Where a guess came from.</summary>
public enum HintSource
{
    /// <summary>The name the device gave the router (DHCP host name).</summary>
    Name,
    /// <summary>The maker registered for the MAC address.</summary>
    Vendor,
}

/// <param name="Vendor">The MAC's registered maker, when the address is not randomised and the prefix is known.</param>
/// <param name="Kind">A guess at what the device is, if there is one.</param>
/// <param name="Source">What the guess is based on.</param>
/// <param name="RandomMac">The address is locally administered (randomised), so it carries no maker.</param>
public sealed record DeviceHint(MacVendor? Vendor, DeviceKind? Kind, HintSource? Source, bool RandomMac);

/// <summary>Guesses what a device is from its MAC prefix and the name it reports. Cheap and offline: no probing.</summary>
public static partial class DeviceHints
{
    public static DeviceHint For(string mac, string? reportedName)
    {
        var random = MacVendors.IsLocallyAdministered(mac);
        var vendor = MacVendors.Lookup(mac);
        if (FromName(reportedName) is { } byName) return new DeviceHint(vendor, byName, HintSource.Name, random);
        if (vendor != null && FromVendor(vendor.Organization) is { } byVendor) return new DeviceHint(vendor, byVendor, HintSource.Vendor, random);
        return new DeviceHint(vendor, null, null, random);
    }

    /// <summary>Common DHCP host names. Most appliances send none, or a module default like ESP_1A2B3C.</summary>
    public static DeviceKind? FromName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        foreach (var (pattern, kind) in NamePatterns)
            if (pattern.IsMatch(name)) return kind;
        return null;
    }

    public static DeviceKind? FromVendor(string organization)
    {
        var org = organization.ToLowerInvariant();
        foreach (var (needle, kind) in VendorKinds)
            if (org.Contains(needle, StringComparison.Ordinal)) return kind;
        return null;
    }

    private static Regex R(string pattern) => new(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly (Regex, DeviceKind)[] NamePatterns =
    [
        (R(@"^(esp[_-]|espressif|tasmota|shelly|tuya|wlan0$|^hf-lpb|^lwip)"), DeviceKind.WifiModule),
        (R(@"(daikin|aircon|^ac[-_]|mitsubishi|panasonic-|sharp-|hitachi|rinnai|noritz|corona|roomba|irobot|roborock|dyson|switchbot|remo|vacuum|thermostat|smart[- ]?plug|microwave|oven|fridge)"), DeviceKind.Appliance),
        (R(@"(iphone|android(?!-?tv)|galaxy|pixel|xperia|aquos-?(sense|r|wish)|oneplus|redmi|huawei-p|^oppo|moto|phone)"), DeviceKind.Phone),
        (R(@"(ipad|tablet|kindle|fire-?hd|^tab-)"), DeviceKind.Tablet),
        (R(@"(macbook|imac|mac-?mini|mac-?studio|^desktop-|^laptop-|thinkpad|surface|laptop|desktop|\bpc\b|-pc$|^pc-|ubuntu|debian|fedora|raspberrypi)"), DeviceKind.Computer),
        (R(@"(chromecast|bravia|aquos|regza|viera|fire-?tv|appletv|apple-tv|roku|androidtv|google-tv|webos|lgwebostv|tv$|^tv)"), DeviceKind.Tv),
        (R(@"(nintendo|switch$|^ps[345]|playstation|xbox|console)"), DeviceKind.Console),
        (R(@"(echo|alexa|google-?home|nest-?(mini|audio|hub)|homepod|sonos|speaker)"), DeviceKind.Speaker),
        (R(@"(epson|^ep-|^ew-|^px-|brother|^mfc-|^dcp-|^hl-|canon|^mf\d|^tr\d|^ts\d|^g\d{4}|printer|^hp[0-9a-f]{6})"), DeviceKind.Printer),
        (R(@"(\bnas\b|diskstation|^ds\d{3}|qnap|landisk|router|^ap-|mesh)"), DeviceKind.Network),
        (R(@"(camera|^cam|doorbell|ring-|arlo|tapo-?c|wyze|atomcam|hikvision|ezviz)"), DeviceKind.Camera),
    ];

    // Lowercase substrings of the registered organisation name. First match wins, so specific makers come before generic ones.
    private static readonly (string, DeviceKind)[] VendorKinds =
    [
        // Wi-Fi modules and chips built into smart plugs, sensors and appliance adapters.
        ("espressif", DeviceKind.WifiModule), ("tuya", DeviceKind.WifiModule), ("high-flying", DeviceKind.WifiModule),
        ("beken", DeviceKind.WifiModule), ("bouffalo", DeviceKind.WifiModule), ("winner micro", DeviceKind.WifiModule),
        ("murata", DeviceKind.WifiModule), ("silicon lab", DeviceKind.WifiModule), ("texas instruments", DeviceKind.WifiModule),
        ("microchip", DeviceKind.WifiModule), ("nordic semi", DeviceKind.WifiModule), ("realtek", DeviceKind.WifiModule),
        ("mediatek", DeviceKind.WifiModule), ("cypress", DeviceKind.WifiModule), ("infineon", DeviceKind.WifiModule),
        ("universal global scientific", DeviceKind.WifiModule),
        ("hui zhou gaoshengda", DeviceKind.WifiModule), ("lumi united", DeviceKind.WifiModule), ("wonderlabs", DeviceKind.Appliance),

        // Appliance makers (air conditioners, ovens, fridges, water heaters, robot vacuums).
        ("daikin", DeviceKind.Appliance), ("fujitsu general", DeviceKind.Appliance), ("mitsubishi electric", DeviceKind.Appliance),
        ("hitachi", DeviceKind.Appliance), ("toshiba lifestyle", DeviceKind.Appliance), ("rinnai", DeviceKind.Appliance),
        ("noritz", DeviceKind.Appliance), ("corona", DeviceKind.Appliance), ("iris ohyama", DeviceKind.Appliance),
        ("dyson", DeviceKind.Appliance), ("irobot", DeviceKind.Appliance), ("ecovacs", DeviceKind.Appliance),
        ("roborock", DeviceKind.Appliance), ("dreame", DeviceKind.Appliance), ("balmuda", DeviceKind.Appliance),
        ("gree electric", DeviceKind.Appliance), ("midea", DeviceKind.Appliance), ("haier", DeviceKind.Appliance),
        ("whirlpool", DeviceKind.Appliance), ("bsh hausger", DeviceKind.Appliance), ("miele", DeviceKind.Appliance),
        ("sharp", DeviceKind.Appliance), ("panasonic", DeviceKind.Appliance),

        // Consoles and TVs before the general electronics makers.
        ("nintendo", DeviceKind.Console), ("sony interactive", DeviceKind.Console), ("microsoft", DeviceKind.PhoneOrComputer),
        ("roku", DeviceKind.Tv), ("funai", DeviceKind.Tv), ("hisense", DeviceKind.Tv), ("tcl ", DeviceKind.Tv), ("vizio", DeviceKind.Tv),
        ("sony", DeviceKind.Tv), ("lg electronics", DeviceKind.Tv),

        ("sonos", DeviceKind.Speaker), ("amazon", DeviceKind.Speaker), ("bose", DeviceKind.Speaker),

        ("seiko epson", DeviceKind.Printer), ("brother industries", DeviceKind.Printer), ("canon", DeviceKind.Printer),
        ("ricoh", DeviceKind.Printer), ("kyocera document", DeviceKind.Printer), ("xerox", DeviceKind.Printer),

        ("hikvision", DeviceKind.Camera), ("dahua", DeviceKind.Camera), ("ezviz", DeviceKind.Camera), ("arlo", DeviceKind.Camera),
        ("ring llc", DeviceKind.Camera), ("wyze", DeviceKind.Camera), ("axis communications", DeviceKind.Camera),

        ("buffalo", DeviceKind.Network), ("nec platforms", DeviceKind.Network), ("tp-link", DeviceKind.Network),
        ("netgear", DeviceKind.Network), ("i-o data", DeviceKind.Network), ("elecom", DeviceKind.Network),
        ("ubiquiti", DeviceKind.Network), ("aruba", DeviceKind.Network), ("cisco", DeviceKind.Network), ("synology", DeviceKind.Network),
        ("qnap", DeviceKind.Network), ("yamaha corporation", DeviceKind.Network),

        ("apple", DeviceKind.PhoneOrComputer), ("samsung", DeviceKind.PhoneOrComputer), ("google", DeviceKind.PhoneOrComputer),
        ("xiaomi", DeviceKind.PhoneOrComputer), ("huawei", DeviceKind.PhoneOrComputer), ("oppo", DeviceKind.Phone),
        ("vivo mobile", DeviceKind.Phone), ("oneplus", DeviceKind.Phone), ("motorola", DeviceKind.Phone), ("fcnt", DeviceKind.Phone),
        ("kyocera", DeviceKind.Phone), ("zte", DeviceKind.Phone),

        ("intel", DeviceKind.Computer), ("liteon", DeviceKind.Computer), ("lite-on", DeviceKind.Computer), ("dell", DeviceKind.Computer),
        ("lenovo", DeviceKind.Computer), ("hewlett", DeviceKind.Computer), ("asustek", DeviceKind.Computer), ("micro-star", DeviceKind.Computer),
        ("gigabyte", DeviceKind.Computer), ("raspberry pi", DeviceKind.Computer), ("azurewave", DeviceKind.Computer),
        ("chicony", DeviceKind.Computer), ("quanta", DeviceKind.Computer), ("hon hai", DeviceKind.Computer), ("pegatron", DeviceKind.Computer),
        ("compal", DeviceKind.Computer), ("wistron", DeviceKind.Computer), ("fujitsu", DeviceKind.Computer), ("dynabook", DeviceKind.Computer),
        ("vaio", DeviceKind.Computer),
    ];
}
