using Anoa.Core.Identify;

namespace Anoa.Core.Tests;

/// <summary>MAC vendor lookup and the device-kind guesses built on it.</summary>
public sealed class DeviceHintTests
{
    [Fact]
    public void Bundled_list_loads()
    {
        Assert.True(MacVendors.Count > 30_000);
    }

    [Theory]
    [InlineData("00:80:4F:12:34:56", "Daikin Industries")]
    [InlineData("00-4b-12-ab-cd-ef", "Espressif")]
    [InlineData("3C:2E:F9:00:00:01", "Apple")]
    [InlineData("00:26:AB:00:00:01", "Seiko Epson")]
    [InlineData("B8:27:EB:00:00:01", "Raspberry Pi Foundation")]
    public void Looks_up_the_maker(string mac, string name)
    {
        Assert.Equal(name, MacVendors.Lookup(mac)?.Name);
    }

    [Fact]
    public void Longer_registered_prefixes_win()
    {
        // 70:B3:D5 is the IEEE's own MA-L block, split into MA-S (9 digit) assignments.
        var v = MacVendors.Lookup("70:B3:D5:00:1A:BC");
        Assert.NotNull(v);
        Assert.Equal("70B3D5001", v.Prefix);
        // Private registrations have no maker rather than "Private".
        Assert.Null(MacVendors.Lookup("70:B3:D5:FF:FF:FF"));
    }

    [Theory]
    [InlineData("02:A0:00:00:00:01", true)]
    [InlineData("DA:A1:19:00:00:01", true)]
    [InlineData("00:80:4F:12:34:56", false)]
    public void Spots_randomised_addresses(string mac, bool random)
    {
        Assert.Equal(random, MacVendors.IsLocallyAdministered(mac));
        if (random) Assert.Null(MacVendors.Lookup(mac));
    }

    [Theory]
    [InlineData("nonsense")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("00:80:4F:12:34:56:78")]
    public void Ignores_bad_input(string? mac)
    {
        Assert.Null(MacVendors.Lookup(mac));
    }

    [Theory]
    [InlineData("DAIKIN INDUSTRIES, LTD.", "Daikin Industries")]
    [InlineData("Espressif Inc.", "Espressif")]
    [InlineData("Apple, Inc.", "Apple")]
    [InlineData("NEC Platforms, Ltd.", "NEC Platforms")]
    [InlineData("TP-LINK TECHNOLOGIES CO.,LTD.", "TP-LINK")]
    [InlineData("Murata Manufacturing Co., Ltd.", "Murata Manufacturing")]
    public void Shortens_names(string org, string expected)
    {
        Assert.Equal(expected, MacVendors.ShortName(org));
    }

    [Theory]
    [InlineData("00:80:4F:12:34:56", null, DeviceKind.Appliance, HintSource.Vendor)]
    [InlineData("00:4B:12:12:34:56", null, DeviceKind.WifiModule, HintSource.Vendor)]
    [InlineData("00:26:AB:00:00:01", "", DeviceKind.Printer, HintSource.Vendor)]
    [InlineData("3C:2E:F9:00:00:01", "Alexs-iPhone", DeviceKind.Phone, HintSource.Name)]
    [InlineData("02:A0:00:00:00:01", "DESKTOP-AB12CD", DeviceKind.Computer, HintSource.Name)]
    [InlineData("02:A0:00:00:00:01", "ESP_1A2B3C", DeviceKind.WifiModule, HintSource.Name)]
    public void Guesses_the_kind(string mac, string? name, DeviceKind kind, HintSource source)
    {
        var h = DeviceHints.For(mac, name);
        Assert.Equal(kind, h.Kind);
        Assert.Equal(source, h.Source);
    }

    [Theory]
    [InlineData("Pixel-7", DeviceKind.Phone)]
    [InlineData("android-1a2b3c4d", DeviceKind.Phone)]
    [InlineData("AndroidTV", DeviceKind.Tv)]
    [InlineData("BRAVIA-4K", DeviceKind.Tv)]
    [InlineData("Nintendo Switch", DeviceKind.Console)]
    [InlineData("EPSON1A2B3C", DeviceKind.Printer)]
    [InlineData("Smart plug", DeviceKind.Appliance)]
    [InlineData("Desk PC", DeviceKind.Computer)]
    [InlineData("LANDISK-ABC", DeviceKind.Network)]
    public void Reads_common_host_names(string name, DeviceKind kind)
    {
        Assert.Equal(kind, DeviceHints.FromName(name));
    }

    [Theory]
    [InlineData("")]
    [InlineData("my-thing")]
    public void No_kind_from_an_ordinary_name(string name)
    {
        Assert.Null(DeviceHints.FromName(name));
    }

    [Fact]
    public void No_guess_for_a_randomised_address_without_a_telling_name()
    {
        var h = DeviceHints.For("DA:A1:19:00:00:01", "my-thing");
        Assert.True(h.RandomMac);
        Assert.Null(h.Vendor);
        Assert.Null(h.Kind);
    }
}
