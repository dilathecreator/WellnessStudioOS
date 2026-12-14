# Wellness Studio OS

## Konu ve özet
Wellness stüdyoları (red light, sauna + soğuk küvet, hidrojen su, nefes/HRV) için yazılmış bir masaüstü
yönetim uygulaması. Resepsiyon danışanları kaydeder, paket ve üyelik satar, cihaz bazlı randevu verir.
Terapist o günkü seanslarını görür. Danışan stüdyoya geldiğinde girişini tam ekran kiosktan kendisi yapar.
Yönetici gelir, doluluk ve memnuniyeti grafiklerle izler. Bütün veriler tek bir JSON dosyasında tutulur.

Uygulama sağlık iddiasında bulunmaz; sağlık uyarıları sadece seans güvenliği içindir.

## Özellikler
- **Danışanlar (CRUD):** ekleme, liste + detay kartı, seçili danışanı düzenleme, onaylı silme.
  Açık randevusu olan danışan silinemez. Her işlemden sonra yeşil/kırmızı sonuç mesajı gösterilir.
- **Doğrulama:** ad, soyad ve telefon zorunlu. Yanlış telefon veya e-posta biçimi ve ileri tarihli doğum günü reddedilir.
  Aynı telefon iki kez kaydedilemez. Hatalar formun üstünde madde madde listelenir.
- **Arama ve filtre:** ada veya telefona göre arama. Filtreler: bitmek üzere, onam eksik, sağlık uyarılı, paketsiz.
  "Filtreyi temizle" bütün danışanları geri getirir.
- **Paket, üyelik ve satış:** seans paketleri, aylık üyelikler, ödeme yöntemi, kalan hak takibi.
- **Takvim:** cihaz sütunlu gün görünümü. Çakışma, mesai saati, eşli cihaz (sauna → soğuk küvet) ve hak kontrolü yapılır.
- **Bugünüm (terapist):** günün seansları, seansı tamamlama, his puanı.
- **Cihazlar:** canlı seans geri sayımı, bakım kaydı, arıza durumu.
- **Kiosk:** danışan telefon numarasıyla girişini kendisi yapar. Çıkış için personel PIN'i gerekir.
- **Ana sayfa (yönetici):** gelir, doluluk ve memnuniyet grafikleri; dikkat gerektirenler listesi.
- **Ayarlar:** stüdyo adı, varsayılan seans süreleri, kiosk PIN'i, kullanıcılar, paket/üyelik şablonları, demo veri yükleme.
- **Roller:** yönetici, resepsiyon, terapist. Her rol menüde sadece kendi sayfalarını görür.
- Koyu / açık tema, Türkçe arayüz (tr-TR, ₺).

## Kullanım örneği
1. `admin` / `admin123` ile giriş yapın.
2. İlk açılışta danışan listesi boştur. **Danışanlar > Yeni** ile bir danışan ekleyin
   (ör. Ayşe Yılmaz, 0532 123 45 67). Listenin üstünde "Ayşe Yılmaz eklendi." mesajı çıkar.
3. Listeden danışanı seçin. Sağdaki kartta bilgileri görünür. **Düzenle** ile telefonu değiştirip kaydedin.
4. **Sil** düğmesine basın. Onay penceresinde **Sil** derseniz danışan listeden ve dosyadan silinir.
5. Uygulamayı kapatıp açın: son durum aynen yüklenir.
6. Hazır örnek veriyle denemek için: **Ayarlar > Stüdyo > Demo veriyi yükle** (25 danışan, geçmiş seanslar,
   önümüzdeki günlerin randevuları). Bu işlem mevcut verileri siler ve giriş ekranına döner.

## Teknik bilgiler
| | Sürüm |
|---|---|
| .NET SDK | 10.0 |
| Avalonia (Avalonia, Avalonia.Desktop, Avalonia.Themes.Fluent) | 12.2.1 |
| AvaloniaUI.DiagnosticsSupport (şablonla gelen geliştirici aracı) | 2.2.3 |
| LiveChartsCore.SkiaSharpView.Avalonia (grafikler) | 2.2.0 |
| Material.Icons.Avalonia (simgeler) | 3.0.2 |
| BCrypt.Net-Next (şifre ve PIN özeti) | 4.2.1 |
| xUnit (testler) | 2.9.3 |

Paketler `dotnet run` / `dotnet build` sırasında NuGet'ten otomatik indirilir; ayrıca kurulum gerekmez.
Paketlerin neden eklendiği `WellnessStudio/notlar.txt` dosyasında yazılıdır.

