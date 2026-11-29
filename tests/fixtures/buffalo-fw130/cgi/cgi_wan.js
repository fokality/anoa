
var cgi_hw_mac="74:98:F4:56:67:11";
var ipv6_proto="proxy";
var switchmode="router";
var move_setting_status = "";
// 1: ether , 0: xpon

addCfg("WanMethod", "ARC_WAN_0_IP4_Proto", "dhcp");

addCfg("AlsEnable", "ARC_SYS_ALS_Enable", "1");
addCfg("gwaddr_4over6", "ARC_WAN_0_IP4_OVER_IP6_Gateway", "");

addCfg("WANStaticIP", "ARC_WAN_0_IP4_Addr", "");

addCfg("WANStaticMASK", "ARC_WAN_0_IP4_Netmask", "255.255.255.0");

addCfg("InternetDefaultGateway", "ARC_WAN_0_IP4_Gateway", "");
addCfg("InternetDNS1", "ARC_WAN_0_IP4_DNS_Static1", "1.1.1.1");
addCfg("InternetDNS2", "ARC_WAN_0_IP4_DNS_Static2", "1.0.0.1");

addCfg("Wan0DNS1", "ARC_WAN_0_IP4_DNS_Static1", "1.1.1.1");
addCfg("Wan0DNS2", "ARC_WAN_0_IP4_DNS_Static2", "1.0.0.1");

addCfg("Wan1DNS1", "ARC_WAN_1_IP4_DNS_Static1", "1.1.1.1");
addCfg("Wan1DNS2", "ARC_WAN_1_IP4_DNS_Static2", "1.0.0.1");

addCfg("Wan2DNS1", "ARC_WAN_2_IP4_DNS_Static1", "1.1.1.1");
addCfg("Wan2DNS2", "ARC_WAN_2_IP4_DNS_Static2", "1.0.0.1");

addCfg("Wan3DNS1", "ARC_WAN_3_IP4_DNS_Static1", "1.1.1.1");
addCfg("Wan3DNS2", "ARC_WAN_3_IP4_DNS_Static2", "1.0.0.1");

addCfg("Wan4DNS1", "ARC_WAN_4_IP4_DNS_Static1", "1.1.1.1");
addCfg("Wan4DNS2", "ARC_WAN_4_IP4_DNS_Static2", "1.0.0.1");

addCfg("InternetDefMacUse", "ARC_SYS_MACCLONE_Enable", "0");
addCfg("InternetMacAddr", "ARC_SYS_MACCLONE_MAC", "");
addCfg("InternetMtu", "ARC_WAN_0_MTU", "1500");

//FIXME
addCfg("unnumIP", "TMP_unnumIP", "");
addCfg("Unnumbered_enable", "ARC_IPUNNUMBERED_Enable", "0");
addCfg("Wan1Proto", "ARC_WAN_1_IP4_Proto", "dhcp");
addCfg("Wan2Proto", "ARC_WAN_2_IP4_Proto", "dhcp");
addCfg("Wan3Proto", "ARC_WAN_3_IP4_Proto", "dhcp");
addCfg("Wan4Proto", "ARC_WAN_4_IP4_Proto", "dhcp");
addCfg("autodetect_enable", "ARC_WAN_AUTODETECT_Enable", "1");
addCfg("DNSAuto", "ARC_WAN_0_IP4_DNS_Auto", "0");

addCfg("switch_mode", "ARC_SYS_SwitchMode", "router");
addCfg("pppoedefault", "ARC_WAN_PPPOE_DefaultIdx", "0");
addCfg("wan_default", "ARC_WAN_DefaultRouteIdx", "0");

addCfg("IP4WebEnable", "TMP_IP4_WebEnable", "0");
addCfg("gwaddr_enable", "ARC_WAN_AUTODETECT_DSLITE_GW_Enable", "0");

