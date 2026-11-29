
var wan_status = parseInt("1");
var FirmwareVersion="WNR-5400XE6P Version 1.30 (R0.07/B0.06-0)";
var host_name="AP000000000001";
var domain_name="";
var server_ip="192.168.1.1";
//FIXME
var get_ip_time="2026/11/27 17:20:14";
var lease_time="86400";
var switchmode="router";
var cur_bridge_ifname = "";
var bridge_2g_ifname = "ath06";
var bridge_5g_ifname = "ath16";

var bridge_6g_ifname = "ath23";
/*???????*/
var gwaddr_v4overv6 = "";
var easymesh_enable = "1";
var easymesh_slave_onboard = "0";
var bandsteering_enable = "1";
var bandsteering_ssid1_enable = "0";

var move_setting_status = "";

var ipUnnumber="0";
var wan_wired_link=parseInt("1");
var wan_wired_speed=parseInt("5");
addCfg("FirmwareVersion", "ARC_SYS_FWVersion", "1.30");
addCfg("DeviceName", "ARC_SYS_AirStationName", "AP000000000001");

addCfg("LANMACAddress", "ARC_LAN_0_MACaddr", "74:98:F4:56:67:11");
addCfg("wanwiredlink", "ARC_WAN_AUTODETECT_WireUp", "1");
addCfg("WANStaticIP", "ARC_WAN_0_IP4_Addr", "");
addCfg("WANStaticMASK", "ARC_WAN_0_IP4_Netmask", "255.255.255.0");
addCfg("InternetDefaultGateway", "ARC_WAN_0_IP4_Gateway", "");
addCfg("InternetDNS1", "ARC_WAN_0_IP4_DNS_Static1", "1.1.1.1");
addCfg("InternetDNS2", "ARC_WAN_0_IP4_DNS_Static2", "1.0.0.1");
addCfg("InternetMtu", "ARC_WAN_0_MTU", "1500");

addCfg("wan_dns_auto", "ARC_WAN_0_IP4_DNS_Auto", "0");
addCfg("wan_dhcp_dns", "ARC_WAN_0_IP4_DNS", "192.168.1.1");



var auto_detect="1";
var auto_detect_status="DHCP DNS ok";
var detect_status="DHCP DNS ok";
detect_status=detect_status.split(' ');
var detect_proto=detect_status[0]; 
if(detect_proto == "V6PLUS")
{
 detect_proto = "V6PLUS";
}

var dslite_mode="";

var WanIP="192.168.1.39";
var WanMask="255.255.255.0";
var WanGateway="192.168.1.1";
var WanGatewayStatic="";
var WanMAC="74:98:F4:56:67:11";
WanMAC=WanMAC.toUpperCase();

/* Ticket #8123 this is a typo by seal */
var v6plusstatus="3";
var v6plusIP6="";
var v6plusIP4="";

var mape_port="";

var v4overv6status="disconnected";
var WanIP="192.168.1.39";
/*===============================IPV6============================*/
var ipv6_proto = "proxy";
var ipv6_dhcp_mode = "on";
var ipv6_autodetect_mode = "dhcp";
var ipv6_connection_status = "proxy";
var ipv6_global_address = "2001:DB8:0:1:7698:F4FF:FE56:6711";
var ipv6_global_address_prefixlen = "64";
var ipv6_wan_global_address = "2001:db8:0:1:7698:f4ff:fe56:6711";
var ipv6_wan_global_address_prefixlen = "64";
//var ipv6_pthrough_global_address = "2001:db8:0:1:7698:f4ff:fe56:6711/64";
var ipv6_pthrough_global_address = "";
var wan_linklocal = "fe80::7698:f4ff:fe56:6711";
var lan_linklocal = "fe80::7698:f4ff:fe56:6711";
var ipv6_static_gw = "";
var ipv6_gw = "fe80::8238:bcff:fe67:33bf";
var ipv6_pthrough_gw = "";
var subnet_id = "0000";
var interface_method = "auto";
var interface_id = "";
if(interface_method == "manual")
{
 interface_id = "";
}
else
{
 interface_id = "7698:F4FF:FE56:6711";
}

var ipv6_dns_mode = "1";
var ipv6_dns_list = "2001:db8:0:1:8238:bcff:fe67:33bf";
var ipv6_dns_static1 = "";
var ipv6_dns_static2 = "";
var ipv6_pthrough_dns_list = "";

var lan_ipv6_config_type = "stateless"; 
var lan_ipv6_server_ready = "1"; 

/* T8254, need display lower case */
interface_id = interface_id.toLowerCase();
ipv6_global_address = ipv6_global_address.toLowerCase();

/*===============================AOSS============================*/
var AOSS_mode;
var AOSS_sta = "0";
var switch_mode = "router";
var AOSS_wep_mode_24g = "";
var AOSS_wep_mode_5g = "";

