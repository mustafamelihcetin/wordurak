using System.Windows;
using System.Windows.Threading;
using Wordurak.Core;
using Wordurak.Win32;

namespace Wordurak.Ui;

/// <summary>
/// Parçaları birleştirir: saniyede bir masaüstüne bakar, kararı Core'a sordurur, şeridi ve kartı uygular.
/// Ekran takılması, ölçek ve tema değişimi için ayrı olay dinlenmez; hepsi aynı yoklamada yakalanır.
/// </summary>
internal sealed class Companion : IDisposable
{
    private readonly WordBook _book;
    private readonly Session _session;
    private readonly FullscreenWatch _fullscreen = new(Environment.ProcessId, TimeProvider.System);
    private readonly HoverTracker _hover = new(TimeProvider.System);
    private readonly Speaker _speaker = new();
    private readonly StripWindow _strip = new();
    private readonly CardView _cardView;
    private readonly CardWindow _card;
    private readonly DispatcherTimer _poll = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly DispatcherTimer _hoverPoll = new() { Interval = TimeSpan.FromMilliseconds(50) };
    private readonly Tray _tray;
    private Palette? _palette;
    private SettingsWindow? _window;

    // Köşedeki yer bir kez aranır ve korunur. Her saniye aransaydı şerit, altında beliren her
    // bildirimden kaçıp geri dönerek dikkat çekerdi.
    private (Screen Screen, StripPlace Place, int Bottom)? _clearSpot;

    public Companion(WordBook book, Session session)
    {
        (_book, _session) = (book, session);
        _cardView = new CardView(_speaker.IsAvailable);
        _card = new CardWindow(_cardView);

        _cardView.Guessed += option => ShowOutcome(_session.Guess(option));
        _cardView.Submitted += typed => ShowOutcome(_session.Submit(typed));
        _cardView.GaveUp += () => ShowOutcome(_session.GiveUp());
        _cardView.ExamRequested += StartExam;
        _cardView.TypingRequested += StartTyping;
        _cardView.CloseRequested += CloseCard;
        _cardView.ContinueRequested += () => ContinueInCard(() => _session.MoveOn(touring: true));
        _cardView.ExtendRequested += () => ContinueInCard(_session.Extend);
        _cardView.SettingsRequested += OpenWindow;
        _cardView.SoundRequested += _speaker.Say;
        _card.Abandoned += CloseCard;
        _strip.MouseEnter += (_, _) => _hoverPoll.Start();
        _strip.DragStarted += CloseCard;
        _strip.Dropped += OnDropped;
        _poll.Tick += (_, _) => Poll();
        _hoverPoll.Tick += (_, _) => PollHover();

        _strip.Show(_session.Current);
        _tray = new Tray(OpenWindow, () => _session.HiddenToday, ToggleHidden, () => Application.Current.Shutdown());
    }

    public void Start()
    {
        if (_session.LevelAsked)
            ShowNext();
        Poll();
        _poll.Start();
        if (!_session.LevelAsked)
            OpenWindow();
    }

    public void Dispose()
    {
        _poll.Stop();
        _hoverPoll.Stop();
        CloseCard();
        _tray.Dispose();
    }

    private void Poll()
    {
        _session.RetrySave();
        _fullscreen.Update(Desktop.NotificationState(), Desktop.ForegroundWindow(), Desktop.ReadWindow);
        RefreshPalette();

        var mayShow = !_fullscreen.ShouldHide && !_session.HiddenToday;
        // Seviye seçilirken beklenir: yanıt, hangi kelimeyle başlanacağını değiştirir.
        var isChoosing = _window?.IsChoosingLevel == true;
        if (mayShow && !isChoosing && _session.Advance(Desktop.IdleTime(), InUse()))
            RefreshStrip();
        ShowStrip(mayShow && !(isChoosing && _session.Current is null));
    }

    private void ShowStrip(bool show)
    {
        if (!show)
        {
            CloseCard();
            if (_strip.IsVisible)
                _strip.Hide();
            _clearSpot = null;
            return;
        }

        ArrangeStrip();
        if (!_strip.IsVisible)
            _strip.Show();
    }

    private void ArrangeStrip()
    {
        var screens = Desktop.Screens();
        if (_strip.IsDragging || screens.Count == 0)
            return;
        var (screen, place) = Layout.Resolve(screens, _session.Settings.Place);
        _strip.Arrange(screen, (width, height) => Locate(screen, place, width, height));
    }

    /// <summary>Kullanıcının dokunuşundan sonra: uygun an beklenmez, sıradaki hemen görünür.</summary>
    private void ShowNext()
    {
        _session.MoveOn();
        RefreshStrip();
    }

    private void RefreshStrip()
    {
        _strip.Show(_session.Current);
        _clearSpot = null;
        ArrangeStrip();
    }

    private PixelRect Locate(Screen screen, StripPlace place, int width, int height)
    {
        var strip = Layout.Strip(screen, place, width, height);
        // Elle bırakılan yere karışılmaz.
        if (place.Corner is null)
            return strip;

        if (_clearSpot is not { } spot || spot.Screen != screen || spot.Place != place)
        {
            var clear = Layout.AboveOthers(screen, strip, Desktop.FloatingWindows());
            _clearSpot = spot = (screen, place, clear.Bottom);
        }
        return strip with { Top = spot.Bottom - height, Bottom = spot.Bottom };
    }

