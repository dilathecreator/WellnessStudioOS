namespace WellnessStudio.Tests;

public class AppointmentRulesTests
{
    // Sabit "şu an": 12.12.2026 saat 08:00 (stüdyo açılmadan önce, böylece bugünün saatleri geçmiş sayılmaz)
    private static readonly DateTime Now = new(2026, 12, 12, 8, 0, 0);

    /// <summary>Küçük bir stüdyo: 2 terapist, red light + sauna/soğuk küvet, red light paketi olan bir danışan.</summary>
    private sealed class Studio
    {
        public StudioData Data { get; } = new();
        public Device RedLight1 { get; }
        public Device RedLight2 { get; }
        public Device Sauna { get; }
        public Device Cold { get; }
        public User Deniz { get; }
        public User Burak { get; }
        public Client Ayse { get; }
        public Client Can { get; }

        public Studio()
        {
            RedLight1 = AddDevice("Red Light 1", DeviceType.RedLightPanel);
            RedLight2 = AddDevice("Red Light 2", DeviceType.RedLightPanel);
            Sauna = AddDevice("Sauna", DeviceType.Sauna);
            Cold = AddDevice("Soğuk Küvet", DeviceType.ColdPlunge);
            Sauna.PairedDeviceId = Cold.Id;
            Deniz = AddTherapist("Deniz Arslan");
            Burak = AddTherapist("Burak Şahin");
            Ayse = AddClient("Ayşe");
            Can = AddClient("Can");
            Ayse.Packages.Add(TestData.Package(ServiceType.RedLight, 5, 30, id: Data.NextId()));
            Ayse.Packages.Add(TestData.Package(ServiceType.SaunaColdPlunge, 5, 30, id: Data.NextId()));
            Can.Packages.Add(TestData.Package(ServiceType.SaunaColdPlunge, 5, 30, id: Data.NextId()));
        }

        private Device AddDevice(string name, DeviceType type)
        {
            var d = new Device { Id = Data.NextId(), Name = name, Type = type };
            Data.Devices.Add(d);
            return d;
        }

        private User AddTherapist(string name)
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

        public Appointment Draft(Client client, Device device, User therapist, int hour, int minute = 0, int minutes = 20,
            ServiceType? service = null) => new()
        {
            ClientId = client.Id,
            DeviceId = device.Id,
            TherapistId = therapist.Id,
            Service = service ?? (device.Type == DeviceType.Sauna ? ServiceType.SaunaColdPlunge : ServiceType.RedLight),
            Start = new DateTime(2026, 12, 12, hour, minute, 0),
            Minutes = minutes,
        };

        /// <summary>Kurallardan geçirip ekler (geçemezse test hata verir).</summary>
        public Appointment Book(Appointment a)
        {
            Assert.Empty(AppointmentRules.Validate(Data, a, Now));
            a.Id = Data.NextId();
            Data.Appointments.Add(a);
            return a;
        }
    }

    [Theory]
    [InlineData(ServiceType.RedLight, DeviceType.RedLightPanel)]
    [InlineData(ServiceType.SaunaColdPlunge, DeviceType.Sauna)]
    [InlineData(ServiceType.HydrogenWater, DeviceType.HydrogenStation)]
    [InlineData(ServiceType.BreathHrv, DeviceType.BreathRoom)]
    public void Each_service_has_a_device_type(ServiceType service, DeviceType type)
    {
        Assert.Equal(type, AppointmentRules.DeviceTypeFor(service));
    }

    [Fact]
    public void Valid_appointment_has_no_errors()
    {
        var s = new Studio();
        Assert.Empty(AppointmentRules.Validate(s.Data, s.Draft(s.Ayse, s.RedLight1, s.Deniz, 10), Now));
    }

    [Fact]
    public void Same_device_overlap_is_rejected_but_touching_is_allowed()
    {
        var s = new Studio();
        s.Book(s.Draft(s.Ayse, s.RedLight1, s.Deniz, 10));                     // 10:00–10:20

        var overlap = s.Draft(s.Can, s.RedLight1, s.Burak, 10, 10, service: ServiceType.RedLight);
        s.Can.Packages.Add(TestData.Package(ServiceType.RedLight, 5, 30, id: s.Data.NextId()));
        Assert.Contains(AppointmentRules.Validate(s.Data, overlap, Now), e => e.Contains("Red Light 1 bu saatte dolu"));

        var touching = s.Draft(s.Can, s.RedLight1, s.Burak, 10, 20);            // 10:20'de başlar
        Assert.Empty(AppointmentRules.Validate(s.Data, touching, Now));
    }

