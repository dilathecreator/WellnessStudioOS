using Avalonia;
using Avalonia.Media;
using Material.Icons;

namespace WellnessStudio;

// Listelerde gösterilen "satır" sınıfları. Her biri ham veriyi ekranda gösterilecek
// hazır metinlere ve rozet bilgilerine (true/false) çevirir; XAML sadece bunları gösterir.

/// <summary>Danışan listesindeki bir satır.</summary>
public class ClientRow
{
    public ClientRow(Client client, DateOnly today)
    {
        Client = client;
        MissingConsent = !client.ConsentComplete;
        HasWarning = client.HealthWarnings.Count > 0;
        EndingSoon = client.Packages.Any(p => PackageRules.IsEndingSoon(p, today));
        HasMembership = PackageRules.HasActiveMembership(client, today);
        NoEntitlement = !HasMembership && !PackageRules.HasUsablePackage(client, today);
        LastVisit = client.History.Count > 0 ? client.History.Max(h => h.Date) : null;
    }

    public Client Client { get; }
    public string FullName => Client.FullName;
    public string Initials => Format.Initials(Client.FullName);
    public string PhoneText => Format.Phone(Client.Phone);
    public DateTime? LastVisit { get; }
    public string LastVisitText => LastVisit is null ? "Henüz ziyaret yok" : "Son ziyaret: " + Format.Date(LastVisit.Value);

    public bool MissingConsent { get; }
    public bool HasWarning { get; }
    public bool EndingSoon { get; }
    public bool HasMembership { get; }
    public bool NoEntitlement { get; }
}

/// <summary>Filtre çipi. ListBox, ToString() sonucunu gösterir: "Onam eksik 3".</summary>
public class FilterOption
{
    public FilterOption(string key, string label, int count)
    {
        Key = key;
        Label = label;
        Count = count;
    }

    public string Key { get; }
    public string Label { get; }
    public int Count { get; }

    public override string ToString()
    {
        return $"{Label}  {Count}";
    }
}

/// <summary>Sağlık uyarısı satırı.</summary>
public class WarningRow
{
    public WarningRow(HealthWarning warning)
    {
        Warning = warning;
    }

    public HealthWarning Warning { get; }
    public string Description => Warning.Description;
    public bool IsBlocking => Warning.BlockedServices.Count > 0;
    public string BlockedText => IsBlocking
        ? "Verilmeyecek hizmet: " + Format.ServiceList(Warning.BlockedServices)
        : "Bilgi amaçlı, hizmet kısıtı yok";
    public string CreatedText => Format.Date(Warning.CreatedAt);
}

/// <summary>Paket satırı: kalan seans, ilerleme çubuğu ve durum rozeti.</summary>
public class PackageRow
{
    public PackageRow(ClientPackage package, DateOnly today)
    {
        Package = package;
        State = PackageRules.GetState(package, today);
    }

    public ClientPackage Package { get; }
    public PackageState State { get; }
    public string Name => Package.Name;
    public MaterialIconKind Icon => Look.Icon(Package.Service);
    public IBrush ServiceBrush => Look.Brush(Package.Service);
    public string DetailText => $"{Package.RemainingSessions} / {Package.TotalSessions} seans kaldı · Son kullanım {Format.Date(Package.ExpiryDate)}";
    public double UsedPercent => Package.TotalSessions == 0
        ? 0
        : 100.0 * (Package.TotalSessions - Package.RemainingSessions) / Package.TotalSessions;
    public string StateText => Format.Name(State);
    public bool IsActive => State == PackageState.Active;
    public bool IsEndingSoon => State == PackageState.EndingSoon;
    public bool IsInactive => State is PackageState.Expired or PackageState.Depleted;
}

/// <summary>Üyelik satırı.</summary>
public class MembershipRow
{
    public MembershipRow(ClientMembership membership, DateOnly today)
    {
        Membership = membership;
        IsActive = PackageRules.IsActive(membership, today);
    }

    public ClientMembership Membership { get; }
    public bool IsActive { get; }
    public string Name => Membership.Name;
    public string CoveredText => Format.ServiceList(Membership.CoveredServices);
    public string DetailText =>
        $"{Format.Date(Membership.StartDate)} – {Format.Date(Membership.EndDate)} · " +
        (Membership.DailyLimit is null ? "günlük sınır yok" : $"günde en fazla {Membership.DailyLimit} seans");
    public string StateText => IsActive ? "Aktif" : "Sona erdi";
}

/// <summary>Hedef satırı.</summary>
public class GoalRow
{
    public GoalRow(Goal goal)
    {
        Goal = goal;
    }

