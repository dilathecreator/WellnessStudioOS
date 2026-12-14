using Avalonia.Controls;
using Avalonia.Interactivity;

namespace WellnessStudio;

public partial class SaleDialog : UserControl
{
    private readonly StudioData data;
    private readonly Client client;
    private readonly bool membership;   // true = üyelik satışı, false = paket satışı

    // true = satış yapıldı, false = vazgeçildi
    public event Action<bool>? Closed;

    public SaleDialog() : this(new StudioData(), new Client(), false)
    {
    }

    /// <param name="serviceFilter">Verilirse sadece o hizmetin ürünleri listelenir (Aşama 3: paketsiz randevu).</param>
    public SaleDialog(StudioData data, Client client, bool membership, ServiceType? serviceFilter = null)
    {
        InitializeComponent();
        this.data = data;
        this.client = client;
        this.membership = membership;

        TitleText.Text = membership ? "Üyelik sat" : "Paket sat";
        ClientNameText.Text = client.FullName;

        var options = CreateOptions(data, membership, serviceFilter);
        OptionList.ItemsSource = options;
        OptionList.SelectedIndex = options.Count > 0 ? 0 : -1;
        NoOptionsText.IsVisible = options.Count == 0;

        var payments = Enum.GetValues<PaymentMethod>().Select(m => new PaymentOption(m)).ToList();
        PaymentList.ItemsSource = payments;
        PaymentList.SelectedItem = payments.First(p => p.Method == PaymentMethod.Card);

        OptionList.SelectionChanged += (_, _) => UpdateTotal();
        PaymentList.SelectionChanged += (_, _) => UpdateTotal();
        ConfirmButton.Click += OnConfirm;
        CancelButton.Click += (_, _) => Closed?.Invoke(false);
        UpdateTotal();
    }

    /// <summary>Satışa açık şablonlardan ürün kartlarını oluşturur.</summary>
    public static List<SaleOption> CreateOptions(StudioData data, bool membership, ServiceType? serviceFilter)
    {
        var options = new List<SaleOption>();
        if (!membership)
        {
            foreach (var t in data.PackageTemplates)
                if (t.IsActive && (serviceFilter is null || t.Service == serviceFilter))
                    options.Add(new SaleOption
                    {
                        Package = t,
                        Name = t.Name,
                        Detail = $"{Format.Name(t.Service)} · {t.SessionCount} seans · {t.ValidityDays} gün geçerli",
                        Price = t.Price,
                    });
        }
        else
        {
            foreach (var t in data.MembershipTemplates)
                if (t.IsActive && (serviceFilter is null || t.CoveredServices.Contains(serviceFilter.Value)))
                    options.Add(new SaleOption
                    {
                        Membership = t,
                        Name = t.Name,
                        Detail = Format.ServiceList(t.CoveredServices) + " · " +
                                 (t.DailyLimit is null ? "günlük sınır yok" : $"günde en fazla {t.DailyLimit} seans"),
                        Price = t.MonthlyPrice,
                    });
        }
        return options;
    }

    private void UpdateTotal()
    {
        var option = OptionList.SelectedItem as SaleOption;
        TotalText.Text = option is null ? "–" : option.PriceText;
        ConfirmButton.IsEnabled = option is not null && PaymentList.SelectedItem is PaymentOption;
    }

    private void OnConfirm(object? sender, RoutedEventArgs e)
    {
        if (OptionList.SelectedItem is not SaleOption option || PaymentList.SelectedItem is not PaymentOption payment)
            return;

        if (membership && option.Membership is not null)
            SalesRules.SellMembership(data, client, option.Membership, payment.Method, DateTime.Now);
        else if (option.Package is not null)
            SalesRules.SellPackage(data, client, option.Package, payment.Method, DateTime.Now);

        StudioStore.Save(data);
        Closed?.Invoke(true);
    }
}
