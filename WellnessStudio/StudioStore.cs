using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;

namespace WellnessStudio;

/// <summary>
/// Verinin dosyaya kaydedilmesi ve geri okunması (derste yaptığımız MovieStore ile aynı mantık).
///   Kaydetmek  → serialize + dosyaya yaz
///   Açılışta geri getirmek → dosyayı oku + deserialize
/// </summary>
public static class StudioStore
{
    public static readonly string Folder =
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WellnessStudioOS");

    // Testlerde ve ekran görüntüsü alırken gerçek veriye dokunmamak için dosya yolu
    // WELLNESS_DATA_PATH ortam değişkeniyle değiştirilebilir.
    public static string FilePath =>
        Environment.GetEnvironmentVariable("WELLNESS_DATA_PATH") is { Length: > 0 } custom
            ? custom
            : Path.Combine(Folder, "studio.json");

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        // Türkçe harfler dosyaya olduğu gibi yazılsın ("Ayşe"); yoksa "Ay\u015Fe" olur ve dosyada aranamaz.
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All)
    };

    public static void Save(StudioData data)
    {
        string? folder = Path.GetDirectoryName(FilePath);
        if (!string.IsNullOrEmpty(folder))
            Directory.CreateDirectory(folder);

        string json = JsonSerializer.Serialize(data, Options);
        // Önce geçici dosyaya yazıp sonra taşıyoruz: yazma yarıda kesilirse eski dosya bozulmaz.
        File.WriteAllText(FilePath + ".tmp", json);
        File.Move(FilePath + ".tmp", FilePath, true);
    }

    /// <summary>Dosyayı okur. Dosya yoksa null döner; içerik bozuksa JsonException fırlatır.</summary>
    public static StudioData? Load()
    {
        if (!File.Exists(FilePath))
            return null;

        string json = File.ReadAllText(FilePath);
        var data = JsonSerializer.Deserialize<StudioData>(json, Options);

        if (data is null)
            throw new JsonException("Veri bekleniyordu.");
        if (data.Users.Count == 0)
            throw new JsonException("Kullanıcı listesi boş.");
        foreach (var client in data.Clients)
            if (client is null || string.IsNullOrWhiteSpace(client.FirstName))
                throw new JsonException("Danışan bilgisi geçersiz.");
        return data;
    }

    /// <summary>
    /// Açılışta çağrılır. Dosya varsa okunur ve son hali yüklenir.
    /// Yoksa (ilk açılış) danışan listesi boş başlar (DemoData.CreateStarter).
    /// Dosya bozuksa uygulama çökmez: bozuk dosya ".bozuk" uzantısıyla saklanır ve boş listeyle başlanır.
    /// </summary>
    public static StudioData LoadOrCreate()
    {
        try
        {
            var data = Load();
            if (data is not null)
            {
                // Aşama 2'de oluşturulmuş dosyada cihaz yok: varsayılan cihazlar eklenir, veri korunur.
                if (data.Devices.Count == 0)
                {
                    DemoData.AddDevices(data);
                    Save(data);
                }
                // Kiosk PIN'i hiç verilmemişse varsayılan 1234 olur (yoksa kiosktan çıkılamazdı).
                if (string.IsNullOrEmpty(data.Settings.KioskPinHash))
                {
                    data.Settings.KioskPinHash = Passwords.Hash("1234");
                    Save(data);
                }
                return data;
            }
        }
        catch (JsonException)
        {
            File.Move(FilePath, FilePath + ".bozuk", true);
        }

        // Dosya yok (ilk açılış) veya bozuk: danışan ve randevu listesi boş başlar.
        // Personel hesapları, cihazlar ve satış şablonları hazır gelir (giriş yapılabilsin diye).
        // Örnek veriyle denemek için: Ayarlar > Stüdyo > "Demo veriyi yükle".
        var starter = DemoData.CreateStarter();
        Save(starter);
        return starter;
    }
}
