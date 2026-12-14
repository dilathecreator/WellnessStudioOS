namespace WellnessStudio;

// Uygulamada kullanılan sabit seçenek listeleri (enum).
// Değerlere sayı verildi: JSON dosyasına sayı olarak yazılır, sıra değişse de eski kayıtlar bozulmaz.

/// <summary>Stüdyonun sunduğu hizmetler.</summary>
public enum ServiceType
{
    RedLight = 1,
    SaunaColdPlunge = 2,
    HydrogenWater = 3,
    BreathHrv = 4,
}

/// <summary>Personelin rolü. Menüde hangi sayfaların görüneceği buna göre belirlenir.</summary>
public enum UserRole
{
    Admin = 1,
    Reception = 2,
    Therapist = 3,
}

public enum PaymentMethod
{
    Cash = 1,
    Card = 2,
    BankTransfer = 3,
}

public enum GoalStatus
{
    Active = 1,
    Achieved = 2,
    Paused = 3,
}

/// <summary>Bir paketin belirli bir gündeki durumu (rozet rengi buna göre seçilir).</summary>
public enum PackageState
{
    Active = 1,
    EndingSoon = 2,
    Expired = 3,
    Depleted = 4,
}

/// <summary>Cihaz türü. Sauna ve soğuk küvet iki ayrı cihazdır ama eşli çalışır.</summary>
public enum DeviceType
{
    RedLightPanel = 1,
    Sauna = 2,
    ColdPlunge = 3,
    HydrogenStation = 4,
    BreathRoom = 5,
}

public enum DeviceStatus
{
    Available = 1,
    Maintenance = 2,
}

/// <summary>Randevunun durumu: Planlandı → Geldi → Tamamlandı (veya İptal / Gelmedi).</summary>
public enum AppointmentStatus
{
    Planned = 1,
    CheckedIn = 2,
    Completed = 3,
    Cancelled = 4,
    NoShow = 5,
}

/// <summary>Cihaz kartında gösterilen anlık durum (kayıtlı değildir, her saniye yeniden hesaplanır).</summary>
public enum DeviceState
{
    Ready = 1,        // boş
    Waiting = 2,      // seans saati geldi / danışan bekliyor
    InSession = 3,    // seans sürüyor
    Overtime = 4,     // seans süresi doldu ama bitirilmedi
    Maintenance = 5,  // bakımda
}
