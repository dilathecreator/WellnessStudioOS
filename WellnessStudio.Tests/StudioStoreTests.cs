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
    public void Corrupt_file_is_kept_aside_and_demo_data_is_created()
    {
        File.WriteAllText(file, "{ bu json değil");

        var data = StudioStore.LoadOrCreate();

        Assert.Equal(25, data.Clients.Count);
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
