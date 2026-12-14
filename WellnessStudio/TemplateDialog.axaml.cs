using Avalonia.Controls;
using Avalonia.Interactivity;

namespace WellnessStudio;

public partial class TemplateDialog : UserControl
{
    private readonly StudioData data;
    private readonly bool isMembership;
    private readonly PackageTemplate? package;          // düzenlenen paket (yeni pakette null)
    private readonly MembershipTemplate? membership;    // düzenlenen üyelik (yeni üyelikte null)
    private readonly List<CheckBox> serviceChecks = new();

    // Diyalog kapanınca sayfaya haber verir: true = kaydedildi, false = vazgeçildi.
    public event Action<bool>? Closed;

    public TemplateDialog() : this(new StudioData(), false, null)
    {
    }

    /// <param name="isMembership">true: üyelik formu, false: paket formu.</param>
    /// <param name="existing">Düzenlenecek şablon (PackageTemplate veya MembershipTemplate); yeni için null.</param>
    public TemplateDialog(StudioData data, bool isMembership, object? existing)
    {
        InitializeComponent();
        this.data = data;
        this.isMembership = isMembership;
        package = existing as PackageTemplate;
        membership = existing as MembershipTemplate;

        var services = Enum.GetValues<ServiceType>();
        ServiceBox.ItemsSource = services.Select(s => new ServiceOption(s)).ToList();
        foreach (var s in services)
        {
            var check = new CheckBox { Content = Format.Name(s), Tag = s, Margin = new Avalonia.Thickness(0, 0, 18, 4) };
            serviceChecks.Add(check);
            ServiceChecks.Children.Add(check);
        }

        PackagePanel.IsVisible = !isMembership;
        MembershipPanel.IsVisible = isMembership;
        if (isMembership)
        {
            TitleText.Text = membership is null ? "Yeni üyelik" : "Üyeliği düzenle";
            PriceLabel.Text = "Aylık fiyat (₺)";
            if (membership is not null)
            {
                NameBox.Text = membership.Name;
                PriceBox.Text = membership.MonthlyPrice.ToString("0.##", Format.Turkish);
                LimitBox.Text = membership.DailyLimit?.ToString();
                foreach (var c in serviceChecks)
                    c.IsChecked = membership.CoveredServices.Contains((ServiceType)c.Tag!);
            }
        }
        else
        {
            TitleText.Text = package is null ? "Yeni paket" : "Paketi düzenle";
            ServiceBox.SelectedIndex = package is null ? 0 : Array.IndexOf(services, package.Service);
            if (package is not null)
            {
                NameBox.Text = package.Name;
                SessionsBox.Text = package.SessionCount.ToString();
                DaysBox.Text = package.ValidityDays.ToString();
                PriceBox.Text = package.Price.ToString("0.##", Format.Turkish);
            }
        }

        SaveButton.Click += OnSave;
        CancelButton.Click += (_, _) => Closed?.Invoke(false);
    }

    private void OnSave(object? sender, RoutedEventArgs e)
    {
        string name = (NameBox.Text ?? "").Trim();
        var errors = new List<string>();

        // Sayı kutuları: yazılan metin sayıya çevrilemezse ayrı hata verilir (aşağıdaki kurallar 0 görür).
        decimal price = ReadDecimal(PriceBox.Text, "Fiyat", errors);

        if (isMembership)
        {
            var covered = serviceChecks.Where(c => c.IsChecked == true).Select(c => (ServiceType)c.Tag!).ToList();
            int? limit = string.IsNullOrWhiteSpace(LimitBox.Text) ? null : ReadInt(LimitBox.Text, "Günlük limit", errors);
            if (errors.Count == 0)
                errors.AddRange(SettingsRules.ValidateMembership(data, membership, name, covered, price, limit));
            if (Show(errors))
                return;

            var t = membership ?? new MembershipTemplate { Id = data.NextId() };
            t.Name = name;
            t.CoveredServices = covered;
            t.MonthlyPrice = price;
            t.DailyLimit = limit;
            if (membership is null)
                data.MembershipTemplates.Add(t);
        }
        else
        {
            var service = (ServiceBox.SelectedItem as ServiceOption)?.Service ?? ServiceType.RedLight;
            int sessions = ReadInt(SessionsBox.Text, "Seans sayısı", errors);
            int days = ReadInt(DaysBox.Text, "Geçerlilik", errors);
            if (errors.Count == 0)
                errors.AddRange(SettingsRules.ValidatePackage(data, package, name, sessions, price, days));
            if (Show(errors))
                return;

            var t = package ?? new PackageTemplate { Id = data.NextId() };
            t.Name = name;
            t.Service = service;
            t.SessionCount = sessions;
            t.Price = price;
            t.ValidityDays = days;
            if (package is null)
                data.PackageTemplates.Add(t);
        }

        StudioStore.Save(data);
        Closed?.Invoke(true);
    }

    private bool Show(List<string> errors)
    {
        ErrorText.Text = string.Join(Environment.NewLine, errors);
        ErrorBox.IsVisible = errors.Count > 0;
        return errors.Count > 0;
    }

    private static int ReadInt(string? text, string field, List<string> errors)
    {
        if (int.TryParse(text?.Trim(), out int value))
            return value;
        errors.Add($"{field} için tam sayı yazın.");
        return 0;
    }

    // "1.900", "1900" ve "1900,50" yazılışları kabul edilir (Türkçe sayı biçimi).
    private static decimal ReadDecimal(string? text, string field, List<string> errors)
    {
        if (decimal.TryParse(text?.Trim().Replace("₺", ""), System.Globalization.NumberStyles.Number, Format.Turkish, out decimal value))
            return value;
        errors.Add($"{field} için sayı yazın (ör. 1900).");
        return 0;
    }
}
