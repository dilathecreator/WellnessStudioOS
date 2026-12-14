using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace WellnessStudio;

public partial class KioskWindow : Window
{
    // Bu kadar saniye dokunulmazsa ana ekrana dönülür (danışan ekranı açık bırakıp gitmiş olabilir).
    private const int IdleSeconds = 45;
    // "Teşekkürler" ekranı bu kadar saniye sonra kendiliğinden kapanır.
    private const int DoneSeconds = 8;
    // Bu kadar hatalı PIN denemesinden sonra 30 saniye beklenir.
    private const int MaxPinAttempts = 5;

    private readonly StudioData data;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(1) };

    private string phone = "";
    private string pin = "";
    private Client? client;
    private Appointment? rating;          // puanlanan seans
    private DateTime lastInput = DateTime.Now;
    private DateTime? doneAt;             // "Teşekkürler" ekranının açıldığı an
    private int failedPins;
    private DateTime pinLockedUntil = DateTime.MinValue;
    private bool unlocked;                // doğru PIN girildi → pencere kapanabilir

    public KioskWindow() : this(new StudioData())
    {
    }

    public KioskWindow(StudioData data)
    {
        InitializeComponent();
        this.data = data;
        StudioNameText.Text = data.Settings.StudioName;

        BeginButton.Click += (_, _) => ShowPhone();
        PhoneBackButton.Click += (_, _) => Reset();
        ListBackButton.Click += (_, _) => Reset();
        RateBackButton.Click += (_, _) => ShowList();
        DoneButton.Click += (_, _) => Reset();
        LockButton.Click += (_, _) => ShowPin();
        PinBackButton.Click += (_, _) => Reset();

        PhoneKeypad.KeyPressed += OnPhoneKey;
        PinKeypad.KeyPressed += OnPinKey;
        PinKeypad.ShowOk = false;
        AppointmentList.AddHandler(Button.ClickEvent, OnAppointmentButton);
        MoodButtons.AddHandler(Button.ClickEvent, OnMood);

        // Her dokunuş ve tuş "son işlem" zamanını yeniler. Tunnel: olay kontrollere ulaşmadan önce penceresinde yakalanır.
        AddHandler(PointerPressedEvent, (_, _) => lastInput = DateTime.Now, RoutingStrategies.Tunnel, true);
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);

        timer.Tick += (_, _) => Tick();
        timer.Start();
        Reset();
        Tick();
    }

    // ------------------------------------------------------------------ Ekran geçişleri

    private void Show(Control panel)
    {
        foreach (var p in new Control[] { WelcomePanel, PhonePanel, ListPanel, RatePanel, DonePanel, PinPanel })
            p.IsVisible = p == panel;
        LockButton.IsVisible = panel == WelcomePanel;
        lastInput = DateTime.Now;
    }

    /// <summary>Ana ekrana döner ve danışanın bilgilerini unutur (sonraki kişi görmesin).</summary>
    private void Reset()
    {
        phone = "";
        pin = "";
        client = null;
        rating = null;
        doneAt = null;
        PhoneError.Text = "";
        PinError.Text = "";
        Show(WelcomePanel);
    }

    private void ShowPhone()
    {
        phone = "";
        PhoneText.Text = Format.PartialPhone(phone);
        PhoneError.Text = "";
        Show(PhonePanel);
    }

    private void ShowList()
    {
        if (client is null)
        {
            Reset();
            return;
        }
        var now = DateTime.Now;
        var items = KioskRules.TodaysAppointments(data, client, now)
            .Select(a => new KioskItem(data, client, a, now))
            .ToList();
        ListTitle.Text = $"Merhaba, {client.FirstName}";
        ListLead.Text = items.Count == 0
            ? "Bugün için randevunuz görünmüyor. Yardım için resepsiyona başvurabilirsiniz."
            : "Bugünkü randevularınız:";
        AppointmentList.ItemsSource = items;
        Show(ListPanel);
    }

    private void ShowDone(string title, string detail, bool needsReception)
    {
        DoneTitle.Text = title;
        DoneDetail.Text = detail;
        ReceptionBox.IsVisible = needsReception;
        doneAt = DateTime.Now;
        Show(DonePanel);
        Tick();
    }

    private void ShowPin()
    {
        pin = "";
        PinDots.Text = Dots();
        PinError.Text = "";
        Show(PinPanel);
    }

    // ------------------------------------------------------------------ Tuş takımları

    private void OnPhoneKey(string key)
    {
        PhoneError.Text = "";
        if (key == "back" && phone.Length > 0)
            phone = phone[..^1];
        else if (key.Length == 1 && phone.Length < 11)
            phone += key;
        else if (key == "ok")
        {
            FindClient();
            return;
        }
        PhoneText.Text = Format.PartialPhone(phone);
    }

    private void FindClient()
    {
        if (phone.Length < 11)
        {
            PhoneError.Text = "Numaranızı 11 hane olarak yazın (05XX XXX XX XX).";
            return;
        }
        client = KioskRules.FindClient(data, phone);
        if (client is null)
        {
            PhoneError.Text = "Bu numarayla kayıt bulunamadı. Lütfen resepsiyona başvurun.";
            return;
        }
        ShowList();
    }

    private void OnPinKey(string key)
    {
        if (DateTime.Now < pinLockedUntil)
            return;
        PinError.Text = "";
        if (key == "back" && pin.Length > 0)
            pin = pin[..^1];
        else if (key.Length == 1 && pin.Length < 4)
            pin += key;
        PinDots.Text = Dots();

        if (pin.Length < 4)
            return;
        if (KioskRules.CheckPin(data, pin))
        {
            unlocked = true;
            Close();
            return;
        }
        failedPins++;
        pin = "";
        PinDots.Text = Dots();
        if (failedPins >= MaxPinAttempts)
        {
            failedPins = 0;
            pinLockedUntil = DateTime.Now.AddSeconds(30);
            PinError.Text = "Çok fazla hatalı deneme. 30 saniye bekleyin.";
        }
        else
            PinError.Text = "PIN hatalı.";
    }

    // "● ● ○ ○"
    private string Dots() => string.Join(" ", Enumerable.Range(0, 4).Select(i => i < pin.Length ? "●" : "○"));

    /// <summary>Fiziksel klavyeden de rakam yazılabilsin (dokunmatik olmayan ekranda deneme için).</summary>
    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        lastInput = DateTime.Now;
        string? key = e.Key switch
        {
            >= Key.D0 and <= Key.D9 => ((int)(e.Key - Key.D0)).ToString(),
            >= Key.NumPad0 and <= Key.NumPad9 => ((int)(e.Key - Key.NumPad0)).ToString(),
            Key.Back => "back",
            Key.Enter => "ok",
            _ => null,
        };
        if (key is null)
            return;
        if (PhonePanel.IsVisible)
            OnPhoneKey(key);
        else if (PinPanel.IsVisible)
            OnPinKey(key);
        e.Handled = true;
    }

    // ------------------------------------------------------------------ Giriş ve puanlama

    private void OnAppointmentButton(object? sender, RoutedEventArgs e)
    {
        if (client is null || e.Source is not Button { DataContext: KioskItem item } button)
            return;
        var a = item.Appointment;

        if (button.Tag is "checkin")
        {
            string? error = KioskRules.CheckIn(a, DateTime.Now);
            if (error is not null)
            {
                ShowList();   // durum değişmiş olabilir (ör. resepsiyon az önce giriş yaptı); liste yenilenir
                return;
            }
            StudioStore.Save(data);
            var row = new AppointmentRow(data, a);
            string therapist = row.Therapist is null ? "" : $" Terapistiniz {row.Therapist.FullName} sizi birazdan karşılayacak.";
            ShowDone($"Girişiniz alındı, {client.FirstName}",
                     $"{row.ServiceText} · {row.StartText} · {row.DeviceName}.{therapist}",
                     KioskRules.NeedsReception(client, a));
        }
        else if (button.Tag is "rate")
        {
            rating = a;
            RateLead.Text = $"{item.ServiceText} seansınızdan sonra kendinizi nasıl hissediyorsunuz?";
            Show(RatePanel);
        }
    }

    private void OnMood(object? sender, RoutedEventArgs e)
    {
        if (client is null || rating is null || e.Source is not Button { Tag: string tag })
            return;
        if (KioskRules.Rate(client, rating, int.Parse(tag), DateTime.Now) is not null)
        {
            ShowList();
            return;
        }
        StudioStore.Save(data);
        ShowDone($"Teşekkürler, {client.FirstName}", "Değerlendirmeniz kaydedildi. İyi günler dileriz.", false);
    }

    // ------------------------------------------------------------------ Saat, boşta kalma, kapanış

    private void Tick()
    {
        var now = DateTime.Now;
        ClockText.Text = Format.Time(now);
        DateText.Text = Format.DayAndDate(DateOnly.FromDateTime(now));

        if (doneAt is DateTime shown && DonePanel.IsVisible)
        {
            int left = DoneSeconds - (int)(now - shown).TotalSeconds;
            ReturnText.Text = $"{Math.Max(left, 0)} saniye içinde ana ekrana dönülecek";
            if (left <= 0)
                Reset();
        }
        else if (!WelcomePanel.IsVisible && (now - lastInput).TotalSeconds > IdleSeconds)
            Reset();
    }

    /// <summary>Doğru PIN girilmeden pencere kapatılamaz (Alt+F4 / Cmd+Q dahil); kapatma denemesi PIN ekranını açar.</summary>
    protected override void OnClosing(WindowClosingEventArgs e)
    {
        if (!unlocked)
        {
            e.Cancel = true;
            ShowPin();
        }
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        timer.Stop();
        base.OnClosed(e);
    }
}
