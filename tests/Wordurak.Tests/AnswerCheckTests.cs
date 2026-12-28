using Wordurak.Core;

namespace Wordurak.Tests;

public sealed class AnswerCheckTests
{
    private readonly WordBook _book = TestBook.Create();
    private readonly WordBook _realBook = WordBook.Load();

    private AnswerCheck Check(string word, int step, string typed) =>
        AnswerCheck.Run(_book, new Exercise(_book.Find(word)!, step), typed);

    private AnswerCheck Check(Word word, int step, string typed) =>
        AnswerCheck.Run(_realBook, new Exercise(word, step), typed);

    /// <summary>Doğru harfler olduğu gibi, yanlışlar parantezde, eksikler alt çizgi.</summary>
    private static string Marks(AnswerCheck check) => string.Concat(check.Marks.Select(m => m.Kind switch
    {
        MarkKind.Right => m.Letter.ToString(),
        MarkKind.Wrong => $"({m.Letter})",
        _ => "_",
    }));

    [Theory]
    [InlineData("discuss")]
    [InlineData("  Discuss ")]
    [InlineData("DISCUSS")]
    [InlineData("DİSCUSS")]
    [InlineData("dıscuss.")]
    [InlineData("discuss !")]
    public void Buyuk_kucuk_harf_bosluk_sondaki_noktalama_ve_Turkce_i_onemsiz(string typed) =>
        Assert.Equal(Verdict.Right, Check("discuss", 3, typed).Verdict);

