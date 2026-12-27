using Wordurak.Core;

namespace Wordurak.Tests;

/// <summary>Kelime verisinin kendisi. Listeye dokunan biri bir kuralı bozarsa burada görür.</summary>
public sealed class WordBookTests
{
    private readonly WordBook _book = WordBook.Load();

    [Fact]
    public void Liste_300_farkli_kelimedir_ve_hepsinin_notu_vardir()
    {
        Assert.Equal(300, _book.Words.Select(w => w.Text).Distinct().Count());
        Assert.All(_book.Words, w => Assert.False(string.IsNullOrWhiteSpace(w.Note), w.Text));
    }

    [Fact]
    public void Her_cumlede_tam_bir_yanit_vardir()
    {
        foreach (var word in _book.Words)
        {
            Assert.Equal(2, word.Examples.Count);
            foreach (var sentence in word.Pair is null ? word.Examples : [.. word.Examples, word.Pair])
            {
                Assert.True(sentence.En.Count(c => c == '[') == 1 && sentence.En.Count(c => c == ']') == 1, sentence.En);
                Assert.Matches("^[A-Za-z'-]+$", sentence.Answer);
                Assert.Equal(sentence.En, $"{sentence.Before}[{sentence.Answer}]{sentence.After}");
                Assert.NotEmpty(sentence.Tr);
            }
        }
    }

    [Fact]
    public void Yanlis_secenekler_dogru_anlamla_cakismaz()
    {
        static HashSet<string> Meanings(string tr) => [.. tr.Split(',', ';').Select(m => m.Trim())];
        foreach (var word in _book.Words)
        {
            Assert.Equal(2, word.Wrong.Distinct().Count());
            Assert.All(word.Wrong, wrong => Assert.False(Meanings(wrong).Overlaps(Meanings(word.Tr)), $"{word.Text}: {wrong}"));
        }
    }

    [Fact]
    public void Benzerlik_iki_yonludur_ve_listede_olan_kelimelerdir()
    {
        foreach (var word in _book.Words)
            Assert.All(word.Similar, s => Assert.Contains(word.Text, _book.Find(s)!.Similar));
    }

    [Fact]
    public void Her_adim_seritte_sartnamedeki_gibi_gorunur()
    {
        IEnumerable<string> Strip(string word) =>
            Enumerable.Range(1, 7).Select(step => new Exercise(_book.Find(word)!, step).StripText);

        Assert.Equal(["apply", "başvurmak · a…", "başvurmak · a…", "a…", "apply", "başvurmak · a…", "a…"], Strip("apply"));
        Assert.Equal("d…", Strip("discuss").ElementAt(4)); // eşi yok
    }

    [Fact]
    public void Her_adimin_yaniti_dogru_cumleden_gelir()
    {
        IEnumerable<string> Answers(string word) =>
            Enumerable.Range(2, 6).Select(step => new Exercise(_book.Find(word)!, step).Answer);

        Assert.Equal(["apply", "apply", "apply", "for", "apply", "apply"], Answers("apply"));
        Assert.Equal(["discuss", "discuss", "discussed", "discuss", "discuss", "discussed"], Answers("discuss"));
    }

    [Fact]
    public void Harfler_hicbir_kelimede_dogru_sirada_verilmez_ve_secenekler_karisir()
    {
        var random = new Random(1);
        foreach (var word in _book.Words)
        {
            var letters = new Exercise(word, 2).ShuffledLetters(random);
            Assert.NotEqual(word.Text, letters);
            Assert.Equal(word.Text.Order(), letters.Order());
        }
        var places = _book.Words.Select(w => new Exercise(w, 1).Options(random).ToList().IndexOf(w.Tr)).ToList();
        Assert.All(Enumerable.Range(0, 3), place => Assert.InRange(places.Count(p => p == place), 60, 140));
    }
}
