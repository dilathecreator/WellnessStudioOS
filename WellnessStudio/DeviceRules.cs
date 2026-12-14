namespace WellnessStudio;

/// <summary>
/// CİHAZ KURALLARI. AppointmentRules gibi ekran ve saat bilmez: "şu an" parametre olarak gelir, hepsi testli.
///   - Seans cihaz panelinden başlatılır (randevu saatinden en fazla 15 dk önce, randevu bitmeden).
///   - Bir cihazda (ve eşli cihazında) aynı anda tek seans sürer; terapist de aynı anda tek seans yürütür.
///   - Onam / sağlık uyarısı / hak kontrolü başlatırken de yapılır: başlayan seans tamamlanabilmeli.
///   - Seans süren cihaz bakıma alınamaz. Bakımdan çıkan cihazın kullanım sayacı sıfırlanır.
/// </summary>
public static class DeviceRules
{
    // Seans, randevu saatinden en fazla bu kadar dakika önce başlatılabilir.
    public const int EarlyStartMinutes = 15;

    /// <summary>Kaç saatlik kullanımdan sonra bakım gerekir (lamba kontrolü, su değişimi, filtre…).</summary>
    public static int ServiceIntervalHours(DeviceType type) => type switch
    {
        DeviceType.RedLightPanel => 250,
        DeviceType.Sauna => 150,
        DeviceType.ColdPlunge => 100,
        DeviceType.HydrogenStation => 80,
        _ => 300,
    };

    /// <summary>Bakıma kalan saat (eksi olabilir: bakım zamanı geçmiş).</summary>
    public static double ServiceHoursLeft(Device device)
    {
        return ServiceIntervalHours(device.Type) - device.MinutesSinceService / 60.0;
    }

    public static bool IsServiceDue(Device device) => ServiceHoursLeft(device) <= 0;

    /// <summary>Bu cihazda (veya eşli cihazında) şu an süren seans. Yoksa null.</summary>
    public static Appointment? RunningSession(StudioData data, Device device)
    {
        var ids = AppointmentRules.OccupiedDevices(data, device.Id);
        return data.Appointments.FirstOrDefault(a => a.StartedAt is not null && AppointmentRules.IsOpen(a) &&
                                                     ids.Contains(a.DeviceId));
    }

    /// <summary>
    /// Cihazda başlatılmayı bekleyen seans: bugünkü, açık, henüz başlamamış ve başlatma penceresinde olan
    /// (randevudan 15 dk önce – randevu bitişi) ilk randevu. Danışanı "geldi" olan önce gelir.
    /// </summary>
    public static Appointment? WaitingSession(StudioData data, Device device, DateTime now)
    {
        return data.Appointments
            .Where(a => a.DeviceId == device.Id && AppointmentRules.IsOpen(a) && a.StartedAt is null &&
                        now >= a.Start.AddMinutes(-EarlyStartMinutes) && now < a.End)
            .OrderBy(a => a.Status == AppointmentStatus.CheckedIn ? 0 : 1)
            .ThenBy(a => a.Start)
            .FirstOrDefault();
    }

    /// <summary>Bugün, şu andan sonra başlayacak ilk randevu (soğuk küvet için eşli saunanınki).</summary>
    public static Appointment? NextAppointment(StudioData data, Device device, DateTime now)
    {
        var today = DateOnly.FromDateTime(now);
        var ids = AppointmentRules.OccupiedDevices(data, device.Id);
        return data.Appointments
            .Where(a => ids.Contains(a.DeviceId) && a.Day == today && AppointmentRules.IsOpen(a) &&
                        a.StartedAt is null && a.Start > now)
            .OrderBy(a => a.Start)
            .FirstOrDefault();
    }

    /// <summary>Kartın anlık durumu.</summary>
    public static DeviceState StateOf(StudioData data, Device device, DateTime now)
    {
        if (device.Status == DeviceStatus.Maintenance)
            return DeviceState.Maintenance;
        var running = RunningSession(data, device);
        if (running is not null)
            return Remaining(running, now) < TimeSpan.Zero ? DeviceState.Overtime : DeviceState.InSession;
        if (WaitingSession(data, device, now) is not null)
            return DeviceState.Waiting;
        return DeviceState.Ready;
    }

    /// <summary>Seansın bitmesine kalan süre (eksi = süre aşıldı).</summary>
    public static TimeSpan Remaining(Appointment session, DateTime now)
    {
        var started = session.StartedAt ?? session.Start;
        return started.AddMinutes(session.Minutes) - now;
    }

    /// <summary>Geçen sürenin oranı: 0 (yeni başladı) … 1 (süre doldu).</summary>
    public static double Progress(Appointment session, DateTime now)
    {
        var started = session.StartedAt ?? session.Start;
        double ratio = (now - started).TotalMinutes / session.Minutes;
        return Math.Clamp(ratio, 0, 1);
    }

