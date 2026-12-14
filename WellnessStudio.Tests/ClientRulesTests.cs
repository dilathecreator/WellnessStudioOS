namespace WellnessStudio.Tests;

public class ClientRulesTests
{
    [Theory]
    [InlineData("0532 123 45 67", "05321234567")]
    [InlineData("+90 532 123 45 67", "05321234567")]
    [InlineData("532-123-4567", "05321234567")]
    [InlineData("(0532) 1234567", "05321234567")]
    [InlineData("0212 123 45 67", null)]   // sabit hat değil, cep telefonu olmalı
    [InlineData("12345", null)]
    [InlineData("", null)]
    public void NormalizePhone_accepts_common_formats(string input, string? expected)
    {
        Assert.Equal(expected, ClientRules.NormalizePhone(input));
    }

    [Fact]
    public void Valid_form_has_no_errors()
    {
        var errors = ClientRules.Validate("Ada", "Lovelace", "05321234567", "ada@ornek.com", new DateOnly(1990, 1, 1), TestData.Today);
        Assert.Empty(errors);
    }

    [Fact]
    public void Empty_form_lists_every_problem()
    {
        var errors = ClientRules.Validate(" ", "", "abc", "yanlis-eposta", TestData.Today.AddDays(1), TestData.Today);
        Assert.Equal(5, errors.Count);
    }

    [Fact]
    public void Phone_used_by_another_client_is_detected()
    {
        var data = new StudioData();
        data.Clients.Add(new Client { Id = 1, FirstName = "A", Phone = "05321234567" });

        Assert.True(ClientRules.IsPhoneUsed(data, "05321234567", exceptClientId: 2));
        Assert.False(ClientRules.IsPhoneUsed(data, "05321234567", exceptClientId: 1));   // kendisi
    }

    // --- Silme ---

    private static readonly DateTime Now = new(2026, 12, 12, 12, 0, 0);

    /// <summary>Adları birbirine çok benzeyen iki danışan: yanlış kaydın silinmediğini görmek için.</summary>
    private static (StudioData data, Client yilmaz, Client yildiz) TwoSimilarClients()
    {
        var data = new StudioData();
        var yilmaz = new Client { Id = data.NextId(), FirstName = "Ayşe", LastName = "Yılmaz", Phone = "05321111111" };
        var yildiz = new Client { Id = data.NextId(), FirstName = "Ayşe", LastName = "Yıldız", Phone = "05322222222" };
        data.Clients.Add(yilmaz);
        data.Clients.Add(yildiz);
        return (data, yilmaz, yildiz);
    }

    private static Appointment AppointmentFor(StudioData data, Client client, DateTime start, AppointmentStatus status) => new()
    {
        Id = data.NextId(),
        ClientId = client.Id,
        Start = start,
        Minutes = 30,
        Status = status,
    };

    [Fact]
    public void Delete_removes_only_the_client_with_that_id()
    {
        var (data, yilmaz, yildiz) = TwoSimilarClients();

        int removed = ClientRules.Delete(data, yildiz.Id);

        Assert.Equal(1, removed);
        Assert.Single(data.Clients);
        Assert.Same(yilmaz, data.Clients[0]);   // benzer isimli diğer danışan yerinde
    }

    [Fact]
    public void Delete_works_on_the_filtered_selection()
    {
        // Arama "Ayşe Yıl" iken iki danışan da listede. Seçili kart Yıldız → silinen Yıldız olmalı.
        var (data, yilmaz, yildiz) = TwoSimilarClients();
        var visible = data.Clients.Select(c => new ClientRow(c, TestData.Today))
                                  .Where(r => ClientsPage.Matches(r, "all", "Ayşe Yıl"))
                                  .ToList();
        Assert.Equal(2, visible.Count);

        var selected = visible.Single(r => r.Client.LastName == "Yıldız").Client;
        ClientRules.Delete(data, selected.Id);

        Assert.DoesNotContain(data.Clients, c => c.Id == yildiz.Id);
        Assert.Contains(data.Clients, c => c.Id == yilmaz.Id);
    }

    [Fact]
    public void Delete_removes_the_clients_appointments_too()
    {
        var (data, yilmaz, yildiz) = TwoSimilarClients();
        data.Appointments.Add(AppointmentFor(data, yilmaz, Now.AddDays(-3), AppointmentStatus.Completed));
        data.Appointments.Add(AppointmentFor(data, yildiz, Now.AddDays(-2), AppointmentStatus.Completed));

        ClientRules.Delete(data, yilmaz.Id);

        Assert.Single(data.Appointments);
        Assert.Equal(yildiz.Id, data.Appointments[0].ClientId);
    }

    [Fact]
    public void Delete_with_unknown_id_changes_nothing()
    {
        var (data, _, _) = TwoSimilarClients();
        Assert.Equal(0, ClientRules.Delete(data, 999));
        Assert.Equal(2, data.Clients.Count);
    }

    [Fact]
    public void Client_with_open_future_appointment_cannot_be_deleted()
    {
        var (data, yilmaz, _) = TwoSimilarClients();
        data.Appointments.Add(AppointmentFor(data, yilmaz, Now.AddDays(1), AppointmentStatus.Planned));

        string? error = ClientRules.CanDelete(data, yilmaz, Now);

        Assert.NotNull(error);
        Assert.Contains("1 açık randevu", error);
    }

    [Fact]
    public void Past_or_cancelled_appointments_do_not_block_delete()
    {
        var (data, yilmaz, yildiz) = TwoSimilarClients();
        data.Appointments.Add(AppointmentFor(data, yilmaz, Now.AddDays(-5), AppointmentStatus.Completed));
        data.Appointments.Add(AppointmentFor(data, yilmaz, Now.AddDays(2), AppointmentStatus.Cancelled));
        data.Appointments.Add(AppointmentFor(data, yildiz, Now.AddDays(1), AppointmentStatus.Planned));   // başkasının randevusu

        Assert.Null(ClientRules.CanDelete(data, yilmaz, Now));
    }
}
