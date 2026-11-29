
var MAX_GUEST_DHCP_CLIENT = 64;



addCfg("guest_enable0", "ARC_LAN_1_Enable", "0");

addCfg("guest_auth_enable0", "ARC_GUEST_Uesr_Auth_Enable", "0");

addCfg("guest_dhcp_enable0", "ARC_LAN_1_DHCP4S_Enable", "0");

addCfg("guest_dhcp_lease0", "ARC_GUEST_PermittedTime", "3");

addCfg("guest_dhcp_start0", "ARC_LAN_1_DHCP4S_PoolStart", "192.168.33.100");

addCfg("guest_dhcp_end0", "ARC_LAN_1_DHCP4S_PoolEnd", "192.168.33.149");

addCfg("guest_type0", "ARC_LAN_1_DHCP4S_Type", "auto");

addCfg("guest_lanip0", "ARC_LAN_1_IP4_Addr", "");

addCfg("guest_lanmask0", "ARC_LAN_1_IP4_Netmask", "255.255.255.0");



var guest_dhcp_lan_ip="172.31.3.1";

var guest_dhcp_lan_mask="255.255.255.0";

var AOSS_mode;

var AOSS_sta = "0";

var AOSS_wep_mode = "";

var AOSS_wep_mode_5G = "";

var move_setting_status = "";



if(AOSS_sta == "1")

{

 AOSS_mode = true;

}

else

{

 AOSS_mode = false;

}



//24G SSID1 & 5G SSID1

if(!AOSS_mode)

{

 addCfg("ssid_enable_1", 0, "1");

 addCfg("ssid_1", 0, HTML2str2("Buffalo-2G-0000"));



 addCfg("ssid_enable_3", 0, "1");

 addCfg("ssid_3", 0, HTML2str2("Buffalo-5G-0000"));

}

else

{

 addCfg("ssid_enable_1", 0, "");

 addCfg("ssid_1", 0, HTML2str2(""));



 addCfg("ssid_enable_3", 0, "");

 addCfg("ssid_3", 0, HTML2str2(""));

}



//24G SSID2

if(!AOSS_mode)

{

 addCfg("ssid_enable_2", 0, "0");

 addCfg("ssid_2", 0, HTML2str2("Buffalo-2G-0000_2"));

}

else if(AOSS_wep_mode == "40")

{

 addCfg("ssid_enable_2", 0, "");

 addCfg("ssid_2", 0, HTML2str2(""));

}

else

{

 addCfg("ssid_enable_2", 0, "");

 addCfg("ssid_2", 0, HTML2str2(""));

}



//5G SSID2

if(!AOSS_mode)

{

 addCfg("ssid_enable_4", 0, "0");

 addCfg("ssid_4", "ARC_WLAN_5G_SSID_1_ESSID", HTML2str2("Buffalo-5G-0000_2"));

}

else if(AOSS_wep_mode_5G == "40")

{

 addCfg("ssid_enable_4", 0, "");

 addCfg("ssid_4", "ARC_WLAN_AOSS_5G_WEP40_SSID", HTML2str2(""));

}

else

{

 addCfg("ssid_enable_4", 0, "");

 addCfg("ssid_4", "ARC_WLAN_AOSS_5G_WEP104_SSID", HTML2str2(""));

}



//24G SSID5

if(!AOSS_mode)

{

 addCfg("ssid_enable_5", 0, "1");

 addCfg("ssid_5", 0, HTML2str2("Buffalo-2G-0000-WPA3"));

}

else if(AOSS_wep_mode == "40")

{

 addCfg("ssid_enable_5", 0, "");

 addCfg("ssid_5", 0, HTML2str2(""));

}

else

{

 addCfg("ssid_enable_5", 0, "");

 addCfg("ssid_5", 0, HTML2str2(""));

}



//5G SSID5

if(!AOSS_mode)

{

 addCfg("ssid_enable_6", 0, "1");

 addCfg("ssid_6", "ARC_WLAN_5G_SSID_1_ESSID", HTML2str2("Buffalo-5G-0000-WPA3"));

}

else if(AOSS_wep_mode_5G == "40")

{

 addCfg("ssid_enable_6", 0, "");

 addCfg("ssid_6", "ARC_WLAN_AOSS_5G_WEP40_SSID", HTML2str2(""));

}

else

{

 addCfg("ssid_enable_6", 0, "");

 addCfg("ssid_6", "ARC_WLAN_AOSS_5G_WEP104_SSID", HTML2str2(""));

}





//6G SSID1

addCfg("ssid_enable_7", 0, "1");

addCfg("ssid_7", 0, HTML2str2("Buffalo-6G-0000-WPA3"));

/*???????*/



addCfg("guest_ssid0", "ARC_WLAN_24G_SSID_2_ESSID", "ssid-01");

addCfg("guest_ssid_default0", "ARC_WLAN_24G_SSID_2_DEF_SSID", "Guest-0000");

addCfg("guest_secmode0", "ARC_WLAN_24G_SSID_2_SecurityType", "open");

addCfg("guest_pskkey0", "ARC_WLAN_24G_SSID_2_WPA_Passphrase", "");

addCfg("guest_keyinterval0", "ARC_WLAN_24G_SSID_2_WPA_GroupRekey", "0");



addCfg("guest_ssid1", "ARC_WLAN_5G_SSID_2_ESSID", "ssid-01");

addCfg("guest_ssid_default1", "ARC_WLAN_5G_SSID_2_DEF_SSID", "Guest-0000");

addCfg("guest_secmode1", "ARC_WLAN_5G_SSID_2_SecurityType", "open");

addCfg("guest_pskkey1", "ARC_WLAN_5G_SSID_2_WPA_Passphrase", "dummy-se");

addCfg("guest_keyinterval1", "ARC_WLAN_5G_SSID_2_WPA_GroupRekey", "0");



addCfg("guest_ssid2", "ARC_WLAN_6G_SSID_2_ESSID", "ssid-01");

addCfg("guest_ssid_default2", "ARC_WLAN_6G_SSID_2_DEF_SSID", "Guest-0000");

addCfg("guest_secmode2", "ARC_WLAN_6G_SSID_2_SecurityType", "open");

addCfg("guest_pskkey2", "ARC_WLAN_6G_SSID_2_WPA_Passphrase", "dummy-se");

addCfg("guest_keyinterval2", "ARC_WLAN_6G_SSID_2_WPA_GroupRekey", "0");

/*???????*/

addCfg("LanIPAddr", "ARC_LAN_0_IP4_Addr", "192.168.11.1");


addCfg("LanIPMask", "ARC_LAN_0_IP4_Netmask", "255.255.255.0");


var WanMethod="dhcp";

if(WanMethod == "pppoe")

{

 addCfg("currentWANIP", "ARC_WAN_0_PPP_GET_IP4_Addr", "0.0.0.0");

 addCfg("currentWANMask", "ARC_WAN_0_PPP_GET_IP4_Netmask", "0.0.0.0");

}

else if(WanMethod == "dhcp")

{

 addCfg("currentWANIP", "ARC_WAN_0_DHCP_IP4_Addr", "192.168.1.39");

 addCfg("currentWANMask", "ARC_WAN_0_DHCP_IP4_Netmask", "255.255.255.0");

}

else

{

 addCfg("currentWANIP", "ARC_WAN_0_IP4_Addr", "");

 addCfg("currentWANMask", "ARC_WAN_0_IP4_Netmask", "255.255.255.0");

}

