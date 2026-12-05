# LiteOSD

Oyun ici, hafif ve tasinabilir bir performans gostergesi (Windows 10 / 11).
Ekranin bir kosesinde su bilgileri gosterir:

- **FPS** (on plandaki oyunun saniyedeki kare sayisi)
- **CPU** kullanimi (%) ve sicakligi (°C)
- **GPU** kullanimi (%) ve sicakligi (°C)
- **VRAM** kullanimi (GB, istege bagli)

Hicbir satir veya deger tek tek kapatilabilir. Yazi boyutu, renkler, kose, opaklik,
kenar bosluğu, guncelleme araligi ve sicaklik uyari esikleri ayar penceresinden degistirilebilir.

## Ozellikler

- Kurulum yok. Klasoru USB'ye koyup `LiteOSD.exe` calistirmak yeterli.
- Dusuk kaynak kullanimi: hedef %0.5 altinda CPU, 40 MB altinda RAM.
- Oyuna enjeksiyon yok, hook yok. Overlay sadece katmanli, tiklama geciren bir pencere.
- FPS, ETW (Event Tracing for Windows) uzerinden DXGI ve D3D9 "Present" olaylarini sayar
  (PresentMon / MSI Afterburner ile ayni yontem).

## Derleme

1. `build.bat` dosyasina bir kere cift tiklayin.
   - Eksik kutuphaneleri (LibreHardwareMonitorLib, HidSharp) NuGet'ten indirir.
   - Derleyiciyi (`csc.exe`, .NET Framework 4.8 ile gelir) calistirir.
