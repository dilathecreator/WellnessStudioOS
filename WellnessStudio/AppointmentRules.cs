namespace WellnessStudio;

/// <summary>
/// RANDEVU KURALLARI. PackageRules gibi bunlar da ekran ve saat bilmez: "şu an" parametre olarak gelir,
/// bu yüzden hepsi birim testli.
///   - Aynı cihaz veya aynı terapist için saatleri kesişen iki randevu olamaz (iptal / gelmedi hariç).
///   - Sauna randevusu eşli soğuk küveti de aynı saatte dolu sayar; tek seans düşer.
///   - Bakımdaki cihaza randevu verilemez. Stüdyo 09:00–21:00 arası açık.
///   - Paketsiz / üyeliksiz randevu verilemez.
///   - Onam eksikse veya hizmeti engelleyen sağlık uyarısı varsa seans tamamlanamaz.
///   - Cihazda başlamış seans iptal edilemez, saati / cihazı değiştirilemez (bkz. DeviceRules).
/// </summary>
public static class AppointmentRules
{
    public const int OpenHour = 9;
    public const int CloseHour = 21;
    public const int SlotMinutes = 15;

    /// <summary>Hizmetin hangi tür cihazda verildiği. (Soğuk küvet tek başına randevu almaz, saunayla eşlidir.)</summary>
    public static DeviceType DeviceTypeFor(ServiceType service) => service switch
    {
        ServiceType.RedLight => DeviceType.RedLightPanel,
        ServiceType.SaunaColdPlunge => DeviceType.Sauna,
        ServiceType.HydrogenWater => DeviceType.HydrogenStation,
        _ => DeviceType.BreathRoom,
    };

    /// <summary>Ayarlardaki varsayılan seans süresi.</summary>
    public static int DefaultMinutes(StudioData data, ServiceType service)
    {
        if (data.Settings.SessionMinutes.TryGetValue(service, out int minutes) && minutes > 0)
            return minutes;
        return 30;
    }

    /// <summary>Bu hizmete randevu verilebilecek (bakımda olmayan) cihazlar.</summary>
    public static List<Device> DevicesFor(StudioData data, ServiceType service)
    {
        var type = DeviceTypeFor(service);
        return data.Devices.Where(d => d.Type == type && d.Status == DeviceStatus.Available).ToList();
    }

    /// <summary>İptal edilen ve gelinmeyen randevular takvimde yer kaplamaz.</summary>
    public static bool IsActive(Appointment a) => a.Status is not (AppointmentStatus.Cancelled or AppointmentStatus.NoShow);

    /// <summary>Henüz sonuçlanmamış randevu (planlandı veya danışan geldi).</summary>
    public static bool IsOpen(Appointment a) => a.Status is AppointmentStatus.Planned or AppointmentStatus.CheckedIn;

    public static bool Overlaps(DateTime aStart, DateTime aEnd, DateTime bStart, DateTime bEnd) => aStart < bEnd && bStart < aEnd;

    /// <summary>Bu cihaza verilen randevunun dolu saydığı cihazlar: kendisi + eşli cihaz (sauna → soğuk küvet).</summary>
    public static List<int> OccupiedDevices(StudioData data, int deviceId)
    {
        var ids = new List<int> { deviceId };
        var device = data.Devices.FirstOrDefault(d => d.Id == deviceId);
        if (device?.PairedDeviceId is int paired)
            ids.Add(paired);
        foreach (var other in data.Devices)
            if (other.PairedDeviceId == deviceId)
                ids.Add(other.Id);
        return ids;
    }

