# Security

Report a security problem privately with **Security > Report a vulnerability** on the GitHub page of this repository. Do not open a public issue.

Only the newest version gets fixes.

What TIP does on the network:

- It pings and sends ARP requests to the devices and ranges you choose.
- It downloads the vendor list from `standards-oui.ieee.org` over HTTPS when you ask for it.
- It starts the Nmap you installed, only with fixed options and a checked IP range.

TIP runs without administrator rights, opens no ports and sends no telemetry. The database is not encrypted.
