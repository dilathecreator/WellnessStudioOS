namespace WellnessStudio;

/// <summary>
/// Uygulamanın TÜM verisi. Bu nesne olduğu gibi tek bir JSON dosyasına kaydedilir (StudioStore).
/// </summary>
public class StudioData
{
    public StudioSettings Settings { get; set; } = new();
    public List<User> Users { get; set; } = new();
    public List<Client> Clients { get; set; } = new();
    public List<PackageTemplate> PackageTemplates { get; set; } = new();
    public List<MembershipTemplate> MembershipTemplates { get; set; } = new();
    public List<Device> Devices { get; set; } = new();
    public List<Appointment> Appointments { get; set; } = new();

    // Son verilen numara. Her yeni kayıt NextId() ile benzersiz bir numara alır.
    public int LastId { get; set; }

    public int NextId()
    {
        LastId++;
        return LastId;
    }
}

/// <summary>Stüdyo ayarları.</summary>
public class StudioSettings
{
    public string StudioName { get; set; } = "Wellness Studio";
    // Kiosk modundan çıkış PIN'inin özeti (varsayılan PIN 1234)
    public string KioskPinHash { get; set; } = "";
    public bool IsDarkTheme { get; set; } = true;

    // Hizmetlerin varsayılan seans süreleri (dakika). Randevu formunda süre buradan gelir.
    public Dictionary<ServiceType, int> SessionMinutes { get; set; } = new()
    {
        [ServiceType.RedLight] = 20,
        [ServiceType.SaunaColdPlunge] = 45,
        [ServiceType.HydrogenWater] = 15,
        [ServiceType.BreathHrv] = 30,
    };
}
