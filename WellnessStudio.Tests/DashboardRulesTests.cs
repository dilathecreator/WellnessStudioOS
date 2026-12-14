namespace WellnessStudio.Tests;

public class DashboardRulesTests
{
    // Testlerde "bugün": 12.12.2026 Cumartesi (haftanın pazartesisi 7 Aralık)
    private static readonly DateOnly Today = TestData.Today;
    private static readonly DateTime Now = new(2026, 12, 12, 13, 30, 0);

    private static DateTime At(int month, int day, int hour = 12) => new(2026, month, day, hour, 0, 0);

    /// <summary>Cihazları (sauna + eşli soğuk küvet dahil) olan boş stüdyo.</summary>
    private static StudioData Studio()
    {
        var data = new StudioData();
        DemoData.AddDevices(data);
        return data;
    }

    private static Client AddClient(StudioData data, bool consent = true)
    {
        var c = new Client
        {
            Id = data.NextId(), FirstName = "Ayşe", LastName = "Yılmaz", Phone = "05321234567",
            KvkkApproved = consent, RiskFormSigned = consent, CreatedAt = new DateTime(2026, 1, 5),
        };
        data.Clients.Add(c);
        return c;
    }

    private static void Pay(Client c, decimal amount, DateTime at) =>
        c.Payments.Add(new Payment { Amount = amount, PaidAt = at, Method = PaymentMethod.Card });

    private static Appointment Book(StudioData data, Client c, string device, DateTime start, int minutes,
                                    AppointmentStatus status = AppointmentStatus.Planned)
    {
        var a = new Appointment
        {
            Id = data.NextId(), ClientId = c.Id, DeviceId = data.Devices.First(d => d.Name == device).Id,
            Service = ServiceType.RedLight, Start = start, Minutes = minutes, Status = status,
        };
        data.Appointments.Add(a);
        return a;
    }

    // ----- Tarih ve gelir -----

    [Theory]
    [InlineData(7, 7)]    // pazartesi
    [InlineData(12, 7)]   // cumartesi
    [InlineData(13, 7)]   // pazar haftanın son günü
    [InlineData(14, 14)]  // yeni hafta
    public void Week_starts_on_monday(int day, int monday)
    {
        Assert.Equal(new DateOnly(2026, 12, monday), DashboardRules.WeekStart(new DateOnly(2026, 12, day)));
    }

    [Fact]
    public void Revenue_counts_payments_between_both_days()
    {
        var data = Studio();
        var c = AddClient(data);
        Pay(c, 100, At(12, 1, 9));
        Pay(c, 200, At(12, 12, 20));
        Pay(c, 400, At(12, 13, 9));   // aralığın dışında
        Assert.Equal(300, DashboardRules.Revenue(data, new DateOnly(2026, 12, 1), Today));
    }

    [Fact]
    public void Month_to_date_compares_the_same_days_of_last_month()
    {
        var data = Studio();
        var c = AddClient(data);
        Pay(c, 1000, At(12, 5));
        Pay(c, 500, At(11, 10));
        Pay(c, 300, At(11, 13));      // geçen ayın 13'ü: karşılaştırmaya girmez (bugün ayın 12'si)
        Assert.Equal((1000m, 500m), DashboardRules.MonthToDate(data, Today));
    }

    [Fact]
    public void Month_to_date_stops_at_the_end_of_a_shorter_month()
    {
        var data = Studio();
        var c = AddClient(data);
        Pay(c, 250, new DateTime(2027, 2, 28, 12, 0, 0));
        var (_, previous) = DashboardRules.MonthToDate(data, new DateOnly(2027, 3, 31));
        Assert.Equal(250, previous);
    }

    [Theory]
    [InlineData(150, 100, 50)]
    [InlineData(50, 100, -50)]
    [InlineData(100, 100, 0)]
    public void Percent_change(int current, int previous, int expected)
    {
        Assert.Equal(expected, DashboardRules.PercentChange(current, previous));
    }

    [Fact]
    public void Percent_change_needs_a_previous_value()
    {
        Assert.Null(DashboardRules.PercentChange(500, 0));
    }

    // ----- Seans ve his puanı -----

    [Fact]
    public void Average_score_skips_unscored_sessions()
    {
        var sessions = new List<SessionRecord>
        {
            new() { Score = 5 }, new() { Score = 4 }, new() { Score = null }, new() { Score = null },
        };
        Assert.Equal(4.5, DashboardRules.AverageScore(sessions));
        Assert.Equal(50, DashboardRules.ScoredPercent(sessions));
        Assert.Null(DashboardRules.AverageScore(new List<SessionRecord> { new() { Score = null } }));
        Assert.Equal(0, DashboardRules.ScoredPercent(new List<SessionRecord>()));
    }