if(switch_mode == "wb")
{
 /* Ticket #7649 for band steering by seal */
 bandsteering_enable = 0;
 bandsteering_ssid1_enable = 0;
 AOSS_mode = false;
}
else
{
 if(AOSS_sta == "1")
 {
        AOSS_mode = true;
 }
 else
 {
        AOSS_mode = false;
 }   
}

/* Ticket #7649 for band steering by seal */
if(bandsteering_enable == 1)
{
 addCfg("aoss_WIFISsid1", "ARC_WLAN_AOSS_BNDSTR_AES_SSID", "");
 addCfg("aoss_secmod1", "ARC_WLAN_AOSS_BNDSTR_AES_SecurityType", "");
 addCfg("aoss_WIFISsid1_5g", "ARC_WLAN_AOSS_BNDSTR_AES_SSID", "");
 addCfg("aoss_secmod1_5g", "ARC_WLAN_AOSS_BNDSTR_AES_SecurityType", "");
}
else
{
 addCfg("aoss_WIFISsid1", "ARC_WLAN_AOSS_24G_AES_SSID", "");
 addCfg("aoss_secmod1", "ARC_WLAN_AOSS_24G_AES_SecurityType", "");
 addCfg("aoss_WIFISsid1_5g", "ARC_WLAN_AOSS_5G_AES_SSID", "");
 addCfg("aoss_secmod1_5g", "ARC_WLAN_AOSS_5G_AES_SecurityType", "");
}
addCfg("aoss_24g_wep40_enable", "ARC_WLAN_AOSS_24G_WEP40_Enable", "");
addCfg("aoss_24g_wep104_enable", "ARC_WLAN_AOSS_24G_WEP104_Enable", "");
addCfg("aoss_5g_wep40_enable", "ARC_WLAN_AOSS_5G_WEP40_Enable", "");
addCfg("aoss_5g_wep104_enable", "ARC_WLAN_AOSS_5G_WEP104_Enable", "");

/*===============================WST============================*/
var wst_aoss_mode;
var wst_enabled = "0";
var wst_status = "init";
var wst_aoss_wps = "";
var wst_wep_keytype_24g = "WEP104";
var wst_wep_keytype_5g = "WEP104";
var wst_aoss_essid_24g = "";
var wst_aoss_essid_5g = "";
var wst_wps_essid_24g = "";
var wst_wps_essid_5g = "";
var wst_enabled_24g = "0";
var wst_enabled_5g = "0";

if(wst_enabled == "1" && wst_aoss_wps == "aoss")
{
 wst_aoss_mode = true;
}
else
{
 wst_aoss_mode = false;
}

