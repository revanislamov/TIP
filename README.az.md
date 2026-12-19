# TIP (Toplu IP Ping)

TIP cihazları ping ilə izləyən və şəbəkə kabelinin hansı cihaza getdiyini göstərən Windows proqramıdır.

[English](README.md)

![Cihaz siyahısı, açıq tema](docs/images/light.png)
![Cihaz siyahısı, tünd tema](docs/images/dark.png)

## Nə edir

- Cihazları hər 5 saniyədən bir yoxlayır, kimin nə vaxtdan offline olduğunu göstərir.
- Kabel rejimində hər saniyə yoxlayır və kabel çıxarılanda böyük xəbərdarlıq göstərir.
- 2 saniyə ərzində birlikdə ayrılan cihazları bir switch kimi göstərir.
- IP aralığını ping və ARP ilə skan edir, tapılan cihazları siyahıya əlavə edir.
- Kompüterinizdəki Nmap ilə açıq portları və xidmətləri göstərir. Nmap proqramın içində gəlmir.
- MAC ünvanının istehsalçısını göstərir. Siyahı IEEE-dən yüklənir, proqramın içində gəlmir.
- Ayrılma tarixçəsini saxlayır. Cihaz siyahısını, kabel xəritəsini və tarixçəni CSV-yə ixrac edir.
- Ehtiyat nüsxə, açıq və tünd tema, Azərbaycan və ingilis dilləri var.
- Hesab və server lazım deyil. Heç bir məlumat göndərilmir.

## Quraşdırma

64 bitlik Windows 10 (1809 və sonrası) və ya Windows 11 lazımdır. .NET quraşdırmaq lazım deyil.

- **Quraşdırıcı:** `TIP-Setup-1.0.0.exe`
- **Quraşdırmasız:** `TIP-Portable-1.0.0.zip` faylını açın və `TIP.exe`-ni işə salın. İstehsalçı bazasını Ayarlardan yükləyin.

Fayllar rəqəmsal imzalanmayıb, ona görə Windows SmartScreen xəbərdarlıq göstərə bilər. Faylı `SHA256SUMS.txt` ilə tutuşdurun:

```powershell
Get-FileHash .\TIP-Setup-1.0.0.exe
```

## Kabeli tapmaq

1. Cihazları əlavə edin, məsələn, skandan.
2. **Kabel** bölməsini açın və kabel rejimini başladın.
3. Kabeli çıxarın. Təxminən 3 saniyəyə ayrılan cihaz ekranda görünəcək.
4. Kabelin yerini yazın, məsələn, "Port 12". TIP onu yadda saxlayır.

![Kabel xəbərdarlığı](docs/images/cable-az.png)

## Şəbəkəni skan etmək

**Yalnız öz şəbəkənizi və ya icazəniz olan şəbəkəni skan edin.**

**Skan** bölməsini açın və aralığı yazın: `1-254`, `192.0.2.1-254` və ya `192.0.2.0/24`. Cihazın firewall-ı ping-i bağlaya bilər; lokal şəbəkədə TIP onu ARP ilə yenə tapır.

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
