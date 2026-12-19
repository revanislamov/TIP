# Contributing

1. Open an issue first for anything larger than a small fix.
2. Read `CLAUDE.md` for the structure and the rules of the code.
3. Run `dotnet build Tip.slnx` and `dotnet test Tip.slnx`. Warnings are errors.
4. Add or update a test when you change behaviour.
5. Add every new text to both `az.json` and `en.json`. A test checks this.

Use `192.0.2.x` addresses in tests, examples and screenshots. Never post real IP addresses, MAC addresses or device names in an issue.

Do not add Nmap, Npcap or vendor lists to the repository. Their licences do not allow it or do not clearly allow it.
