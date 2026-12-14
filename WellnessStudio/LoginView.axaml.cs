using Avalonia.Controls;
using Avalonia.Interactivity;
using Material.Icons;

namespace WellnessStudio;

public partial class LoginView : UserControl
{
    private readonly StudioData data;

    // Giriş başarılı olunca pencereye haber verilir.
    public event Action<User>? SignedIn;

    public LoginView() : this(new StudioData())
    {
    }

    public LoginView(StudioData data)
    {
        InitializeComponent();
        this.data = data;
        SignInButton.Click += OnSignIn;
        ThemeButton.Click += OnToggleTheme;
        UpdateThemeIcon();
    }

    private void OnSignIn(object? sender, RoutedEventArgs e)
    {
        var user = Session.SignIn(data, UsernameBox.Text, PasswordBox.Text, out string error);
        if (user is null)
        {
            ErrorText.Text = error;
            ErrorBox.IsVisible = true;
            PasswordBox.Text = "";
            return;
        }
        ErrorBox.IsVisible = false;
        SignedIn?.Invoke(user);
    }

    private void OnToggleTheme(object? sender, RoutedEventArgs e)
    {
        App.SetTheme(data, !data.Settings.IsDarkTheme);
        UpdateThemeIcon();
    }

    // Koyu temadayken güneş (açığa geç), açık temadayken ay (koyuya geç) gösterilir.
    private void UpdateThemeIcon()
    {
        ThemeIcon.Kind = data.Settings.IsDarkTheme ? MaterialIconKind.WeatherSunny : MaterialIconKind.WeatherNight;
    }
}
