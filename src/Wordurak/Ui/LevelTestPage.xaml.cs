using System.Windows.Controls;
using Wordurak.Core;

namespace Wordurak.Ui;

/// <summary>20 soruluk seviye ölçümü. Yanıtın doğruluğu söylenmez; burası öğretmez, ölçer.</summary>
internal partial class LevelTestPage : UserControl
{
    private readonly IReadOnlyList<Word> _questions;
    private readonly Dictionary<Word, bool> _answers = [];

    public LevelTestPage(WordBook book)
    {
        _questions = LevelCheck.Questions(book.Words);
        InitializeComponent();
        foreach (var button in new[] { First, Second, Third, UnknownButton })
            button.Click += (_, _) => Answer((string)button.Content);
        SkipButton.Click += (_, _) => Skipped?.Invoke();
        ShowQuestion();
    }

    public event Action<Word>? Known;
    public event Action<IReadOnlyDictionary<Word, bool>>? Completed;
    public event Action? Skipped;

    private void Answer(string option)
    {
        var word = _questions[_answers.Count];
        var isRight = option == word.Tr;
        if (isRight)
            Known?.Invoke(word);
        _answers[word] = isRight;

        if (_answers.Count == _questions.Count)
            Completed?.Invoke(_answers);
        else
        {
            ShowQuestion();
            LiveRegion.Announce(WordText);
        }
    }

    private void ShowQuestion()
    {
        var word = _questions[_answers.Count];
        var options = new Exercise(word, 1).Options(Random.Shared);
        WordText.Text = word.Text;
        Position.Text = $"{_answers.Count + 1} / {_questions.Count}";
        (First.Content, Second.Content, Third.Content) = (options[0], options[1], options[2]);
    }
}
