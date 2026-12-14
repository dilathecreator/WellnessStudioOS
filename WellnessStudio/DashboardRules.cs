namespace WellnessStudio;

/// <summary>Bir haftanın özeti (Pazartesi başlar): gelir, seans sayısı, ortalama his puanı.</summary>
public class WeekSummary
{
    public DateOnly WeekStart { get; set; }
    public decimal Revenue { get; set; }
    public int Sessions { get; set; }
    public double? AverageScore { get; set; }
}

/// <summary>Bugünün randevu özeti.</summary>
public class TodaySummary
{
    public int Total { get; set; }        // iptal edilmemiş bütün randevular (gelmeyenler dahil)
    public int Completed { get; set; }
    public int Open { get; set; }         // planlı veya gelmiş, henüz tamamlanmamış
    public int NoShow { get; set; }
    public int OccupancyPercent { get; set; }
}

/// <summary>Bir cihazın önümüzdeki 7 gündeki randevu sayısı ve ortalama doluluğu.</summary>
public class DeviceOccupancy
{
    public Device Device { get; set; } = new();
    public int Appointments { get; set; }
    public int Percent { get; set; }
}

public enum AlertLevel
{
    Alarm = 1,     // hemen ilgilenilmeli
    Warning = 2,   // yakında
}

/// <summary>Ana sayfadaki "Dikkat gerektirenler" listesinin bir satırı.</summary>
public class DashboardAlert
{
    public AlertLevel Level { get; set; }
    public string Kind { get; set; } = "";     // "device", "consent", "package"
    public string Title { get; set; } = "";
    public string Detail { get; set; } = "";
}

/// <summary>
/// ANA SAYFA (yönetici paneli) HESAPLARI.
/// Diğer kural sınıfları gibi ekran ve saat bilmez: "bugün / şu an" parametre olarak gelir, hepsi testli.
/// Kaynaklar: gelir = danışanların ödemeleri, seans ve his puanı = danışanların seans geçmişi (History),
/// doluluk ve bugünkü sayılar = randevular.
/// </summary>
public static class DashboardRules
{
    public const int TrendWeeks = 12;
    public const int RecentDays = 30;
    public const int OccupancyDays = 7;
    // Bakıma bu kadar saat (veya daha az) kaldıysa uyarı verilir.
    public const int ServiceSoonHours = 24;

    /// <summary>Günün içinde bulunduğu haftanın pazartesisi.</summary>
    public static DateOnly WeekStart(DateOnly day)
    {
        int sinceMonday = ((int)day.DayOfWeek + 6) % 7;   // Pazartesi 0 … Pazar 6
        return day.AddDays(-sinceMonday);
    }

    /// <summary>from (dahil) – to (dahil) arasındaki ödemelerin toplamı.</summary>
    public static decimal Revenue(StudioData data, DateOnly from, DateOnly to)
    {
        return data.Clients
            .SelectMany(c => c.Payments)
            .Where(p => InRange(DateOnly.FromDateTime(p.PaidAt), from, to))
            .Sum(p => p.Amount);
    }

    /// <summary>
    /// Bu ayın başından bugüne gelir ve geçen ayın AYNI dönemi (1'i – aynı gün).
    /// Ayın 12'sinde bu ayın 12 gününü geçen ayın tamamıyla karşılaştırmak yanıltıcı olurdu.
    /// Geçen ay daha kısaysa (31 Mart → 28 Şubat) geçen ayın son günü alınır.
    /// </summary>
    public static (decimal Current, decimal Previous) MonthToDate(StudioData data, DateOnly today)
    {
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var previousStart = monthStart.AddMonths(-1);
        int previousDays = DateTime.DaysInMonth(previousStart.Year, previousStart.Month);
        var previousEnd = previousStart.AddDays(Math.Min(today.Day, previousDays) - 1);
        return (Revenue(data, monthStart, today), Revenue(data, previousStart, previousEnd));
    }

    /// <summary>Yüzde değişim. Önceki değer 0 ise karşılaştırma yapılamaz (null).</summary>
    public static int? PercentChange(decimal current, decimal previous)
    {
        if (previous == 0)
            return null;
        return (int)Math.Round((current - previous) / previous * 100, MidpointRounding.AwayFromZero);
    }

    /// <summary>from – to (dahil) arasında tamamlanmış seanslar (bütün danışanlar).</summary>
    public static List<SessionRecord> Sessions(StudioData data, DateOnly from, DateOnly to)
    {
        return data.Clients
            .SelectMany(c => c.History)
            .Where(h => InRange(DateOnly.FromDateTime(h.Date), from, to))
            .ToList();
    }

