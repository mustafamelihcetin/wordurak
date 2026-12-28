using Wordurak.Core;

namespace Wordurak.Tests;

/// <summary>
/// Kuralları sınayan testlerin kendi listesi: her seviyede 100 kelime. Gerçek listeye kelime eklemek ya da
/// sırasını değiştirmek bu testleri etkilemez; gerçek veriyi <see cref="WordBookTests"/> denetler.
/// </summary>
internal static class TestBook
{
    private const int WordsPerLevel = 100;

    public static WordBook Create()
    {
        using var stream = typeof(TestBook).Assembly.GetManifestResourceStream("test-words.json")!;
        var book = WordBook.Read(stream);
        var words = book.Words.ToList();
        foreach (var (level, firstRank) in new[] { (Level.Easy, 1000), (Level.Medium, 1300), (Level.Hard, 2700) })
        {
            for (var i = LevelCheck.WordsOf(book.Words, level).Count; i < WordsPerLevel; i++)
                words.Add(Filler(level, $"fil{(char)('a' + (int)level)}{(char)('a' + i / 26)}{(char)('a' + i % 26)}", firstRank + i));
        }
        return book with { Words = [.. words.OrderBy(w => w.Rank)] };
    }

    public static Word Filler(Level level, string text, int rank) => new(
        text, rank, "v", level, $"anlam {text}", $"not {text}",
        [new($"One [{text}] here.", "Birinci cümle."), new($"Two [{text}s] there.", "İkinci cümle.")],
        Confusable: [], Wrong: ["yanlış bir", "yanlış iki"]);
}
