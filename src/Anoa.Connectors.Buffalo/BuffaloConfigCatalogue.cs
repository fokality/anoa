using System.Text.RegularExpressions;
using static Anoa.Connectors.ConfigGroups;

namespace Anoa.Connectors.Buffalo;

/// <summary>
/// Names and notes for the fw 1.30 settings Anoa reads. Settings are matched by key; the first rule
/// that matches wins. Keys no rule names are still placed in a group by their prefix, and shown as written.
/// </summary>
public static class BuffaloConfigCatalogue
{
    private static LocalText L(string en, string ja) => new(en, ja);

    private static readonly LocalText Connection = L("Connection", "接続");
    private static readonly LocalText Dns = L("DNS servers", "DNS サーバー");
    private static readonly LocalText Pppoe = L("PPPoE", "PPPoE");
    private static readonly LocalText Address = L("Router address", "ルーターのアドレス");
    private static readonly LocalText Dhcp = L("DHCP server", "DHCP サーバー");
    private static readonly LocalText BridgeMode = L("When used as an access point", "アクセスポイントとして使うとき");
    private static readonly LocalText BandSteering = L("Band steering network", "バンドステアリングのネットワーク");
    private static readonly LocalText Backhaul = L("Mesh backhaul", "メッシュのバックホール");
    private static readonly LocalText GuestPort = L("Guest port", "ゲストポート");
    private static readonly LocalText Device = L("This router", "このルーター");
    private static readonly LocalText Eco = L("Eco mode", "エコモード");
    private static readonly LocalText Logging = L("Logging", "ログ");

    private static readonly IReadOnlyDictionary<string, LocalText> Security = new Dictionary<string, LocalText>
    {
        ["open"] = L("None (open)", "なし（暗号化なし）"),
        ["wep"] = L("WEP (outdated)", "WEP（旧式）"),
        ["wpa2"] = L("WPA2", "WPA2"),
        ["wpa3"] = L("WPA3", "WPA3"),
        ["wpa2wpa3"] = L("WPA2/WPA3 mixed", "WPA2/WPA3 混在"),
    };

    private static readonly IReadOnlyDictionary<string, LocalText> Proto = new Dictionary<string, LocalText>
    {
        ["dhcp"] = L("Automatic (DHCP)", "自動取得（DHCP）"),
        ["static"] = L("Fixed address", "手動設定"),
        ["pppoe"] = L("PPPoE", "PPPoE"),
    };

    private static readonly IReadOnlyDictionary<string, LocalText> Mode = new Dictionary<string, LocalText>
    {
        ["router"] = L("Router", "ルーター"),
        ["ap"] = L("Access point", "アクセスポイント"),
        ["bridge"] = L("Access point", "アクセスポイント"),
        ["wb"] = L("Wireless bridge", "中継機"),
    };

    private static readonly IReadOnlyDictionary<string, LocalText> AutoChannel = new Dictionary<string, LocalText>
    {
        ["0"] = L("Auto", "自動"),
    };

    private sealed record Rule(Regex Pattern, Func<Match, ConfigSetting> Make);

    private static Rule R(string pattern, Func<Match, ConfigSetting> make) =>
        new(new Regex("^(?:" + pattern + ")$", RegexOptions.CultureInvariant), make);

    private static Rule R(string pattern, ConfigSetting setting) => R(pattern, _ => setting);

    private static string BandName(string code) => code switch { "24G" => "2.4 GHz", "5G" => "5 GHz", "6G" => "6 GHz", _ => code };

    private static int BandOrder(string code) => code switch { "24G" => 0, "5G" => 1, _ => 2 };

    private static LocalText Radio(string band) => L($"{BandName(band)} radio", $"{BandName(band)} の無線");

    /// <summary>Which network an SSID slot is. Slot 0 is the main network, 2 the guest one, 5 the WPA3-only one.</summary>
    private static LocalText Network(string slot) => slot switch
    {
        "0" => L("Main network", "メインのネットワーク"),
        "1" => L("Second network", "2 つ目のネットワーク"),
        "2" => L("Guest network", "ゲスト用ネットワーク"),
        "5" => L("WPA3 network", "WPA3 専用ネットワーク"),
        _ => L($"Network {slot}", $"ネットワーク {slot}"),
    };

