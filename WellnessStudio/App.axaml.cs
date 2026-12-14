using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;

namespace WellnessStudio;

public partial class App : Application
{
    // Yazı tipleri: "avares://" = uygulamanın içine gömülü dosya. "#" sonrası yazı tipi ailesinin adı.
    public const string BodyFont = "avares://WellnessStudio/Fonts#Jost";
    public const string DisplayFont = "avares://WellnessStudio/Fonts#Cormorant Garamond";

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // Açılışta veriyi dosyadan oku (dosya yoksa boş danışan listesiyle oluşturulur).
            StudioData data = StudioStore.LoadOrCreate();
            ApplyTheme(data.Settings.IsDarkTheme);
            desktop.MainWindow = new MainWindow(data);
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>Koyu veya açık temayı uygular. Renkler Colors.axaml'daki Dark/Light sözlüklerinden gelir.</summary>
    public static void ApplyTheme(bool isDark)
    {
        if (Current is not null)
            Current.RequestedThemeVariant = isDark ? ThemeVariant.Dark : ThemeVariant.Light;
    }

    /// <summary>Temayı değiştirir ve seçimi kaydeder (bir sonraki açılışta aynı tema gelir).</summary>
    public static void SetTheme(StudioData data, bool isDark)
    {
        data.Settings.IsDarkTheme = isDark;
        ApplyTheme(isDark);
        StudioStore.Save(data);
    }
}
