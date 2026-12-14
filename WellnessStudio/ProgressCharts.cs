using Avalonia;
using Avalonia.Media;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using SkiaSharp;

namespace WellnessStudio;

/// <summary>Bir ayın özeti: kaç seans yapıldı, ortalama his puanı ne (anket yoksa boş).</summary>
public class MonthlyProgress
{
    public DateOnly Month { get; set; }
    public int Sessions { get; set; }
    public double? AverageScore { get; set; }
}

/// <summary>
/// Danışan kartındaki iki grafik (LiveCharts): aylık seans sayısı ve ortalama his puanı.
/// Summarize hesaplamayı yapar (testli); diğer metotlar grafik nesnelerini oluşturur.
/// </summary>
public static class ProgressCharts
{
    /// <summary>Son "months" ayı (bu ay dahil) aylık özetler; seans olmayan ay 0 seans.</summary>
    public static List<MonthlyProgress> Summarize(List<SessionRecord> history, DateOnly today, int months = 6)
    {
        var firstMonth = new DateOnly(today.Year, today.Month, 1).AddMonths(-(months - 1));
        var result = new List<MonthlyProgress>();
        for (int i = 0; i < months; i++)
        {
            var month = firstMonth.AddMonths(i);
            var items = history.Where(h => h.Date.Year == month.Year && h.Date.Month == month.Month).ToList();
            var scores = items.Where(h => h.Score is not null).Select(h => (double)h.Score!.Value).ToList();
            result.Add(new MonthlyProgress
            {
                Month = month,
                Sessions = items.Count,
                AverageScore = scores.Count > 0 ? Math.Round(scores.Average(), 2) : null,
            });
        }
        return result;
    }

    public static ISeries[] SessionSeries(List<MonthlyProgress> data)
    {
        return new ISeries[]
        {
            new ColumnSeries<int>
            {
                Name = "Seans",
                Values = data.Select(d => d.Sessions).ToArray(),
                Fill = VerticalFade(ResourceColor("ChartPrimaryColor"), 0xFF, 0x55),
                Rx = 6,
                Ry = 6,
                MaxBarWidth = 28,
            },
        };
    }

    public static ISeries[] ScoreSeries(List<MonthlyProgress> data)
    {
        var color = ResourceColor("ChartSecondaryColor");
        return new ISeries[]
        {
            new LineSeries<double?>
            {
                Name = "Ortalama his puanı",
                Values = data.Select(d => d.AverageScore).ToArray(),
                Stroke = new SolidColorPaint(color, 3),
                GeometryStroke = new SolidColorPaint(color, 3),
                GeometryFill = new SolidColorPaint(color),
                GeometrySize = 9,
                Fill = VerticalFade(color, 0x59, 0x00),
                LineSmoothness = 0.65,
            },
        };
    }

    /// <summary>X ekseni: ay kısaltmaları (Tem, Ağu, …).</summary>
    public static Axis[] MonthAxis(List<MonthlyProgress> data)
    {
        return new[]
        {
            new Axis
            {
                Labels = data.Select(d => Format.ShortMonth(d.Month)).ToArray(),
                MinStep = 1,
                ForceStepToMin = true,
                MinLimit = -0.5,
                MaxLimit = data.Count - 0.5,
                LabelsPaint = new SolidColorPaint(ResourceColor("ChartLabelColor")),
                TextSize = 12,
            },
        };
    }

    /// <summary>Y ekseni: sayı ekseni, ince ızgara çizgileri.</summary>
    public static Axis[] ValueAxis(double? min, double? max)
    {
        return new[]
        {
            new Axis
            {
                MinLimit = min,
                MaxLimit = max,
                MinStep = 1,
                LabelsPaint = new SolidColorPaint(ResourceColor("ChartLabelColor")),
                SeparatorsPaint = new SolidColorPaint(ResourceColor("ChartGridColor"), 1),
                TextSize = 12,
            },
        };
    }

    /// <summary>Üstte opak, aşağı doğru şeffaflaşan dikey gradyan boya.</summary>
    internal static LinearGradientPaint VerticalFade(SKColor color, byte topAlpha, byte bottomAlpha)
    {
        return new LinearGradientPaint(
            new[] { color.WithAlpha(topAlpha), color.WithAlpha(bottomAlpha) },
            new SKPoint(0.5f, 0), new SKPoint(0.5f, 1));
    }

    /// <summary>
    /// LiveCharts renkleri SkiaSharp rengi (SKColor) olarak ister. Renkleri burada tekrar yazmak yerine
    /// Colors.axaml'daki kaynaklardan okuyoruz. Uygulama çalışmıyorsa (testler) gri kullanılır.
    /// </summary>
    internal static SKColor ResourceColor(string key)
    {
        if (Application.Current?.TryGetResource(key, null, out var value) == true && value is Color c)
            return new SKColor(c.R, c.G, c.B, c.A);
        return new SKColor(0x8E, 0x85, 0x90);
    }
}
