namespace WellnessStudio.Tests;

public class DeviceRulesTests
{
    // Testlerde "şu an": 12.12.2026 10:05. Randevular doğrudan eklenir (geçmiş saat kontrolüne takılmasın diye).
    private static readonly DateTime Now = new(2026, 12, 12, 10, 5, 0);

    private static DateTime At(int hour, int minute = 0) => new(2026, 12, 12, hour, minute, 0);

    /// <summary>Red light + sauna/soğuk küvet, iki terapist, paketi olan iki danışan.</summary>
    private sealed class Studio
    {
        public StudioData Data { get; } = new();
        public Device RedLight { get; }
        public Device Sauna { get; }
        public Device Cold { get; }
        public User Deniz { get; }
        public User Burak { get; }
        public Client Ayse { get; }
        public Client Can { get; }

        public Studio()
        {
            RedLight = AddDevice("Red Light 1", DeviceType.RedLightPanel);
            Sauna = AddDevice("Sauna", DeviceType.Sauna);
            Cold = AddDevice("Soğuk Küvet", DeviceType.ColdPlunge);
            Sauna.PairedDeviceId = Cold.Id;
            Deniz = AddUser("Deniz Arslan");
            Burak = AddUser("Burak Şahin");
            Ayse = AddClient("Ayşe");
            Can = AddClient("Can");
            foreach (var c in new[] { Ayse, Can })
            {
                c.Packages.Add(TestData.Package(ServiceType.RedLight, 5, 30, id: Data.NextId()));
                c.Packages.Add(TestData.Package(ServiceType.SaunaColdPlunge, 5, 30, id: Data.NextId()));
            }
        }

        private Device AddDevice(string name, DeviceType type)
        {
            var d = new Device { Id = Data.NextId(), Name = name, Type = type };
            Data.Devices.Add(d);
            return d;
        }

        private User AddUser(string name)
        {
            var u = new User { Id = Data.NextId(), FullName = name, Role = UserRole.Therapist };
            Data.Users.Add(u);
            return u;
        }

        private Client AddClient(string name)
        {
            var c = new Client { Id = Data.NextId(), FirstName = name, LastName = "Test", KvkkApproved = true, RiskFormSigned = true };
            Data.Clients.Add(c);
            return c;
        }

        public Appointment Add(Client client, Device device, User therapist, DateTime start, int minutes = 20)
        {
            var a = new Appointment
            {
                Id = Data.NextId(),
                ClientId = client.Id,
                DeviceId = device.Id,
                TherapistId = therapist.Id,
                Service = device.Type == DeviceType.Sauna ? ServiceType.SaunaColdPlunge : ServiceType.RedLight,
                Start = start,
                Minutes = minutes,
            };
            Data.Appointments.Add(a);
            return a;
        }
    }

    [Fact]
    public void Device_state_follows_the_session()
    {
        var s = new Studio();
        var a = s.Add(s.Ayse, s.RedLight, s.Deniz, At(10, 15));

        Assert.Equal(DeviceState.Ready, DeviceRules.StateOf(s.Data, s.RedLight, At(9, 55)));     // 20 dk önce: henüz değil
        Assert.Equal(DeviceState.Waiting, DeviceRules.StateOf(s.Data, s.RedLight, Now));         // 10 dk önce: sırada

        Assert.Null(DeviceRules.StartSession(s.Data, a, Now));
        Assert.Equal(AppointmentStatus.CheckedIn, a.Status);                                     // otomatik "geldi"
        Assert.Equal(DeviceState.InSession, DeviceRules.StateOf(s.Data, s.RedLight, Now.AddMinutes(19)));
        Assert.Equal(DeviceState.Overtime, DeviceRules.StateOf(s.Data, s.RedLight, Now.AddMinutes(21)));

        s.RedLight.Status = DeviceStatus.Maintenance;
        Assert.Equal(DeviceState.Maintenance, DeviceRules.StateOf(s.Data, s.RedLight, Now));
    }

    [Fact]
    public void Remaining_and_progress_count_from_the_real_start()
    {
        var s = new Studio();
        var a = s.Add(s.Ayse, s.RedLight, s.Deniz, At(10));
        a.StartedAt = At(10, 2);

        Assert.Equal(TimeSpan.FromMinutes(17), DeviceRules.Remaining(a, Now));
        Assert.Equal(0.15, DeviceRules.Progress(a, Now), 3);
        Assert.Equal(TimeSpan.FromMinutes(-3), DeviceRules.Remaining(a, At(10, 25)));
        Assert.Equal(1, DeviceRules.Progress(a, At(10, 25)));
    }