2. Derleme bitince `dist\` klasoru olusur. Bu klasor tasinabilir uygulamanin tamamidir:
   `LiteOSD.exe`, `LibreHardwareMonitorLib.dll`, `HidSharp.dll`, `README.md`.
3. Ayar dosyasi (`LiteOSD.ini`) ilk calistirmada `LiteOSD.exe` ile ayni klasorde olusur.

Derleme icin internet baglantisi gerekir (sadece ilk seferde). Visual Studio veya SDK gerekmez.

## Kullanim

- `dist\LiteOSD.exe` dosyasini calistirin. Yonetici izni istenir (ETW ve sensor erisimi icin).
- Ilk calistirmada ayar penceresi otomatik acilir.
- Tepsi (sistem tepsisi) ikonuna sag tiklayin: **Ayarlar...**, **Goster/Gizle**, **Kose degistir**, **Cikis**.
- Tepsi ikonuna cift tiklamak ayar penceresini acar.
- Ayni anda yalnizca bir ayar penceresi acilir; tekrar acmaya calisirsaniz mevcut pencere one gelir.

### Kisayollar

| Kisayol | Islem |
|---|---|
| `Ctrl+Shift+F10` | Overlay'i goster / gizle |
| `Ctrl+Shift+F11` | Kose degistir (sol-ust -> sag-ust -> sag-alt -> sol-alt) |
| `Ctrl+Shift+F12` | Ayar penceresini ac |

### Ayar penceresi

- **Uygula**: degisiklikleri hemen overlay'e uygular. Dosyaya yazmaz.
- **Kaydet**: degisiklikleri uygular, `LiteOSD.ini` dosyasina yazar ve pencereyi kapatir.
- **Varsayilan**: tum alanlari varsayilan degerlere getirir (uygulanmak icin Uygula veya Kaydet gerekir).
- **Iptal**: pencere acildiginda veya son kose degisikliginden sonraki haline geri doner.

## LiteOSD.ini

Ayar penceresi tum bu degerleri degistirir. Dosyayi elle de duzenleyebilirsiniz (uygulama yeniden baslatilmalidir).

| Anahtar | Varsayilan | Aciklama |
|---|---|---|
| `Corner` | `0` | Kose: 0 sol-ust, 1 sag-ust, 2 sag-alt, 3 sol-alt |
| `FontSize` | `12` | Yazi boyutu (punto), 8-32 |
| `IntervalMs` | `1000` | Guncelleme araligi (ms), 250-5000 |
| `Opacity` | `0.45` | Arka plan opakligi, 0.0 (seffaf) - 1.0 (tam koyu) |
| `Margin` | `10` | Kenar bosluğu (px), 0-200 |
| `WarnTemp` | `70` | Sicaklik sari uyari esigi (°C) |
| `CritTemp` | `80` | Sicaklik kirmizi uyari esigi (°C) |
| `ShowFps` | `true` | FPS satirini goster |
| `ShowCpuUsage` | `true` | CPU kullanimini goster |
| `ShowCpuTemp` | `true` | CPU sicakligini goster |
| `ShowGpuUsage` | `true` | GPU kullanimini goster |
| `ShowGpuTemp` | `true` | GPU sicakligini goster |
| `ShowGpuMem` | `true` | VRAM satirini goster |
| `TextColor` | `FFFFFF` | Yazi rengi (RRGGBB, hex) |
| `BackColor` | `0A0A0C` | Arka plan rengi (RRGGBB, hex) |

Renk kurallari: FPS 60 ve uzeri yesil, 30-59 sari, 30 altinda kirmizi.
Sicakliklar `WarnTemp` degerini asinca sari, `CritTemp` degerini asinca kirmizi olur.

## Sinirlamalar

- **Yonetici izni gerekir.** ETW oturumu ve CPU sicakligi (sensor surucusu) icin gereklidir.
  Uygulama manifest ile otomatik UAC ister.
- **Overlay, pencereli ve kenarliksiz tam ekran oyunlarda gorunur.** "Exclusive fullscreen"
  (ozel tam ekran) modunda gorunmez, cunku hook kullanilmaz. Cogu modern oyun varsayilan olarak
  kenarliksiz calisir.
- **FPS** DirectX 9, 10, 11 ve 12 oyunlarini kapsar. Vulkan ve OpenGL oyunlari genelde DXGI
  uzerinden sundugu icin calisir, ama bu garanti degildir.
- FPS degeri ETW olaylarinin tamponlanmasi nedeniyle bir saniyelik gecikmeyle guncellenir.
  Olcum, yaklasik degerdir.
- Sicaklik ve kullanim sensorleri anakart, surucu ve donanima baglidir. Desteklenmeyen sensor
  "--" olarak gosterilir.

### Anti-cheat uyarisi (onemli)

LiteOSD oyuna hicbir sekilde mudahale etmez: bellek okumaz, hook veya enjeksiyon yapmaz.
Ancak sicaklik ve sensor verisi icin kullandigi **LibreHardwareMonitor**, donanima erisen bir
**kernel surucusu** (WinRing0 veya yeni surumlerde PawnIO) yukler. Bazi anti-cheat sistemleri
(ornegin Riot Vanguard, FACEIT, bazi EAC ve BattlEye yapilandirmalari) bu tur surucu yuklemesini
supheli bulabilir. Bu durumda oyun LiteOSD'yi calisirken engelleyebilir veya hesap riski dogabilir.
Bu nedenle rekabetci, anti-cheat korumali oyunlarda kullanmadan once kendi riskinizi degerlendirin.
Sicaklik gostergesini kapatmak (`ShowCpuTemp=false`, `ShowGpuTemp=false`) surucu kullanimini
azaltmaz; surucu, CPU/GPU kullanim sensorleri icin de yuklenir.

### Windows Defender uyarisi (WinRing0)

LibreHardwareMonitor 0.9.3, CPU sicakligini okumak icin **WinRing0** surucusunu kullanir.
Windows Defender 2025'ten beri bu surucuyu `HackTool:Win32/Winring0` olarak isaretleyebilir ve
engelleyebilir. Bu olursa LiteOSD yine calisir; FPS, CPU kullanimi ve GPU degerleri gorunur, ancak
**CPU sicakligi `--` olarak kalabilir**. GPU sicaklik ve kullanimi surucu degil, ekran karti
surucusunun kendi kutuphanesi (NVIDIA NVML / AMD ADL) ile okundugu icin etkilenmez.
Daha yeni LibreHardwareMonitor surumleri PawnIO kullanir, ancak PawnIO ayrica kurulum gerektirdigi
icin tasinabilirlik hedefiyle uyusmaz.

## Lisans

- LiteOSD'nin kendi kaynak kodu icin bir lisans secilmemistir.
- **LibreHardwareMonitorLib** (ve iceriginde kullanilan surucu bilesenleri) **MPL-2.0** lisansi
  altindadir. Dagitimda lisans metnine ve kaynak kodu erisim bilgisine uyulmalidir.
- **HidSharp** MIT lisansi altindadir.
