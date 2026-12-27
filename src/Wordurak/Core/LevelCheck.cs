namespace Wordurak.Core;

/// <summary>Üç seviye ve hangisinin uygun olduğunu bulan 20 soruluk ölçüm.</summary>
public static class LevelCheck
{
    private const double EnoughRight = 0.7;

    public static IReadOnlyList<Word> WordsOf(IReadOnlyList<Word> words, Level level) =>
        [.. words.Skip(Start(words, level)).Take(words.Count / 3)];

    /// <summary>Seçili seviyeden başlayıp zorlaşır; liste bitince atlanan kolay kelimeler gelir.</summary>
    public static IEnumerable<Word> NewWordOrder(IReadOnlyList<Word> words, Level level) =>
        words.Skip(Start(words, level)).Concat(words.Take(Start(words, level)));

    /// <summary>Seviyenin havasını veren üç kelime.</summary>
    public static string Examples(IReadOnlyList<Word> words, Level level) =>
        string.Join(" · ", Spread(WordsOf(words, level), 3).Select(w => w.Text));

    /// <summary>Kolaydan zora 7, 7 ve 6 soru.</summary>
    public static IReadOnlyList<Word> Questions(IReadOnlyList<Word> words) =>
    [
        .. Spread(WordsOf(words, Level.Easy), 7),
        .. Spread(WordsOf(words, Level.Medium), 7),
        .. Spread(WordsOf(words, Level.Hard), 6),
    ];

    /// <summary>Alttan başlayarak doğru oranı %70'in altında kalan ilk seviye; hepsi üstündeyse en zoru.</summary>
    public static Level Choose(IReadOnlyList<Word> words, IReadOnlyDictionary<Word, bool> answers)
    {
        foreach (var level in Enum.GetValues<Level>())
        {
            var asked = WordsOf(words, level).Where(answers.ContainsKey).ToList();
            if (asked.Count(w => answers[w]) < EnoughRight * asked.Count)
                return level;
        }
        return Level.Hard;
    }

    private static int Start(IReadOnlyList<Word> words, Level level) => (int)level * (words.Count / 3);

    private static IEnumerable<Word> Spread(IReadOnlyList<Word> words, int count) =>
        Enumerable.Range(0, count).Select(i => words[i * (words.Count - 1) / (count - 1)]);
}