if(wst_enabled == "1" && (wst_status == "Done" || wst_status == "Success"))
{
 addCfg("WSTSsid1Enable_24g", "ARC_WLAN_WST_24G_SSID_1_Enable", "0");
 addCfg("WSTSsid2Enable_24g", "ARC_WLAN_WST_24G_SSID_2_Enable", "0");
 addCfg("WSTSsid3Enable_24g", "ARC_WLAN_WST_24G_SSID_3_Enable", "0");
 addCfg("WSTSsid1Enable_5g", "ARC_WLAN_WST_5G_SSID_1_Enable", "0");
 addCfg("WSTSsid2Enable_5g", "ARC_WLAN_WST_5G_SSID_2_Enable", "0");
 addCfg("WSTSsid3Enable_5g", "ARC_WLAN_WST_5G_SSID_3_Enable", "0");

 if(wst_aoss_wps == "aoss")
 {
  if(wst_wep_keytype_24g == "WEP104")
  {
   addCfg("WST_Ssid2_essid_24g", "ARC_WLAN_WST_AOSS_24G_WEP104_ESSID", "");
  }
  else
  {
   addCfg("WST_Ssid2_essid_24g", "ARC_WLAN_WST_AOSS_24G_WEP40_ESSID", "");
  }
  addCfg("WST_Ssid3_essid_24g", "ARC_WLAN_WST_AOSS_24G_AES_ESSID", "");
  addCfg("WST_Ssid3_auth_type_24g", "ARC_WLAN_WST_AOSS_24G_AES_SecurityType", "wpa2");
  addCfg("WST_Ssid3_key_24g", "ARC_WLAN_WST_AOSS_24G_AES_Passphrase", "");

  if(wst_wep_keytype_5g == "WEP104")
  {
   addCfg("WST_Ssid2_essid_5g", "ARC_WLAN_WST_AOSS_5G_WEP104_ESSID", "");
  }
  else
  {
   addCfg("WST_Ssid2_essid_5g", "ARC_WLAN_WST_AOSS_5G_WEP40_ESSID", "");
  }
  addCfg("WST_Ssid3_essid_5g", "ARC_WLAN_WST_AOSS_5G_AES_ESSID", "");
  addCfg("WST_Ssid3_auth_type_5g", "ARC_WLAN_WST_AOSS_5G_AES_SecurityType", "wpa2");
  addCfg("WST_Ssid3_key_5g", "ARC_WLAN_WST_AOSS_5G_AES_Passphrase", "");
 //#10893,if wst aoss essid is null, this band wst is disable. 20200513
 if(wst_aoss_essid_24g == "")
  wst_enabled_24g = "0";
 else
  wst_enabled_24g = "1";
 if(wst_aoss_essid_5g == "")
  wst_enabled_5g = "0";
 else
  wst_enabled_5g = "1";
 }
 else
 {
  addCfg("WST_Ssid3_essid_24g", "ARC_WLAN_WST_WPS_24G_ESSID", "");
  addCfg("WST_Ssid3_auth_type_24g", "ARC_WLAN_WST_WPS_24G_SecurityType", "wpa2");
  addCfg("WST_Ssid3_key_24g", "ARC_WLAN_WST_WPS_24G_WPA_Passphrase", "");
  addCfg("WST_Ssid3_essid_5g", "ARC_WLAN_WST_WPS_5G_ESSID", "");
  addCfg("WST_Ssid3_auth_type_5g", "ARC_WLAN_WST_WPS_5G_SecurityType", "wpa2");
  addCfg("WST_Ssid3_key_5g", "ARC_WLAN_WST_WPS_5G_WPA_Passphrase", "");
 //#10893, if wst wps essid is null, this band wst is disable. 20200513
 if(wst_wps_essid_24g == "")
  wst_enabled_24g = "0";
 else
  wst_enabled_24g = "1";
 if(wst_wps_essid_5g == "")
  wst_enabled_5g = "0";
 else
  wst_enabled_5g = "1";
 }
 addCfg("WST_Ssid4_essid_24g", "ARC_WLAN_WST_AOSS_24G_TKIP_ESSID", "");
 addCfg("WST_Ssid4_auth_type_24g", "ARC_WLAN_WST_AOSS_24G_TKIP_SecurityType", "wpa2");
 addCfg("WST_Ssid4_key_24g", "ARC_WLAN_WST_AOSS_24G_TKIP_Passphrase", "");

 addCfg("WST_Ssid4_essid_5g", "ARC_WLAN_WST_AOSS_5G_TKIP_ESSID", "");
 addCfg("WST_Ssid4_auth_type_5g", "ARC_WLAN_WST_AOSS_5G_TKIP_SecurityType", "wpa2");
 addCfg("WST_Ssid4_key_5g", "ARC_WLAN_WST_AOSS_5G_TKIP_Passphrase", "");
}
else if(easymesh_slave_onboard == 1 && switch_mode == "wb")
{
 addCfg("WSTSsid2Enable_24g", "ARC_WLAN_24G_SSID_3_Enable", "0");
 addCfg("WSTSsid3Enable_24g", "ARC_WLAN_24G_SSID_4_Enable", "0");

 addCfg("WSTSsid2Enable_5g", "ARC_WLAN_5G_SSID_3_Enable", "0");
 addCfg("WSTSsid3Enable_5g", "ARC_WLAN_5G_SSID_4_Enable", "0");

 addCfg("WST_Ssid3_essid_24g", "ARC_WLAN_24G_SSID_3_ESSID", "");
 addCfg("WST_Ssid3_auth_type_24g", "ARC_WLAN_24G_SSID_3_SecurityType", "open");
 addCfg("WST_Ssid3_key_24g", "ARC_WLAN_24G_SSID_3_WPA_Passphrase", "dummy-se");
 addCfg("WST_Ssid3_essid_5g", "ARC_WLAN_5G_SSID_3_ESSID", "");
 addCfg("WST_Ssid3_auth_type_5g", "ARC_WLAN_5G_SSID_3_SecurityType", "open");
 addCfg("WST_Ssid3_key_5g", "ARC_WLAN_5G_SSID_3_WPA_Passphrase", "dummy-se");

 addCfg("WST_Ssid4_essid_24g", "ARC_WLAN_24G_SSID_4_ESSID", "");
 addCfg("WST_Ssid4_auth_type_24g", "ARC_WLAN_24G_SSID_4_SecurityType", "open");
 addCfg("WST_Ssid4_key_24g", "ARC_WLAN_24G_SSID_4_WPA_Passphrase", "dummy-se");
 addCfg("WST_Ssid4_essid_5g", "ARC_WLAN_5G_SSID_4_ESSID", "");
 addCfg("WST_Ssid4_auth_type_5g", "ARC_WLAN_5G_SSID_4_SecurityType", "open");
 addCfg("WST_Ssid4_key_5g", "ARC_WLAN_5G_SSID_4_WPA_Passphrase", "dummy-se");    
}

