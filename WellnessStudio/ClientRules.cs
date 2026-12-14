using System.Net.Mail;

namespace WellnessStudio;

/// <summary>Danışan formunun kuralları: telefon biçimi ve alan kontrolleri.</summary>
public static class ClientRules
{
    /// <summary>
    /// Telefonu tek biçime getirir: sadece rakam, başında 0, toplam 11 hane.
    /// "+90 532 123 45 67", "0532-123-4567", "532 123 4567" → "05321234567". Geçersizse null.
    /// </summary>
    public static string? NormalizePhone(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return null;

        string digits = new string(input.Where(char.IsDigit).ToArray());
        if (digits.Length == 12 && digits.StartsWith("90"))
            digits = "0" + digits.Substring(2);
        else if (digits.Length == 10 && digits.StartsWith("5"))
            digits = "0" + digits;

        if (digits.Length == 11 && digits.StartsWith("05"))
            return digits;
        return null;
    }

    /// <summary>Formu kontrol eder. Hata yoksa boş liste döner; varsa kullanıcıya gösterilecek mesajlar.</summary>
    public static List<string> Validate(string firstName, string lastName, string phone,
                                        string? email, DateOnly? birthDate, DateOnly today)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(firstName))
            errors.Add("Ad alanını doldurun.");
        if (string.IsNullOrWhiteSpace(lastName))
            errors.Add("Soyad alanını doldurun.");
        if (NormalizePhone(phone) is null)
            errors.Add("Telefon numarası geçersiz. 05XX XXX XX XX biçiminde yazın.");
        if (!string.IsNullOrWhiteSpace(email) && !IsValidEmail(email))
            errors.Add("E-posta adresi geçersiz. Örn: ad@ornek.com");
        if (birthDate is not null && birthDate > today)
            errors.Add("Doğum tarihi bugünden ileri olamaz.");
        return errors;
    }

    /// <summary>Bu telefon başka bir danışanda kayıtlı mı? (Düzenlenen danışanın kendisi hariç)</summary>
    public static bool IsPhoneUsed(StudioData data, string normalizedPhone, int exceptClientId)
    {
        return data.Clients.Any(c => c.Phone == normalizedPhone && c.Id != exceptClientId);
    }

    // ---------------------------------------------------------------- Silme

    /// <summary>
    /// Danışan silinebilir mi? Açık (bundan sonraki planlı / gelmiş) randevusu varsa silinemez:
    /// önce randevular iptal edilmeli, yoksa takvimde sahibi olmayan randevu kalırdı. Sorun yoksa null.
    /// </summary>
    public static string? CanDelete(StudioData data, Client client, DateTime now)
    {
        int open = data.Appointments.Count(a => a.ClientId == client.Id && AppointmentRules.IsOpen(a) && a.End > now);
        if (open > 0)
            return $"{client.FullName} için {open} açık randevu var. Önce takvimden iptal edin, sonra silin.";
        return null;
    }

    /// <summary>
    /// Danışanı Id'sine göre siler: kartı (paketler, ödemeler, geçmiş) ve geçmiş randevuları birlikte gider.
    /// Listedeki sıraya (index) göre değil Id'ye göre silindiği için filtre açıkken de doğru kayıt silinir.
    /// Silinen danışan sayısını döndürür (bulunamazsa 0).
    /// </summary>
    public static int Delete(StudioData data, int clientId)
    {
        data.Appointments.RemoveAll(a => a.ClientId == clientId);
        return data.Clients.RemoveAll(c => c.Id == clientId);
    }

    private static bool IsValidEmail(string email)
    {
        return MailAddress.TryCreate(email.Trim(), out var address) && address.Host.Contains('.');
    }
}
