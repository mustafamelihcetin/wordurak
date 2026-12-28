using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Wordurak.Core;

namespace Wordurak.Ui;

/// <summary>
/// Kartın içi: önce soru, yanıttan sonra sonuç. Yanıtı kendisi denetlemez; kullanıcının yaptığını olayla
/// bildirir, sonucu <see cref="ShowOutcome"/> ile alır.
/// </summary>
internal partial class CardView : UserControl
{
    private const string GapText = "____";
    private const string PairGapText = "____ ____";
    private const double UsualHeight = 264;
    private const int AccidentalClickMilliseconds = 500;

    private static readonly FontFamily English = new("Georgia");
    private static readonly FontFamily Turkish = new("Segoe UI");

    private readonly bool _canSpeak;
    private readonly List<int> _placed = [];
    private Exercise _exercise = null!;
    private string _letters = "";
    private bool _isDone;
    private long _changedAt;
    private bool _takesKeys;

    public CardView(bool canSpeak)
    {
        _canSpeak = canSpeak;
        InitializeComponent();
        ExamButton.Click += (_, _) => ExamRequested?.Invoke();
        ShowMeaningButton.Click += (_, _) => Guessed?.Invoke(null);
        GiveUpButton.Click += (_, _) => GaveUp?.Invoke();
        CheckButton.Click += (_, _) => Submitted?.Invoke(AnswerBox.Text);
        EnoughButton.Click += (_, _) => CloseRequested?.Invoke();
        ContinueButton.Click += (_, _) => ContinueRequested?.Invoke();
        ExtendButton.Click += (_, _) => ExtendRequested?.Invoke();
        SettingsButton.Click += (_, _) => SettingsRequested?.Invoke();
        SoundButton.Click += (_, _) => SoundRequested?.Invoke($"{_exercise.Word.Text}. {_exercise.Sentence.Plain}");
        AnswerBox.PreviewMouseLeftButtonDown += (_, _) => TypingRequested?.Invoke();
        Letters.PreviewMouseLeftButtonDown += (_, _) => TypingRequested?.Invoke();
        AnswerBox.TextChanged += (_, _) => Placeholder.Visibility = VisibleIf(AnswerBox.Text == "");
    }

    /// <summary>Seçilen anlam; "Bilmiyorum, göster" için null.</summary>
    public event Action<string?>? Guessed;
    public event Action<string>? Submitted;
    public event Action? GaveUp;
    public event Action? ExamRequested;
    public event Action? TypingRequested;
    public event Action? CloseRequested;
    public event Action? ContinueRequested;
    public event Action? ExtendRequested;
    public event Action? SettingsRequested;
    public event Action<string>? SoundRequested;

    /// <summary>Kart şimdi kapanırsa saklanacak yarım yanıt.</summary>
    public string Draft => _exercise.Kind switch
    {
        ExerciseKind.Build => PlacedText,
        ExerciseKind.Type => AnswerBox.Text,
        _ => "",
    };

    private string PlacedText => string.Concat(_placed.Select(i => _letters[i]));

