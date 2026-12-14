using Avalonia.Controls;
using Avalonia.Interactivity;
using Material.Icons;

namespace WellnessStudio;

public partial class AppointmentDialog : UserControl
{
    private readonly StudioData data;
    private readonly User user;
    private readonly Appointment? existing;   // null = yeni randevu
    private bool loading;                     // form doldurulurken olaylar tekrar tekrar çalışmasın

    // true = kaydedildi, false = vazgeçildi
    public event Action<bool>? Closed;
    // Hak yok → "Paket sat": sayfa satış penceresini açar, sonra RefreshChecks() çağırır.
    public event Action<Client, ServiceType>? SellRequested;

    public Appointment? SavedAppointment { get; private set; }

    public AppointmentDialog() : this(new StudioData(), new User { Role = UserRole.Admin }, null, null, null, null)
    {
    }

    /// <param name="start">Takvimde tıklanan saat (yeni randevu için).</param>
    /// <param name="device">Takvimde tıklanan cihaz sütunu.</param>
    /// <param name="service">Cihaza göre önerilen hizmet.</param>
    public AppointmentDialog(StudioData data, User user, Appointment? existing, DateTime? start, Device? device, ServiceType? service)
    {
        InitializeComponent();
        this.data = data;
        this.user = user;
        this.existing = existing;
        TitleText.Text = existing is null ? "Yeni randevu" : "Randevuyu düzenle";

        loading = true;

        var comparer = StringComparer.Create(Format.Turkish, ignoreCase: true);
        var clients = data.Clients.OrderBy(c => c.FullName, comparer).ToList();
        ClientBox.ItemsSource = clients;

        var services = Enum.GetValues<ServiceType>().Select(s => new ServiceOption(s)).ToList();
        ServiceList.ItemsSource = services;

        var therapists = data.Users.Where(u => u.Role == UserRole.Therapist && u.IsActive).ToList();
        TherapistBox.ItemsSource = therapists;

        var durations = new List<string>();
        for (int m = SettingsRules.MinSessionMinutes; m <= SettingsRules.MaxSessionMinutes; m += SettingsRules.SessionMinutesStep)
            durations.Add($"{m} dk");
        DurationBox.ItemsSource = durations;

        if (existing is not null)
        {
            ClientBox.SelectedItem = clients.FirstOrDefault(c => c.Id == existing.ClientId);
            ServiceList.SelectedItem = services.First(s => s.Service == existing.Service);
            TherapistBox.SelectedItem = therapists.FirstOrDefault(t => t.Id == existing.TherapistId);
            DurationBox.SelectedItem = $"{existing.Minutes} dk";
            LoadDevices(existing.DeviceId);
            DatePicker.SelectedDate = existing.Start.Date;
            RebuildTimes(Format.Time(existing.Start));
            NoteBox.Text = existing.Note;
        }
        else
        {
            var first = start ?? NextFreeSlot(DateTime.Now);
            var chosenService = service ?? ServiceType.RedLight;
            ServiceList.SelectedItem = services.First(s => s.Service == chosenService);
            TherapistBox.SelectedItem = therapists.FirstOrDefault();
            DurationBox.SelectedItem = $"{AppointmentRules.DefaultMinutes(data, chosenService)} dk";
            LoadDevices(device?.Id);
            DatePicker.SelectedDate = first.Date;
            DatePicker.DisplayDateStart = DateTime.Today;
            RebuildTimes(Format.Time(first));
        }

        loading = false;

        ClientBox.SelectionChanged += (_, _) => UpdateChecks();
        ServiceList.SelectionChanged += OnServiceChanged;
        DeviceBox.SelectionChanged += (_, _) => UpdateChecks();
        TherapistBox.SelectionChanged += (_, _) => UpdateChecks();
        DatePicker.SelectedDateChanged += (_, _) => UpdateChecks();
        TimeBox.SelectionChanged += (_, _) => UpdateChecks();
        DurationBox.SelectionChanged += (_, _) => { if (!loading) RebuildTimes(TimeBox.SelectedItem as string); UpdateChecks(); };
        SellButton.Click += OnSell;
        SaveButton.Click += OnSave;
        CancelButton.Click += (_, _) => Closed?.Invoke(false);

        UpdateChecks();
    }

    /// <summary>Şu andan sonraki ilk 15 dakikalık dilim; stüdyo kapandıysa ertesi gün açılış.</summary>
    private static DateTime NextFreeSlot(DateTime now)
    {
        var slot = now.Date.AddMinutes(Math.Ceiling(now.TimeOfDay.TotalMinutes / AppointmentRules.SlotMinutes) * AppointmentRules.SlotMinutes);
        if (slot.Hour < AppointmentRules.OpenHour)
            return now.Date.AddHours(AppointmentRules.OpenHour);
        if (slot.Hour >= AppointmentRules.CloseHour - 1)
            return now.Date.AddDays(1).AddHours(AppointmentRules.OpenHour);
        return slot;
    }

    private ServiceType SelectedService => (ServiceList.SelectedItem as ServiceOption)?.Service ?? ServiceType.RedLight;
    private int SelectedMinutes => DurationBox.SelectedItem is string text ? int.Parse(text.Split(' ')[0]) : 30;

