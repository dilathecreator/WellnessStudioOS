using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

namespace WellnessStudio;

public partial class DevicesPage : UserControl
{
    private readonly StudioData data;
    private readonly User user;
    private readonly List<DeviceCard> cards = new();

    // Her saniye kartları yeniler (geri sayım). Sayfa ekrandan kalkınca durdurulur.
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(1) };

    public DevicesPage() : this(new StudioData(), new User { Role = UserRole.Admin })
    {
    }

    public DevicesPage(StudioData data, User user)
    {
        InitializeComponent();
        this.data = data;
        this.user = user;

        foreach (var device in data.Devices)
        {
            var card = new DeviceCard();
            card.ActionRequested += OnCardAction;
            cards.Add(card);
            Cards.Children.Add(card);
        }

        timer.Tick += (_, _) => Refresh();
        Refresh();
    }

    // Sayfa açılınca saat başlar, başka sayfaya geçilince durur (arka planda boşuna çalışmasın).
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        timer.Start();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        timer.Stop();
    }

    /// <summary>Kartları ve özet sayıları "şu an"a göre yeniler.</summary>
    private void Refresh()
    {
        var now = DateTime.Now;
        for (int i = 0; i < cards.Count; i++)
            cards[i].Show(data, data.Devices[i], user, now);

        var states = data.Devices.Select(d => DeviceRules.StateOf(data, d, now)).ToList();
        InSessionText.Text = states.Count(s => s is DeviceState.InSession or DeviceState.Overtime).ToString();
        WaitingText.Text = states.Count(s => s == DeviceState.Waiting).ToString();
        ReadyText.Text = states.Count(s => s == DeviceState.Ready).ToString();
        MaintenanceText.Text = states.Count(s => s == DeviceState.Maintenance).ToString();
        ClockText.Text = now.ToString("HH:mm:ss");
    }

    private void OnCardAction(DeviceCard card, string action)
    {
        ErrorBox.IsVisible = false;
        var session = card.Current;
        switch (action)
        {
            case "start" when session is not null:
                Apply(DeviceRules.StartSession(data, session, DateTime.Now));
                break;
            case "undo" when session is not null:
                Apply(DeviceRules.UndoStart(session));
                break;
            case "finish" when session is not null:
                var complete = new CompleteDialog(data, session);
                complete.Closed += _ => CloseDialog();
                OpenDialog(complete);
                break;
            case "maintenance":
                var dialog = new MaintenanceDialog(data, card.Device);
                dialog.Closed += _ => CloseDialog();
                OpenDialog(dialog);
                break;
        }
    }

    /// <summary>Kural sonucu: hata varsa gösterilir, yoksa kaydedilip kartlar yenilenir.</summary>
    private void Apply(string? error)
    {
        if (error is not null)
        {
            ErrorText.Text = error;
            ErrorBox.IsVisible = true;
            return;
        }
        StudioStore.Save(data);
        Refresh();
    }

    private void OpenDialog(Control dialog)
    {
        DialogHost.Content = dialog;
        DialogLayer.IsVisible = true;
    }

    // Diyalog kendi içinde kaydeder (CompleteDialog, MaintenanceDialog); burada sadece kapatılıp yenilenir.
    private void CloseDialog()
    {
        DialogLayer.IsVisible = false;
        DialogHost.Content = null;
        Refresh();
    }
}
