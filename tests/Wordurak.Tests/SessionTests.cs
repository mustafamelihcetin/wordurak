using Wordurak.Core;

namespace Wordurak.Tests;

/// <summary>Kelimenin ne zaman değiştiği, hangi kelimenin geldiği ve yanıtın ne yaptığı.</summary>
public sealed class SessionTests : IDisposable
{
    private static readonly TimeSpan Idle = TimeSpan.FromSeconds(10);

    private readonly string _folder = Directory.CreateTempSubdirectory("wordurak-test-").FullName;
    private readonly TestClock _clock = new();
    private readonly WordBook _book = WordBook.Load();
    private readonly Progress _progress = new() { Settings = new Settings { Level = Level.Easy } };
    private readonly ProgressStore _store;
    private Session _session;

    public SessionTests()
    {
        _store = new ProgressStore(_folder, _clock);
        _session = new Session(_book, _progress, _store.Save, _clock);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private Exercise Current => _session.Current!;

    private string Shown => Current.Word.Text;

    private WordProgress Entry => _progress.Words[Shown];

    private bool Advance() => _session.Advance(Idle, inUse: false);

    private void AdvanceAfter(TimeSpan time)
    {
        _clock.Advance(time);
        Assert.True(Advance());
    }

    private Outcome AnswerRight() => Current.Kind == ExerciseKind.Guess
        ? _session.Guess(Current.Word.Tr)
        : _session.Submit(Current.Answer);

    /// <summary>Alıştırmayı hiçbir aşamasında doğru yanıt vermeden bitirir.</summary>
    private void AnswerWrong()
    {
        if (Current.Kind == ExerciseKind.Guess)
        {
            _session.Guess(Current.Word.Wrong[0]);
            return;
        }
        var wrong = Current.Kind == ExerciseKind.Build ? string.Concat(Current.Answer.Reverse()) + "q" : "qqq";
        while (_session.AwaitsReply)
            _session.Submit(wrong);
    }

    /// <summary>Şeride belli bir adımdaki kelimeyi koyar.</summary>
    private WordProgress Put(string word, int step)
    {
        var entry = _progress.Words[word] = new WordProgress { Step = step, Due = _clock.Now.AddMinutes(-1) };
        Assert.True(Advance());
        Assert.Equal(word, Shown);
        return entry;
    }

    private DateTimeOffset LocalMidnight(int daysLater) => new(_clock.Now.ToOffset(TimeSpan.FromHours(3)).Date.AddDays(daysLater), TimeSpan.FromHours(3));

    // --- Değişim anı ---

    [Theory]
    [InlineData(3.9, false)]
    [InlineData(4, true)]
    [InlineData(300, true)]
    [InlineData(301, false)]
    public void Kelime_yalniz_bosta_4_saniye_ile_5_dakika_arasinda_gelir(double idleSeconds, bool changes) =>
        Assert.Equal(changes, _session.Advance(TimeSpan.FromSeconds(idleSeconds), inUse: false));

    [Fact]
    public void Yanitlanmayan_kelime_10_dakika_dolmadan_degismez()
    {
        Advance();
        var first = Shown;
        _clock.Advance(TimeSpan.FromMinutes(10) - TimeSpan.FromSeconds(1));
        Assert.False(Advance());
        AdvanceAfter(TimeSpan.FromSeconds(1));
        Assert.NotEqual(first, Shown);
    }

    [Fact]
    public void Imlec_seritteyken_ya_da_kart_acikken_degismez()
    {
        Advance();
        _clock.Advance(TimeSpan.FromHours(1));
        Assert.False(_session.Advance(Idle, inUse: true));
    }

    [Fact]
    public void Yanittan_sonra_10_dakika_beklenmez_ama_bosta_ve_imlec_sarti_aranir()
    {
        Advance();
        var first = Current;
        AnswerRight();

        Assert.Same(first, _session.Current);
        Assert.False(_session.Advance(TimeSpan.FromSeconds(1), inUse: false));
        Assert.False(_session.Advance(Idle, inUse: true));
        Assert.True(Advance());
        Assert.NotEqual(first.Word, Current.Word);
    }

    // --- Yol ---

    [Fact]
    public void Dogru_yanitla_7_adim_1_saat_1_3_7_14_30_gun_arayla_gecilir_ve_6_adimda_ogrenilir()
    {
        Advance();
        var entry = Entry;
        void Pass(int nextStep, DateTimeOffset due)
        {
            Assert.False(entry.Learned && nextStep <= 7 && entry.Step < 7);
            Assert.True(AnswerRight().IsFinal);
            Assert.Equal((nextStep, due), (entry.Step, entry.Due));
            Assert.Equal(nextStep == 7, entry.Learned);
            _clock.Advance(entry.Due - _clock.Now);
            _progress.CurrentWord = Shown;
            _session = new Session(_book, _progress, _store.Save, _clock);
        }

        Pass(2, _clock.Now.AddHours(1));
        Pass(3, LocalMidnight(1));
        Pass(4, LocalMidnight(3));
        Pass(5, LocalMidnight(7));
        Pass(6, LocalMidnight(14));
        Pass(7, LocalMidnight(30));
        AnswerRight();
        Assert.True(entry is { Finished: true, Learned: true });
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 3)]
    [InlineData(4, 4)]
    [InlineData(5, 5)]
    [InlineData(6, 5)]
    [InlineData(7, 5)]
    public void Yanlis_yanitla_hicbir_adim_ilerlemez_ve_ertesi_gun_gelir(int step, int expected)
    {
        var entry = Put("discuss", step);
        entry.Learned = step == 7;
        AnswerWrong();
        Assert.Equal((expected, false, false, LocalMidnight(1)), (entry.Step, entry.Learned, entry.Finished, entry.Due));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(5)]
    [InlineData(7)]
    public void Bilmiyorum_dogru_yaniti_hemen_gosterir_ve_ilerletmez(int step)
    {
        var entry = Put("discuss", step);
        var outcome = step == 1 ? _session.Guess(null) : _session.GiveUp();
        Assert.True(outcome is { IsFinal: true, ShowNote: true });
        Assert.Equal(Math.Min(step, 5), entry.Step);
    }

