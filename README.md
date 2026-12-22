# TIP (Toplu IP Ping)

TIP is a tool for Windows and Linux that monitors devices by ping and shows which device a network cable belongs to.

[Azərbaycanca](README.az.md)

![Device list, light theme](docs/images/light-en.png)
![Device list, dark theme](docs/images/dark-en.png)

## What it does

- Pings your devices every 5 seconds and shows who is offline and for how long.
- Shows devices as a list or as tiles: 2 × 2 up to 10 × 10, or all of them on one screen.
- Cable mode pings every second, shows a large alert when you unplug a cable and says the number of devices aloud in Azerbaijani, English, Turkish or Russian. More than 2 devices together are announced as an uplink.
- Draws the topology: which device is connected to which switch, and where a fault probably is.
- Makes a report of the network with the map and all devices, as one HTML file to print or hand over.
- Scans a network that the computer is connected to, with ping and ARP. Shows what the devices are (router, camera, NVR, face recognition terminal, printer and others) when they tell it.
- Reads devices, VLANs and ports from a MikroTik router, and opens WinBox.
- Runs the Nmap you installed, with its options explained in words. Nmap is not included; the installer can download it from nmap.org.
- Selects many devices at once to copy their IP and MAC addresses, set a group, check or delete them.
- Shows the vendor of a MAC address. The lists are downloaded from IEEE and other public sources and are not included.
- Keeps an outage history. Exports the device list, cable map and history to CSV.
- Has backup and restore, light and dark themes, and four languages: Azerbaijani, English, Turkish and Russian.
- Works without an account or a server. There is no telemetry.

## Install

Download the files from [Releases](https://github.com/revanislamov/TIP/releases/latest).

You need Windows 10 (1809 or later) or Windows 11, 64-bit. You do not need to install .NET.

- **Installer:** `TIP-Setup-1.6.0.exe`
- **Portable:** extract `TIP-Portable-1.6.0.zip` and run `TIP.exe`. Download the vendor list in Settings.

The files are not signed, so Windows SmartScreen may show a warning. Compare the file with `SHA256SUMS.txt`:

```powershell
Get-FileHash .\TIP-Setup-1.6.0.exe
```

### Linux

One file for every 64-bit (x86-64) distribution with glibc 2.28 or newer: Ubuntu 20.04+, Debian 10+, Linux Mint, Arch, Manjaro, CachyOS, Fedora, RHEL/Rocky/Alma 8+ and others. You do not need to install .NET.

- **Debian, Ubuntu, Mint:** `sudo apt install ./TIP-Linux-1.6.0-amd64.deb`
- **Arch, CachyOS, Manjaro:** `sudo pacman -U TIP-Linux-1.6.0-x86_64.pkg.tar.zst`
- **AppImage, any distribution, no installation:** `TIP-Linux-1.6.0-x86_64.AppImage`. Make it executable and start it: `chmod +x TIP-Linux-*.AppImage && ./TIP-Linux-*.AppImage`
- **Archive:** extract `TIP-Linux-1.6.0-x64.tar.gz` and run `TIP/TIP`.

Check the file with `sha256sum -c SHA256SUMS-Linux.txt`. For scans install Nmap from your distribution (`sudo apt install nmap`, `sudo pacman -S nmap`, `sudo dnf install nmap`). The tray icon needs a desktop that shows tray icons; plain GNOME needs the AppIndicator extension. Without one, closing the window ends TIP. More in [docs/LINUX.md](docs/LINUX.md).

## Find a cable

1. Add your devices, for example from a scan.
2. Open **Cable** and start cable mode.
3. Unplug the cable. After about 3 seconds an alert shows the device that dropped.
4. Type where the cable is, for example "Port 12". TIP remembers it.

A click on a tile copies the IP, a double click opens the device. With a right click you can write a note, for example "AP on floor 2", or ignore a device that often disconnects: it stays in the list but makes no alert.

![Cable alert](docs/images/cable.png)

To watch from a distance, choose "All on screen" at the top right. The tiles turn red when a device drops.

![Devices as tiles](docs/images/wall.png)

The voice works without the internet. Alerts are spoken in Azerbaijani, English, Turkish or Russian. You can choose the language, a tone or silence in **Settings**.

## Draw the topology

1. Open **Topology**. Routers, switches and access points are at the top, devices without a connection below.
2. Drag a device onto its switch. To connect many, select them with Ctrl or in the device list and choose **Connect to a switch**. The port is optional.
3. For a switch without an IP address, click **New switch** and give it a name.

When several devices behind a switch drop, the map marks the switch and not every device. **More** saves the map as a picture or makes the network report.

![Topology](docs/images/topology.png)

## Scan a network

**Scan only your own network or one you have permission to scan.**

Open **Scan**, choose the network and start. You can also type a range such as `1-254`, `192.0.2.1-254` or `192.0.2.0/24`. A device with a firewall may block ping; on your local network TIP still finds it by ARP.

After that TIP opens the web page of each device and asks what it is by UPnP, multicast DNS, ONVIF, SNMP and the search protocols of Hikvision, Dahua, Ubiquiti and MikroTik. It sends no name or password, except the standard read-only SNMP name "public". A device that hides its model stays without one. Phones often use a private MAC address, which has no vendor.

## MikroTik

Open **Scan > MikroTik** and enter the address, user and password of the router. The router needs the `api` service (port 8728), or `api-ssl` (8729) with a certificate. Without TLS the password crosses the network unencrypted. TIP only reads lists, changes nothing on the router and does not save the password. A user with the `read` and `api` policies is enough.

## Where the data is

Devices, history and settings are in `%LocalAppData%\TIP\tip.db` on Windows, also for the portable version, and in `~/.local/share/TIP/tip.db` on Linux. Use `TIP.exe --data <folder>` for another folder. The uninstaller asks before it deletes this data.

## Build from source

Install the .NET 10 SDK, then:

```powershell
dotnet build Tip.slnx
dotnet test Tip.slnx
dotnet run --project src/Tip.Desktop.Windows   # on Linux: src/Tip.Desktop.Linux
```

`tools\build-release.ps1` creates the installer and ZIP files in `release\`. It also needs Git and Inno Setup 6. On Linux, `tools/build-linux.sh` creates the AppImage and the archive; see [docs/LINUX.md](docs/LINUX.md).

## Licence

MIT, see [LICENSE](LICENSE). Other components are listed in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