    /// <summary>
    /// Randevu formundaki tüm kontroller. Boş liste = kaydedilebilir.
    /// candidate.Id 0 ise yeni randevu, değilse var olan randevunun düzenlenmiş hali.
    /// </summary>
    public static List<string> Validate(StudioData data, Appointment candidate, DateTime now)
    {
        var errors = new List<string>();
        var client = data.Clients.FirstOrDefault(c => c.Id == candidate.ClientId);
        var therapist = data.Users.FirstOrDefault(u => u.Id == candidate.TherapistId && u.Role == UserRole.Therapist);
        var device = data.Devices.FirstOrDefault(d => d.Id == candidate.DeviceId);

        if (client is null)
            errors.Add("Danışan seçin.");
        if (therapist is null)
            errors.Add("Terapist seçin.");
        if (device is null)
            errors.Add("Cihaz seçin.");
        if (client is null || therapist is null || device is null)
            return errors;

        if (device.Type != DeviceTypeFor(candidate.Service))
            errors.Add($"{device.Name} bu hizmet için uygun değil.");
        foreach (int id in OccupiedDevices(data, device.Id))
        {
            var d = data.Devices.First(x => x.Id == id);
            if (d.Status == DeviceStatus.Maintenance)
                errors.Add($"{d.Name} bakımda; bu saate randevu verilemez.");
        }

        if (candidate.Minutes < 5 || candidate.Minutes > 180)
            errors.Add("Seans süresi 5 ile 180 dakika arasında olmalı.");
        var open = candidate.Start.Date.AddHours(OpenHour);
        var close = candidate.Start.Date.AddHours(CloseHour);
        if (candidate.Start < open || candidate.End > close)
            errors.Add($"Randevu {OpenHour:00}:00 – {CloseHour:00}:00 arasında olmalı.");

        // Geçmişe randevu verilemez (düzenlemede saat değişmediyse sorun değil).
        var original = data.Appointments.FirstOrDefault(a => a.Id == candidate.Id);
        if (candidate.Start < now && (original is null || original.Start != candidate.Start))
            errors.Add("Geçmiş bir saate randevu verilemez.");
        // Cihazda başlamış seansın saati, süresi ve cihazı değiştirilemez.
        if (original?.StartedAt is not null &&
            (original.Start != candidate.Start || original.Minutes != candidate.Minutes || original.DeviceId != candidate.DeviceId))
            errors.Add("Seans başladı; saati, süresi veya cihazı değiştirilemez.");

        var blocking = BlockingWarning(client, candidate.Service);
        if (blocking is not null)
            errors.Add($"Sağlık uyarısı nedeniyle bu hizmet verilemez: {blocking.Description}");

        errors.AddRange(Conflicts(data, candidate));

        var entitlement = CheckEntitlement(data, client, candidate);
        if (!entitlement.IsAllowed)
            errors.Add(entitlement.Error!);
        return errors;
    }

    /// <summary>Cihaz, terapist ve danışan çakışmaları.</summary>
    public static List<string> Conflicts(StudioData data, Appointment candidate)
    {
        var errors = new List<string>();
        var occupied = OccupiedDevices(data, candidate.DeviceId);

        foreach (var other in data.Appointments)
        {
            if (other.Id == candidate.Id || !IsActive(other) ||
                !Overlaps(candidate.Start, candidate.End, other.Start, other.End))
                continue;

            string range = Format.TimeRange(other);
            if (OccupiedDevices(data, other.DeviceId).Intersect(occupied).Any())
            {
                string name = data.Devices.FirstOrDefault(d => d.Id == other.DeviceId)?.Name ?? "Cihaz";
                errors.Add(other.DeviceId == candidate.DeviceId
                    ? $"{name} bu saatte dolu ({range})."
                    : $"Eşli cihaz bu saatte dolu: {name} ({range}).");
            }
            if (other.TherapistId == candidate.TherapistId)
            {
                string name = data.Users.FirstOrDefault(u => u.Id == other.TherapistId)?.FullName ?? "Terapist";
                errors.Add($"{name} bu saatte başka bir seansta ({range}).");
            }
            if (other.ClientId == candidate.ClientId)
                errors.Add($"Danışanın bu saatte başka bir randevusu var ({range}).");
        }
        return errors.Distinct().ToList();
    }

    /// <summary>Danışanın, bu hizmeti engelleyen ilk sağlık uyarısı (yoksa null).</summary>
    public static HealthWarning? BlockingWarning(Client client, ServiceType service)
    {
        return client.HealthWarnings.FirstOrDefault(w => w.BlockedServices.Contains(service));
    }

    private static bool CoveredByMembership(Client client, ServiceType service, DateOnly day)
    {
        return client.Memberships.Any(m => PackageRules.IsActive(m, day) && m.CoveredServices.Contains(service));
    }

    /// <summary>
    /// Randevu için hak var mı? PackageRules.Resolve kullanılır; ek olarak paketteki kalan seanslar
    /// danışanın diğer açık randevularına ayrılmışsa (rezerve) yeni randevu verilmez.
    /// </summary>
    public static Entitlement CheckEntitlement(StudioData data, Client client, Appointment candidate)
    {
        var day = candidate.Day;
        var others = data.Appointments.Where(a => a.ClientId == client.Id && a.Id != candidate.Id).ToList();

        // O gün üyelikle alınan (veya alınacak) seans sayısı → üyeliğin günlük sınırı için
        int membershipToday = others.Count(a => a.Day == day && IsActive(a) &&
            (a.Status == AppointmentStatus.Completed
                ? a.UsedMembershipId is not null
                : CoveredByMembership(client, a.Service, day)));

        var result = PackageRules.Resolve(client, candidate.Service, day, membershipToday);
        if (result.Package is null)
            return result;   // üyelik bulundu ya da hiç hak yok

        int reserved = others.Count(a => IsOpen(a) && a.Service == candidate.Service &&
                                         !CoveredByMembership(client, a.Service, a.Day));
        int remaining = client.Packages
            .Where(p => p.Service == candidate.Service && PackageRules.IsUsable(p, day))
            .Sum(p => p.RemainingSessions);
        if (remaining - reserved >= 1)
            return result;

        return new Entitlement { Error = "Paketteki kalan seanslar başka randevulara ayrılmış. Yeni paket satın." };
    }

