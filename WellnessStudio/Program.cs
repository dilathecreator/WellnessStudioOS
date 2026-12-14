using Avalonia;
using Avalonia.Media;
using System;
using System.Globalization;

namespace WellnessStudio;

class Program
{
    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    [STAThread]
    public static void Main(string[] args)
    {
        // Tarih, para (₺) ve büyük/küçük harf kuralları Türkçe olsun.
        var turkish = new CultureInfo("tr-TR");
        CultureInfo.DefaultThreadCurrentCulture = turkish;
        CultureInfo.DefaultThreadCurrentUICulture = turkish;

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
#if DEBUG
            .WithDeveloperTools()
#endif
            // Varsayılan yazı tipi: Fonts klasöründeki Jost (ince, sade).
            .With(new FontManagerOptions { DefaultFamilyName = App.BodyFont })
            .LogToTrace();
}
