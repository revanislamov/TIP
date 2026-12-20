# Third-party notices

TIP is released under the MIT licence (see `LICENSE`). The installer and the portable ZIP also contain these components:

| Component | Copyright | Licence |
|---|---|---|
| .NET 10 runtime, Microsoft.Data.Sqlite | .NET Foundation and Contributors; Microsoft Corporation | MIT; parts listed in `licenses/dotnet-notices.txt` |
| Avalonia, Avalonia DataGrid, Avalonia Fluent theme | 2013-2026 The AvaloniaUI Project | MIT |
| ANGLE | The ANGLE Project Authors | BSD 3-Clause, `licenses/ANGLE.txt` |
| SkiaSharp and HarfBuzzSharp, with Skia and HarfBuzz | Microsoft Corporation and others | MIT; parts listed in `licenses/SkiaSharp-HarfBuzzSharp-notices.txt` |
| CommunityToolkit.Mvvm | .NET Foundation and Contributors | MIT |
| MicroCom.Runtime | 2021 Nikita Tsukanov | MIT |
| Tmds.DBus.Protocol | Tom Deseyn | MIT |
| SQLitePCLRaw | 2014-2024 SourceGear, LLC | Apache 2.0, `licenses/Apache-2.0.txt` |
| SQLite | none | Public domain |
| Inter font | The Inter Project Authors | SIL Open Font License 1.1, `licenses/Inter-OFL-1.1.txt` |

The installer is made with Inno Setup.

The spoken alerts in `src/Tip.App/Assets/Voice` were made with neural voices of Microsoft (Babek, Ahmet, Christopher, Dmitry) through `edge-tts`. Their terms for redistribution are not clear: check them, or record your own voice with `tools/import-voice.py`, before you publish TIP.

## Not included

- **Nmap and Npcap** are not part of TIP and are not shipped with it. TIP runs the copy of Nmap that the user installed. They have their own licences.
- **The vendor list** is not shipped. It is downloaded to the user's computer from the IEEE Registration Authority, Wireshark, arp-scan and a public GitHub gist. The IEEE pages and the gist do not state redistribution terms, and the Wireshark and arp-scan data is under the GPL.
- **WinBox** is not shipped. TIP opens the copy that the user has, or the download page of MikroTik.

## MIT licence text

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
