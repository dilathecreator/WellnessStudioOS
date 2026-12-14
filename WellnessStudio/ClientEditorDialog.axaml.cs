using Avalonia.Controls;
using Avalonia.Interactivity;

namespace WellnessStudio;

public partial class ClientEditorDialog : UserControl
{
    private readonly StudioData data;
    private readonly Client? existing;   // null ise "yeni danışan"

    // Diyalog kapanınca sayfaya haber verir: true = kaydedildi, false = vazgeçildi.
    public event Action<bool>? Closed;

    // Kaydedilen danışan (yeni danışanı listede seçmek için)
    public Client? SavedClient { get; private set; }

    public ClientEditorDialog() : this(new StudioData(), null)
    {
    }

    public ClientEditorDialog(StudioData data, Client? existing)
    {
        InitializeComponent();
        this.data = data;
        this.existing = existing;

        if (existing is not null)
        {
            TitleText.Text = "Danışanı düzenle";
            FirstNameBox.Text = existing.FirstName;
            LastNameBox.Text = existing.LastName;
            PhoneBox.Text = Format.Phone(existing.Phone);
            EmailBox.Text = existing.Email;
            BirthPicker.SelectedDate = existing.BirthDate?.ToDateTime(TimeOnly.MinValue);
            NotesBox.Text = existing.Notes;
            KvkkCheck.IsChecked = existing.KvkkApproved;
            RiskCheck.IsChecked = existing.RiskFormSigned;
        }

        SaveButton.Click += OnSave;
        CancelButton.Click += (_, _) => Closed?.Invoke(false);
    }

    private void OnSave(object? sender, RoutedEventArgs e)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        string firstName = (FirstNameBox.Text ?? "").Trim();
        string lastName = (LastNameBox.Text ?? "").Trim();
        string? email = string.IsNullOrWhiteSpace(EmailBox.Text) ? null : EmailBox.Text.Trim();
        DateOnly? birth = BirthPicker.SelectedDate is DateTime d ? DateOnly.FromDateTime(d) : null;

        // 1) Alan kuralları
        var errors = ClientRules.Validate(firstName, lastName, PhoneBox.Text ?? "", email, birth, today);

        // 2) Telefon başka danışanda kayıtlı mı?
        string? phone = ClientRules.NormalizePhone(PhoneBox.Text);
        if (phone is not null && ClientRules.IsPhoneUsed(data, phone, existing?.Id ?? 0))
            errors.Add("Bu telefon numarası başka bir danışanda kayıtlı. Listede arayın.");

        if (errors.Count > 0)
        {
            ErrorText.Text = string.Join(Environment.NewLine, errors);
            ErrorBox.IsVisible = true;
            return;
        }

        // 3) Kaydet
        var client = existing ?? new Client { Id = data.NextId(), CreatedAt = DateTime.Now };
        bool wasComplete = client.ConsentComplete;
        client.FirstName = firstName;
        client.LastName = lastName;
        client.Phone = phone!;
        client.Email = email;
        client.BirthDate = birth;
        client.Notes = string.IsNullOrWhiteSpace(NotesBox.Text) ? null : NotesBox.Text.Trim();
        client.KvkkApproved = KvkkCheck.IsChecked == true;
        client.RiskFormSigned = RiskCheck.IsChecked == true;
        // Onam yeni tamamlandıysa tarih bugün olur; onam geri alınırsa tarih silinir.
        if (client.ConsentComplete && !wasComplete)
            client.ConsentDate = today;
        if (!client.ConsentComplete)
            client.ConsentDate = null;

        if (existing is null)
            data.Clients.Add(client);
        StudioStore.Save(data);

        SavedClient = client;
        Closed?.Invoke(true);
    }
}
