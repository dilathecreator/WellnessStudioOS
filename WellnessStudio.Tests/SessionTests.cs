namespace WellnessStudio.Tests;

public class SessionTests
{
    [Theory]
    [InlineData("admin", "admin123")]
    [InlineData("  ADMIN ", "admin123")]   // boşluk ve büyük harf önemsiz
    public void Demo_user_can_sign_in(string username, string password)
    {
        var user = Session.SignIn(TestData.Demo, username, password, out string error);

        Assert.NotNull(user);
        Assert.Equal(UserRole.Admin, user!.Role);
        Assert.Equal("", error);
    }

    [Fact]
    public void Wrong_password_and_unknown_user_give_the_same_message()
    {
        Session.SignIn(TestData.Demo, "admin", "yanlis", out string wrongPassword);
        Session.SignIn(TestData.Demo, "kimse", "admin123", out string unknownUser);

        Assert.Equal(wrongPassword, unknownUser);
    }

    [Fact]
    public void Empty_fields_are_rejected()
    {
        Assert.Null(Session.SignIn(TestData.Demo, "", "", out string error));
        Assert.Contains("girin", error);
    }

    [Fact]
    public void Inactive_user_cannot_sign_in()
    {
        var data = new StudioData();
        data.Users.Add(new User { Username = "eski", PasswordHash = Passwords.Hash("sifre"), IsActive = false });

        Assert.Null(Session.SignIn(data, "eski", "sifre", out string error));
        Assert.Contains("pasif", error);
    }

    [Fact]
    public void Menu_depends_on_role()
    {
        var admin = Session.MenuFor(UserRole.Admin).Select(m => m.Key).ToList();
        var reception = Session.MenuFor(UserRole.Reception).Select(m => m.Key).ToList();
        var therapist = Session.MenuFor(UserRole.Therapist).Select(m => m.Key).ToList();

        Assert.Contains("settings", admin);
        Assert.DoesNotContain("myday", admin);
        Assert.Equal(new[] { "clients", "calendar", "kiosk" }, reception);
        Assert.Equal(new[] { "myday", "calendar", "devices" }, therapist);
    }

    [Fact]
    public void Only_admin_and_reception_can_sell()
    {
        Assert.True(Session.CanSell(UserRole.Admin));
        Assert.True(Session.CanSell(UserRole.Reception));
        Assert.False(Session.CanSell(UserRole.Therapist));
    }
}