    [Fact]
    public void Same_therapist_cannot_be_in_two_sessions()
    {
        var s = new Studio();
        s.Can.Packages.Add(TestData.Package(ServiceType.RedLight, 5, 30, id: s.Data.NextId()));
        s.Book(s.Draft(s.Ayse, s.RedLight1, s.Deniz, 10));
        var errors = AppointmentRules.Validate(s.Data, s.Draft(s.Can, s.RedLight2, s.Deniz, 10, 5), Now);
        Assert.Contains(errors, e => e.Contains("Deniz Arslan bu saatte başka bir seansta"));
    }

    [Fact]
    public void Sauna_appointment_occupies_the_paired_cold_plunge()
    {
        var s = new Studio();
        Assert.Equal(new[] { s.Sauna.Id, s.Cold.Id }, AppointmentRules.OccupiedDevices(s.Data, s.Sauna.Id));
        Assert.Contains(s.Sauna.Id, AppointmentRules.OccupiedDevices(s.Data, s.Cold.Id));

        s.Book(s.Draft(s.Ayse, s.Sauna, s.Deniz, 11, minutes: 45));
        var second = s.Draft(s.Can, s.Sauna, s.Burak, 11, 30, minutes: 45);
        Assert.Contains(AppointmentRules.Validate(s.Data, second, Now), e => e.Contains("Sauna bu saatte dolu"));
    }

    [Fact]
    public void Paired_device_in_maintenance_blocks_sauna()
    {
        var s = new Studio();
        s.Cold.Status = DeviceStatus.Maintenance;
        var errors = AppointmentRules.Validate(s.Data, s.Draft(s.Ayse, s.Sauna, s.Deniz, 11, minutes: 45), Now);
        Assert.Contains(errors, e => e.Contains("Soğuk Küvet bakımda"));
        Assert.DoesNotContain(s.Cold, AppointmentRules.DevicesFor(s.Data, ServiceType.SaunaColdPlunge));
    }

    [Fact]
    public void Cancelled_and_no_show_appointments_free_the_slot()
    {
        var s = new Studio();
        s.Can.Packages.Add(TestData.Package(ServiceType.RedLight, 5, 30, id: s.Data.NextId()));
        var first = s.Book(s.Draft(s.Ayse, s.RedLight1, s.Deniz, 10));
        Assert.Null(AppointmentRules.Cancel(first));
        Assert.Empty(AppointmentRules.Validate(s.Data, s.Draft(s.Can, s.RedLight1, s.Deniz, 10), Now));
    }

    [Fact]
    public void Wrong_device_hours_and_past_are_rejected()
    {
        var s = new Studio();
        var wrongDevice = s.Draft(s.Ayse, s.Sauna, s.Deniz, 10, service: ServiceType.RedLight);
        Assert.Contains(AppointmentRules.Validate(s.Data, wrongDevice, Now), e => e.Contains("uygun değil"));

        var late = s.Draft(s.Ayse, s.RedLight1, s.Deniz, 20, 50);               // 21:10'da biter
        Assert.Contains(AppointmentRules.Validate(s.Data, late, Now), e => e.Contains("09:00 – 21:00"));

        var past = s.Draft(s.Ayse, s.RedLight1, s.Deniz, 10);
        Assert.Contains(AppointmentRules.Validate(s.Data, past, Now.AddHours(4)), e => e.Contains("Geçmiş"));
    }

    [Fact]
    public void Blocking_health_warning_prevents_booking()
    {
        var s = new Studio();
        s.Ayse.HealthWarnings.Add(new HealthWarning { Description = "Işığa duyarlılık", BlockedServices = { ServiceType.RedLight } });
        var errors = AppointmentRules.Validate(s.Data, s.Draft(s.Ayse, s.RedLight1, s.Deniz, 10), Now);
        Assert.Contains(errors, e => e.Contains("Işığa duyarlılık"));
    }

    [Fact]
    public void Client_without_package_cannot_book()
    {
        var s = new Studio();
        var errors = AppointmentRules.Validate(s.Data, s.Draft(s.Can, s.RedLight1, s.Deniz, 10), Now);
        Assert.Contains(errors, e => e.Contains("paket veya üyelik yok"));
    }

    [Fact]
    public void Remaining_sessions_reserved_by_open_appointments_block_new_ones()
    {
        var s = new Studio();
        s.Ayse.Packages[0].RemainingSessions = 1;
        s.Book(s.Draft(s.Ayse, s.RedLight1, s.Deniz, 10));
        var second = s.Draft(s.Ayse, s.RedLight1, s.Deniz, 14);
        Assert.Contains(AppointmentRules.Validate(s.Data, second, Now), e => e.Contains("başka randevulara ayrılmış"));
    }

