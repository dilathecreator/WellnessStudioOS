namespace WellnessStudio;

/// <summary>Paket ve üyelik satışı: şablondan doğru tarihlerle kayıt oluşturur ve ödemeyi ekler.</summary>
public static class SalesRules
{
    /// <summary>Paket: seanslar dolu, bitiş = satış günü + geçerlilik günü.</summary>
    public static ClientPackage CreatePackage(PackageTemplate template, int id, DateOnly today)
    {
        if (!template.IsActive)
            throw new InvalidOperationException("Satıştan kaldırılmış paket satılamaz.");
        return new ClientPackage
        {
            Id = id,
            Name = template.Name,
            Service = template.Service,
            TotalSessions = template.SessionCount,
            RemainingSessions = template.SessionCount,
            PurchaseDate = today,
            ExpiryDate = today.AddDays(template.ValidityDays),
        };
    }

    /// <summary>Aylık üyelik: bugün başlar, bir ay sonrasının bir gün öncesinde biter (12 Ara → 11 Oca).</summary>
    public static ClientMembership CreateMembership(MembershipTemplate template, int id, DateOnly today)
    {
        if (!template.IsActive)
            throw new InvalidOperationException("Satıştan kaldırılmış üyelik satılamaz.");
        return new ClientMembership
        {
            Id = id,
            Name = template.Name,
            CoveredServices = new List<ServiceType>(template.CoveredServices),
            DailyLimit = template.DailyLimit,
            StartDate = today,
            EndDate = today.AddMonths(1).AddDays(-1),
            IsActive = true,
        };
    }

    /// <summary>Paketi satar: paket ve ödeme danışanın listelerine eklenir.</summary>
    public static ClientPackage SellPackage(StudioData data, Client client, PackageTemplate template,
                                            PaymentMethod method, DateTime now)
    {
        var package = CreatePackage(template, data.NextId(), DateOnly.FromDateTime(now));
        client.Packages.Add(package);
        client.Payments.Add(new Payment
        {
            Id = data.NextId(), Amount = template.Price, Method = method, PaidAt = now, Note = template.Name
        });
        return package;
    }

    /// <summary>Üyeliği satar (tek seferlik aylık ödeme; otomatik yenileme yok).</summary>
    public static ClientMembership SellMembership(StudioData data, Client client, MembershipTemplate template,
                                                  PaymentMethod method, DateTime now)
    {
        var membership = CreateMembership(template, data.NextId(), DateOnly.FromDateTime(now));
        client.Memberships.Add(membership);
        client.Payments.Add(new Payment
        {
            Id = data.NextId(), Amount = template.MonthlyPrice, Method = method, PaidAt = now, Note = template.Name
        });
        return membership;
    }
}