/*===============================2.4G============================*/


var acsd_status_24g = "1";
addCfg("wifi24gmac", "ARC_WLAN_24G_SSID_0_HwAddr", "74:98:F4:E1:B6:0F");
addCfg("mm_WIFIModuleEnable", "ARC_WLAN_24G_Enable", "1");
addCfg("WIFIChannel","ARC_WLAN_24G_Channel", "0");
addCfg("WIFICurrentChannel","ARC_WLAN_24G_CurrentChannel", "6");

addCfg("WIFIHTBW","ARC_WLAN_24G_ChannelBandwidth", "20");
/* Ticket #7649 for band steering by seal */
if(bandsteering_enable == 1)
{
 addCfg("WIFISsid1", "ARC_WLAN_BNDSTR_ESSID", "ssid-02");
 addCfg("secmod1", "ARC_WLAN_BNDSTR_SecurityType", "wpa2");
}
else
{
 addCfg("WIFISsid1", "ARC_WLAN_24G_SSID_0_ESSID", "Buffalo-2G-0000");
 addCfg("secmod1", "ARC_WLAN_24G_SSID_0_SecurityType", "wpa2");
}

if(bandsteering_ssid1_enable == 1)
{
 addCfg("WIFISsid5", "ARC_WLAN_BNDSTR_SSID1_ESSID", "ssid-03");
 addCfg("secmod5", "ARC_WLAN_BNDSTR_SSID1_SecurityType", "wpa3");
}
else
{
 addCfg("WIFISsid5", "ARC_WLAN_24G_SSID_5_ESSID", "Buffalo-2G-0000-WPA3");
 addCfg("secmod5", "ARC_WLAN_24G_SSID_5_SecurityType", "wpa3");
}
/*???????*/
addCfg("WIFINoForwardingBTNBSSID", "ARC_WLAN_24G_Client_Isolation", "0");

if(!AOSS_mode)
{
 addCfg("mm_WIFIHideSSID1", "ARC_WLAN_24G_SSID_0_Hide", "0");
 addCfg("WIFISsid3", "ARC_WLAN_24G_SSID_1_ESSID", "Buffalo-2G-0000_2");
 //no match from webpage, need special process
 addCfg("secmod3", "ARC_WLAN_24G_SSID_1_SecurityType", "wep");
 addCfg("keysize3", "ARC_WLAN_24G_SSID_1_WEP_KeyLen", "1");
}
else
{
 addCfg("mm_WIFIHideSSID1", 0, "0");
 if(AOSS_wep_mode_24g == "40")
 {
  addCfg("WIFISsid3", "ARC_WLAN_AOSS_24G_WEP40_SSID", "");
  addCfg("secmod3", 0, "wep");
  addCfg("keysize3", 0, "0");
 }
 else
 {
  addCfg("WIFISsid3", "ARC_WLAN_AOSS_24G_WEP104_SSID", "");
  addCfg("secmod3", 0, "wep");
  addCfg("keysize3", 1, "1");
 }
}

addCfg("WIFISsid1_interface_status_24g", "0","1");


addCfg("WIFISsid2_interface_status_24g", "0","1");
/*???????*/
addCfg("WIFISsid3_interface_status_24g", "0","0");
addCfg("WIFISsid4_interface_status_24g", "0","0");
addCfg("WIFISsid5_interface_status_24g", "0","0");
addCfg("WIFIGuest_interface_status_24g", "0","0");

/* Ticket #14437. [WXR-11000XE12] Add the common SSID into EasyMesh. */
if(switch_mode == "wb")
{
 addCfg("WIFISsid6_interface_status_24g", "0","0");
 addCfg("id_WIFISsid6Enable", "ARC_WLAN_24G_SSID_8_Enable", "");
 addCfg("WIFISsid6", "ARC_WLAN_24G_SSID_8_ESSID", "");
 addCfg("secmod6", "ARC_WLAN_24G_SSID_8_SecurityType", "");
}

//#10893, When AOSS, read ARC_WLAN_AOSS_24G_AES_Enable 20200513
if(AOSS_mode && wst_enabled_24g == "0")
{
 addCfg("id_WIFISsid1Enable", "ARC_WLAN_AOSS_24G_AES_Enable", "");
}
else
{
 addCfg("id_WIFISsid1Enable", "ARC_WLAN_24G_SSID_0_Enable", "1");
}

