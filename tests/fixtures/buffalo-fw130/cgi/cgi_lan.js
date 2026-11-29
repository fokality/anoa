
var Lan_Num=1;

var IP_Unnumbered = "0";
var move_setting_status = "";

addCfg("LanIPAddr", "ARC_LAN_0_IP4_Addr", "192.168.11.1");

addCfg("LanNetmask", "ARC_LAN_0_IP4_Netmask", "255.255.255.0");

addCfg("DHCPSIPStart", "ARC_LAN_0_DHCP4S_PoolStart", "192.168.11.2");

addCfg("DHCPSIPEnd", "ARC_LAN_0_DHCP4S_PoolEnd", "192.168.11.65");

addCfg("dhcpleasetime", "ARC_LAN_0_DHCP4S_LeaseTime", "2880");

addCfg("DHCPSDomainName", "ARC_LAN_0_DomainName", "");

addCfg("id_DHCPSEnable", "ARC_LAN_0_DHCP4S_Enable", "1");

addCfg("router_mode", 0, "router");
addCfg("DHCPSExcludedIPAll", "ARC_LAN_0_DHCP4S_PoolExcludedIP","");

addCfg("UnIPIPAddr", "ARC_IPUNNUMBERED_LAN_Address", "");

addCfg("UnIPNetmask", "ARC_IPUNNUMBERED_LAN_Netmask", "255.255.255.0");

addCfg("DHCPSDefaultGWStatus", "ARC_LAN_0_DHCP4S_GatewayMode", "0");
addCfg("DHCPSDefaultGW", "ARC_LAN_0_DHCP4S_Gateway", "");
addCfg("DHCPSDNSServerStatus", "ARC_LAN_0_DHCP4S_DNS_Mode", "1");
addCfg("DHCPSDNSServer1", "ARC_LAN_0_DHCP4S_DNS_Static1", "");
addCfg("DHCPSDNSServer2", "ARC_LAN_0_DHCP4S_DNS_Static2", "");
addCfg("DHCPSWINSServerStatus", "ARC_LAN_0_DHCP4S_WINS_Mode", "2");
addCfg("id_DHCPSWINSAssign", "ARC_WAN_0_WINS", "");
addCfg("DHCPSWINSServer", "ARC_LAN_0_DHCP4S_WINS", "");
addCfg("DHCPSDomainNameStatus", "ARC_LAN_0_DHCP4S_DomainName_Mode", "1");
addCfg("id_DHCPSDomainNameAssign", "ARC_WAN_0_DomainName", "");
addCfg("id_DHCPSAdvancedDisplay", "ARC_LAN_0_DHCP4S_AdvancedDisplay", "0");
