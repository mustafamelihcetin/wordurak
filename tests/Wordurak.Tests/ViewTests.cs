using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Wordurak.Core;
using Wordurak.Ui;
using Wordurak.Win32;

namespace Wordurak.Tests;

/// <summary>
/// Görünümler pencere açılmadan ölçülür. WORDURAK_RENDER_DIR verilirse gözle bakmak için
/// PNG'ler ve uygulama simgesi (wordurak.ico) o klasöre yazılır.
/// </summary>
public sealed class ViewTests : IDisposable
{
    private static readonly string? RenderFolder = Environment.GetEnvironmentVariable("WORDURAK_RENDER_DIR");
    private static readonly WordBook Book = TestBook.Create();

    /// <summary>Yalnız "her kelime" diyen testler için gerçek liste.</summary>
    private static readonly WordBook RealBook = WordBook.Load();
    private static readonly (string Name, Palette Palette)[] Themes = [("koyu", Palette.Dark), ("acik", Palette.Light)];

    private readonly string _folder = Directory.CreateTempSubdirectory("wordurak-test-").FullName;
    private readonly TestClock _clock = new();
    private readonly Progress _progress = new() { LevelAsked = true };
    private readonly Session _session;
    private readonly List<Corner> _corners = [];
    private readonly List<string> _opened = [];
    private readonly string _runKey = $@"Software\WordurakTest-{Guid.NewGuid():N}";
    private readonly Autostart _autostart;
    private readonly CrashReport _crash;
    private bool _hasVoice = true;