addCfg("id_WIFISsid5Enable", "ARC_WLAN_24G_SSID_5_Enable", "1");
/*???????*/
if(switch_mode != "wb" && wst_enabled == "1" && wst_status == "Done")
{
 //#10893, when this band wst disable, should read from ARC_WLAN_24G_SSID_1_Enable
 if(wst_enabled_24g == "0" || wst_aoss_mode == false)
  addCfg("id_WIFISsid3Enable", "ARC_WLAN_24G_SSID_1_Enable", "0");
 else
  addCfg("id_WIFISsid3Enable", 0, "0");
}
else
 addCfg("id_WIFISsid3Enable", "ARC_WLAN_24G_SSID_1_Enable", "0");
//mac filter
addCfg("mac_fil_en_2g_1", "ARC_WLAN_24G_SSID_0_MACFILTER_Enable", "0");

/*===============================5G============================*/
var acsd_status_5g = "1";
addCfg("wifi5gmac", "ARC_WLAN_5G_SSID_0_HwAddr", "74:98:F4:52:08:AF");
addCfg("WIFIModuleEnable_5g", "ARC_WLAN_5G_Enable", "1");
addCfg("WIFIChannel_5g","ARC_WLAN_5G_Channel", "0");
addCfg("WIFICurrentChannel_5g","ARC_WLAN_5G_CurrentChannel", "52");

addCfg("WIFIHTBW_5g","ARC_WLAN_5G_ChannelBandwidth", "160");
/* Ticket #7649 for band steering by seal */
if(bandsteering_enable == 1)
{
 addCfg("WIFISsid1_5g", "ARC_WLAN_BNDSTR_ESSID", "ssid-02");
 addCfg("secmod1_5g", "ARC_WLAN_BNDSTR_SecurityType", "wpa2");
}
else
{
 addCfg("WIFISsid1_5g", "ARC_WLAN_5G_SSID_0_ESSID", "Buffalo-5G-0000");
 addCfg("secmod1_5g", "ARC_WLAN_5G_SSID_0_SecurityType", "wpa2");
}

if(bandsteering_ssid1_enable == 1)
{
 addCfg("WIFISsid5_5g", "ARC_WLAN_BNDSTR_SSID1_ESSID", "ssid-03");
 addCfg("secmod5_5g", "ARC_WLAN_BNDSTR_SSID1_SecurityType", "wpa3");
}
else
{
 addCfg("WIFISsid5_5g", "ARC_WLAN_5G_SSID_5_ESSID", "Buffalo-5G-0000-WPA3");
 addCfg("secmod5_5g", "ARC_WLAN_5G_SSID_5_SecurityType", "wpa3");
}
/*???????*/
addCfg("WIFINoForwardingBTNBSSID_5g", "ARC_WLAN_5G_Client_Isolation", "0");

if(!AOSS_mode)
{
 addCfg("mm_WIFIHideSSID1_5g", "ARC_WLAN_5G_SSID_0_Hide", "0");
 addCfg("WIFISsid3_5g", "ARC_WLAN_5G_SSID_1_ESSID", "Buffalo-5G-0000_2");
 addCfg("secmod3_5g", "ARC_WLAN_5G_SSID_1_SecurityType", "wep");
 addCfg("keysize3_5g", "ARC_WLAN_5G_SSID_1_WEP_KeyLen", "1");
}
else
{
 addCfg("mm_WIFIHideSSID1_5g", 0, "0");
 if(AOSS_wep_mode_5g == "40")
 {
  addCfg("WIFISsid3_5g", "ARC_WLAN_AOSS_5G_WEP40_SSID", "");
  addCfg("secmod3_5g", 0, "wep");
  addCfg("keysize3_5g", 0, "0");
 }
 else
 {
  addCfg("WIFISsid3_5g", "ARC_WLAN_AOSS_5G_WEP104_SSID", "");
  addCfg("secmod3_5g", 0, "wep");
  addCfg("keysize3_5g", 1, "1");
 }
}

addCfg("WIFISsid1_interface_status_5g", "0","1");


addCfg("WIFISsid2_interface_status_5g", "0","1");
/*???????*/
addCfg("WIFISsid3_interface_status_5g", "0","0");
addCfg("WIFISsid4_interface_status_5g", "0","0");
addCfg("WIFISsid5_interface_status_5g", "0","0");
addCfg("WIFIGuest_interface_status_5g", "0","0");

/* Ticket #14437. [WXR-11000XE12] Add the common SSID into EasyMesh. */
if(switch_mode == "wb")
{
 addCfg("WIFISsid6_interface_status_5g", "0","0");
 addCfg("id_WIFISsid6Enable_5g", "ARC_WLAN_5G_SSID_8_Enable", "");
 addCfg("WIFISsid6_5g", "ARC_WLAN_5G_SSID_8_ESSID", "");
 addCfg("secmod6_5g", "ARC_WLAN_5G_SSID_8_SecurityType", "");
}