    [Fact]
    public void Tahmin_yanlissa_iki_anlam_birlikte_soylenir()
    {
        Put("discuss", 1);
        Assert.Equal("“merak etmek” değil, “konuşmak, görüşmek” demek.", _session.Guess("merak etmek").Message);
    }

    [Fact]
    public void Bos_yanit_ikinci_deneme_sormadan_dogruyu_gosterir()
    {
        Put("discuss", 3);
        Assert.Equal("Doğrusu “discuss”. Yarın yeniden sorarım.", _session.Submit("  ").Message);
        Assert.False(_session.AwaitsReply);
    }

    [Fact]
    public void Ikinci_denemede_dogru_yanit_ilerletmez()
    {
        var entry = Put("discuss", 3);
        var retry = _session.Submit("discus");
        Assert.Equal((false, "Bir harf eksik."), (retry.IsFinal, retry.Message));

        Assert.Equal("Oldu. Yarın bir daha bakalım.", _session.Submit("discuss").Message);
        Assert.Equal((3, LocalMidnight(1), null), (entry.Step, entry.Due, entry.WrongTry));
    }

    [Fact]
    public void Karti_ya_da_programi_kapatmak_ilk_deneme_hakkini_geri_vermez()
    {
        Put("discuss", 3);
        _session.Submit("discus");
        _session.KeepDraft("discu");

        var saved = _store.Load();
        _session = new Session(_book, saved, _store.Save, _clock);
        Assert.Equal("Bir harf eksik.", _session.PendingRetry!.Message);
        Assert.Equal("discu", _session.Draft);
        _session.Submit("discuss");
        Assert.Equal(3, saved.Words["discuss"].Step);
    }

