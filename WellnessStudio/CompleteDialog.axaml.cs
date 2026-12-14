using Avalonia.Controls;
using Avalonia.Interactivity;
using Material.Icons;

namespace WellnessStudio;

public partial class CompleteDialog : UserControl
{
    private readonly StudioData data;
    private readonly Appointment appointment;

    // true = seans tamamlandı, false = vazgeçildi
    public event Action<bool>? Closed;

    public CompleteDialog() : this(new StudioData(), new Appointment())
    {
    }

    public CompleteDialog(StudioData data, Appointment appointment)
    {
        InitializeComponent();
        this.data = data;
        this.appointment = appointment;

        var row = new AppointmentRow(data, appointment);
        SummaryText.Text = $"{row.ClientName} · {row.ServiceText} · {row.TimeText}";
        if (appointment.StartedAt is DateTime started)
        {
            int elapsed = Math.Max(1, (int)Math.Round((DateTime.Now - started).TotalMinutes));
            SummaryText.Text += $"\nCihazda başlama {Format.Time(started)} · {elapsed} dk sürdü (planlanan {appointment.Minutes} dk)";
        }

        // Hangi haktan düşülecek? (Tamamlarken aynı kural tekrar çalışır.)
        var client = row.Client;
        var entitlement = client is null
            ? new Entitlement { Error = "Danışan bulunamadı." }
            : AppointmentRules.ResolveForCompletion(data, client, appointment);
        EntitlementBox.Classes.Set("success", entitlement.IsAllowed);
        EntitlementBox.Classes.Set("alarm", !entitlement.IsAllowed);
        EntitlementIcon.Kind = entitlement.IsAllowed ? MaterialIconKind.CheckCircleOutline : MaterialIconKind.CloseCircleOutline;
        EntitlementText.Text = entitlement.Package is not null
            ? $"{entitlement.Package.Name} paketinden 1 seans düşülecek (kalan {entitlement.Package.RemainingSessions} → {entitlement.Package.RemainingSessions - 1})."
            : Format.Entitlement(entitlement);

        AlarmBox.IsVisible = row.HasStartError;
        AlarmText.Text = row.StartError ?? "";
        ConfirmButton.IsEnabled = row.CanComplete && entitlement.IsAllowed;

        var scores = new List<ScoreOption> { new(null) };
        for (int s = 1; s <= 5; s++)
            scores.Add(new ScoreOption(s));
        ScoreList.ItemsSource = scores;
        ScoreList.SelectedIndex = 0;

        ConfirmButton.Click += OnConfirm;
        CancelButton.Click += (_, _) => Closed?.Invoke(false);
    }

    private void OnConfirm(object? sender, RoutedEventArgs e)
    {
        int? score = (ScoreList.SelectedItem as ScoreOption)?.Score;
        string? error = AppointmentRules.Complete(data, appointment, score, DateTime.Now);
        if (error is not null)
        {
            ErrorText.Text = error;
            ErrorBox.IsVisible = true;
            return;
        }

        string note = NoteBox.Text?.Trim() ?? "";
        if (note.Length > 0)
            appointment.Note = appointment.Note.Length == 0 ? note : appointment.Note + "\n" + note;

        StudioStore.Save(data);
        Closed?.Invoke(true);
    }
}
