using Avalonia.Controls;

namespace WellnessStudio;

/// <summary>
/// Geri alınamayan bir işlemden önce kullanıcıya sorar. Varsayılan buton "Vazgeç"tir (Esc ile kapanır);
/// işlem sadece kırmızı butona bilerek basılınca yapılır.
/// </summary>
public partial class ConfirmDialog : UserControl
{
    // true = onaylandı, false = vazgeçildi
    public event Action<bool>? Closed;

    public ConfirmDialog() : this("Emin misiniz?", "", "Sil")
    {
    }

    public ConfirmDialog(string title, string message, string confirmText)
    {
        InitializeComponent();
        TitleText.Text = title;
        MessageText.Text = message;
        ConfirmButton.Content = confirmText;

        ConfirmButton.Click += (_, _) => Closed?.Invoke(true);
        CancelButton.Click += (_, _) => Closed?.Invoke(false);
    }
}
