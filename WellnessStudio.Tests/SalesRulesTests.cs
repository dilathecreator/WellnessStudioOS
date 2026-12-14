namespace WellnessStudio.Tests;

public class SalesRulesTests
{
    private static readonly PackageTemplate RedLight10 = new()
    {
        Id = 1, Name = "10 Seans Red Light", Service = ServiceType.RedLight, SessionCount = 10, Price = 3500m, ValidityDays = 90
    };

    [Fact]
    public void Package_expiry_is_purchase_day_plus_validity()
    {
        var package = SalesRules.CreatePackage(RedLight10, 5, TestData.Today);

        Assert.Equal(10, package.RemainingSessions);
        Assert.Equal(10, package.TotalSessions);
        Assert.Equal(TestData.Today.AddDays(90), package.ExpiryDate);
    }

    [Fact]
    public void Membership_lasts_one_calendar_month()
    {
        var template = new MembershipTemplate { Name = "Aylık", CoveredServices = { ServiceType.RedLight } };
        var membership = SalesRules.CreateMembership(template, 1, new DateOnly(2026, 12, 12));

        Assert.Equal(new DateOnly(2027, 1, 11), membership.EndDate);
    }

    [Fact]
    public void Inactive_template_cannot_be_sold()
    {
        var template = new PackageTemplate { IsActive = false };
        Assert.Throws<InvalidOperationException>(() => SalesRules.CreatePackage(template, 1, TestData.Today));
    }

    [Fact]
    public void Selling_adds_package_and_payment_with_new_ids()
    {
        var data = new StudioData();
        var client = new Client { Id = data.NextId(), FirstName = "A" };

        var package = SalesRules.SellPackage(data, client, RedLight10, PaymentMethod.Cash, new DateTime(2026, 12, 12, 10, 0, 0));

        Assert.Single(client.Packages);
        var payment = Assert.Single(client.Payments);
        Assert.Equal(3500m, payment.Amount);
        Assert.Equal(PaymentMethod.Cash, payment.Method);
        Assert.NotEqual(package.Id, payment.Id);
    }
}
