namespace WellnessStudio.Tests;

public class SettingsRulesTests
{
    private static readonly DateTime Now = new(2026, 12, 12, 13, 30, 0);

    // Şifre özetleri sabit metin: BCrypt yavaş, bu testlerde gerçek özet gerekmiyor (SaveUser testi hariç).
    private static StudioData Studio()
    {
        var data = new StudioData();
        data.Users.Add(new User { Id = data.NextId(), FullName = "Dila Atak", Username = "admin", Role = UserRole.Admin, PasswordHash = "x" });
        data.Users.Add(new User { Id = data.NextId(), FullName = "Ece Kaya", Username = "resepsiyon", Role = UserRole.Reception, PasswordHash = "x" });
        data.Users.Add(new User { Id = data.NextId(), FullName = "Mert Can", Username = "terapist", Role = UserRole.Therapist, PasswordHash = "x" });
        return data;
    }

    private static User Get(StudioData data, string username) => data.Users.First(u => u.Username == username);

    private static void Book(StudioData data, User therapist, DateTime start, AppointmentStatus status = AppointmentStatus.Planned)
    {
        data.Appointments.Add(new Appointment
        {
            Id = data.NextId(), ClientId = 1, DeviceId = 1, TherapistId = therapist.Id,
            Service = ServiceType.RedLight, Start = start, Minutes = 20, Status = status,
        });
    }

    // ----- Stüdyo ve PIN -----

    [Fact]
    public void Studio_settings_are_valid()
    {
        var minutes = new Dictionary<ServiceType, int> { [ServiceType.RedLight] = 20, [ServiceType.SaunaColdPlunge] = 45 };
        Assert.Empty(SettingsRules.ValidateStudio("Wellness Studio", minutes));
    }

    [Theory]
    [InlineData(5)]
    [InlineData(125)]
    [InlineData(22)]   // 5'in katı değil
    public void Session_minutes_must_be_in_range_and_multiple_of_five(int value)
    {
        var minutes = new Dictionary<ServiceType, int> { [ServiceType.RedLight] = value };
        Assert.Single(SettingsRules.ValidateStudio("Stüdyo", minutes));
    }

    [Fact]
    public void Studio_name_is_required_and_short()
    {
        var none = new Dictionary<ServiceType, int>();
        Assert.Single(SettingsRules.ValidateStudio("  ", none));
        Assert.Single(SettingsRules.ValidateStudio(new string('a', 41), none));
    }

    [Theory]
    [InlineData("1234", "1234", true)]
    [InlineData("123", "123", false)]
    [InlineData("12a4", "12a4", false)]
    [InlineData("1234", "4321", false)]
    public void Pin_must_be_four_digits_twice(string pin, string again, bool ok)
    {
        Assert.Equal(ok, SettingsRules.ValidatePin(pin, again) is null);
    }

    // ----- Kullanıcı doğrulama -----

    [Fact]
    public void New_user_with_valid_fields_passes()
    {
        var data = Studio();
        var errors = SettingsRules.ValidateUser(data, null, Get(data, "admin"), Now,
            "Zeynep Ak", "  Zeynep.Ak ", UserRole.Therapist, "gizli12", "gizli12");
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData("ab")]          // çok kısa
    [InlineData("şule")]        // Türkçe karakter
    [InlineData("ali veli")]    // boşluk
    public void Username_must_match_pattern(string username)
    {
        var data = Studio();
        var errors = SettingsRules.ValidateUser(data, null, Get(data, "admin"), Now,
            "Ad Soyad", username, UserRole.Reception, "gizli12", "gizli12");
        Assert.Single(errors);
    }

    [Fact]
    public void Username_must_be_unique_but_own_name_is_fine()
    {
        var data = Studio();
        var admin = Get(data, "admin");
        var reception = Get(data, "resepsiyon");

        var taken = SettingsRules.ValidateUser(data, null, admin, Now, "Yeni", "TERAPIST", UserRole.Reception, "gizli12", "gizli12");
        Assert.Contains("Bu kullanıcı adı kullanılıyor.", taken);

        var self = SettingsRules.ValidateUser(data, reception, admin, Now, "Ece Kaya", "resepsiyon", UserRole.Reception, "", "");
        Assert.Empty(self);
    }

    [Fact]
    public void New_user_needs_matching_password()
    {
        var data = Studio();
        var admin = Get(data, "admin");
        Assert.Single(SettingsRules.ValidateUser(data, null, admin, Now, "Yeni", "yeni", UserRole.Reception, "", ""));
        Assert.Single(SettingsRules.ValidateUser(data, null, admin, Now, "Yeni", "yeni", UserRole.Reception, "12345", "12345"));
        Assert.Single(SettingsRules.ValidateUser(data, null, admin, Now, "Yeni", "yeni", UserRole.Reception, "gizli12", "gizli13"));
    }

    [Fact]
    public void Admin_cannot_change_own_role()
    {
        var data = Studio();
        var admin = Get(data, "admin");
        data.Users.Add(new User { Id = data.NextId(), FullName = "İkinci", Username = "admin2", Role = UserRole.Admin });

        var errors = SettingsRules.ValidateUser(data, admin, admin, Now, "Dila Atak", "admin", UserRole.Reception, "", "");
        Assert.Equal(["Kendi rolünüzü değiştiremezsiniz."], errors);
    }

