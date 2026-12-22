# TIP (Toplu IP Ping)

TIP cihazları ping ilə izləyən və şəbəkə kabelinin hansı cihaza getdiyini göstərən Windows və Linux proqramıdır.

[English](README.md)

![Cihaz siyahısı, açıq tema](docs/images/light.png)
![Cihaz siyahısı, tünd tema](docs/images/dark.png)

## Nə edir

- Cihazları hər 5 saniyədən bir yoxlayır, kimin nə vaxtdan offline olduğunu göstərir.
- Cihazları siyahı və ya plitə kimi göstərir: 2 × 2-dən 10 × 10-a qədər, ya da hamısı bir ekranda.
- Kabel rejimində hər saniyə yoxlayır, kabel çıxarılanda böyük xəbərdarlıq göstərir və cihaz sayını Azərbaycan, ingilis, türk və ya rus dilində səslə deyir. 2-dən çox cihaz birlikdə ayrılsa, uplink kimi elan edir.
- Topologiyanı çəkir: hansı cihaz hansı switch-dədir və nasazlıq çox güman haradadır.
- Xəritə və bütün cihazlarla şəbəkə hesabatı hazırlayır: çap etmək və ya müştəriyə vermək üçün bir HTML faylı.
- Qoşulduğunuz şəbəkəni ping və ARP ilə skan edir. Cihaz özü bildirirsə, onun nə olduğunu göstərir: router, kamera, NVR, üz tanıma terminalı, printer və s.
- MikroTik routerdən cihazları, VLAN-ları və portları oxuyur, WinBox-u açır.
- Kompüterinizdəki Nmap-ı işlədir, seçimləri sözlə izah olunur. Nmap proqramın içində gəlmir, quraşdırıcı onu nmap.org saytından yükləyə bilər.
- Bir neçə cihazı birlikdə seçib IP və MAC-larını kopyalamaq, qrupa salmaq, yoxlamaq və silmək olur.
- MAC ünvanının istehsalçısını göstərir. Siyahılar IEEE-dən və başqa açıq mənbələrdən yüklənir, proqramın içində gəlmir.
- Ayrılma tarixçəsini saxlayır. Cihaz siyahısını, kabel xəritəsini və tarixçəni CSV-yə ixrac edir.
- Ehtiyat nüsxə, açıq və tünd tema, dörd dil var: Azərbaycan, ingilis, türk və rus.
- Hesab və server lazım deyil. Heç bir məlumat göndərilmir.

## Quraşdırma

