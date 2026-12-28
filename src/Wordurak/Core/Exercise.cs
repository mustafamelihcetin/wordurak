namespace Wordurak.Core;

public enum ExerciseKind
{
    /// <summary>Cümlede görüp anlamını üç seçenekten tahmin etme.</summary>
    Guess,

    /// <summary>Karışık harfleri sıraya dizme.</summary>
    Build,

    /// <summary>Yazma.</summary>
    Type,
}

/// <summary>Bir kelimenin belli bir adımda ne sorduğu.</summary>
/// <param name="Exam">"Bunu biliyorum" sınavı: kelime 1. adımdadır ama 3. adımın sorusu sorulur.</param>
public sealed record Exercise(Word Word, int Step, bool Exam = false)
{
    private int Shape => Exam ? 3 : Step;

    public ExerciseKind Kind => Shape switch
    {
        1 => ExerciseKind.Guess,
        2 => ExerciseKind.Build,
        _ => ExerciseKind.Type,
    };

    /// <summary>Kelime ile yanındaki birlikte sorulur: apply for.</summary>
    public bool AsksPair => Shape == 5 && Word.PairGap?.Answer.Contains(' ') == true;

    /// <summary>Boşluk doldurulan cümle; kelime tek başına soruluyorsa null.</summary>
    public Sentence? Gap => Shape switch
    {
        4 or 7 => Word.Examples[1],
        5 => Word.PairGap ?? Word.Examples[0],
        _ => null,
    };

    /// <summary>Yanıtla birlikte gösterilen cümle.</summary>
    public Sentence Sentence => Gap ?? Word.Examples[0];

    public string Answer => Gap?.Answer ?? Word.Text;

    /// <summary>
    /// Anlamca doğru ama aranmayan yanıtlar. Cümle ile kelimenin listesi birbirinin yerine geçmez: sorry,
    /// "özür dilemek" için akla gelir ama "He never ____ to her" boşluğuna uymaz.
    /// </summary>
    public IReadOnlyList<string> Also => (Gap is null ? Word.Also : Gap.Also) ?? [];

    public string FirstLetter => Word.Text[0] + "…";

    public bool StripIsTurkish => Shape is 2 or 3 or 6;

    public string StripText => StripIsTurkish ? $"{Word.Tr} · {FirstLetter}"
        : Shape == 1 ? Word.Text
        : FirstLetter;

    /// <summary>Doğru anlam ve iki yanlış, karışık sırada.</summary>
    public IReadOnlyList<string> Options(Random random)
    {
        string[] options = [Word.Tr, .. Word.Wrong];
        random.Shuffle(options);
        return options;
    }

    /// <summary>Kelimenin harfleri; kendiliğinden doğru sırada çıkmaz.</summary>
    public string ShuffledLetters(Random random)
    {
        var letters = Word.Text.ToCharArray();
        do
            random.Shuffle(letters);
        while (letters.AsSpan().SequenceEqual(Word.Text));
        return new string(letters);
    }
}
