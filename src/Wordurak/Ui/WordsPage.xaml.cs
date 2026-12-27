using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Wordurak.Core;

namespace Wordurak.Ui;

/// <summary>Kelimelerim: öğrenilenler ve öğrenilmişler. Sayı ve yüzde bilerek yoktur.</summary>
internal partial class WordsPage : UserControl
{
    public WordsPage() => InitializeComponent();

    public void Show(ILookup<bool, Word> byLearned)
    {
        Lists.Children.Clear();
        AddList("Öğreniyorum", byLearned[false]);
        AddList("Öğrendim", byLearned[true]);
        if (Lists.Children.Count == 0)
            Lists.Children.Add(Text("Henüz kelime yok. Köşedeki kelimeye bakınca başlar.", 14, nameof(Palette.SecondaryText)));
    }

    private void AddList(string title, IEnumerable<Word> words)
    {
        if (!words.Any())
            return;
        var heading = Text(title, 13, nameof(Palette.SecondaryText));
        heading.Margin = new Thickness(0, Lists.Children.Count == 0 ? 0 : 24, 0, 4);
        Lists.Children.Add(heading);
        foreach (var word in words)
            Lists.Children.Add(Row(word));
    }

    private static ToggleButton Row(Word word)
    {
        var english = Text(word.Text, 15, nameof(Palette.Text));
        english.FontFamily = new FontFamily("Georgia");
        var turkish = Text(word.Tr, 13, nameof(Palette.SecondaryText));
        turkish.VerticalAlignment = VerticalAlignment.Center;
        turkish.Margin = new Thickness(12, 0, 0, 0);
        turkish.TextAlignment = TextAlignment.Right;
        DockPanel.SetDock(english, Dock.Left);

        var note = Text(word.Note, 13, nameof(Palette.Text));
        note.Margin = new Thickness(0, 4, 0, 4);
        note.Visibility = Visibility.Collapsed;

        var row = new ToggleButton
        {
            Content = new StackPanel { Children = { new DockPanel { Children = { english, turkish } }, note } },
        };
        row.SetResourceReference(StyleProperty, "WordRow");
        AutomationProperties.SetName(row, $"{word.Text}, {word.Tr}");
        AutomationProperties.SetHelpText(row, word.Note);
        row.Checked += (_, _) => note.Visibility = Visibility.Visible;
        row.Unchecked += (_, _) => note.Visibility = Visibility.Collapsed;
        return row;
    }

    private static TextBlock Text(string text, double size, string color)
    {
        var block = new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap };
        block.SetResourceReference(TextBlock.ForegroundProperty, color);
        return block;
    }
}
