# TIP

Cihazları ping ilə izləyir, şəbəkə kabelinin hansı cihaza getdiyini göstərir və şəbəkəni skan edir. Windows və Linux üçün.

[English](README.md)

![Cihazlar](docs/images/devices.png)

## Yükləmək

| Sistem | Fayl |
|---|---|
| Windows 10/11 | [TIP-Setup-1.6.0.exe](https://github.com/revanislamov/TIP/releases/download/v1.6.0/TIP-Setup-1.6.0.exe) · [quraşdırmasız ZIP](https://github.com/revanislamov/TIP/releases/download/v1.6.0/TIP-Portable-1.6.0.zip) |
| Ubuntu, Debian, Mint | [TIP-Linux-1.6.0-amd64.deb](https://github.com/revanislamov/TIP/releases/download/v1.6.0/TIP-Linux-1.6.0-amd64.deb) |
| Arch, CachyOS, Manjaro | [TIP-Linux-1.6.0-x86_64.pkg.tar.zst](https://github.com/revanislamov/TIP/releases/download/v1.6.0/TIP-Linux-1.6.0-x86_64.pkg.tar.zst) |
| İstənilən Linux (Fedora və başqaları) | [TIP-Linux-1.6.0-x86_64.AppImage](https://github.com/revanislamov/TIP/releases/download/v1.6.0/TIP-Linux-1.6.0-x86_64.AppImage) |

Linux: `sudo apt install ./TIP-Linux-1.6.0-amd64.deb`, `sudo pacman -U TIP-Linux-1.6.0-x86_64.pkg.tar.zst` və ya AppImage-ə `chmod +x` verib açın. Yalnız 64 bit. Skan üçün `nmap` quraşdırın.

Fayllar imzalanmayıb, ona görə Windows SmartScreen xəbərdarlıq edə bilər. Yoxlama: [SHA256SUMS.txt](https://github.com/revanislamov/TIP/releases/download/v1.6.0/SHA256SUMS.txt), [SHA256SUMS-Linux.txt](https://github.com/revanislamov/TIP/releases/download/v1.6.0/SHA256SUMS-Linux.txt).

## İmkanlar

- Cihazları ping edir, kimin nə qədər offline olduğunu göstərir
- Kabel rejimi: kabeli çıxarın, TIP hansı cihazın düşdüyünü göstərir və səslə deyir
- Switch və cihazların topologiya xəritəsi
- Ping, ARP və Nmap ilə skan; MikroTik routerləri oxuyur
- Dörd dil, açıq və tünd tema, hesab yoxdur, telemetriya yoxdur

![Kabel xəbərdarlığı](docs/images/cable.png)

![Topologiya](docs/images/topology.png)

## Yığmaq

```
dotnet test Tip.slnx
dotnet run --project src/Tip.Desktop.Windows   # Linux: src/Tip.Desktop.Linux
```

## Lisenziya

MIT, bax: [LICENSE](LICENSE) və [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