if(AOSS_mode && wst_enabled_5g == "0")
{
//#10893, When AOSS, read ARC_WLAN_AOSS_5G_AES_Enable 20200513
 addCfg("id_WIFISsid1Enable_5g", "ARC_WLAN_AOSS_5G_AES_Enable", "");
}
else
{
 addCfg("id_WIFISsid1Enable_5g", "ARC_WLAN_5G_SSID_0_Enable", "1");
}

addCfg("id_WIFISsid5Enable_5g", "ARC_WLAN_5G_SSID_5_Enable", "1");
/*???????*/
if(switch_mode != "wb" && wst_enabled == "1" && wst_status == "Done")
{
 //#10893, when this band wst disable, should read from ARC_WLAN_5G_SSID_1_Enable
 if(wst_enabled_5g == "0" || wst_aoss_mode == false)
  addCfg("id_WIFISsid3Enable_5g", "ARC_WLAN_5G_SSID_1_Enable", "0");
 else
  addCfg("id_WIFISsid3Enable_5g", 0, "0");
}
else
 addCfg("id_WIFISsid3Enable_5g", "ARC_WLAN_5G_SSID_1_Enable", "0");

//mac filter
addCfg("mac_fil_en_5g_1", "ARC_WLAN_5G_SSID_0_MACFILTER_Enable", "0");

/*=========================6G================================*/

addCfg("wifi6gmac", "ARC_WLAN_6G_SSID_0_HwAddr", "74:98:F4:01:C4:62");
addCfg("WIFIModuleEnable_6g", "ARC_WLAN_6G_Enable", "1");
addCfg("WIFIChannel_6g","ARC_WLAN_6G_Channel", "0");
addCfg("WIFICurrentChannel_6g","ARC_WLAN_6G_CurrentChannel", "195");

addCfg("WIFIHTBW_6g","ARC_WLAN_6G_ChannelBandwidth", "160");

addCfg("WIFIGuest_interface_status_6g", "0","0");
if(bandsteering_ssid1_enable == 1)
{
 addCfg("WIFISsid1_6g", "ARC_WLAN_BNDSTR_SSID1_ESSID", "ssid-03");
}
else
{
 addCfg("WIFISsid1_6g", "ARC_WLAN_6G_SSID_0_ESSID", "Buffalo-6G-0000-WPA3");
}
addCfg("secmod1_6g", "ARC_WLAN_6G_SSID_0_SecurityType", "wpa3");
addCfg("WIFINoForwardingBTNBSSID_6g", "ARC_WLAN_6G_Client_Isolation", "0");
addCfg("mm_WIFIHideSSID1_6g", "ARC_WLAN_6G_SSID_0_Hide", "0");
addCfg("WIFISsid1_interface_status_6g", "0","1");
addCfg("id_WIFISsid1Enable_6g", "ARC_WLAN_6G_SSID_0_Enable", "1");
addCfg("mac_fil_en_6g_1", "ARC_WLAN_6G_SSID_0_MACFILTER_Enable", "0");

/* Ticket #14437. [WXR-11000XE12] Add the common SSID into EasyMesh. */
if(switch_mode == "wb")
{
 addCfg("WIFISsid2_interface_status_6g", "0","0");
 addCfg("id_WIFISsid2Enable_6g", "ARC_WLAN_6G_SSID_8_Enable", "0");
 addCfg("WIFISsid2_6g", "ARC_WLAN_6G_SSID_8_ESSID", "");
 addCfg("secmod2_6g", "ARC_WLAN_6G_SSID_8_SecurityType", "");
}

/*???????*/


/*=========================ECO================================*/
addCfg("eco_enable", "ARC_ECO_Enable", "0");
addCfg("NTPEnable", "ARC_SYS_NTP_Enable", "1");
var aoss_reset=""; 
var system_now_time="Fri, 27 Nov 2026 18:57:20"; 
//FIXME
addCfg("Region", "ARC_SYS_CountryCode", "JP");
addCfg("ifilteruse", "ARC_IFILTER_PRIVATE_UseName", "0");
addCfg("loginstatus", "ARC_IFILTER_USER_AuthSrvResult", "0")
addCfg("validDate", "ARC_IFILTER_USER_ValidDate", "")
addCfg("serverstatus", "ARC_IFILTER_STATUS_RatingResult", "")

//bridge mode
var br_connect_status_flag=""; // 0: stopped  1: requesting  2: connecting
var br_lan_ip="";
var br_mask="";
var br_gateway="";
var br_dns1="";
var br_dns2="";
var br_dns3="";
var br_host_name="AP000000000001";
var br_domain_name="";
var br_mtu="1500";
var br_dhcp_server="";
var br_get_ip_time="";
var br_lease_time="";

/**************************************wireless bridge status******************************/
var extender_status = [
//link status, ssid, security
//"0", "extender ssid", "open"
"", "", ""
];
if(extender_status != undefined)
{
 extender_status[1]=HTML2str2(extender_status[1]);
}