    [Fact]
    public void Sauna_session_also_occupies_the_cold_plunge()
    {
        var s = new Studio();
        var a = s.Add(s.Ayse, s.Sauna, s.Deniz, At(10), 45);
        DeviceRules.StartSession(s.Data, a, Now);

        Assert.Equal(DeviceState.InSession, DeviceRules.StateOf(s.Data, s.Cold, Now));
        Assert.Same(a, DeviceRules.RunningSession(s.Data, s.Cold));
    }

    [Fact]
    public void Session_can_start_only_in_its_time_window()
    {
        var s = new Studio();
        var early = s.Add(s.Ayse, s.RedLight, s.Deniz, At(11));
        Assert.Contains("en erken saat 10:45", DeviceRules.CanStartSession(s.Data, early, Now));

        var late = s.Add(s.Can, s.Sauna, s.Burak, At(9, 30));   // 09:30–09:50, saat geçti
        Assert.Contains("saati geçti", DeviceRules.CanStartSession(s.Data, late, Now));
    }

    [Fact]
    public void Device_and_therapist_run_one_session_at_a_time()
    {
        var s = new Studio();
        var first = s.Add(s.Ayse, s.RedLight, s.Deniz, At(10));
        Assert.Null(DeviceRules.StartSession(s.Data, first, Now));

        // Aynı terapist başka cihazda ikinci seansı başlatamaz
        var sauna = s.Add(s.Can, s.Sauna, s.Deniz, At(10, 10), 45);
        Assert.Contains("Terapistin şu an süren", DeviceRules.CanStartSession(s.Data, sauna, Now));

        // Aynı cihazda (eski seans uzadı) sıradaki seans başlatılamaz
        var next = s.Add(s.Can, s.RedLight, s.Burak, At(10, 20));
        Assert.Contains("başka bir seans sürüyor", DeviceRules.CanStartSession(s.Data, next, At(10, 21)));
    }

    [Fact]
    public void Maintenance_on_paired_device_blocks_sauna_start()
    {
        var s = new Studio();
        var a = s.Add(s.Ayse, s.Sauna, s.Deniz, At(10), 45);
        s.Cold.Status = DeviceStatus.Maintenance;
        Assert.Equal("Soğuk Küvet bakımda.", DeviceRules.CanStartSession(s.Data, a, Now));
    }

    [Fact]
    public void Start_checks_consent_and_entitlement()
    {
        var s = new Studio();
        var a = s.Add(s.Ayse, s.RedLight, s.Deniz, At(10));
        s.Ayse.RiskFormSigned = false;
        Assert.Contains("Onam eksik", DeviceRules.CanStartSession(s.Data, a, Now));

        s.Ayse.RiskFormSigned = true;
        s.Ayse.Packages.Clear();
        Assert.NotNull(DeviceRules.CanStartSession(s.Data, a, Now));
        Assert.Null(a.StartedAt);
    }

    [Fact]
    public void Undo_start_keeps_the_appointment_and_the_package()
    {
        var s = new Studio();
        var a = s.Add(s.Ayse, s.RedLight, s.Deniz, At(10));
        DeviceRules.StartSession(s.Data, a, Now);

        Assert.Null(DeviceRules.UndoStart(a));
        Assert.Null(a.StartedAt);
        Assert.Equal(AppointmentStatus.CheckedIn, a.Status);
        Assert.Equal(5, s.Ayse.Packages[0].RemainingSessions);
        Assert.NotNull(DeviceRules.UndoStart(a));   // ikinci kez geri alınacak bir şey yok
    }

    [Fact]
    public void Started_session_cannot_be_cancelled_or_marked_no_show()
    {
        var s = new Studio();
        var a = s.Add(s.Ayse, s.RedLight, s.Deniz, At(10));
        DeviceRules.StartSession(s.Data, a, Now);

        Assert.NotNull(AppointmentRules.Cancel(a));
        Assert.NotNull(AppointmentRules.MarkNoShow(a, Now));
        Assert.Equal(AppointmentStatus.CheckedIn, a.Status);
    }

    [Fact]
    public void Early_started_session_can_be_completed_before_its_start_time()
    {
        var s = new Studio();
        var a = s.Add(s.Ayse, s.RedLight, s.Deniz, At(10, 15));
        DeviceRules.StartSession(s.Data, a, Now);           // 10:05'te başladı (10 dk erken)

        Assert.Null(AppointmentRules.Complete(s.Data, a, 5, At(10, 12)));
        Assert.Equal(AppointmentStatus.Completed, a.Status);
        Assert.Equal(7, DeviceRules.ActualMinutes(a));
    }

