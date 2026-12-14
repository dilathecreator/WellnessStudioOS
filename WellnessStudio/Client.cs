namespace WellnessStudio;

/// <summary>Danışan (stüdyonun müşterisi). Uyarıları, hedefleri, paketleri ve geçmişi kendi içinde tutulur.</summary>
public class Client
{
    public int Id { get; set; }
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    // Sadece rakam: 05321234567
    public string Phone { get; set; } = "";
    public string? Email { get; set; }
    public DateOnly? BirthDate { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }

    // KVKK ve risk onamı
    public bool KvkkApproved { get; set; }
    public bool RiskFormSigned { get; set; }
    public DateOnly? ConsentDate { get; set; }

    public List<HealthWarning> HealthWarnings { get; set; } = new();
    public List<Goal> Goals { get; set; } = new();
    public List<ClientPackage> Packages { get; set; } = new();
    public List<ClientMembership> Memberships { get; set; } = new();
    public List<Payment> Payments { get; set; } = new();
    // Tamamlanmış seanslar (ilerleme grafikleri ve özet sayılar için)
    public List<SessionRecord> History { get; set; } = new();

    public string FullName => $"{FirstName} {LastName}";
    // Seans başlatılabilmesi için iki onam da gerekli.
    public bool ConsentComplete => KvkkApproved && RiskFormSigned;

    public override string ToString()
    {
        return FullName;
    }
}

/// <summary>Sağlık uyarısı. Danışanın beyanına dayanan bir kayıttır; uygulama tıbbi değerlendirme yapmaz.</summary>
public class HealthWarning
{
    public int Id { get; set; }
    public string Description { get; set; } = "";
    // Bu uyarı nedeniyle verilmeyecek hizmetler. Boşsa sadece bilgi amaçlıdır.
    public List<ServiceType> BlockedServices { get; set; } = new();
    public DateTime CreatedAt { get; set; }
}

/// <summary>Danışanın hedefi. Örn: "Haftada 2 kez düzenli seans".</summary>
public class Goal
{
    public int Id { get; set; }
    public string Text { get; set; } = "";
    public DateOnly StartDate { get; set; }
    public GoalStatus Status { get; set; } = GoalStatus.Active;
}

/// <summary>Tamamlanmış bir seans. Score: seans sonrası his puanı (1–5), anket doldurulmadıysa boş.</summary>
public class SessionRecord
{
    public DateTime Date { get; set; }
    public ServiceType Service { get; set; }
    public int? Score { get; set; }
}
