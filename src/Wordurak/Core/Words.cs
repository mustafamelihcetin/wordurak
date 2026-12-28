using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Wordurak.Core;

/// <param name="En">Yanıtın köşeli ayraçla işaretlendiği cümle: "They [discussed] it."</param>
/// <param name="Hint">Eşin yalın hâli (avoid eating); varsa sorulan yalnız kelimenin kendisidir.</param>
/// <param name="Accept">Yaygını işaretli olan yanıtın yanında, doğru sayılan öteki yanıtlar.</param>
/// <param name="Also">Bu cümlenin boşluğunda anlamca doğru ama aranmayan yanıtlar.</param>
public sealed record Sentence(string En, string Tr, string? Hint = null, IReadOnlyList<string>? Accept = null, IReadOnlyList<string>? Also = null)
{
    public string Before => En[..En.IndexOf('[')];
    public string Answer => En[(En.IndexOf('[') + 1)..En.IndexOf(']')];
    public string After => En[(En.IndexOf(']') + 1)..];
    public string Plain => Before + Answer + After;
}

/// <param name="Pos">Sözcük türü: n, v, adj, adv, prep, conj.</param>
/// <param name="Level">Elle verilir: sık geçen kelime kolay kelime demek değildir (seek sık ama zor, borrow seyrek ama kolay).</param>
/// <param name="Pair">Kelimenin yanında gelen ilgeci ya da biçimi soran cümle; her kelimede yoktur.</param>
/// <param name="Confusable">Karışmasın diye aynı günlerde tanıtılmayan kelimeler. Yanıt denetiminde yeri yoktur.</param>
/// <param name="Also">Yalnız Türkçesinden yazılırken anlamca doğru ama aranmayan yanıtlar.</param>
/// <param name="Wrong">Seçeneklerdeki yanlış anlamlar.</param>
/// <param name="First">Seviyeye başlayanın ilk kelimelerinden kaçıncısı: kısa ve notu hemen işe yarayanlar.</param>
public sealed record Word(
    [property: JsonPropertyName("word")] string Text,
    int Rank,
    string Pos,
    Level Level,
    string Tr,
    string Note,
    IReadOnlyList<Sentence> Examples,
    IReadOnlyList<string> Confusable,
    IReadOnlyList<string> Wrong,
    IReadOnlyList<string>? Also = null,
    Sentence? Pair = null,
    int? First = null)
{
    /// <summary>Kelimenin listemizde geçen bütün biçimleri: discuss, discussed.</summary>
    public IEnumerable<string> Forms => Examples.Select(e => e.Answer).Prepend(Text);

    /// <summary>
    /// Eş cümlesinde kelimenin kendisini soran boşluk; eşi hemen ardından geliyorsa ikisi birlikte sorulur:
    /// "She wants to [apply for] the job." Kelime cümlede geçmiyorsa null.
    /// </summary>
    [JsonIgnore]
    public Sentence? PairGap { get; } = FindPairGap(Text, Examples, Pair);

    /// <summary>Bu kelimeden kurallı biçimde türeyenler; "catched" gibi yanlış kurulmuş olanlar da.</summary>
    public static IEnumerable<string> Derived(string word)
    {
        List<string> stems = [word];
        if (word.EndsWith('e'))
            stems.Add(word[..^1]);
        if (word.EndsWith('y'))
            stems.Add(word[..^1] + "i");
        return stems.SelectMany(stem => new[] { "es", "d", "ed", "ing" }.Select(ending => stem + ending))
            .Concat([word + word[^1] + "ed", word + word[^1] + "ing"])
            .Concat(word.EndsWith('s') ? [] : [word + "s"]);
    }

    private static Sentence? FindPairGap(string text, IReadOnlyList<Sentence> examples, Sentence? pair)
    {
        if (pair is null)
            return null;
        var forms = examples.Select(e => e.Answer).Prepend(text).Concat(Derived(text)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var plain = pair.Plain;
        if (Regex.Matches(plain, "[A-Za-z]+").FirstOrDefault(m => forms.Contains(m.Value)) is not { } found)
            return null;
        var end = found.Index + found.Length;
        var isJoined = pair.Hint is null && end + 1 == pair.Before.Length;
        if (isJoined)
            end = pair.Before.Length + pair.Answer.Length;
        return new($"{plain[..found.Index]}[{plain[found.Index..end]}]{plain[end..]}", pair.Tr, Also: pair.Also,
            Accept: isJoined ? pair.Accept?.Select(a => $"{found.Value} {a}").ToList() : null);
    }
}

/// <param name="Variants">Doğru sayılan başka yazımlar: neighbor için neighbour.</param>
/// <param name="Words">Sık geçenden seyrek geçene sıralı.</param>
public sealed record WordBook(IReadOnlyDictionary<string, string[]> Variants, IReadOnlyList<Word> Words)
{
    public Word? Find(string? text) => Words.FirstOrDefault(w => w.Text == text);

    /// <summary>Exe'ye gömülü listeyi okur.</summary>
    public static WordBook Load()
    {
        using var stream = typeof(WordBook).Assembly.GetManifestResourceStream("words.json")!;
        return Read(stream);
    }

    public static WordBook Read(Stream stream)
    {
        var book = JsonSerializer.Deserialize<WordBook>(stream, JsonSerializerOptions.Web)!;
        return book with { Words = [.. book.Words.OrderBy(w => w.Rank)] };
    }
}
