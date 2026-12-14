using Material.Icons;

namespace WellnessStudio;

/// <summary>Giriş kontrolü ve role göre menü / yetki kuralları.</summary>
public static class Session
{
    /// <summary>
    /// Kullanıcı adı ve şifreyi kontrol eder. Başarılıysa kullanıcıyı, değilse null döner ve
    /// error içine kullanıcıya gösterilecek mesajı yazar.
    /// Güvenlik: "kullanıcı yok" ile "şifre yanlış" AYNI mesajı verir; böylece hangi kullanıcı adlarının
    /// var olduğu tahmin edilemez.
    /// </summary>
    public static User? SignIn(StudioData data, string? username, string? password, out string error)
    {
        error = "";
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
        {
            error = "Kullanıcı adı ve şifreyi girin.";
            return null;
        }

        string name = username.Trim().ToLowerInvariant();
        var user = data.Users.FirstOrDefault(u => u.Username == name);
        if (user is null || !Passwords.Verify(password, user.PasswordHash))
        {
            error = "Kullanıcı adı veya şifre hatalı. Lütfen tekrar deneyin.";
            return null;
        }
        if (!user.IsActive)
        {
            error = "Hesabınız pasif. Yöneticinize başvurun.";
            return null;
        }
        return user;
    }

    /// <summary>Paket / üyelik satışı yapabilir mi? (Yönetici ve resepsiyon)</summary>
    public static bool CanSell(UserRole role)
    {
        return role is UserRole.Admin or UserRole.Reception;
    }

    /// <summary>Randevu oluşturabilir, düzenleyebilir, iptal edebilir mi? (Yönetici ve resepsiyon)</summary>
    public static bool CanBook(UserRole role)
    {
        return role is UserRole.Admin or UserRole.Reception;
    }

    /// <summary>
    /// Role göre sol menü. Yetkisi olmayan sayfa listeye hiç eklenmez.
    ///   Yönetici: her şey (terapistin "Bugünüm" ekranı hariç)
    ///   Resepsiyon: danışanlar, takvim, kiosk (randevu verir)
    ///   Terapist: bugünüm, takvim (sadece kendi randevuları), cihazlar
    /// </summary>
    public static List<MenuEntry> MenuFor(UserRole role)
    {
        var all = new List<MenuEntry>
        {
            new("dashboard", "Ana Sayfa", MaterialIconKind.ViewDashboardOutline, UserRole.Admin),
            new("myday", "Bugünüm", MaterialIconKind.WeatherSunny, UserRole.Therapist),
            new("clients", "Danışanlar", MaterialIconKind.AccountHeartOutline, UserRole.Admin, UserRole.Reception),
            new("calendar", "Takvim", MaterialIconKind.CalendarMonthOutline, UserRole.Admin, UserRole.Reception, UserRole.Therapist),
            new("devices", "Cihazlar", MaterialIconKind.LightbulbOnOutline, UserRole.Admin, UserRole.Therapist),
            new("kiosk", "Kiosk", MaterialIconKind.TabletCellphone, UserRole.Admin, UserRole.Reception),
            new("settings", "Ayarlar", MaterialIconKind.CogOutline, UserRole.Admin),
        };

        var menu = new List<MenuEntry>();
        foreach (var entry in all)
            if (entry.Roles.Contains(role))
                menu.Add(entry);
        return menu;
    }
}

/// <summary>Sol menüdeki bir satır: sayfanın anahtarı, başlığı, ikonu ve hangi rollerin göreceği.</summary>
public class MenuEntry
{
    public MenuEntry(string key, string title, MaterialIconKind icon, params UserRole[] roles)
    {
        Key = key;
        Title = title;
        Icon = icon;
        Roles = roles;
    }

    public string Key { get; }
    public string Title { get; }
    public MaterialIconKind Icon { get; }
    public UserRole[] Roles { get; }

    public override string ToString()
    {
        return Title;
    }
}