    [Fact]
    public void Weekly_summary_has_twelve_weeks_oldest_first()
    {
        var data = Studio();
        var c = AddClient(data);
        Pay(c, 700, At(12, 8));                    // bu hafta
        Pay(c, 300, At(12, 6));                    // geçen hafta (pazar)
        Pay(c, 999, At(12, 14));                   // gelecek: sayılmaz
        c.History.Add(new SessionRecord { Date = At(12, 9), Service = ServiceType.RedLight, Score = 4 });
        c.History.Add(new SessionRecord { Date = At(12, 10), Service = ServiceType.RedLight, Score = 2 });

        var weeks = DashboardRules.Weekly(data, Today);

        Assert.Equal(12, weeks.Count);
        Assert.Equal(new DateOnly(2026, 9, 21), weeks[0].WeekStart);
        Assert.Equal(new DateOnly(2026, 12, 7), weeks[^1].WeekStart);
        Assert.Equal(700, weeks[^1].Revenue);
        Assert.Equal(300, weeks[^2].Revenue);
        Assert.Equal(2, weeks[^1].Sessions);
        Assert.Equal(3.0, weeks[^1].AverageScore);
        Assert.Null(weeks[0].AverageScore);
    }

    [Fact]
    public void Service_mix_lists_every_service()
    {
        var sessions = new List<SessionRecord>
        {
            new() { Service = ServiceType.RedLight }, new() { Service = ServiceType.RedLight },
            new() { Service = ServiceType.BreathHrv },
        };
        var mix = DashboardRules.ServiceMix(sessions);
        Assert.Equal(4, mix.Count);
        Assert.Equal(2, mix[ServiceType.RedLight]);
        Assert.Equal(0, mix[ServiceType.HydrogenWater]);
    }

    [Fact]
    public void Active_and_new_clients()
    {
        var data = Studio();
        var regular = AddClient(data);
        regular.History.Add(new SessionRecord { Date = At(11, 20) });    // son 30 gün içinde
        var away = AddClient(data);
        away.History.Add(new SessionRecord { Date = At(11, 1) });        // 41 gün önce
        var fresh = AddClient(data, consent: false);
        fresh.CreatedAt = At(12, 3);

        Assert.Equal(1, DashboardRules.ActiveClients(data, Today));
        Assert.Equal(1, DashboardRules.NewClientsThisMonth(data, Today));
    }

    // ----- Doluluk -----

    [Fact]
    public void Cold_plunge_is_not_counted_twice()
    {
        var data = Studio();
        var main = DashboardRules.MainDevices(data);
        Assert.Equal(5, main.Count);
        Assert.DoesNotContain(main, d => d.Type == DeviceType.ColdPlunge);
    }

    [Fact]
    public void Today_summary_counts_by_status()
    {
        var data = Studio();
        var c = AddClient(data);
        Book(data, c, "Red Light 1", At(12, 12, 9), 60, AppointmentStatus.Completed);
        Book(data, c, "Red Light 1", At(12, 12, 15), 60, AppointmentStatus.CheckedIn);
        Book(data, c, "Red Light 2", At(12, 12, 16), 60);
        Book(data, c, "Red Light 2", At(12, 12, 10), 60, AppointmentStatus.NoShow);
        Book(data, c, "Red Light 2", At(12, 12, 11), 60, AppointmentStatus.Cancelled);
        Book(data, c, "Red Light 1", At(12, 13, 9), 60);   // yarın

        var t = DashboardRules.Today(data, Today);

        Assert.Equal(4, t.Total);
        Assert.Equal(1, t.Completed);
        Assert.Equal(2, t.Open);
        Assert.Equal(1, t.NoShow);
        // Red Light 1: 120 dk, Red Light 2: 60 dk (gelmedi ve iptal sayılmaz) → %17 ve %8; 5 cihazın ortalaması %5
        Assert.Equal(5, t.OccupancyPercent);
    }