    /// <summary>Seans başlatılabilir / tamamlanabilir mi? Onam ve sağlık uyarısı kontrolü. Sorun yoksa null.</summary>
    public static string? CanStart(Client client, ServiceType service)
    {
        if (!client.ConsentComplete)
            return "Onam eksik (KVKK ve risk formu). Onam tamamlanmadan seans başlatılamaz.";
        var blocking = BlockingWarning(client, service);
        if (blocking is not null)
            return $"Sağlık uyarısı: {blocking.Description}. Bu hizmet verilemez.";
        return null;
    }

    // ---------------------------------------------------------------- Durum değişiklikleri
    // Her metot başarılıysa null, değilse kullanıcıya gösterilecek hata mesajını döndürür.

    /// <summary>Danışan geldi (resepsiyondan; kiosktan giriş için bkz. KioskRules.CheckIn).</summary>
    public static string? CheckIn(Appointment a, DateTime now)
    {
        if (a.Status != AppointmentStatus.Planned)
            return "Sadece planlanmış randevuya 'geldi' işaretlenebilir.";
        a.Status = AppointmentStatus.CheckedIn;
        a.CheckedInAt = now;
        return null;
    }

    /// <summary>
    /// Seansı tamamlar: hak yeniden çözülür (önce üyelik, yoksa bitişi en yakın paket), paketse 1 seans düşer,
    /// danışanın geçmişine seans kaydı eklenir.
    /// </summary>
    public static string? Complete(StudioData data, Appointment a, int? score, DateTime now)
    {
        if (!IsOpen(a))
            return "Bu randevu zaten sonuçlanmış.";
        // Cihazdan erken başlatılan seans (en fazla 15 dk önce) randevu saatinden önce de bitebilir.
        if (now < a.Start && a.StartedAt is null)
            return "Randevu saati gelmeden seans tamamlanamaz.";
        var client = data.Clients.FirstOrDefault(c => c.Id == a.ClientId);
        if (client is null)
            return "Danışan bulunamadı.";
        string? startError = CanStart(client, a.Service);
        if (startError is not null)
            return startError;

        var entitlement = ResolveForCompletion(data, client, a);
        if (!entitlement.IsAllowed)
            return entitlement.Error;

        PackageRules.Consume(entitlement, a.Day);
        a.UsedPackageId = entitlement.Package?.Id;
        a.UsedMembershipId = entitlement.Membership?.Id;
        a.Status = AppointmentStatus.Completed;
        a.CompletedAt = now;
        DeviceRules.AddUsage(data, a);   // cihazın bakım sayacı
        client.History.Add(new SessionRecord { Date = a.Start, Service = a.Service, Score = score });
        return null;
    }

    /// <summary>
    /// Seans tamamlanınca hangi haktan düşüleceği (tamamlama penceresinde önceden gösterilir).
    /// Günlük sınır için o gün üyelikle TAMAMLANMIŞ seanslar sayılır.
    /// </summary>
    public static Entitlement ResolveForCompletion(StudioData data, Client client, Appointment a)
    {
        int membershipToday = data.Appointments.Count(x => x.Id != a.Id && x.ClientId == client.Id &&
            x.Day == a.Day && x.Status == AppointmentStatus.Completed && x.UsedMembershipId is not null);
        return PackageRules.Resolve(client, a.Service, a.Day, membershipToday);
    }

    public static string? Cancel(Appointment a)
    {
        if (!IsOpen(a))
            return "Sonuçlanmış randevu iptal edilemez.";
        if (a.StartedAt is not null)
            return "Seans başladı; iptal edilemez. Cihaz panelinden başlatmayı geri alabilirsiniz.";
        a.Status = AppointmentStatus.Cancelled;
        return null;
    }

    public static string? MarkNoShow(Appointment a, DateTime now)
    {
        if (!IsOpen(a))
            return "Bu randevu zaten sonuçlanmış.";
        if (now < a.Start)
            return "Randevu saati gelmeden 'gelmedi' işaretlenemez.";
        if (a.StartedAt is not null)
            return "Seans başladı; 'gelmedi' işaretlenemez.";
        a.Status = AppointmentStatus.NoShow;
        return null;
    }
}