    public Goal Goal { get; }
    public string Text => Goal.Text;
    public string StatusText => Format.Name(Goal.Status);
    public string StartText => Format.Date(Goal.StartDate) + " tarihinden beri";
    public bool IsActive => Goal.Status == GoalStatus.Active;
    public bool IsAchieved => Goal.Status == GoalStatus.Achieved;
    public bool IsPaused => Goal.Status == GoalStatus.Paused;
}

/// <summary>Satış diyaloğunda bir ürün kartı (paket veya üyelik).</summary>
public class SaleOption
{
    public PackageTemplate? Package { get; set; }
    public MembershipTemplate? Membership { get; set; }
    public string Name { get; set; } = "";
    public string Detail { get; set; } = "";
    public decimal Price { get; set; }
    public string PriceText => Format.Money(Price);
}

/// <summary>Ödeme yöntemi çipi.</summary>
public class PaymentOption
{
    public PaymentOption(PaymentMethod method)
    {
        Method = method;
    }

    public PaymentMethod Method { get; }

    public override string ToString()
    {
        return Format.Name(Method);
    }
}

/// <summary>
/// Randevu satırı (günün listesi, Bugünüm kartları, takvim ayrıntı paneli).
/// Danışan, cihaz ve terapist numaradan bulunur; ekran hazır metinleri gösterir.
/// </summary>
public class AppointmentRow
{
    public AppointmentRow(StudioData data, Appointment appointment)
    {
        Appointment = appointment;
        Client = data.Clients.FirstOrDefault(c => c.Id == appointment.ClientId);
        Device = data.Devices.FirstOrDefault(d => d.Id == appointment.DeviceId);
        Therapist = data.Users.FirstOrDefault(u => u.Id == appointment.TherapistId);
    }

    public Appointment Appointment { get; }
    public Client? Client { get; }
    public Device? Device { get; }
    public User? Therapist { get; }

    public string ClientName => Client?.FullName ?? "Silinmiş danışan";
    public string Initials => Format.Initials(ClientName);
    public string StartText => Format.Time(Appointment.Start);
    public string DayText => Format.ShortDay(Appointment.Day);
    public string CheckedInText => Appointment.CheckedInAt is DateTime t ? Format.Time(t) : "–";
    public string TimeText => Format.TimeRange(Appointment);
    public string ServiceText => Format.Name(Appointment.Service);
    public string DeviceName => Device?.Name ?? "–";
    public string TherapistName => Therapist?.FullName ?? "–";
    public string DetailText => $"{ServiceText} · {DeviceName}";
    public string MinutesText => $"{Appointment.Minutes} dk";
    public MaterialIconKind Icon => Look.Icon(Appointment.Service);
    public IBrush ServiceBrush => Look.Brush(Appointment.Service);

    // Cihazda başlamış (sürmekte olan) seans "Seansta" görünür.
    public bool IsStarted => Appointment.StartedAt is not null && IsOpen;
    public string StatusText => IsStarted ? "Seansta" : Format.Name(Appointment.Status);
    public bool IsPlanned => Appointment.Status == AppointmentStatus.Planned;
    public bool IsCheckedIn => Appointment.Status == AppointmentStatus.CheckedIn;
    public bool IsCompleted => Appointment.Status == AppointmentStatus.Completed;
    public bool IsCancelled => Appointment.Status == AppointmentStatus.Cancelled;
    public bool IsNoShow => Appointment.Status == AppointmentStatus.NoShow;
    public bool IsOpen => AppointmentRules.IsOpen(Appointment);

    // Seans başlatılamıyorsa sebebi (onam eksik / engelleyen sağlık uyarısı)
    public string? StartError => Client is null ? null : AppointmentRules.CanStart(Client, Appointment.Service);
    public bool HasStartError => IsOpen && StartError is not null;
    public bool CanComplete => IsOpen && StartError is null;

    // Hizmeti engellemeyen, bilgi amaçlı uyarılar (örn. "seans boyunca yakın takip")
    public string InfoWarnings => Client is null
        ? ""
        : string.Join("\n", Client.HealthWarnings
            .Where(w => !w.BlockedServices.Contains(Appointment.Service))
            .Select(w => w.Description));
    public bool HasInfoWarnings => InfoWarnings.Length > 0;

    public string GoalText => Client?.Goals.FirstOrDefault(g => g.Status == GoalStatus.Active)?.Text is string goal
        ? "Hedef: " + goal
        : "";
    public bool HasGoal => GoalText.Length > 0;
    public bool HasNote => Appointment.Note.Length > 0;
}