    [Fact]
    public void Device_occupancy_looks_at_the_next_seven_days()
    {
        var data = Studio();
        var c = AddClient(data);
        Book(data, c, "Red Light 1", At(12, 11, 10), 720);   // dün: sayılmaz
        Book(data, c, "Red Light 2", At(12, 14, 9), 720);    // 2 gün sonra, bütün gün
        Book(data, c, "Red Light 2", At(12, 19, 9), 360);    // 7 gün sonra: sayılmaz

        var list = DashboardRules.WeekOccupancy(data, Today);

        Assert.Equal("Red Light 2", list[0].Device.Name);
        Assert.Equal(14, list[0].Percent);                    // 100 / 7 gün
        Assert.Equal(1, list[0].Appointments);
        Assert.Equal(0, list.Single(o => o.Device.Name == "Red Light 1").Percent);
    }

    // ----- Dikkat gerektirenler -----

    [Fact]
    public void Device_alerts_for_maintenance_and_service()
    {
        var data = Studio();
        var red1 = data.Devices.First(d => d.Name == "Red Light 1");
        var red2 = data.Devices.First(d => d.Name == "Red Light 2");
        var sauna = data.Devices.First(d => d.Type == DeviceType.Sauna);
        red1.MinutesSinceService = 250 * 60;                  // bakım zamanı geldi
        red2.MinutesSinceService = (250 - 10) * 60;           // 10 saat kaldı
        sauna.Status = DeviceStatus.Maintenance;
        sauna.MaintenanceNote = "Isıtıcı";

        var alerts = DashboardRules.Alerts(data, Now);

        Assert.Equal(3, alerts.Count);
        Assert.Contains(alerts, a => a.Title == "Red Light 1" && a.Level == AlertLevel.Alarm && a.Detail == "Bakım zamanı geldi");
        Assert.Contains(alerts, a => a.Title == "Red Light 2" && a.Level == AlertLevel.Warning && a.Detail.Contains("10 saat"));
        Assert.Contains(alerts, a => a.Title == "Sauna" && a.Detail == "Bakımda · Isıtıcı");
    }

    [Fact]
    public void Missing_consent_is_an_alert_only_with_an_upcoming_appointment()
    {
        var data = Studio();
        var waiting = AddClient(data, consent: false);
        Book(data, waiting, "Red Light 1", At(12, 15, 10), 20);
        var later = AddClient(data, consent: false);
        Book(data, later, "Red Light 1", At(12, 28, 10), 20);  // 7 günden sonra
        AddClient(data, consent: false);                       // randevusu yok

        var alerts = DashboardRules.Alerts(data, Now);

        var alert = Assert.Single(alerts);
        Assert.Equal(AlertLevel.Alarm, alert.Level);
        Assert.Equal("consent", alert.Kind);
        Assert.Contains("10:00", alert.Detail);
    }

    [Fact]
    public void Ending_package_is_a_warning_unless_another_package_covers_the_service()
    {
        var data = Studio();
        var ending = AddClient(data);
        ending.Packages.Add(TestData.Package(ServiceType.RedLight, remaining: 1, expiresInDays: 40));
        var covered = AddClient(data);
        covered.Packages.Add(TestData.Package(ServiceType.RedLight, remaining: 2, expiresInDays: 40));
        covered.Packages.Add(TestData.Package(ServiceType.RedLight, remaining: 8, expiresInDays: 60, id: 2));

        var alert = Assert.Single(DashboardRules.Alerts(data, Now));
        Assert.Equal(AlertLevel.Warning, alert.Level);
        Assert.Equal("Paket · 1 seans kaldı", alert.Detail);
    }

    [Fact]
    public void Alarms_come_before_warnings()
    {
        var data = Studio();
        var c = AddClient(data);
        c.Packages.Add(TestData.Package(ServiceType.RedLight, remaining: 5, expiresInDays: 3));
        data.Devices.First(d => d.Type == DeviceType.ColdPlunge).MinutesSinceService = 100 * 60;

        var alerts = DashboardRules.Alerts(data, Now);

        Assert.Equal(new[] { AlertLevel.Alarm, AlertLevel.Warning }, alerts.Select(a => a.Level));
        Assert.Equal("Paket · 3 gün kaldı", alerts[1].Detail);
    }

    // ----- Demo veri -----

    [Fact]
    public void Demo_data_fills_the_dashboard()
    {
        var data = TestData.Demo;
        Assert.True(DashboardRules.MonthToDate(data, Today).Current > 0);
        Assert.All(DashboardRules.Weekly(data, Today), w => Assert.True(w.Sessions > 0));
        Assert.True(DashboardRules.Today(data, Today).Total > 0);
        Assert.Contains(DashboardRules.Alerts(data, Now), a => a.Title == "Soğuk Küvet");
    }
}
