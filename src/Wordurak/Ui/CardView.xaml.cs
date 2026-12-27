using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using Wordurak.Core;

namespace Wordurak.Ui;

/// <summary>
/// Kartın içi: önce soru, yanıttan sonra sonuç. Yanıtı kendisi denetlemez; kullanıcının yaptığını olayla
/// bildirir, sonucu <see cref="ShowOutcome"/> ile alır.
/// </summary>
internal partial class CardView : UserControl
{
    private const string GapText = "____";
    private const double UsualHeight = 240;

    private readonly bool _canSpeak;
    private readonly List<int> _placed = [];
    private Exercise _exercise = null!;
    private string _letters = "";
    private bool _isDone;

    public CardView(bool canSpeak)
    {
        _canSpeak = canSpeak;
        InitializeComponent();
        ExamButton.Click += (_, _) => ExamRequested?.Invoke();
        ShowMeaningButton.Click += (_, _) => Guessed?.Invoke(null);
        GiveUpButton.Click += (_, _) => GaveUp?.Invoke();
        CheckButton.Click += (_, _) => Submitted?.Invoke(AnswerBox.Text);
        DoneButton.Click += (_, _) => CloseRequested?.Invoke();
        SettingsButton.Click += (_, _) => SettingsRequested?.Invoke();
        SoundButton.Click += (_, _) => SoundRequested?.Invoke($"{_exercise.Word.Text}. {_exercise.Sentence.Plain}");
        AnswerBox.PreviewMouseLeftButtonDown += (_, _) => TypingRequested?.Invoke();
        AnswerBox.TextChanged += (_, _) => Placeholder.Visibility = VisibleIf(AnswerBox.Text == "");
    }

    /// <summary>Seçilen anlam; "Bilmiyorum, göster" için null.</summary>
    public event Action<string?>? Guessed;
    public event Action<string>? Submitted;
    public event Action? GaveUp;
    public event Action? ExamRequested;
    public event Action? TypingRequested;
    public event Action? CloseRequested;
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
    public void Show(Exercise exercise, string draft, Outcome? pending)
    {
        _exercise = exercise;
        _isDone = false;
        MinHeight = UsualHeight;

        var isGuess = exercise.Kind == ExerciseKind.Guess;
        var gap = exercise.Gap;
        Heading.Text = isGuess || exercise.AsksPair ? exercise.Word.Text : exercise.FirstLetter;
        SoundButton.Visibility = VisibleIf(isGuess && _canSpeak);
        // Boşluk sorusunda cümlenin Türkçesi yeter; kelime sorusunda sorulan, anlamın kendisidir.
        ShowText(Meaning, !isGuess && gap is null ? exercise.Word.Tr : "");
        ShowText(Translation, gap?.Tr ?? "");
        ShowText(Note, "");
        ShowText(Message, isGuess ? $"Sence {exercise.Word.Text} ne demek?" : "");

        SentenceText.Visibility = VisibleIf(isGuess || gap is not null);
        if (isGuess)
            ShowSentence(exercise.Sentence);
        else if (gap is not null)
            SentenceText.Text = gap.Before + GapText + (gap.Hint is null ? "" : $" ({gap.Hint})") + gap.After;

        OptionList.Visibility = VisibleIf(isGuess);
        GuessFooter.Visibility = VisibleIf(isGuess);
        Letters.Visibility = VisibleIf(exercise.Kind == ExerciseKind.Build);
        Typing.Visibility = VisibleIf(exercise.Kind == ExerciseKind.Type);
        AnswerFooter.Visibility = VisibleIf(!isGuess);
        CheckButton.Visibility = VisibleIf(exercise.Kind == ExerciseKind.Type);
        DoneButton.Visibility = Visibility.Collapsed;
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
                Placeholder.Text = gap is null ? "Tıkla, kelimenin tamamını yaz" : "Tıkla, boşluktaki kelimeyi yaz";
                AnswerBox.Text = draft;
                AnswerBox.CaretIndex = draft.Length;
                break;
        }

        if (pending is not null)
            ShowOutcome(pending);
        KeepHeight();
    }

    public void ShowOutcome(Outcome outcome)
    {
        if (outcome.IsFinal)
            ShowResult(outcome);
        else
            ShowRetry(outcome);
        KeepHeight();
    }

    public void FocusAnswer()
    {
        if (_isDone)
            DoneButton.Focus();
        else
            AnswerBox.Focus();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            CloseRequested?.Invoke();
        }
        else if (e.Key == Key.Enter)
        {
            e.Handled = true;
            // Basılı tutulan Enter hem yanıtı gönderip hem sonucu kapatmasın.
            if (e.IsRepeat)
                return;
            if (_isDone)
                CloseRequested?.Invoke();
            else
                Submitted?.Invoke(AnswerBox.Text);
        }
    }

    private void ShowResult(Outcome outcome)
    {
        _isDone = true;
        Heading.Text = _exercise.Word.Text;
        SoundButton.Visibility = VisibleIf(_canSpeak);
        ShowText(Meaning, _exercise.Word.Tr);
        ShowSentence(_exercise.Sentence);
        SentenceText.Visibility = Visibility.Visible;
        ShowText(Translation, _exercise.Sentence.Tr);
        ShowText(Message, outcome.Message);
        ShowText(Note, outcome.ShowNote ? _exercise.Word.Note : "");

        OptionList.Visibility = Visibility.Collapsed;
        GuessFooter.Visibility = Visibility.Collapsed;
        Letters.Visibility = Visibility.Collapsed;
        Typing.Visibility = Visibility.Collapsed;
        AnswerFooter.Visibility = Visibility.Collapsed;
        DoneButton.Visibility = Visibility.Visible;
    }

    private void ShowRetry(Outcome outcome)
    {
        ShowText(Message, outcome.Message);
        if (_exercise.Kind == ExerciseKind.Build)
        {
            // Bazı harfler geri alındıysa işaretler artık yerlerini tutmaz.
            for (var i = 0; i < outcome.Marks.Count && _placed.Count == _letters.Length; i++)
                ((Button)Slots.Children[i]).Content = MarkedText([outcome.Marks[i]]);
            return;
        }
        MarkedTry.Visibility = VisibleIf(outcome.Marks.Count > 0);
        MarkedTry.Inlines.Clear();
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
            Focusable = false,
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
            var tile = new Button { Content = letters[i].ToString(), Style = (Style)Resources["LetterButton"] };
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
    }

    private void TakeBack(int position)
    {
        if (position >= _placed.Count)
            return;
        _placed.RemoveAt(position);
        RefreshLetters();
    }

    private void RefreshLetters()
    {
        for (var i = 0; i < _letters.Length; i++)
        {
            // Hidden: alınan taşın yeri boş kalır, ötekiler imlecin altından kaymaz.
            Tiles.Children[i].Visibility = _placed.Contains(i) ? Visibility.Hidden : Visibility.Visible;
            ((Button)Slots.Children[i]).Content = i < _placed.Count ? _letters[_placed[i]].ToString() : null;
        }
    }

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
        Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        MinHeight = DesiredSize.Height;
    }

    private static void ShowText(TextBlock block, string text)
    {
        block.Text = text;
        block.Visibility = VisibleIf(text != "");
    }

    private static Visibility VisibleIf(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;
}