Faylları [Releases](https://github.com/revanislamov/TIP/releases/latest) səhifəsindən yükləyin.

64 bitlik Windows 10 (1809 və sonrası) və ya Windows 11 lazımdır. .NET quraşdırmaq lazım deyil.

- **Quraşdırıcı:** `TIP-Setup-1.6.0.exe`
- **Quraşdırmasız:** `TIP-Portable-1.6.0.zip` faylını açın və `TIP.exe`-ni işə salın. İstehsalçı bazasını Ayarlardan yükləyin.

Fayllar rəqəmsal imzalanmayıb, ona görə Windows SmartScreen xəbərdarlıq göstərə bilər. Faylı `SHA256SUMS.txt` ilə tutuşdurun:

```powershell
Get-FileHash .\TIP-Setup-1.6.0.exe
```

### Linux

glibc 2.28 və daha yeni olan bütün 64 bitlik (x86-64) distrolar üçün bir fayl: Ubuntu 20.04+, Debian 10+, Linux Mint, Arch, Manjaro, CachyOS, Fedora, RHEL/Rocky/Alma 8+ və başqaları. .NET quraşdırmaq lazım deyil.

- **Debian, Ubuntu, Mint:** `sudo apt install ./TIP-Linux-1.6.0-amd64.deb`
- **Arch, CachyOS, Manjaro:** `sudo pacman -U TIP-Linux-1.6.0-x86_64.pkg.tar.zst`
- **AppImage, istənilən distro, quraşdırmadan:** `TIP-Linux-1.6.0-x86_64.AppImage`. İcra icazəsi verin və işə salın: `chmod +x TIP-Linux-*.AppImage && ./TIP-Linux-*.AppImage`
- **Arxiv:** `TIP-Linux-1.6.0-x64.tar.gz` faylını açın və `TIP/TIP`-ni işə salın.

Faylı yoxlayın: `sha256sum -c SHA256SUMS-Linux.txt`. Skan üçün Nmap-ı distronuzdan quraşdırın (`sudo apt install nmap`, `sudo pacman -S nmap`, `sudo dnf install nmap`). Tray ikonu üçün masaüstü tray ikonlarını göstərməlidir; təmiz GNOME-a AppIndicator əlavəsi lazımdır. Tray olmayanda pəncərəni bağlamaq TIP-i bağlayır. Ətraflı: [docs/LINUX.md](docs/LINUX.md).

## Kabeli tapmaq

1. Cihazları əlavə edin, məsələn, skandan.
2. **Kabel** bölməsini açın və kabel rejimini başladın.
3. Kabeli çıxarın. Təxminən 3 saniyəyə ayrılan cihaz ekranda görünəcək.
4. Kabelin yerini yazın, məsələn, "Port 12". TIP onu yadda saxlayır.

Plitəyə klik IP-ni kopyalayır, iki dəfə klik cihazı açır. Sağ kliklə qeyd yaza bilərsiniz, məsələn, "2-ci mərtəbədəki AP", və ya tez-tez ayrılan cihazı ignor edə bilərsiniz: siyahıda qalır, amma xəbərdarlıq vermir.

![Kabel xəbərdarlığı](docs/images/cable-az.png)

Uzaqdan baxmaq üçün sağ yuxarıda "Hamısı ekranda" seçin. Ayrılan cihazın plitəsi qırmızı olur.

![Cihazlar plitə kimi](docs/images/wall-az.png)

Səs üçün internet lazım deyil. Xəbərdarlıq azərbaycanca, ingiliscə, türkcə və ya rusca səslənir. **Ayarlar** bölməsində dili, siqnalı və ya səssiz rejimi seçə bilərsiniz.

## Topologiyanı çəkmək

1. **Topologiya** bölməsini açın. Router, switch və access point-lər yuxarıda, bağlanmamış cihazlar aşağıdadır.
2. Cihazı switch-in üstünə sürükləyin. Çox cihaz üçün onları Ctrl ilə və ya cihaz siyahısında seçib **Switch-ə bağla** düyməsini basın. Portu yazmaq məcburi deyil.
3. IP-si olmayan switch üçün **Yeni switch** düyməsini basın və ad verin.

Bir switch-in arxasındakı cihazlar birlikdə ayrılanda xəritə hər cihazı yox, switch-i göstərir. **Daha çox** menyusu xəritəni şəkil kimi saxlayır və ya şəbəkə hesabatını hazırlayır.

![Topologiya](docs/images/topology-az.png)

## Şəbəkəni skan etmək

**Yalnız öz şəbəkənizi və ya icazəniz olan şəbəkəni skan edin.**

**Skan** bölməsini açın, şəbəkəni seçin və başladın. Aralığı özünüz də yaza bilərsiniz: `1-254`, `192.0.2.1-254` və ya `192.0.2.0/24`. Cihazın firewall-ı ping-i bağlaya bilər; lokal şəbəkədə TIP onu ARP ilə yenə tapır.

Sonra TIP hər cihazın veb səhifəsini açır və onun nə olduğunu UPnP, mDNS, ONVIF, SNMP və Hikvision, Dahua, Ubiquiti, MikroTik axtarış protokolları ilə soruşur. Standart, yalnız oxumaq üçün olan "public" SNMP adından başqa heç bir ad və parol göndərmir. Modelini gizlədən cihaz modelsiz qalır. Telefonlar çox vaxt gizli MAC işlədir, belə MAC-ın istehsalçısı olmur.

## MikroTik

**Skan > MikroTik** bölməsində routerin ünvanını, istifadəçini və parolu yazın. Routerdə `api` xidməti (port 8728) və ya sertifikatla `api-ssl` (8729) açıq olmalıdır. TLS olmadan parol şəbəkədə açıq gedir. TIP yalnız siyahıları oxuyur, routerdə heç nə dəyişmir və parolu saxlamır. `read` və `api` icazəli istifadəçi kifayətdir.

## Məlumat harada saxlanır

Cihazlar, tarixçə və ayarlar Windows-da `%LocalAppData%\TIP\tip.db` faylındadır (quraşdırmasız versiyada da), Linux-da isə `~/.local/share/TIP/tip.db`. Başqa qovluq üçün: `TIP.exe --data <qovluq>`. Proqramı siləndə bu məlumatın silinib-silinməyəcəyi soruşulur.

## Mənbə koddan yığmaq

.NET 10 SDK quraşdırın, sonra:

```powershell
dotnet build Tip.slnx
dotnet test Tip.slnx
dotnet run --project src/Tip.Desktop.Windows   # Linux-da: src/Tip.Desktop.Linux
```

`tools\build-release.ps1` quraşdırıcını və ZIP fayllarını `release\` qovluğunda yaradır. Ona Git və Inno Setup 6 da lazımdır. Linux-da `tools/build-linux.sh` AppImage və arxivi yaradır: [docs/LINUX.md](docs/LINUX.md).

## Lisenziya

MIT, bax: [LICENSE](LICENSE). Digər komponentlər [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) faylındadır.
