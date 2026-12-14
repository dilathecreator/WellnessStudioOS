using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using SkiaSharp;

namespace WellnessStudio;

/// <summary>
/// Ana sayfadaki grafikler (LiveCharts). Hesaplar DashboardRules'ta (testli); burada sadece grafik nesneleri oluşur.
/// Renkler Colors.axaml'dan okunur (ProgressCharts.ResourceColor), böylece açık / koyu temada aynı renkler kullanılır.
/// </summary>
public static class DashboardCharts
{
    /// <summary>Haftalık gelir: sütun grafik. Bu hafta (henüz bitmedi) daha soluk çizilir.</summary>
    public static ISeries[] RevenueSeries(List<WeekSummary> weeks)
    {
        var color = ProgressCharts.ResourceColor("ChartPrimaryColor");
        var past = weeks.Take(weeks.Count - 1).Select(w => (double?)w.Revenue).Append(null).ToArray();
        var current = weeks.Select((w, i) => i == weeks.Count - 1 ? (double?)w.Revenue : null).ToArray();
        return new ISeries[]
        {
            Columns(past, ProgressCharts.VerticalFade(color, 0xFF, 0x55)),
            Columns(current, ProgressCharts.VerticalFade(color, 0x88, 0x22)),
        };
    }

    // İki seri aynı yerde üst üste durur: biri geçmiş haftalar, biri bu hafta (diğer seride o yer boş).
    private static ColumnSeries<double?> Columns(double?[] values, LinearGradientPaint fill)
    {
        return new ColumnSeries<double?>
        {
            Values = values,
            Fill = fill,
            Rx = 6,
            Ry = 6,
            MaxBarWidth = 30,
            IgnoresBarPosition = true,
        };
    }

    /// <summary>Haftalık ortalama his puanı: çizgi grafik.</summary>
    public static ISeries[] ScoreSeries(List<WeekSummary> weeks)
    {
        var color = ProgressCharts.ResourceColor("ChartSecondaryColor");
        return new ISeries[]
        {
            new LineSeries<double?>
            {
                Values = weeks.Select(w => w.AverageScore).ToArray(),
                Stroke = new SolidColorPaint(color, 3),
                GeometryStroke = new SolidColorPaint(color, 3),
                GeometryFill = new SolidColorPaint(color),
                GeometrySize = 7,
                Fill = ProgressCharts.VerticalFade(color, 0x59, 0x00),
                LineSmoothness = 0.65,
            },
        };
    }

    /// <summary>Hizmet dağılımı: halka (doughnut) grafik, her dilim hizmetin rengiyle.</summary>
    public static ISeries[] ServiceMixSeries(Dictionary<ServiceType, int> mix)
    {
        return mix
            .Where(kv => kv.Value > 0)
            .Select(kv => (ISeries)new PieSeries<int>
            {
                Values = new[] { kv.Value },
                Fill = new SolidColorPaint(ProgressCharts.ResourceColor($"Service{kv.Key}Color")),
                MaxRadialColumnWidth = 26,   // halka kalınlığı
                Stroke = null,
            })
            .ToArray();
    }

    /// <summary>
    /// X ekseni: haftanın pazartesisi ("7 Ara"). Dar grafikte her hafta yazılmaz: step = 3 ise her üç haftada bir
    /// (son hafta hep yazılır).
    /// </summary>
    public static Axis[] WeekAxis(List<WeekSummary> weeks, int step)
    {
        var labels = weeks
            .Select((w, i) => (weeks.Count - 1 - i) % step != 0 ? "" : w.WeekStart.ToString("d MMM", Format.Turkish))
            .ToArray();
        return new[]
        {
            new Axis
            {
                Labels = labels,
                MinStep = 1,
                ForceStepToMin = true,
                MinLimit = -0.5,
                MaxLimit = weeks.Count - 0.5,
                LabelsPaint = new SolidColorPaint(ProgressCharts.ResourceColor("ChartLabelColor")),
                TextSize = 11,
            },
        };
    }

    /// <summary>Gelir ekseni: "₺12 B" gibi kısa yazılır.</summary>
    public static Axis[] MoneyAxis()
    {
        var axis = ProgressCharts.ValueAxis(0, null)[0];
        axis.Labeler = value => Format.ShortMoney((decimal)value);
        axis.MinStep = 1000;
        return new[] { axis };
    }
}
