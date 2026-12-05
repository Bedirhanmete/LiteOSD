# LiteOSD — Taşınabilir, hafif oyun içi performans göstergesi (Windows 10/11)

## Hedefler
- Kurulum yok: klasörü USB'ye at, `LiteOSD.exe` çalıştır.
- Az kaynak: hedef < %0.5 CPU, < 40 MB RAM, saniyede 1–2 güncelleme.
- Oyun üstünde gösterilecekler: FPS, CPU kullanımı %, CPU sıcaklığı °C, GPU kullanımı %, GPU sıcaklığı °C (+ isteğe bağlı RAM/VRAM).

## Teknoloji seçimi
| Konu | Seçim | Neden |
|---|---|---|
| Dil/çalışma zamanı | C# / .NET Framework 4.8 | Windows 10/11'de hazır gelir, ayrıca runtime kurulmaz |
| Derleme | `build.bat` → `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe` | SDK/Visual Studio gerekmez |
| Overlay | Katmanlı (layered), şeffaf, tıklama geçiren, her zaman üstte WinForms penceresi | Hook/DLL enjeksiyonu yok → anti-cheat ile sorun çıkarmaz |
| FPS | ETW (Event Tracing for Windows) ile `Microsoft-Windows-DXGI` ve `Microsoft-Windows-D3D9` "Present" olaylarını sayma; ön plandaki pencerenin işlemine göre filtre | PresentMon/MSI Afterburner'ın kullandığı yöntem, oyuna dokunmaz |
| CPU kullanımı | `GetSystemTimes` (kernel32) | Sıfır bağımlılık, en ucuz yöntem |
| CPU/GPU sıcaklık + GPU yük | `LibreHardwareMonitorLib.dll` (MPL-2.0) | Intel/AMD CPU, NVIDIA/AMD/Intel GPU desteği tek kütüphanede |

## Kısıtlar (dürüst notlar)
- **Yönetici izni gerekir**: ETW çekirdek-üstü oturum ve CPU sıcaklığı (sürücü) için. Manifest ile otomatik UAC istenir.
- Overlay, **pencereli / kenarlıksız tam ekran** oyunlarda görünür. "Exclusive fullscreen" modunda görünmez (hook kullanılmadığı için). Çoğu modern oyun varsayılan olarak kenarlıksız çalışır.
- FPS: DirectX 9/10/11/12 oyunları kapsar. Vulkan/OpenGL oyunları çoğu zaman DXGI üzerinden sunum yaptığı için genelde çalışır ama garanti değil.

## Mimari (dosyalar)
```
LiteOSD/
  build.bat            -> NuGet'ten DLL'leri indirir (bir kere) ve csc ile derler
  app.manifest         -> requireAdministrator + DPI farkındalığı
  src/Program.cs       -> giriş, tek örnek (mutex), tepsi ikonu, kısayol tuşu
  src/OverlayForm.cs   -> şeffaf tıklama-geçiren pencere, çizim
  src/FpsCounter.cs    -> ETW P/Invoke, PID başına Present sayımı
  src/CpuUsage.cs      -> GetSystemTimes
  src/Sensors.cs       -> LibreHardwareMonitor sarmalayıcı (yalnız gerekli donanım açık)
  src/Settings.cs      -> LiteOSD.ini (exe yanında; registry'ye yazmaz → taşınabilir)
  README.md
```

## Akış
1. Başlangıç: ini oku → sensörleri aç (yalnızca CPU+GPU) → ETW oturumu başlat (ayrı thread) → overlay göster.
2. ETW thread'i: her Present olayında `counts[pid]++` (lock-free / Interlocked).
3. 1 sn'lik zamanlayıcı: ön plan penceresinin PID'sini al (`GetForegroundWindow` + `GetWindowThreadProcessId`), FPS = o PID'nin sayımı / geçen süre; sayaçları sıfırla. Sensörleri güncelle; metni yeniden çiz.
4. Kapanış: ETW oturumunu **mutlaka** durdur (yoksa sistemde açık kalır), Computer.Close().

## Kullanıcı kontrolleri
- `Ctrl+Shift+F10`: overlay göster/gizle
- `Ctrl+Shift+F11`: köşe değiştir (sol-üst → sağ-üst → sağ-alt → sol-alt)
- Tepsi ikonu sağ tık: Göster/Gizle, Köşe, Çıkış
- `LiteOSD.ini`: köşe, yazı boyutu, güncelleme aralığı, renkler, opaklık

## Kaynak tüketimini düşük tutma
- Güncelleme 1000 ms (ini'den ayarlanabilir), çizim yalnız metin değişince.
- LibreHardwareMonitor'da sadece `IsCpuEnabled`, `IsGpuEnabled` açık (anakart, disk, ağ kapalı).
- ETW callback'inde tahsis yok, sadece sayaç artırma.
- Renk eşikleri: sıcaklık > 80 °C kırmızı, > 70 °C sarı.
