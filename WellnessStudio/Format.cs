using System.Globalization;

namespace WellnessStudio;

/// <summary>
/// Ekranda gösterilecek metinler: tarih, para, telefon ve enum'ların Türkçe karşılıkları.
/// Kültür açıkça tr-TR verilir: testler hangi bilgisayarda çalışırsa çalışsın aynı sonucu verir.
/// </summary>
public static class Format
{
    public static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public static string Money(decimal amount) => amount.ToString("C0", Turkish);

    /// <summary>Grafik ekseni için kısa tutar: 850 → "₺850", 12.500 → "₺12,5 bin".</summary>
    public static string ShortMoney(decimal amount) =>
        Math.Abs(amount) < 1000 ? Money(amount) : "₺" + (amount / 1000).ToString("0.#", Turkish) + " bin";

    /// <summary>Yüzde değişim: +%12, −%5, %0 (Türkçede yüzde işareti sayının önüne yazılır).</summary>
    public static string Change(int percent) => percent switch
    {
        > 0 => $"+%{percent}",
        < 0 => $"−%{-percent}",
        _ => "%0",
    };
    public static string Date(DateOnly date) => date.ToString("dd.MM.yyyy", Turkish);
    public static string Date(DateTime date) => date.ToString("dd.MM.yyyy", Turkish);
    // "Cumartesi, 12 Aralık"
    public static string DayAndDate(DateOnly date) => date.ToString("dddd, d MMMM", Turkish);
    // "12 Aralık 2026"
    public static string LongDate(DateOnly date) => date.ToString("d MMMM yyyy", Turkish);
    // Haftalık takvim başlığı: "Pzt 14"
    public static string ShortDay(DateOnly date) => date.ToString("ddd d", Turkish);
    public static string Time(DateTime time) => time.ToString("HH:mm", Turkish);
    // "10:00 – 10:20"
    public static string TimeRange(Appointment a) => $"{Time(a.Start)} – {Time(a.End)}";
    // Grafik ekseni için kısa ay adı: "Ara"
    public static string ShortMonth(DateOnly month) => month.ToString("MMM", Turkish);

    /// <summary>Kioskta yazılmakta olan telefon: "0532" → "0532 ___ __ __" (eksik haneler alt çizgi).</summary>
    public static string PartialPhone(string digits)
    {
        const string mask = "____ ___ __ __";
        var chars = mask.ToCharArray();
        int d = 0;
        for (int i = 0; i < chars.Length && d < digits.Length; i++)
            if (chars[i] == '_')
                chars[i] = digits[d++];
        return new string(chars);
    }

    /// <summary>05321234567 → "0532 123 45 67"</summary>
    public static string Phone(string phone)
    {
        if (phone.Length != 11)
            return phone;
        return $"{phone.Substring(0, 4)} {phone.Substring(4, 3)} {phone.Substring(7, 2)} {phone.Substring(9)}";
    }

    public static int Age(DateOnly birthDate, DateOnly today)
    {
        int age = today.Year - birthDate.Year;
        if (birthDate.AddYears(age) > today)
            age--;
        return age;
    }

    /// <summary>Türkçe kurallarla büyük/küçük harf duyarsız arama ("ipek" ~ "İpek", "şahin" ~ "ŞAHİN").</summary>
    public static bool ContainsIgnoreCase(string text, string search)
    {
        return Turkish.CompareInfo.IndexOf(text, search, CompareOptions.IgnoreCase) >= 0;
    }

    /// <summary>"Deniz Kurt" → "DK"</summary>
    public static string Initials(string fullName)
    {
        var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
            return "?";
        string first = parts[0].Substring(0, 1);
        string last = parts.Length > 1 ? parts[^1].Substring(0, 1) : "";
        return (first + last).ToUpper(Turkish);
    }