    /// <param name="draft">Daha önce yarım bırakılan yanıt.</param>
    /// <param name="pending">İlk denemesi yanlış çıkmış sorunun durumu; yoksa null.</param>
    /// <param name="notice">Sorunun yanında bir kez söylenecek cümle; yoksa boş.</param>
    public void Show(Exercise exercise, string draft, Outcome? pending, string notice = "")
    {
        _exercise = exercise;
        _isDone = false;
        _changedAt = Environment.TickCount64;
        Focusable = false;
        MinHeight = Math.Min(Math.Max(MinHeight, UsualHeight), MaxHeight);
        Scroller.ScrollToTop();

        var isGuess = exercise.Kind == ExerciseKind.Guess;
        var gap = exercise.Gap;
        Headline(English, 24, FontWeights.Normal);
        Heading.Text = isGuess ? exercise.Word.Text : exercise.FirstLetter;
        SoundButton.Visibility = VisibleIf(isGuess && _canSpeak);
        // Boşluk sorusunda cümlenin Türkçesi yeter; kelime sorusunda sorulan, anlamın kendisidir.
        ShowText(Meaning, !isGuess && gap is null ? exercise.Word.Tr : "");
        ShowText(Translation, gap?.Tr ?? "");
        ShowText(Note, notice);
        ShowText(WhatNext, "");
        ShowText(RestText, "");
        ShowMessage(isGuess ? $"Sence {exercise.Word.Text} ne demek?" : "", space: 12);
        ShowLettersMessage("");

        SentenceText.Visibility = VisibleIf(isGuess || gap is not null);
        if (isGuess)
            ShowSentence(exercise.Sentence);
        else if (gap is not null)
            SentenceText.Text = gap.Before + (exercise.AsksPair ? PairGapText : GapText) + gap.After;

        OptionList.Visibility = VisibleIf(isGuess);
        GuessFooter.Visibility = VisibleIf(isGuess);
        Letters.Visibility = VisibleIf(exercise.Kind == ExerciseKind.Build);
        Typing.Visibility = VisibleIf(exercise.Kind == ExerciseKind.Type);
        AnswerFooter.Visibility = VisibleIf(!isGuess);
        CheckButton.Visibility = VisibleIf(exercise.Kind == ExerciseKind.Type);
        DoneFooter.Visibility = Visibility.Collapsed;
        MarkedTry.Visibility = Visibility.Collapsed;

        switch (exercise.Kind)
        {
            case ExerciseKind.Guess:
                OptionList.Children.Clear();
                foreach (var option in exercise.Options(Random.Shared))
                    OptionList.Children.Add(OptionButton(option));
                break;
            case ExerciseKind.Build:
                SetLetters(exercise.ShuffledLetters(Random.Shared), draft);
                break;
            case ExerciseKind.Type:
                Placeholder.Text = gap is null ? "Tıkla, kelimenin tamamını yaz"
                    : exercise.AsksPair ? "Tıkla, iki kelimeyi birlikte yaz"
                    : "Tıkla, boşluktaki kelimeyi yaz";
                AnswerBox.Text = draft;
                AnswerBox.CaretIndex = draft.Length;
                break;
        }

        if (pending is not null)
            ShowOutcome(pending);
        KeepHeight();
    }

    /// <summary>Şeritte nokta dururken: sorulacak bir şey yok.</summary>
    public void ShowRest(Rest rest)
    {
        _isDone = true;
        _changedAt = Environment.TickCount64;
        Focusable = false;
        // Türkçe cümle; Georgia yalnız İngilizce kelimelerin yazısıdır.
        Headline(Turkish, 18, FontWeights.SemiBold);
        Heading.Text = rest.Message;
        SoundButton.Visibility = Visibility.Collapsed;
        SentenceText.Visibility = Visibility.Collapsed;
        foreach (var text in new[] { Meaning, Translation, Message, Note, WhatNext })
            ShowText(text, "");
        HideQuestion();
        ShowDone(rest);
        ShowText(RestText, rest.Tomorrow);
        // Yanıt beklemeyen karta kapatma düğmesi gerekmez; imleç çekilince kapanır.
        EnoughButton.Visibility = Visibility.Collapsed;
        KeepHeight();
    }

    /// <summary>Kart bundan yüksek olamaz; sığmayan içerik kaydırılır.</summary>
    public void LimitHeight(double height)
    {
        MaxHeight = height;
        MinHeight = Math.Min(MinHeight, height);
    }

    /// <summary>Kart kapandı; bir sonraki açılış kendi boyuyla başlar.</summary>
    public void ResetHeight() => MinHeight = 0;

    public void ShowOutcome(Outcome outcome)
    {
        if (outcome.IsFinal)
            ShowResult(outcome);
        else
            ShowRetry(outcome);
        KeepHeight();
        LiveRegion.Announce(
            LettersMessage.Text != "" ? LettersMessage
            : Message.Text != "" ? Message
            : Meaning);
    }

