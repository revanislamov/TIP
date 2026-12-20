# Moving TIP to Linux

Status: **not started**. `Tip.Core`, `Tip.App` and their tests target `net10.0` and contain no Windows code, but they have not been built on Linux yet.

## What to write

Two projects. Nothing in `Tip.Core` or `Tip.App` should need to change.

**`src/Tip.Platform.Linux`** (`net10.0`) implements `Tip.Core/Platform/Interfaces.cs`:

| Interface | Windows version | Linux version |
|---|---|---|
| `INeighborResolver` | `SendARP` | Read `/proc/net/arp` after a ping or a UDP packet to the address; ignore flags `0x0` and MAC `00:00:00:00:00:00`. A device that blocks ping still fills the table |
| `IAlertSound` | `PlaySound` with the WAV that the shared code makes | Write the WAV to a temporary file and play it with `pw-play`, `paplay` or `aplay`. `IsSupported` is false when none exists |
| `ISpeech` (optional) | `System.Speech`, English only | `spd-say -l en`, or leave it out: a tone is played. Azerbaijani needs nothing, it is a WAV |
| `IWinBox` (optional) | `WinBox.exe` | `WinBox` for Linux, or leave it out |
| `IAutostart` | `HKCU\...\Run` | `~/.config/autostart/tip.desktop` with `Exec=<path> --tray` |
| `ITerminalLauncher` | `cmd /k ping -t`, `tracert` | `xdg-terminal-exec`, then `x-terminal-emulator`, `gnome-terminal`, `konsole`; run `ping <ip>` and `traceroute -n <ip>` |
| `IRemoteAccess` | `mstsc`, `explorer \\ip` | `xfreerdp /v:<ip>` or Remmina; `xdg-open smb://<ip>`. Report unsupported when the program is missing |
| `INmapLocator` | Registry and Program Files | Search `PATH` for `nmap` |
| `IPrivilegeChecker` | Administrator role | Effective user id is 0 |
| `IMotionPreference` | `SPI_GETCLIENTAREAANIMATION` | `gsettings get org.gnome.desktop.interface enable-animations`; true when unknown |

**`src/Tip.Desktop.Linux`** (`net10.0`, `linux-x64`) is a copy of `Tip.Desktop.Windows/Program.cs` with the Linux classes and two changes:

- Named `EventWaitHandle` objects do not work on Linux. Use a lock file and a Unix socket in `$XDG_RUNTIME_DIR` for single instance, "show" and `--quit`.
- Replace `MessageBoxW` with a message on standard error.

Data goes to `~/.local/share/TIP`, because the code uses `SpecialFolder.LocalApplicationData`.

## Permissions

- **Ping:** .NET uses unprivileged ICMP sockets when `net.ipv4.ping_group_range` includes the user's group, which is the default on current Ubuntu. Otherwise it runs the system `ping`, which is slower with many devices. Measure 500 devices; if needed, set `cap_net_raw` on the program.
- **Nmap:** the quick, ports and services profiles work without root. The operating system profile needs root. Do not run the whole app as root; keep the current message or start only nmap through `pkexec`.

## Tray

Avalonia uses the StatusNotifierItem protocol. KDE shows it. GNOME needs the AppIndicator extension, which Ubuntu includes. Without a tray the user cannot bring a hidden window back, so "keep running when the window is closed" must be off by default there.

## Packages

- **`.deb`** for Ubuntu and Debian: `/opt/tip`, a `.desktop` file, icons in `/usr/share/icons/hicolor`, `Recommends: nmap`. Build with `dotnet publish -r linux-x64 --self-contained` and `dpkg-deb`.
- **AppImage** as the version without installation.

## Steps

1. Extract the source ZIP or clone, install the .NET 10 SDK, run `dotnet test tests/Tip.Tests` and `dotnet test tests/Tip.Tests.App`. Fix anything that fails before adding code.
2. Create `Tip.Platform.Linux` and write `INeighborResolver` first, with a test that parses a sample of `/proc/net/arp`.
3. Create `Tip.Desktop.Linux`, start the app with `--data /tmp/tip` and check scanning against `nmap -sn`.
4. Write the other interfaces. Check that unsupported commands are hidden.
5. Check the tray on GNOME and KDE, fonts (Inter is the fallback) and 100, 125 and 150 % scaling.
6. Repeat the 500 device measurement from `docs/PLAN.md`.
7. Package as `.deb` and AppImage, then add a Linux release job to `.github/workflows/build.yml`.
