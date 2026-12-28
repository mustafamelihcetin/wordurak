using Wordurak.Core;
using Xunit.Abstractions;

namespace Wordurak.Tests;

/// <summary>Kelime verisinin kendisi. Listeye dokunan biri bir kuralı bozarsa burada görür.</summary>
public sealed class WordBookTests(ITestOutputHelper output)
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
    public void Karistirilabilirlik_iki_yonludur_ve_listede_olan_kelimelerdir()
    {
        foreach (var word in _book.Words)
            Assert.All(word.Confusable, c => Assert.Contains(word.Text, _book.Find(c)!.Confusable));
    }

    [Fact]
    public void Anlamdas_ve_kabul_listeleri_aranan_yaniti_icermez()
    {
        foreach (var word in _book.Words)
        {
            Assert.Empty((word.Also ?? []).Intersect(word.Forms, StringComparer.OrdinalIgnoreCase));
            Assert.DoesNotContain(word.Pair?.Answer, word.Pair?.Accept ?? []);
            Assert.All(word.Examples, e => Assert.Null(e.Accept));
            Assert.All(word.Examples, e => Assert.Empty((e.Also ?? []).Intersect(word.Forms, StringComparer.OrdinalIgnoreCase)));
            Assert.Null(word.Pair?.Also);
        }
    }

    [Fact]
    public void Seviyeler_listenin_esit_ucte_birleridir()
    {
        foreach (var count in new[] { 300, 299, 100 })
        {
            var words = _book.Words.Take(count).ToList();
            var levels = Enum.GetValues<Level>().Select(l => LevelCheck.WordsOf(words, l)).ToList();
            Assert.Equal(words, levels.SelectMany(l => l));
            Assert.All(levels, l => Assert.InRange(l.Count, count / 3, count / 3 + 1));
        }
    }

    /// <summary>Liste büyüyecek. Sınırlar, yavaş bir derleme sunucusunda da tutacak kadar geniştir.</summary>
    [Fact]
    public void Uc_bin_kelimeyle_acilis_ve_siradakini_secme_hizlidir()
    {
        var large = _book with
        {
            Words = [.. Enumerable.Range(0, 10).SelectMany(i => _book.Words.Select(w => w with { Text = $"{w.Text}{i}", Rank = w.Rank + i * 10_000 }))],
        };
        var json = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(large, System.Text.Json.JsonSerializerOptions.Web);
        var time = System.Diagnostics.Stopwatch.StartNew();
        var book = WordBook.Read(new MemoryStream(json));
        var load = time.Elapsed;
        Assert.Equal(3000, book.Words.Count);

        var clock = new TestClock();
        var progress = new Progress { Settings = new Settings { Level = Level.Hard } };
        foreach (var word in book.Words)
            progress.Words[word.Text] = new WordProgress { Step = 7, Due = clock.Now.AddDays(20) };
        progress.Words.Remove(book.Words[^1].Text);
        time.Restart();
        for (var i = 0; i < 100; i++)
            Assert.Equal(book.Words[^1], Scheduler.Next(book, progress, clock.Now, clock.LocalTimeZone, extensions: 0));
        var next = time.Elapsed / 100;

        output.WriteLine($"açılış {load.TotalMilliseconds:0} ms, sıradaki {next.TotalMilliseconds:0.00} ms");
        Assert.InRange(load.TotalMilliseconds, 0, 1000);
        Assert.InRange(next.TotalMilliseconds, 0, 50);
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
    public void Seviye_ornekleri_o_seviyenin_kelimeleridir()
    {
        foreach (var level in Enum.GetValues<Level>())
            Assert.Subset(LevelCheck.WordsOf(_book.Words, level).Select(w => w.Text).ToHashSet(), LevelCheck.Examples(level).Split(" · ").ToHashSet());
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
