namespace WellnessStudio.Tests;

/// <summary>
/// Dosya testleri. Dosya yolu ortam değişkeniyle geçici klasöre yönlendirilir; gerçek veriye dokunulmaz.
/// Ortam değişkeni tüm süreç için ortak olduğundan bu sınıftaki testler sırayla çalışır.
/// </summary>
[Collection("Store")]
public class StudioStoreTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "wellness-test-" + Guid.NewGuid().ToString("N"));
    private readonly string file;

    public StudioStoreTests()
    {
        Directory.CreateDirectory(folder);
        file = Path.Combine(folder, "studio.json");
        Environment.SetEnvironmentVariable("WELLNESS_DATA_PATH", file);
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("WELLNESS_DATA_PATH", null);
        Directory.Delete(folder, true);
    }

    [Fact]
    public void Missing_file_loads_as_null()
    {
        Assert.Null(StudioStore.Load());
    }

    [Fact]
    public void Saved_data_comes_back_the_same()
    {
        var data = new StudioData();
        data.Users.Add(new User { Id = data.NextId(), Username = "admin", FullName = "Selin" });
        var client = new Client { Id = data.NextId(), FirstName = "Ayşe", LastName = "Yılmaz", BirthDate = new DateOnly(1990, 5, 6) };
        client.Packages.Add(TestData.Package(ServiceType.HydrogenWater, 4, 20));
        client.HealthWarnings.Add(new HealthWarning { Description = "Not", BlockedServices = { ServiceType.RedLight } });
        data.Clients.Add(client);

        StudioStore.Save(data);
        var loaded = StudioStore.Load()!;

        Assert.Equal(2, loaded.LastId);
        var c = Assert.Single(loaded.Clients);
        Assert.Equal("Ayşe Yılmaz", c.FullName);
        Assert.Equal(new DateOnly(1990, 5, 6), c.BirthDate);
        Assert.Equal(4, c.Packages[0].RemainingSessions);
        Assert.Equal(ServiceType.RedLight, c.HealthWarnings[0].BlockedServices[0]);
        Assert.False(File.Exists(file + ".tmp"));
    }

    [Fact]
    public void Missing_file_starts_with_empty_client_list()
    {
        // Dosya yok → boş danışan listesi; personel hesapları, cihazlar ve şablonlar hazır gelir.
        var data = StudioStore.LoadOrCreate();

        Assert.Empty(data.Clients);
        Assert.Empty(data.Appointments);
        Assert.Equal(4, data.Users.Count);
        Assert.Equal(6, data.Devices.Count);
        Assert.True(File.Exists(file));   // başlangıç verisi hemen dosyaya yazıldı
    }

    [Fact]
    public void Deleted_client_stays_deleted_after_reopen()
    {
        var data = StudioStore.LoadOrCreate();
        var ayse = new Client { Id = data.NextId(), FirstName = "Ayşe", LastName = "Yılmaz", Phone = "05321111111" };
        var ayse2 = new Client { Id = data.NextId(), FirstName = "Ayşe", LastName = "Yıldız", Phone = "05322222222" };
        data.Clients.Add(ayse);
        data.Clients.Add(ayse2);
        StudioStore.Save(data);

        ClientRules.Delete(data, ayse.Id);
        StudioStore.Save(data);

        var reopened = StudioStore.Load()!;   // uygulama yeniden açılmış gibi
        Assert.Single(reopened.Clients);
        Assert.Equal("Ayşe Yıldız", reopened.Clients[0].FullName);
    }

    [Fact]
    public void Turkish_letters_are_written_readable()
    {
        // Dosyada "Ayşe Yılmaz" aranınca bulunabilmeli (\u015F gibi kodlar yerine harfin kendisi).
        var data = StudioStore.LoadOrCreate();
        data.Clients.Add(new Client { Id = data.NextId(), FirstName = "Ayşe", LastName = "Yılmaz", Phone = "05321111111" });
        StudioStore.Save(data);

        string json = File.ReadAllText(file);
        Assert.Contains("\"FirstName\": \"Ayşe\"", json);
        Assert.Contains("Yılmaz", json);
    }

    [Fact]
    public void Corrupt_file_is_kept_aside_and_starter_data_is_created()
    {
        File.WriteAllText(file, "{ bu json değil");

        var data = StudioStore.LoadOrCreate();

        Assert.Empty(data.Clients);
        Assert.True(File.Exists(file + ".bozuk"));
        Assert.NotNull(StudioStore.Load());   // yeni dosya okunabiliyor
    }

    [Fact]
    public void File_without_users_is_rejected()
    {
        File.WriteAllText(file, "{ \"Users\": [] }");
        Assert.Throws<System.Text.Json.JsonException>(() => StudioStore.Load());
    }
}