    /// <summary>Ortalama his puanı (puan verilmemiş seanslar sayılmaz). Hiç puan yoksa null.</summary>
    public static double? AverageScore(List<SessionRecord> sessions)
    {
        var scores = sessions.Where(s => s.Score is not null).Select(s => (double)s.Score!.Value).ToList();
        return scores.Count > 0 ? Math.Round(scores.Average(), 2) : null;
    }

    /// <summary>Seansların yüzde kaçına his puanı verilmiş.</summary>
    public static int ScoredPercent(List<SessionRecord> sessions)
    {
        if (sessions.Count == 0)
            return 0;
        return (int)Math.Round(100.0 * sessions.Count(s => s.Score is not null) / sessions.Count);
    }

    /// <summary>Son "weeks" hafta (bu hafta dahil, bu hafta bugüne kadar) haftalık özet.</summary>
    public static List<WeekSummary> Weekly(StudioData data, DateOnly today, int weeks = TrendWeeks)
    {
        var first = WeekStart(today).AddDays(-7 * (weeks - 1));
        var result = new List<WeekSummary>();
        for (int i = 0; i < weeks; i++)
        {
            var start = first.AddDays(7 * i);
            var end = start.AddDays(6) < today ? start.AddDays(6) : today;
            var sessions = Sessions(data, start, end);
            result.Add(new WeekSummary
            {
                WeekStart = start,
                Revenue = Revenue(data, start, end),
                Sessions = sessions.Count,
                AverageScore = AverageScore(sessions),
            });
        }
        return result;
    }

    /// <summary>Hizmetlere göre seans sayısı. Bütün hizmetler listede olur (seansı olmayan 0).</summary>
    public static Dictionary<ServiceType, int> ServiceMix(List<SessionRecord> sessions)
    {
        return Enum.GetValues<ServiceType>().ToDictionary(s => s, s => sessions.Count(h => h.Service == s));
    }

    /// <summary>Son "days" günde en az bir seansı olan danışan sayısı.</summary>
    public static int ActiveClients(StudioData data, DateOnly today, int days = RecentDays)
    {
        var from = today.AddDays(-(days - 1));
        return data.Clients.Count(c => c.History.Any(h => InRange(DateOnly.FromDateTime(h.Date), from, today)));
    }

    /// <summary>Bu ay kaydolan danışan sayısı.</summary>
    public static int NewClientsThisMonth(StudioData data, DateOnly today)
    {
        return data.Clients.Count(c => c.CreatedAt.Year == today.Year && c.CreatedAt.Month == today.Month &&
                                       DateOnly.FromDateTime(c.CreatedAt) <= today);
    }

    /// <summary>
    /// Doluluğu hesaplanan cihazlar. Soğuk küvet saunayla eşli olduğu için ayrıca sayılmaz
    /// (yoksa aynı sauna seansı iki kez sayılır).
    /// </summary>
    public static List<Device> MainDevices(StudioData data)
    {
        var paired = data.Devices.Where(d => d.PairedDeviceId is not null).Select(d => d.PairedDeviceId!.Value).ToHashSet();
        return data.Devices.Where(d => !paired.Contains(d.Id)).ToList();
    }

    /// <summary>Stüdyonun o günkü doluluğu: ana cihazların doluluk ortalaması.</summary>
    public static int StudioOccupancy(StudioData data, DateOnly day)
    {
        var devices = MainDevices(data);
        if (devices.Count == 0)
            return 0;
        return (int)Math.Round(devices.Average(d => DeviceRules.OccupancyPercent(data, d, day)));
    }

    public static TodaySummary Today(StudioData data, DateOnly today)
    {
        var list = data.Appointments.Where(a => a.Day == today && a.Status != AppointmentStatus.Cancelled).ToList();
        return new TodaySummary
        {
            Total = list.Count,
            Completed = list.Count(a => a.Status == AppointmentStatus.Completed),
            Open = list.Count(AppointmentRules.IsOpen),
            NoShow = list.Count(a => a.Status == AppointmentStatus.NoShow),
            OccupancyPercent = StudioOccupancy(data, today),
        };
    }

