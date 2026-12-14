using Avalonia.Controls;
using Avalonia.Interactivity;

namespace WellnessStudio;

/// <summary>
/// Ayarlar sayfası (sadece yönetici). Her değişiklik kurallardan geçer (SettingsRules) ve hemen kaydedilir.
/// Kullanıcı ve ürün formları diyalog olarak açılır; kapanınca liste yenilenir.
/// </summary>
public partial class SettingsPage : UserControl
{
    private readonly StudioData data;
    private readonly User user;
    private List<MinutesRow> minutes = new();

    // Demo veri yüklenince kabuğa (ShellView) haber verir: oturum kapatılır, giriş ekranına dönülür.
    public event Action? DemoLoaded;

    public SettingsPage() : this(new StudioData(), new User { Role = UserRole.Admin })
    {
    }

    public SettingsPage(StudioData data, User user)
    {
        InitializeComponent();
        this.data = data;
        this.user = user;

        SaveStudioButton.Click += OnSaveStudio;
        SavePinButton.Click += OnSavePin;
        LoadDemoButton.Click += OnLoadDemo;
        NewUserButton.Click += (_, _) => OpenDialog(new UserDialog(data, user, null));
        NewPackageButton.Click += (_, _) => OpenDialog(new TemplateDialog(data, false, null));
        NewMembershipButton.Click += (_, _) => OpenDialog(new TemplateDialog(data, true, null));

        // Listelerdeki "Düzenle" ve "Pasif yap / Satıştan kaldır" butonları (Tag = işlem adı).
        UserList.AddHandler(Button.ClickEvent, OnUserButton);
        PackageList.AddHandler(Button.ClickEvent, OnTemplateButton);
        MembershipList.AddHandler(Button.ClickEvent, OnTemplateButton);

        DataPathText.Text = StudioStore.FilePath;
        FillStudio();
        Refresh();
    }

    // ----- Stüdyo -----

    private void FillStudio()
    {
        StudioNameBox.Text = data.Settings.StudioName;
        minutes = Enum.GetValues<ServiceType>()
            .Select(s => new MinutesRow(s, AppointmentRules.DefaultMinutes(data, s)))
            .ToList();
        MinutesList.ItemsSource = minutes;
    }

    private void OnSaveStudio(object? sender, RoutedEventArgs e)
    {
        string name = StudioNameBox.Text ?? "";
        var errors = new List<string>();
        var values = new Dictionary<ServiceType, int>();
        foreach (var row in minutes)
        {
            if (int.TryParse(row.Text?.Trim(), out int value))
                values[row.Service] = value;
            else
                errors.Add($"{row.Name} süresi için tam sayı yazın.");
        }
        if (errors.Count == 0)
            errors = SettingsRules.ValidateStudio(name, values);
        if (errors.Count > 0)
        {
            ShowMessage(StudioMessage, StudioMessageText, string.Join(Environment.NewLine, errors), false);
            return;
        }

        data.Settings.StudioName = name.Trim();
        foreach (var (service, value) in values)
            data.Settings.SessionMinutes[service] = value;
        StudioStore.Save(data);
        ShowMessage(StudioMessage, StudioMessageText, "Kaydedildi.", true);
    }

    private void OnSavePin(object? sender, RoutedEventArgs e)
    {
        string pin = PinBox.Text ?? "";
        string? error = SettingsRules.ValidatePin(pin, PinAgainBox.Text ?? "");
        if (error is not null)
        {
            ShowMessage(PinMessage, PinMessageText, error, false);
            return;
        }
        data.Settings.KioskPinHash = Passwords.Hash(pin);
        StudioStore.Save(data);
        PinBox.Text = "";
        PinAgainBox.Text = "";
        ShowMessage(PinMessage, PinMessageText, "Kiosk PIN'i değiştirildi.", true);
    }