### Önemli dosyalar
| Dosya | Görevi |
|---|---|
| `Program.cs`, `App.axaml(.cs)` | Uygulamanın başlangıcı, tema ve ortak stiller |
| `MainWindow.axaml(.cs)` | Veriyi yükler; giriş ekranı ile ana kabuk arasında geçiş yapar |
| `LoginView`, `ShellView` | Giriş ekranı; sol menü + sayfa alanı (role göre menü) |
| `ClientsPage`, `ClientCard`, `ClientEditorDialog`, `ConfirmDialog` | Danışan listesi, arama/filtre, detay kartı, ekle/düzenle formu, silme onayı |
| `ClientRules.cs` | Danışan doğrulama, telefon biçimi, silme kuralları (birim testli) |
| `Client.cs`, `StudioData.cs`, `Calendar.cs`, `Sales.cs`, `User.cs` | Veri sınıfları (JSON'a yazılan her şey) |
| `StudioStore.cs` | JSON dosyasını okur ve yazar |
| `DemoData.cs` | Başlangıç verisi (personel, cihazlar, şablonlar) ve demo veri |
| `*Rules.cs` | Sayfalardan ayrılmış iş kuralları (randevu, paket, satış, cihaz, kiosk, ayarlar) |
| `Styles.axaml` | Renkler, kartlar, düğmeler (koyu ve açık tema) |
| `WellnessStudio.Tests/` | xUnit testleri |

### JSON dosyası ve ilk açılış
Veriler tek dosyada tutulur: `studio.json`.

| İşletim sistemi | Konum |
|---|---|
| macOS | `~/Library/Application Support/WellnessStudioOS/studio.json` |
| Windows | `C:\Users\<kullanıcı>\AppData\Local\WellnessStudioOS\studio.json` |
| Linux | `~/.local/share/WellnessStudioOS/studio.json` |

Dosyanın tam yolu uygulamada **Ayarlar > Stüdyo > Veri dosyası** kartında da yazar.

- **Her ekleme, güncelleme ve silmeden sonra** dosya hemen kaydedilir. Önce `studio.json.tmp` yazılır,
  sonra asıl dosyanın yerine taşınır. Böylece yazma yarıda kesilirse eski dosya bozulmaz.
- **Uygulama açılırken** dosya okunur ve son durum yüklenir.
- **Dosya yoksa** (ilk açılış): danışan listesi **boş** başlar. Giriş yapılabilsin diye personel hesapları,
  6 cihaz ve paket/üyelik şablonları oluşturulup dosyaya yazılır.
- **Dosya bozuksa** `studio.json.bozuk` adıyla kenara alınır ve aynı boş başlangıç yapılır.
- Testler gerçek dosyaya dokunmaz: `WELLNESS_DATA_PATH` ortam değişkeniyle geçici bir dosya kullanır.

## Çalıştırma (ilk kez indirenler için)
1. **.NET 10 SDK**'yı kurun: https://dotnet.microsoft.com/download/dotnet/10.0.
   Kurulumu kontrol etmek için terminalde şu komutu çalıştırın; `10.` ile başlayan bir sürüm görmelisiniz:
   ```bash
   dotnet --version
   ```
2. Projeyi indirin: GitHub'da **Code > Download ZIP** ile indirip zip'i açın, ya da:
   ```bash
   git clone <repo-adresi>
   ```
3. Terminalde proje klasörüne girin (içinde `WellnessStudioOS.sln` olan klasör):
   ```bash
   cd WellnessStudioOS
   ```
4. Uygulamayı çalıştırın (ilk çalıştırmada paketler indirileceği için biraz sürebilir):
   ```bash
   dotnet run --project WellnessStudio
   ```
5. Testleri çalıştırmak için:
   ```bash
   dotnet test
   ```

## Kullanıcılar
| Rol | Kullanıcı adı | Şifre |
|---|---|---|
| Yönetici | admin | admin123 |
| Resepsiyon | resepsiyon | resepsiyon123 |
| Terapist | terapist | terapist123 |
| Terapist | terapist2 | terapist123 |

Kiosktan çıkış PIN'i: **1234** (Ayarlar > Stüdyo'dan değiştirilebilir).

## Proje yapısı
Düz yapı: Bütün ekranlar ve sınıflar `WellnessStudio/` klasöründe,
testler `WellnessStudio.Tests/` içinde. Proje notları ve dışarıdan eklenen paketler: `WellnessStudio/notlar.txt`.

Yazı tipleri: Cormorant Garamond ve Jost (SIL Open Font License).
