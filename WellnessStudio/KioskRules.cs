namespace WellnessStudio;

/// <summary>
/// KİOSK KURALLARI. Danışan stüdyo girişindeki ekranda telefon numarasını yazar; bugünkü randevusuna giriş yapar
/// veya biten seansını puanlar. Diğer kurallar gibi "şu an" parametre olarak gelir, hepsi testli.
///   - Giriş, randevudan en fazla 60 dk önce açılır; randevu bitince kapanır.
///   - Kiosk danışanın sağlık bilgisini ve telefonunu ekrana yazmaz; adı "Ayşe Y." biçiminde görünür.
///   - Onam eksikse veya sağlık uyarısı hizmeti engelliyorsa giriş yine alınır ama "resepsiyona uğrayın" denir.
///   - Bugün tamamlanan ve henüz puanlanmamış seans kiosktan puanlanabilir.
///   - Kiosktan çıkış yönetici PIN'i ister (varsayılan 1234).
/// </summary>
public static class KioskRules
{
    public const int CheckInOpensMinutes = 60;

    /// <summary>Telefonu (biçimi ne olursa olsun) danışana çevirir. Bulunamazsa null.</summary>
    public static Client? FindClient(StudioData data, string? phone)
    {
        string? normalized = ClientRules.NormalizePhone(phone);
        if (normalized is null)
            return null;
        return data.Clients.FirstOrDefault(c => c.Phone == normalized);
    }

    /// <summary>Kioskta görünen ad: "Ayşe Y." (soyadın tamamı ortak alanda yazılmaz).</summary>
    public static string DisplayName(Client client)
    {
        return client.LastName.Length > 0 ? $"{client.FirstName} {client.LastName[0]}." : client.FirstName;
    }

    /// <summary>Danışanın kioskta gösterilecek bugünkü randevuları (iptal / gelmedi hariç), saat sırasıyla.</summary>
    public static List<Appointment> TodaysAppointments(StudioData data, Client client, DateTime now)
    {
        var today = DateOnly.FromDateTime(now);
        return data.Appointments
            .Where(a => a.ClientId == client.Id && a.Day == today && AppointmentRules.IsActive(a))
            .OrderBy(a => a.Start)
            .ToList();
    }

    /// <summary>Kiosktan giriş yapılabilir mi? Sorun yoksa null, varsa danışana gösterilecek mesaj.</summary>
    public static string? CanCheckIn(Appointment a, DateTime now)
    {
        if (a.Status == AppointmentStatus.CheckedIn)
            return "Girişiniz zaten alındı.";
        if (a.Status != AppointmentStatus.Planned)
            return "Bu randevu için giriş yapılamaz.";
        if (a.Day != DateOnly.FromDateTime(now))
            return "Giriş sadece randevu günü yapılabilir.";
        var opens = a.Start.AddMinutes(-CheckInOpensMinutes);
        if (now < opens)
            return $"Giriş saat {Format.Time(opens)} itibarıyla açılır.";
        if (now >= a.End)
            return "Randevu saatiniz geçti. Lütfen resepsiyona başvurun.";
        return null;
    }

    /// <summary>Kiosktan giriş: randevu "Geldi" olur, giriş saati ve kiosktan yapıldığı kaydedilir.</summary>
    public static string? CheckIn(Appointment a, DateTime now)
    {
        string? error = CanCheckIn(a, now);
        if (error is not null)
            return error;
        AppointmentRules.CheckIn(a, now);
        a.SelfCheckIn = true;
        return null;
    }

    /// <summary>
    /// Seanstan önce resepsiyona uğraması gerekiyor mu? (Onam eksik / hizmeti engelleyen sağlık uyarısı)
    /// Sebep kiosk ekranına yazılmaz; sadece genel bir yönlendirme gösterilir.
    /// </summary>
    public static bool NeedsReception(Client client, Appointment a)
    {
        return AppointmentRules.CanStart(client, a.Service) is not null;
    }

    /// <summary>Bu randevunun danışan geçmişindeki seans kaydı (tamamlanınca eklenir).</summary>
    private static SessionRecord? RecordOf(Client client, Appointment a)
    {
        return client.History.FirstOrDefault(h => h.Date == a.Start && h.Service == a.Service);
    }

    /// <summary>Seans bugün tamamlandı ve henüz puan verilmedi mi?</summary>
    public static bool CanRate(Client client, Appointment a, DateTime now)
    {
        return a.Status == AppointmentStatus.Completed && a.Day == DateOnly.FromDateTime(now) &&
               RecordOf(client, a) is { Score: null };
    }

    /// <summary>His puanını (1–5) seans kaydına yazar.</summary>
    public static string? Rate(Client client, Appointment a, int score, DateTime now)
    {
        if (score < 1 || score > 5)
            return "Puan 1 ile 5 arasında olmalı.";
        if (!CanRate(client, a, now))
            return "Bu seans puanlanamaz.";
        RecordOf(client, a)!.Score = score;
        return null;
    }

    /// <summary>Kiosktan çıkış PIN'i doğru mu?</summary>
    public static bool CheckPin(StudioData data, string pin)
    {
        return pin.Length == 4 && Passwords.Verify(pin, data.Settings.KioskPinHash);
    }

    /// <summary>Bugün kiosktan giriş yapan randevular (Kiosk sayfasındaki liste için), son giriş en üstte.</summary>
    public static List<Appointment> TodaysSelfCheckIns(StudioData data, DateTime now)
    {
        var today = DateOnly.FromDateTime(now);
        return data.Appointments
            .Where(a => a.SelfCheckIn && a.CheckedInAt is DateTime t && DateOnly.FromDateTime(t) == today)
            .OrderByDescending(a => a.CheckedInAt)
            .ToList();
    }
}
