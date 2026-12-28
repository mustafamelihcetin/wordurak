namespace Wordurak.Core;

/// <summary>Sıklık sırasına göre üç seviye ve hangisinin uygun olduğunu bulan 20 soruluk ölçüm.</summary>
public static class LevelCheck
{
    private const double EnoughRight = 0.7;

    public static IReadOnlyList<Word> WordsOf(IReadOnlyList<Word> words, Level level) =>
        [.. words.Where(w => LevelOf(w) == level)];

    /// <summary>
    /// Önce seçili seviye. Bitince en yakın kolay seviye: İleri seçen kişi bir anda en kolay kelimelere
    /// düşmez. Kolaylar da bitince daha zor seviyeler.
    /// </summary>
    public static IEnumerable<Level> LevelOrder(Level chosen) =>
        Enum.GetValues<Level>().OrderBy(l => l <= chosen ? chosen - l : (int)l + (int)Level.Hard);

    public static IEnumerable<Word> NewWordOrder(IReadOnlyList<Word> words, Level chosen) =>
        LevelOrder(chosen).SelectMany(level => WordsOf(words, level));

    public static string Name(this Level level) => level switch
    {
        Level.Easy => "Kolay",
        Level.Medium => "Orta",
        _ => "İleri",
    };

    /// <summary>Seviyenin havasını veren, elle seçilmiş üç kelime.</summary>
    public static string Examples(Level level) => level switch
    {
        Level.Easy => "avoid · notice · trust",
        Level.Medium => "afford · convince · pursue",
        _ => "hesitate · apologize · pretend",
    };

    /// <summary>Kolaydan zora 7, 7 ve 6 soru; seviyede o kadar kelime yoksa olanların hepsi.</summary>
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

    /// <summary>Sınırlar sabittir: listenin payına göre olsaydı her kelime eklenişinde kelimeler seviye değiştirirdi.</summary>
    public static Level LevelOf(Word word) => word.Rank switch
    {
        <= 1200 => Level.Easy,
        <= 1900 => Level.Medium,
        _ => Level.Hard,
    };

    private static IEnumerable<Word> Spread(IReadOnlyList<Word> words, int count) => words.Count <= count
        ? words
        : Enumerable.Range(0, count).Select(i => words[i * (words.Count - 1) / (count - 1)]);
}