    /// <summary>
    /// Düğmeler Tab ile gezilsin mi. Yalnız kart etkinken açılır: odaklanabilen düğmeye tıklamak kartı
    /// etkinleştirir, kullanıcının yazdığı yerden odağı alırdı.
    /// </summary>
    public bool TakesKeys
    {
        get => _takesKeys;
        set
        {
            _takesKeys = value;
            Button[] buttons =
            [
                ExamButton, ShowMeaningButton, GiveUpButton, CheckButton, EnoughButton, ContinueButton, ExtendButton,
                SettingsButton, SoundButton, .. OptionList.Children.OfType<Button>(), .. Tiles.Children.OfType<Button>(),
            ];
            foreach (var button in buttons)
                button.Focusable = value;
            for (var i = 0; i < Slots.Children.Count; i++)
                Slots.Children[i].Focusable = value && i < _placed.Count;
        }
    }

    /// <summary>Yalnız kart zaten etkinken çağrılır.</summary>
    public void FocusAnswer()
    {
        TakesKeys = true;
        FocusTarget.Focusable = true;
        FocusTarget.Focus();
    }

    /// <summary>
    /// Klavyeyle gelenin başlayacağı yer. Odaklanacak düğme yoksa kartın kendisi: Esc karta gelsin,
    /// öteki tuşlar kullanıcının önceki penceresine kaçmasın.
    /// </summary>
    internal Control FocusTarget
    {
        get
        {
            if (_isDone)
            {
                return new[] { ContinueButton, EnoughButton, ExtendButton }
                    .FirstOrDefault(b => b.Visibility == Visibility.Visible) ?? (Control)this;
            }
            return _exercise.Kind switch
            {
                ExerciseKind.Guess => (Button)OptionList.Children[0],
                ExerciseKind.Build => NextTile(0) ?? (Button)Slots.Children[0],
                _ => AnswerBox,
            };
        }
    }