    /// <summary>Hizmete uygun (bakımda olmayan) cihazları listeler; mümkünse verilen cihazı seçer.</summary>
    private void LoadDevices(int? preferredId)
    {
        var devices = AppointmentRules.DevicesFor(data, SelectedService);
        DeviceBox.ItemsSource = devices;
        DeviceBox.SelectedItem = devices.FirstOrDefault(d => d.Id == preferredId) ?? devices.FirstOrDefault();
    }

    /// <summary>Saat listesi: açılıştan, kapanışa seans süresi kalana kadar 15 dakikada bir.</summary>
    private void RebuildTimes(string? keep)
    {
        var times = new List<string>();
        int last = (AppointmentRules.CloseHour - AppointmentRules.OpenHour) * 60 - SelectedMinutes;
        for (int m = 0; m <= last; m += AppointmentRules.SlotMinutes)
            times.Add(Format.Time(DateTime.Today.AddHours(AppointmentRules.OpenHour).AddMinutes(m)));
        TimeBox.ItemsSource = times;
        TimeBox.SelectedItem = times.Contains(keep ?? "") ? keep : times.LastOrDefault(t => string.CompareOrdinal(t, keep) <= 0) ?? times.FirstOrDefault();
    }

    private void OnServiceChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (loading)
            return;
        loading = true;
        LoadDevices((DeviceBox.SelectedItem as Device)?.Id);
        DurationBox.SelectedItem = $"{AppointmentRules.DefaultMinutes(data, SelectedService)} dk";
        RebuildTimes(TimeBox.SelectedItem as string);
        loading = false;
        UpdateChecks();
    }

    /// <summary>Formdaki seçimlerden randevu nesnesi oluşturur (henüz kaydedilmez). Tarih/saat yoksa null.</summary>
    private Appointment? BuildCandidate()
    {
        if (DatePicker.SelectedDate is not DateTime day || TimeBox.SelectedItem is not string time)
            return null;
        var t = TimeOnly.Parse(time, Format.Turkish);
        return new Appointment
        {
            Id = existing?.Id ?? 0,
            ClientId = (ClientBox.SelectedItem as Client)?.Id ?? 0,
            TherapistId = (TherapistBox.SelectedItem as User)?.Id ?? 0,
            DeviceId = (DeviceBox.SelectedItem as Device)?.Id ?? 0,
            Service = SelectedService,
            Start = day.Date.Add(t.ToTimeSpan()),
            Minutes = SelectedMinutes,
            Note = NoteBox.Text?.Trim() ?? "",
        };
    }

    /// <summary>Satıştan dönünce hak kutusunu yeniler.</summary>
    public void RefreshChecks()
    {
        UpdateChecks();
    }

    /// <summary>Hak ve uyarı kutularını canlı günceller (hatalar ise ancak Kaydet'e basınca gösterilir).</summary>
    private void UpdateChecks()
    {
        if (loading)
            return;
        ErrorBox.IsVisible = false;

        var client = ClientBox.SelectedItem as Client;
        var candidate = BuildCandidate();
        if (client is null || candidate is null)
        {
            EntitlementBox.IsVisible = false;
            InfoBox.IsVisible = false;
            return;
        }

        var entitlement = AppointmentRules.CheckEntitlement(data, client, candidate);
        EntitlementBox.IsVisible = true;
        EntitlementBox.Classes.Set("success", entitlement.IsAllowed);
        EntitlementBox.Classes.Set("alarm", !entitlement.IsAllowed);
        EntitlementIcon.Kind = entitlement.IsAllowed ? MaterialIconKind.CheckCircleOutline : MaterialIconKind.CloseCircleOutline;
        EntitlementText.Text = Format.Entitlement(entitlement);
        SellButton.IsVisible = !entitlement.IsAllowed && Session.CanSell(user.Role);

        var lines = new List<string>();
        if (!client.ConsentComplete)
            lines.Add("Onam eksik: seans başlamadan önce KVKK ve risk formu tamamlanmalı.");
        foreach (var w in client.HealthWarnings)
            lines.Add(w.BlockedServices.Contains(candidate.Service)
                ? $"Bu hizmet verilemez: {w.Description}"
                : $"Sağlık uyarısı: {w.Description}");
        InfoText.Text = string.Join("\n", lines);
        InfoBox.IsVisible = lines.Count > 0;
    }

    private void OnSell(object? sender, RoutedEventArgs e)
    {
        if (ClientBox.SelectedItem is Client client)
            SellRequested?.Invoke(client, SelectedService);
    }

    private void OnSave(object? sender, RoutedEventArgs e)
    {
        var candidate = BuildCandidate();
        var errors = candidate is null
            ? new List<string> { "Tarih ve saat seçin." }
            : AppointmentRules.Validate(data, candidate, DateTime.Now);
        if (errors.Count > 0)
        {
            ErrorText.Text = string.Join("\n", errors);
            ErrorBox.IsVisible = true;
            return;
        }

        if (existing is null)
        {
            candidate!.Id = data.NextId();
            candidate.CreatedAt = DateTime.Now;
            data.Appointments.Add(candidate);
            SavedAppointment = candidate;
        }
        else
        {
            existing.ClientId = candidate!.ClientId;
            existing.TherapistId = candidate.TherapistId;
            existing.DeviceId = candidate.DeviceId;
            existing.Service = candidate.Service;
            existing.Start = candidate.Start;
            existing.Minutes = candidate.Minutes;
            existing.Note = candidate.Note;
            SavedAppointment = existing;
        }

        StudioStore.Save(data);
        Closed?.Invoke(true);
    }
}