    /// <summary>
    /// Seans başlatılabilir mi? Sorun yoksa null, varsa kullanıcıya gösterilecek mesaj.
    /// (Onam, sağlık uyarısı ve hak kontrolü burada da yapılır: başlayan seans sonunda tamamlanabilmeli.)
    /// </summary>
    public static string? CanStartSession(StudioData data, Appointment a, DateTime now)
    {
        if (!AppointmentRules.IsOpen(a))
            return "Bu randevu sonuçlanmış.";
        if (a.StartedAt is not null)
            return "Seans zaten başladı.";
        if (now < a.Start.AddMinutes(-EarlyStartMinutes))
            return $"Seans en erken saat {Format.Time(a.Start.AddMinutes(-EarlyStartMinutes))} itibarıyla başlatılabilir.";
        if (now >= a.End)
            return "Randevu saati geçti. Takvimden 'gelmedi' işaretleyin veya yeni randevu verin.";

        foreach (int id in AppointmentRules.OccupiedDevices(data, a.DeviceId))
        {
            var device = data.Devices.FirstOrDefault(d => d.Id == id);
            if (device is null)
                continue;
            if (device.Status == DeviceStatus.Maintenance)
                return $"{device.Name} bakımda.";
            var running = RunningSession(data, device);
            if (running is not null && running.Id != a.Id)
                return $"{device.Name} cihazında şu an başka bir seans sürüyor.";
        }

        var client = data.Clients.FirstOrDefault(c => c.Id == a.ClientId);
        if (client is null)
            return "Danışan bulunamadı.";
        string? startError = AppointmentRules.CanStart(client, a.Service);
        if (startError is not null)
            return startError;

        var entitlement = AppointmentRules.ResolveForCompletion(data, client, a);
        if (!entitlement.IsAllowed)
            return entitlement.Error;

        bool therapistBusy = data.Appointments.Any(x => x.Id != a.Id && x.TherapistId == a.TherapistId &&
                                                        x.StartedAt is not null && AppointmentRules.IsOpen(x));
        if (therapistBusy)
            return "Terapistin şu an süren başka bir seansı var. Önce onu bitirin.";

        return null;
    }

    /// <summary>Seansı başlatır. Danışan "geldi" işaretlenmemişse otomatik işaretlenir.</summary>
    public static string? StartSession(StudioData data, Appointment a, DateTime now)
    {
        string? error = CanStartSession(data, a, now);
        if (error is not null)
            return error;
        if (a.Status == AppointmentStatus.Planned)
            AppointmentRules.CheckIn(a, now);
        a.StartedAt = now;
        return null;
    }

    /// <summary>Yanlışlıkla başlatılan seansı geri alır (randevu "geldi" durumunda kalır, hak düşmez).</summary>
    public static string? UndoStart(Appointment a)
    {
        if (a.StartedAt is null || !AppointmentRules.IsOpen(a))
            return "Geri alınacak, süren bir seans yok.";
        a.StartedAt = null;
        return null;
    }

    /// <summary>Seansın gerçek süresi (dakika). Cihazdan başlatılmadıysa randevu süresi kullanılır.</summary>
    public static int ActualMinutes(Appointment a)
    {
        if (a.StartedAt is DateTime started && a.CompletedAt is DateTime completed)
            return Math.Max(1, (int)Math.Round((completed - started).TotalMinutes));
        return a.Minutes;
    }

    /// <summary>Tamamlanan seansın süresini cihazın (ve eşli cihazın) kullanım sayacına ekler.</summary>
    public static void AddUsage(StudioData data, Appointment a)
    {
        int minutes = ActualMinutes(a);
        foreach (int id in AppointmentRules.OccupiedDevices(data, a.DeviceId))
        {
            var device = data.Devices.FirstOrDefault(d => d.Id == id);
            if (device is not null)
                device.MinutesSinceService += minutes;
        }
    }

    /// <summary>Bakım kararından etkilenen randevular: bu cihaz / eşli cihaz için şu andan sonraki açık randevular.</summary>
    public static List<Appointment> AffectedAppointments(StudioData data, Device device, DateTime now)
    {
        var ids = AppointmentRules.OccupiedDevices(data, device.Id);
        return data.Appointments
            .Where(a => ids.Contains(a.DeviceId) && AppointmentRules.IsOpen(a) && a.End > now)
            .OrderBy(a => a.Start)
            .ToList();
    }

    public static string? StartMaintenance(StudioData data, Device device, string note, DateTime now)
    {
        if (device.Status == DeviceStatus.Maintenance)
            return "Cihaz zaten bakımda.";
        if (RunningSession(data, device) is not null)
            return "Seans süren cihaz bakıma alınamaz. Önce seansı bitirin.";
        device.Status = DeviceStatus.Maintenance;
        device.MaintenanceSince = now;
        device.MaintenanceNote = note.Trim();
        return null;
    }

    public static string? EndMaintenance(Device device, DateTime now)
    {
        if (device.Status != DeviceStatus.Maintenance)
            return "Cihaz bakımda değil.";
        device.Status = DeviceStatus.Available;
        device.MaintenanceSince = null;
        device.MaintenanceNote = "";
        device.LastServiceAt = now;
        device.MinutesSinceService = 0;
        return null;
    }

    /// <summary>O gün cihazın açık saatlerinin yüzde kaçı randevuyla dolu (iptal / gelmedi hariç, eşli cihaz dahil).</summary>
    public static int OccupancyPercent(StudioData data, Device device, DateOnly day)
    {
        var ids = AppointmentRules.OccupiedDevices(data, device.Id);
        int busy = data.Appointments
            .Where(a => a.Day == day && ids.Contains(a.DeviceId) && AppointmentRules.IsActive(a))
            .Sum(a => a.Minutes);
        int open = (AppointmentRules.CloseHour - AppointmentRules.OpenHour) * 60;
        return (int)Math.Round(Math.Min(100.0, 100.0 * busy / open));
    }
}
