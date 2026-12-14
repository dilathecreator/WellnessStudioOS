using Avalonia.Controls;
using Avalonia.Interactivity;

namespace WellnessStudio;

public partial class MyDayPage : UserControl
{
    private readonly StudioData data;
    private readonly User user;

    public MyDayPage() : this(new StudioData(), new User { Role = UserRole.Therapist })
    {
    }

    public MyDayPage(StudioData data, User user)
    {
        InitializeComponent();
        this.data = data;
        this.user = user;

        // Kart şablonundaki "Seansı tamamla" düğmeleri için tek bir dinleyici (Tag ile anlaşılır).
        DayList.AddHandler(Button.ClickEvent, OnCardButton);
        Refresh();
    }

    private void Refresh()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var rows = data.Appointments
            .Where(a => a.Day == today && a.TherapistId == user.Id && a.Status != AppointmentStatus.Cancelled)
            .OrderBy(a => a.Start)
            .Select(a => new AppointmentRow(data, a))
            .ToList();

        DayList.ItemsSource = rows;
        EmptyState.IsVisible = rows.Count == 0;
        TotalText.Text = rows.Count.ToString();
        DoneText.Text = rows.Count(r => r.IsCompleted).ToString();
        var next = rows.FirstOrDefault(r => r.IsOpen);
        NextText.Text = next is null ? "–" : $"{next.StartText} · {next.ClientName}";
    }

    private void OnCardButton(object? sender, RoutedEventArgs e)
    {
        if (e.Source is not Button { Tag: "complete", DataContext: AppointmentRow row })
            return;

        var dialog = new CompleteDialog(data, row.Appointment);
        dialog.Closed += done =>
        {
            DialogLayer.IsVisible = false;
            DialogHost.Content = null;
            if (done)
                Refresh();
        };
        DialogHost.Content = dialog;
        DialogLayer.IsVisible = true;
    }
}
