using System.Text.Json;

namespace Wordurak.Core;

/// <param name="En">Yanıtın köşeli ayraçla işaretlendiği cümle: "They [discussed] it."</param>
/// <param name="Hint">Boşluğun yanında yalın hâli verilen kelime; yalnız bazı eşlerde vardır.</param>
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
    [property: System.Text.Json.Serialization.JsonPropertyName("word")] string Text,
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
