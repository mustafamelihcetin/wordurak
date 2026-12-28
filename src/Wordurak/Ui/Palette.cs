using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using Wordurak.Core;

namespace Wordurak.Ui;

/// <summary>Bir temanın bütün renkleri. XAML bunlara özellik adıyla, DynamicResource üzerinden ulaşır.</summary>
internal sealed record Palette(
    Color Surface,
    Color Text,
    Color SecondaryText,
    Color Accent,
    Color Button,
    Color ButtonText,
    Color Line,
    Color CardLine,
    double StripSurfaceOpacity,
    double StripTextOpacity)
{
    public static Palette Dark { get; } = new(
        Rgb(0x1C1D1B), Rgb(0xF1F0EB), Rgb(0xA9AAA3), Rgb(0x8FB8A8), Rgb(0x2A2C29), Rgb(0xF1F0EB), Rgb(0x3A3C38), Rgb(0x4A4D47), 0.8, 0.7);

    public static Palette Light { get; } = new(
        Rgb(0xF7F6F2), Rgb(0x1E1F1C), Rgb(0x5F615A), Rgb(0x2F6B57), Rgb(0xE9E8E1), Rgb(0x1E1F1C), Rgb(0xD6D5CD), Rgb(0xB9B8AE), 0.8, 0.7);

    /// <summary>Ayarda seçili görünüm; yüksek karşıtlıkta her zaman sistem renkleri, saydamlık yok.</summary>
    public static Palette Current(Appearance appearance)
    {
        if (SystemParameters.HighContrast)
        {
            return new Palette(
                SystemColors.WindowColor, SystemColors.WindowTextColor, SystemColors.WindowTextColor,
                SystemColors.HotTrackColor, SystemColors.ControlColor, SystemColors.ControlTextColor,
                SystemColors.WindowTextColor, SystemColors.WindowTextColor, 1, 1);
        }

        if (appearance != Appearance.System)
            return appearance == Appearance.Dark ? Dark : Light;

        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("AppsUseLightTheme") is 0 ? Dark : Light;
    }

    public void ApplyTo(FrameworkElement element)
    {
        element.Resources[nameof(Surface)] = Brush(Surface);
        element.Resources[nameof(Text)] = Brush(Text);
        element.Resources[nameof(SecondaryText)] = Brush(SecondaryText);
        element.Resources[nameof(Accent)] = Brush(Accent);
        element.Resources[nameof(Button)] = Brush(Button);
        element.Resources[nameof(ButtonText)] = Brush(ButtonText);
        element.Resources[nameof(Line)] = Brush(Line);
        element.Resources[nameof(CardLine)] = Brush(CardLine);
    }

    public static SolidColorBrush Brush(Color color, double opacity = 1)
    {
        var brush = new SolidColorBrush(color) { Opacity = opacity };
        brush.Freeze();
        return brush;
    }

    private static Color Rgb(int value) => Color.FromRgb((byte)(value >> 16), (byte)(value >> 8), (byte)value);
}