/// <summary>
/// Kioskta danışanın bugünkü bir randevusu. Sadece saat, hizmet, cihaz ve terapistin adı görünür;
/// sağlık bilgisi kiosk ekranına yazılmaz.
/// </summary>
public class KioskItem
{
    public KioskItem(StudioData data, Client client, Appointment appointment, DateTime now)
    {
        Appointment = appointment;
        var row = new AppointmentRow(data, appointment);
        TimeText = row.TimeText;
        ServiceText = row.ServiceText;
        Icon = row.Icon;
        ServiceBrush = row.ServiceBrush;
        var therapist = row.Therapist;
        DetailText = therapist is null ? row.DeviceName : $"{row.DeviceName} · {therapist.FullName}";

        string? checkInError = KioskRules.CanCheckIn(appointment, now);
        CanCheckIn = checkInError is null;
        CanRate = KioskRules.CanRate(client, appointment, now);
        StatusText = appointment.Status switch
        {
            _ when CanCheckIn || CanRate => "",
            AppointmentStatus.CheckedIn => appointment.StartedAt is null ? "Girişiniz alındı" : "Seansınız sürüyor",
            AppointmentStatus.Completed => "Tamamlandı · teşekkürler",
            _ => checkInError ?? "",
        };
    }

    public Appointment Appointment { get; }
    public string TimeText { get; }
    public string ServiceText { get; }
    public string DetailText { get; }
    public MaterialIconKind Icon { get; }
    public IBrush ServiceBrush { get; }
    public bool CanCheckIn { get; }
    public bool CanRate { get; }
    public string StatusText { get; }
    public bool HasStatus => StatusText.Length > 0;
}

/// <summary>Randevu formundaki hizmet çipi.</summary>
public class ServiceOption
{
    public ServiceOption(ServiceType service)
    {
        Service = service;
    }

    public ServiceType Service { get; }

    public override string ToString()
    {
        return Format.Name(Service);
    }
}

/// <summary>Seans sonu his puanı çipi (boş = puan verilmedi).</summary>
public class ScoreOption
{
    public ScoreOption(int? score)
    {
        Score = score;
    }

    public int? Score { get; }

    public override string ToString()
    {
        return Score?.ToString() ?? "Puan yok";
    }
}

/// <summary>Ana sayfa: hizmet dağılımı listesindeki bir satır (renkli nokta, ad, yüzde).</summary>
public class ServiceMixRow
{
    public ServiceMixRow(ServiceType service, int count, int total)
    {
        Name = Format.Name(service);
        Brush = Look.Brush(service);
        Count = count;
        PercentText = total == 0 ? "%0" : $"%{Math.Round(100.0 * count / total):0}";
    }

    public string Name { get; }
    public IBrush Brush { get; }
    public int Count { get; }
    public string PercentText { get; }
}

/// <summary>
/// Ana sayfa: cihaz doluluğu satırı (ikon, ad, randevu sayısı, doluluk, çubuk).
/// Çubuk en dolu cihaza göre ölçeklenir (en dolu cihaz = tam çubuk); gerçek oran yazıda (%17).
/// </summary>
public class DeviceOccupancyRow
{
    public DeviceOccupancyRow(DeviceOccupancy o, int maxPercent)
    {
        // Sauna satırı eşli soğuk küveti de temsil eder.
        Name = o.Device.PairedDeviceId is null ? o.Device.Name : $"{o.Device.Name} + soğuk küvet";
        Icon = Look.Icon(o.Device.Type);
        Brush = Look.Brush(o.Device.Type);
        Bar = maxPercent == 0 ? 0 : 100.0 * o.Percent / maxPercent;
        ValueText = $"{o.Appointments} randevu · %{o.Percent}";
    }

    public string Name { get; }
    public MaterialIconKind Icon { get; }
    public IBrush Brush { get; }
    public double Bar { get; }
    public string ValueText { get; }
}

/// <summary>Ana sayfa: "Dikkat gerektirenler" satırı. Seviyeye göre renk (acil kırmızı, yakında sarı), türe göre ikon.</summary>
public class AlertRow
{
    public AlertRow(DashboardAlert alert)
    {
        Title = alert.Title;
        Detail = alert.Detail;
        Icon = alert.Kind switch
        {
            "device" => MaterialIconKind.Wrench,
            "consent" => MaterialIconKind.FileDocumentEditOutline,
            _ => MaterialIconKind.PackageVariantClosed,
        };
        IsAlarm = alert.Level == AlertLevel.Alarm;
    }

    public string Title { get; }
    public string Detail { get; }
    public MaterialIconKind Icon { get; }
    // Renk XAML'da stil sınıfıyla verilir (Border.alertIcon.alarm): temaya göre değişen renkler kodda okunmaz.
    public bool IsAlarm { get; }
}

