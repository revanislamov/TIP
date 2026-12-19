# TIP (Toplu IP Ping)

TIP is a Windows tool that monitors devices by ping and shows which device a network cable belongs to.

[Azərbaycanca](README.az.md)

![Device list, light theme](docs/images/light-en.png)
![Device list, dark theme](docs/images/dark-en.png)

## What it does

- Pings your devices every 5 seconds and shows who is offline and for how long.
- Cable mode pings every second and shows a large alert when you unplug a cable.
- Shows several devices that drop within 2 seconds as one probable switch.
- Scans an IP range with ping and ARP and adds the devices it finds.
- Runs the Nmap you installed to show open ports and services. Nmap is not included.
- Shows the vendor of a MAC address. The list is downloaded from IEEE and is not included.
- Keeps an outage history. Exports the device list, cable map and history to CSV.
- Has backup and restore, light and dark themes, Azerbaijani and English.
- Works without an account or a server. There is no telemetry.

## Install

You need Windows 10 (1809 or later) or Windows 11, 64-bit. You do not need to install .NET.

- **Installer:** `TIP-Setup-1.0.0.exe`
- **Portable:** extract `TIP-Portable-1.0.0.zip` and run `TIP.exe`. Download the vendor list in Settings.

The files are not signed, so Windows SmartScreen may show a warning. Compare the file with `SHA256SUMS.txt`:

```powershell
Get-FileHash .\TIP-Setup-1.0.0.exe
```

## Find a cable

1. Add your devices, for example from a scan.
2. Open **Cable** and start cable mode.
3. Unplug the cable. After about 3 seconds an alert shows the device that dropped.
4. Type where the cable is, for example "Port 12". TIP remembers it.

![Cable alert](docs/images/cable.png)

## Scan a network

**Scan only your own network or one you have permission to scan.**

Open **Scan** and type a range such as `1-254`, `192.0.2.1-254` or `192.0.2.0/24`. A device with a firewall may block ping; on your local network TIP still finds it by ARP.

## Where the data is

Devices, history and settings are in `%LocalAppData%\TIP\tip.db`, also for the portable version. Use `TIP.exe --data <folder>` for another folder. The uninstaller asks before it deletes this data.

## Build from source

Install the .NET 10 SDK, then:

```powershell
dotnet build Tip.slnx
dotnet test Tip.slnx
dotnet run --project src/Tip.Desktop.Windows
```

`tools\build-release.ps1` creates the installer and ZIP files in `release\`. It also needs Git and Inno Setup 6. The shared code is ready for Linux, but there is no Linux version yet; see [docs/LINUX.md](docs/LINUX.md).

## Licence

MIT, see [LICENSE](LICENSE). Other components are listed in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
