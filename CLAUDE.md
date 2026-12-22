# TIP

Tool for Windows and Linux that monitors devices by ping, finds cables by unplugging them and scans networks. .NET 10, Avalonia 12, SQLite. Linux: x86-64 only, one AppImage for every distribution with glibc 2.28+, see `docs/LINUX.md`.

## Commands

```
dotnet build Tip.slnx                         # warnings are errors
dotnet test Tip.slnx                          # on Linux: tests/Tip.Tests, tests/Tip.Tests.App and tests/Tip.Tests.Linux only
dotnet run --project src/Tip.Desktop.Windows -- --data <temp folder>   # does not touch the user's data
tools\build-release.ps1                       # release\: setup, portable ZIP, source ZIP, SHA256SUMS
tools\make-source-zip.ps1 -Verify             # source ZIP from Git, then build and test it in an empty folder
dotnet run --project src/Tip.Desktop.Linux -- --data <temp folder>     # Linux
tools/build-linux.sh                          # Linux release/: AppImage, tar.gz, .deb, Arch package, SHA256SUMS-Linux.txt
tools/test-linux-distros.sh                   # starts the AppImage in Docker containers of 6 distributions
```

Run the scripts with `powershell -ExecutionPolicy Bypass -File <script>`. Set `TIP_SHOTS=<folder>` when running `tests/Tip.Tests.App` to save a picture of every screen. Look at the pictures after each UI change; the layout must hold at 100, 125 and 150 % in both themes and in all languages.

`TIP.exe` options: `--data <folder>`, `--tray` (start hidden), `--quit` (close every running copy of the same exe, used by the installer), `--update-vendors <file>` (download the vendor list and exit).

## Structure

Dependencies point inward: `Tip.Desktop.Windows|Linux` → `Tip.App`, `Tip.Platform.Windows|Linux` → `Tip.Core`.

| Path | Content |
|---|---|
| `src/Tip.Core` | Logic without UI or operating system calls. `Platform/Interfaces.cs` lists everything that a platform must provide |
| `src/Tip.App` | Views, view models, `Styles/Tokens.axaml` (all colours and fonts), `Strings/*.json` (all texts) |
| `src/Tip.Platform.Windows` | Implementations of the interfaces |
| `src/Tip.Desktop.Windows` | `Program.cs`: options, single instance, wiring by hand (no DI container) |
| `src/Tip.Platform.Linux`, `src/Tip.Desktop.Linux` | The same for Linux. Single instance by a locked file and a Unix socket; tray only when D-Bus has a StatusNotifierWatcher |
| `tests/Tip.Tests` | Core tests, any platform |
| `tests/Tip.Tests.App` | Headless UI tests, any platform |
| `tests/Tip.Tests.Windows` | Real ping, ARP and nmap, only to this computer |
| `tests/Tip.Tests.Linux` | Linux platform code that needs no system |
| `installer/linux` | AppImage files and `nfpm.yaml` for the `.deb` and the Arch package |
| `installer/tip.iss` | Inno Setup script. Azerbaijani texts are in this file because Inno Setup has no Azerbaijani translation |

## How it works

