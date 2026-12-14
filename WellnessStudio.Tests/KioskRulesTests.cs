namespace WellnessStudio.Tests;

public class KioskRulesTests
{
    // Testlerde "şu an": 12.12.2026 13:30
    private static readonly DateTime Now = new(2026, 12, 12, 13, 30, 0);

    private static DateTime At(int hour, int minute = 0, int day = 12) => new(2026, 12, day, hour, minute, 0);

    private sealed class Studio
    {
        public StudioData Data { get; } = new();
        public Client Ayse { get; }
        public Device RedLight { get; }
        public User Deniz { get; }

        public Studio()
        {
            RedLight = new Device { Id = Data.NextId(), Name = "Red Light 1", Type = DeviceType.RedLightPanel };
            Data.Devices.Add(RedLight);
            Deniz = new User { Id = Data.NextId(), FullName = "Deniz Arslan", Role = UserRole.Therapist };
            Data.Users.Add(Deniz);
            Ayse = new Client
            {
                Id = Data.NextId(), FirstName = "Ayşe", LastName = "Yılmaz", Phone = "05321234567",
                KvkkApproved = true, RiskFormSigned = true,
            };
            Ayse.Packages.Add(TestData.Package(ServiceType.RedLight, 5, 30, id: Data.NextId()));
            Data.Clients.Add(Ayse);
        }

        public Appointment Add(DateTime start, AppointmentStatus status = AppointmentStatus.Planned)
        {
            var a = new Appointment
            {
                Id = Data.NextId(), ClientId = Ayse.Id, DeviceId = RedLight.Id, TherapistId = Deniz.Id,
                Service = ServiceType.RedLight, Start = start, Minutes = 20, Status = status,
            };
            Data.Appointments.Add(a);
            return a;
        }
    }

    [Theory]
    [InlineData("05321234567")]
    [InlineData("0532 123 45 67")]
    [InlineData("+90 532 123 4567")]
    public void Client_is_found_by_phone_in_any_format(string phone)
    {
        var s = new Studio();
        Assert.Same(s.Ayse, KioskRules.FindClient(s.Data, phone));
    }

    [Theory]
    [InlineData("05329999999")]
    [InlineData("123")]
    [InlineData("")]
    public void Unknown_or_invalid_phone_finds_nobody(string phone)
    {
        Assert.Null(KioskRules.FindClient(new Studio().Data, phone));
    }

    [Fact]
    public void Display_name_hides_the_surname()
    {
        Assert.Equal("Ayşe Y.", KioskRules.DisplayName(new Studio().Ayse));
    }

    [Fact]
    public void Check_in_opens_sixty_minutes_before_and_closes_at_the_end()
    {
        var s = new Studio();
        var early = s.Add(At(15));                  // 15:00 → giriş 14:00'te açılır
        Assert.Equal("Giriş saat 14:00 itibarıyla açılır.", KioskRules.CanCheckIn(early, Now));

        var soon = s.Add(At(14, 15));               // 60 dk içinde
        Assert.Null(KioskRules.CanCheckIn(soon, Now));

        var missed = s.Add(At(13));                 // 13:00–13:20, geçti
        Assert.Contains("geçti", KioskRules.CanCheckIn(missed, Now));

        var tomorrow = s.Add(At(13, 45, day: 13));
        Assert.Contains("randevu günü", KioskRules.CanCheckIn(tomorrow, Now));
    }

    [Fact]
    public void Check_in_marks_arrival_time_and_self_check_in()
    {
        var s = new Studio();
        var a = s.Add(At(14));

        Assert.Null(KioskRules.CheckIn(a, Now));
        Assert.Equal(AppointmentStatus.CheckedIn, a.Status);
        Assert.Equal(Now, a.CheckedInAt);
        Assert.True(a.SelfCheckIn);
        Assert.Equal("Girişiniz zaten alındı.", KioskRules.CheckIn(a, Now));
        Assert.Equal(new[] { a }, KioskRules.TodaysSelfCheckIns(s.Data, Now));
    }

    [Fact]
    public void Reception_check_in_is_not_counted_as_self_check_in()
    {
        var s = new Studio();
        var a = s.Add(At(14));
        AppointmentRules.CheckIn(a, Now);
        Assert.False(a.SelfCheckIn);
        Assert.Empty(KioskRules.TodaysSelfCheckIns(s.Data, Now));
    }

    [Fact]
    public void Missing_consent_still_checks_in_but_sends_to_reception()
    {
        var s = new Studio();
        s.Ayse.RiskFormSigned = false;
        var a = s.Add(At(14));

        Assert.Null(KioskRules.CheckIn(a, Now));
        Assert.True(KioskRules.NeedsReception(s.Ayse, a));
    }

    [Fact]
    public void Todays_list_skips_cancelled_and_other_days()
    {
        var s = new Studio();
        var morning = s.Add(At(10), AppointmentStatus.Completed);
        s.Add(At(16), AppointmentStatus.Cancelled);
        var afternoon = s.Add(At(17));
        s.Add(At(11, day: 13));

        Assert.Equal(new[] { morning, afternoon }, KioskRules.TodaysAppointments(s.Data, s.Ayse, Now));
    }

    [Fact]
    public void Completed_session_can_be_rated_once()
    {
        var s = new Studio();
        var a = s.Add(At(12));
        AppointmentRules.Complete(s.Data, a, null, At(12, 25));   // terapist puan vermedi

        Assert.True(KioskRules.CanRate(s.Ayse, a, Now));
        Assert.NotNull(KioskRules.Rate(s.Ayse, a, 6, Now));
        Assert.Null(KioskRules.Rate(s.Ayse, a, 4, Now));
        Assert.Equal(4, s.Ayse.History.Single().Score);
        Assert.False(KioskRules.CanRate(s.Ayse, a, Now));          // ikinci kez puanlanmaz
    }

    [Fact]
    public void Session_scored_by_therapist_is_not_offered_for_rating()
    {
        var s = new Studio();
        var a = s.Add(At(12));
        AppointmentRules.Complete(s.Data, a, 5, At(12, 25));
        Assert.False(KioskRules.CanRate(s.Ayse, a, Now));
    }

    [Fact]
    public void Pin_must_be_four_correct_digits()
    {
        var data = new StudioData();
        data.Settings.KioskPinHash = Passwords.Hash("1234");
        Assert.True(KioskRules.CheckPin(data, "1234"));
        Assert.False(KioskRules.CheckPin(data, "4321"));
        Assert.False(KioskRules.CheckPin(data, "12345"));
    }

    [Theory]
    [InlineData("", "____ ___ __ __")]
    [InlineData("0532", "0532 ___ __ __")]
    [InlineData("05321234567", "0532 123 45 67")]
    public void Partial_phone_text(string digits, string expected)
    {
        Assert.Equal(expected, Format.PartialPhone(digits));
    }
}