    public static string Name(ServiceType service) => service switch
    {
        ServiceType.RedLight => "Red Light",
        ServiceType.SaunaColdPlunge => "Sauna + Soğuk Küvet",
        ServiceType.HydrogenWater => "Hidrojen Su",
        ServiceType.BreathHrv => "Nefes / HRV",
        _ => service.ToString(),
    };

    public static string Name(UserRole role) => role switch
    {
        UserRole.Admin => "Yönetici",
        UserRole.Reception => "Resepsiyon",
        UserRole.Therapist => "Terapist",
        _ => role.ToString(),
    };

    public static string Name(PaymentMethod method) => method switch
    {
        PaymentMethod.Cash => "Nakit",
        PaymentMethod.Card => "Kart",
        PaymentMethod.BankTransfer => "Havale / EFT",
        _ => method.ToString(),
    };

    public static string Name(GoalStatus status) => status switch
    {
        GoalStatus.Active => "Aktif",
        GoalStatus.Achieved => "Tamamlandı",
        GoalStatus.Paused => "Durduruldu",
        _ => status.ToString(),
    };

    public static string Name(PackageState state) => state switch
    {
        PackageState.Active => "Aktif",
        PackageState.EndingSoon => "Bitmek üzere",
        PackageState.Expired => "Süresi doldu",
        PackageState.Depleted => "Bitti",
        _ => state.ToString(),
    };

    public static string Name(DeviceType type) => type switch
    {
        DeviceType.RedLightPanel => "Red light paneli",
        DeviceType.Sauna => "Sauna",
        DeviceType.ColdPlunge => "Soğuk küvet",
        DeviceType.HydrogenStation => "Hidrojen su istasyonu",
        DeviceType.BreathRoom => "Nefes odası",
        _ => type.ToString(),
    };

    public static string Name(AppointmentStatus status) => status switch
    {
        AppointmentStatus.Planned => "Planlandı",
        AppointmentStatus.CheckedIn => "Geldi",
        AppointmentStatus.Completed => "Tamamlandı",
        AppointmentStatus.Cancelled => "İptal",
        AppointmentStatus.NoShow => "Gelmedi",
        _ => status.ToString(),
    };

    public static string Name(DeviceState state) => state switch
    {
        DeviceState.Ready => "Boş",
        DeviceState.Waiting => "Sırada",
        DeviceState.InSession => "Seansta",
        DeviceState.Overtime => "Süre doldu",
        DeviceState.Maintenance => "Bakımda",
        _ => state.ToString(),
    };

    /// <summary>Geri sayım: 12:05 (kalan) veya +02:10 (süre aşıldı). Bir saati geçerse 1:05:00.</summary>
    public static string Countdown(TimeSpan remaining)
    {
        var abs = remaining.Duration();
        // Kalan süre yukarı yuvarlanır: 0,4 sn kaldıysa "00:01" görünür, süre dolunca "+00:00".
        int seconds = remaining >= TimeSpan.Zero ? (int)Math.Ceiling(abs.TotalSeconds) : (int)Math.Floor(abs.TotalSeconds);
        string text = seconds >= 3600
            ? $"{seconds / 3600}:{seconds / 60 % 60:00}:{seconds % 60:00}"
            : $"{seconds / 60:00}:{seconds % 60:00}";
        return remaining < TimeSpan.Zero ? "+" + text : text;
    }

    /// <summary>Hak açıklaması: "Sınırsız Aylık üyeliği · seans düşmez" / "10 Seans Red Light · kalan 4 seans"</summary>
    public static string Entitlement(Entitlement entitlement)
    {
        if (entitlement.Membership is not null)
            return $"{entitlement.Membership.Name} üyeliği · seans düşmez";
        if (entitlement.Package is not null)
            return $"{entitlement.Package.Name} · kalan {entitlement.Package.RemainingSessions} seans";
        return entitlement.Error ?? "";
    }

    /// <summary>"Red Light, Sauna + Soğuk Küvet"</summary>
    public static string ServiceList(IEnumerable<ServiceType> services)
    {
        return string.Join(", ", services.Select(Name));
    }
}
