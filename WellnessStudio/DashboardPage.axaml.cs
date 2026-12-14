using Avalonia.Controls;

namespace WellnessStudio;

/// <summary>
/// Ana sayfa (sadece yönetici). Sayfa açıldığında bir kez hesaplanır; menüden başka sayfaya geçip
/// geri gelince yeniden oluşur, yani hep güncel veriyi gösterir. Sayfa veri değiştirmez, kaydetmez.
/// </summary>
public partial class DashboardPage : UserControl
{
    private readonly StudioData data;

    public DashboardPage() : this(new StudioData(), DateTime.Now)
    {
    }

    public DashboardPage(StudioData data, DateTime now)
    {
        InitializeComponent();
        this.data = data;
        Fill(now);
    }

    private void Fill(DateTime now)
    {
        var today = DateOnly.FromDateTime(now);
        var weeks = DashboardRules.Weekly(data, today);
        var recent = DashboardRules.Sessions(data, today.AddDays(-(DashboardRules.RecentDays - 1)), today);
        FillStats(today, recent);
        FillRevenue(weeks);
        FillServiceMix(recent);
        FillScore(weeks, recent);
        FillOccupancy(today);
        FillAlerts(now);
    }

    // ----- Özet kartlar -----
    private void FillStats(DateOnly today, List<SessionRecord> recent)
    {
        // Bu ay gelir ve geçen ayın aynı dönemiyle karşılaştırma
        var (current, previous) = DashboardRules.MonthToDate(data, today);
        RevenueText.Text = Format.Money(current);
        int? change = DashboardRules.PercentChange(current, previous);
        SetChange(RevenueChange, change,
            change is null ? "Geçen ay bu günlerde satış yok" : "geçen aya göre");
        // Karşılaştırmanın neye göre yapıldığı fareyle üstüne gelince görünür.
        ToolTip.SetTip(RevenueChange, $"Geçen ayın ilk {today.Day} günü: {Format.Money(previous)}");

        // Bugün
        var t = DashboardRules.Today(data, today);
        TodayText.Text = t.Total.ToString();
        TodayDetail.Text = t.NoShow > 0
            ? $"{t.Completed} tamamlandı · {t.Open} bekliyor · {t.NoShow} gelmedi"
            : $"{t.Completed} tamamlandı · {t.Open} bekliyor";

        // Doluluk: bugün ve yarın (verilmiş randevulara göre)
        OccupancyText.Text = $"%{t.OccupancyPercent}";
        OccupancyDetail.Text = $"Yarın %{DashboardRules.StudioOccupancy(data, today.AddDays(1))}";

        // Memnuniyet: son 30 gün ve önceki 30 gün
        int days = DashboardRules.RecentDays;
        var before = DashboardRules.Sessions(data, today.AddDays(-(2 * days - 1)), today.AddDays(-days));
        double? score = DashboardRules.AverageScore(recent);
        double? beforeScore = DashboardRules.AverageScore(before);
        ScoreText.Text = score is null ? "–" : $"{score.Value.ToString("0.0", Format.Turkish)} / 5";
        if (score is null || beforeScore is null)
            SetChange(ScoreChange, null, "Son 30 günde puan yok");
        else
        {
            double diff = Math.Round(score.Value - beforeScore.Value, 1);
            ScoreChange.Text = diff == 0
                ? "Önceki 30 günle aynı"
                : (diff > 0 ? "+" : "−") + Math.Abs(diff).ToString("0.0", Format.Turkish) + " önceki 30 güne göre";
            SetLevel(ScoreChange, diff > 0 ? 1 : diff < 0 ? -1 : 0);
        }

        // Aktif danışan
        ClientsText.Text = $"{DashboardRules.ActiveClients(data, today)} / {data.Clients.Count}";
        int newClients = DashboardRules.NewClientsThisMonth(data, today);
        ClientsDetail.Text = newClients > 0 ? $"30 günde seansı olan · {newClients} yeni" : "Son 30 günde seansı olan";
    }

    // Değişim yazısı: artış yeşil, düşüş kırmızı. Karşılaştırma yoksa sadece açıklama (gri).
    private static void SetChange(TextBlock block, int? percent, string text)
    {
        block.Text = percent is null ? text : $"{Format.Change(percent.Value)} {text}";
        SetLevel(block, percent is null ? 0 : Math.Sign(percent.Value));
    }

    private static void SetLevel(TextBlock block, int sign)
    {
        block.Classes.Set("up", sign > 0);
        block.Classes.Set("down", sign < 0);
    }

    // ----- Haftalık gelir -----
    private void FillRevenue(List<WeekSummary> weeks)
    {
        RevenueChart.Series = DashboardCharts.RevenueSeries(weeks);
        RevenueChart.XAxes = DashboardCharts.WeekAxis(weeks, 1);
        // Pencere daralınca 12 hafta etiketi üst üste biner: grafik 520 pikselden darsa haftalar ikişer yazılır.
        RevenueChart.SizeChanged += (_, e) =>
        {
            bool narrow = e.NewSize.Width < 520;
            if (narrow != (e.PreviousSize.Width < 520) || e.PreviousSize.Width == 0)
                RevenueChart.XAxes = DashboardCharts.WeekAxis(weeks, narrow ? 2 : 1);
        };
        RevenueChart.YAxes = DashboardCharts.MoneyAxis();
        RevenueTotalText.Text = $"Son {weeks.Count} hafta · {Format.Money(weeks.Sum(w => w.Revenue))}";
    }

    // ----- Hizmet dağılımı (son 30 gün) -----
    private void FillServiceMix(List<SessionRecord> sessions)
    {
        var mix = DashboardRules.ServiceMix(sessions);
        MixChart.Series = DashboardCharts.ServiceMixSeries(mix);
        MixList.ItemsSource = mix.Select(kv => new ServiceMixRow(kv.Key, kv.Value, sessions.Count)).ToList();
        MixTotalText.Text = $"{sessions.Count} seans · 30 gün";
    }

    // ----- Haftalık his puanı -----
    private void FillScore(List<WeekSummary> weeks, List<SessionRecord> recent)
    {
        ScoreChart.Series = DashboardCharts.ScoreSeries(weeks);
        ScoreChart.XAxes = DashboardCharts.WeekAxis(weeks, 3);
        ScoreChart.YAxes = ProgressCharts.ValueAxis(1, 5);
        ScoredText.Text = $"Puanlanan seans %{DashboardRules.ScoredPercent(recent)}";
    }

    // ----- Cihaz doluluğu (son 7 gün) -----
    private void FillOccupancy(DateOnly today)
    {
        var list = DashboardRules.WeekOccupancy(data, today);
        int max = list.Count == 0 ? 0 : list.Max(o => o.Percent);
        OccupancyList.ItemsSource = list.Select(o => new DeviceOccupancyRow(o, max)).ToList();
    }

    // ----- Dikkat gerektirenler -----
    private void FillAlerts(DateTime now)
    {
        var alerts = DashboardRules.Alerts(data, now);
        AlertList.ItemsSource = alerts.Select(a => new AlertRow(a)).ToList();
        AllClearPanel.IsVisible = alerts.Count == 0;
        AlertCountPill.IsVisible = alerts.Count > 0;
        AlertCountText.Text = alerts.Count.ToString();
        AlertCountPill.Classes.Set("alarm", alerts.Any(a => a.Level == AlertLevel.Alarm));
        AlertCountPill.Classes.Set("warning", alerts.All(a => a.Level != AlertLevel.Alarm));
    }
}