    // Başarı yeşil, hata kırmızı kutuda gösterilir.
    /// <summary>
    /// Demo veriyi yükler (onaydan sonra). Kullanıcı listesi de değiştiği için oturum kapatılır;
    /// demo hesaplarla (admin / admin123) tekrar giriş yapılır.
    /// </summary>
    private void OnLoadDemo(object? sender, RoutedEventArgs e)
    {
        var dialog = new ConfirmDialog(
            "Demo veriyi yükle",
            "Mevcut bütün veriler (danışanlar, randevular, kullanıcılar, ayarlar) silinip yerine örnek veri yüklenecek. " +
            "Ardından giriş ekranına dönülür; admin / admin123 ile tekrar giriş yapın. Bu işlem geri alınamaz.",
            "Yükle");
        dialog.Closed += confirmed =>
        {
            CloseDialog(false);
            if (!confirmed)
                return;
            data.ReplaceWith(DemoData.Create(DateTime.Now));
            StudioStore.Save(data);
            DemoLoaded?.Invoke();
        };
        ShowDialog(dialog);
    }

    private static void ShowMessage(Border box, TextBlock text, string message, bool success)
    {
        text.Text = message;
        box.Classes.Set("success", success);
        box.Classes.Set("alarm", !success);
        box.IsVisible = true;
    }

    // ----- Listeler -----

    private void Refresh()
    {
        // Önce aktifler, sonra rol ve ada göre
        UserList.ItemsSource = data.Users
            .OrderByDescending(u => u.IsActive).ThenBy(u => u.Role).ThenBy(u => u.FullName, StringComparer.Create(Format.Turkish, false))
            .Select(u => new UserRow(u, user))
            .ToList();
        PackageList.ItemsSource = data.PackageTemplates
            .OrderByDescending(t => t.IsActive).ThenBy(t => t.Service).ThenBy(t => t.SessionCount)
            .Select(t => new TemplateRow(t))
            .ToList();
        MembershipList.ItemsSource = data.MembershipTemplates
            .OrderByDescending(t => t.IsActive).ThenBy(t => t.MonthlyPrice)
            .Select(t => new TemplateRow(t))
            .ToList();
    }

    private void OnUserButton(object? sender, RoutedEventArgs e)
    {
        // e.Source: tıklanan buton. DataContext: o butonun bulunduğu satır.
        if (e.Source is not Button { DataContext: UserRow row } button)
            return;
        UserError.IsVisible = false;

        if (button.Tag as string == "edit")
        {
            OpenDialog(new UserDialog(data, user, row.User));
            return;
        }

        if (row.User.IsActive)
        {
            string? error = SettingsRules.CanDeactivate(data, row.User, user, DateTime.Now);
            if (error is not null)
            {
                UserErrorText.Text = error;
                UserError.IsVisible = true;
                return;
            }
        }
        row.User.IsActive = !row.User.IsActive;
        StudioStore.Save(data);
        Refresh();
    }

    private void OnTemplateButton(object? sender, RoutedEventArgs e)
    {
        if (e.Source is not Button { DataContext: TemplateRow row } button)
            return;

        if (button.Tag as string == "edit")
        {
            OpenDialog(new TemplateDialog(data, row.Item is MembershipTemplate, row.Item));
            return;
        }

        // Satıştan kaldırılan ürün satış penceresinde görünmez; daha önce satılmış olanlar kullanılmaya devam eder.
        if (row.Item is PackageTemplate p)
            p.IsActive = !p.IsActive;
        else if (row.Item is MembershipTemplate m)
            m.IsActive = !m.IsActive;
        StudioStore.Save(data);
        Refresh();
    }

    // ----- Diyaloglar -----

    private void OpenDialog(UserDialog dialog)
    {
        dialog.Closed += saved => CloseDialog(saved);
        ShowDialog(dialog);
    }

    private void OpenDialog(TemplateDialog dialog)
    {
        dialog.Closed += saved => CloseDialog(saved);
        ShowDialog(dialog);
    }

    private void ShowDialog(Control dialog)
    {
        DialogHost.Content = dialog;
        DialogLayer.IsVisible = true;
    }

    private void CloseDialog(bool saved)
    {
        DialogLayer.IsVisible = false;
        DialogHost.Content = null;
        if (saved)
            Refresh();
    }
}