    [Fact]
    public void Completed_session_adds_real_minutes_to_both_paired_devices()
    {
        var s = new Studio();
        var a = s.Add(s.Ayse, s.Sauna, s.Deniz, At(10), 45);
        DeviceRules.StartSession(s.Data, a, Now);
        AppointmentRules.Complete(s.Data, a, null, Now.AddMinutes(50));

        Assert.Equal(50, s.Sauna.MinutesSinceService);
        Assert.Equal(50, s.Cold.MinutesSinceService);
        Assert.Equal(0, s.RedLight.MinutesSinceService);
    }

    [Fact]
    public void Device_with_running_session_cannot_go_to_maintenance()
    {
        var s = new Studio();
        var a = s.Add(s.Ayse, s.Sauna, s.Deniz, At(10), 45);
        DeviceRules.StartSession(s.Data, a, Now);

        // Eşli soğuk küvet de seansta sayılır
        Assert.NotNull(DeviceRules.StartMaintenance(s.Data, s.Cold, "", Now));
        Assert.Equal(DeviceStatus.Available, s.Cold.Status);

        Assert.Null(DeviceRules.StartMaintenance(s.Data, s.RedLight, " Lamba kontrolü ", Now));
        Assert.Equal(DeviceStatus.Maintenance, s.RedLight.Status);
        Assert.Equal("Lamba kontrolü", s.RedLight.MaintenanceNote);
        Assert.Equal(Now, s.RedLight.MaintenanceSince);
    }

    [Fact]
    public void Ending_maintenance_resets_the_service_counter()
    {
        var s = new Studio();
        s.RedLight.MinutesSinceService = 251 * 60;
        Assert.True(DeviceRules.IsServiceDue(s.RedLight));

        DeviceRules.StartMaintenance(s.Data, s.RedLight, "Lamba değişimi", Now);
        Assert.Null(DeviceRules.EndMaintenance(s.RedLight, Now.AddHours(2)));

        Assert.Equal(DeviceStatus.Available, s.RedLight.Status);
        Assert.Equal(0, s.RedLight.MinutesSinceService);
        Assert.Equal(Now.AddHours(2), s.RedLight.LastServiceAt);
        Assert.Equal(250, DeviceRules.ServiceHoursLeft(s.RedLight));
        Assert.NotNull(DeviceRules.EndMaintenance(s.RedLight, Now));   // zaten bakımda değil
    }

    [Fact]
    public void Affected_appointments_include_paired_device_and_skip_finished_ones()
    {
        var s = new Studio();
        var past = s.Add(s.Ayse, s.Sauna, s.Deniz, At(9), 45);
        past.Status = AppointmentStatus.Completed;
        var later = s.Add(s.Can, s.Sauna, s.Burak, At(14), 45);
        var cancelled = s.Add(s.Ayse, s.Sauna, s.Deniz, At(16), 45);
        cancelled.Status = AppointmentStatus.Cancelled;

        var affected = DeviceRules.AffectedAppointments(s.Data, s.Cold, Now);
        Assert.Equal(new[] { later }, affected);
    }

    [Fact]
    public void Next_appointment_and_occupancy()
    {
        var s = new Studio();
        s.Add(s.Ayse, s.Sauna, s.Deniz, At(9), 45).Status = AppointmentStatus.Completed;
        var next = s.Add(s.Can, s.Sauna, s.Burak, At(13), 45);
        s.Add(s.Ayse, s.Sauna, s.Deniz, At(15), 45).Status = AppointmentStatus.Cancelled;
        s.Add(s.Can, s.Sauna, s.Burak, At(18), 90);

        Assert.Same(next, DeviceRules.NextAppointment(s.Data, s.Cold, Now));   // soğuk küvet saunanınkini gösterir
        // 45 + 45 + 90 = 180 dk / 720 dk açık saat = %25 (iptal sayılmaz)
        Assert.Equal(25, DeviceRules.OccupancyPercent(s.Data, s.Sauna, TestData.Today));
    }

    [Theory]
    [InlineData(725, "12:05")]
    [InlineData(0.4, "00:01")]
    [InlineData(-130, "+02:10")]
    [InlineData(3725, "1:02:05")]
    public void Countdown_text(double seconds, string expected)
    {
        Assert.Equal(expected, Format.Countdown(TimeSpan.FromSeconds(seconds)));
    }
}
