using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Material.Icons;
using Material.Icons.Avalonia;

namespace WellnessStudio;

public partial class CalendarPage : UserControl
{
    // Zaman çizelgesi ölçüleri: 1 dakika = 1,5 piksel → 1 saat = 90 piksel.
    private const double PxPerMinute = 1.5;
    private const double GutterWidth = 52;
    private const double TopPad = 8;

    private readonly StudioData data;
    private readonly User user;
    private DateOnly date = Today;
    private bool weekView;
    private int? therapistFilterId;          // null = tüm terapistler
    private Appointment? selected;
    private bool updating;

    // Seçimi göstermek için her randevunun takvimdeki blokları (sauna, soğuk küvet sütununda da görünür).
    private readonly Dictionary<int, List<Border>> blocks = new();

    public CalendarPage() : this(new StudioData(), new User { Role = UserRole.Admin })
    {
    }

    public CalendarPage(StudioData data, User user)
    {
        InitializeComponent();
        this.data = data;
        this.user = user;

        bool canBook = Session.CanBook(user.Role);
        NewButton.IsVisible = canBook;
        HintText.Text = canBook
            ? "Ayrıntı için takvimden bir randevu seçin ya da boş bir saate tıklayarak yeni randevu oluşturun."
            : "Ayrıntı için takvimden bir randevu seçin. Takvimde sadece size ait randevular görünür.";

        // Terapist yalnızca kendi randevularını görür; diğer roller terapiste göre süzebilir.
        if (user.Role == UserRole.Therapist)
        {
            therapistFilterId = user.Id;
            TherapistFilter.IsVisible = false;
        }
        else
        {
            var choices = new List<User> { new() { Id = 0, FullName = "Tüm terapistler" } };
            choices.AddRange(data.Users.Where(u => u.Role == UserRole.Therapist && u.IsActive));
            TherapistFilter.ItemsSource = choices;
            TherapistFilter.SelectedIndex = 0;
            TherapistFilter.SelectionChanged += OnTherapistFilter;
        }

        PrevButton.Click += (_, _) => Move(-1);
        NextButton.Click += (_, _) => Move(1);
        TodayButton.Click += (_, _) => { date = Today; Refresh(); };
        DayButton.Click += (_, _) => { weekView = false; Refresh(); };
        WeekButton.Click += (_, _) => { weekView = true; Refresh(); };
        NewButton.Click += (_, _) => OpenAppointmentDialog(null, null, null, null);
        AgendaList.SelectionChanged += OnAgendaSelect;
        // Liste, seçili satırı görünür yapmak için sağ paneli aşağı kaydırmak ister ("bring into view").
        // Bu istek burada durdurulur: böylece ayrıntı kartı hep üstte görünür kalır.
        AgendaList.AddHandler(RequestBringIntoViewEvent, (_, e) => e.Handled = true);

        CheckInButton.Click += OnCheckIn;
        CompleteButton.Click += OnComplete;
        EditButton.Click += (_, _) => { if (selected is not null) OpenAppointmentDialog(selected, null, null, null); };
        NoShowButton.Click += OnNoShow;
        CancelAppointmentButton.Click += OnCancel;

        // Sayfa açılınca çizelge şu anki saate kaydırılır.
        Loaded += (_, _) => ScrollToNow();
        Refresh();
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);
    private static DateOnly WeekStart(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));   // pazartesi
    private static double TotalMinutes => (AppointmentRules.CloseHour - AppointmentRules.OpenHour) * 60;

    private void Move(int direction)
    {
        date = date.AddDays(direction * (weekView ? 7 : 1));
        Refresh();
    }

    private void OnTherapistFilter(object? sender, SelectionChangedEventArgs e)
    {
        therapistFilterId = TherapistFilter.SelectedItem is User { Id: > 0 } t ? t.Id : null;
        Refresh();
    }

    /// <summary>Takvimde görünecek randevular: iptal edilenler gösterilmez, terapist süzgeci uygulanır.</summary>
    private bool ShowsOnBoard(Appointment a)
    {
        return a.Status != AppointmentStatus.Cancelled &&
               (therapistFilterId is null || a.TherapistId == therapistFilterId);
    }

    private void Refresh()
    {
        // Silinmiş / süzgece takılan seçim temizlenir.
        if (selected is not null && (!data.Appointments.Contains(selected) ||
                                     (therapistFilterId is not null && selected.TherapistId != therapistFilterId)))
            selected = null;

        DayButton.Classes.Set("active", !weekView);
        WeekButton.Classes.Set("active", weekView);
        if (weekView)
        {
            var start = WeekStart(date);
            var end = start.AddDays(6);
            DateTitle.Text = start.Month == end.Month
                ? $"{start.Day} – {Format.LongDate(end)}"
                : $"{start.ToString("d MMMM", Format.Turkish)} – {Format.LongDate(end)}";
            DateSubtitle.Text = "HAFTALIK GÖRÜNÜM";
        }
        else
        {
            DateTitle.Text = Format.LongDate(date);
            DateSubtitle.Text = date.ToString("dddd", Format.Turkish).ToUpper(Format.Turkish) +
                                (date == Today ? " · BUGÜN" : "");
        }

        BuildBoard();
        RefreshAgenda();
        ShowDetail();
    }

    // ================================================================ ZAMAN ÇİZELGESİ

    /// <summary>Takvimdeki bir sütun: gün görünümünde bir cihaz, hafta görünümünde bir gün.</summary>
    private sealed class Column
    {
        public string Title { get; init; } = "";
        public string Subtitle { get; init; } = "";
        public DateOnly Day { get; init; }
        public Device? Device { get; init; }
    }

    private static string CountText(int count) => count == 0 ? "boş" : $"{count} randevu";

    private List<Column> CreateColumns()
    {
        if (weekView)
        {
            var monday = WeekStart(date);
            return Enumerable.Range(0, 7)
                .Select(i => monday.AddDays(i))
                .Select(day => new Column
                {
                    Title = Format.ShortDay(day),
                    Subtitle = CountText(data.Appointments.Count(a => a.Day == day && ShowsOnBoard(a))),
                    Day = day,
                })
                .ToList();
        }

        return data.Devices
            .OrderBy(d => d.Id)
            .Select(d => new Column
            {
                Title = d.Name,
                Subtitle = d.Status == DeviceStatus.Maintenance
                    ? "Bakımda"
                    : CountText(data.Appointments.Count(a => a.Day == date && a.DeviceId == d.Id && ShowsOnBoard(a))),
                Day = date,
                Device = d,
            })
            .ToList();
    }

    /// <summary>Çizelgeyi baştan kurar: saat çizgileri, sütunlar, randevu blokları ve "şu an" çizgisi.</summary>
    private void BuildBoard()
    {
        blocks.Clear();
        Board.Children.Clear();
        Board.ColumnDefinitions.Clear();
        HeaderGrid.Children.Clear();
        HeaderGrid.ColumnDefinitions.Clear();

        var columns = CreateColumns();
        Board.Height = TopPad + TotalMinutes * PxPerMinute + 10;
        foreach (var grid in new[] { Board, HeaderGrid })
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition(GutterWidth, GridUnitType.Pixel));
            foreach (var _ in columns)
                grid.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
        }

        // Saat çizgileri ve etiketleri (yarım saatler daha silik)
        for (int m = 0; m <= TotalMinutes; m += 30)
        {
            double y = TopPad + m * PxPerMinute;
            var line = Themed(new Border
            {
                Height = 1,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, y, 0, 0),
                Opacity = m % 60 == 0 ? 1 : 0.45,
                IsHitTestVisible = false,
            }, Border.BackgroundProperty, "DividerBrush");
            Grid.SetColumn(line, 1);
            Grid.SetColumnSpan(line, columns.Count);
            Board.Children.Add(line);

            if (m % 60 == 0)
            {
                var label = new TextBlock
                {
                    Text = $"{AppointmentRules.OpenHour + m / 60:00}:00",
                    VerticalAlignment = VerticalAlignment.Top,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Margin = new Thickness(0, y - 8, 10, 0),
                };
                label.Classes.Add("caption");
                Board.Children.Add(label);
            }
        }

        for (int i = 0; i < columns.Count; i++)
        {
            HeaderGrid.Children.Add(CreateHeader(columns[i], i + 1));
            Board.Children.Add(CreateColumnPanel(columns[i], i + 1));
        }

        AddNowLine(columns);
    }

    private Control CreateHeader(Column column, int gridColumn)
    {
        var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Spacing = 0 };
        var title = new TextBlock { Text = column.Title, FontWeight = FontWeight.Medium, HorizontalAlignment = HorizontalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        var subtitle = new TextBlock { Text = column.Subtitle, HorizontalAlignment = HorizontalAlignment.Center, LetterSpacing = 0 };
        subtitle.Classes.Add("caption");
        if (column.Device?.Status == DeviceStatus.Maintenance)
            Themed(subtitle, TextBlock.ForegroundProperty, "WarningBrush");
        stack.Children.Add(title);
        stack.Children.Add(subtitle);

        Control header = stack;
        if (weekView)
        {
            // Haftalık görünümde gün başlığına tıklamak o günün cihaz görünümünü açar.
            var button = new Button { Content = stack, Tag = column.Day };
            button.Classes.Add("columnHead");
            button.Classes.Set("today", column.Day == Today);
            ToolTip.SetTip(button, "Bu günün cihaz görünümünü aç");
            button.Click += (_, _) =>
            {
                date = column.Day;
                weekView = false;
                Refresh();
            };
            header = button;
        }
        Grid.SetColumn(header, gridColumn);
        return header;
    }

    private Control CreateColumnPanel(Column column, int gridColumn)
    {
        // Saydam zemin: boş bir saate tıklanabilsin diye (Background = null olsaydı tıklama gelmezdi).
        var panel = new Grid { Background = Brushes.Transparent, Tag = column };
        Grid.SetColumn(panel, gridColumn);

        var items = data.Appointments
            .Where(a => a.Day == column.Day && ShowsOnBoard(a))
            .Where(a => column.Device is null || AppointmentRules.OccupiedDevices(data, a.DeviceId).Contains(column.Device.Id))
            .OrderBy(a => a.Start)
            .ToList();

        var separator = Themed(new Border { Width = 1, HorizontalAlignment = HorizontalAlignment.Left, IsHitTestVisible = false },
            Border.BackgroundProperty, "DividerBrush");
        panel.Children.Add(separator);

        if (column.Device?.Status == DeviceStatus.Maintenance)
        {
            var stripe = Themed(new Border { Opacity = 0.5, Margin = new Thickness(3, TopPad, 3, 0), CornerRadius = new CornerRadius(10), IsHitTestVisible = false },
                Border.BackgroundProperty, "WarningSoftBrush");
            panel.Children.Add(stripe);
        }

        // Aynı saatte üst üste binen bloklar yan yana şeritlere yerleşir.
        // Her blok, kümesindeki şerit sayısı kadar sütunu olan saydam bir ızgaranın içine konur
        // (Background verilmediği için ızgaranın boş kısmı tıklamayı alttaki sütuna bırakır).
        var lanes = AssignLanes(items);
        foreach (var a in items)
        {
            bool paired = column.Device is not null && a.DeviceId != column.Device.Id;
            var block = CreateBlock(a, paired);
            var (lane, laneCount) = lanes[a.Id];
            if (laneCount == 1)
            {
                panel.Children.Add(block);
                continue;
            }
            var holder = new Grid();
            for (int i = 0; i < laneCount; i++)
                holder.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
            Grid.SetColumn(block, lane);
            holder.Children.Add(block);
            panel.Children.Add(holder);
        }

        if (Session.CanBook(user.Role))
        {
            panel.Cursor = new Cursor(StandardCursorType.Cross);
            panel.PointerPressed += OnColumnPressed;
        }
        return panel;
    }

    /// <summary>
    /// Üst üste binen randevuları yan yana şeritlere (lane) yerleştirir.
    /// Birbiriyle zincir halinde çakışan randevular bir "küme" oluşturur; her randevu kümesindeki ilk boş şeride girer
    /// ve genişliği kümedeki şerit sayısına göre bölünür. Çakışmayan randevu sütunun tamamını kaplar.
    /// Sonuç: randevu numarası → (şerit, kümedeki şerit sayısı).
    /// </summary>
    public static Dictionary<int, (int Lane, int Lanes)> AssignLanes(List<Appointment> items)
    {
        var result = new Dictionary<int, (int Lane, int Lanes)>();
        var cluster = new List<(Appointment Item, int Lane)>();
        var laneEnds = new List<DateTime>();
        DateTime clusterEnd = DateTime.MinValue;

        void CloseCluster()
        {
            foreach (var (item, lane) in cluster)
                result[item.Id] = (lane, laneEnds.Count);
            cluster.Clear();
            laneEnds.Clear();
        }

        foreach (var a in items.OrderBy(x => x.Start).ThenBy(x => x.Id))
        {
            if (a.Start >= clusterEnd)
                CloseCluster();       // önceki kümeyle çakışmıyor: yeni küme

            int lane = laneEnds.FindIndex(end => end <= a.Start);
            if (lane < 0)
            {
                lane = laneEnds.Count;
                laneEnds.Add(a.End);
            }
            else
                laneEnds[lane] = a.End;

            cluster.Add((a, lane));
            if (a.End > clusterEnd)
                clusterEnd = a.End;
        }
        CloseCluster();
        return result;
    }

    private Border CreateBlock(Appointment a, bool paired)
    {
        var row = new AppointmentRow(data, a);
        var color = (row.ServiceBrush as ISolidColorBrush)?.Color ?? Colors.Gray;
        double top = TopPad + (a.Start - a.Start.Date.AddHours(AppointmentRules.OpenHour)).TotalMinutes * PxPerMinute;
        double height = Math.Max(a.Minutes * PxPerMinute - 2, 18);

        var block = new Border
        {
            Background = new SolidColorBrush(color, 0.22),
            BorderBrush = new SolidColorBrush(color),
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(3, top + 1, 3, 0),
            Height = height,
            Tag = a,
        };
        block.Classes.Add("apptBlock");
        if (height < 30)
            block.CornerRadius = new CornerRadius(5);   // kısa blokta büyük köşe, soldaki şeridi kıvırır
        block.Classes.Set("selected", selected?.Id == a.Id);
        block.Classes.Set("completed", a.Status == AppointmentStatus.Completed);
        block.Classes.Set("noShow", a.Status == AppointmentStatus.NoShow);
        block.Classes.Set("paired", paired);

        // İçerik: ad + durum ikonu; yer varsa altında saat ve cihaz/terapist.
        var title = new TextBlock { Text = row.ClientName };
        title.Classes.Add("blockTitle");
        if (a.Status == AppointmentStatus.NoShow)
            title.TextDecorations = TextDecorations.Strikethrough;

        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        head.Children.Add(title);
        var statusIcon = a.Status switch
        {
            AppointmentStatus.Completed => MaterialIconKind.CheckCircle,
            AppointmentStatus.CheckedIn => MaterialIconKind.AccountCheck,
            _ => (MaterialIconKind?)null,
        };
        if (statusIcon is not null)
        {
            var icon = new MaterialIcon { Kind = statusIcon.Value, Width = 13, Height = 13, Margin = new Thickness(4, 1, 0, 0), Foreground = new SolidColorBrush(color) };
            Grid.SetColumn(icon, 1);
            head.Children.Add(icon);
        }

        var meta = new TextBlock
        {
            Text = paired ? "Sauna ile eşli" : weekView ? $"{row.TimeText} · {row.DeviceName}" : $"{row.TimeText} · {row.TherapistName.Split(' ')[0]}",
        };
        meta.Classes.Add("blockMeta");

        var content = new StackPanel { Spacing = 1, Margin = new Thickness(8, 3, 5, 3) };
        content.Children.Add(head);
        if (height >= 34)
            content.Children.Add(meta);

        // Solda hizmet renginde ince şerit + içerik
        var layout = new Grid { ColumnDefinitions = new ColumnDefinitions("3,*") };
        layout.Children.Add(new Border { Background = new SolidColorBrush(color) });
        Grid.SetColumn(content, 1);
        layout.Children.Add(content);
        block.Child = layout;

        ToolTip.SetTip(block, $"{row.ClientName}\n{row.TimeText} · {row.ServiceText}\n{row.DeviceName} · {row.TherapistName}\nDurum: {row.StatusText}");
        block.PointerPressed += (_, e) =>
        {
            Select(a);
            e.Handled = true;   // alttaki sütun "yeni randevu" açmasın
        };

        if (!blocks.TryGetValue(a.Id, out var list))
            blocks[a.Id] = list = new List<Border>();
        list.Add(block);
        return block;
    }

    /// <summary>Bugün görünüyorsa şu anki saatte ince bir çizgi.</summary>
    private void AddNowLine(List<Column> columns)
    {
        var now = DateTime.Now;
        int index = columns.FindIndex(c => c.Day == DateOnly.FromDateTime(now));
        double minutes = (now - now.Date.AddHours(AppointmentRules.OpenHour)).TotalMinutes;
        if (index < 0 || minutes < 0 || minutes > TotalMinutes)
            return;

        var line = Themed(new Border
        {
            Height = 2,
            CornerRadius = new CornerRadius(1),
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, TopPad + minutes * PxPerMinute - 1, 0, 0),
            IsHitTestVisible = false,
        }, Border.BackgroundProperty, "AlarmBrush");
        // Gün görünümünde tüm cihazların üstünden, hafta görünümünde sadece bugünün sütununda
        Grid.SetColumn(line, weekView ? index + 1 : 1);
        Grid.SetColumnSpan(line, weekView ? 1 : columns.Count);
        Board.Children.Add(line);
    }

    private void ScrollToNow()
    {
        int hour = Math.Clamp(DateTime.Now.Hour - 1, AppointmentRules.OpenHour, AppointmentRules.CloseHour);
        BoardScroll.Offset = new Vector(0, (hour - AppointmentRules.OpenHour) * 60 * PxPerMinute);
    }

    /// <summary>Boş bir yere tıklandı: o sütun ve saatle yeni randevu formu açılır (15 dakikaya yuvarlanır).</summary>
    private void OnColumnPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not Grid { Tag: Column column } panel)
            return;

        double minutes = (e.GetPosition(panel).Y - TopPad) / PxPerMinute;
        int slot = (int)Math.Floor(minutes / AppointmentRules.SlotMinutes) * AppointmentRules.SlotMinutes;
        slot = Math.Clamp(slot, 0, (int)TotalMinutes - AppointmentRules.SlotMinutes);
        var start = column.Day.ToDateTime(new TimeOnly(AppointmentRules.OpenHour, 0)).AddMinutes(slot);

        Device? device = column.Device;
        ServiceType? service = null;
        if (device is not null)
        {
            // Soğuk küvet sütununa tıklanırsa eşli saunaya "Sauna + Soğuk Küvet" randevusu açılır.
            if (device.Type == DeviceType.ColdPlunge)
                device = data.Devices.FirstOrDefault(d => d.PairedDeviceId == device.Id);
            service = Enum.GetValues<ServiceType>().FirstOrDefault(s => device is not null && AppointmentRules.DeviceTypeFor(s) == device.Type);
        }
        OpenAppointmentDialog(null, start, device, service);
    }

    // ================================================================ SEÇİM VE AYRINTI

    private void Select(Appointment? a)
    {
        foreach (var list in blocks.Values)
            foreach (var b in list)
                b.Classes.Set("selected", a is not null && b.Tag == a);
        selected = a;

        updating = true;
        AgendaList.SelectedItem = (AgendaList.ItemsSource as List<AppointmentRow>)?.FirstOrDefault(r => r.Appointment == a);
        updating = false;
        ShowDetail();
    }

    private void OnAgendaSelect(object? sender, SelectionChangedEventArgs e)
    {
        if (updating || AgendaList.SelectedItem is not AppointmentRow row)
            return;
        Select(row.Appointment);
    }

    private void RefreshAgenda()
    {
        var rows = data.Appointments
            .Where(a => a.Day == date && (therapistFilterId is null || a.TherapistId == therapistFilterId))
            .OrderBy(a => a.Start)
            .Select(a => new AppointmentRow(data, a))
            .ToList();

        updating = true;
        AgendaList.ItemsSource = rows;
        AgendaList.SelectedItem = rows.FirstOrDefault(r => r.Appointment == selected);
        updating = false;

        int active = rows.Count(r => !r.IsCancelled);
        int done = rows.Count(r => r.IsCompleted);
        AgendaSummary.Text = $"{Format.ShortDay(date)} · {active} randevu · {done} tamamlandı";
        AgendaEmpty.IsVisible = rows.Count == 0;
        AgendaList.IsVisible = rows.Count > 0;
    }

    private void ShowDetail()
    {
        ActionError.IsVisible = false;
        if (selected is null)
        {
            HintCard.IsVisible = true;
            DetailCard.IsVisible = false;
            return;
        }
        HintCard.IsVisible = false;
        DetailCard.IsVisible = true;

        var a = selected;
        var row = new AppointmentRow(data, a);
        DetailInitials.Text = row.Initials;
        DetailName.Text = row.ClientName;
        DetailServiceIcon.Kind = row.Icon;
        DetailServiceIcon.Foreground = row.ServiceBrush;
        DetailService.Text = $"{row.ServiceText} · {row.MinutesText}";

        DetailStatusText.Text = row.StatusText;
        DetailStatusPill.Classes.Set("warning", row.IsCheckedIn);
        DetailStatusPill.Classes.Set("success", row.IsCompleted);
        DetailStatusPill.Classes.Set("alarm", row.IsNoShow);

        DetailTime.Text = $"{Format.DayAndDate(a.Day)} · {row.TimeText}";
        if (a.CheckedInAt is DateTime arrived)
            DetailTime.Text += $"\n{(a.SelfCheckIn ? "Kiosktan giriş" : "Geldi")} {Format.Time(arrived)}";
        if (a.StartedAt is DateTime started)
            DetailTime.Text += $"\nCihazda başlama {Format.Time(started)}";
        var paired = row.Device?.PairedDeviceId is int pairedId ? data.Devices.FirstOrDefault(d => d.Id == pairedId) : null;
        DetailDevice.Text = paired is null ? row.DeviceName : $"{row.DeviceName} + {paired.Name}";
        DetailTherapist.Text = row.TherapistName;
        DetailEntitlement.Text = EntitlementText(a, row.Client);

        DetailAlarmBox.IsVisible = row.HasStartError;
        DetailAlarmText.Text = row.StartError ?? "";
        DetailWarningBox.IsVisible = row.HasInfoWarnings;
        DetailWarningText.Text = "Sağlık uyarısı: " + row.InfoWarnings;
        DetailNote.Text = row.HasNote ? "Not: " + a.Note : "";
        DetailNote.IsVisible = row.HasNote;

        // Butonlar role ve duruma göre: resepsiyon/yönetici her şeyi, terapist sadece kendi seansını tamamlar.
        bool canBook = Session.CanBook(user.Role);
        bool mine = user.Role != UserRole.Therapist || a.TherapistId == user.Id;
        CheckInButton.IsVisible = canBook && row.IsPlanned;
        CompleteButton.IsVisible = mine && row.IsOpen;
        CompleteButton.IsEnabled = row.CanComplete;
        EditButton.IsVisible = canBook && row.IsOpen;
        NoShowButton.IsVisible = canBook && row.IsOpen && !row.IsStarted;
        CancelAppointmentButton.IsVisible = canBook && row.IsOpen && !row.IsStarted;
        ActionPanel.IsVisible = ActionPanel.Children.Any(c => c.IsVisible);
    }

    /// <summary>Ayrıntıdaki "Hak" satırı: tamamlanmışsa kullanılan hak, açıksa düşülecek hak.</summary>
    private string EntitlementText(Appointment a, Client? client)
    {
        if (client is null)
            return "–";
        if (a.Status == AppointmentStatus.Completed)
        {
            var membership = client.Memberships.FirstOrDefault(m => m.Id == a.UsedMembershipId);
            var package = client.Packages.FirstOrDefault(p => p.Id == a.UsedPackageId);
            if (membership is not null)
                return $"{membership.Name} üyeliğinden kullanıldı";
            if (package is not null)
                return $"{package.Name} paketinden 1 seans düştü";
            return "Kullanıldı";
        }
        if (!AppointmentRules.IsOpen(a))
            return "–";
        return Format.Entitlement(AppointmentRules.ResolveForCompletion(data, client, a));
    }

    // ================================================================ İŞLEMLER

    private void ApplyResult(string? error)
    {
        if (error is not null)
        {
            ActionError.Text = error;
            ActionError.IsVisible = true;
            return;
        }
        StudioStore.Save(data);
        Refresh();
    }

    private void OnCheckIn(object? sender, RoutedEventArgs e)
    {
        if (selected is not null)
            ApplyResult(AppointmentRules.CheckIn(selected, DateTime.Now));
    }

    private void OnNoShow(object? sender, RoutedEventArgs e)
    {
        if (selected is not null)
            ApplyResult(AppointmentRules.MarkNoShow(selected, DateTime.Now));
    }

    private void OnCancel(object? sender, RoutedEventArgs e)
    {
        if (selected is not null)
            ApplyResult(AppointmentRules.Cancel(selected));
    }

    private void OnComplete(object? sender, RoutedEventArgs e)
    {
        if (selected is null)
            return;
        var dialog = new CompleteDialog(data, selected);
        dialog.Closed += done =>
        {
            CloseDialog();
            if (done)
                Refresh();
        };
        OpenDialog(dialog);
    }

    /// <summary>
    /// Randevu formu. Danışanın hakkı yoksa formdaki "Paket sat" düğmesi satış penceresini açar;
    /// satış bitince aynı forma dönülür ve randevu oradan kaydedilir.
    /// </summary>
    private void OpenAppointmentDialog(Appointment? existing, DateTime? start, Device? device, ServiceType? service)
    {
        var dialog = new AppointmentDialog(data, user, existing, start, device, service);
        dialog.SellRequested += (client, svc) =>
        {
            var sale = new SaleDialog(data, client, false, svc);
            sale.Closed += _ =>
            {
                DialogHost.Content = dialog;
                dialog.RefreshChecks();
            };
            DialogHost.Content = sale;
        };
        dialog.Closed += saved =>
        {
            CloseDialog();
            if (saved && dialog.SavedAppointment is Appointment a)
            {
                date = a.Day;
                selected = a;
            }
            Refresh();
        };
        OpenDialog(dialog);
    }

    private void OpenDialog(Control dialog)
    {
        DialogHost.Content = dialog;
        DialogLayer.IsVisible = true;
    }

    private void CloseDialog()
    {
        DialogLayer.IsVisible = false;
        DialogHost.Content = null;
    }

    /// <summary>Kodda oluşturulan kontrolün rengini temaya bağlar (DynamicResource'un koddaki karşılığı).</summary>
    private static T Themed<T>(T control, AvaloniaProperty property, string key) where T : Control
    {
        control.Bind(property, control.GetResourceObservable(key));
        return control;
    }
}
