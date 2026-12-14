using Avalonia.Controls;
using Avalonia.Interactivity;

namespace WellnessStudio;

public partial class ClientsPage : UserControl
{
    private readonly StudioData data;
    private readonly User user;
    private List<ClientRow> allRows = new();
    private string filterKey = "all";
    // Listeler kod içinden yenilenirken SelectionChanged olaylarının tekrar tetiklenmesini engeller.
    private bool updating;

    public ClientsPage() : this(new StudioData(), new User { Role = UserRole.Admin })
    {
    }

    public ClientsPage(StudioData data, User user)
    {
        InitializeComponent();
        this.data = data;
        this.user = user;

        SearchBox.TextChanged += (_, _) => { if (!updating) ApplyFilter(); };
        FilterList.SelectionChanged += OnFilterSelect;
        ClientList.SelectionChanged += OnClientSelect;
        NewButton.Click += OnNewClient;
        ClearFilterButton.Click += (_, _) => ClearFilter();

        Card.Setup(data, Session.CanSell(user.Role));
        Card.EditRequested += OnEditClient;
        Card.DeleteRequested += OnDeleteClient;
        Card.SellRequested += OnSell;
        Card.Changed += OnCardChanged;

        RefreshList(null);
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);

    /// <summary>Filtre ve arama kuralı (birim testli). Arama ada veya telefon rakamlarına bakar.</summary>
    public static bool Matches(ClientRow row, string filterKey, string search)
    {
        bool filterOk = filterKey switch
        {
            "consent" => row.MissingConsent,
            "warning" => row.HasWarning,
            "ending" => row.EndingSoon,
            "none" => row.NoEntitlement,
            _ => true,
        };
        if (!filterOk)
            return false;
        if (string.IsNullOrWhiteSpace(search))
            return true;

        string text = search.Trim();
        if (Format.ContainsIgnoreCase(row.FullName, text))
            return true;
        string digits = new string(text.Where(char.IsDigit).ToArray());
        return digits.Length > 0 && row.Client.Phone.Contains(digits);
    }

    /// <summary>Satırları yeniden hesaplar (rozetler, filtre sayıları) ve verilen danışanı seçer.</summary>
    private void RefreshList(int? selectClientId)
    {
        var comparer = StringComparer.Create(Format.Turkish, ignoreCase: true);
        allRows = data.Clients
            .Select(c => new ClientRow(c, Today))
            .OrderBy(r => r.FullName, comparer)
            .ToList();

        var filters = new List<FilterOption>
        {
            new("all", "Tümü", allRows.Count),
            new("ending", "Bitmek üzere", allRows.Count(r => r.EndingSoon)),
            new("consent", "Onam eksik", allRows.Count(r => r.MissingConsent)),
            new("warning", "Sağlık uyarılı", allRows.Count(r => r.HasWarning)),
            new("none", "Paketsiz", allRows.Count(r => r.NoEntitlement)),
        };
        updating = true;
        FilterList.ItemsSource = filters;
        FilterList.SelectedItem = filters.First(f => f.Key == filterKey);
        updating = false;

        ApplyFilter(selectClientId);
    }

    private void ApplyFilter()
    {
        var selected = ClientList.SelectedItem as ClientRow;
        ApplyFilter(selected?.Client.Id);
    }

    private void ApplyFilter(int? selectClientId)
    {
        var rows = allRows.Where(r => Matches(r, filterKey, SearchBox.Text ?? "")).ToList();

        updating = true;
        ClientList.ItemsSource = rows;
        ClientList.SelectedItem = rows.FirstOrDefault(r => r.Client.Id == selectClientId);
        updating = false;

        // Hiç danışan yoksa farklı, arama / filtre sonucu boşsa farklı mesaj.
        NoClientsText.IsVisible = allRows.Count == 0;
        NoResultsText.IsVisible = rows.Count == 0 && allRows.Count > 0;

        // Arama veya filtre açıkken kaç kaydın göründüğü ve "Filtreyi temizle" butonu.
        bool filtered = filterKey != "all" || !string.IsNullOrWhiteSpace(SearchBox.Text);
        FilterInfo.IsVisible = filtered;
        FilterInfoText.Text = $"{allRows.Count} danışandan {rows.Count} tanesi gösteriliyor";
        ShowSelected();
    }

