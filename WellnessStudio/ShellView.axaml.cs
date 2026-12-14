using Avalonia.Controls;
using Avalonia.Interactivity;

namespace WellnessStudio;

public partial class ShellView : UserControl
{
    private readonly StudioData data;
    private readonly User user;

    // Çıkış yapılınca pencere giriş ekranına döner.
    public event Action? SignedOut;

    public ShellView() : this(new StudioData(), new User { FullName = "Önizleme", Role = UserRole.Admin })
    {
    }

    public ShellView(StudioData data, User user)
    {
        InitializeComponent();
        this.data = data;
        this.user = user;

        // Başlıktaki kullanıcı bilgileri
        GreetingName.Text = user.FullName.Split(' ')[0];
        TodayText.Text = "  ·  " + Format.DayAndDate(DateOnly.FromDateTime(DateTime.Today));
        UserInitials.Text = Format.Initials(user.FullName);
        UserName.Text = user.FullName;
        UserRoleText.Text = Format.Name(user.Role);

        MenuList.SelectionChanged += OnMenuSelect;
        DarkButton.Click += OnDark;
        LightButton.Click += OnLight;
        SignOutButton.Click += OnSignOut;

        // Menü role göre oluşur; ilk sayfa seçilir (SelectionChanged olayı sayfayı açar).
        var menu = Session.MenuFor(user.Role);
        MenuList.ItemsSource = menu;
        if (menu.Count > 0)
            MenuList.SelectedIndex = 0;

        UpdateThemeButtons();
    }

    private void OnMenuSelect(object? sender, SelectionChangedEventArgs e)
    {
        if (MenuList.SelectedItem is not MenuEntry entry)
            return;

        PageTitle.Text = entry.Title;
        Page.Content = entry.Key switch
        {
            "dashboard" => new DashboardPage(data, DateTime.Now),
            "clients" => new ClientsPage(data, user),
            "calendar" => new CalendarPage(data, user),
            "myday" => new MyDayPage(data, user),
            "devices" => new DevicesPage(data, user),
            "kiosk" => new KioskPage(data),
            "settings" => CreateSettingsPage(),
            _ => throw new InvalidOperationException($"Menüde bilinmeyen sayfa: {entry.Key}"),
        };
    }

    private void OnDark(object? sender, RoutedEventArgs e)
    {
        App.SetTheme(data, true);
        UpdateThemeButtons();
    }

    private void OnLight(object? sender, RoutedEventArgs e)
    {
        App.SetTheme(data, false);
        UpdateThemeButtons();
    }

    // Seçili tema düğmesi "active" sınıfıyla vurgulanır (Styles.axaml → Button.segment.active).
    private void UpdateThemeButtons()
    {
        DarkButton.Classes.Set("active", data.Settings.IsDarkTheme);
        LightButton.Classes.Set("active", !data.Settings.IsDarkTheme);
    }

    private SettingsPage CreateSettingsPage()
    {
        var page = new SettingsPage(data, user);
        // Demo veri yüklenince kullanıcı listesi değişir: oturum kapatılıp giriş ekranına dönülür.
        page.DemoLoaded += () => SignedOut?.Invoke();
        return page;
    }

    private void OnSignOut(object? sender, RoutedEventArgs e)
    {
        SignedOut?.Invoke();
    }
}
