using Avalonia.Controls;
using Avalonia.Interactivity;

namespace WellnessStudio;

public partial class KioskPage : UserControl
{
    private readonly StudioData data;

    public KioskPage() : this(new StudioData())
    {
    }

    public KioskPage(StudioData data)
    {
        InitializeComponent();
        this.data = data;
        StartButton.Click += OnStart;
        Refresh();
    }

    private void Refresh()
    {
        var rows = KioskRules.TodaysSelfCheckIns(data, DateTime.Now)
            .Select(a => new AppointmentRow(data, a))
            .ToList();
        CheckInList.ItemsSource = rows;
        CountText.Text = rows.Count.ToString();
        EmptyText.IsVisible = rows.Count == 0;
    }

    /// <summary>
    /// Kiosk penceresini açar. ShowDialog: kiosk kapanana kadar ana pencere kullanılamaz;
    /// "await" ile pencere kapanınca (doğru PIN girilince) bu metot kaldığı yerden devam eder ve liste yenilenir.
    /// </summary>
    private async void OnStart(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is not Window owner)
            return;
        var kiosk = new KioskWindow(data);
        await kiosk.ShowDialog(owner);
        Refresh();
    }
}
