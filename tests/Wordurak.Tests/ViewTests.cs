using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Wordurak.Core;
using Wordurak.Ui;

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
    private bool _autostart;

    public ViewTests() => _session = new Session(Book, _progress, new ProgressStore(_folder, _clock).Save, _clock);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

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
    public void Soru_yaniti_ele_vermez_ve_ses_yanittan_sonra_gorunur() => OnUiThread(() =>
    {
        var card = new CardView(canSpeak: true);
        foreach (var word in RealBook.Words)
        {
            for (var step = 2; step <= 7; step++)
            {
                var exercise = new Exercise(word, step);
                card.Show(exercise, "", null);
                var visible = string.Join("\n", Texts(card));
                Assert.DoesNotMatch($@"(?i)(?<![a-z]){exercise.Answer}(?![a-z])", AsksWithinPair(exercise) ? "" : visible);
                Assert.DoesNotContain(word.Note, visible);
                Assert.Equal(Visibility.Collapsed, card.SoundButton.Visibility);

                card.ShowOutcome(new Outcome(true, "Doğru.", [], ShowNote: true));
                Assert.Equal(Visibility.Visible, card.SoundButton.Visibility);
                Assert.Contains(word.Note, Texts(card));
            }
        }

        // "Two plus two is equal to four": yanıt, eşin cümlesinde ya da kelimenin kendisinde de geçebilir.
        static bool AsksWithinPair(Exercise e) => e.AsksPair && $"{e.Sentence.Before} {e.Sentence.After} {e.Word.Text} {e.Sentence.Hint}"
            .Split(' ', '.', ',', '?', '!').Contains(e.Answer, StringComparer.OrdinalIgnoreCase);
    });

    [Fact]
    public void Tahminde_ses_bastan_gorunur_ses_yoksa_dugmesi_hic_gorunmez() => OnUiThread(() =>
    {
        Assert.Equal(Visibility.Visible, Card("discuss", 1).SoundButton.Visibility);
        var silent = new CardView(canSpeak: false);
        silent.Show(new Exercise(Book.Words[0], 1), "", null);
        Assert.Equal(Visibility.Collapsed, silent.SoundButton.Visibility);
        silent.ShowOutcome(new Outcome(true, "", [], true));
        Assert.Equal(Visibility.Collapsed, silent.SoundButton.Visibility);
    });

    [Fact]
    public void Harf_taslari_dizilir_geri_alinir_ve_dolunca_denetlenir() => OnUiThread(() =>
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
        Assert.Equal("Sırası karışmış.", card.Message.Text);
        Assert.Equal(3 - 1, _session.Current!.Step);

        // Aynı harften iki tane olunca hangisinin konduğu önemsizdir.
        while (card.Draft.Length > 1)
            Click((Button)card.Slots.Children[1]);
        PlaceLetters(card, "iscuss");
        Assert.Equal("Oldu.", card.Message.Text);
        Assert.Equal(2, _progress.Words["discuss"].Step);
    });

    [Fact]
    public void Yarim_yanit_ve_isaretler_kart_yeniden_acilinca_durur() => OnUiThread(() =>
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
    public void Kartta_yalniz_yazi_kutusu_odak_alabilir() => OnUiThread(() =>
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
    public void Sirada_soru_varsa_Yeter_ve_Devam_yoksa_Tamam_ve_bitti_yazisi_cikar() => OnUiThread(() =>
    {
        var card = Card("discuss", 1);
        card.ShowOutcome(_session.Guess(null));
        Assert.Equal(("Yeter", Visibility.Visible, Visibility.Collapsed),
            (card.EnoughButton.Content, card.ContinueButton.Visibility, card.ExtendButton.Visibility));
        Assert.Equal("Sırada: harflerinden kurmak.", card.WhatNext.Text);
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
    public void Yontem_yalniz_ilk_kartta_anlatilir() => OnUiThread(() =>
    {
        var card = new CardView(true);
        card.Show(new Exercise(Book.Words[0], 1), "", null, isFirstEver: true);
        Assert.Equal("Bu kelimeyi birkaç gün boyunca farklı yollardan soracağım.", card.Note.Text);
        card.Show(new Exercise(Book.Words[1], 1), "", null);
        Assert.Equal("", card.Note.Text);
    });

    [Fact]
    public void Serit_soru_yokken_noktadir() => OnUiThread(() =>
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
    public void Klavye_odagi_her_soruda_gorunen_bir_yerdedir() => OnUiThread(() =>
    {
        // Görünmeyen ögeye odak verilemez; o zaman Esc karta değil hiçbir yere gitmez.
        for (var step = 1; step <= 7; step++)
        {
            var card = Card("discuss", step);
            Assert.Equal(step > 2 ? card.AnswerBox : card, card.FocusTarget);
            Assert.False(card.Focusable);
            card.ShowOutcome(step == 1 ? _session.Guess(null) : _session.GiveUp());
            Assert.Equal(card.ContinueButton, card.FocusTarget);
        }
        var rest = new CardView(true);
        rest.ShowRest(new Rest("Bugünlük bitti.", "", CanContinue: false, CanExtend: true));
        Assert.Equal(rest, rest.FocusTarget);
    });

    [Fact]
    public void Kart_soru_ile_sonuc_arasinda_kisalmaz() => OnUiThread(() =>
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
    public void Hicbir_kelime_karttan_tasmaz() => OnUiThread(() =>
    {
        var card = new CardView(true);
        foreach (var word in RealBook.Words)
        {
            for (var step = 1; step <= 7; step++)
            {
                var exercise = new Exercise(word, step);
                card.Show(exercise, "", null);
                AssertFits(card, 304, 360);
                card.ShowOutcome(new Outcome(true, $"Doğrusu “{exercise.Answer}”.", [], true, "Öğrendin. Bir ay sonra son kez sorarım.",
                    new Rest("Bugünlük bitti.", "Yarın: responsibility, appreciate, acknowledge, recommendation…", false, true)));
                AssertFits(card, 304, 400);
                card.ResetHeight();
            }
        }
    });

    // --- Ayarlar penceresi ---

    private SettingsWindow Window(Palette? palette = null)
    {
        var window = new SettingsWindow(Book, _session, new Host(() => _autostart, on => _autostart = on, _corners.Add, () => { }));
        (palette ?? Palette.Dark).ApplyTo(window);
        Layout(window.Root);
        return window;
    }

    [Fact]
    public void Ayar_degisince_aninda_kaydedilir_ve_yeniden_acilinca_durur() => OnUiThread(() =>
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
    public void Elle_suruklenen_serit_icin_hicbir_kose_secili_gorunmez() => OnUiThread(() =>
    {
        _session.Settings = _session.Settings with { Place = new StripPlace("A", null, 100, 100) };
        Assert.Equal(-1, Find<SettingsPage>(Window()).CornerPicker.SelectedIndex);
        Assert.Empty(_corners);
    });

    [Fact]
    public void Ilk_acilista_tek_soru_sorulur_secince_kapanir_ve_bir_daha_sorulmaz() => OnUiThread(() =>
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
    public void Testle_bul_20_soru_sorar_seviyeyi_secer_ve_soyler() => OnUiThread(() =>
    {
        var window = Window();
        Click(Find<SettingsPage>(window).TestButton);
        Layout(window.Root);
        var test = Find<LevelTestPage>(window);
        Assert.True(window.IsChoosingLevel);

        var questions = LevelCheck.Questions(Book.Words);
        for (var i = 0; i < questions.Count; i++)
        {
            Assert.Equal(questions[i].Text, test.WordText.Text);
            Button[] options = [test.First, test.Second, test.Third];
            // Kolayların hepsi doğru, sonrası bilinmiyor.
            Click(i < 7 ? options.Single(o => (string)o.Content == questions[i].Tr) : test.UnknownButton);
        }

        Layout(window.Root);
        Assert.Equal("Sana Orta uygun görünüyor.", Find<SettingsPage>(window).Suggestion.Text);
        Assert.Equal(Level.Medium, _session.Settings.Level);
        Assert.Equal(questions.Take(7).Select(w => w.Text), _progress.Words.Keys);
        Assert.All(_progress.Words.Values, w => Assert.Equal((6, false), (w.Step, w.Learned)));
    });

    [Fact]
    public void Pencere_klavyeyle_gezilir_ve_her_denetimin_adi_vardir() => OnUiThread(() =>
    {
        void Check(SettingsWindow window, int expected)
        {
            var stops = Descendants(window.Root).OfType<Control>()
                .Where(c => c is ButtonBase or ListBox && c.Visibility == Visibility.Visible).ToList();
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

        // Kapat + Testle bul, gizle, sürüm + anahtar + dört seçici
        Check(Window(), 1 + 3 + 1 + 4);

        var window = Window();
        Click(Find<SettingsPage>(window).TestButton);
        Layout(window.Root);
        Check(window, 1 + 5);

        _progress.LevelAsked = false;
        Check(Window(), 1 + 4);
    });

    [Fact]
    public void Kelimelerim_satiri_tiklaninca_notu_acilir() => OnUiThread(() =>
    {
        var page = new WordsPage();
        page.Show(Book.Words.Take(3).ToLookup(w => w.Text == "apply"));
        var row = page.Lists.Children.OfType<ToggleButton>().First();
        var note = ((StackPanel)row.Content).Children[1];
        Assert.Equal(Visibility.Collapsed, note.Visibility);
        row.IsChecked = true;
        Assert.Equal(Visibility.Visible, note.Visibility);
        Assert.Equal(["Öğreniyorum", "Öğrendim"], page.Lists.Children.OfType<TextBlock>().Select(t => t.Text));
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
                (p.Surface, p.Accent), // seçili parça ve açık anahtarın topuzu
            ];
            Assert.All(pairs, pair => Assert.True(Contrast(pair.Text, pair.Back) >= 4.5, $"{name} {pair}: {Contrast(pair.Text, pair.Back):0.00}"));
        }
    }

    // --- Gözle denetim ---

    [Fact]
    public void Her_durum_koyu_ve_acik_cizilir() => OnUiThread(() =>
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
            CardShots("5-es-kabul", "depend", 5, "upon");
            CardShots("3-bos", "discuss", 3, "");
            CardShots("4-yalin", "discuss", 4, "discuss", "disucssed");
            CardShots("5-es", "apply", 5, "for");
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
            first.Show(new Exercise(Book.Words[0], 1), "", null, isFirstEver: true);
            Shot("kart-0-ilk-kart", first);
            first.ResetHeight();
            first.Show(new Exercise(Book.Words[0], 2), "", null);
            first.ShowOutcome(new Outcome(true, "Doğru.", [], false, "Yarın yeniden sorarım.", new Rest("Bugünlük bitti.", "Yarın: discuss, notice.", false, true)));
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

            _progress.Words.Clear();
            _progress.LevelAsked = false;
            Shot("pencere-ilk-acilis", Window(palette).Root);

            var window = Window(palette);
            Shot("pencere-ayarlar", window.Root);
            Find<SettingsPage>(window).AutostartSwitch.IsChecked = true;
            Click(Find<SettingsPage>(window).AboutButton);
            Shot("pencere-ayarlar-surum", window.Root);
            Find<TabControl>(window).SelectedIndex = 1;
            Shot("pencere-kelimeler-bos", window.Root);
            Click(((SettingsPage)((TabItem)Find<TabControl>(window).Items[0]!).Content).TestButton);
            Shot("pencere-olcum", window.Root);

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
            File.WriteAllBytes(Path.Combine(RenderFolder, "wordurak.ico"), IconArt.Ico(16, 20, 24, 32, 48, 256));
    });

    // --- Yardımcılar ---

    private static void PlaceLetters(CardView card, string letters)
    {
        foreach (var letter in letters)
            Click(card.Tiles.Children.OfType<Button>().First(t => t.Visibility == Visibility.Visible && (string)t.Content == letter.ToString()));
    }

    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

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
        return Descendants(card).OfType<TextBlock>().Where(IsShown).Select(t => new System.Windows.Documents.TextRange(t.ContentStart, t.ContentEnd).Text);

        bool IsShown(DependencyObject element)
        {
            for (var e = element; e is not null && e != card; e = VisualTreeHelper.GetParent(e))
            {
                if (e is UIElement { Visibility: not Visibility.Visible })
                    return false;
            }
            return true;
        }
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

    /// <summary>WPF öğeleri yalnız STA iş parçacığında kurulabilir; xUnit testleri MTA'da koşar.</summary>
    private static void OnUiThread(Action test)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                test();
            }
            catch (Exception e)
            {
                failure = ExceptionDispatchInfo.Capture(e);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failure?.Throw();
    }
}
