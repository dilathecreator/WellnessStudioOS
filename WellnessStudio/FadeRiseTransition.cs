using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Media;
using Avalonia.Styling;

namespace WellnessStudio;

/// <summary>
/// Sayfa geçişi: eski sayfa hızla söner, yeni sayfa birkaç piksel aşağıdan yükselerek belirir.
/// Avalonia'nın hazır CrossFade'ine "yükselme" hareketi eklenmiş hali. TransitioningContentControl'ün
/// PageTransition özelliğine verilir (MainWindow ve ShellView).
/// </summary>
public sealed class FadeRiseTransition : IPageTransition
{
    /// <summary>Yeni sayfanın belirme süresi.</summary>
    public TimeSpan Duration { get; set; } = TimeSpan.FromMilliseconds(380);

    /// <summary>Yeni sayfa kaç piksel aşağıdan başlasın.</summary>
    public double Offset { get; set; } = 18;

    public async Task Start(Visual? from, Visual? to, bool forward, CancellationToken cancellationToken)
    {
        var tasks = new List<Task>();

        if (from is not null)
        {
            var fadeOut = new Animation
            {
                Duration = TimeSpan.FromMilliseconds(Duration.TotalMilliseconds * 0.5),
                Easing = new CubicEaseIn(),
                FillMode = FillMode.Forward,
                Children =
                {
                    new KeyFrame { Cue = new Cue(0), Setters = { new Setter(Visual.OpacityProperty, 1d) } },
                    new KeyFrame { Cue = new Cue(1), Setters = { new Setter(Visual.OpacityProperty, 0d) } },
                },
            };
            tasks.Add(fadeOut.RunAsync(from, cancellationToken));
        }

        if (to is not null)
        {
            to.IsVisible = true;
            var rise = new Animation
            {
                Duration = Duration,
                Easing = new CubicEaseOut(),
                FillMode = FillMode.Forward,
                Children =
                {
                    new KeyFrame
                    {
                        Cue = new Cue(0),
                        Setters = { new Setter(Visual.OpacityProperty, 0d), new Setter(TranslateTransform.YProperty, Offset) },
                    },
                    new KeyFrame
                    {
                        Cue = new Cue(1),
                        Setters = { new Setter(Visual.OpacityProperty, 1d), new Setter(TranslateTransform.YProperty, 0d) },
                    },
                },
            };
            tasks.Add(rise.RunAsync(to, cancellationToken));
        }

        await Task.WhenAll(tasks);

        if (from is not null && !cancellationToken.IsCancellationRequested)
        {
            from.IsVisible = false;
        }
    }
}
