using Avalonia.Controls;

namespace WellnessStudio;

public partial class MainWindow : Window
{
    // Uygulamanın tüm verisi. Ekranlara parametre olarak verilir.
    private readonly StudioData data;

    // Tasarım ekranı (previewer) için boş kurucu.
    public MainWindow() : this(new StudioData())
    {
    }

    public MainWindow(StudioData data)
    {
        InitializeComponent();
        this.data = data;
        ShowLogin();
    }

    private void ShowLogin()
    {
        var login = new LoginView(data);
        login.SignedIn += OnSignedIn;
        Screen.Content = login;
    }

    private void OnSignedIn(User user)
    {
        var shell = new ShellView(data, user);
        shell.SignedOut += ShowLogin;
        Screen.Content = shell;
    }
}

// Olay (event) mantığı: LoginView "giriş yapıldı" haberini SignedIn olayıyla verir,
// pencere de bu olaya OnSignedIn metodunu bağlar (+=). Ekranlar birbirini tanımak zorunda kalmaz.
