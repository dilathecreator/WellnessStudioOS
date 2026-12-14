namespace WellnessStudio;

/// <summary>
/// PAKET VE ÜYELİK KURALLARI.
/// Bu metotlar dosya, ekran veya saat bilmez: "bugün" parametre olarak gelir.
/// Aynı girdiye hep aynı sonucu verdikleri için birim testi çok kolaydır.
/// </summary>
public static class PackageRules
{
    // "Bitmek üzere": kalan seans ≤ 2 VEYA bitişe ≤ 7 gün
    public const int EndingSoonSessions = 2;
    public const int EndingSoonDays = 7;

    /// <summary>Paket o gün kullanılabilir mi? Seansı kalmış ve süresi dolmamış olmalı.</summary>
    public static bool IsUsable(ClientPackage package, DateOnly day)
    {
        return package.RemainingSessions > 0 && package.ExpiryDate >= day;
    }

    /// <summary>Bitişe kaç gün kaldı (bitiş günü = 0).</summary>
    public static int DaysLeft(ClientPackage package, DateOnly today)
    {
        return package.ExpiryDate.DayNumber - today.DayNumber;
    }

    public static bool IsEndingSoon(ClientPackage package, DateOnly today)
    {
        return IsUsable(package, today) &&
               (package.RemainingSessions <= EndingSoonSessions || DaysLeft(package, today) <= EndingSoonDays);
    }

    /// <summary>Paketin durumu. Süresi dolmuşsa seansı kalsa bile "Süresi doldu" sayılır.</summary>
    public static PackageState GetState(ClientPackage package, DateOnly today)
    {
        if (package.ExpiryDate < today)
            return PackageState.Expired;
        if (package.RemainingSessions <= 0)
            return PackageState.Depleted;
        if (IsEndingSoon(package, today))
            return PackageState.EndingSoon;
        return PackageState.Active;
    }

    /// <summary>Üyelik o gün geçerli mi? İptal edilmemiş ve tarih aralığının içinde.</summary>
    public static bool IsActive(ClientMembership membership, DateOnly day)
    {
        return membership.IsActive && membership.StartDate <= day && day <= membership.EndDate;
    }

    public static bool HasActiveMembership(Client client, DateOnly today)
    {
        return client.Memberships.Any(m => IsActive(m, today));
    }

    public static bool HasUsablePackage(Client client, DateOnly today)
    {
        return client.Packages.Any(p => IsUsable(p, today));
    }

    /// <summary>
    /// "Bu danışan bu hizmeti bu gün alabilir mi, alırsa NEREDEN düşülür?"
    /// Kural sırası:
    ///   1) Hizmeti kapsayan, geçerli ve günlük sınırı dolmamış ÜYELİK varsa o kullanılır (seans düşmez).
    ///   2) Yoksa o hizmetin kullanılabilir paketlerinden BİTİŞİ EN YAKIN olan kullanılır.
    ///   3) Hiçbiri yoksa izin verilmez.
    /// </summary>
    /// <param name="membershipSessionsToday">Danışanın o gün üyelikle aldığı seans sayısı (günlük sınır için).</param>
    public static Entitlement Resolve(Client client, ServiceType service, DateOnly day, int membershipSessionsToday = 0)
    {
        bool limitReached = false;

        var membership = client.Memberships
            .Where(m => IsActive(m, day) && m.CoveredServices.Contains(service))
            .OrderByDescending(m => m.EndDate)
            .FirstOrDefault();
        if (membership is not null)
        {
            if (membership.DailyLimit is null || membershipSessionsToday < membership.DailyLimit)
                return new Entitlement { Membership = membership };
            limitReached = true;
        }

        var package = client.Packages
            .Where(p => p.Service == service && IsUsable(p, day))
            .OrderBy(p => p.ExpiryDate)
            .ThenBy(p => p.PurchaseDate)
            .FirstOrDefault();
        if (package is not null)
            return new Entitlement { Package = package };

        return new Entitlement
        {
            Error = limitReached
                ? "Üyeliğin bugünkü seans sınırı doldu ve kullanılabilir paket yok."
                : "Bu hizmet için geçerli paket veya üyelik yok. Önce paket satın."
        };
    }

    /// <summary>Seans tamamlanınca hakkı kullanır: paketse 1 seans düşer, üyelikse seans düşmez.</summary>
    public static void Consume(Entitlement entitlement, DateOnly day)
    {
        if (entitlement.Membership is not null)
        {
            if (!IsActive(entitlement.Membership, day))
                throw new InvalidOperationException("Üyelik bu tarihte geçerli değil.");
            return;
        }
        if (entitlement.Package is null || !IsUsable(entitlement.Package, day))
            throw new InvalidOperationException("Süresi dolmuş veya bitmiş paketten seans düşülemez.");
        entitlement.Package.RemainingSessions--;
    }
}

/// <summary>Resolve sonucu: ya bir üyelik ya bir paket ya da hata mesajı.</summary>
public class Entitlement
{
    public ClientMembership? Membership { get; set; }
    public ClientPackage? Package { get; set; }
    public string? Error { get; set; }
    public bool IsAllowed => Error is null;
}
