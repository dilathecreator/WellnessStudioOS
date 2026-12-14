using Avalonia.Controls;
using Avalonia.Interactivity;
using Material.Icons;

namespace WellnessStudio;

public partial class ClientCard : UserControl
{
    private StudioData data = new();

    // Sayfaya verilen haberler: düzenle / sat butonuna basıldı, ya da danışanın bilgisi değişti.
    public event Action<Client>? EditRequested;
    public event Action<Client>? DeleteRequested;
    public event Action<Client, bool>? SellRequested;   // bool: true = üyelik, false = paket
    public event Action? Changed;

    // Kartta şu an gösterilen danışan
    public Client? Client { get; private set; }

    public ClientCard()
    {
        InitializeComponent();

        EditButton.Click += (_, _) => { if (Client is not null) EditRequested?.Invoke(Client); };
        DeleteButton.Click += (_, _) => { if (Client is not null) DeleteRequested?.Invoke(Client); };
        SellPackageButton.Click += (_, _) => { if (Client is not null) SellRequested?.Invoke(Client, false); };
        SellMembershipButton.Click += (_, _) => { if (Client is not null) SellRequested?.Invoke(Client, true); };
        AddWarningButton.Click += OnAddWarning;
        AddGoalButton.Click += OnAddGoal;

        // Liste içindeki butonlar (sil, tamamlandı, durdur) çok sayıda olduğu için tek tek bağlanmaz:
        // tıklama olayı yukarı doğru "kabarcık" gibi ilerler (bubbling), listenin kendisinde yakalanır.
        WarningList.AddHandler(Button.ClickEvent, OnWarningButton);
        GoalList.AddHandler(Button.ClickEvent, OnGoalButton);
    }

    /// <summary>Sayfa tarafından bir kez çağrılır: veri ve satış yetkisi.</summary>
    public void Setup(StudioData data, bool canSell)
    {
        this.data = data;
        SellButtons.IsVisible = canSell;
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);

    /// <summary>Danışanın bilgileriyle kartın tüm alanlarını doldurur.</summary>
    public void Show(Client client)
    {
        Client = client;
        var today = Today;

        // ----- Başlık
        InitialsText.Text = Format.Initials(client.FullName);
        NameText.Text = client.FullName;
        HeaderPhoneText.Text = Format.Phone(client.Phone);
        HeaderEmailText.Text = client.Email ?? "–";
        ConsentOkBadge.IsVisible = client.ConsentComplete;
        ConsentMissingBadge.IsVisible = !client.ConsentComplete;
        BlockingBadge.IsVisible = client.HealthWarnings.Any(w => w.BlockedServices.Count > 0);

        // ----- Genel
        var history = client.History;
        TotalSessionsText.Text = history.Count.ToString();
        LastVisitText.Text = history.Count > 0 ? Format.Date(history.Max(h => h.Date)) : "–";
        var scores = history.Where(h => h.Score is not null).Select(h => h.Score!.Value).ToList();
        AverageScoreText.Text = scores.Count > 0 ? scores.Average().ToString("0.0", Format.Turkish) + " / 5" : "–";
        FavoriteText.Text = history.Count > 0
            ? Format.Name(history.GroupBy(h => h.Service).OrderByDescending(g => g.Count()).First().Key)
            : "–";

        PhoneText.Text = Format.Phone(client.Phone);
        EmailText.Text = client.Email ?? "–";
        BirthText.Text = client.BirthDate is null
            ? "–"
            : $"{Format.Date(client.BirthDate.Value)} ({Format.Age(client.BirthDate.Value, today)} yaş)";
        MemberSinceText.Text = Format.Date(client.CreatedAt);

        SetConsentIcon(KvkkIcon, client.KvkkApproved);
        SetConsentIcon(RiskIcon, client.RiskFormSigned);
        ConsentText.Text = client.ConsentComplete && client.ConsentDate is not null
            ? $"Onamlar {Format.Date(client.ConsentDate.Value)} tarihinde alındı."
            : "Onam eksik: seans başlatılamaz. Danışanı düzenleyip onamları işaretleyin.";
        NotesText.Text = string.IsNullOrWhiteSpace(client.Notes) ? "Not eklenmemiş." : client.Notes;

        // ----- Sağlık uyarıları (en yeni üstte)
        WarningList.ItemsSource = client.HealthWarnings
            .OrderByDescending(w => w.CreatedAt)
            .Select(w => new WarningRow(w))
            .ToList();

        // ----- Paketler: önce kullanılabilirler (bitişi yakın üstte), sonra bitmiş / süresi dolmuşlar
        var packages = client.Packages
            .Select(p => new PackageRow(p, today))
            .OrderBy(p => p.IsInactive)
            .ThenBy(p => p.IsInactive ? -p.Package.ExpiryDate.DayNumber : p.Package.ExpiryDate.DayNumber)
            .ToList();
        var memberships = client.Memberships
            .Select(m => new MembershipRow(m, today))
            .OrderByDescending(m => m.IsActive)
            .ThenByDescending(m => m.Membership.EndDate)
            .ToList();
        PackageList.ItemsSource = packages;
        MembershipList.ItemsSource = memberships;
        PackagesTitle.IsVisible = packages.Count > 0;
        MembershipsTitle.IsVisible = memberships.Count > 0;
        NoEntitlementBox.IsVisible = !packages.Any(p => !p.IsInactive) && !memberships.Any(m => m.IsActive);

        // ----- Hedefler (aktifler üstte) ve grafikler (son 6 ay)
        ShowGoals();
        var progress = ProgressCharts.Summarize(history, today);
        SessionChart.Series = ProgressCharts.SessionSeries(progress);
        SessionChart.XAxes = ProgressCharts.MonthAxis(progress);
        SessionChart.YAxes = ProgressCharts.ValueAxis(0, null);
        ScoreChart.Series = ProgressCharts.ScoreSeries(progress);
        ScoreChart.XAxes = ProgressCharts.MonthAxis(progress);
        ScoreChart.YAxes = ProgressCharts.ValueAxis(1, 5);
    }

