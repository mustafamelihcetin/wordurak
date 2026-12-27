using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using Wordurak.Core;
using Wordurak.Win32;

namespace Wordurak.Ui;

/// <summary>Pencerenin dışarıdan istediği işler; testte Windows'a dokunmayan karşılıkları verilir.</summary>
internal sealed record Host(Func<bool> IsAutostart, Action<bool> SetAutostart, Action<Corner> MoveTo, Action Apply);

/// <summary>Programın tek olağan penceresi: ilk soru, ayarlar, kelimeler ve seviye ölçümü.</summary>
internal partial class SettingsWindow : Window
{
    private readonly WordBook _book;
    private readonly Session _session;
    private readonly Host _host;
    private SettingsPage? _settings;

    public SettingsWindow(WordBook book, Session session, Host host)
    {
        (_book, _session, _host) = (book, session, host);
        InitializeComponent();
        CloseButton.Click += (_, _) => Close();
        // Yüksekliği WPF'e bırakmıyoruz: SizeToContent özel başlık çubuğuyla birlikte altta boşluk bırakır.
        Root.SizeChanged += (_, _) => FitHeight();

        if (session.LevelAsked)
        {
            ShowTabs();
        }
        else
        {
            // Açılır açılmaz işaretlenir: seçmeden kapatana yeniden sorulmaz, Orta ile başlar.
            session.MarkLevelAsked();
            ShowWelcome();
        }
    }

    /// <summary>Seviye henüz belli değil; yeni kelime getirmek için beklenmeli.</summary>
    public bool IsChoosingLevel => Body.Content is WelcomePage or LevelTestPage;

    public void Refresh() => _settings?.Refresh();

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        // Windows 10 bu isteği tanımaz ve köşeler düz kalır.
        var round = Native.DWMWCP_ROUND;
        Native.DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, Native.DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));
    }

    private void ShowWelcome()
    {
        var page = new WelcomePage(_book);
        page.Chosen += level =>
        {
            _session.Settings = _session.Settings with { Level = level };
            Close();
        };
        page.TestRequested += StartTest;
        Show(page);
    }

    private void ShowTabs(Level? suggested = null)
    {
        _settings = new SettingsPage(_book, _session, _host);
        _settings.TestRequested += StartTest;
        if (suggested is { } level)
            _settings.Suggest(level);

        var words = new WordsPage();
        words.Show(_session.WordsByLearned());

        var tabs = new TabControl
        {
            Items = { new TabItem { Header = "Ayarlar", Content = _settings }, new TabItem { Header = "Kelimelerim", Content = words } },
        };
        tabs.SetResourceReference(StyleProperty, "Tabs");
        Show(tabs);
    }

    private void StartTest()
    {
        _settings = null;
        var page = new LevelTestPage(_book);
        page.Known += _session.SkipAhead;
        page.Skipped += () => ShowTabs();
        page.Completed += answers =>
        {
            var level = LevelCheck.Choose(_book.Words, answers);
            _session.Settings = _session.Settings with { Level = level };
            ShowTabs(suggested: level);
        };
        Show(page);
    }

    private void Show(Control page)
    {
        Body.Content = page;
        FitHeight();
        // Klavye kullanan, sayfa değişince baştan başlasın.
        Dispatcher.BeginInvoke(() => page.MoveFocus(new TraversalRequest(FocusNavigationDirection.First)));
    }

    private void FitHeight()
    {
        Root.Measure(new Size(Width, double.PositiveInfinity));
        Height = Root.DesiredSize.Height;
    }
}
