using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;

namespace WellnessStudio;

public partial class DeviceCard : UserControl
{
    // Kartta gösterilen cihaz ve (varsa) üzerindeki seans: süren veya başlatılmayı bekleyen randevu. Düğmeye basılınca sayfa bunları kullanır.
    public Device Device { get; private set; } = new();
    public Appointment? Current { get; private set; }

    // Düğmeye basıldı: "start", "finish", "undo" veya "maintenance". Kaydetme ve pencereleri sayfa yapar.
    public event Action<DeviceCard, string>? ActionRequested;

    public DeviceCard()
    {
        InitializeComponent();
        StartButton.Click += (_, _) => ActionRequested?.Invoke(this, "start");
        FinishButton.Click += (_, _) => ActionRequested?.Invoke(this, "finish");
        UndoButton.Click += (_, _) => ActionRequested?.Invoke(this, "undo");
        ToolButton.Click += (_, _) => ActionRequested?.Invoke(this, "maintenance");
        EndMaintenanceButton.Click += (_, _) => ActionRequested?.Invoke(this, "maintenance");
    }

    /// <summary>Kartı verilen "şu an"a göre doldurur. Sayfa bunu her saniye çağırır (geri sayım için).</summary>
    public void Show(StudioData data, Device device, User user, DateTime now)
    {
        Device = device;
        var state = DeviceRules.StateOf(data, device, now);
        var running = DeviceRules.RunningSession(data, device);
        var waiting = DeviceRules.WaitingSession(data, device, now);
        Current = running ?? waiting;

        // Başlık
        var brush = Look.Brush(device.Type);
        var color = (brush as ISolidColorBrush)?.Color ?? Colors.Gray;
        IconBadge.Background = new SolidColorBrush(color, 0.18);
        DeviceIcon.Kind = Look.Icon(device.Type);
        DeviceIcon.Foreground = brush;
        NameText.Text = device.Name;
        TypeText.Text = TypeLine(data, device);

        StatusText.Text = Format.Name(state);
        StatusPill.Classes.Set("success", state == DeviceState.Ready);
        StatusPill.Classes.Set("warning", state is DeviceState.Waiting or DeviceState.Maintenance);
        StatusPill.Classes.Set("alarm", state == DeviceState.Overtime);
        StatusPill.Classes.Set("alarmPulse", state == DeviceState.Overtime);
        CardBorder.Classes.Set("overtime", state == DeviceState.Overtime);
        CardBorder.Classes.Set("maintenance", state == DeviceState.Maintenance);

        SessionPanel.IsVisible = running is not null && state != DeviceState.Maintenance;
        WaitingPanel.IsVisible = state == DeviceState.Waiting;
        IdlePanel.IsVisible = state == DeviceState.Ready;
        MaintenancePanel.IsVisible = state == DeviceState.Maintenance;

        // Sadece yönetici veya seansın terapisti başlatıp bitirebilir.
        bool canAct = Current is not null && (user.Role == UserRole.Admin || Current.TherapistId == user.Id);
        // Soğuk küvet, saunanın seansını sadece gösterir; düğmeler sauna kartındadır.
        bool onThisDevice = Current is not null && Current.DeviceId == device.Id;
        StartButton.IsVisible = false;
        FinishButton.IsVisible = false;
        UndoButton.IsVisible = false;

        if (SessionPanel.IsVisible)
        {
            ShowSession(data, device, running!, user, brush, now);
            FinishButton.IsVisible = canAct && onThisDevice;
            UndoButton.IsVisible = canAct && onThisDevice;
        }
        else if (WaitingPanel.IsVisible)
        {
            var row = new AppointmentRow(data, waiting!);
            WaitingCaption.Text = waiting!.Status == AppointmentStatus.CheckedIn ? "DANIŞAN BEKLİYOR" : "SEANS SAATİ";
            WaitingClient.Text = row.ClientName;
            WaitingDetail.Text = $"{row.TimeText} · {row.ServiceText} · {row.TherapistName}";
            string? error = DeviceRules.CanStartSession(data, waiting, now);
            StartErrorBox.IsVisible = error is not null;
            StartErrorText.Text = error ?? "";
            StartButton.IsVisible = canAct;
            StartButton.IsEnabled = error is null;
        }
        else if (IdlePanel.IsVisible)
        {
            var next = DeviceRules.NextAppointment(data, device, now);
            IdleDetail.Text = next is null
                ? "Bugün başka randevu yok."
                : $"Sıradaki: {Format.Time(next.Start)} · {new AppointmentRow(data, next).ClientName}";
        }
        else
        {
            MaintenanceSinceText.Text = device.MaintenanceSince is DateTime since
                ? $"Bakıma alındı: {Format.Date(since)} {Format.Time(since)}"
                : "Bakımda";
            MaintenanceNoteText.Text = device.MaintenanceNote.Length > 0 ? device.MaintenanceNote : "Not girilmedi.";
            var affected = DeviceRules.AffectedAppointments(data, device, now);
            int today = affected.Count(a => a.Day == DateOnly.FromDateTime(now));
            AffectedText.Text = affected.Count == 0
                ? "Etkilenen randevu yok."
                : $"Açık randevu: bugün {today}, toplam {affected.Count}." +
                  (Session.CanBook(user.Role) ? " Takvimden başka cihaza taşıyın veya iptal edin." : "");
        }

        // Bakım sadece yöneticide: başlıktaki anahtar "bakıma al", bakımdayken alttaki düğme "bakımdan çıkar".
        // Seans süren cihaz bakıma alınamaz.
        bool admin = user.Role == UserRole.Admin;
        ToolButton.IsVisible = admin && device.Status == DeviceStatus.Available;
        ToolButton.IsEnabled = running is null;
        ToolTip.SetTip(ToolButton, running is null ? "Bakıma al" : "Seans sürerken bakıma alınamaz");
        EndMaintenanceButton.IsVisible = admin && device.Status == DeviceStatus.Maintenance;
        ActionPanel.IsVisible = ActionPanel.Children.Any(c => c.IsVisible);

        ShowFooter(data, device, now);
    }

