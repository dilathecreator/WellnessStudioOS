# Wellness Studio OS

Wellness stüdyoları (red light, sauna + soğuk küvet, hidrojen su, nefes/HRV) için Avalonia UI ile yazılmış
masaüstü yönetim uygulaması: danışan kartları, seans paketleri ve üyelikler, satış, ilerleme grafikleri,
cihaz bazlı randevu takvimi, terapistin günlük ekranı, canlı cihaz paneli
(seans geri sayımı, bakım takibi), danışanların kendi girişini yaptığı tam ekran kiosk ve
yönetici ana sayfası (gelir, doluluk, memnuniyet grafikleri ve dikkat gerektirenler) ve
ayarlar (stüdyo bilgileri, seans süreleri, kiosk PIN'i, kullanıcılar, paket ve üyelik şablonları).

.NET 10 · Avalonia 12 · JSON veri dosyası · xUnit

## Çalıştırma
```bash
dotnet run --project WellnessStudio
```

```bash
dotnet test
```

## Demo kullanıcılar
| Rol | Kullanıcı adı | Şifre |
|---|---|---|
| Yönetici | admin | admin123 |
| Resepsiyon | resepsiyon | resepsiyon123 |
| Terapist | terapist | terapist123 |

Kiosktan çıkış PIN'i: **1234** (Ayarlar > Stüdyo'dan değiştirilebilir).

## Proje yapısı
Ders projesi FilmBul ile aynı düz yapı: tüm ekranlar ve sınıflar `WellnessStudio/` klasöründe,
testler `WellnessStudio.Tests/` içinde. Proje notları ve dışarıdan eklenen paketler: `WellnessStudio/notlar.txt`. Veriler `LocalApplicationData/WellnessStudioOS/studio.json` dosyasında tutulur.

Yazı tipleri: Cormorant Garamond ve Jost (SIL Open Font License).