    [Fact]
    public void Last_active_admin_keeps_role()
    {
        var data = Studio();
        var admin = Get(data, "admin");
        var other = new User { Id = data.NextId(), FullName = "Eski", Username = "admin2", Role = UserRole.Admin, IsActive = false };
        data.Users.Add(other);
        // Diğer yönetici pasif olduğu için "admin" tek aktif yönetici. Pasif yöneticinin rolü değişebilir.
        Assert.Empty(SettingsRules.ValidateUser(data, other, admin, Now, "Eski", "admin2", UserRole.Reception, "", ""));

        var self = new User { Id = 999, Role = UserRole.Admin };   // başka bir oturum sahibi gibi
        var errors = SettingsRules.ValidateUser(data, admin, self, Now, "Dila Atak", "admin", UserRole.Reception, "", "");
        Assert.Equal(["Stüdyoda en az bir aktif yönetici kalmalı."], errors);
    }

    [Fact]
    public void Therapist_with_open_appointments_keeps_role()
    {
        var data = Studio();
        var admin = Get(data, "admin");
        var therapist = Get(data, "terapist");
        Book(data, therapist, Now.AddDays(1));

        var errors = SettingsRules.ValidateUser(data, therapist, admin, Now, "Mert Can", "terapist", UserRole.Reception, "", "");
        Assert.Single(errors);
    }

    // ----- Kaydetme -----

    [Fact]
    public void Save_new_user_hashes_password()
    {
        var data = Studio();
        var user = SettingsRules.SaveUser(data, null, " Zeynep Ak ", " ZEYNEP ", UserRole.Therapist, "gizli12");

        Assert.Contains(user, data.Users);
        Assert.Equal("Zeynep Ak", user.FullName);
        Assert.Equal("zeynep", user.Username);
        Assert.True(user.IsActive);
        Assert.True(Passwords.Verify("gizli12", user.PasswordHash));
    }

    [Fact]
    public void Edit_with_empty_password_keeps_old_hash()
    {
        var data = Studio();
        var reception = Get(data, "resepsiyon");
        int count = data.Users.Count;

        SettingsRules.SaveUser(data, reception, "Ece Kaya Demir", "resepsiyon", UserRole.Reception, "");

        Assert.Equal("x", reception.PasswordHash);
        Assert.Equal("Ece Kaya Demir", reception.FullName);
        Assert.Equal(count, data.Users.Count);
    }

    // ----- Pasif yapma -----

    [Fact]
    public void Cannot_deactivate_self_or_last_admin()
    {
        var data = Studio();
        var admin = Get(data, "admin");
        Assert.NotNull(SettingsRules.CanDeactivate(data, admin, admin, Now));
        Assert.NotNull(SettingsRules.CanDeactivate(data, admin, new User { Id = 999, Role = UserRole.Admin }, Now));
        Assert.Null(SettingsRules.CanDeactivate(data, Get(data, "resepsiyon"), admin, Now));
    }

    [Fact]
    public void Therapist_open_appointments_block_deactivation()
    {
        var data = Studio();
        var admin = Get(data, "admin");
        var therapist = Get(data, "terapist");
        Book(data, therapist, Now.AddDays(-2));                                   // geçmiş: sayılmaz
        Book(data, therapist, Now.AddDays(3), AppointmentStatus.Cancelled);       // iptal: sayılmaz
        Assert.Null(SettingsRules.CanDeactivate(data, therapist, admin, Now));

        Book(data, therapist, Now.AddDays(1));
        Book(data, therapist, Now.AddDays(2));
        Assert.Equal(2, SettingsRules.OpenAppointments(data, therapist, Now));
        Assert.Contains("2 açık randevu", SettingsRules.CanDeactivate(data, therapist, admin, Now));
    }

    // ----- Paket ve üyelik şablonları -----

    [Fact]
    public void Package_template_rules()
    {
        var data = new StudioData();
        var existing = new PackageTemplate { Id = 1, Name = "Kırmızı Işık 10'lu" };
        data.PackageTemplates.Add(existing);

        Assert.Empty(SettingsRules.ValidatePackage(data, null, "Sauna 5'li", 5, 2500, 60));
        Assert.Single(SettingsRules.ValidatePackage(data, null, "KIRMIZI IŞIK 10'LU", 10, 4000, 90));   // aynı ad
        Assert.Empty(SettingsRules.ValidatePackage(data, existing, "Kırmızı Işık 10'lu", 10, 4000, 90)); // kendisi
        Assert.Equal(3, SettingsRules.ValidatePackage(data, null, "Yeni", 0, 0, 0).Count);
    }

    [Fact]
    public void Membership_template_rules()
    {
        var data = new StudioData();
        var services = new List<ServiceType> { ServiceType.RedLight };

        Assert.Empty(SettingsRules.ValidateMembership(data, null, "Aylık", services, 3000, null));
        Assert.Empty(SettingsRules.ValidateMembership(data, null, "Aylık", services, 3000, 2));
        Assert.Single(SettingsRules.ValidateMembership(data, null, "Aylık", services, 3000, 6));
        Assert.Single(SettingsRules.ValidateMembership(data, null, "Aylık", [], 3000, null));
        Assert.Single(SettingsRules.ValidateMembership(data, null, " ", services, 3000, null));
        Assert.Single(SettingsRules.ValidateMembership(data, null, "Aylık", services, -5, null));
    }
}
