# agy requests

All requests used Gemini Neon through `.claude/skills/agy/ask-agy.ps1`. No real addresses, names or keys were sent.

| Date | Purpose | Result |
|---|---|---|
| 2026-12-19 | Check that the wrapper answers (PONG, quoting, SVG output, timeout) | Worked; the timeout returned exit code 3 |
| 2026-12-19 | Three logo options | First parallel requests timed out; repeated one by one. Option A (network plug) is used, with a red variant for alerts |
| 2026-12-19 | Interface icons, in two halves | Timed out in parallel, worked one by one. Rendered and checked, then used in `Icons.axaml` |
| 2026-12-19 | README draft | Used as the base; added checksum, data and Linux details by hand |
| 2026-12-19 | Independent code review of monitoring and nmap code | First request: no answer within 280 seconds. Shorter request: 4 findings, all confirmed in the code and fixed |
| 2026-12-19 | Search for wider MAC address lists | First request timed out at 280 seconds, the second one worked. Every suggested source was checked; Wireshark is used |
| 2026-12-19 | Create spoken Azerbaijani clips | Not possible: agy has no text-to-speech tool. The Windows voices are used |
| 2026-12-19 | Check the Russian spelling of the spoken Azerbaijani text | Two requests, no answer within 240 and 100 seconds. The spelling is not checked by a second opinion |
| 2026-12-20 | Product codes of access control, face recognition, intercoms, recorders and UPS | Used in `Models.cs`. Short codes count only when the maker is known |
| 2026-12-20 | Turkish and Russian texts of the app and the installer | Two requests and one for the new texts. Every key and placeholder was compared with the English file |
| 2026-12-20 | Advice on topology, groups, extra features and colours | Used: drag and drop, collapsing, fault at the switch, report. Not used: undo, minimap and a TCP port check (see the roadmap) |
| 2026-12-20 | Interface and device icons | 36 at once gave no answer in 540 seconds; small requests worked. Rendered and checked |
| 2026-12-20 | Three new logos | Idea B (network nodes as the letter T) was too thin at 16 pixels, so it was redrawn by hand. All three are in `assets/logo/options` |
