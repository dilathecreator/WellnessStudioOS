namespace WellnessStudio.Tests;

public class PackageRulesTests
{
    private static readonly DateOnly Today = TestData.Today;

    [Fact]
    public void Expired_package_is_not_usable_even_with_sessions_left()
    {
        var package = TestData.Package(ServiceType.RedLight, remaining: 5, expiresInDays: -1);
        Assert.False(PackageRules.IsUsable(package, Today));
        Assert.Equal(PackageState.Expired, PackageRules.GetState(package, Today));
    }

    [Fact]
    public void Package_is_usable_on_its_expiry_day()
    {
        var package = TestData.Package(ServiceType.RedLight, remaining: 5, expiresInDays: 0);
        Assert.True(PackageRules.IsUsable(package, Today));
    }

    [Theory]
    [InlineData(2, 30, PackageState.EndingSoon)]   // 2 seans kaldı
    [InlineData(5, 7, PackageState.EndingSoon)]    // 7 gün kaldı
    [InlineData(3, 8, PackageState.Active)]
    [InlineData(0, 30, PackageState.Depleted)]
    public void State_follows_ending_soon_rule(int remaining, int days, PackageState expected)
    {
        var package = TestData.Package(ServiceType.RedLight, remaining, days);
        Assert.Equal(expected, PackageRules.GetState(package, Today));
    }

    [Fact]
    public void Membership_is_used_before_packages()
    {
        var client = new Client();
        client.Packages.Add(TestData.Package(ServiceType.RedLight, 5, 30));
        client.Memberships.Add(TestData.Membership(null, ServiceType.RedLight));

        var result = PackageRules.Resolve(client, ServiceType.RedLight, Today);

        Assert.NotNull(result.Membership);
        Assert.Null(result.Package);
    }

    [Fact]
    public void Package_with_nearest_expiry_is_used_first()
    {
        var client = new Client();
        client.Packages.Add(TestData.Package(ServiceType.RedLight, 5, 40, id: 1));
        client.Packages.Add(TestData.Package(ServiceType.RedLight, 5, 10, id: 2));
        client.Packages.Add(TestData.Package(ServiceType.HydrogenWater, 5, 2, id: 3));

        var result = PackageRules.Resolve(client, ServiceType.RedLight, Today);

        Assert.Equal(2, result.Package?.Id);
    }

    [Fact]
    public void Daily_limit_falls_back_to_package_then_fails()
    {
        var client = new Client();
        client.Memberships.Add(TestData.Membership(1, ServiceType.RedLight));

        var limited = PackageRules.Resolve(client, ServiceType.RedLight, Today, membershipSessionsToday: 1);
        Assert.False(limited.IsAllowed);
        Assert.Contains("sınırı", limited.Error);

        client.Packages.Add(TestData.Package(ServiceType.RedLight, 3, 30));
        var withPackage = PackageRules.Resolve(client, ServiceType.RedLight, Today, membershipSessionsToday: 1);
        Assert.NotNull(withPackage.Package);
    }

    [Fact]
    public void No_entitlement_gives_sell_package_message()
    {
        var result = PackageRules.Resolve(new Client(), ServiceType.BreathHrv, Today);
        Assert.False(result.IsAllowed);
        Assert.Contains("paket", result.Error);
    }

    [Fact]
    public void Consume_decreases_package_but_not_membership()
    {
        var package = TestData.Package(ServiceType.RedLight, 3, 30);
        PackageRules.Consume(new Entitlement { Package = package }, Today);
        Assert.Equal(2, package.RemainingSessions);

        var membership = TestData.Membership(null, ServiceType.RedLight);
        PackageRules.Consume(new Entitlement { Membership = membership }, Today);   // hata vermez, seans düşmez
    }

    [Fact]
    public void Consume_on_expired_package_throws()
    {
        var package = TestData.Package(ServiceType.RedLight, 3, -2);
        Assert.Throws<InvalidOperationException>(() => PackageRules.Consume(new Entitlement { Package = package }, Today));
    }
}