    [Fact]
    public void Benzer_kelime_bir_kez_hak_yakmaz()
    {
        var entry = Put("discuss", 3);
        var similar = _session.Submit("argue");
        Assert.Equal((false, "Bu da olabilir; aradığım d… ile başlıyor."), (similar.IsFinal, similar.Message));
        Assert.Null(entry.WrongTry);
        Assert.Equal("Doğru.", _session.Submit("discuss").Message);
        Assert.Equal(4, entry.Step);
    }

    [Fact]
    public void Benzer_kelime_ikinci_kez_yanlis_sayilir()
    {
        var entry = Put("discuss", 3);
        _session.Submit("argue");
        Assert.False(_session.Submit("negotiate").IsFinal);
        Assert.Equal("negotiate", entry.WrongTry);
        Assert.True(_session.Submit("argue").IsFinal);
        Assert.Equal(3, entry.Step);
    }

    [Fact]
    public void Not_dogru_yanitta_yalniz_5_adimda_gosterilir()
    {
        foreach (var step in new[] { 2, 3, 4, 5, 6, 7 })
        {
            Put(_book.Words[step].Text, step);
            Assert.Equal(step == 5, AnswerRight().ShowNote);
        }
    }

    // --- "Bunu biliyorum" ---

    [Fact]
    public void Bunu_biliyorum_yazarak_sinar_ve_dogruysa_14_gun_sonra_6_adimda_sorar()
    {
        var entry = Put("discuss", 1);
        _session.StartExam();
        Assert.Equal((ExerciseKind.Type, "konuşmak, görüşmek · d…"), (Current.Kind, Current.StripText));
        Assert.Equal(1, entry.Step);

        AnswerRight();
        Assert.Equal((6, false, false, LocalMidnight(14)), (entry.Step, entry.Exam, entry.Learned, entry.Due));
    }

    [Theory]
    [InlineData("discus", "discuss")]
    [InlineData("qqq", "qqq")]
    [InlineData("")]
    public void Bunu_biliyorum_ilk_denemede_dogru_degilse_1_adimdan_surer(params string[] answers)
    {
        var entry = Put("discuss", 1);
        _session.StartExam();
        foreach (var answer in answers)
            _session.Submit(answer);
        Assert.False(_session.AwaitsReply);
        Assert.Equal((1, false, LocalMidnight(1)), (entry.Step, entry.Exam, entry.Due));
    }

    // --- Dokunulmayan kelime ---

    [Fact]
    public void Dokunulmayan_kelime_ne_ilerler_ne_geriler()
    {
        var entry = Put("discuss", 4);
        for (var i = 0; i < 200; i++)
        {
            _clock.Advance(TimeSpan.FromHours(3));
            Advance();
        }
        Assert.Equal((4, false), (entry.Step, entry.Finished));
    }

    // --- Yeni kelime sınırları ---

    [Fact]
    public void Vakti_gelmis_5_kelime_varken_ertesi_gun_bile_yeni_gelmez()
    {
        Advance();
        for (var i = 0; i < 300; i++)
            AdvanceAfter(TimeSpan.FromMinutes(15));

        Assert.Equal(5, _progress.Words.Count);
    }

    [Fact]
    public void Yanitlanmayan_kelimeler_iki_kelimeye_takilmadan_donusumlu_gelir()
    {
        Advance();
        var round = new List<string>();
        for (var i = 0; i < 6; i++)
        {
            round.Add(Shown);
            AdvanceAfter(TimeSpan.FromMinutes(10));
        }
        Assert.Equal(3, round.Take(3).Distinct().Count());
        Assert.Equal(round.Take(3), round.Skip(3));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(5)]
    public void Gunde_secilen_sayida_yeni_kelime_gelir_ve_sinir_yerel_gece_yarisinda_yenilenir(int perDay)
    {
        _session.Settings = _session.Settings with { NewWordsPerDay = perDay };
        _clock.SetWallClock(new DateTimeOffset(2027, 1, 4, 20, 40, 0, TimeSpan.Zero)); // yerel 23.40
        for (var i = 0; i < perDay; i++)
        {
            Assert.True(Advance());
            AnswerRight();
        }

        Assert.True(Advance());
        Assert.Null(_session.Current);

        _clock.Advance(TimeSpan.FromMinutes(19)); // 23.59
        Assert.False(Advance());
        _clock.Advance(TimeSpan.FromMinutes(1)); // 00.00
        Assert.True(Advance());
        Assert.Equal(perDay + 1, _progress.Words.Count);
    }

