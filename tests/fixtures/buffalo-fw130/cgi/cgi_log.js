
var switchmode="router";

var move_setting_status = "";



addCfg("LanIPAddr", "ARC_LAN_0_IP4_Addr", "192.168.11.1");

addCfg("LanNetmask", "ARC_LAN_0_IP4_Netmask", "255.255.255.0");

addCfg("LanIPBridgeStatic", "ARC_LAN_0_IP4_BridgeAddr", "192.168.11.100");

addCfg("LanNetmaskBridgeStatic", "ARC_LAN_0_IP4_BridgeNetmask", "255.255.255.0");

addCfg("LanIPBridgeDHCP", "ARC_LAN_0_IP4_BridgeDHCPAddr", "");

addCfg("LanNetmaskBridgeDHCP", "ARC_LAN_0_IP4_BridgeDHCPNetmask", "");

addCfg("LanBridgeProto", "ARC_LAN_0_IP4_BridgeProto", "dhcp");



addCfg("RlogEnable", "ARC_SYS_LOG_RemoteServerEnable", "0");



addCfg("RlogServer", "ARC_SYS_LOG_RemoteServerAddress", "");

addCfg("RlogNAT", "ARC_SYS_LOG_NAT", "1");

addCfg("RlogAOSS", "ARC_SYS_LOG_AOSS", "1");

addCfg("RlogAUTH", "ARC_SYS_LOG_AUTH", "1");

addCfg("RlogBOOT", "ARC_SYS_LOG_BOOT", "1");

addCfg("RlogCONFIGURE", "ARC_SYS_LOG_CONFIGURE", "1");

addCfg("RlogDDNS", "ARC_SYS_LOG_DDNS", "1");

addCfg("RlogDHCPC", "ARC_SYS_LOG_DHCPC", "1");

addCfg("RlogDHCPS", "ARC_SYS_LOG_DHCPS", "1");

addCfg("RlogFirewall", "ARC_SYS_LOG_FIREWALL", "1");

addCfg("RlogIPFilter", "ARC_SYS_LOG_FILTER", "1");

addCfg("RlogNTP", "ARC_SYS_LOG_NTP", "1");

addCfg("RlogPPP", "ARC_SYS_LOG_PPP", "1");

addCfg("RlogWIRED", "ARC_SYS_LOG_WIRED", "1");

addCfg("RlogWIRELESS", "ARC_SYS_LOG_WIRELESS", "1");

addCfg("RlogSYSTEM", "ARC_SYS_LOG_SYSTEM", "1");

addCfg("RlogUSB", "ARC_SYS_LOG_USB", "");



addCfg("RlogNAT_detail", "ARC_SYS_LOG_NAT_Enable", "0");

addCfg("RlogIPFILTER_detail", "ARC_SYS_LOG_IPFilter_Enable", "0");

addCfg("RlogFIREWALL_detail", "ARC_SYS_LOG_Firewall_Enable", "0");

addCfg("RlogACCESSFILTER_detail", "ARC_SYS_LOG_AccessFilter_Enable", "0");



addCfg("LogSaveUSB", "ARC_SYS_LOG_SaveToUSB_Enable", "");

