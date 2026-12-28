using System.Windows;
using System.Windows.Media;

namespace Wordurak.Ui;

/// <summary>Yazının ve çizgilerin keskinliği.</summary>
internal static class Crisp
{
    /// <summary>Bundan küçük ölçekte harfler piksele oturtulmazsa kalınlıkları düzensiz görünür.</summary>
    private const double FineScale = 1.25;

    /// <param name="scale">Ekran ölçeği ile metin boyutunun çarpımı.</param>
    public static void Apply(FrameworkElement root, double scale)
    {
        root.UseLayoutRounding = true;
        // ClearType harf kenarlarına renkli pikseller koyar; koyu zeminde yazı piksel piksel görünür.
        TextOptions.SetTextRenderingMode(root, TextRenderingMode.Grayscale);
        TextOptions.SetTextFormattingMode(root, scale < FineScale ? TextFormattingMode.Display : TextFormattingMode.Ideal);
    }
}
