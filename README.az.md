# TIP (Toplu IP Ping)

TIP cihazları ping ilə izləyən və şəbəkə kabelinin hansı cihaza getdiyini göstərən Windows proqramıdır.

[English](README.md)

![Cihaz siyahısı, açıq tema](docs/images/light.png)
![Cihaz siyahısı, tünd tema](docs/images/dark.png)

## Nə edir

- Cihazları hər 5 saniyədən bir yoxlayır, kimin nə vaxtdan offline olduğunu göstərir.
- Cihazları siyahı və ya plitə kimi göstərir: 2 × 2-dən 10 × 10-a qədər, ya da hamısı bir ekranda.
- Kabel rejimində hər saniyə yoxlayır, kabel çıxarılanda böyük xəbərdarlıq göstərir və cihaz sayını Azərbaycan, ingilis və ya rus dilində səslə deyir. 2-dən çox cihaz birlikdə ayrılsa, uplink kimi elan edir.
- Qoşulduğunuz şəbəkəni ping və ARP ilə skan edir. Cihaz özü bildirirsə, onun nə olduğunu göstərir: router, telefon, printer, kamera və s.
- MikroTik routerdən cihazları, VLAN-ları və portları oxuyur, WinBox-u açır.
- Kompüterinizdəki Nmap-ı işlədir, seçimləri sözlə izah olunur. Nmap proqramın içində gəlmir, quraşdırıcı onu nmap.org saytından yükləyə bilər.
- Bir neçə cihazı birlikdə seçib IP və MAC-larını kopyalamaq, qrupa salmaq, yoxlamaq və silmək olur.
- MAC ünvanının istehsalçısını göstərir. Siyahılar IEEE-dən və başqa açıq mənbələrdən yüklənir, proqramın içində gəlmir.
- Ayrılma tarixçəsini saxlayır. Cihaz siyahısını, kabel xəritəsini və tarixçəni CSV-yə ixrac edir.
- Ehtiyat nüsxə, açıq və tünd tema, Azərbaycan və ingilis dilləri var.
- Hesab və server lazım deyil. Heç bir məlumat göndərilmir.

## Quraşdırma

64 bitlik Windows 10 (1809 və sonrası) və ya Windows 11 lazımdır. .NET quraşdırmaq lazım deyil.

- **Quraşdırıcı:** `TIP-Setup-1.4.0.exe`
- **Quraşdırmasız:** `TIP-Portable-1.4.0.zip` faylını açın və `TIP.exe`-ni işə salın. İstehsalçı bazasını Ayarlardan yükləyin.

Fayllar rəqəmsal imzalanmayıb, ona görə Windows SmartScreen xəbərdarlıq göstərə bilər. Faylı `SHA256SUMS.txt` ilə tutuşdurun:

```powershell
Get-FileHash .\TIP-Setup-1.4.0.exe
```

## Kabeli tapmaq

1. Cihazları əlavə edin, məsələn, skandan.
2. **Kabel** bölməsini açın və kabel rejimini başladın.
3. Kabeli çıxarın. Təxminən 3 saniyəyə ayrılan cihaz ekranda görünəcək.
4. Kabelin yerini yazın, məsələn, "Port 12". TIP onu yadda saxlayır.

Plitəyə klik IP-ni kopyalayır. Sağ kliklə qeyd yaza bilərsiniz, məsələn, "2-ci mərtəbədəki AP", və ya tez-tez ayrılan cihazı ignor edə bilərsiniz: siyahıda qalır, amma xəbərdarlıq vermir.

![Kabel xəbərdarlığı](docs/images/cable-az.png)

Uzaqdan baxmaq üçün sağ yuxarıda "Hamısı ekranda" seçin. Ayrılan cihazın plitəsi qırmızı olur.

![Cihazlar plitə kimi](docs/images/wall-az.png)

Səs üçün internet lazım deyil. Xəbərdarlıq azərbaycanca, ingiliscə və ya rusca səslənir. **Ayarlar** bölməsində dili, siqnalı və ya səssiz rejimi seçə bilərsiniz.

## Şəbəkəni skan etmək

**Yalnız öz şəbəkənizi və ya icazəniz olan şəbəkəni skan edin.**

**Skan** bölməsini açın, şəbəkəni seçin və başladın. Aralığı özünüz də yaza bilərsiniz: `1-254`, `192.0.2.1-254` və ya `192.0.2.0/24`. Cihazın firewall-ı ping-i bağlaya bilər; lokal şəbəkədə TIP onu ARP ilə yenə tapır.

Sonra TIP hər cihazın veb səhifəsini açır və onun nə olduğunu UPnP, mDNS, ONVIF, SNMP və Hikvision, Dahua, Ubiquiti, MikroTik axtarış protokolları ilə soruşur. Standart, yalnız oxumaq üçün olan "public" SNMP adından başqa heç bir ad və parol göndərmir. Modelini gizlədən cihaz modelsiz qalır. Telefonlar çox vaxt gizli MAC işlədir, belə MAC-ın istehsalçısı olmur.

## MikroTik

**Skan > MikroTik** bölməsində routerin ünvanını, istifadəçini və parolu yazın. Routerdə `api` xidməti (port 8728) və ya sertifikatla `api-ssl` (8729) açıq olmalıdır. TLS olmadan parol şəbəkədə açıq gedir. TIP yalnız siyahıları oxuyur, routerdə heç nə dəyişmir və parolu saxlamır. `read` və `api` icazəli istifadəçi kifayətdir.

## Məlumat harada saxlanır

Cihazlar, tarixçə və ayarlar `%LocalAppData%\TIP\tip.db` faylındadır, quraşdırmasız versiyada da. Başqa qovluq üçün: `TIP.exe --data <qovluq>`. Proqramı siləndə bu məlumatın silinib-silinməyəcəyi soruşulur.

## Mənbə koddan yığmaq

.NET 10 SDK quraşdırın, sonra:

```powershell
dotnet build Tip.slnx
dotnet test Tip.slnx
dotnet run --project src/Tip.Desktop.Windows
```

`tools\build-release.ps1` quraşdırıcını və ZIP fayllarını `release\` qovluğunda yaradır. Ona Git və Inno Setup 6 da lazımdır. Ümumi kod Linux üçün hazırdır, amma Linux versiyası hələ yoxdur: [docs/LINUX.md](docs/LINUX.md).

## Lisenziya

MIT, bax: [LICENSE](LICENSE). Digər komponentlər [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) faylındadır.
