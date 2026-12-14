namespace WellnessStudio.Tests;

/// <summary>Danışan listesi: rozetler (ClientRow), filtre ve arama (ClientsPage.Matches), ilerleme özeti.</summary>
public class ClientListTests
{
    private static ClientRow Row(Action<Client>? setup = null)
    {
        var client = new Client { Id = 1, FirstName = "İpek", LastName = "Erdoğan", Phone = "05321234567", KvkkApproved = true, RiskFormSigned = true };
        setup?.Invoke(client);
        return new ClientRow(client, TestData.Today);
    }

    [Fact]
    public void Badges_are_calculated_from_client_data()
    {
        var row = Row(c =>
        {
            c.RiskFormSigned = false;
            c.HealthWarnings.Add(new HealthWarning { Description = "x" });
            c.Packages.Add(TestData.Package(ServiceType.RedLight, 1, 30));
        });

        Assert.True(row.MissingConsent);
        Assert.True(row.HasWarning);
        Assert.True(row.EndingSoon);
        Assert.False(row.NoEntitlement);
    }

    [Fact]
    public void Client_with_only_expired_package_has_no_entitlement()
    {
        var row = Row(c => c.Packages.Add(TestData.Package(ServiceType.RedLight, 5, -1)));
        Assert.True(row.NoEntitlement);
        Assert.False(row.EndingSoon);
    }

    [Theory]
    [InlineData("all", "", true)]
    [InlineData("all", "ipek", true)]          // Türkçe İ / i
    [InlineData("all", "1234", true)]          // telefon rakamları
    [InlineData("all", "0532 123", true)]
    [InlineData("all", "mehmet", false)]
    [InlineData("consent", "", false)]
    public void Filter_and_search(string filter, string search, bool expected)
    {
        Assert.Equal(expected, ClientsPage.Matches(Row(), filter, search));
    }

    [Fact]
    public void Monthly_progress_counts_sessions_and_scores()
    {
        var history = new List<SessionRecord>
        {
            new() { Date = new DateTime(2026, 12, 1), Service = ServiceType.RedLight, Score = 4 },
            new() { Date = new DateTime(2026, 12, 5), Service = ServiceType.RedLight, Score = 5 },
            new() { Date = new DateTime(2026, 11, 3), Service = ServiceType.BreathHrv, Score = null },
            new() { Date = new DateTime(2026, 1, 3), Service = ServiceType.BreathHrv, Score = 1 },   // 6 aydan eski
        };

        var months = ProgressCharts.Summarize(history, TestData.Today);

        Assert.Equal(6, months.Count);
        Assert.Equal(new DateOnly(2026, 7, 1), months[0].Month);
        Assert.Equal(2, months[^1].Sessions);
        Assert.Equal(4.5, months[^1].AverageScore);
        Assert.Equal(1, months[^2].Sessions);
        Assert.Null(months[^2].AverageScore);
        Assert.Equal(3, months.Sum(m => m.Sessions));
    }
}