    public ViewTests()
    {
        _session = new Session(Book, _progress, new ProgressStore(_folder, _clock).Save, _clock);
        _autostart = new Autostart(_runKey, @"C:\Wordurak.exe", mayWrite: true);
        _crash = new CrashReport(_folder);
    }

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
        Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(_runKey, throwOnMissingSubKey: false);
    }

    // --- Kart ---

    /// <summary>Soruyu oturumla birlikte kurar; yanıtlar gerçek sonuçları gösterir.</summary>
    private CardView Card(string word, int step, Palette? palette = null)
    {
        _progress.Words.Clear();
        _progress.Words[word] = new WordProgress { Step = step, Due = _clock.Now.AddMinutes(-1) };
        _progress.CurrentWord = null;
        _progress.PracticedCount = 0;
        _session.MoveOn();
        var card = new CardView(canSpeak: true);
        (palette ?? Palette.Dark).ApplyTo(card);
        card.Guessed += option => card.ShowOutcome(_session.Guess(option));
        card.Submitted += typed => card.ShowOutcome(_session.Submit(typed));
        card.GaveUp += () => card.ShowOutcome(_session.GiveUp());
        card.Show(_session.Current!, _session.Draft, _session.PendingRetry);
        return card;
    }

    [Fact]
    public void Soru_yaniti_ele_vermez_ve_ses_yanittan_sonra_gorunur() => Sta.Run(() =>
    {
        var card = new CardView(canSpeak: true);
        foreach (var word in RealBook.Words)
        {
            for (var step = 2; step <= 7; step++)
            {
                var exercise = new Exercise(word, step);
                card.Show(exercise, "", null);
                var visible = string.Join("\n", Texts(card));
                Assert.DoesNotMatch($@"(?i)(?<![a-z]){exercise.Answer}(?![a-z])", visible);
                Assert.DoesNotContain(word.Note, visible);
                Assert.Equal(Visibility.Collapsed, card.SoundButton.Visibility);

                card.ShowOutcome(new Outcome(true, "Doğru.", [], ShowNote: true));
                Assert.Equal(Visibility.Visible, card.SoundButton.Visibility);
                Assert.Contains(word.Note, Texts(card));
            }
        }
    });

    [Fact]
    public void Tahminde_ses_bastan_gorunur_ses_yoksa_dugmesi_hic_gorunmez() => Sta.Run(() =>
    {
        Assert.Equal(Visibility.Visible, Card("discuss", 1).SoundButton.Visibility);
        var silent = new CardView(canSpeak: false);
        silent.Show(new Exercise(Book.Words[0], 1), "", null);
        Assert.Equal(Visibility.Collapsed, silent.SoundButton.Visibility);
        silent.ShowOutcome(new Outcome(true, "", [], true));
        Assert.Equal(Visibility.Collapsed, silent.SoundButton.Visibility);
    });

    [Fact]
    public void Harf_taslari_dizilir_geri_alinir_ve_dolunca_denetlenir() => Sta.Run(() =>
    {
        var card = Card("discuss", 2);
        PlaceLetters(card, "disc");
        Assert.Equal("disc", card.Draft);
        Click((Button)card.Slots.Children[1]);
        Assert.Equal("dsc", card.Draft);
        Click((Button)card.Slots.Children[5]); // boş yuva
        Assert.Equal("dsc", card.Draft);
        Assert.True(_session.AwaitsReply);

        PlaceLetters(card, "ssui");
        Assert.Equal("Sırası karışmış.", card.LettersMessage.Text);
        Assert.Equal(3 - 1, _session.Current!.Step);

        // Aynı harften iki tane olunca hangisinin konduğu önemsizdir.
        while (card.Draft.Length > 1)
            Click((Button)card.Slots.Children[1]);
        Assert.Equal("", card.LettersMessage.Text); // yerine taşlar geri geldi
        PlaceLetters(card, "iscuss");
        Assert.Equal("Oldu.", card.Message.Text);
        Assert.Equal(2, _progress.Words["discuss"].Step);
    });

    /// <summary>Düğmeye olay göndermek, üstünü örten görünmez bir ögeyi fark etmez; gerçek tıklama fark eder.</summary>
    [Fact]
    public void Gorunen_her_dugme_gercekten_tiklanir() => Sta.Run(() =>
    {
        void Check(FrameworkElement root)
        {
            Layout(root);
            var buttons = Descendants(root).OfType<ButtonBase>().Where(b => IsShown(b, root) && b.IsHitTestVisible).ToList();
            Assert.NotEmpty(buttons);
            foreach (var button in buttons)
            {
                var center = button.TranslatePoint(new Point(button.ActualWidth / 2, button.ActualHeight / 2), root);
                // InputHitTest penceresiz ögede hep boş döner; onun atladıkları burada elle atlanır.
                DependencyObject? hit = null;
                VisualTreeHelper.HitTest(root,
                    item => item is UIElement { IsHitTestVisible: false } or UIElement { Visibility: not Visibility.Visible }
                        ? HitTestFilterBehavior.ContinueSkipSelfAndChildren
                        : HitTestFilterBehavior.Continue,
                    result => { hit = result.VisualHit; return HitTestResultBehavior.Stop; },
                    new PointHitTestParameters(center));
                var top = hit;
                while (hit is not null && hit != button)
                    hit = VisualTreeHelper.GetParent(hit);
                Assert.True(hit == button, $"{button.Name} {button.Content}: {center} noktasında {top} var, kök {root.RenderSize}");
            }
        }

        for (var step = 1; step <= 7; step++)
        {
            var card = Card("discuss", step);
            Check(card);
            if (step == 2)
            {
                PlaceLetters(card, "disc");
                Check(card);
                PlaceLetters(card, "ssu");
                Check(card);
            }
            card.ShowOutcome(_session.AwaitsReply && _session.Current!.Kind == ExerciseKind.Guess ? _session.Guess(null) : _session.GiveUp());
            Check(card);
        }
        _feed.CanUpdate = true;
        Check(Window().Root);
        _progress.LevelAsked = false;
        Check(Window().Root);
    });

    [Fact]
    public void Harfler_klavyeyle_de_dizilir() => Sta.Run(() =>
    {
        var card = Card("discuss", 2);
        using var source = new HwndSource(new HwndSourceParameters("test") { WindowStyle = 0, Width = 1, Height = 1 });
        void Type(string text) => card.RaiseEvent(new TextCompositionEventArgs(
            Keyboard.PrimaryDevice, new TextComposition(InputManager.Current, card, text)) { RoutedEvent = TextCompositionManager.PreviewTextInputEvent });
        void Press(Key key) => card.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });

        Type("d");
        Assert.Equal("", card.Draft); // kart etkin değilken tuşlar başkasınındır
        card.TakesKeys = true;
        Type("D");
        Type("ı"); // Türkçe klavye
        Type("x"); // kelimede yok
        Type(" ");
        Type("s");
        Assert.Equal("dis", card.Draft);
        Press(Key.Back);
        Assert.Equal("di", card.Draft);
        foreach (var letter in "scuss")
            Type(letter.ToString());
        Assert.Equal("Doğru.", card.Message.Text);
        Type("d");
        Press(Key.Back);
        Assert.Equal("Doğru.", card.Message.Text);
    });

    [Fact]
    public void Harfe_ya_da_yuvaya_tiklamak_klavyeyi_ister() => Sta.Run(() =>
    {
        var card = Card("discuss", 2);
        var asked = 0;
        card.TypingRequested += () => asked++;
        card.Letters.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.PreviewMouseLeftButtonDownEvent });
        Assert.Equal(1, asked);
        Assert.Contains("klavye", card.LettersHint.Text);
    });

    [Fact]
    public void Yarim_yanit_ve_isaretler_kart_yeniden_acilinca_durur() => Sta.Run(() =>
    {
        var card = Card("discuss", 3);
        card.AnswerBox.Text = "discus";
        Click(card.CheckButton);
        card.AnswerBox.Text = "discu";
        _session.KeepDraft(card.Draft);

        var reopened = new CardView(true);
        reopened.Show(_session.Current!, _session.Draft, _session.PendingRetry);
        Assert.Equal(("discu", "Bir harf eksik."), (reopened.AnswerBox.Text, reopened.Message.Text));
        Assert.Equal(Visibility.Visible, reopened.MarkedTry.Visibility);
    });

    [Fact]
    public void Kartta_yalniz_yazi_kutusu_odak_alabilir() => Sta.Run(() =>
    {
        foreach (var step in new[] { 1, 2, 3 })
        {
            var card = Card("discuss", step);
            var focusable = Descendants(card).OfType<Control>()
                .Where(c => c.Focusable && c != card.AnswerBox).ToList();
            Assert.Empty(focusable);
            card.ShowOutcome(step == 1 ? _session.Guess(null) : _session.GiveUp());
            Assert.False(card.EnoughButton.Focusable || card.ContinueButton.Focusable || card.ExtendButton.Focusable);
        }
    });

    [Fact]
    public void Sirada_soru_varsa_Yeter_ve_Devam_yoksa_Tamam_ve_bitti_yazisi_cikar() => Sta.Run(() =>
    {
        var card = Card("discuss", 1);
        card.ShowOutcome(_session.Guess(null));
        Assert.Equal(("Yeter", Visibility.Visible, Visibility.Collapsed),
            (card.EnoughButton.Content, card.ContinueButton.Visibility, card.ExtendButton.Visibility));
        Assert.Equal("Sırada harflerinden kurmak var.", card.WhatNext.Text);
        var continued = false;
        card.ContinueRequested += () => continued = true;
        Click(card.ContinueButton);
        Assert.True(continued);

        card.ShowOutcome(new Outcome(true, "Doğru.", [], false, "Yarın yeniden sorarım.", new Rest("Bugünlük bitti.", "Yarın: discuss.", false, true)));
        Assert.Equal(("Tamam", Visibility.Collapsed, Visibility.Visible),
            (card.EnoughButton.Content, card.ContinueButton.Visibility, card.ExtendButton.Visibility));
        Assert.Equal("Bugünlük bitti. Yarın: discuss.", card.RestText.Text);

        card.Show(new Exercise(Book.Words[1], 2), "", null);
        Assert.Equal(("", "", Visibility.Collapsed), (card.WhatNext.Text, card.RestText.Text, card.DoneFooter.Visibility));
    });

    [Fact]
    public void Yontem_yalniz_ilk_kartta_anlatilir() => Sta.Run(() =>
    {
        var card = new CardView(true);
        card.Show(new Exercise(Book.Words[0], 1), "", null, notice: _session.Notice);
        Assert.Equal("Bu kelimeyi birkaç gün boyunca farklı yollardan soracağım.", card.Note.Text);
        card.Show(new Exercise(Book.Words[1], 1), "", null);
        Assert.Equal("", card.Note.Text);
    });

    [Fact]
    public void Serit_soru_yokken_noktadir() => Sta.Run(() =>
    {
        var strip = new StripWindow();
        strip.Show(new Exercise(Book.Words[0], 1));
        strip.Show(null);
        var shown = Descendants((DependencyObject)strip.Content).OfType<FrameworkElement>()
            .Where(e => e is TextBlock or System.Windows.Shapes.Ellipse && e.Visibility == Visibility.Visible && e.IsMeasureValid).ToList();
        Assert.Contains(shown, e => e is System.Windows.Shapes.Ellipse { Width: 8, Height: 8 });
        Assert.DoesNotContain(shown, e => e is TextBlock && e.Visibility == Visibility.Visible);
    });

    [Fact]
    public void Klavye_odagi_her_soruda_gorunen_bir_yerdedir() => Sta.Run(() =>
    {
        // Görünmeyen ögeye odak verilemez; o zaman Esc karta değil hiçbir yere gitmez.
        for (var step = 1; step <= 7; step++)
        {
            var card = Card("discuss", step);
            Assert.Equal(step switch { 1 => card.OptionList.Children[0], 2 => card.Tiles.Children[0], _ => card.AnswerBox }, card.FocusTarget);
            card.ShowOutcome(step == 1 ? _session.Guess(null) : _session.GiveUp());
            Assert.Equal(card.ContinueButton, card.FocusTarget);
        }

        // Harflerin hepsi yanlış dizilince taş kalmaz.
        var letters = Card("discuss", 2);
        PlaceLetters(letters, "discssu");
        Assert.Equal(letters.Slots.Children[0], letters.FocusTarget);

        var rest = new CardView(true);
        rest.ShowRest(new Rest("Bugünlük bitti.", "", CanContinue: false, CanExtend: true));
        Assert.Equal(rest.ExtendButton, rest.FocusTarget);
        rest.ShowRest(new Rest("Bugünlük bitti.", "", CanContinue: false, CanExtend: false));
        Assert.Equal(rest, rest.FocusTarget);
    });

    [Fact]
    public void Soruyu_ac_denince_her_secenek_harf_ve_dugme_klavyeyle_gezilir() => Sta.Run(() =>
    {
        foreach (var step in new[] { 1, 2, 3 })
        {
            var card = Card("discuss", step);
            card.TakesKeys = true;
            Layout(card);
            void Check()
            {
                Layout(card);
                var visible = Descendants(card).OfType<Button>().Where(b => IsShown(b, card)).ToList();
                Assert.NotEmpty(visible);
                Assert.All(visible, b => Assert.True(b.Focusable && b.IsTabStop || card.Slots.Children.Contains(b) && b.Content is null, $"{step} {b.Name} {b.Content}"));
                Assert.All(visible, b => Assert.True(b.Content is string { Length: > 1 } || AutomationProperties.GetName(b) != ""
                    || card.Letters.IsAncestorOf(b), b.Name));
            }
            Check();
            card.ShowOutcome(step == 1 ? _session.Guess(null) : _session.GiveUp());
            Check();
            // Kart açıkken gelen yeni sorunun düğmeleri de.
            card.Show(new Exercise(Book.Words[1], step), "", null);
            Check();
            card.TakesKeys = false;
            Assert.All(Descendants(card).OfType<Button>(), b => Assert.False(b.Focusable));
        }
    });

    [Fact]
    public void Yeni_gelen_dugmeye_art_arda_ya_da_basili_tutulan_tus_basmaz() => Sta.Run(() =>
    {
        using var source = new HwndSource(new HwndSourceParameters("test") { WindowStyle = 0 });
        var card = Card("discuss", 1);
        var option = (Button)card.OptionList.Children[0];
        bool Swallows(Key key)
        {
            var press = new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
            option.RaiseEvent(press);
            return press.Handled;
        }

        Layout(card);
        card.Show(_session.Current!, "", null);
        Layout(card);
        option = (Button)card.OptionList.Children[0];
        Assert.True(Swallows(Key.Enter));
        Assert.True(Swallows(Key.Space));
        Assert.False(Swallows(Key.Tab));
        Thread.Sleep(550);
        Assert.False(Swallows(Key.Enter));
        Assert.False(Swallows(Key.Space));

        var closed = false;
        card.CloseRequested += () => closed = true;
        Assert.True(Swallows(Key.Escape));
        Assert.True(closed);
    });

    [Fact]
    public void Yesil_ileti_yalniz_dogru_yanitta() => Sta.Run(() =>
    {
        Color MessageColor(CardView card) => ((SolidColorBrush)card.Message.Foreground).Color;
        var (accent, text) = (Palette.Dark.Accent, Palette.Dark.Text);

        var card = Card("discuss", 1);
        Assert.Equal(text, MessageColor(card));
        card.ShowOutcome(_session.Guess("merak etmek"));
        Assert.Equal(text, MessageColor(card));

        card = Card("discuss", 3);
        card.ShowOutcome(_session.Submit("discus"));
        Assert.Equal(text, MessageColor(card));
        card.ShowOutcome(_session.Submit("discuss"));
        Assert.Equal(accent, MessageColor(card));
        card.Show(new Exercise(Book.Words[1], 1), "", null);
        Assert.Equal(text, MessageColor(card));
    });

    [Fact]
    public void Uyari_gelince_kutu_ve_harfler_yerinden_oynamaz() => Sta.Run(() =>
    {
        double Top(CardView card, FrameworkElement element)
        {
            Layout(card);
            return element.TransformToAncestor(card).Transform(new Point()).Y;
        }

        foreach (var (word, step, wrong) in new[] { ("discuss", 3, "discus"), ("suppose", 3, "guess"), ("appreciate", 6, "apreciate") })
        {
            var card = Card(word, step);
            var (box, height) = (Top(card, card.AnswerBox), Height(card));
            card.ShowOutcome(_session.Submit(wrong));
            Assert.Equal((box, height), (Top(card, card.AnswerBox), Height(card)));
        }

        var letters = Card("responsibility", 2);
        var (slots, before) = (Top(letters, letters.Slots), Height(letters));
        PlaceLetters(letters, "responsbiility");
        Assert.NotEqual("", letters.LettersMessage.Text);
        Assert.Equal((slots, before), (Top(letters, letters.Slots), Height(letters)));
    });

    [Fact]
    public void Kart_sigmazsa_kaydirilir_dugmeler_gorunur_kalir() => Sta.Run(() =>
    {
        // 1366x768, %150 ve metin boyutu %200: şeridin üstünde karta 190 birim kalır.
        const double room = 190;
        for (var step = 1; step <= 7; step++)
        {
            var card = Card("responsibility", step);
            card.LimitHeight(room);
            foreach (var isDone in new[] { false, true })
            {
                if (isDone)
                    card.ShowOutcome(step == 1 ? _session.Guess(null) : _session.GiveUp());
                Assert.True(Height(card) <= room, $"{step}: {card.ActualHeight}");
                var content = ((FrameworkElement)card.Scroller.Content).DesiredSize.Height;
                Assert.True(card.Scroller.ViewportHeight + card.Scroller.ScrollableHeight >= content - 0.5);
                Assert.True(!isDone && _session.Current!.Kind == ExerciseKind.Type || card.Scroller.ScrollableHeight > 0);
                var button = Descendants(card).OfType<Button>().Last(b => IsShown(b, card) && !card.Scroller.IsAncestorOf(b));
                Assert.True(button.TransformToAncestor(card).Transform(new Point(0, button.ActualHeight)).Y <= room);
            }
        }
    });

    [Fact]
    public void Ekran_okuyucuya_sonuc_ve_test_sorusu_soylenir() => Sta.Run(() =>
    {
        // Olay süreç genelindedir; başka testlerin ögeleri karışmasın diye ögeye bakılır.
        var said = new List<UIElement>();
        void Listen(UIElement element) => said.Add(element);
        LiveRegion.Announced += Listen;
        try
        {
            var card = Card("discuss", 3);
            card.ShowOutcome(_session.Submit("discus"));
            card.ShowOutcome(_session.Submit("discuss"));
            Assert.Equal(2, said.Count(e => e == card.Message));
            card = Card("discuss", 2);
            PlaceLetters(card, "discssu");
            Assert.Single(said, e => e == card.LettersMessage);
            card = Card("discuss", 1);
            card.ShowOutcome(_session.Guess(null));
            Assert.Single(said, e => e == card.Meaning);

            var test = new LevelTestPage(Book);
            Click(test.UnknownButton);
            Assert.Single(said, e => e == test.WordText);
        }
        finally
        {
            LiveRegion.Announced -= Listen;
        }
    });

    [Fact]
    public void Kart_soru_ile_sonuc_arasinda_kisalmaz() => Sta.Run(() =>
    {
        for (var step = 1; step <= 7; step++)
        {
            foreach (var word in new[] { "discuss", "responsibility", "unless" })
            {
                var card = Card(word, step);
                var before = Height(card);
                card.ShowOutcome(_session.Current!.Kind == ExerciseKind.Guess ? _session.Guess(null) : _session.GiveUp());
                Assert.True(Height(card) >= before);
            }
        }
    });

    [Fact]
    public void Hicbir_kelime_karttan_tasmaz() => Sta.Run(() =>
    {
        var card = new CardView(true);
        foreach (var word in RealBook.Words)
        {
            for (var step = 1; step <= 7; step++)
            {
                var exercise = new Exercise(word, step);
                card.Show(exercise, "", null);
                AssertFits(card, 304, 360);
                card.ShowOutcome(new Outcome(true, $"Doğrusu “{exercise.Answer}”.", [], true, "Öğrendin. Üç ay sonra son kez sorarım.",
                    new Rest("Bugünlük bitti.", "Yarın: responsibility, appreciate, acknowledge, recommendation…", false, true)));
                AssertFits(card, 304, 400);
                card.ResetHeight();
            }
        }
    });

    // --- Ayarlar penceresi ---

    private readonly TestFeed _feed = new();

    private SettingsWindow Window(Palette? palette = null)
    {
        var window = new SettingsWindow(Book, _session, new Host(_autostart, _crash, _hasVoice, _corners.Add, () => { }, _opened.Add, file => _opened.Add("klasör: " + file),
            new Updates(_feed, () => _session.Settings.AutoUpdate, _clock), () => _opened.Add("kur")));
        (palette ?? Palette.Dark).ApplyTo(window);
        Layout(window.Root);
        return window;
    }

    [Fact]
    public void Ayar_degisince_aninda_kaydedilir_ve_yeniden_acilinca_durur() => Sta.Run(() =>
    {
        var page = Find<SettingsPage>(Window());
        Assert.Equal((1, 2, 0, 3, false), (page.LevelPicker.SelectedIndex, page.NewWordsPicker.SelectedIndex,
            page.AppearancePicker.SelectedIndex, page.CornerPicker.SelectedIndex, page.AutostartSwitch.IsChecked));

        page.LevelPicker.SelectedIndex = 2;
        page.NewWordsPicker.SelectedIndex = 3;
        page.AppearancePicker.SelectedIndex = 1;
        page.CornerPicker.SelectedIndex = 0;
        Assert.Equal([Corner.TopLeft], _corners);
        Assert.Equal(LevelCheck.Examples(Level.Hard), page.LevelExamples.Text);

        var saved = new ProgressStore(_folder, _clock).Load().Settings;
        Assert.Equal(new Settings { Level = Level.Hard, NewWordsPerDay = 5, Appearance = Appearance.Light }, saved);

        var reopened = Find<SettingsPage>(Window());
        Assert.Equal((2, 3, 1), (reopened.LevelPicker.SelectedIndex, reopened.NewWordsPicker.SelectedIndex, reopened.AppearancePicker.SelectedIndex));
    });

    [Fact]
    public void Elle_suruklenen_serit_icin_hicbir_kose_secili_gorunmez() => Sta.Run(() =>
    {
        _session.Settings = _session.Settings with { Place = new StripPlace("A", null, 100, 100) };
        Assert.Equal(-1, Find<SettingsPage>(Window()).CornerPicker.SelectedIndex);
        Assert.Empty(_corners);
    });

    [Fact]
    public void Ilk_acilista_tek_soru_sorulur_secince_kapanir_ve_bir_daha_sorulmaz() => Sta.Run(() =>
    {
        _progress.LevelAsked = false;
        var window = Window();
        Assert.True(window.IsChoosingLevel);
        Assert.True(_session.LevelAsked);
        var closed = false;
        window.Closed += (_, _) => closed = true;

        Click(Find<WelcomePage>(window).Levels.Children.OfType<Button>().First());
        Assert.True(closed);
        Assert.Equal(Level.Easy, _session.Settings.Level);
        Assert.False(Window().IsChoosingLevel);
    });

    [Fact]
    public void Testle_bul_20_soru_sorar_seviyeyi_secer_ve_soyler() => Sta.Run(() =>
    {
        var window = Window();
        Click(Find<SettingsPage>(window).TestButton);
        Layout(window.Root);
        var test = Find<LevelTestPage>(window);
        Assert.True(window.IsChoosingLevel);

        var questions = LevelCheck.Questions(Book.Words);
        for (var i = 0; i < questions.Count; i++)
        {
            Assert.Equal((questions[i].Text, $"{i + 1} / 20"), (test.WordText.Text, test.Position.Text));
            Button[] options = [test.First, test.Second, test.Third];
            // Kolayların hepsi doğru, sonrası bilinmiyor.
            Click(i < 7 ? options.Single(o => (string)o.Content == questions[i].Tr) : test.UnknownButton);
        }

        Layout(window.Root);
        Assert.Equal("Seviyen Orta oldu. İstersen değiştir.", Find<SettingsPage>(window).Suggestion.Text);
        Assert.Equal(Level.Medium, _session.Settings.Level);
        Assert.Equal(questions.Take(7).Select(w => w.Text), _progress.Words.Keys);
        Assert.All(_progress.Words.Values, w => Assert.Equal((6, false), (w.Step, w.Learned)));
    });

    [Fact]
    public void Pencere_klavyeyle_gezilir_ve_her_denetimin_adi_vardir() => Sta.Run(() =>
    {
        void Check(SettingsWindow window, int expected)
        {
            var stops = Descendants(window.Root).OfType<Control>()
                .Where(c => c is ButtonBase or ListBox && IsShown(c, window.Root)).ToList();
            Assert.Equal(expected, stops.Count);
            foreach (var control in stops)
            {
                var name = AutomationProperties.GetName(control);
                Assert.True(name != "" || (control as ContentControl)?.Content is string, control.Name);
                if (control is ButtonBase)
                    Assert.True(control.Focusable && control.IsTabStop, control.Name);
                else
                    Assert.All(((ListBox)control).Items.Cast<ListBoxItem>(), i => Assert.True(i.Focusable && i.IsTabStop));
            }
            Assert.True(window.CloseButton.IsCancel);
        }

        // Kapat + Testle bul, gizle, hakkında + anahtar + dört seçici
        Check(Window(), 1 + 3 + 1 + 4);
        _feed.CanUpdate = true;
        Check(Window(), 1 + 3 + 1 + 4 + 2);
        _feed.CanUpdate = false;

        // Kapanma satırının iki düğmesi, ses satırı ve Hakkında'nın iki bağlantısı da
        _hasVoice = false;
        _crash.Write("x", "1", "2", "yok", _clock.Now);
        var window = Window();
        Click(Find<SettingsPage>(window).AboutButton);
        Layout(window.Root);
        Check(window, 1 + 3 + 1 + 4 + 2 + 1 + 2);

        window = Window();
        Click(Find<SettingsPage>(window).TestButton);
        Layout(window.Root);
        Check(window, 1 + 5);

        _progress.LevelAsked = false;
        Check(Window(), 1 + 4 + 1);
    });

    [Fact]
    public void Guncelleme_satiri_denetler_hazirsa_kurar_anahtar_kapanabilir() => Sta.Run(() =>
    {
        Assert.Equal(Visibility.Collapsed, Find<SettingsPage>(Window()).UpdateRows.Visibility);

        _feed.CanUpdate = true;
        _feed.New = "9.9.9";
        var window = Window();
        var page = Find<SettingsPage>(window);
        Assert.Equal((true, "Denetle"), (page.UpdateSwitch.IsChecked, page.UpdateButton.Content));
        Click(page.UpdateButton);
        page.Refresh();
        Assert.Equal(("9.9.9 hazır. Sen yokken kurulur.", "Şimdi kur"), (page.UpdateStatus.Text, page.UpdateButton.Content));
        Layout(window.Root);
        Render(window.Root, "pencere-ayarlar-guncelleme-koyu", Palette.Dark);

        page.UpdateSwitch.IsChecked = false;
        Click(page.UpdateSwitch);
        Assert.False(new ProgressStore(_folder, _clock).Load().Settings.AutoUpdate);
        Assert.Equal("9.9.9 hazır.", page.UpdateStatus.Text);
        Click(page.UpdateButton);
        Assert.Equal(["kur"], _opened);
    });

    [Fact]
    public void Kelimelerim_satiri_tiklaninca_notu_acilir() => Sta.Run(() =>
    {
        var page = new WordsPage();
        page.Show(Book.Words.Take(3).ToLookup(w => w.Text == "apply"), _ => "Tanıştın.");
        var row = page.Lists.Children.OfType<ToggleButton>().First();
        var note = ((StackPanel)row.Content).Children[1];
        Assert.Equal(Visibility.Collapsed, note.Visibility);
        row.IsChecked = true;
        Assert.Equal(Visibility.Visible, note.Visibility);
        Assert.Equal("Tanıştın.", ((TextBlock)((StackPanel)note).Children[1]).Text);
        Assert.Equal(["Öğreniyorum", "Öğrendim"], page.Lists.Children.OfType<TextBlock>().Select(t => t.Text));
    });

    [Fact]
    public void Baslat_anahtari_ilk_pencerede_aciktir_ekran_gecilince_yazilir_kapatilirsa_yazilmaz() => Sta.Run(() =>
    {
        void Pass(bool turnOff, Func<WelcomePage, Button> way)
        {
            _progress.LevelAsked = false;
            var page = Find<WelcomePage>(Window());
            Assert.True(page.AutostartSwitch.IsChecked);
            if (turnOff)
                page.AutostartSwitch.IsChecked = false;
            var before = _autostart.IsEnabled;
            Click(page.AutostartSwitch);
            Assert.Equal(before, _autostart.IsEnabled); // ekran geçilmeden yazılmaz
            Click(way(page));
            Assert.Equal(!turnOff, _autostart.IsEnabled);
        }

        Pass(turnOff: false, p => p.TestButton);
        Pass(turnOff: true, p => p.TestButton);
        Pass(turnOff: false, p => p.Levels.Children.OfType<Button>().First());

        var trial = new WelcomePage(new Autostart(_runKey, "başka", mayWrite: false));
        Assert.Equal((false, false), (trial.AutostartSwitch.IsChecked == true, trial.AutostartSwitch.IsEnabled));
    });

    [Fact]
    public void Anahtarlar_ekran_okuyucuyla_degistirilince_de_kaydedilir() => Sta.Run(() =>
    {
        var page = Find<SettingsPage>(Window());
        Toggle(page.AutostartSwitch);
        Assert.Equal((true, true), (page.AutostartSwitch.IsChecked, _autostart.IsEnabled));
        Toggle(page.AutostartSwitch);
        Assert.Equal((false, false), (page.AutostartSwitch.IsChecked, _autostart.IsEnabled));
        Toggle(page.UpdateSwitch);
        Assert.False(new ProgressStore(_folder, _clock).Load().Settings.AutoUpdate);

        // Click olayını doğurmayan yol: Ekran Okuyucusu böyle değiştirir.
        static void Toggle(CheckBox box) =>
            ((System.Windows.Automation.Provider.IToggleProvider)new System.Windows.Automation.Peers.CheckBoxAutomationPeer(box)).Toggle();
    });

    [Fact]
    public void Destek_satirlari_yalniz_gerekince_gorunur_ve_kendiliginden_bir_sey_acmaz() => Sta.Run(() =>
    {
        var page = Find<SettingsPage>(Window());
        Assert.Equal((Visibility.Collapsed, Visibility.Collapsed, Visibility.Collapsed),
            (page.CrashNotice.Visibility, page.SaveNotice.Visibility, page.VoiceButton.Visibility));

        _hasVoice = false;
        _crash.Write("gizli", "1", "2", "yok", _clock.Now);
        page = Find<SettingsPage>(Window());
        Assert.Equal((Visibility.Visible, Visibility.Visible), (page.CrashNotice.Visibility, page.VoiceButton.Visibility));
        Assert.Empty(_opened);

        Click(page.VoiceButton);
        Click(page.ReleasesButton);
        Click(page.ReportButton);
        Assert.Equal([Links.LanguageSettings, Links.Releases, "klasör: " + _crash.File, Links.Issues], _opened);
        Click(page.DismissButton);
        Assert.Equal((Visibility.Collapsed, false), (page.CrashNotice.Visibility, _crash.IsWaiting));

        using (File.Create(Path.Combine(_folder, "progress.tmp")))
            _session.HiddenToday = true;
        page.Refresh();
        Assert.Equal(Visibility.Visible, page.SaveNotice.Visibility);
        _session.RetrySave();
        page.Refresh();
        Assert.Equal(Visibility.Collapsed, page.SaveNotice.Visibility);
    });

    [Fact]
    public void Pencere_sekme_degisince_sicramaz() => Sta.Run(() =>
    {
        foreach (var known in new[] { 0, 30 })
        {
            foreach (var word in Book.Words.Take(known))
                _progress.Words[word.Text] = new WordProgress { Step = 3 };
            var window = Window();
            window.Fit(1, new Rect(0, 0, 1920, 1040));
            Layout(window.Root);
            var height = window.Root.ActualHeight;
            Assert.InRange(window.Height - height, 0, 2);
            Find<TabControl>(window).SelectedIndex = 1;
            Layout(window.Root);
            Assert.Equal(height, window.Root.ActualHeight, tolerance: 0.5);
        }
    });

    [Fact]
    public void Pencere_kucuk_ekrana_ve_buyuk_yaziya_sigar_her_satira_ulasilir() => Sta.Run(() =>
    {
        _hasVoice = false;
        _crash.Write("x", "1", "2", "yok", _clock.Now);
        foreach (var scale in new[] { 1.0, 1.5, 2.0 })
        {
            // 1366x768, %150
            var area = new Rect(0, 0, 910, 464);
            foreach (var isFirst in new[] { true, false })
            {
                _progress.LevelAsked = !isFirst;
                var window = Window();
                window.Fit(scale, area);
                Assert.True(window.Height <= area.Height && window.Width <= area.Width, $"{window.Width}x{window.Height}");

                window.Root.Measure(new Size(window.Width, window.Height));
                window.Root.Arrange(new Rect(0, 0, window.Width, window.Height));
                window.Root.UpdateLayout();
                var scroller = Descendants(window.Root).OfType<ScrollViewer>().First();
                var end = window.Body.ActualHeight + window.Body.Margin.Top + window.Body.Margin.Bottom;
                Assert.Equal(end, scroller.ViewportHeight + scroller.ScrollableHeight, tolerance: 1);
                Assert.Equal(end > scroller.ViewportHeight + 1, scroller.ScrollableHeight > 0);
            }
        }
    });

    [Fact]
    public void Tepsi_boylarinda_nokta_tam_piksele_oturur() => Sta.Run(() =>
    {
        foreach (var (size, row, left, width) in new[] { (16, 5, 10, 5), (20, 6, 12, 6), (24, 8, 15, 7) })
        {
            var pixels = new byte[size * size * 4];
            IconArt.Draw(size).CopyPixels(pixels, size * 4, 0);
            // Kırmızısı W'den (F7) düşük, karodan (38) yüksektir.
            bool IsDot(int x) => x > size / 2 && pixels[(row * size + x) * 4 + 2] is > 0x90 and < 0xD8;
            Assert.Equal(Enumerable.Range(left, width), Enumerable.Range(0, size).Where(IsDot));
        }
    });

    [Fact]
    public void Yazi_karsitligi_her_temada_en_az_4_5()
    {
        foreach (var (name, p) in Themes)
        {
            (Color Text, Color Back)[] pairs =
            [
                (p.Text, p.Surface), (p.SecondaryText, p.Surface), (p.Accent, p.Surface),
                (p.ButtonText, p.Button), (p.SecondaryText, p.Button), (p.Accent, p.Button),
                (p.Text, p.Line), (p.ButtonText, p.Line), // basılı düğme
                (p.Surface, p.Accent), // seçili parça ve açık anahtarın topuzu
            ];
            Assert.All(pairs, pair => Assert.True(Contrast(pair.Text, pair.Back) >= 4.5, $"{name} {pair}: {Contrast(pair.Text, pair.Back):0.00}"));
        }
    }

    // --- Gözle denetim ---

    [Fact]
    public void Her_durum_koyu_ve_acik_cizilir() => Sta.Run(() =>
    {
        foreach (var (theme, palette) in Themes)
        {
            void Shot(string name, FrameworkElement view)
            {
                Layout(view);
                Render(view, $"{name}-{theme}", palette);
            }

            void CardShots(string name, string word, int step, params string[] answers)
            {
                var card = Card(word, step, palette);
                Shot($"kart-{name}-soru", card);
                for (var i = 0; i < answers.Length; i++)
                {
                    card.AnswerBox.Text = answers[i];
                    card.ShowOutcome(step == 1 ? _session.Guess(answers[i]) : _session.Submit(answers[i]));
                    Shot($"kart-{name}-yanit{i + 1}", card);
                }
            }

            CardShots("1-dogru", "discuss", 1, "konuşmak, görüşmek");
            CardShots("1-yanlis", "discuss", 1, "merak etmek");
            CardShots("3-dogru", "discuss", 3, "discuss");
            CardShots("3-ikinci", "discuss", 3, "dscuss", "discuss");
            CardShots("3-benzer", "suppose", 3, "guess");
            CardShots("5-es-kabul", "depend", 5, "depends upon");
            CardShots("3-bos", "discuss", 3, "");
            CardShots("4-yalin", "discuss", 4, "discuss", "disucssed");
            CardShots("5-es", "apply", 5, "apply for");
            CardShots("5-es-yalin-kelime", "avoid", 5, "eat");
            CardShots("5-essiz", "discuss", 5, "discuss");
            CardShots("6", "appreciate", 6, "apreciate");
            CardShots("7", "responsibility", 7, "responsability", "x");

            var tiles = Card("responsibility", 2, palette);
            Shot("kart-2-soru", tiles);
            PlaceLetters(tiles, "respons");
            Shot("kart-2-yarim", tiles);
            PlaceLetters(tiles, "biility");
            Shot("kart-2-karisik", tiles);

            var first = new CardView(true);
            palette.ApplyTo(first);
            first.Show(new Exercise(Book.Words[0], 1), "", null, _session.Notice);
            Shot("kart-0-ilk-kart", first);
            first.ResetHeight();
            first.Show(new Exercise(Book.Words[0], 2), "", null);
            first.ShowOutcome(new Outcome(true, "Doğru.", [], false, "Yarın yeniden sorarım.", new Rest("Bugünlük bitti.", "Yarın: discuss, notice.", false, true), IsRight: true));
            Shot("kart-8-tur-sonu", first);
            first.ResetHeight();
            first.ShowRest(new Rest("Bugünlük bitti.", "Yarın: discuss, notice.", false, true));
            Shot("kart-9-nokta-bitti", first);
            first.ResetHeight();
            first.ShowRest(new Rest("Şimdilik bu kadar.", "", true, false));
            Shot("kart-9-nokta-devam", first);

            var dot = new StripWindow();
            dot.Apply(palette);
            dot.Show(null);
            Shot("serit-nokta", (FrameworkElement)dot.Content);

            foreach (var step in new[] { 1, 2, 4 })
            {
                var strip = new StripWindow();
                strip.Apply(palette);
                strip.Show(new Exercise(Book.Words[0], step));
                Shot($"serit-{step}", (FrameworkElement)strip.Content);
            }

            // Tanıtım görselleri için: kartlardaki kelimelerin şeritleri ve gerçek kelimelerle liste.
            foreach (var (text, step) in new[] { ("apply", 5), ("responsibility", 2) })
            {
                var strip = new StripWindow();
                strip.Apply(palette);
                strip.Show(new Exercise(RealBook.Find(text)!, step));
                Shot($"serit-{text}", (FrameworkElement)strip.Content);
            }
            var learned = new[] { "apply", "avoid", "notice", "worry" };
            var list = new WordsPage { Width = 392 };
            list.Show(RealBook.Words.Where(w => w.Level == Level.Easy).Take(9).Concat(learned.Select(w => RealBook.Find(w)!))
                .Distinct().OrderBy(w => w.Text).ToLookup(w => learned.Contains(w.Text)), _ => "Yazabiliyorsun. 3 gün sonra cümlede soracağım.");
            list.Lists.Children.OfType<ToggleButton>().ElementAt(1).IsChecked = true;
            var realWindow = Window(palette);
            ((TabItem)Find<TabControl>(realWindow).Items[1]!).Content = list;
            Find<TabControl>(realWindow).SelectedIndex = 1;
            Shot("pencere-kelimeler-gercek", realWindow.Root);

            _progress.Words.Clear();
            _progress.LevelAsked = false;
            Shot("pencere-ilk-acilis", Window(palette).Root);

            var window = Window(palette);
            Find<SettingsPage>(window).AutostartSwitch.IsChecked = true;
            Shot("pencere-ayarlar", window.Root);
            Click(Find<SettingsPage>(window).AboutButton);
            Shot("pencere-ayarlar-surum", window.Root);
            Find<TabControl>(window).SelectedIndex = 1;
            Shot("pencere-kelimeler-bos", window.Root);
            Click(((SettingsPage)((TabItem)Find<TabControl>(window).Items[0]!).Content).TestButton);
            Shot("pencere-olcum", window.Root);

            // Büyük yazı ve dar ekran: 1366x768, %150 (464 birim), metin boyutu %200
            foreach (var step in new[] { 1, 2, 3 })
            {
                var card = Card("responsibility", step, palette);
                card.LimitHeight(190);
                Shot($"kart-{step}-buyuk-yazi-soru", card);
                card.ShowOutcome(step == 1 ? _session.Guess(null) : _session.GiveUp());
                Shot($"kart-{step}-buyuk-yazi-sonuc", card);
            }
            foreach (var isFirst in new[] { true, false })
            {
                foreach (var scale in new[] { 1, 2 })
                {
                    _progress.LevelAsked = !isFirst;
                    var small = Window(palette);
                    small.Fit(scale, new Rect(0, 0, 910, 464));
                    small.Content = null;
                    Shot($"pencere-{(isFirst ? "ilk-acilis" : "ayarlar")}-dar-ekran-yazi-{scale}00",
                        new Border { Child = small.Root, Width = small.Width, Height = small.Height, Resources = small.Resources });
                }
            }

            _hasVoice = false;
            _crash.Write("x", "1", "2", "yok", _clock.Now);
            var support = Window(palette);
            Click(Find<SettingsPage>(support).AboutButton);
            Find<SettingsPage>(support).SaveNotice.Visibility = Visibility.Visible;
            Shot("pencere-ayarlar-destek", support.Root);
            (_hasVoice, _progress.LevelAsked) = (true, true);
            _crash.Dismiss();
            _progress.Words.Clear();

            foreach (var (word, i) in Book.Words.Take(24).Select((w, i) => (w, i)))
                _progress.Words[word.Text] = new WordProgress { Step = i < 18 ? 3 : 7, Learned = i >= 18 };
            window = Window(palette);
            Find<SettingsPage>(window).Suggest(Level.Medium);
            Shot("pencere-ayarlar-oneri", window.Root);
            Find<TabControl>(window).SelectedIndex = 1;
            Layout(window.Root);
            Find<WordsPage>(window).Lists.Children.OfType<ToggleButton>().ElementAt(1).IsChecked = true;
            Shot("pencere-kelimeler-dolu", window.Root);
        }

        if (RenderFolder is not null)
            File.WriteAllBytes(Path.Combine(RenderFolder, "wordurak.ico"), IconArt.Ico(16, 20, 24, 32, 40, 48, 64, 128, 256));
    });

    // --- Yardımcılar ---

    private static void PlaceLetters(CardView card, string letters)
    {
        foreach (var letter in letters)
            Click(card.Tiles.Children.OfType<Button>().First(t => t.Visibility == Visibility.Visible && (string)t.Content == letter.ToString()));
    }

    private static void Click(ButtonBase button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    private static void Layout(FrameworkElement element)
    {
        element.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        element.Arrange(new Rect(element.DesiredSize));
        element.UpdateLayout();
    }

    private static double Height(FrameworkElement element)
    {
        Layout(element);
        return element.ActualHeight;
    }

    private static void AssertFits(CardView card, double width, double maxHeight)
    {
        Layout(card);
        Assert.Equal(width, card.ActualWidth);
        Assert.InRange(card.ActualHeight, 100, maxHeight);
        foreach (var text in Descendants(card).OfType<TextBlock>().Where(t => t.Visibility == Visibility.Visible && t.ActualWidth > 0))
        {
            var right = text.TransformToAncestor(card).Transform(new Point(text.ActualWidth, 0)).X;
            Assert.True(right <= width - 14, $"{text.Text}: {right}");
            // Sarmayan metin dar yere sıkışırsa kesilir; istediği genişliği almış olmalı.
            if (text.TextWrapping == TextWrapping.NoWrap)
            {
                var free = new TextBlock { Text = text.Text, FontFamily = text.FontFamily, FontSize = text.FontSize, FontWeight = text.FontWeight };
                free.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Assert.True(free.DesiredSize.Width <= text.ActualWidth + 1, text.Text);
            }
        }
    }

    private static IEnumerable<string> Texts(CardView card)
    {
        Layout(card);
        return Descendants(card).OfType<TextBlock>().Where(t => IsShown(t, card)).Select(t => new System.Windows.Documents.TextRange(t.ContentStart, t.ContentEnd).Text);
    }

    private static bool IsShown(DependencyObject element, DependencyObject root)
    {
        for (var e = element; e is not null && e != root; e = VisualTreeHelper.GetParent(e))
        {
            if (e is UIElement { Visibility: not Visibility.Visible })
                return false;
        }
        return true;
    }

    private static T Find<T>(SettingsWindow window) where T : DependencyObject
    {
        Layout(window.Root);
        return Descendants(window.Root).OfType<T>().First();
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        if (root is FrameworkElement { ActualWidth: 0 } element)
            Layout(element);
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var deeper in Descendants(child))
                yield return deeper;
        }
    }

    private static double Contrast(Color a, Color b)
    {
        static double Luminance(Color c)
        {
            static double Linear(byte v) => v / 255.0 <= 0.04045 ? v / 255.0 / 12.92 : Math.Pow((v / 255.0 + 0.055) / 1.055, 2.4);
            return 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B);
        }
        var (light, dark) = (Math.Max(Luminance(a), Luminance(b)), Math.Min(Luminance(a), Luminance(b)));
        return (light + 0.05) / (dark + 0.05);
    }

    private static void Render(FrameworkElement element, string name, Palette palette)
    {
        Assert.True(element.ActualHeight > 0);
        if (RenderFolder is null)
            return;

        const double margin = 12;
        const double zoom = 2;
        var (width, height) = (element.ActualWidth + 2 * margin, element.ActualHeight + 2 * margin);
        var picture = new DrawingVisual();
        using (var context = picture.RenderOpen())
        {
            var desk = palette == Palette.Dark ? Colors.DimGray : Colors.Silver;
            context.DrawRectangle(new SolidColorBrush(desk), null, new Rect(0, 0, width, height));
            // Görüş alanı açıkça verilir; verilmezse fırça, gizlenmiş ögeleri de sayıp resmi kaydırır.
            var size = new Size(element.ActualWidth, element.ActualHeight);
            context.DrawRectangle(
                new VisualBrush(element) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(size) },
                null, new Rect(new Point(margin, margin), size));
        }
        var bitmap = new RenderTargetBitmap((int)(width * zoom), (int)(height * zoom), 96 * zoom, 96 * zoom, PixelFormats.Pbgra32);
        bitmap.Render(picture);
        using var file = File.Create(Path.Combine(RenderFolder, name + ".png"));
        new PngBitmapEncoder { Frames = { BitmapFrame.Create(bitmap) } }.Save(file);
    }
}