    [Fact]
    public void Membership_daily_limit_is_respected()
    {
        var s = new Studio();
        s.Can.Memberships.Add(TestData.Membership(1, ServiceType.RedLight));
        s.Book(s.Draft(s.Can, s.RedLight1, s.Deniz, 10));
        var second = s.Draft(s.Can, s.RedLight1, s.Deniz, 15);
        Assert.Contains(AppointmentRules.Validate(s.Data, second, Now), e => e.Contains("sınırı doldu"));
    }

    [Fact]
    public void Complete_uses_package_and_writes_history()
    {
        var s = new Studio();
        var a = s.Book(s.Draft(s.Ayse, s.RedLight1, s.Deniz, 10));
        var package = s.Ayse.Packages[0];

        Assert.Null(AppointmentRules.Complete(s.Data, a, 4, Now.AddHours(3)));
        Assert.Equal(AppointmentStatus.Completed, a.Status);
        Assert.Equal(4, package.RemainingSessions);
        Assert.Equal(package.Id, a.UsedPackageId);
        var record = Assert.Single(s.Ayse.History);
        Assert.Equal(4, record.Score);
        Assert.Equal(ServiceType.RedLight, record.Service);
    }

    [Fact]
    public void Complete_with_membership_does_not_use_package()
    {
        var s = new Studio();
        s.Ayse.Memberships.Add(TestData.Membership(null, ServiceType.RedLight));
        var a = s.Book(s.Draft(s.Ayse, s.RedLight1, s.Deniz, 10));
        Assert.Null(AppointmentRules.Complete(s.Data, a, null, Now.AddHours(3)));
        Assert.Equal(99, a.UsedMembershipId);
        Assert.Equal(5, s.Ayse.Packages[0].RemainingSessions);
    }

    [Fact]
    public void Complete_is_blocked_without_consent_or_before_start()
    {
        var s = new Studio();
        var a = s.Book(s.Draft(s.Ayse, s.RedLight1, s.Deniz, 10));

        Assert.Contains("saati gelmeden", AppointmentRules.Complete(s.Data, a, null, Now));

        s.Ayse.RiskFormSigned = false;
        Assert.Contains("Onam eksik", AppointmentRules.Complete(s.Data, a, null, Now.AddHours(3)));
        Assert.Equal(AppointmentStatus.Planned, a.Status);
        Assert.Equal(5, s.Ayse.Packages[0].RemainingSessions);
        Assert.Empty(s.Ayse.History);
    }

    [Fact]
    public void Status_changes_follow_the_rules()
    {
        var s = new Studio();
        var a = s.Book(s.Draft(s.Ayse, s.RedLight1, s.Deniz, 10));

        Assert.NotNull(AppointmentRules.MarkNoShow(a, Now));       // saat gelmeden olmaz
        Assert.Null(AppointmentRules.CheckIn(a, Now));
        Assert.Equal(AppointmentStatus.CheckedIn, a.Status);
        Assert.NotNull(AppointmentRules.CheckIn(a, Now));               // iki kez "geldi" olmaz
        Assert.Null(AppointmentRules.Complete(s.Data, a, 5, Now.AddHours(3)));
        Assert.NotNull(AppointmentRules.Cancel(a));                // tamamlanmış randevu iptal edilemez
    }

    [Fact]
    public void Overlapping_appointments_get_separate_lanes()
    {
        var day = new DateTime(2026, 12, 12);
        Appointment At(int id, int hour, int minute, int minutes) => new() { Id = id, Start = day.AddHours(hour).AddMinutes(minute), Minutes = minutes };
        var items = new List<Appointment> { At(1, 10, 0, 45), At(2, 10, 15, 20), At(3, 10, 45, 20), At(4, 12, 0, 20) };

        var lanes = CalendarPage.AssignLanes(items);
        Assert.Equal((0, 2), lanes[1]);
        Assert.Equal((1, 2), lanes[2]);
        Assert.Equal((0, 1), lanes[3]);   // 10:45: önceki ikisi bitti, yeni küme → sütunun tamamı
        Assert.Equal((0, 1), lanes[4]);   // tek başına: sütunun tamamı
    }

    [Fact]
    public void Only_admin_and_reception_can_book()
    {
        Assert.True(Session.CanBook(UserRole.Admin));
        Assert.True(Session.CanBook(UserRole.Reception));
        Assert.False(Session.CanBook(UserRole.Therapist));
    }
}
