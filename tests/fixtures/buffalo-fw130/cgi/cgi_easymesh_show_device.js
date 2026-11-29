

var dump_topology = {"topology information":[{'id': 1, 'name': '', 'mac': '74:98:F4:56:67:11', 'ip': '192.168.11.1', 'parent_id': 0, 'conn_type': 'Unknown', 'role': 1, 'phyrate': 0, 'rssi': 0, 'client_cnt': 11},
{'id': 2, 'name': '', 'mac': '74:98:F4:56:8E:B3', 'ip': '192.168.11.14', 'parent_id': 1, 'conn_type': 'wifi6', 'role': 2, 'phyrate': 0, 'rssi': 0, 'client_cnt': 3},
]};
var dump_client = {"topology client":[{'name': '', 'mac': '2C:9F:FB:3A:00:F2', 'ip': '192.168.11.3', 'phyrate': 0, 'rssi': 50, 'type': 'wifi2', 'dev_mac': '74:98:F4:56:67:11'}, 
{'name': '', 'mac': '34:9F:7B:9B:4E:32', 'ip': '192.168.11.9', 'phyrate': 0, 'rssi': 60, 'type': 'wifi2', 'dev_mac': '74:98:F4:56:67:11'}, 
{'name': '', 'mac': '84:F3:EB:0F:BD:6C', 'ip': '192.168.11.2', 'phyrate': 0, 'rssi': 69, 'type': 'wifi2', 'dev_mac': '74:98:F4:56:67:11'}, 
{'name': '', 'mac': 'FC:84:A7:98:55:5E', 'ip': '192.168.11.10', 'phyrate': 0, 'rssi': 49, 'type': 'wifi2', 'dev_mac': '74:98:F4:56:67:11'}, 
{'name': '', 'mac': 'C2:51:82:7B:2F:66', 'ip': '192.168.11.21', 'phyrate': 0, 'rssi': 56, 'type': 'wifi5', 'dev_mac': '74:98:F4:56:67:11'}, 
{'name': '', 'mac': 'D6:04:A6:78:2A:34', 'ip': '192.168.11.11', 'phyrate': 0, 'rssi': 55, 'type': 'wifi5', 'dev_mac': '74:98:F4:56:67:11'}, 
{'name': '', 'mac': 'AC:82:47:35:99:B4', 'ip': '192.168.11.6', 'phyrate': 0, 'rssi': 56, 'type': 'wifi5', 'dev_mac': '74:98:F4:56:67:11'}, 
{'name': '', 'mac': '36:86:63:23:E4:DF', 'ip': '192.168.11.22', 'phyrate': 0, 'rssi': 48, 'type': 'wifi5', 'dev_mac': '74:98:F4:56:67:11'}, 
{'name': '', 'mac': '8E:AE:2E:28:53:AE', 'ip': '192.168.11.15', 'phyrate': 0, 'rssi': 59, 'type': 'wifi5', 'dev_mac': '74:98:F4:56:67:11'}, 
{'name': '', 'mac': 'C8:D0:83:E6:2A:62', 'ip': '192.168.11.20', 'phyrate': 0, 'rssi': 0, 'type': 'eth100', 'dev_mac': '74:98:F4:56:67:11'}, 
{'name': '', 'mac': 'B8:52:E0:73:E9:E7', 'ip': '192.168.11.19', 'phyrate': 0, 'rssi': 0, 'type': 'eth100', 'dev_mac': '74:98:F4:56:67:11'}, 
{'name': '', 'mac': 'D8:6C:63:C1:4E:B9', 'ip': '192.168.11.4', 'phyrate': 0, 'rssi': 0, 'type': 'wifi2', 'dev_mac': '74:98:F4:56:8E:B3'}, 
{'name': '', 'mac': 'B0:2A:43:48:CE:10', 'ip': '192.168.11.5', 'phyrate': 0, 'rssi': 0, 'type': 'wifi2', 'dev_mac': '74:98:F4:56:8E:B3'}, 
{'name': '', 'mac': 'B0:22:7A:2B:37:1C', 'ip': '192.168.11.16', 'phyrate': 0, 'rssi': 0, 'type': 'eth100', 'dev_mac': '74:98:F4:56:8E:B3'}, 
]};
var getdevlist = [[0,"device-01","192.168.11.6","AC:82:47:35:99:B4","","23.4Kbps","648.4Kbps","unknown",true,true,false,false,false,true,-2,0,-1,false,0,0],
[1,"AP000000000000","192.168.11.14","74:98:F4:56:8E:B3","74:98:F4:1E:5A:7A","0bps","0bps","unknown",false,false,false,false,false,true,-2,0,-1,false,0,0],
[2,"Unknown","192.168.11.3","2C:9F:FB:3A:00:F2","","0bps","0bps","unknown",false,true,false,false,false,true,-2,0,-1,false,0,0],
[3,"Unknown","192.168.11.10","FC:84:A7:98:55:5E","","0bps","0bps","unknown",false,true,false,false,false,true,-2,0,-1,false,0,0],
[4,"device-02","192.168.11.4","D8:6C:63:C1:4E:B9","","0bps","0bps","unknown",false,false,false,false,false,true,-2,0,-1,false,0,0],
[5,"device-03","192.168.11.2","84:F3:EB:0F:BD:6C","","0bps","0bps","unknown",false,true,false,false,false,true,-2,0,-1,false,0,0],
[6,"device-02","192.168.11.5","B0:2A:43:48:CE:10","","0bps","0bps","unknown",false,false,false,false,false,true,-2,0,-1,false,0,0],
[7,"device-04","192.168.11.9","34:9F:7B:9B:4E:32","","0bps","0bps","unknown",false,true,false,false,false,true,-2,0,-1,false,0,0],
[8,"device-05","192.168.11.15","8E:AE:2E:28:53:AE","","0bps","0bps","unknown",false,true,false,false,false,true,-2,0,-1,false,0,0],
[9,"device-06","192.168.11.18","CE:8C:25:1E:20:29","","0bps","0bps","unknown",false,true,false,false,false,false,-2,0,-1,false,0,0],
[10,"device-07","192.168.11.12","BC:07:1D:64:20:D7","","0bps","0bps","unknown",false,false,false,false,false,false,-2,0,-1,false,0,0],
[11,"device-08","192.168.11.11","D6:04:A6:78:2A:34","","0bps","0bps","unknown",false,true,false,false,false,true,-2,0,-1,false,0,0],
[12,"device-09","192.168.11.13","6C:05:D3:51:93:14","","0bps","0bps","unknown",false,true,false,false,false,false,-2,0,-1,false,0,0],
[13,"device-07","192.168.11.16","B0:22:7A:2B:37:1C","","0bps","0bps","unknown",false,false,false,false,false,true,-2,0,-1,false,0,0],
[14,"device-09","192.168.11.17","68:1D:EF:F8:59:28","","0bps","0bps","unknown",false,false,false,false,false,false,-2,0,-1,false,0,0],
[15,"device-10","192.168.11.19","B8:52:E0:73:E9:E7","","0bps","0bps","unknown",false,false,false,false,false,true,-2,0,-1,false,0,0],
[16,"device-11","192.168.11.20","C8:D0:83:E6:2A:62","","0bps","0bps","unknown",false,false,false,false,false,true,-2,0,-1,false,0,0],
[17,"device-12","192.168.11.21","C2:51:82:7B:2F:66","","0bps","0bps","unknown",false,true,false,false,false,true,-2,0,-1,false,0,0],
[18,"device-13","192.168.11.22","36:86:63:23:E4:DF","","0bps","0bps","unknown",false,true,false,false,false,true,-2,0,-1,false,0,0]];
var getmodelname = [,["74:98:F4:56:8E:B3", "WNR-5400XE6P"]];
var switchmode="router";
var brmethod = "dhcp";

if(switchmode == "router" || switchmode == "auto")
{
 var curr_lan_ip_addr = "192.168.11.1";
}
else
{
 if(brmethod == "static")
 {
  var curr_lan_ip_addr = "192.168.11.100";
 }
 else
 {
  var curr_lan_ip_addr = "";
 }
}
/*???????*/
