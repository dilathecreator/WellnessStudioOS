using Avalonia.Controls;
using Avalonia.Interactivity;

namespace WellnessStudio;

public partial class MaintenanceDialog : UserControl
{
    private readonly StudioData data;
    private readonly Device device;
    private readonly bool ending;   // true: bakımdan çıkar, false: bakıma al

    // true = kaydedildi, false = vazgeçildi
    public event Action<bool>? Closed;

    public MaintenanceDialog() : this(new StudioData(), new Device())
    {
    }

    public MaintenanceDialog(StudioData data, Device device)
    {
        InitializeComponent();
        this.data = data;
        this.device = device;
        ending = device.Status == DeviceStatus.Maintenance;

        var now = DateTime.Now;
        var affected = DeviceRules.AffectedAppointments(data, device, now);
        var pairedNames = AppointmentRules.OccupiedDevices(data, device.Id)
            .Where(id => id != device.Id)
            .Select(id => data.Devices.FirstOrDefault(d => d.Id == id)?.Name)
            .Where(name => name is not null)
            .ToList();

        if (ending)
        {
            TitleText.Text = $"Bakımdan çıkar: {device.Name}";
            InfoText.Text = "Bakım tamamlandıysa cihaz yeniden randevuya açılır ve kullanım sayacı sıfırlanır.";
            NotePanel.IsVisible = false;
            AffectedBox.IsVisible = false;
            ConfirmButton.Content = "Bakımdan çıkar";
        }
        else
        {
            TitleText.Text = $"Bakıma al: {device.Name}";
            InfoText.Text = "Bakımdaki cihaza randevu verilemez ve seans başlatılamaz." +
                            (pairedNames.Count > 0 ? $" Eşli cihaz ({string.Join(", ", pairedNames)}) da kullanılamaz." : "");
            AffectedBox.IsVisible = affected.Count > 0;
            // En fazla 5 randevu listelenir (en yakın tarihliler).
            int shown = Math.Min(5, affected.Count);
            AffectedText.Text = $"Bu cihazın bugün ve ileri tarihlerde {affected.Count} açık randevusu var. " +
                                $"Bakım sırasında takvimden başka cihaza taşıyın veya iptal edin. En yakın {shown} randevu:";
            AffectedList.ItemsSource = affected.Take(shown).Select(a => new AppointmentRow(data, a)).ToList();
            ConfirmButton.Content = "Bakıma al";
        }

        ConfirmButton.Click += OnConfirm;
        CancelButton.Click += (_, _) => Closed?.Invoke(false);
    }

    private void OnConfirm(object? sender, RoutedEventArgs e)
    {
        string? error = ending
            ? DeviceRules.EndMaintenance(device, DateTime.Now)
            : DeviceRules.StartMaintenance(data, device, NoteBox.Text ?? "", DateTime.Now);
        if (error is not null)
        {
            ErrorText.Text = error;
            ErrorBox.IsVisible = true;
            return;
        }
        StudioStore.Save(data);
        Closed?.Invoke(true);
    }
}