    private static readonly Rule[] Rules =
    [
        // ---- Internet ----
        R("router_mode", new ConfigSetting(Internet, Connection, L("Operating mode, as the LAN page shows it", "動作モード（LAN 設定画面の表示）"),
            Format: ConfigFormat.Choice, Choices: Mode, Order: 12)),
        R("ARC_SYS_SwitchMode", new ConfigSetting(Internet, Connection, L("Operating mode", "動作モード"),
            L("Router: this unit connects to the internet and runs the home network. Access point: another device does that.",
              "ルーター：この機器がインターネットに接続し、家のネットワークを管理します。アクセスポイント：その役目は別の機器です。"),
            ConfigFormat.Choice, Choices: Mode, Order: 0)),
        R("ARC_WAN_0_IP4_Proto", new ConfigSetting(Internet, Connection, L("How the internet address is set", "インターネット側アドレスの取得方法"),
            L("Automatic means the upstream device (your ISP's modem or ONU) hands out the address.",
              "自動取得では、上流の機器（プロバイダーのモデムや ONU）がアドレスを割り当てます。"),
            ConfigFormat.Choice, Choices: Proto, Order: 1)),
        R("ARC_WAN_AUTODETECT_Enable", new ConfigSetting(Internet, Connection, L("Detect the connection type automatically", "接続方法の自動判別"),
            L("Internet@Start: at boot the router tries DHCP, PPPoE and the IPv6 tunnel types (MAP-E, DS-Lite) and uses the one that works.",
              "Internet@Start：起動時に DHCP、PPPoE、IPv6 トンネル方式（MAP-E、DS-Lite）を試し、使える方式を選びます。"),
            ConfigFormat.OnOff, Order: 2)),
        R("ARC_WAN_AUTODETECT_WireUp", new ConfigSetting(Internet, Connection, L("Internet cable connected", "インターネット側ケーブルの接続"),
            Format: ConfigFormat.OnOff, Order: 3)),
        R("ARC_WAN_0_DHCP_IP4_Addr", new ConfigSetting(Internet, Connection, L("Internet-side address", "インターネット側のアドレス"),
            L("The address the upstream device gave this router. A private address (192.168.x.x) means another router sits in front of this one.",
              "上流の機器から割り当てられたアドレスです。192.168.x.x などのプライベートアドレスなら、この前にもう 1 台ルーターがあります。"),
            ConfigFormat.Address, Order: 4)),
        R("ARC_WAN_0_IP4_Netmask", new ConfigSetting(Internet, Connection, L("Internet-side subnet mask", "インターネット側のサブネットマスク"),
            Format: ConfigFormat.Address, Order: 5)),
        R("ARC_WAN_0_DHCP_IP4_Netmask", new ConfigSetting(Internet, Connection, L("Subnet mask handed out upstream (DHCP)", "上流から割り当てられたサブネットマスク（DHCP）"),
            Format: ConfigFormat.Address, Order: 5)),
        R("ARC_WAN_0_IP4_Gateway", new ConfigSetting(Internet, Connection, L("Default gateway", "デフォルトゲートウェイ"),
            L("Where traffic for the internet goes next. Empty when it is learned automatically.", "インターネット向けの通信を次に渡す先です。自動取得のときは空欄です。"),
            ConfigFormat.Address, Order: 6)),
        R("ARC_WAN_0_IP4_Addr", new ConfigSetting(Internet, Connection, L("Fixed internet-side address", "手動設定のアドレス"),
            L("Used only when the address is set by hand.", "アドレスを手動設定するときだけ使われます。"), ConfigFormat.Address, Order: 7)),
        R("ARC_WAN_0_MTU", new ConfigSetting(Internet, Connection, L("MTU", "MTU"),
            L("The largest packet sent to the internet. 1500 is standard for Ethernet; lower it only if your ISP says so.",
              "インターネットへ送る最大のパケットサイズです。通常は 1500 で、プロバイダーの指示がある場合だけ下げます。"),
            ConfigFormat.Number, "bytes", Order: 8)),
        R("ARC_SYS_MACCLONE_Enable", new ConfigSetting(Internet, Connection, L("Use a different MAC address on the internet side", "インターネット側 MAC アドレスの変更"),
            L("Some ISPs only accept the device that was connected first. This copies that device's MAC address.",
              "最初に接続した機器しか受け付けないプロバイダー向けに、その機器の MAC アドレスを使います。"), ConfigFormat.OnOff, Order: 9)),
        R("ARC_SYS_MACCLONE_MAC", new ConfigSetting(Internet, Connection, L("MAC address to use", "使用する MAC アドレス"), Format: ConfigFormat.Address, Order: 10)),
        R("ARC_WAN_0_IP4_DNS_Auto", new ConfigSetting(Internet, Dns, L("Get DNS servers automatically", "DNS サーバーを自動取得"),
            L("Off means the router uses the servers below instead of the ones the upstream device suggests.",
              "オフのときは、上流の機器が示すサーバーではなく下のサーバーを使います。"), ConfigFormat.OnOff, Order: 20)),
        R("ARC_WAN_0_IP4_DNS_Static1", new ConfigSetting(Internet, Dns, L("Primary DNS server", "プライマリ DNS サーバー"),
            L("Looks up names such as example.com. Every device on your network asks the router, and the router asks this server.",
              "example.com などの名前を調べます。家の端末はルーターに問い合わせ、ルーターがこのサーバーに問い合わせます。"),
            ConfigFormat.Address, Order: 21)),
        R("ARC_WAN_0_IP4_DNS_Static2", new ConfigSetting(Internet, Dns, L("Secondary DNS server", "セカンダリ DNS サーバー"),
            L("Used when the primary does not answer.", "プライマリが応答しないときに使います。"), ConfigFormat.Address, Order: 22)),
        R("ARC_WAN_0_IP4_DNS", new ConfigSetting(Internet, Dns, L("DNS servers in use", "使用中の DNS サーバー"), Format: ConfigFormat.Address, Order: 23)),
        R("ARC_WAN_0_DomainName", new ConfigSetting(Internet, Dns, L("Domain name from the ISP", "プロバイダーのドメイン名"), Order: 24)),
        R("ARC_WAN_0_PPPOE_Enable", new ConfigSetting(Internet, Pppoe, L("Use PPPoE", "PPPoE を使う"),
            L("PPPoE logs in to the ISP with a user name and password. Fibre services that hand out addresses automatically don't need it.",
              "PPPoE はユーザー名とパスワードでプロバイダーにログインする方式です。アドレスを自動で配る光回線では不要です。"),
            ConfigFormat.OnOff, Order: 30)),
        R("ARC_WAN_0_PPP_Status", new ConfigSetting(Internet, Pppoe, L("PPPoE status", "PPPoE の状態"), Order: 31)),
        R("ARC_WAN_0_PPP_Username", new ConfigSetting(Internet, Pppoe, L("PPPoE user name", "PPPoE ユーザー名"), Order: 32)),
        R("ARC_WAN_0_PPP_Password", new ConfigSetting(Internet, Pppoe, L("PPPoE password", "PPPoE パスワード"), Order: 33)),
        R("ARC_WAN_0_PPPOE_CheckPass", new ConfigSetting(Internet, Pppoe, L("PPPoE password, confirmation copy", "PPPoE パスワード（確認用）"), Order: 33)),
        R("ARC_WAN_0_PPPOE_MTU", new ConfigSetting(Internet, Pppoe, L("PPPoE MTU", "PPPoE の MTU"), Format: ConfigFormat.Number, Unit: "bytes", Order: 34)),
        R("ARC_WAN_0_PPPOE_MRU", new ConfigSetting(Internet, Pppoe, L("PPPoE MRU", "PPPoE の MRU"), Format: ConfigFormat.Number, Unit: "bytes", Order: 35)),
        R("ARC_WAN_0_PPP_OnDemand", new ConfigSetting(Internet, Pppoe, L("Connect only when needed", "必要なときだけ接続"), Format: ConfigFormat.OnOff, Order: 36)),
        R("ARC_WAN_0_PPP_IdleTime", new ConfigSetting(Internet, Pppoe, L("Disconnect after idle", "無通信時の切断"), Format: ConfigFormat.Number, Unit: "min", Order: 37)),
        R("ARC_WAN_0_PPPOE_KeepAlive", new ConfigSetting(Internet, Pppoe, L("Keep the connection alive", "接続を維持"), Format: ConfigFormat.OnOff, Order: 38)),
        R("ARC_WAN_0_PPP_Authentication", new ConfigSetting(Internet, Pppoe, L("Authentication", "認証方式"), Order: 39)),

        // ---- LAN and DHCP ----
        R("ARC_LAN_0_IP4_Addr", new ConfigSetting(Lan, Address, L("Router's address on your network", "家のネットワークでのルーターのアドレス"),
            L("Devices use this as their gateway, and it is where the router's own settings page lives.",
              "端末はここをゲートウェイとして使い、ルーターの設定画面もこのアドレスにあります。"), ConfigFormat.Address, Order: 0)),
        R("ARC_LAN_0_IP4_Netmask", new ConfigSetting(Lan, Address, L("Subnet mask", "サブネットマスク"),
            L("255.255.255.0 means addresses run from .1 to .254 on your network.", "255.255.255.0 なら、家のネットワークで .1〜.254 のアドレスを使えます。"),
            ConfigFormat.Address, Order: 1)),
        R("ARC_LAN_0_DomainName", new ConfigSetting(Lan, Address, L("Local domain name", "ローカルドメイン名"), Order: 2)),
        R("ARC_LAN_0_MACaddr", new ConfigSetting(Lan, Address, L("Router's MAC address on your network", "家のネットワーク側の MAC アドレス"), Format: ConfigFormat.Address, Order: 3)),
        R("ARC_LAN_0_DHCP4S_Enable", new ConfigSetting(Lan, Dhcp, L("Hand out addresses (DHCP server)", "アドレスを自動で配る（DHCP サーバー）"),
            L("On: the router gives each device an address when it joins. Turn off only if another device does this.",
              "オン：端末が接続するとルーターがアドレスを割り当てます。別の機器がこの役目をするときだけオフにします。"), ConfigFormat.OnOff, Order: 10)),
        R("ARC_LAN_0_DHCP4S_PoolStart", new ConfigSetting(Lan, Dhcp, L("First address handed out", "割り当て範囲の先頭"),
            L("Addresses outside this range are free for devices you set up by hand.", "この範囲の外のアドレスは、手動で設定する機器に使えます。"), ConfigFormat.Address, Order: 11)),
        R("ARC_LAN_0_DHCP4S_PoolEnd", new ConfigSetting(Lan, Dhcp, L("Last address handed out", "割り当て範囲の末尾"), Format: ConfigFormat.Address, Order: 12)),
        R("ARC_LAN_0_DHCP4S_PoolExcludedIP", new ConfigSetting(Lan, Dhcp, L("Addresses never handed out", "割り当てないアドレス"), Format: ConfigFormat.Address, Order: 13)),
        R("ARC_LAN_0_DHCP4S_LeaseTime", new ConfigSetting(Lan, Dhcp, L("Lease time", "リース期間"),
            L("How long a device keeps its address before it must renew. Devices renew halfway through, which is the DHCP traffic you see in the log.",
              "端末がアドレスを使える期間です。端末は半分の時点で更新し、それがログの DHCP の記録です。"), ConfigFormat.Number, "min", Order: 14)),
        R("ARC_LAN_0_DHCP4S_Gateway", new ConfigSetting(Lan, Dhcp, L("Gateway given to devices", "端末に通知するゲートウェイ"),
            L("Empty: the router's own address.", "空欄のときはルーター自身のアドレスです。"), ConfigFormat.Address, Order: 15)),
        R("ARC_LAN_0_DHCP4S_DNS_Static1", new ConfigSetting(Lan, Dhcp, L("DNS server given to devices", "端末に通知する DNS サーバー"),
            L("Empty: devices ask the router, which forwards to the internet-side DNS servers.", "空欄のときは端末がルーターに問い合わせ、ルーターがインターネット側の DNS サーバーへ転送します。"),
            ConfigFormat.Address, Order: 16)),
        R("ARC_LAN_0_DHCP4S_DNS_Static2", new ConfigSetting(Lan, Dhcp, L("Second DNS server given to devices", "端末に通知する 2 つ目の DNS サーバー"), Format: ConfigFormat.Address, Order: 17)),
        R("ARC_LAN_0_DHCP4S_(DNS_Mode|DomainName_Mode|GatewayMode|WINS_Mode|WINS|AdvancedDisplay)", m => new ConfigSetting(Lan, Dhcp,
            L($"DHCP option: {m.Groups[1].Value.Replace('_', ' ')}", $"DHCP オプション：{m.Groups[1].Value.Replace('_', ' ')}"), Order: 18)),
        R("ARC_LAN_0_IP4_Bridge(Proto)", new ConfigSetting(Lan, BridgeMode, L("How the address is set", "アドレスの取得方法"),
            L("Only applies when the router runs as an access point.", "アクセスポイントとして動作するときだけ使われます。"), ConfigFormat.Choice, Choices: Proto, Order: 30)),
        R("ARC_LAN_0_IP4_Bridge(Addr|Netmask|Gateway|DNSStatic1|DNSStatic2|DHCPAddr|DHCPNetmask)", m => new ConfigSetting(Lan, BridgeMode,
            m.Groups[1].Value switch
            {
                "Addr" => L("Fixed address", "固定アドレス"),
                "Netmask" => L("Subnet mask", "サブネットマスク"),
                "Gateway" => L("Gateway", "ゲートウェイ"),
                "DNSStatic1" => L("Primary DNS server", "プライマリ DNS サーバー"),
                "DNSStatic2" => L("Secondary DNS server", "セカンダリ DNS サーバー"),
                "DHCPAddr" => L("Address from DHCP", "DHCP で得たアドレス"),
                _ => L("Subnet mask from DHCP", "DHCP で得たサブネットマスク"),
            }, Format: ConfigFormat.Address, Order: 31)),
        R("ARC_WAN_0_BridgeEnable", new ConfigSetting(Lan, BridgeMode, L("Bridge the internet port", "インターネットポートをブリッジ"), Format: ConfigFormat.OnOff, Order: 32)),

        // ---- Wi-Fi ----
        R("ARC_WLAN_(24G|5G|6G)_Enable", m => new ConfigSetting(WiFi, Radio(m.Groups[1].Value), L("Radio on", "無線を有効"),
            L("Turns the whole band off or on, for every network on it.", "この帯域のすべてのネットワークをまとめてオン・オフします。"),
            ConfigFormat.OnOff, Order: BandOrder(m.Groups[1].Value) * 10)),
        R("ARC_WLAN_(24G|5G|6G)_Channel", m => new ConfigSetting(WiFi, Radio(m.Groups[1].Value), L("Channel", "チャンネル"),
            L("Auto lets the router pick the least busy channel and move when neighbours interfere.",
              "自動では、ルーターが空いているチャンネルを選び、近所の電波と重なると移ります。"),
            ConfigFormat.Choice, Choices: AutoChannel, Order: BandOrder(m.Groups[1].Value) * 10 + 1)),
        R("ARC_WLAN_(24G|5G|6G)_CurrentChannel", m => new ConfigSetting(WiFi, Radio(m.Groups[1].Value), L("Channel in use", "使用中のチャンネル"),
            m.Groups[1].Value == "5G"
                ? L("Channels 52–144 are shared with weather radar; the router must move off them if radar is detected (DFS), which briefly drops 5 GHz devices.",
                    "52〜144 チャンネルは気象レーダーと共用です。レーダーを検知するとルーターは移動し（DFS）、5 GHz の端末が一時的に切れます。")
                : null,
            ConfigFormat.Number, Order: BandOrder(m.Groups[1].Value) * 10 + 2)),
        R("ARC_WLAN_(24G|5G|6G)_ChannelBandwidth", m => new ConfigSetting(WiFi, Radio(m.Groups[1].Value), L("Channel width", "チャンネル幅"),
            L("Wider is faster but more prone to interference. 20 MHz suits 2.4 GHz in busy areas.",
              "広いほど速くなりますが、干渉を受けやすくなります。混雑した場所の 2.4 GHz には 20 MHz が向いています。"),
            ConfigFormat.Number, "MHz", Order: BandOrder(m.Groups[1].Value) * 10 + 3)),
        R("ARC_WLAN_(24G|5G|6G)_Client_Isolation", m => new ConfigSetting(WiFi, Radio(m.Groups[1].Value), L("Keep devices apart (isolation)", "端末同士の通信を遮断"),
            L("On: Wi-Fi devices can reach the internet but not each other, so casting and printing between them stops working.",
              "オン：Wi-Fi の端末はインターネットに出られますが端末同士は通信できず、キャストや印刷が使えなくなります。"),
            ConfigFormat.OnOff, Order: BandOrder(m.Groups[1].Value) * 10 + 4)),
        R("ARC_WLAN_(24G|5G|6G)_SSID_(\\d)_ESSID", m => new ConfigSetting(WiFi, Network(m.Groups[2].Value),
            L($"Network name (SSID), {BandName(m.Groups[1].Value)}", $"ネットワーク名（SSID）、{BandName(m.Groups[1].Value)}"),
            m.Groups[2].Value == "2" ? L("Guest network: devices on it reach the internet only.", "ゲスト用：接続した端末はインターネットだけを使えます。") : null,
            Order: 100 + int.Parse(m.Groups[2].Value) * 10 + BandOrder(m.Groups[1].Value))),
        R("ARC_WLAN_(24G|5G|6G)_SSID_(\\d)_Enable", m => new ConfigSetting(WiFi, Network(m.Groups[2].Value),
            L($"On, {BandName(m.Groups[1].Value)}", $"有効、{BandName(m.Groups[1].Value)}"), Format: ConfigFormat.OnOff,
            Order: 103 + int.Parse(m.Groups[2].Value) * 10 + BandOrder(m.Groups[1].Value))),
        R("ARC_WLAN_(24G|5G|6G)_SSID_(\\d)_SecurityType", m => new ConfigSetting(WiFi, Network(m.Groups[2].Value),
            L($"Security, {BandName(m.Groups[1].Value)}", $"セキュリティ、{BandName(m.Groups[1].Value)}"),
            L("WPA3 is the current standard; WPA2/WPA3 mixed lets older devices join too. WEP and open are not safe.",
              "WPA3 が現在の標準で、WPA2/WPA3 混在なら古い端末も接続できます。WEP となしは安全ではありません。"),
            ConfigFormat.Choice, Choices: Security, Order: 106 + int.Parse(m.Groups[2].Value) * 10 + BandOrder(m.Groups[1].Value))),
        R("ARC_WLAN_(24G|5G|6G)_SSID_(\\d)_Hide", m => new ConfigSetting(WiFi, Network(m.Groups[2].Value),
            L($"Hidden (not broadcast), {BandName(m.Groups[1].Value)}", $"ステルス（SSID を通知しない）、{BandName(m.Groups[1].Value)}"),
            L("Hiding the name adds no real security and can make some devices reconnect less reliably.",
              "名前を隠しても安全性はほとんど上がらず、再接続が不安定になる端末もあります。"),
            ConfigFormat.OnOff, Order: 109 + int.Parse(m.Groups[2].Value) * 10)),
        R("ARC_WLAN_(24G|5G|6G)_SSID_(\\d)_MACFILTER_Enable", m => new ConfigSetting(WiFi, Network(m.Groups[2].Value),
            L($"Only allow listed devices (MAC filter), {BandName(m.Groups[1].Value)}", $"登録した端末だけ許可（MAC フィルター）、{BandName(m.Groups[1].Value)}"),
            Format: ConfigFormat.OnOff, Order: 109 + int.Parse(m.Groups[2].Value) * 10)),
        R("ARC_WLAN_(24G|5G|6G)_SSID_(\\d)_HwAddr", m => new ConfigSetting(WiFi, Network(m.Groups[2].Value),
            L($"Radio MAC address (BSSID), {BandName(m.Groups[1].Value)}", $"無線の MAC アドレス（BSSID）、{BandName(m.Groups[1].Value)}"),
            Format: ConfigFormat.Address, Order: 109 + int.Parse(m.Groups[2].Value) * 10)),
        R("ARC_WLAN_(24G|5G|6G)_SSID_(\\d)_WPA_Passphrase", m => new ConfigSetting(WiFi, Network(m.Groups[2].Value),
            L($"Wi-Fi password, {BandName(m.Groups[1].Value)}", $"Wi-Fi のパスワード、{BandName(m.Groups[1].Value)}"),
            Order: 108 + int.Parse(m.Groups[2].Value) * 10)),
        R("ARC_WLAN_BNDSTR_ESSID", new ConfigSetting(WiFi, BandSteering, L("Network name (SSID)", "ネットワーク名（SSID）"),
            L("One name for all bands: the router moves each device to the band that suits it best.",
              "すべての帯域で同じ名前を使い、ルーターが端末ごとに適した帯域へ誘導します。"), Order: 200)),
        R("ARC_WLAN_BNDSTR_SecurityType", new ConfigSetting(WiFi, BandSteering, L("Security", "セキュリティ"), Format: ConfigFormat.Choice, Choices: Security, Order: 201)),
        R("ARC_WLAN_SLAVE_BH_ESSID", new ConfigSetting(WiFi, Backhaul, L("Backhaul network to join, as an extender", "中継機として接続するバックホール"), Order: 211)),
        R("ARC_WLAN_BH_ESSID", new ConfigSetting(WiFi, Backhaul, L("Backhaul network name", "バックホールのネットワーク名"),
            L("A hidden network the routers in your mesh use to talk to each other. Devices don't join it.",
              "メッシュのルーター同士が通信するための隠しネットワークです。端末は接続しません。"), Order: 210)),
        R("ARC_WLAN_BH_SecurityType", new ConfigSetting(WiFi, Backhaul, L("Backhaul security", "バックホールのセキュリティ"), Format: ConfigFormat.Choice, Choices: Security, Order: 211)),

        // ---- Guest ----
        R("ARC_LAN_1_Enable", new ConfigSetting(Guest, GuestPort, L("Guest port on", "ゲストポートを有効"),
            L("A separate network for visitors that reaches the internet but not your devices.",
              "来客用の別ネットワークです。インターネットには出られますが、家の端末には届きません。"), ConfigFormat.OnOff, Order: 0)),
        R("ARC_LAN_1_IP4_Addr", new ConfigSetting(Guest, GuestPort, L("Guest network address", "ゲスト用ネットワークのアドレス"), Format: ConfigFormat.Address, Order: 1)),
        R("ARC_LAN_1_IP4_Netmask", new ConfigSetting(Guest, GuestPort, L("Guest subnet mask", "ゲスト用のサブネットマスク"), Format: ConfigFormat.Address, Order: 2)),
        R("ARC_LAN_1_DHCP4S_Enable", new ConfigSetting(Guest, GuestPort, L("Hand out guest addresses", "ゲストにアドレスを配る"), Format: ConfigFormat.OnOff, Order: 3)),
        R("ARC_LAN_1_DHCP4S_PoolStart", new ConfigSetting(Guest, GuestPort, L("First guest address", "ゲスト用の割り当て範囲の先頭"), Format: ConfigFormat.Address, Order: 4)),
        R("ARC_LAN_1_DHCP4S_PoolEnd", new ConfigSetting(Guest, GuestPort, L("Last guest address", "ゲスト用の割り当て範囲の末尾"), Format: ConfigFormat.Address, Order: 5)),
        R("ARC_GUEST_PermittedTime", new ConfigSetting(Guest, GuestPort, L("Guest access time", "ゲストの利用可能時間"),
            L("How long guest access stays open once started, as set on the router.", "ゲスト利用を始めてから使える時間です（ルーターでの設定値）。"),
            ConfigFormat.Number, Order: 6)),
        R("ARC_GUEST_Uesr_Auth_Enable", new ConfigSetting(Guest, GuestPort, L("Guests must sign in", "ゲストの認証"), Format: ConfigFormat.OnOff, Order: 7)),
        R("WIFIGuest_interface_status_(24g|5g|6g)", m => new ConfigSetting(Guest, GuestPort,
            L($"Guest Wi-Fi active, {BandName(m.Groups[1].Value.ToUpperInvariant())}", $"ゲスト Wi-Fi の動作、{BandName(m.Groups[1].Value.ToUpperInvariant())}"),
            Format: ConfigFormat.OnOff, Order: 8)),

        // ---- System ----
        R("ARC_SYS_AirStationName", new ConfigSetting(ConfigGroups.System, Device, L("Router name", "機器名"),
            L("The name this router uses on the network.", "ネットワーク上でのこのルーターの名前です。"), Order: 0)),
        R("ARC_SYS_FWVersion", new ConfigSetting(ConfigGroups.System, Device, L("Firmware version", "ファームウェアのバージョン"), Order: 1)),
        R("ARC_SYS_CountryCode", new ConfigSetting(ConfigGroups.System, Device, L("Country", "国"),
            L("Sets which Wi-Fi channels and power levels are allowed.", "使える Wi-Fi のチャンネルと出力が決まります。"), Order: 2)),
        R("ntp_status", new ConfigSetting(ConfigGroups.System, Device, L("Clock set from the internet, as the eco page shows it", "インターネットで時刻合わせ（エコ設定画面の表示）"),
            L("Eco mode schedules need the right time.", "エコモードのスケジュールには正しい時刻が必要です。"), ConfigFormat.OnOff, Order: 3)),
        R("ARC_SYS_NTP_Enable", new ConfigSetting(ConfigGroups.System, Device, L("Set the clock from the internet (NTP)", "インターネットで時刻合わせ（NTP）"),
            L("Keeps log times right.", "ログの時刻を正しく保ちます。"), ConfigFormat.OnOff, Order: 3)),
        R("ARC_SYS_ALS_Enable", new ConfigSetting(ConfigGroups.System, Device, L("Automatic firmware updates", "ファームウェアの自動更新"), Format: ConfigFormat.OnOff, Order: 4)),
        R("ARC_ECO_Enable", new ConfigSetting(ConfigGroups.System, Eco, L("Eco mode schedule", "エコモードのスケジュール"),
            L("Saves power during set hours by dimming lights, slowing ports or turning Wi-Fi off.",
              "決めた時間帯に、ランプを消したりポートを減速したり Wi-Fi を止めたりして節電します。"), ConfigFormat.OnOff, Order: 10)),
        R("ARC_ECO_(LED|LAN|WLAN)_Mode", m => new ConfigSetting(ConfigGroups.System, Eco,
            m.Groups[1].Value switch
            {
                "LED" => L("Lights during eco hours", "エコ時間中のランプ"),
                "LAN" => L("Wired ports during eco hours", "エコ時間中の有線ポート"),
                _ => L("Wi-Fi during eco hours", "エコ時間中の Wi-Fi"),
            }, Order: 11)),
        R("ARC_ECO_SCH_DAY_(\\d)_Map", m => new ConfigSetting(ConfigGroups.System, Eco,
            L($"Eco hours, {Day(m.Groups[1].Value, false)}", $"エコ時間、{Day(m.Groups[1].Value, true)}"),
            L("One digit per hour from midnight; 1 means eco mode is on that hour.", "0 時から 1 時間ごとに 1 桁で、1 ならその時間はエコモードです。"),
            Order: 12 + int.Parse(m.Groups[1].Value))),
        R("ARC_SYS_LOG_RemoteServerEnable", new ConfigSetting(ConfigGroups.System, Logging, L("Send logs to a syslog server", "syslog サーバーへ転送"), Format: ConfigFormat.OnOff, Order: 20)),
        R("ARC_SYS_LOG_RemoteServerAddress", new ConfigSetting(ConfigGroups.System, Logging, L("Syslog server", "syslog サーバー"), Format: ConfigFormat.Address, Order: 21)),
        R("ARC_SYS_LOG_SaveToUSB_Enable", new ConfigSetting(ConfigGroups.System, Logging, L("Save logs to a USB drive", "USB ドライブにログを保存"), Format: ConfigFormat.OnOff, Order: 21)),
        R("ARC_SYS_LOG_(AccessFilter|Firewall|IPFilter|NAT)_Enable", m => new ConfigSetting(ConfigGroups.System, Logging,
            L($"Record {m.Groups[1].Value} details", $"{m.Groups[1].Value} の詳細を記録"), Format: ConfigFormat.OnOff, Order: 23)),
        R("ARC_SYS_LOG_([A-Z]+)", m => new ConfigSetting(ConfigGroups.System, Logging,
            L($"Record {m.Groups[1].Value} messages", $"{m.Groups[1].Value} のログを記録"), Format: ConfigFormat.OnOff, Order: 22)),
    ];

