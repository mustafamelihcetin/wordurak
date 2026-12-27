using System.Windows;
using System.Windows.Controls;
using Wordurak.Core;

namespace Wordurak.Ui;

/// <summary>Ayarlar sekmesi. Her değişiklik anında kaydedilir; "Kaydet" yoktur.</summary>
internal partial class SettingsPage : UserControl
{
    private readonly WordBook _book;
    private readonly Session _session;
    private readonly Host _host;
    private bool _refreshing;

    public SettingsPage(WordBook book, Session session, Host host)
    {
        (_book, _session, _host) = (book, session, host);
        InitializeComponent();
        foreach (var count in Settings.NewWordChoices)
            NewWordsPicker.Items.Add(new ListBoxItem { Content = count.ToString() });
        AboutButton.Content = $"Sürüm {typeof(SettingsPage).Assembly.GetName().Version!.ToString(3)}";
        Refresh();

        OnPick(LevelPicker, index => _session.Settings with { Level = (Level)index });
        OnPick(NewWordsPicker, index => _session.Settings with { NewWordsPerDay = Settings.NewWordChoices[index] });
        OnPick(AppearancePicker, index => _session.Settings with { Appearance = (Appearance)index });
        CornerPicker.SelectionChanged += (_, _) =>
        {
            if (!_refreshing && CornerPicker.SelectedIndex >= 0)
                _host.MoveTo((Corner)CornerPicker.SelectedIndex);
        };
        AutostartSwitch.Click += (_, _) => _host.SetAutostart(AutostartSwitch.IsChecked == true);
        HideButton.Click += (_, _) =>
        {
            _session.HiddenToday = !_session.HiddenToday;
            Refresh();
            _host.Apply();
        };
        AboutButton.Click += (_, _) => AboutText.Visibility = AboutText.Visibility == Visibility.Visible
            ? Visibility.Collapsed
            : Visibility.Visible;
        TestButton.Click += (_, _) => TestRequested?.Invoke();
    }

    public event Action? TestRequested;

    public void Suggest(Level level)
    {
        Suggestion.Text = $"Sana {LevelNames.Of(level)} uygun görünüyor.";
        Suggestion.Visibility = Visibility.Visible;
    }

    /// <summary>Denetimleri kayıttaki değerlere getirir; şerit sürüklenince ve tepsiden gizlenince de çağrılır.</summary>
    public void Refresh()
    {
        _refreshing = true;
        var settings = _session.Settings;
        LevelPicker.SelectedIndex = (int)settings.Level;
        LevelExamples.Text = LevelCheck.Examples(_book.Words, settings.Level);
        NewWordsPicker.SelectedIndex = Settings.NewWordChoices.ToList().IndexOf(settings.NewWordsPerDay);
        AppearancePicker.SelectedIndex = (int)settings.Appearance;
        // Hiç seçilmediyse şerit sağ alttadır; elle sürüklendiyse hiçbir köşe seçili değildir.
        CornerPicker.SelectedIndex = settings.Place is { } place ? (int?)place.Corner ?? -1 : (int)Corner.BottomRight;
        AutostartSwitch.IsChecked = _host.IsAutostart();
        HideButton.Content = _session.HiddenToday ? "Göster" : "Bugün gizle";
        _refreshing = false;
    }

    private void OnPick(ListBox picker, Func<int, Settings> change) => picker.SelectionChanged += (_, _) =>
    {
        if (_refreshing || picker.SelectedIndex < 0)
            return;
        _session.Settings = change(picker.SelectedIndex);
        Refresh();
        _host.Apply();
    };
}