    /// <summary>
    /// Ana cihazların bugün ve sonraki 6 gündeki ortalama doluluğu (verilmiş randevulara göre), en dolu en üstte.
    /// Geçmişe değil ileriye bakar: yönetici hangi cihazın boş kaldığını görüp kampanya / personel planı yapabilir.
    /// </summary>
    public static List<DeviceOccupancy> WeekOccupancy(StudioData data, DateOnly today, int days = OccupancyDays)
    {
        return MainDevices(data)
            .Select(d => new DeviceOccupancy
            {
                Device = d,
                Appointments = data.Appointments.Count(a => a.DeviceId == d.Id && AppointmentRules.IsActive(a) &&
                                                            a.Day >= today && a.Day < today.AddDays(days)),
                Percent = (int)Math.Round(Enumerable.Range(0, days)
                    .Average(i => DeviceRules.OccupancyPercent(data, d, today.AddDays(i)))),
            })
            .OrderByDescending(o => o.Percent)
            .ThenByDescending(o => o.Appointments)
            .ToList();
    }

    /// <summary>
    /// Dikkat gerektirenler, önce acil olanlar:
    ///   - bakımdaki cihaz, bakım zamanı gelmiş / yaklaşmış cihaz
    ///   - önümüzdeki 7 günde randevusu olan ama onamı eksik danışan
    ///   - bitmek üzere olan paket (≤ 2 seans veya ≤ 7 gün; aynı hizmette başka kullanılabilir paketi yoksa)
    /// </summary>
    public static List<DashboardAlert> Alerts(StudioData data, DateTime now)
    {
        var today = DateOnly.FromDateTime(now);
        var alerts = new List<DashboardAlert>();

        foreach (var d in data.Devices)
        {
            double hoursLeft = DeviceRules.ServiceHoursLeft(d);
            if (d.Status == DeviceStatus.Maintenance)
                alerts.Add(new DashboardAlert
                {
                    Level = AlertLevel.Alarm, Kind = "device", Title = d.Name,
                    Detail = string.IsNullOrWhiteSpace(d.MaintenanceNote) ? "Bakımda" : $"Bakımda · {d.MaintenanceNote}",
                });
            else if (hoursLeft <= 0)
                alerts.Add(new DashboardAlert
                {
                    Level = AlertLevel.Alarm, Kind = "device", Title = d.Name, Detail = "Bakım zamanı geldi",
                });
            else if (hoursLeft <= ServiceSoonHours)
                alerts.Add(new DashboardAlert
                {
                    Level = AlertLevel.Warning, Kind = "device", Title = d.Name,
                    Detail = $"Bakıma {Math.Ceiling(hoursLeft):0} saat kullanım kaldı",
                });
        }

        var weekEnd = today.AddDays(7);
        foreach (var client in data.Clients.Where(c => !c.ConsentComplete))
        {
            var next = data.Appointments
                .Where(a => a.ClientId == client.Id && AppointmentRules.IsOpen(a) && a.End > now && a.Day <= weekEnd)
                .OrderBy(a => a.Start)
                .FirstOrDefault();
            if (next is not null)
                alerts.Add(new DashboardAlert
                {
                    Level = AlertLevel.Alarm, Kind = "consent", Title = client.FullName,
                    Detail = $"Onam eksik · randevu {Format.ShortDay(next.Day)} {Format.Time(next.Start)}",
                });
        }

        foreach (var client in data.Clients)
        {
            foreach (var p in client.Packages.Where(p => PackageRules.IsEndingSoon(p, today)).OrderBy(p => p.ExpiryDate))
            {
                // Aynı hizmette rahat kullanılabilen başka paketi varsa uyarıya gerek yok.
                bool hasOther = client.Packages.Any(o => o != p && o.Service == p.Service &&
                                                         PackageRules.IsUsable(o, today) && !PackageRules.IsEndingSoon(o, today));
                if (hasOther)
                    continue;
                int days = PackageRules.DaysLeft(p, today);
                string left = p.RemainingSessions <= PackageRules.EndingSoonSessions
                    ? $"{p.RemainingSessions} seans kaldı"
                    : days == 0 ? "bugün bitiyor" : $"{days} gün kaldı";
                alerts.Add(new DashboardAlert
                {
                    Level = AlertLevel.Warning, Kind = "package", Title = client.FullName, Detail = $"{p.Name} · {left}",
                });
            }
        }

        return alerts.OrderBy(a => a.Level).ToList();   // sıralama kararlı: aynı seviyede ekleme sırası korunur
    }

    private static bool InRange(DateOnly day, DateOnly from, DateOnly to) => day >= from && day <= to;
}