    /// <summary>
    /// "Devam"a çift tıklanınca ikinci tık, aynı yere gelen yeni düğmeye ("Bilmiyorum, göster") basardı.
    /// </summary>
    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseLeftButtonDown(e);
        e.Handled |= e.ClickCount > 1 && Environment.TickCount64 - _changedAt < AccidentalClickMilliseconds;
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            CloseRequested?.Invoke();
        }
        else if (e.Key == Key.Back && BuildsWithKeys)
        {
            e.Handled = true;
            TakeBack(_placed.Count - 1);
        }
        else if (e.OriginalSource is Button)
        {
            // Basılı tutulan ya da art arda basılan tuş, az önce belirmiş düğmeye basmasın.
            e.Handled = e.Key is Key.Enter or Key.Space
                && (e.IsRepeat || Environment.TickCount64 - _changedAt < AccidentalClickMilliseconds);
        }
        else if (e.Key == Key.Enter)
        {
            e.Handled = true;
            if (!e.IsRepeat && !_isDone && _exercise.Kind == ExerciseKind.Type)
                Submitted?.Invoke(AnswerBox.Text);
        }
    }

    /// <summary>Harf dizerken yazılan harf, o harfin ilk boştaki taşına basmak gibidir.</summary>
    protected override void OnPreviewTextInput(TextCompositionEventArgs e)
    {
        base.OnPreviewTextInput(e);
        if (!BuildsWithKeys || AnswerCheck.Normalize(e.Text) is not [var letter])
            return;
        e.Handled = true;
        var tile = Enumerable.Range(0, _letters.Length).FirstOrDefault(i => _letters[i] == letter && !_placed.Contains(i), -1);
        if (tile >= 0)
            PlaceLetter(tile);
    }

    private bool BuildsWithKeys => _takesKeys && !_isDone && _exercise.Kind == ExerciseKind.Build;

    private void ShowResult(Outcome outcome)
    {
        _isDone = true;
        _changedAt = Environment.TickCount64;
        Scroller.ScrollToTop();
        Headline(English, 24, FontWeights.Normal);
        Heading.Text = _exercise.Word.Text;
        SoundButton.Visibility = VisibleIf(_canSpeak);
        ShowText(Meaning, _exercise.Word.Tr);
        ShowSentence(_exercise.Sentence);
        SentenceText.Visibility = Visibility.Visible;
        ShowText(Translation, _exercise.Sentence.Tr);
        ShowMessage(outcome.Message, space: 12, isRight: outcome.IsRight);
        ShowText(Note, outcome.ShowNote ? _exercise.Word.Note : "");
        ShowText(WhatNext, outcome.WhatNext);
        HideQuestion();
        ShowDone(outcome.Rest);
    }

    /// <param name="rest">Sırada soru varsa null.</param>
    private void ShowDone(Rest? rest)
    {
        ShowText(RestText, rest is null ? "" : $"{rest.Message} {rest.Tomorrow}".Trim());
        EnoughButton.Visibility = Visibility.Visible;
        EnoughButton.Content = rest is null ? "Yeter" : "Tamam";
        ContinueButton.Visibility = VisibleIf(rest is null or { CanContinue: true });
        ExtendButton.Visibility = VisibleIf(rest is { CanExtend: true });
        DoneFooter.Visibility = Visibility.Visible;
    }

    private void HideQuestion()
    {
        OptionList.Visibility = Visibility.Collapsed;
        GuessFooter.Visibility = Visibility.Collapsed;
        Letters.Visibility = Visibility.Collapsed;
        ShowLettersMessage("");
        Typing.Visibility = Visibility.Collapsed;
        MarkedTry.Visibility = Visibility.Collapsed;
        AnswerFooter.Visibility = Visibility.Collapsed;
    }

    private void ShowRetry(Outcome outcome)
    {
        if (_exercise.Kind == ExerciseKind.Build)
        {
            // Bazı harfler geri alındıysa işaretler artık yerlerini tutmaz, uyarının yerinde de taşlar vardır.
            if (_placed.Count < _letters.Length)
                return;
            ShowLettersMessage(outcome.Message);
            for (var i = 0; i < outcome.Marks.Count; i++)
                ((Button)Slots.Children[i]).Content = MarkedText([outcome.Marks[i]]);
            return;
        }
        ShowMessage(outcome.Message, space: 8);
        MarkedTry.Visibility = VisibleIf(outcome.Marks.Count > 0 || outcome.Pattern != "");
        MarkedTry.Text = outcome.Pattern;
        MarkedTry.Inlines.AddRange(MarkedText(outcome.Marks).Inlines.ToList());
    }

    /// <summary>Yanlış yer hem vurgu renginde hem altı çizili; renk ayırt etmeyen de görür.</summary>
    private static TextBlock MarkedText(IReadOnlyList<LetterMark> marks)
    {
        var text = new TextBlock();
        foreach (var mark in marks)
        {
            var isRight = mark.Kind == MarkKind.Right;
            // Eksik harfin yeri, altı çizili boşluk olarak görünür.
            var run = new Run(mark.Kind == MarkKind.Missing ? "\u2002" : mark.Letter.ToString());
            if (!isRight)
            {
                run.SetResourceReference(TextElement.ForegroundProperty, nameof(Palette.Accent));
                run.FontWeight = FontWeights.Bold;
                run.TextDecorations = TextDecorations.Underline;
            }
            text.Inlines.Add(run);
        }
        return text;
    }

    private Button OptionButton(string option)
    {
        var button = new Button
        {
            Content = option,
            Focusable = _takesKeys,
            Margin = new Thickness(0, 0, 0, 6),
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Style = (Style)Resources["ReplyButton"],
        };
        button.Click += (_, _) => Guessed?.Invoke(option);
        return button;
    }

    private void SetLetters(string letters, string draft)
    {
        _letters = letters;
        _placed.Clear();
        Tiles.Children.Clear();
        Slots.Children.Clear();
        for (var i = 0; i < letters.Length; i++)
        {
            var index = i;
            var tile = new Button { Content = letters[i].ToString(), Style = (Style)Resources["LetterButton"], Focusable = _takesKeys };
            tile.Click += (_, _) => PlaceLetter(index);
            Tiles.Children.Add(tile);

            var slot = new Button { Style = (Style)Resources["LetterButton"] };
            slot.Click += (_, _) => TakeBack(index);
            Slots.Children.Add(slot);
        }

        foreach (var letter in draft)
        {
            _placed.AddRange(Enumerable.Range(0, letters.Length)
                .Where(i => letters[i] == letter && !_placed.Contains(i)).Take(1));
        }
        RefreshLetters();
    }

    private void PlaceLetter(int index)
    {
        _placed.Add(index);
        RefreshLetters();
        if (_placed.Count == _letters.Length)
            Submitted?.Invoke(PlacedText);
        else if (_takesKeys)
            NextTile(index)!.Focus(); // basılan taş kayboldu, odak boşa düşmesin
    }

    private void TakeBack(int position)
    {
        if (position < 0 || position >= _placed.Count)
            return;
        _placed.RemoveAt(position);
        RefreshLetters();
        if (_takesKeys)
            (position < _placed.Count ? (Button)Slots.Children[position] : NextTile(0)!).Focus();
    }

    /// <summary>Bu taştan sonraki alınmamış taş; sonda kalmadıysa baştan. Hepsi dizildiyse null.</summary>
    private Button? NextTile(int index) => Enumerable.Range(index, _letters.Length)
        .Select(i => i % _letters.Length)
        .Where(i => !_placed.Contains(i))
        .Select(i => (Button)Tiles.Children[i])
        .FirstOrDefault();

    private void RefreshLetters()
    {
        for (var i = 0; i < _letters.Length; i++)
        {
            // Hidden: alınan taşın yeri boş kalır, ötekiler imlecin altından kaymaz.
            Tiles.Children[i].Visibility = _placed.Contains(i) ? Visibility.Hidden : Visibility.Visible;
            var slot = (Button)Slots.Children[i];
            var isFull = i < _placed.Count;
            slot.Content = isFull ? _letters[_placed[i]].ToString() : null;
            // Boş yuva taşa benzemesin; basınca da bir şey olmaz.
            if (isFull)
                slot.ClearValue(BackgroundProperty);
            else
                slot.Background = Brushes.Transparent;
            slot.IsHitTestVisible = isFull;
            slot.Focusable = isFull && _takesKeys;
        }
        ShowLettersMessage("");
    }

    /// <summary>Boş yazı da tıklamayı tutar; taşların üstünde dururken ortadan kalkmalı.</summary>
    private void ShowLettersMessage(string text) => ShowText(LettersMessage, text);

    private void ShowSentence(Sentence sentence)
    {
        var answer = new Run(sentence.Answer);
        answer.SetResourceReference(TextElement.ForegroundProperty, nameof(Palette.Accent));
        SentenceText.Inlines.Clear();
        SentenceText.Inlines.AddRange(new[] { new Run(sentence.Before), answer, new Run(sentence.After) });
    }

    /// <summary>Kart açıkken yalnız büyüyebilir; soru sonuca dönüşünce kısalıp zıplamaz.</summary>
    private void KeepHeight()
    {
        // Measure tek başına, içeride değişmiş ama sınırı aynı kalmış ögeleri eski boyuyla sayar.
        UpdateLayout();
        Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        MinHeight = DesiredSize.Height;
    }

    private void Headline(FontFamily family, double size, FontWeight weight) =>
        (Heading.FontFamily, Heading.FontSize, Heading.FontWeight) = (family, size, weight);

    /// <summary>Yeşil yalnız "doğru" demektir.</summary>
    private void ShowMessage(string text, double space, bool isRight = false)
    {
        ShowText(Message, text);
        Message.Margin = new Thickness(0, space, 0, 0);
        Message.SetResourceReference(TextBlock.ForegroundProperty, isRight ? nameof(Palette.Accent) : nameof(Palette.Text));
    }

    private static void ShowText(TextBlock block, string text)
    {
        block.Text = text;
        block.Visibility = VisibleIf(text != "");
    }

    private static Visibility VisibleIf(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;
}
