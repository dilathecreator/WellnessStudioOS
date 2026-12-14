namespace WellnessStudio;

/// <summary>Stüdyodaki cihaz (veya oda). Sauna, eşli olduğu soğuk küvetin numarasını PairedDeviceId'de tutar.</summary>
public class Device
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public DeviceType Type { get; set; }
    public int? PairedDeviceId { get; set; }
    public DeviceStatus Status { get; set; } = DeviceStatus.Available;

    // Bakım bilgileri: bakıma alınınca not ve tarih yazılır; bakımdan çıkınca kullanım sayacı sıfırlanır.
    public string MaintenanceNote { get; set; } = "";
    public DateTime? MaintenanceSince { get; set; }
    public DateTime? LastServiceAt { get; set; }
    // Son bakımdan beri toplam seans süresi (dakika). Seans tamamlanınca artar.
    public int MinutesSinceService { get; set; }

    public override string ToString()
    {
        return Name;
    }
}

/// <summary>Randevu. Danışan, terapist ve cihaz numarayla (Id) tutulur; JSON dosyasında tekrar eden veri olmaz.</summary>
public class Appointment
{
    public int Id { get; set; }
    public int ClientId { get; set; }
    public int TherapistId { get; set; }
    public int DeviceId { get; set; }
    public ServiceType Service { get; set; }
    public DateTime Start { get; set; }
    public int Minutes { get; set; }
    public AppointmentStatus Status { get; set; } = AppointmentStatus.Planned;
    public string Note { get; set; } = "";
    public DateTime CreatedAt { get; set; }

    // Danışanın geldiği an ve girişi kiosktan kendisinin yapıp yapmadığı.
    public DateTime? CheckedInAt { get; set; }
    public bool SelfCheckIn { get; set; }

    // Seans cihaz panelinden başlatıldığı an. Boşsa seans henüz başlamadı.
    public DateTime? StartedAt { get; set; }

    // Seans tamamlanınca hangi haktan düşüldüğü (paket veya üyelik) kaydedilir.
    public int? UsedPackageId { get; set; }
    public int? UsedMembershipId { get; set; }
    public DateTime? CompletedAt { get; set; }

    public DateTime End => Start.AddMinutes(Minutes);
    public DateOnly Day => DateOnly.FromDateTime(Start);
}