/// <summary>Ayarlar: bir hizmetin varsayılan seans süresi satırı. Text kutuya yazılan değerdir (iki yönlü bağlama).</summary>
public class MinutesRow
{
    public MinutesRow(ServiceType service, int minutes)
    {
        Service = service;
        Name = Format.Name(service);
        Icon = Look.Icon(service);
        Brush = Look.Brush(service);
        Text = minutes.ToString();
    }

    public ServiceType Service { get; }
    public string Name { get; }
    public MaterialIconKind Icon { get; }
    public IBrush Brush { get; }
    public string Text { get; set; }
}

/// <summary>Ayarlar: kullanıcı listesindeki bir satır.</summary>
public class UserRow
{
    public UserRow(User user, User currentUser)
    {
        User = user;
        Name = user.Id == currentUser.Id ? $"{user.FullName} (siz)" : user.FullName;
        Initials = Format.Initials(user.FullName);
        Detail = $"{user.Username} · {Format.Name(user.Role)}";
        IsActive = user.IsActive;
        ToggleText = user.IsActive ? "Pasif yap" : "Aktif yap";
    }

    public User User { get; }
    public string Name { get; }
    public string Initials { get; }
    public string Detail { get; }
    public bool IsActive { get; }
    public string ToggleText { get; }
}

/// <summary>Ayarlar: paket veya üyelik şablonu satırı (ad, açıklama, fiyat, satışta mı).</summary>
public class TemplateRow
{
    public TemplateRow(PackageTemplate t)
    {
        Item = t;
        Name = t.Name;
        Detail = $"{Format.Name(t.Service)} · {t.SessionCount} seans · {t.ValidityDays} gün geçerli";
        PriceText = Format.Money(t.Price);
        IsActive = t.IsActive;
        Icon = Look.Icon(t.Service);
        Brush = Look.Brush(t.Service);
    }

    public TemplateRow(MembershipTemplate t)
    {
        Item = t;
        Name = t.Name;
        string limit = t.DailyLimit is int n ? $"günde en fazla {n} seans" : "günlük limit yok";
        Detail = $"{Format.ServiceList(t.CoveredServices)} · {limit}";
        PriceText = $"{Format.Money(t.MonthlyPrice)} / ay";
        IsActive = t.IsActive;
        Icon = MaterialIconKind.CardAccountDetailsStarOutline;
        Brush = Look.Brush(t.CoveredServices.Count > 0 ? t.CoveredServices[0] : ServiceType.RedLight);
    }

    public object Item { get; }        // PackageTemplate veya MembershipTemplate
    public string Name { get; }
    public string Detail { get; }
    public string PriceText { get; }
    public bool IsActive { get; }
    public string ToggleText => IsActive ? "Satıştan kaldır" : "Satışa al";
    public MaterialIconKind Icon { get; }
    public IBrush Brush { get; }
}

/// <summary>Hizmetlerin ikon ve rengi. Renk Colors.axaml'daki "Service...Brush" kaynağından okunur.</summary>
public static class Look
{
    public static MaterialIconKind Icon(ServiceType service) => service switch
    {
        ServiceType.RedLight => MaterialIconKind.LightbulbOnOutline,
        ServiceType.SaunaColdPlunge => MaterialIconKind.Fire,
        ServiceType.HydrogenWater => MaterialIconKind.WaterOutline,
        ServiceType.BreathHrv => MaterialIconKind.HeartPulse,
        _ => MaterialIconKind.Circle,
    };

    public static IBrush Brush(ServiceType service) => Resource($"Service{service}Brush");

    // Cihazın ikonu ve rengi: hizmetinkiyle aynı; soğuk küvetin kendi rengi ve kar tanesi ikonu var.
    public static MaterialIconKind Icon(DeviceType type) => type switch
    {
        DeviceType.RedLightPanel => MaterialIconKind.LightbulbOnOutline,
        DeviceType.Sauna => MaterialIconKind.Fire,
        DeviceType.ColdPlunge => MaterialIconKind.Snowflake,
        DeviceType.HydrogenStation => MaterialIconKind.WaterOutline,
        _ => MaterialIconKind.HeartPulse,
    };

    public static IBrush Brush(DeviceType type) => type switch
    {
        DeviceType.RedLightPanel => Brush(ServiceType.RedLight),
        DeviceType.Sauna => Brush(ServiceType.SaunaColdPlunge),
        DeviceType.ColdPlunge => Resource("ServiceColdPlungeBrush"),
        DeviceType.HydrogenStation => Brush(ServiceType.HydrogenWater),
        _ => Brush(ServiceType.BreathHrv),
    };

    private static IBrush Resource(string key)
    {
        if (Application.Current?.TryGetResource(key, null, out var brush) == true && brush is IBrush b)
            return b;
        return Brushes.Gray;
    }
}
