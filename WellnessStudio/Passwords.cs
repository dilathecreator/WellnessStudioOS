namespace WellnessStudio;

/// <summary>Şifre özeti (hash). Şifrenin kendisi hiçbir yerde saklanmaz; BCrypt ile tek yönlü özeti saklanır.</summary>
public static class Passwords
{
    private const int WorkFactor = 11;

    public static string Hash(string password)
    {
        return BCrypt.Net.BCrypt.HashPassword(password, WorkFactor);
    }

    public static bool Verify(string password, string hash)
    {
        if (string.IsNullOrEmpty(hash))
            return false;
        try
        {
            return BCrypt.Net.BCrypt.Verify(password, hash);
        }
        catch (BCrypt.Net.SaltParseException)
        {
            // Dosyadaki özet bozuksa giriş reddedilir (uygulama çökmez).
            return false;
        }
    }
}
