using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using Wordurak.Core;
using Wordurak.Win32;

namespace Wordurak.Ui;

/// <summary>Pencerenin dışarıdan istediği işler; testte Windows'a dokunmayan karşılıkları verilir.</summary>
/// <param name="HasVoice">Windows'ta ABD İngilizcesi sesi kurulu.</param>
/// <param name="Apply">Değişen ayarı şeride uygular.</param>
/// <param name="Open">Adresi varsayılan programında açar.</param>
/// <param name="ShowInFolder">Dosyayı klasöründe seçili gösterir.</param>
/// <param name="Install">İnmiş sürümü kurar ve programı yeniden açar.</param>
internal sealed record Host(
    IAutostart Autostart, CrashReport Crash, bool HasVoice, Action<Corner> MoveTo, Action Apply, Action<string> Open, Action<string> ShowInFolder,
    Updates Updates, Action Install);

/// <summary>Programın tek olağan penceresi: ilk soru, ayarlar, kelimeler ve seviye ölçümü.</summary>
internal partial class SettingsWindow : Window
{
    private readonly WordBook _book;
    private readonly Session _session;
    private readonly Host _host;
    private const double UnscaledWidth = 440;

    /// <summary>En kısa hâliyle kelime listesi: ekrana sığmıyorsa pencerenin kendisi de kayar.</summary>
    private const double ShortestList = 120;

    private SettingsPage? _settings;
    private WordsPage? _words;
    private double _scale = 1;
    private Rect? _area;

    public SettingsWindow(WordBook book, Session session, Host host)
    {
        (_book, _session, _host) = (book, session, host);
        InitializeComponent();
        CloseButton.Click += (_, _) => Close();
        // Yüksekliği WPF'e bırakmıyoruz: SizeToContent özel başlık çubuğuyla birlikte altta boşluk bırakır.
        Body.SizeChanged += (_, _) => FitHeight();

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

    /// <param name="textScale">Windows'un metin boyutu ayarı.</param>
    /// <param name="area">Pencerenin sığacağı çalışma alanı, WPF birimiyle.</param>
    /// <param name="screenScale">Ekranın ölçeği; %100 için 1.</param>
    public void Fit(double textScale, Rect area, double screenScale = 1)
    {
        _area = area;
        _scale = Math.Min(textScale, area.Width / UnscaledWidth);
        Root.LayoutTransform = new ScaleTransform(_scale, _scale);
        Width = UnscaledWidth * _scale;
        WindowChrome.GetWindowChrome(this).CaptionHeight = 48 * _scale;
        Crisp.Apply(Root, screenScale * _scale);
        FitHeight();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        // Windows 10 bu isteği tanımaz ve köşeler düz kalır.
        var round = Native.DWMWCP_ROUND;
        Native.DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, Native.DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));
    }

    private void ShowWelcome()
    {
        var page = new WelcomePage(_host.Autostart);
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
        _settings = new SettingsPage(_session, _host);
        _settings.TestRequested += StartTest;
        if (suggested is { } level)
            _settings.Suggest(level);

        _words = new WordsPage();
        _words.Show(_session.WordsByLearned(), _session.StatusOf);

        var tabs = new TabControl
        {
            Items = { new TabItem { Header = "Ayarlar", Content = _settings }, new TabItem { Header = "Kelimelerim", Content = _words } },
        };
        tabs.SetResourceReference(StyleProperty, "Tabs");
        Show(tabs);
    }

    private void StartTest()
    {
        (_settings, _words) = (null, null);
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
        var most = _area?.Height ?? double.PositiveInfinity;
        // Kelime listesi ayarlar kadar yer tutar; sekme değişince pencere sıçramaz.
        if (_settings is not null && ((TabControl)Body.Content).SelectedIndex == 0)
        {
            var others = Root.DesiredSize.Height / _scale - _settings.DesiredSize.Height;
            _words!.ListHeight = Math.Max(ShortestList, Math.Min(_settings.DesiredSize.Height, most / _scale - others));
        }
        // Bir birim pay: piksele yuvarlanan içerik kıl payı taşıp boşuna kaydırma çubuğu göstermesin.
        Height = Math.Min(Math.Ceiling(Root.DesiredSize.Height) + 1, most);
        // Açıkken büyüyen pencerenin altı ekranın dışında kalmasın.
        if (IsLoaded && _area is { } area)
            Top = Math.Max(area.Top, Math.Min(Top, area.Bottom - Height));
    }
}
