using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Wordurak.Core;
using Wordurak.Win32;

namespace Wordurak.Ui;

/// <summary>İlk açılıştaki tek soru.</summary>
internal partial class WelcomePage : UserControl
{
    public WelcomePage(IAutostart autostart)
    {
        InitializeComponent();
        // Açık gelir ama kullanıcı bu ekranı geçene kadar Windows'a hiçbir şey yazılmaz.
        AutostartSwitch.IsChecked = AutostartSwitch.IsEnabled = autostart.IsAllowed;
        void SaveAutostart()
        {
            if (autostart.IsAllowed && AutostartSwitch.IsChecked == true != autostart.IsEnabled)
                autostart.IsEnabled = AutostartSwitch.IsChecked == true;
        }

        TestButton.Click += (_, _) =>
        {
            SaveAutostart();
            TestRequested?.Invoke();
        };
        foreach (var level in Enum.GetValues<Level>())
        {
            var examples = new TextBlock { Text = LevelCheck.Examples(level), FontSize = 13 };
            examples.SetResourceReference(TextBlock.ForegroundProperty, nameof(Palette.SecondaryText));
            DockPanel.SetDock(examples, Dock.Right);
            var name = new TextBlock { Text = level.Name(), Margin = new Thickness(0, 0, 12, 0) };

            var button = new Button
            {
                Content = new DockPanel { Children = { examples, name } },
                Height = 48,
                Margin = new Thickness(0, 0, 0, 8),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };
            button.SetResourceReference(StyleProperty, "ReplyButton");
            AutomationProperties.SetName(button, $"{name.Text}: {examples.Text}");
            button.Click += (_, _) =>
            {
                SaveAutostart();
                Chosen?.Invoke(level);
            };
            Levels.Children.Add(button);
        }
    }

    public event Action<Level>? Chosen;
    public event Action? TestRequested;
}