    private static string Day(string n, bool ja) => n switch
    {
        "0" => ja ? "日曜" : "Sunday",
        "1" => ja ? "月曜" : "Monday",
        "2" => ja ? "火曜" : "Tuesday",
        "3" => ja ? "水曜" : "Wednesday",
        "4" => ja ? "木曜" : "Thursday",
        "5" => ja ? "金曜" : "Friday",
        _ => ja ? "土曜" : "Saturday",
    };

    public static ConfigSetting Describe(string section, string key)
    {
        foreach (var rule in Rules)
            if (rule.Pattern.Match(key) is { Success: true } m)
                return rule.Make(m);
        return new ConfigSetting(GroupOf(section, key), null, LocalText.Same(key)) { Undescribed = true };
    }

    /// <summary>Where a setting no rule describes goes, by its prefix or the page it came from.</summary>
    private static string GroupOf(string section, string key) => key switch
    {
        _ when key.StartsWith("ARC_WLAN", StringComparison.Ordinal) || key.StartsWith("WIFI", StringComparison.Ordinal) || key.StartsWith("ssid", StringComparison.Ordinal) => WiFi,
        _ when key.StartsWith("ARC_GUEST", StringComparison.Ordinal) || key.StartsWith("ARC_LAN_1_", StringComparison.Ordinal) => Guest,
        _ when key.StartsWith("ARC_WAN", StringComparison.Ordinal) || key.StartsWith("ARC_IPUNNUMBERED", StringComparison.Ordinal) || section is "wan" or "pppoe" => Internet,
        _ when key.StartsWith("ARC_LAN", StringComparison.Ordinal) || section is "lan" or "lan_bridge" => Lan,
        _ when key.StartsWith("ARC_SYS", StringComparison.Ordinal) || key.StartsWith("ARC_ECO", StringComparison.Ordinal) || section is "eco" or "log" => ConfigGroups.System,
        _ => Other,
    };
}