- `MonitorService` pings from a background loop and collects changes. The UI takes them with `TakeUpdates()` four times a second, so the number of pings does not load the UI thread.
- A device is offline after 2 missed pings in a row. The outage starts at the first miss.
- `CableWatcher` joins drops within 2 seconds into one alert (a switch). A device that comes back and drops again within 15 seconds reuses its card.
- `Device.Ignored` keeps a device out of `CableWatcher`, so it makes no alert or sound; `DeviceRow.IsAlarm` decides about red. Its outages still go to the history.
- When the computer's own cable or Wi-Fi is cut, devices are not marked offline, including devices behind a router (`ILocalNetwork.HasGateway`). Pings that were in flight during sleep are ignored.
- Spoken alerts are recordings in `src/Tip.App/Assets/Voice/<az|en|tr|ru>` (names: `Announcer.Recordings`; WAV, PCM 16 bit, one channel, 24000 Hz). `Announcer.Sentence` chooses them by the grammar of the language and `Wave.Join` puts them together, so a platform only plays a WAV. When one is missing, a tone is played. `tools/import-voice.py` holds the words and cuts one long recording into the files.
- `DeviceIdentifier` collects evidence from a device; `Discovery` holds the search protocols of the makers (SADP, Dahua, Ubiquiti, MNDP, ONVIF) and SNMP; `Models` recognises product codes; `Fingerprint` decides. Only `DeviceIdentifier` has network code.
- `Brand.Short` turns legal names into brands. The vendor file keeps the legal names: UTF-8 text, `PREFIX<tab>company`, prefix of 6, 7 or 9 hex digits, `#` for comments.
- `Device.Parent` is the node that a cable goes to: the id of a device, or the negative id of a `Hub` (a switch without an IP address). `NetworkMap` is the tree (loops count as no cable), `MapLayout` places it, `MapCanvas` draws it. A backup names the parents by IP address or `hub:<name>`.
- Page order (`MainViewModel.PageIndex`): devices, scan, cable, topology, history, settings.
- A group is the text in `Device.Group`; the setting `groups` keeps the empty ones.
- `SiteReport` writes the HTML report. It encodes every text and loads nothing.
- In `Models`, a rule with `false` at the end matches only when the maker is known, because its code is short.
- `WindowPlacement` keeps the window inside the free part of the screen and remembers it in the setting `window`.
- On Linux, programs that TIP starts get no `LD_LIBRARY_PATH`, the AppImage's `AppRun` sets none, and the autostart path is `$APPIMAGE`. `InvariantGlobalization` removes the need for ICU.
- The release is trimmed (`PublishTrimmed`, mode partial). JSON goes through source-generated contexts. Test the published program, not only the Debug build.
- The installer downloads Nmap with a fixed hash; for a new version change `NmapFile` and `NmapHash` in `installer/tip.iss`.
- `RouterOsClient` only sends `/login` and `.../print`, so TIP cannot change a MikroTik router. `RouterReader.Join` joins its tables by MAC address. The password is never stored.
- `NmapCatalog` lists every nmap option by id. The texts are `Nmap.<id>` and `Nmap.<id>.Hint` in all languages. Scripts of the categories brute, dos and exploit are excluded.
- `FitPanel` sets the size and the font of the device tiles.
- `NetworkScanner` sends ARP **before** ping. The other order loses MAC addresses: on a real network it returned 3 of 6, while ARP first returned 6 of 6 in each run.
- The database is one SQLite file with a schema version. It is copied before a migration. Data from a newer version is refused, not changed.

## Rules

- `Tip.Core` and `Tip.App` contain no Windows API, registry access, `.exe` names or `C:\` paths. A command that a platform does not support is hidden.
- Do not wrap collection changes in `View.DeferRefresh()`. It crashed bulk add, import and delete.
- Green and red mean status only, and status is also shown by shape or text. Colours come from tokens. The palette is `#0118D8`, `#1B56FD`, `#E9DFC3` and `#FFF8F8`; text needs a contrast of 4.5.
- Every text is in `az.json`, `en.json`, `tr.json` and `ru.json`. Azerbaijani is the default. Technical terms (switch, port, uplink, online) stay in English.
- Nmap: arguments only through `ProcessStartInfo.ArgumentList`, from a parsed `IpRange`; output only as XML from `-oX -`.
- Never add Nmap, Npcap or vendor lists to Git or a release. The vendor list is downloaded on the user's computer, because the IEEE pages state no redistribution terms and the Wireshark list is GPL. `data/` is ignored.
- Examples, tests and screenshots use `192.0.2.x`. No real addresses, names or tokens anywhere in Git.
- No telemetry. Ask the owner before pushing or releasing.

More: `docs/PLAN.md` (decisions and licence findings), `docs/LINUX.md`, `docs/ROADMAP.md`, `docs/agy-log.md`.