    [Fact]
    public void Benzeri_ilk_uc_adimdayken_kelime_tanitilmaz()
    {
        // suppose; benzerleri assume, estimate, guess
        var suppose = _book.Find("suppose")!;
        foreach (var word in _book.Words.Take(_book.Words.ToList().IndexOf(suppose)))
            _progress.Words[word.Text] = new WordProgress { Finished = true, Step = 7 };
        var assume = _progress.Words["assume"] = new WordProgress { Step = 3, Due = _clock.Now.AddDays(5) };

        Advance();
        Assert.NotEqual("suppose", Shown);

        assume.Step = 4;
        AdvanceAfter(TimeSpan.FromMinutes(10));
        Assert.Equal("suppose", Shown);
    }

    [Fact]
    public void Vakti_gelen_kelime_yeniden_once_gelir()
    {
        Advance();
        var first = Shown;
        AnswerRight();
        Advance();
        AdvanceAfter(TimeSpan.FromHours(1));
        Assert.Equal((first, 2), (Shown, Current.Step));
    }

    [Fact]
    public void Vakti_gelenlerden_en_uzun_suredir_gosterilmeyen_secilir()
    {
        foreach (var (index, days) in new[] { (8, 2), (9, 6), (7, 4) })
        {
            _progress.Words[_book.Words[index].Text] = new WordProgress
            {
                Step = 3, LastShown = _clock.Now.AddDays(-days), Due = _clock.Now.AddDays(-1),
            };
        }
        Advance();
        Assert.Equal(_book.Words[9], Current.Word);
    }

    // --- Seviye ---

    [Fact]
    public void Seviye_degisince_siradaki_yeni_kelime_yeni_duzeyden_gelir_baslanmislar_aynen_kalir()
    {
        Advance();
        AnswerRight();
        Advance();
        _session.Submit("yarım");
        var before = System.Text.Json.JsonSerializer.Serialize(_progress.Words);

        _session.Settings = _session.Settings with { Level = Level.Hard };
        Assert.Equal(before, System.Text.Json.JsonSerializer.Serialize(_store.Load().Words));

        AdvanceAfter(TimeSpan.FromMinutes(10));
        Assert.Equal(_book.Words[200], Current.Word);
    }

    [Fact]
    public void Seviye_bitince_sonrakine_en_sonda_kolay_kalanlara_gecilir()
    {
        var order = LevelCheck.NewWordOrder(_book.Words, Level.Medium).ToList();
        Assert.Equal([_book.Words[100], _book.Words[200], _book.Words[0], _book.Words[99]], [order[0], order[100], order[200], order[299]]);
        Assert.Equal(300, order.Distinct().Count());
    }

    [Fact]
    public void Olcum_her_duzeyden_7_7_6_farkli_soru_sorar()
    {
        var questions = LevelCheck.Questions(_book.Words);
        Assert.Equal([7, 7, 6], Enum.GetValues<Level>().Select(l => LevelCheck.WordsOf(_book.Words, l).Count(questions.Contains)));
        Assert.Equal(20, questions.Distinct().Count());
    }

    [Theory]
    [InlineData(4, 7, 6, Level.Easy)] // 4/7 = %57
    [InlineData(5, 4, 6, Level.Medium)] // 5/7 = %71
    [InlineData(7, 5, 4, Level.Hard)] // 4/6 = %67
    [InlineData(7, 7, 6, Level.Hard)]
    [InlineData(0, 0, 0, Level.Easy)]
    public void Olcum_dogru_orani_yuzde_70_altinda_kalan_ilk_duzeyi_secer(int easy, int medium, int hard, Level expected)
    {
        var questions = LevelCheck.Questions(_book.Words);
        var answers = questions.Select((word, i) => (word, right: i < 7 ? i < easy : i < 14 ? i - 7 < medium : i - 14 < hard))
            .ToDictionary(x => x.word, x => x.right);
        Assert.Equal(expected, LevelCheck.Choose(_book.Words, answers));
    }

