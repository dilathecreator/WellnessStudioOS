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

        SearchBox.TextChanged += (_, _) => ApplyFilter();
        FilterList.SelectionChanged += OnFilterSelect;
        ClientList.SelectionChanged += OnClientSelect;
        NewButton.Click += OnNewClient;

        Card.Setup(data, Session.CanSell(user.Role));
        Card.EditRequested += OnEditClient;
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

        NoResultsText.IsVisible = rows.Count == 0;
        ShowSelected();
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
                SearchBox.Text = "";
                RefreshList(dialog.SavedClient.Id);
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
            }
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