    [Theory]
    [InlineData("dis cuss")]
    [InlineData("dişcuss")]
    [InlineData("discusses")]
    public void Baska_tolerans_yok(string typed) => Assert.Equal(Verdict.Wrong, Check("discuss", 3, typed).Verdict);

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(" . ")]
    public void Bos(string typed) => Assert.Equal(Verdict.Blank, Check("discuss", 3, typed).Verdict);

    [Theory]
    [InlineData("neighbor", 3, "neighbour")]
    [InlineData("neighbor", 4, "neighbours")]
    [InlineData("recognize", 3, "RECOGNİSE")]
    [InlineData("apologize", 3, "apologise")]
    public void Baska_yazim_dogru_sayilir(string word, int step, string typed) =>
        Assert.Equal(Verdict.Right, Check(word, step, typed).Verdict);

    [Theory]
    [InlineData("discus", "Bir harf eksik.")]
    [InlineData("dscuss", "Bir harf eksik.", "d_scuss")]
    [InlineData("discusss", "Bir harf fazla.")]
    [InlineData("discass", "Bir harf yanlış.", "disc(a)ss")]
    [InlineData("dicsuss", "Sırası karışmış.", "di(c)(s)uss")]
    [InlineData("dscus", "Birkaç harf eksik.")]
    [InlineData("diskas", "Birkaç harf farklı.")]
    [InlineData("damage", "Bu değil.", "")]
    public void Yanlisin_yeri_ve_turu_soylenir(string typed, string message, string? marks = null)
    {
        var check = Check("discuss", 3, typed);
        Assert.Equal((Verdict.Wrong, message), (check.Verdict, check.Message));
        if (marks is not null)
            Assert.Equal(marks, Marks(check));
    }

    [Fact]
    public void Yalin_hal_yazilinca_bicimin_degistigi_soylenir()
    {
        Assert.Equal("Kelime doğru. Burada -ed'li biçimi gerekiyor.", Check("discuss", 4, "discuss").Message);
        Assert.Equal("Kelime doğru. Burada -ed'li biçimi gerekiyor.", Check("discuss", 4, "discusses").Message);
        Assert.Equal("Kelime doğru. Burada yalın hâli gerekiyor.", Check("discuss", 3, "discussed").Message);
        Assert.Equal("d _ _ _ _ _ _", Check("discuss", 3, "damage").Pattern);
        Assert.Equal("Kelime doğru, bu cümlede biçimi değişiyor.", Check("avoid", 5, "eat").Message);
    }

    [Theory]
    [InlineData("catch", "catched", "Buradaki biçimi düzensizdir, -ed almaz.")]
    [InlineData("forget", "forgetted", "Buradaki biçimi düzensizdir, -ed almaz.")]
    [InlineData("worry", "worry", "Özne he, she ya da it; sonuna -s gelir.")]
    [InlineData("skill", "skill", "Burada çoğulu gerekiyor.")]
    [InlineData("prepare", "prepared", "Burada -ing'li biçimi gerekiyor.")]
    [InlineData("contain", "contain", "Burada -ed'li biçimi gerekiyor.")]
    [InlineData("affect", "affects", "Burada yalın hâli gerekiyor.")]
    public void Bicim_hatasinin_nedeni_soylenir(string word, string typed, string reason)
    {
        var check = AnswerCheck.Run(_realBook, new Exercise(_realBook.Find(word)!, 4), typed);
        Assert.Equal((Verdict.Wrong, "Kelime doğru. " + reason), (check.Verdict, check.Message));
    }

    [Fact]
    public void Cekimli_her_boslukta_yalin_hal_nedeniyle_birlikte_geri_cevrilir()
    {
        var inflected = 0;
        foreach (var word in _realBook.Words)
        {
            foreach (var exercise in new[] { new Exercise(word, 4), new Exercise(word, 5) })
            {
                if (exercise.AsksPair || AnswerCheck.Normalize(exercise.Answer) == word.Text)
                    continue;
                inflected++;
                var check = AnswerCheck.Run(_realBook, exercise, word.Text);
                Assert.StartsWith("Kelime doğru. ", check.Message);
                Assert.NotEqual("Burada yalın hâli gerekiyor.", check.Reason);
            }
        }
        Assert.True(inflected > 150);
    }

    [Fact]
    public void Es_sorusunda_ilgec_denetlenir_ve_baska_ilgec_harf_hatasi_sayilmaz()
    {
        Assert.Equal(Verdict.Right, Check("apply", 5, "for").Verdict);
        Assert.Equal("Bu değil.", Check("depend", 5, "in").Message);
    }

    [Fact]
    public void Anlamdas_yanitlarin_hicbiri_Bu_degil_iletisi_almaz()
    {
        foreach (var word in _realBook.Words)
        {
            foreach (var step in new[] { 3, 4, 5, 6, 7 })
            {
                foreach (var also in new Exercise(word, step).Also)
                {
                    var check = Check(word, step, also);
                    Assert.Equal((Verdict.Also, "Bu da olur, ama aradığım başka bir kelime."), (check.Verdict, check.Message));
                    var answer = new Exercise(word, step).Answer;
                    Assert.Equal(answer.Length, check.Pattern.Split(' ').Length);
                }
            }
        }
    }

    [Fact]
    public void Anlamdas_yanit_yalniz_kendi_sorusunda_gecerlidir()
    {
        Assert.Equal("Aradığım kelime “a” ile başlıyor.", Check("apologize", 4, "sorry").Message); // He never sorry to her
        Assert.Equal(Verdict.Wrong, Check("silence", 5, "with").Verdict); // with silence

        foreach (var word in _realBook.Words)
        {
            var first = word.Pair is null ? word.Examples[0].Also : null;
            var lists = new Dictionary<int, IReadOnlyList<string>?>
            {
                [3] = word.Also, [4] = word.Examples[1].Also, [5] = first, [6] = word.Also, [7] = word.Examples[1].Also,
            };
            foreach (var other in lists.Values.SelectMany(l => l ?? []).Distinct())
            {
                foreach (var (step, own) in lists)
                    Assert.Equal(own?.Contains(other) == true, Check(word, step, other).Message.StartsWith("Bu da olur"));
            }
        }
    }

    [Fact]
    public void Karistirilabilecek_kelime_anlamdas_sayilmaz()
    {
        // "argue" ile "discuss" aynı günlerde tanıtılmaz ama biri ötekinin yerine doğru değildir.
        Assert.Contains("argue", _book.Find("discuss")!.Confusable);
        Assert.Equal("Aradığım kelime “d” ile başlıyor.", Check("discuss", 3, "argue").Message);
    }

    [Fact]
    public void Isaretler_her_zaman_yazilani_geri_verir()
    {
        var random = new Random(7);
        foreach (var word in _realBook.Words)
        {
            for (var i = 0; i < 20; i++)
            {
                var letters = word.Text.ToList();
                letters[random.Next(letters.Count)] = (char)('a' + random.Next(26));
                if (random.Next(2) == 0)
                    letters.RemoveAt(random.Next(letters.Count));
                if (random.Next(2) == 0)
                    letters.Insert(random.Next(letters.Count + 1), 'x');
                var typed = string.Concat(letters);
                var check = Check(word, 3, typed);
                if (check.Marks.Count > 0)
                {
                    Assert.Equal(typed, string.Concat(check.Marks.Where(m => m.Kind != MarkKind.Missing).Select(m => m.Letter)));
                    Assert.Contains(check.Marks, m => m.Kind != MarkKind.Right);
                }
            }
        }
    }

    [Fact]
    public void Harf_taslarinda_yer_yer_isaretlenir()
    {
        var check = Check("discuss", 2, "dsicuss");
        Assert.Equal(("Sırası karışmış.", "d(s)(i)cuss"), (check.Message, Marks(check)));
    }
}
