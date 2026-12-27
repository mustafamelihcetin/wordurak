using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Wordurak.Core;

namespace Wordurak.Ui;

/// <summary>İlk açılıştaki tek soru.</summary>
internal partial class WelcomePage : UserControl
{
    public WelcomePage(WordBook book)
    {
        InitializeComponent();
        TestButton.Click += (_, _) => TestRequested?.Invoke();
        foreach (var level in Enum.GetValues<Level>())
        {
            var examples = new TextBlock { Text = LevelCheck.Examples(book.Words, level), FontSize = 13 };
            examples.SetResourceReference(TextBlock.ForegroundProperty, nameof(Palette.SecondaryText));
            DockPanel.SetDock(examples, Dock.Right);
            var name = new TextBlock { Text = LevelNames.Of(level), Margin = new Thickness(0, 0, 12, 0) };

            var button = new Button
            {
                Content = new DockPanel { Children = { examples, name } },
                Height = 48,
                Margin = new Thickness(0, 0, 0, 8),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };
            button.SetResourceReference(StyleProperty, "ReplyButton");
            AutomationProperties.SetName(button, $"{name.Text}: {examples.Text}");
            button.Click += (_, _) => Chosen?.Invoke(level);
            Levels.Children.Add(button);
        }
    }

    public event Action<Level>? Chosen;
    public event Action? TestRequested;
}