    private void ShowGoals()
    {
        if (Client is null)
            return;
        var goals = Client.Goals
            .OrderBy(g => g.Status)
            .ThenByDescending(g => g.StartDate)
            .Select(g => new GoalRow(g))
            .ToList();
        GoalList.ItemsSource = goals;
        NoGoalsText.IsVisible = goals.Count == 0;
    }

    private static void SetConsentIcon(Material.Icons.Avalonia.MaterialIcon icon, bool ok)
    {
        icon.Kind = ok ? MaterialIconKind.CheckCircle : MaterialIconKind.CloseCircleOutline;
        icon.Classes.Set("check", ok);
        icon.Classes.Set("cross", !ok);
    }

    // Değişikliği dosyaya yazar, kartı yeniler ve sayfaya haber verir (liste rozetleri güncellensin).
    private void SaveAndRefresh()
    {
        if (Client is null)
            return;
        StudioStore.Save(data);
        Show(Client);
        Changed?.Invoke();
    }

    // ---------------------------------------------------------------- Sağlık uyarıları

    private void OnAddWarning(object? sender, RoutedEventArgs e)
    {
        if (Client is null || string.IsNullOrWhiteSpace(WarningBox.Text))
            return;

        var blocked = new List<ServiceType>();
        if (BlockRedLight.IsChecked == true) blocked.Add(ServiceType.RedLight);
        if (BlockSauna.IsChecked == true) blocked.Add(ServiceType.SaunaColdPlunge);
        if (BlockHydrogen.IsChecked == true) blocked.Add(ServiceType.HydrogenWater);
        if (BlockBreath.IsChecked == true) blocked.Add(ServiceType.BreathHrv);

        Client.HealthWarnings.Add(new HealthWarning
        {
            Id = data.NextId(),
            Description = WarningBox.Text.Trim(),
            BlockedServices = blocked,
            CreatedAt = DateTime.Now,
        });

        WarningBox.Text = "";
        BlockRedLight.IsChecked = BlockSauna.IsChecked = BlockHydrogen.IsChecked = BlockBreath.IsChecked = false;
        SaveAndRefresh();
    }

    private void OnWarningButton(object? sender, RoutedEventArgs e)
    {
        // e.Source: tıklanan buton. DataContext: o butonun bulunduğu satır.
        if (Client is null || e.Source is not Button { DataContext: WarningRow row })
            return;
        Client.HealthWarnings.Remove(row.Warning);
        SaveAndRefresh();
    }

    // ---------------------------------------------------------------- Hedefler

    private void OnAddGoal(object? sender, RoutedEventArgs e)
    {
        if (Client is null || string.IsNullOrWhiteSpace(GoalBox.Text))
            return;
        Client.Goals.Add(new Goal
        {
            Id = data.NextId(),
            Text = GoalBox.Text.Trim(),
            StartDate = Today,
            Status = GoalStatus.Active,
        });
        GoalBox.Text = "";
        StudioStore.Save(data);
        ShowGoals();
    }

    private void OnGoalButton(object? sender, RoutedEventArgs e)
    {
        if (e.Source is not Button { DataContext: GoalRow row } button)
            return;

        if (button.Tag as string == "achieve")
            row.Goal.Status = GoalStatus.Achieved;
        else if (row.Goal.Status == GoalStatus.Active)
            row.Goal.Status = GoalStatus.Paused;     // aktif → durdur
        else
            row.Goal.Status = GoalStatus.Active;     // durmuş / tamamlanmış → yeniden başlat

        StudioStore.Save(data);
        ShowGoals();
    }
}
