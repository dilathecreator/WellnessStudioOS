namespace WellnessStudio.Tests;

public class DemoDataTests
{
    private static StudioData Data => TestData.Demo;

    [Fact]
    public void Demo_has_users_clients_and_templates()
    {
        Assert.Equal(4, Data.Users.Count);
        Assert.Equal(25, Data.Clients.Count);
        Assert.Equal(5, Data.PackageTemplates.Count);
        Assert.Equal(2, Data.MembershipTemplates.Count);
    }

    [Fact]
    public void Passwords_are_stored_as_hashes()
    {
        Assert.All(Data.Users, u => Assert.StartsWith("$2", u.PasswordHash));
        Assert.True(Passwords.Verify("1234", Data.Settings.KioskPinHash));
    }

    [Fact]
    public void Clients_without_consent_have_no_history()
    {
        var missing = Data.Clients.Where(c => !c.ConsentComplete).ToList();
        Assert.Equal(3, missing.Count);
        Assert.All(missing, c => Assert.Empty(c.History));
    }

    [Fact]
    public void Ids_and_phones_are_unique()
    {
        Assert.Equal(Data.Clients.Count, Data.Clients.Select(c => c.Phone).Distinct().Count());
        var ids = Data.Clients.Select(c => c.Id)
            .Concat(Data.Clients.SelectMany(c => c.Packages).Select(p => p.Id))
            .Concat(Data.Users.Select(u => u.Id))
            .ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
        Assert.All(ids, id => Assert.True(id <= Data.LastId));
    }

    [Fact]
    public void Packages_never_go_below_zero_and_blocked_services_are_not_used()
    {
        foreach (var client in Data.Clients)
        {
            Assert.All(client.Packages, p => Assert.InRange(p.RemainingSessions, 0, p.TotalSessions));
            var blocked = client.HealthWarnings.SelectMany(w => w.BlockedServices).ToHashSet();
            Assert.DoesNotContain(client.History, h => blocked.Contains(h.Service));
        }
    }

    [Fact]
    public void History_covers_the_last_90_days()
    {
        var all = Data.Clients.SelectMany(c => c.History).ToList();
        Assert.True(all.Count > 200);
        Assert.All(all, h => Assert.InRange(h.Date, new DateTime(2026, 9, 13), new DateTime(2026, 12, 12)));
        Assert.All(all.Where(h => h.Score is not null), h => Assert.InRange(h.Score!.Value, 1, 5));
    }

    [Fact]
    public void Same_seed_gives_same_data()
    {
        var again = DemoData.Create(new DateTime(2026, 12, 12, 9, 0, 0));
        Assert.Equal(Data.Clients.Select(c => c.Phone), again.Clients.Select(c => c.Phone));
        Assert.Equal(Data.Clients.Sum(c => c.History.Count), again.Clients.Sum(c => c.History.Count));
    }
}

public class DemoAppointmentTests
{
    private static StudioData Data => TestData.Demo;

    [Fact]
    public void Demo_has_six_devices_with_paired_sauna()
    {
        Assert.Equal(6, Data.Devices.Count);
        var sauna = Data.Devices.Single(d => d.Type == DeviceType.Sauna);
        var cold = Data.Devices.Single(d => d.Type == DeviceType.ColdPlunge);
        Assert.Equal(cold.Id, sauna.PairedDeviceId);
    }

    [Fact]
    public void Demo_has_past_and_upcoming_appointments()
    {
        var today = TestData.Today;
        Assert.Contains(Data.Appointments, a => a.Day < today && a.Status == AppointmentStatus.Completed);
        for (int d = 0; d <= 6; d++)
            Assert.True(Data.Appointments.Count(a => a.Day == today.AddDays(d)) >= 5, $"{d}. günde yeterli randevu yok");
    }

    [Fact]
    public void Demo_appointments_never_conflict()
    {
        foreach (var a in Data.Appointments.Where(AppointmentRules.IsActive))
            Assert.Empty(AppointmentRules.Conflicts(Data, a));
    }

    [Fact]
    public void Demo_appointments_respect_hours_devices_and_warnings()
    {
        foreach (var a in Data.Appointments)
        {
            var device = Data.Devices.Single(d => d.Id == a.DeviceId);
            var client = Data.Clients.Single(c => c.Id == a.ClientId);
            Assert.Equal(AppointmentRules.DeviceTypeFor(a.Service), device.Type);
            Assert.InRange(a.Start.Hour, AppointmentRules.OpenHour, AppointmentRules.CloseHour - 1);
            Assert.True(a.End <= a.Start.Date.AddHours(AppointmentRules.CloseHour));
            Assert.Null(AppointmentRules.BlockingWarning(client, a.Service));
            Assert.Equal(UserRole.Therapist, Data.Users.Single(u => u.Id == a.TherapistId).Role);
        }
    }

    [Fact]
    public void Upcoming_appointments_belong_to_clients_with_consent()
    {
        foreach (var a in Data.Appointments.Where(AppointmentRules.IsOpen))
            Assert.True(Data.Clients.Single(c => c.Id == a.ClientId).ConsentComplete);
    }

    [Fact]
    public void Past_appointments_of_today_are_resolved_when_created_in_the_afternoon()
    {
        var now = new DateTime(2026, 12, 12, 15, 0, 0);
        var data = DemoData.Create(now);
        var today = data.Appointments.Where(a => a.Day == TestData.Today).ToList();
        Assert.Contains(today, a => a.Status == AppointmentStatus.Completed);
        Assert.All(today.Where(a => a.End <= now), a =>
            Assert.True(a.Status is AppointmentStatus.Completed or AppointmentStatus.NoShow));
        Assert.All(data.Clients.SelectMany(c => c.Packages), p => Assert.True(p.RemainingSessions >= 0));
    }

    [Theory]
    [InlineData(10, 10)]
    [InlineData(15, 0)]
    public void Running_demo_sessions_follow_device_rules(int hour, int minute)
    {
        var now = new DateTime(2026, 12, 12, hour, minute, 0);
        var data = DemoData.Create(now);
        var running = data.Appointments.Where(a => a.StartedAt is not null).ToList();

        Assert.All(running, a =>
        {
            Assert.Equal(AppointmentStatus.CheckedIn, a.Status);
            Assert.True(a.StartedAt <= now && a.Start <= now && a.End > now);
        });
        // Bir terapist ve bir cihaz (eşlisiyle) aynı anda tek seans yürütür.
        Assert.Equal(running.Count, running.Select(a => a.TherapistId).Distinct().Count());
        foreach (var device in data.Devices)
            Assert.True(running.Count(a => AppointmentRules.OccupiedDevices(data, device.Id).Contains(a.DeviceId)) <= 1);
    }

    [Fact]
    public void Demo_devices_have_service_history()
    {
        Assert.All(Data.Devices, d => Assert.NotNull(d.LastServiceAt));
        Assert.True(DeviceRules.IsServiceDue(Data.Devices.Single(d => d.Type == DeviceType.ColdPlunge)));
        Assert.Contains(Data.Devices, d => !DeviceRules.IsServiceDue(d));
    }

    [Fact]
    public void Old_data_file_gets_default_devices()
    {
        var old = new StudioData();
        DemoData.AddDevices(old);
        Assert.Equal(6, old.Devices.Count);
        Assert.Equal(old.Devices.Count, old.Devices.Select(d => d.Id).Distinct().Count());
    }
}
