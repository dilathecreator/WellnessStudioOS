namespace WellnessStudio;

/// <summary>Satışa sunulan paket. Örn: "10 Seans Red Light – 3.500 ₺ – 90 gün".</summary>
public class PackageTemplate
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public ServiceType Service { get; set; }
    public int SessionCount { get; set; }
    public decimal Price { get; set; }
    // Satış gününden itibaren kaç gün geçerli
    public int ValidityDays { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>Aylık üyelik. Kapsadığı hizmetlerde seans düşmeden kullanılır.</summary>
public class MembershipTemplate
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public List<ServiceType> CoveredServices { get; set; } = new();
    public decimal MonthlyPrice { get; set; }
    // Günde en fazla kaç seans. Boş (null) = sınırsız.
    public int? DailyLimit { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>Danışana satılmış paket. Her seansta kalan seans bir azalır.</summary>
public class ClientPackage
{
    public int Id { get; set; }
    // Satış anındaki bilgiler kopyalanır: şablon sonradan değişse de satılan paket değişmez.
    public string Name { get; set; } = "";
    public ServiceType Service { get; set; }
    public int TotalSessions { get; set; }
    public int RemainingSessions { get; set; }
    public DateOnly PurchaseDate { get; set; }
    public DateOnly ExpiryDate { get; set; }
}

/// <summary>Danışana satılmış aylık üyelik.</summary>
public class ClientMembership
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public List<ServiceType> CoveredServices { get; set; } = new();
    public int? DailyLimit { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>Ödeme kaydı.</summary>
public class Payment
{
    public int Id { get; set; }
    public decimal Amount { get; set; }
    public DateTime PaidAt { get; set; }
    public PaymentMethod Method { get; set; }
    public string Note { get; set; } = "";
}
