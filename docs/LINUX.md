# TIP on Linux

Status: **works**. One build for every x86-64 distribution with glibc 2.28 or newer (Debian 10, Ubuntu 20.04, RHEL/Alma/Rocky 8, Fedora, openSUSE Leap 15, Arch and the distributions built on them). No arm64.

## Projects

- `src/Tip.Platform.Linux` implements `Tip.Core/Platform/Interfaces.cs`.
- `src/Tip.Desktop.Linux` is the entry program: options, single instance, wiring. `Tip.Core` and `Tip.App` are the same as on Windows.
- `tests/Tip.Tests.Linux` tests the parts that need no system: the neighbour table and desktop entries.

| Interface | Linux version |
|---|---|
| `INeighborResolver` | Reads `/proc/net/arp`. When the address is missing, a UDP packet to port 9 makes the kernel ask by ARP. Flags without `0x2` (incomplete) and MAC `00:00:00:00:00:00` are ignored |
| `IAlertSound` | Writes the WAV to `$XDG_RUNTIME_DIR` and plays it with `pw-play`, `paplay` or `aplay`. Unsupported when none exists |
| `IWinBox` | `WinBox` (version 4 for Linux) in `PATH`, `~/Downloads`, `~/Desktop`, `~/Applications`, `~/.local/bin` |
| `IAutostart` | `~/.config/autostart/tip.desktop` with `--tray`. Inside an AppImage the path is `$APPIMAGE`, because the program runs from a new folder on each start |
| `ITerminalLauncher` | The first of `xdg-terminal-exec`, `x-terminal-emulator`, `ptyxis`, `kgx`, `gnome-terminal`, `konsole`, `xfce4-terminal` and others. The address goes to `sh -c` as an argument, never as text. `traceroute -n`, else `tracepath -n` |
| `IRemoteAccess` | Remmina or FreeRDP; `xdg-open smb://<ip>/` |
| `INmapLocator` | `nmap` in `PATH` |
| `IPrivilegeChecker` | Effective user id is 0 |
| `IMotionPreference` | KDE: `AnimationDurationFactor` in `kdeglobals`; otherwise `gsettings` of GNOME; true when unknown |

Programs that TIP starts get the environment without `LD_LIBRARY_PATH` and `LD_PRELOAD`, so that they load the libraries of the system.

## Entry program

- **Single instance:** a file `TIP-<hash of data folder>.lock`, locked with `flock`, and a Unix socket `.sock` next to it in `$XDG_RUNTIME_DIR` (else a private folder in `/tmp`). The socket takes `show` and `quit`. `--quit` closes every copy of the user.
- **Tray:** Avalonia uses the StatusNotifierItem protocol. At start TIP asks D-Bus whether `org.kde.StatusNotifierWatcher` exists. KDE, Xfce, Cinnamon, MATE and Ubuntu's GNOME have it; plain GNOME (Fedora, Debian) needs the AppIndicator extension. Without it `App.TrayAvailable` is false: the setting "keep running in the tray" is hidden, closing the window ends the program, and `--tray` shows the window.
- **Errors at start:** standard error, `error.log`, and `notify-send` when it exists.
- **Data:** `~/.local/share/TIP` (`$XDG_DATA_HOME/TIP`).
- **`InvariantGlobalization`:** TIP has its own texts, so it does not need the system's ICU, whose version differs between distributions.

## What the system must have

Every desktop distribution has these: glibc 2.28+, libstdc++, fontconfig, libX11, libICE, libSM, libXcursor, libXi, libXrandr, OpenSSL (for the vendor list download). The window uses X11; on Wayland it runs through XWayland. Skia, HarfBuzz, SQLite and .NET are in the package.

Optional: `nmap`, `traceroute`, a terminal, `pw-play`/`paplay`/`aplay`, Remmina or FreeRDP. A command whose program is missing is hidden.

## Permissions

- **Ping:** .NET uses unprivileged ICMP sockets when `net.ipv4.ping_group_range` includes the user's group. systemd sets `0 2147483647`, so this is the case on current Debian, Ubuntu, Fedora, Arch and openSUSE. Otherwise .NET starts the system `ping` for each address, which is slower with many devices.
- **Nmap:** the quick, ports and services profiles work without root. The operating system profile needs root; TIP shows the existing message. TIP itself never runs as root. `setcap` is not possible on an AppImage.

## Packages

`tools/build-linux.sh` makes `release/`:

- `TIP-Linux-<version>-x86_64.AppImage`: one file, no installation, no root. `chmod +x` and start it. FUSE is on every desktop; without it, `--appimage-extract-and-run`.
- `TIP-Linux-<version>-x64.tar.gz`: the same files as a folder; start `TIP/TIP`.
- `TIP-Linux-<version>-amd64.deb` (Debian, Ubuntu, Mint) and `TIP-Linux-<version>-x86_64.pkg.tar.zst` (Arch, CachyOS, Manjaro): the program in `/opt/tip`, the command `tip`, the menu entry and the icon. The `.deb` recommends `nmap` and `traceroute`. Made by nfpm 2.49.2 (fixed hash) from `installer/linux/nfpm.yaml`.
- `SHA256SUMS-Linux.txt`.

The script runs on any x86-64 Linux with the .NET 10 SDK and `curl`. It downloads `appimagetool` 1.9.1 and the type 2 runtime 20251108 with fixed SHA-256 hashes into `obj/appimage-tools`; for a new version change the URL and the hash in the script. Publishing on a new distribution is fine: .NET copies prebuilt libraries and compiles nothing native, so the need stays at glibc 2.28.

Files of the packages are in `installer/linux`: `AppRun` (sets no `LD_LIBRARY_PATH`), `tip.desktop` (AppImage), `tip-installed.desktop` (`.deb` and Arch), `nfpm.yaml`, `tip.png` (the 256 px picture of `tip.ico`). The `.deb` and the Arch package were tested in containers: installed with `apt`/`pacman`, started, closed with `--quit`, removed.

The CI job `linux` runs the three test projects and the script; the release job adds its files to the release.

## Testing on other distributions

```
tools/build-linux.sh
tools/test-linux-distros.sh                      # Ubuntu 20.04/24.04, Debian 12, Fedora, Rocky 8, Arch
tools/test-linux-distros.sh fedora:latest        # one image
```

Each container installs only a virtual X server and the X libraries, starts the AppImage, and checks that the window opens, that no library is missing, that `error.log` stays empty and that `--quit` works. Rocky 8 has glibc 2.28, the oldest that TIP supports. Containers cannot show the tray of GNOME or KDE; that is decided at run time as described above.

## Not done yet

- An `.rpm` and an AUR entry. The AppImage works on Fedora and openSUSE.
- An "add to menu" command for the AppImage. Tools like AppImageLauncher and Gear Lever do it now.
- `pkexec` for the operating system profile of nmap.
- The 500 device measurement of `docs/PLAN.md` on Linux.