    [Fact]
    public void Olcumde_bilinen_kelime_14_gun_sonra_6_adimda_gelir_ve_gunluk_siniri_harcamaz()
    {
        Advance();
        var started = Entry;
        _session.SkipAhead(Current.Word);
        Assert.Equal(1, started.Step);

        foreach (var word in _book.Words.Skip(50).Take(10))
            _session.SkipAhead(word);
        var skipped = _progress.Words[_book.Words[50].Text];
        Assert.Equal((6, false, LocalMidnight(14)), (skipped.Step, skipped.Learned, skipped.Due));

        AnswerRight();
        Advance();
        Assert.Equal(1, Current.Step);
    }

    // --- Saat değişimi ---

    [Fact]
    public void Saat_geri_alininca_takilmaz_ve_araliklar_korunur()
    {
        _clock.SetWallClock(new DateTimeOffset(2030, 1, 1, 9, 0, 0, TimeSpan.Zero));
        Advance();
        var first = Shown;
        AnswerRight();
        Advance();
        var second = Shown;

        _clock.SetWallClock(new DateTimeOffset(2027, 1, 4, 9, 0, 0, TimeSpan.Zero));
        Assert.False(Advance());
        AdvanceAfter(TimeSpan.FromMinutes(10));
        Assert.NotEqual(second, Shown);
        AdvanceAfter(TimeSpan.FromHours(1));
        Assert.Equal(first, Shown);
    }

    // --- Kayıtla birlikte ---

    [Fact]
    public void Bugun_gizle_yeniden_acilinca_da_surer_ve_ertesi_yerel_gun_biter()
    {
        _session.HiddenToday = true;
        _session = new Session(_book, _store.Load(), _store.Save, _clock);
        Assert.True(_session.HiddenToday);

        _clock.SetWallClock(new DateTimeOffset(2027, 1, 4, 20, 59, 0, TimeSpan.Zero)); // yerel 23.59
        Assert.True(_session.HiddenToday);
        _clock.Advance(TimeSpan.FromMinutes(1));
        Assert.False(_session.HiddenToday);
    }

    [Fact]
    public void Sonuc_Submit_donmeden_diske_yazilmis_olur()
    {
        Put("discuss", 3);
        AnswerRight();
        var saved = _store.Load();
        Assert.Equal(4, saved.Words["discuss"].Step);
        Assert.Null(saved.CurrentWord);
    }

    [Fact]
    public void Yeniden_acilinca_yanit_bekleyen_kelime_seritte_durur()
    {
        Advance();
        var word = Shown;
        _session = new Session(_book, _store.Load(), _store.Save, _clock);
        Assert.Equal(word, Shown);
        Assert.False(Advance());
    }

    [Fact]
    public void Kayit_basarisiz_olursa_program_surer_ve_sonra_yeniden_dener()
    {
        Put("discuss", 3);
        using (File.Open(Path.Combine(_folder, "progress.json"), FileMode.Open, FileAccess.Read, FileShare.None))
            AnswerRight();
        Assert.Equal(3, _store.Load().Words["discuss"].Step);

        _session.RetrySave();
        Assert.Equal(4, _store.Load().Words["discuss"].Step);
    }

    [Fact]
    public void Kelimelerim_ogrenilenleri_ayirir()
    {
        _progress.Words["supply"] = new WordProgress { Step = 7, Learned = true };
        _progress.Words["discuss"] = new WordProgress { Step = 6 };
        _progress.Words["avoid"] = new WordProgress { Step = 2 };
        var words = _session.WordsByLearned();
        Assert.Equal(["avoid", "discuss"], words[false].Select(w => w.Text));
        Assert.Equal(["supply"], words[true].Select(w => w.Text));
    }

    // --- 60 günlük benzetim ---