    /// <summary>Aramayı ve filtreyi temizler: bütün danışanlar tekrar listelenir, seçim korunur.</summary>
    private void ClearFilter()
    {
        var selected = (ClientList.SelectedItem as ClientRow)?.Client.Id;
        filterKey = "all";
        updating = true;
        SearchBox.Text = "";
        updating = false;
        RefreshList(selected);
    }

    /// <summary>İşlem sonucunu listenin üstünde gösterir: başarı yeşil, hata kırmızı.</summary>
    private void ShowResult(string message, bool success)
    {
        ResultText.Text = message;
        ResultMessage.Classes.Set("success", success);
        ResultMessage.Classes.Set("alarm", !success);
        ResultMessage.IsVisible = true;
    }

    private void OnFilterSelect(object? sender, SelectionChangedEventArgs e)
    {
        if (updating || FilterList.SelectedItem is not FilterOption option)
            return;
        filterKey = option.Key;
        ApplyFilter();
    }

    private void OnClientSelect(object? sender, SelectionChangedEventArgs e)
    {
        if (!updating)
            ShowSelected();
    }

    // Sağ panel: seçili danışan varsa kartı, yoksa "Danışan seçin" ekranını gösterir.
    private void ShowSelected()
    {
        if (ClientList.SelectedItem is ClientRow row)
        {
            if (Card.Client != row.Client)
                Card.Show(row.Client);
            Card.IsVisible = true;
            EmptyState.IsVisible = false;
        }
        else
        {
            Card.IsVisible = false;
            EmptyState.IsVisible = true;
        }
    }

    // Kartta bir şey değişti (satış, uyarı, hedef): rozetleri yenile, seçimi koru.
    private void OnCardChanged()
    {
        RefreshList(Card.Client?.Id);
    }

    // ---------------------------------------------------------------- Diyaloglar

    private void OpenDialog(Control dialog)
    {
        ResultMessage.IsVisible = false;   // eski işlem mesajı yeni işlemle karışmasın
        DialogHost.Content = dialog;
        DialogLayer.IsVisible = true;
    }

    private void CloseDialog()
    {
        DialogLayer.IsVisible = false;
        DialogHost.Content = null;
    }

    private void OnNewClient(object? sender, RoutedEventArgs e)
    {
        var dialog = new ClientEditorDialog(data, null);
        dialog.Closed += saved =>
        {
            CloseDialog();
            if (saved && dialog.SavedClient is not null)
            {
                // Yeni danışan listede görünsün diye filtre ve arama temizlenir.
                filterKey = "all";
                updating = true;
                SearchBox.Text = "";
                updating = false;
                RefreshList(dialog.SavedClient.Id);
                ShowResult($"{dialog.SavedClient.FullName} eklendi.", true);
            }
        };
        OpenDialog(dialog);
    }

    private void OnEditClient(Client client)
    {
        var dialog = new ClientEditorDialog(data, client);
        dialog.Closed += saved =>
        {
            CloseDialog();
            if (saved)
            {
                Card.Show(client);
                RefreshList(client.Id);
                ShowResult($"{client.FullName} güncellendi.", true);
            }
        };
        OpenDialog(dialog);
    }

    /// <summary>
    /// Silme: önce kural (açık randevu var mı?), sonra onay penceresi, sonra Id ile silme ve dosyaya kayıt.
    /// Silinecek danışan, kartta o an gösterilen nesneden alınır; listedeki sıraya (index) bakılmaz.
    /// </summary>
    private void OnDeleteClient(Client client)
    {
        string? error = ClientRules.CanDelete(data, client, DateTime.Now);
        if (error is not null)
        {
            ShowResult(error, false);
            return;
        }

        var dialog = new ConfirmDialog(
            "Danışanı sil",
            $"{client.FullName} ({Format.Phone(client.Phone)}) ve kartındaki bütün bilgiler (paketler, ödemeler, seans geçmişi) silinecek. Bu işlem geri alınamaz.",
            "Sil");
        dialog.Closed += confirmed =>
        {
            CloseDialog();
            if (!confirmed)
                return;
            ClientRules.Delete(data, client.Id);
            StudioStore.Save(data);
            RefreshList(null);
            ShowResult($"{client.FullName} silindi.", true);
        };
        OpenDialog(dialog);
    }

    private void OnSell(Client client, bool membership)
    {
        var dialog = new SaleDialog(data, client, membership);
        dialog.Closed += sold =>
        {
            CloseDialog();
            if (sold)
            {
                Card.Show(client);
                RefreshList(client.Id);
            }
        };
        OpenDialog(dialog);
    }
}
