using System.Windows;
using System.Windows.Controls;
using Wordurak.Core;
using Wordurak.Win32;

namespace Wordurak.Ui;

/// <summary>Ayarlar sekmesi. Her değişiklik anında kaydedilir; "Kaydet" yoktur.</summary>
internal partial class SettingsPage : UserControl
{
    private readonly Session _session;
    private readonly Host _host;
    private bool _refreshing;

    public SettingsPage(Session session, Host host)
    {
        (_session, _host) = (session, host);
        InitializeComponent();
        foreach (var count in Settings.NewWordChoices)
            NewWordsPicker.Items.Add(new ListBoxItem { Content = count.ToString() });
        AboutButton.Content = $"Hakkında · {Program.Version}";
        Refresh();

        OnPick(LevelPicker, index => _session.Settings with { Level = (Level)index });
        OnPick(NewWordsPicker, index => _session.Settings with { NewWordsPerDay = Settings.NewWordChoices[index] });
        OnPick(AppearancePicker, index => _session.Settings with { Appearance = (Appearance)index });
        CornerPicker.SelectionChanged += (_, _) =>
        {
            if (!_refreshing && CornerPicker.SelectedIndex >= 0)
                _host.MoveTo((Corner)CornerPicker.SelectedIndex);
        };
        OnToggle(AutostartSwitch, isOn => _host.Autostart.IsEnabled = isOn);
        UpdateRows.Visibility = _host.Updates.CanUpdate ? Visibility.Visible : Visibility.Collapsed;
        OnToggle(UpdateSwitch, isOn => _session.Settings = _session.Settings with { AutoUpdate = isOn });
        UpdateButton.Click += (_, _) =>
        {
            if (_host.Updates.State == UpdateState.Ready)
                _host.Install();
            else
                _ = _host.Updates.Check();
        };
        HideButton.Click += (_, _) =>
        {
            _session.HiddenToday = !_session.HiddenToday;
            Refresh();
            _host.Apply();
        };
        AboutButton.Click += (_, _) => About.Visibility = About.Visibility == Visibility.Visible
            ? Visibility.Collapsed
            : Visibility.Visible;
#if STORE
        // Store kopyası ağa bağlanmaz ve kullanıcıyı başka bir kuruluma götürmez.
        ReleasesButton.Visibility = Visibility.Collapsed;
        AboutText.Text = AboutText.Text.Replace("İnternete yalnız yeni sürüm için bağlanır.", "İnternete bağlanmaz.");
#endif
        ReleasesButton.Click += (_, _) => _host.Open(Links.Releases);
        IssuesButton.Click += (_, _) => _host.Open(Links.Issues);
        VoiceButton.Visibility = _host.HasVoice ? Visibility.Collapsed : Visibility.Visible;
        VoiceButton.Click += (_, _) => _host.Open(Links.LanguageSettings);
        ReportButton.Click += (_, _) =>
        {
            // Dosya adrese eklenmez: içine bakıp göndermeye kullanıcı karar verir.
            _host.ShowInFolder(_host.Crash.File);
            _host.Open(Links.Issues);
        };
        DismissButton.Click += (_, _) =>
        {
            _host.Crash.Dismiss();
            CrashNotice.Visibility = Visibility.Collapsed;
        };
        CrashNotice.Visibility = _host.Crash.IsWaiting ? Visibility.Visible : Visibility.Collapsed;
        TestButton.Click += (_, _) => TestRequested?.Invoke();
    }

    public event Action? TestRequested;

    public void Suggest(Level level)
    {
        Suggestion.Text = $"Seviyen {level.Name()} oldu. İstersen değiştir.";
        Suggestion.Visibility = Visibility.Visible;
        LiveRegion.Announce(Suggestion);
    }

    /// <summary>Denetimleri kayıttaki değerlere getirir; şerit sürüklenince ve tepsiden gizlenince de çağrılır.</summary>
    public void Refresh()
    {
        _refreshing = true;
        var settings = _session.Settings;
        LevelPicker.SelectedIndex = (int)settings.Level;
        LevelExamples.Text = LevelCheck.Examples(settings.Level);
        NewWordsPicker.SelectedIndex = Settings.NewWordChoices.ToList().IndexOf(settings.NewWordsPerDay);
        AppearancePicker.SelectedIndex = (int)settings.Appearance;
        // Hiç seçilmediyse şerit sağ alttadır; elle sürüklendiyse hiçbir köşe seçili değildir.
        CornerPicker.SelectedIndex = settings.Place is { } place ? (int?)place.Corner ?? -1 : (int)Corner.BottomRight;
        AutostartSwitch.IsChecked = _host.Autostart.IsEnabled;
        SaveNotice.Visibility = _session.CannotSave ? Visibility.Visible : Visibility.Collapsed;
        UpdateSwitch.IsChecked = settings.AutoUpdate;
        ShowUpdate(settings.AutoUpdate);
        HideButton.Content = _session.HiddenToday ? "Göster" : "Bugün gizle";
        _refreshing = false;
    }

    /// <summary>Click değil: Ekran Okuyucusu anahtarı değiştirince Click gelmez.</summary>
    private void OnToggle(CheckBox toggle, Action<bool> save)
    {
        toggle.Checked += (_, _) => Save(true);
        toggle.Unchecked += (_, _) => Save(false);

        void Save(bool isOn)
        {
            if (_refreshing)
                return;
            save(isOn);
            Refresh();
        }
    }

    private void ShowUpdate(bool isAutomatic)
    {
        var updates = _host.Updates;
        var status = updates.State switch
        {
            UpdateState.Checking => "Denetleniyor…",
            UpdateState.Downloading => $"{updates.Version} indiriliyor…",
            UpdateState.UpToDate => "Program güncel.",
            UpdateState.Ready when isAutomatic => $"{updates.Version} hazır. Sen yokken kurulur.",
            UpdateState.Ready => $"{updates.Version} hazır.",
            UpdateState.Failed => "Olmadı. Bağlantına bakıp yeniden dene.",
            _ => $"Sürüm {Program.Version}",
        };
        UpdateButton.Content = updates.State == UpdateState.Ready ? "Şimdi kur" : "Denetle";
        UpdateButton.IsEnabled = !updates.IsBusy;
        if (UpdateStatus.Text == status)
            return;
        UpdateStatus.Text = status;
        LiveRegion.Announce(UpdateStatus);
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