    private static string TypeLine(StudioData data, Device device)
    {
        string type = Format.Name(device.Type);
        var pairedIds = AppointmentRules.OccupiedDevices(data, device.Id).Where(id => id != device.Id);
        var paired = data.Devices.FirstOrDefault(d => pairedIds.Contains(d.Id));
        return paired is null ? type : $"{type} · {paired.Name} ile eşli";
    }

    private void ShowSession(StudioData data, Device device, Appointment session, User user, IBrush brush, DateTime now)
    {
        var row = new AppointmentRow(data, session);
        var remaining = DeviceRules.Remaining(session, now);
        bool overtime = remaining < TimeSpan.Zero;

        RemainingText.Text = Format.Countdown(remaining);
        RemainingCaption.Text = overtime ? "süre aşıldı" : "kaldı";
        // Halka, geçen süre kadar dolar. Süre dolunca tam halka ve alarm rengi (Styles: Arc.ring.overtime).
        ProgressArc.SweepAngle = overtime ? 359.9 : 360 * DeviceRules.Progress(session, now);
        ProgressArc.Classes.Set("overtime", overtime);
        if (overtime)
            ProgressArc.ClearValue(Shape.StrokeProperty);
        else
            ProgressArc.Stroke = brush;

        SessionClient.Text = row.ClientName;
        SessionService.Text = session.DeviceId == device.Id
            ? $"{row.ServiceText} · {session.Minutes} dk"
            : $"{row.DeviceName} seansıyla eşli";
        SessionTherapist.Text = row.TherapistName;
        var started = session.StartedAt ?? session.Start;
        SessionTimes.Text = $"Başlama {Format.Time(started)} · bitiş {Format.Time(started.AddMinutes(session.Minutes))}";
        MineTag.IsVisible = session.TherapistId == user.Id;
    }

    private void ShowFooter(StudioData data, Device device, DateTime now)
    {
        var today = DateOnly.FromDateTime(now);
        var ids = AppointmentRules.OccupiedDevices(data, device.Id);
        int count = data.Appointments.Count(a => a.Day == today && ids.Contains(a.DeviceId) && AppointmentRules.IsActive(a));
        TodayText.Text = $"Bugün {count} randevu · %{DeviceRules.OccupancyPercent(data, device, today)} dolu";

        int interval = DeviceRules.ServiceIntervalHours(device.Type);
        double left = DeviceRules.ServiceHoursLeft(device);
        bool due = DeviceRules.IsServiceDue(device);
        ServiceText.Text = due ? "Bakım zamanı geldi" : $"Bakıma {Math.Ceiling(left):0} saat";
        ServiceText.Classes.Set("warningText", due || left <= interval * 0.1);
        ServiceBar.Value = Math.Clamp(100 - left / interval * 100, 0, 100);
        ServiceBar.Classes.Set("due", due);
        ToolTip.SetTip(ServiceBar, device.LastServiceAt is DateTime last
            ? $"Son bakım: {Format.Date(last)} · her {interval} saatte bir"
            : $"Bakım kaydı yok · her {interval} saatte bir");
    }
}
