using Avalonia.Controls;
using Avalonia.Interactivity;

namespace WellnessStudio;

public partial class Keypad : UserControl
{
    // Basılan tuş: "0"–"9", "back" veya "ok".
    public event Action<string>? KeyPressed;

    public Keypad()
    {
        InitializeComponent();
        // 12 tuşun her birine ayrı ayrı bağlanmak yerine tek dinleyici; hangi tuş olduğu Tag'den anlaşılır.
        Keys.AddHandler(Button.ClickEvent, OnKey);
    }

    /// <summary>
    /// "Devam" tuşu görünsün mü? (PIN 4. hanede kendiliğinden kontrol edilir, devam tuşu gerekmez.)
    /// Gizlemek için IsVisible yerine Opacity kullanılır: görünmez tuşun yeri boş kalsın, "0" kaymasın.
    /// </summary>
    public bool ShowOk
    {
        get => OkButton.IsEnabled;
        set
        {
            OkButton.IsEnabled = value;
            OkButton.Opacity = value ? 1 : 0;
        }
    }

    private void OnKey(object? sender, RoutedEventArgs e)
    {
        if (e.Source is Button { Tag: string key })
            KeyPressed?.Invoke(key);
    }
}