    /// <summary>Her gün sabah ve akşam oturup gelen her şeyi yanıtlar.</summary>
    /// <returns>Gün başına yapılan alıştırma sayısı.</returns>
    private List<int> Simulate(int days, Func<int, bool> isAway, Func<bool> answersRight, Dictionary<string, int> encounters)
    {
        // Binlerce yanıtın her birini gerçekten diske yazmak dakikalar sürerdi.
        _session = new Session(_book, _progress, _ => { }, _clock);
        var perDay = new List<int>();
        var morning = new DateTimeOffset(2027, 1, 4, 6, 0, 0, TimeSpan.Zero);
        for (var day = 0; day < days; day++)
        {
            var count = 0;
            foreach (var hour in new[] { 0, 11 })
            {
                if (isAway(day))
                    continue;
                _clock.SetWallClock(morning.AddDays(day).AddHours(hour));
                while (Advance() && _session.Current is not null)
                {
                    encounters[Shown] = encounters.GetValueOrDefault(Shown) + 1;
                    if (answersRight())
                        AnswerRight();
                    else
                        AnswerWrong();
                    count++;
                    _clock.Advance(TimeSpan.FromSeconds(20));
                    Assert.InRange(count, 0, 100);
                }
            }
            perDay.Add(count);
        }
        return perDay;
    }

    [Fact]
    public void Benzetim_hep_dogru_yapan_kelime_basina_7_karsilasma_gunde_en_cok_25()
    {
        var encounters = new Dictionary<string, int>();
        var perDay = Simulate(60, _ => false, () => true, encounters);

        Assert.InRange(perDay.Max(), 1, 25);
        var finished = _progress.Words.Where(w => w.Value.Finished).Select(w => w.Key).ToList();
        Assert.True(finished.Count >= 12, $"{finished.Count} kelime bitti");
        Assert.All(finished, word => Assert.Equal(7, encounters[word]));
        Assert.All(encounters.Values, count => Assert.InRange(count, 1, 7));
        Assert.Equal(180, _progress.Words.Count);
    }

    [Fact]
    public void Benzetim_uc_gun_ara_verince_yigilma_olmaz()
    {
        var perDay = Simulate(60, day => day is >= 30 and < 33, () => true, []);
        Assert.InRange(perDay.Max(), 1, 25);
        // Birikenler bir hafta içinde erir ve yeni kelimeler yeniden günde 3'e döner.
        var introduced = _progress.Words.Values.GroupBy(w => Scheduler.LocalDay(w.Introduced!.Value, _clock.LocalTimeZone))
            .ToDictionary(g => g.Key, g => g.Count());
        var back = new DateOnly(2027, 1, 4).AddDays(33);
        Assert.All(Enumerable.Range(7, 15), i => Assert.Equal(3, introduced.GetValueOrDefault(back.AddDays(i))));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Benzetim_yuzde_30_yanlis_yapan_takilmaz(int seed)
    {
        var random = new Random(seed);
        var perDay = Simulate(120, _ => false, () => random.NextDouble() >= 0.3, []);
        Assert.InRange(perDay.Max(), 1, 25);
        Assert.All(perDay, count => Assert.True(count > 0));
        // İlk 10 günde başlanan her kelime yolun sonuna yaklaşmış olmalı; hiçbiri unutulmaz.
        var early = _progress.Words.Values.Where(w => w.Introduced < new DateTimeOffset(2027, 1, 14, 0, 0, 0, TimeSpan.Zero)).ToList();
        Assert.True(early.Count(w => w.Learned) >= early.Count * 0.6, $"{early.Count(w => w.Learned)}/{early.Count}");
        Assert.All(_progress.Words.Values, w => Assert.True(w.Finished || w.Due > _clock.Now.AddDays(-7)));
    }

    [Fact]
    public void Benzetim_hep_yanlis_yapan_hicbir_kelimeyi_ilerletemez()
    {
        Simulate(60, _ => false, () => false, []);
        Assert.All(_progress.Words.Values, w => Assert.Equal((1, false), (w.Step, w.Learned)));
    }
}
