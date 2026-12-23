<p align="center">
  <img src="assets/logo/tip.svg" alt="TIP logo" width="120">
</p>

<h1 align="center">TIP</h1>
Monitors devices by ping, shows which device a network cable belongs to, and scans networks. For Windows and Linux.

![Devices](docs/images/devices.png)

## Download

| System | File |
|---|---|
| Windows 10/11 | [TIP-Setup-1.6.0.exe](https://github.com/revanislamov/TIP/releases/download/v1.6.0/TIP-Setup-1.6.0.exe) · [portable ZIP](https://github.com/revanislamov/TIP/releases/download/v1.6.0/TIP-Portable-1.6.0.zip) |
| Ubuntu, Debian, Mint | [TIP-Linux-1.6.0-amd64.deb](https://github.com/revanislamov/TIP/releases/download/v1.6.0/TIP-Linux-1.6.0-amd64.deb) |
| Arch, CachyOS, Manjaro | [TIP-Linux-1.6.0-x86_64.pkg.tar.zst](https://github.com/revanislamov/TIP/releases/download/v1.6.0/TIP-Linux-1.6.0-x86_64.pkg.tar.zst) |
| Any Linux (Fedora and others) | [TIP-Linux-1.6.0-x86_64.AppImage](https://github.com/revanislamov/TIP/releases/download/v1.6.0/TIP-Linux-1.6.0-x86_64.AppImage) |

Linux: `sudo apt install ./TIP-Linux-1.6.0-amd64.deb`, `sudo pacman -U TIP-Linux-1.6.0-x86_64.pkg.tar.zst`, or `chmod +x` the AppImage and start it. 64-bit only. For scans, install `nmap`.

The files are not signed, so Windows SmartScreen may warn. Checksums: [SHA256SUMS.txt](https://github.com/revanislamov/TIP/releases/download/v1.6.0/SHA256SUMS.txt), [SHA256SUMS-Linux.txt](https://github.com/revanislamov/TIP/releases/download/v1.6.0/SHA256SUMS-Linux.txt).

## First start

Open **Settings** and click **Download list** under **Vendor database**. Without it TIP shows no vendor names.

![Settings: download the vendor database](docs/images/settings.png)

## Features

- Pings devices and shows who is offline and for how long
- Cable mode: unplug a cable and TIP shows and speaks which device dropped
- Topology map of switches and devices
- Network scan with ping, ARP and Nmap; reads MikroTik routers
- Four languages, light and dark theme, no account, no telemetry

![Topology](docs/images/topology.png)

## Build

```
dotnet test Tip.slnx
dotnet run --project src/Tip.Desktop.Windows   # Linux: src/Tip.Desktop.Linux
```

## Licence

MIT, see [LICENSE](LICENSE) and [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
