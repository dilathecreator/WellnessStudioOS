using System.Globalization;
using System.Text.RegularExpressions;

namespace WellnessStudio;

/// <summary>
/// AYARLAR KURALLARI (sadece yönetici): stüdyo bilgileri, kiosk PIN'i, kullanıcılar, paket ve üyelik şablonları.
/// Diğer kural sınıfları gibi ekran bilmez; her doğrulama hata listesi döndürür (boş liste = sorun yok).
/// </summary>
public static class SettingsRules
{
    // Varsayılan süre randevu formundaki süre listesinde (10–120 dk, 5'er dakika) bulunmalı; liste de bu sabitlerle oluşur.
    public const int MinSessionMinutes = 10;
    public const int MaxSessionMinutes = 120;
    public const int SessionMinutesStep = 5;
    public const int MinPasswordLength = 6;

    // Kullanıcı adı: küçük harf, rakam, nokta, alt çizgi; 3–20 karakter (Türkçe karakter yok: klavye farkı sorun çıkarmasın).
    private static readonly Regex UsernamePattern = new("^[a-z0-9._]{3,20}$");

    // ----- Stüdyo -----

    public static List<string> ValidateStudio(string name, Dictionary<ServiceType, int> minutes)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(name))
            errors.Add("Stüdyo adını yazın.");
        else if (name.Trim().Length > 40)
            errors.Add("Stüdyo adı en fazla 40 karakter olabilir.");
        foreach (var (service, value) in minutes)
            if (value < MinSessionMinutes || value > MaxSessionMinutes || value % SessionMinutesStep != 0)
                errors.Add($"{Format.Name(service)} süresi {MinSessionMinutes}–{MaxSessionMinutes} dakika arası ve {SessionMinutesStep}'in katı olmalı.");
        return errors;
    }

    /// <summary>Kiosk PIN'i: 4 rakam ve iki kez aynı yazılmış olmalı.</summary>
    public static string? ValidatePin(string pin, string again)
    {
        if (pin.Length != 4 || !pin.All(char.IsAsciiDigit))
            return "PIN 4 rakamdan oluşmalı.";
        if (pin != again)
            return "İki PIN aynı değil.";
        return null;
    }

    // ----- Kullanıcılar -----

    /// <summary>
    /// Yeni kullanıcı (existing = null) veya düzenleme. Düzenlemede şifre boş bırakılırsa eski şifre kalır.
    /// Yönetici kendi rolünü değiştiremez; son aktif yöneticinin rolü değiştirilemez (yönetimsiz stüdyo kalmasın).
    /// </summary>
    public static List<string> ValidateUser(StudioData data, User? existing, User currentUser, DateTime now,
                                            string fullName, string username, UserRole role, string password, string again)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(fullName))
            errors.Add("Ad soyad yazın.");

        string name = NormalizeUsername(username);
        if (!UsernamePattern.IsMatch(name))
            errors.Add("Kullanıcı adı 3–20 karakter olmalı: küçük harf, rakam, nokta veya alt çizgi (Türkçe karakter olmadan).");
        else if (data.Users.Any(u => u.Username == name && u.Id != existing?.Id))
            errors.Add("Bu kullanıcı adı kullanılıyor.");

        if (existing is null || password.Length > 0)
        {
            if (password.Length < MinPasswordLength)
                errors.Add($"Şifre en az {MinPasswordLength} karakter olmalı.");
            else if (password != again)
                errors.Add("İki şifre aynı değil.");
        }

        if (existing is not null && existing.Role != role)
        {
            if (existing.Id == currentUser.Id)
                errors.Add("Kendi rolünüzü değiştiremezsiniz.");
            else if (IsLastActiveAdmin(data, existing))
                errors.Add("Stüdyoda en az bir aktif yönetici kalmalı.");
            else if (existing.Role == UserRole.Therapist && OpenAppointments(data, existing, now) > 0)
                errors.Add("Bu terapistin açık randevuları var. Önce randevuları başka terapiste taşıyın.");
        }
        return errors;
    }

    public static string NormalizeUsername(string username) => username.Trim().ToLowerInvariant();

    /// <summary>Kullanıcıyı kaydeder. Şifre boşsa (düzenleme) eski şifre korunur.</summary>
    public static User SaveUser(StudioData data, User? existing, string fullName, string username, UserRole role, string password)
    {
        var user = existing ?? new User { Id = data.NextId(), IsActive = true };
        user.FullName = fullName.Trim();
        user.Username = NormalizeUsername(username);
        user.Role = role;
        if (password.Length > 0)
            user.PasswordHash = Passwords.Hash(password);
        if (existing is null)
            data.Users.Add(user);
        return user;
    }

    /// <summary>
    /// Kullanıcıyı pasif yapar (silinmez: geçmiş randevularda adı görünmeye devam eder). Pasif kullanıcı giriş yapamaz.
    /// Kendini, son aktif yöneticiyi veya açık randevusu olan terapisti pasif yapamazsın.
    /// </summary>
    public static string? CanDeactivate(StudioData data, User target, User currentUser, DateTime now)
    {
        if (target.Id == currentUser.Id)
            return "Kendi hesabınızı pasif yapamazsınız.";
        if (IsLastActiveAdmin(data, target))
            return "Stüdyoda en az bir aktif yönetici kalmalı.";
        int open = target.Role == UserRole.Therapist ? OpenAppointments(data, target, now) : 0;
        if (open > 0)
            return $"{target.FullName} için {open} açık randevu var. Önce takvimden başka terapiste taşıyın.";
        return null;
    }

    /// <summary>Terapistin bundan sonraki açık (planlı / gelmiş) randevu sayısı.</summary>
    public static int OpenAppointments(StudioData data, User therapist, DateTime now)
    {
        return data.Appointments.Count(a => a.TherapistId == therapist.Id && AppointmentRules.IsOpen(a) && a.End > now);
    }

    private static bool IsLastActiveAdmin(StudioData data, User user)
    {
        return user.Role == UserRole.Admin && user.IsActive &&
               data.Users.Count(u => u.Role == UserRole.Admin && u.IsActive) == 1;
    }

    // ----- Paket ve üyelik şablonları -----
    // Şablon değişince daha önce satılmış paketler DEĞİŞMEZ: satışta bilgiler kopyalanır (SalesRules).

    public static List<string> ValidatePackage(StudioData data, PackageTemplate? existing, string name,
                                               int sessions, decimal price, int validityDays)
    {
        var errors = ValidateName(name, data.PackageTemplates.Where(t => t.Id != existing?.Id).Select(t => t.Name));
        if (sessions < 1 || sessions > 100)
            errors.Add("Seans sayısı 1–100 arası olmalı.");
        if (price <= 0)
            errors.Add("Fiyat 0'dan büyük olmalı.");
        if (validityDays < 1 || validityDays > 730)
            errors.Add("Geçerlilik 1–730 gün arası olmalı.");
        return errors;
    }

    public static List<string> ValidateMembership(StudioData data, MembershipTemplate? existing, string name,
                                                  List<ServiceType> services, decimal price, int? dailyLimit)
    {
        var errors = ValidateName(name, data.MembershipTemplates.Where(t => t.Id != existing?.Id).Select(t => t.Name));
        if (services.Count == 0)
            errors.Add("Üyeliğin kapsadığı en az bir hizmet seçin.");
        if (price <= 0)
            errors.Add("Aylık fiyat 0'dan büyük olmalı.");
        if (dailyLimit is < 1 or > 5)
            errors.Add("Günlük limit 1–5 arası olmalı (sınırsız için boş bırakın).");
        return errors;
    }

    private static List<string> ValidateName(string name, IEnumerable<string> otherNames)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(name))
            errors.Add("Adını yazın.");
        else if (otherNames.Any(n => string.Compare(n.Trim(), name.Trim(), Format.Turkish, CompareOptions.IgnoreCase) == 0))
            errors.Add("Bu adla başka bir ürün var.");
        return errors;
    }
}