var extender_ap_status = [
//link status, ssid, security
//"0", "extender ssid", "open"
"", "", "", "", "", "", "", "", "", ""
];
if(extender_ap_status != undefined)
{
 extender_ap_status[1]=HTML2str2(extender_ap_status[1]);
 extender_ap_status[4]=HTML2str2(extender_ap_status[4]);
 extender_ap_status[7]=HTML2str2(extender_ap_status[7]);
}

addCfg("key0", "ARC_WLAN_Bridge_WEP_Key_0", "");
addCfg("key1", "ARC_WLAN_Bridge_WEP_Key_1", "");
addCfg("key2", "ARC_WLAN_Bridge_WEP_Key_2", "");
addCfg("key3", "ARC_WLAN_Bridge_WEP_Key_3", "");
var key_index = parseInt("");
var wep_key = getCfg("key"+key_index);
var wb_sec_mode = "";

var wb_auth_mode = (extender_status[2]).toUpperCase();
if(wb_auth_mode == "WPA")
{
 wb_auth_mode = "WPA Personal";
 wb_sec_mode = wb_sec_mode.toUpperCase();
}
else if(wb_auth_mode == "WPA2")
{
 wb_auth_mode = "WPA2 Personal";
 wb_sec_mode = wb_sec_mode.toUpperCase();
}
else if(wb_auth_mode == "WPAWPA2")
{
 wb_auth_mode = "WPA/WPA2 mixedmode - PSK"; 
 wb_sec_mode = wb_sec_mode.toUpperCase();
}

else if(wb_auth_mode == "WPA3")
{
 wb_auth_mode = "WPA3 Personal";
 wb_sec_mode = wb_sec_mode.toUpperCase();
}
/*???????*/
else if(wb_auth_mode == "WEP")
{
 wb_auth_mode = getLangM("Lang_Info_83");

 if((wep_key.length == 13) || (wep_key.length == 26))
 {
  wb_sec_mode = "WEP128";
 }
 else if((wep_key.length == 5) || (wep_key.length == 10))
 {
  wb_sec_mode = "WEP64";
 }
}
else if(wb_auth_mode == "OPEN")
{
 wb_auth_mode = getLangM("Lang_Info_83");
 wb_sec_mode = getLangM("Lang_Info_84");
}
wb_sec_mode = wb_sec_mode.replace("TKIPAES", "TKIP/AES");

var wb_sec_mode_24g = (extender_ap_status[3]).toUpperCase();
var wb_sec_mode_5g = (extender_ap_status[6]).toUpperCase();

var wb_sec_mode_6g = (extender_ap_status[9]).toUpperCase();
/*???????*/
wb_sec_mode_24g = wb_sec_mode_24g.replace("TKIPAES", "TKIP/AES");
wb_sec_mode_5g = wb_sec_mode_5g.replace("TKIPAES", "TKIP/AES");

wb_sec_mode_6g = wb_sec_mode_6g.replace("TKIPAES", "TKIP/AES");
/*???????*/
var wb_auth_mode_24g = (extender_ap_status[2]).toUpperCase();
if(wb_auth_mode_24g == "WPAWPA2")
{
 wb_auth_mode_24g = "WPA/WPA2 mixedmode - PSK"; 
}
else if(wb_auth_mode_24g == "WPA")
{
 wb_auth_mode_24g = "WPA Personal";
}
else if(wb_auth_mode_24g == "WPA2")
{
 wb_auth_mode_24g = "WPA2 Personal";
}

else if(wb_auth_mode_24g == "WPA3")
{
 wb_auth_mode_24g = "WPA3 Personal";
}
/*???????*/
else if(wb_auth_mode_24g == "WEP")
{
 wb_auth_mode_24g = getLangM("Lang_Info_83");

 if((wep_key.length == 13) || (wep_key.length == 26))
 {
  wb_sec_mode_24g = "WEP128";
 }
 else if((wep_key.length == 5) || (wep_key.length == 10))
 {
  wb_sec_mode_24g = "WEP64";
 }
}
else if(wb_auth_mode_24g == "OPEN")
{
 wb_auth_mode_24g = getLangM("Lang_Info_83");
 wb_sec_mode_24g = getLangM("Lang_Info_84");
}

var wb_auth_mode_5g = (extender_ap_status[5]).toUpperCase();
if(wb_auth_mode_5g == "WPAWPA2")
{
 wb_auth_mode_5g = "WPA/WPA2 mixedmode - PSK"; 
}
else if(wb_auth_mode_5g == "WPA")
{
 wb_auth_mode_5g = "WPA Personal";
}
else if(wb_auth_mode_5g == "WPA2")
{
 wb_auth_mode_5g = "WPA2 Personal";
}