    /// <summary>Kart açıkken de sayılır: kutuya yazan kişinin imleci başka yerde olabilir.</summary>
    private bool InUse() => _card.IsVisible || (_strip.IsVisible && Desktop.CursorIsIn(_strip.Bounds));

    /// <summary>İmleç şeride girince başlar, kart kapanıp imleç ayrılınca durur; boşta işlemci harcamaz.</summary>
    private void PollHover()
    {
        var overStrip = _strip.IsVisible && !_strip.IsDragging && Desktop.CursorIsIn(_strip.Bounds);
        var overCard = _card.IsVisible && Desktop.CursorIsIn(Layout.CardWithGap(_card.Bounds, _strip.Bounds));
        _hover.Update(overStrip, overCard);

        if (_hover.IsOpen && !_card.IsVisible)
            OpenCard();
        else if (!_hover.IsOpen && _card.IsVisible)
            CloseCard();

        if (!_hover.IsOpen && !overStrip && !_strip.IsMouseOver)
            _hoverPoll.Stop();
    }

    private void OpenCard()
    {
        ShowQuestion();
        _card.Show();
    }

    private void ShowQuestion()
    {
        if (_session.Current is { } exercise)
            _cardView.Show(exercise, _session.Draft, _session.PendingRetry, _session.IsFirstEver);
        else
            _cardView.ShowRest(_session.Rest);
        ArrangeCard();
    }

    /// <summary>Kart kapanmadan sıradaki soruya geçer.</summary>
    private void ContinueInCard(Action moveOn)
    {
        moveOn();
        RefreshStrip();
        ShowQuestion();
        if (!_card.IsActive)
            return;
        // Klavyeyle gelen kartta kalır: Esc ya da başka pencereye tıklamak kapatır.
        StartTyping();
        // Yazılmayan soru fareyle yanıtlanır; imleç bir kez gelince kart yine imleçle kapanır.
        if (_session.Current?.Kind != ExerciseKind.Type)
            _hover.UnpinWhenPointerReturns();
    }

    private void ArrangeCard()
    {
        var bounds = _strip.Bounds;
        var (x, y) = ((bounds.Left + bounds.Right) / 2, (bounds.Top + bounds.Bottom) / 2);
        if (Desktop.Screens().FirstOrDefault(s => s.Bounds.Contains(x, y)) is { } screen)
            _card.Arrange(screen, (width, height) => Layout.Card(screen, bounds, width, height));
    }

    private void CloseCard()
    {
        _hover.Close();
        if (!_card.IsVisible)
            return;
        if (_session.AwaitsReply)
            _session.KeepDraft(_cardView.Draft);
        else if (_session.IsAnswered)
            ShowNext(); // karttan önce: yanıtlanmış kelime şeritte bir an bile kalmasın
        // Önce odak geri verilir; etkin pencere gizlenirse Windows öne rastgele birini getirir.
        _card.EndTyping();
        _card.Hide();
        _cardView.ResetHeight();
    }

    private void StartTyping()
    {
        if (!_card.BeginTyping())
            return;
        _hover.Pin();
        _cardView.FocusAnswer();
    }

    private void ShowOutcome(Outcome outcome)
    {
        _cardView.ShowOutcome(outcome);
        ArrangeCard();
        if (outcome.IsFinal)
            _hover.UnpinWhenPointerReturns();
        if (_card.IsActive)
            _cardView.FocusAnswer();
    }

    private void StartExam()
    {
        _session.StartExam();
        // Şeritte kelimenin kendisi duruyor; yazması istenirken görünmemeli.
        RefreshStrip();
        ShowQuestion();
    }

    private void OnDropped()
    {
        var bounds = _strip.Bounds;
        var (x, y) = ((bounds.Left + bounds.Right) / 2, (bounds.Top + bounds.Bottom) / 2);
        if (Desktop.Screens().FirstOrDefault(s => s.Bounds.Contains(x, y)) is { } screen)
            _session.Settings = _session.Settings with { Place = Layout.PlaceOf(screen, bounds) };
        _window?.Refresh();
        Poll();
    }

    private void MoveTo(Corner corner)
    {
        var screens = Desktop.Screens();
        if (screens.Count == 0)
            return;
        var screen = Layout.Resolve(screens, _session.Settings.Place).Screen;
        _session.Settings = _session.Settings with { Place = new StripPlace(screen.Name, corner) };
        Poll();
    }

    private void ToggleHidden()
    {
        _session.HiddenToday = !_session.HiddenToday;
        _window?.Refresh();
        Poll();
    }

    private void RefreshPalette()
    {
        var palette = Palette.Current(_session.Settings.Appearance);
        if (palette == _palette)
            return;
        _palette = palette;
        _strip.Apply(palette);
        palette.ApplyTo(_cardView);
        if (_window is not null)
            palette.ApplyTo(_window);
    }

    private void OpenWindow()
    {
        CloseCard();
        if (_window is not null)
        {
            _window.Activate();
            return;
        }

        var host = new Host(() => Autostart.IsEnabled, on => Autostart.IsEnabled = on, MoveTo, Poll);
        _window = new SettingsWindow(_book, _session, host) { Icon = IconArt.Draw(32) };
        _window.Closed += (_, _) =>
        {
            _window = null;
            // İlk açılışta seviye seçilince ilk kelime hemen belirsin.
            if (_session.Current is null)
                ShowNext();
        };
        _palette!.ApplyTo(_window);
        _window.Show();
    }
}
