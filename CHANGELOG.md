# Changelog

## Unreleased

- Linux version: a `.deb` for Debian, Ubuntu and Mint, a package for Arch, CachyOS and Manjaro, and an AppImage and a tar.gz for every x86-64 distribution with glibc 2.28 or newer, tested on Ubuntu 20.04 and 24.04, Debian 12, Fedora, Rocky Linux 8 and Arch
- On a desktop without tray icons, closing the window ends TIP, and the tray setting is hidden

## 1.5.0

- Topology: a map that shows which device is connected to which switch. Drag devices onto a switch, or connect many at once. A switch without an IP address can be added by name
- The map and the alert name the switch behind which a fault probably is
- Network report: one HTML file with the map and all devices, to print or to hand over
- Make, rename and delete groups
- The app and the installer also in Turkish and Russian, with Turkish spoken alerts. Technical terms stay in English
- Cable page: a double click on a tile opens the device, and the list of recent disconnections can be made smaller or hidden
- Recognises face recognition terminals, intercoms, DVRs, UPS units and alarm panels. A Hikvision DS-K1T341 is no longer shown as access control, and a DVR no longer as an NVR
- The kind of a device can be set by hand
- New colours, icons and logo
- The database is upgraded to version 4; a copy of the old file stays next to it as `tip.db.v3.bak`

## 1.4.0

- Ignore a device in cable mode: no alert, no sound and no red tile. The tile shows that it is ignored, and the history goes on. Right click on a tile, or use the button on the alert
- Write the cable location and a note with a right click; the tile and the alert show them
- Click to copy: a tile in cable mode, the addresses in the side panel and on alerts
- Fixed: deleting a device from a finished alert could announce its return again
- The database is upgraded to version 3; a copy of the old file stays next to it as `tip.db.v2.bak`

## 1.3.0

- Spoken alerts in Azerbaijani, English and Russian from recordings with a natural voice. They sound the same on every computer and need no voice of Windows

## 1.2.0

- Short vendor names: "Hikvision" instead of "Hangzhou Hikvision Digital Technology Co.,Ltd."
- Device names such as "Hikvision DS-7608NI-K2 (NVR)"; without a model "Hikvision camera". New kinds: NVR, firewall and access control
- Finds more models: the search protocols of Hikvision, Dahua, Ubiquiti and MikroTik, ONVIF, SNMP and open ports
- Azerbaijani alerts are put together from recordings instead of a Turkish or Russian voice. Until the recordings are added a tone is played
- Fixed: on a small screen or with 150 % scaling the window was larger than the screen, so its title bar and buttons were cut off
- The window remembers its size, its place and whether it was maximized, also after the tray
- The installer can download Nmap from nmap.org and open its setup
- About half the size, and the first start after an installation takes seconds instead of half a minute

## 1.1.0

- Device tiles from 2 × 2 to 10 × 10 and a layout that shows all devices on one screen, also in cable mode
- Spoken alerts in Azerbaijani and English with the number of devices; more than 2 together are an uplink
- Check boxes in the lists: copy IP and MAC addresses, set a group, check with Nmap, delete, add
- Choice of the connected network for both scans
- Nmap: 13 profiles and 13 scan methods, with ports, discovery, speed, extra checks and scripts explained in words; results show scripts and the route
- MikroTik: devices, VLANs and ports over the RouterOS API (read only), and a button for WinBox
- Device type and model from the web page, UPnP and multicast DNS
- Vendor list also uses Wireshark and an older public list to fill gaps in the IEEE data
- Fixed: SYN, UDP and operating system scans asked for administrator rights even when Npcap does not need them
- The database is upgraded to version 2; a copy of the old file stays next to it as `tip.db.v1.bak`

## 1.0.0

First version.

- Device monitoring by ping, with the last 30 results and outage history
- Cable mode with alerts, switch detection and cable locations
- Network scan with ping, ARP and host names
- Nmap profiles: quick, ports, services, operating system
- Vendor names from the IEEE lists
- CSV import and export, backup and restore
- Light and dark themes, Azerbaijani and English
- Installer, portable ZIP and source ZIP