else if(wb_auth_mode_5g == "WPA3")
{       
 wb_auth_mode_5g = "WPA3 Personal";
}               
/*???????*/
else if(wb_auth_mode_5g == "WEP")
{
 wb_auth_mode_5g = getLangM("Lang_Info_83");

 if((wep_key.length == 13) || (wep_key.length == 26))
 {
  wb_sec_mode_5g = "WEP128";
 }
 else if((wep_key.length == 5) || (wep_key.length == 10))
 {
  wb_sec_mode_5g = "WEP64";
 }
}
else if(wb_auth_mode_5g == "OPEN")
{
 wb_auth_mode_5g = getLangM("Lang_Info_83");
 wb_sec_mode_5g = getLangM("Lang_Info_84");
}


var wb_auth_mode_6g = (extender_ap_status[8]).toUpperCase();
if(wb_auth_mode_6g == "WPAWPA2")
{
 wb_auth_mode_6g = "WPA/WPA2 mixedmode - PSK"; 
}
else if(wb_auth_mode_6g == "WPA")
{
  wb_auth_mode_6g = "WPA Personal";
}
else if(wb_auth_mode_6g == "WPA2")
{
  wb_auth_mode_6g = "WPA2 Personal";
}
else if(wb_auth_mode_6g == "WPA3")
{       
  wb_auth_mode_6g = "WPA3 Personal";
  wb_sec_mode_6g = "AES";
}               
else if(wb_auth_mode_6g == "OPEN")
{
 wb_auth_mode_6g = getLangM("Lang_Info_83");
 wb_sec_mode_6g = getLangM("Lang_Info_84");
}
/*???????*/
var wb_channel = "";
var wb_interface = "";
var wb_bw = "";
var wb_interface_mac = "";
if(wb_interface == bridge_2g_ifname)
{
 wb_interface = 2;
}
else if(wb_interface == bridge_5g_ifname)
{
 wb_interface = 5;
}

else if(wb_interface == bridge_6g_ifname)
{
 wb_interface = 6;
}
/*???????*/
else
{
 wb_interface = 0;
}

var wb_repeater = parseInt("1");
var wb_connect_type = "";


/**************************************easymesh******************************/

var slave_status="";
/*
var dump_topology = {'id': 1, 'name': '', 'mac': '74:98:F4:56:67:11', 'ip': '192.168.11.1', 'parent_id': 0, 'conn_type': 'Unknown', 'role': 1, 'phyrate': 0, 'rssi': 0, 'client_cnt': 11},
{'id': 2, 'name': '', 'mac': '74:98:F4:56:8E:B3', 'ip': '192.168.11.14', 'parent_id': 1, 'conn_type': 'wifi6', 'role': 2, 'phyrate': 0, 'rssi': 0, 'client_cnt': 3},
;
*/
var dump_topology = {"topology information":[{"BH Info":[]}]};
var backhaul_ssid_enable = "0";
var backhaul_24g_enable = "1";

addCfg("backhaul_ssid", "ARC_WLAN_BH_ESSID", "Buffalo-BH-0000");
addCfg("slave_backhaul_ssid", "ARC_WLAN_SLAVE_BH_ESSID", "");
var slave_bh_auth_mode = "wpa2wpa3";
var ssid_fh_bh_enable = "";
var slave_bh_security_mode = "";

if(!AOSS_mode || (backhaul_24g_enable == "1" && switch_mode != "wb"))
{
 addCfg("WIFISsid1_backhaul", "ARC_WLAN_BH_ESSID", "Buffalo-BH-0000");
 addCfg("secmod1_backhaul", "ARC_WLAN_BH_SecurityType", "wpa2wpa3");
}

if(slave_bh_auth_mode == "wpa")
{
 slave_bh_auth_mode = "WPA Personal";
 slave_bh_security_mode = "AES";
}
else if(slave_bh_auth_mode == "wpa2")
{
 slave_bh_auth_mode = "WPA2 Personal";
 slave_bh_security_mode = "AES";
}
else if(slave_bh_auth_mode == "wpawpa2")
{
 slave_bh_auth_mode = "WPA/WPA2 Personal";
 slave_bh_security_mode = "TKIP/AES mixed mode";
}
else if(slave_bh_auth_mode == "wpa3")
{
 slave_bh_auth_mode = "WPA3 Personal";
 slave_bh_security_mode = "AES";
}
else if(slave_bh_auth_mode == "wpa2wpa3")
{
 slave_bh_auth_mode = "WPA2/WPA3 Personal";
 slave_bh_security_mode = "AES";
}
else if(slave_bh_auth_mode == "open")
{
 slave_bh_auth_mode = getLangM("Lang_Wifi_1");
 slave_bh_security_mode = getLangM("Lang_Info_81");
}
/*???????*/
