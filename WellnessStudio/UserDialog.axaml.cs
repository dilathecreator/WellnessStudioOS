using Avalonia.Controls;
using Avalonia.Interactivity;

namespace WellnessStudio;

public partial class UserDialog : UserControl
{
    private readonly StudioData data;
    private readonly User currentUser;
    private readonly User? existing;   // null ise "yeni kullanıcı"

    // Diyalog kapanınca sayfaya haber verir: true = kaydedildi, false = vazgeçildi.
    public event Action<bool>? Closed;

    public UserDialog() : this(new StudioData(), new User { Role = UserRole.Admin }, null)
    {
    }

    public UserDialog(StudioData data, User currentUser, User? existing)
    {
        InitializeComponent();
        this.data = data;
        this.currentUser = currentUser;
        this.existing = existing;

        RoleBox.ItemsSource = new[] { UserRole.Admin, UserRole.Reception, UserRole.Therapist }
            .Select(r => new RoleOption(r)).ToList();
        RoleBox.SelectedIndex = 1;   // yeni kullanıcı varsayılan: resepsiyon

        if (existing is not null)
        {
            TitleText.Text = "Kullanıcıyı düzenle";
            NameBox.Text = existing.FullName;
            UsernameBox.Text = existing.Username;
            RoleBox.SelectedItem = ((List<RoleOption>)RoleBox.ItemsSource).First(o => o.Role == existing.Role);
            PasswordLabel.Text = "Yeni şifre";
            HintText.Text = "Şifreyi değiştirmeyecekseniz iki şifre alanını boş bırakın. " +
                            "Kullanıcı şifresini unuttuysa buradan yeni şifre verebilirsiniz.";
        }

        SaveButton.Click += OnSave;
        CancelButton.Click += (_, _) => Closed?.Invoke(false);
    }

    private void OnSave(object? sender, RoutedEventArgs e)
    {
        string name = NameBox.Text ?? "";
        string username = UsernameBox.Text ?? "";
        var role = (RoleBox.SelectedItem as RoleOption)?.Role ?? UserRole.Reception;
        string password = PasswordBox.Text ?? "";
        string again = AgainBox.Text ?? "";

        var errors = SettingsRules.ValidateUser(data, existing, currentUser, DateTime.Now, name, username, role, password, again);
        if (errors.Count > 0)
        {
            ErrorText.Text = string.Join(Environment.NewLine, errors);
            ErrorBox.IsVisible = true;
            return;
        }

        SettingsRules.SaveUser(data, existing, name, username, role, password);
        StudioStore.Save(data);
        Closed?.Invoke(true);
    }
}

/// <summary>Rol seçim kutusundaki bir seçenek (ekranda Türkçe adı görünür).</summary>
public class RoleOption
{
    public RoleOption(UserRole role)
    {
        Role = role;
    }

    public UserRole Role { get; }

    public override string ToString()
    {
        return Format.Name(Role);
    }
}
