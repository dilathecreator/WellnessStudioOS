namespace WellnessStudio;

/// <summary>Uygulamaya giriş yapan personel (yönetici, resepsiyon, terapist).</summary>
public class User
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public string Username { get; set; } = "";
    // Şifrenin kendisi değil, BCrypt ile üretilmiş özeti (hash) saklanır.
    public string PasswordHash { get; set; } = "";
    public UserRole Role { get; set; }
    public bool IsActive { get; set; } = true;

    public override string ToString()
    {
        return FullName;
    }
}
