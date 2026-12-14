namespace WellnessStudio.Tests;

/// <summary>Testlerde kullanılan sabit gün ve küçük örnek nesneler.</summary>
public static class TestData
{
    public static readonly DateOnly Today = new(2026, 12, 12);

    // Demo veri bir kez üretilir (BCrypt yavaş olduğu için her testte tekrar üretilmez).
    private static StudioData? demo;
    public static StudioData Demo => demo ??= DemoData.Create(new DateTime(2026, 12, 12, 9, 0, 0));

    public static ClientPackage Package(ServiceType service, int remaining, int expiresInDays, int total = 10, int id = 1) => new()
    {
        Id = id,
        Name = "Paket",
        Service = service,
        TotalSessions = total,
        RemainingSessions = remaining,
        PurchaseDate = Today.AddDays(-10),
        ExpiryDate = Today.AddDays(expiresInDays),
    };

    public static ClientMembership Membership(int? dailyLimit, params ServiceType[] covered) => new()
    {
        Id = 99,
        Name = "Üyelik",
        CoveredServices = covered.ToList(),
        DailyLimit = dailyLimit,
        StartDate = Today.AddDays(-5),
        EndDate = Today.AddDays(20),
    };
}
