using Wordurak.Core;

namespace Wordurak.Tests;

/// <summary>Kelimenin ne zaman değiştiği, hangi kelimenin geldiği ve yanıtın ne yaptığı.</summary>
public sealed class SessionTests : IDisposable
{
    private static readonly TimeSpan Idle = TimeSpan.FromSeconds(10);

    private readonly string _folder = Directory.CreateTempSubdirectory("wordurak-test-").FullName;
    private readonly TestClock _clock = new();
    private readonly WordBook _book = TestBook.Create();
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

    /// <summary>Yanıtlanmış soru varsa kartı kapatmış gibi sıradakine geçer, sonra uygun anı bekler.</summary>
    private bool NextOrAdvance()
    {
        _session.MoveOn();
        return _session.Current is not null || Advance();
    }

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
        _session.MoveOn();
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

    // --- Yanıttan sonrası ---

    [Fact]
    public void Yanittan_sonra_kart_kapaninca_kelime_ayni_cagrida_degisir()
    {
        Advance();
        for (var i = 0; i < 3; i++)
        {
            var answered = Current;
            AnswerRight();
            Assert.True(_session.IsAnswered);
            _session.MoveOn(); // boşta süre ve imleç sorulmaz
            Assert.NotEqual(answered.Word, _session.Current?.Word);
        }
        Assert.Null(_session.Current);
        Assert.Equal(["Şimdilik bu kadar.", ""], [_session.Rest.Message, _session.Rest.Tomorrow]);
    }

    [Fact]
    public void Yanitlanmamis_soru_MoveOn_ile_atlanmaz()
    {
        Advance();
        var current = Current;
        _session.MoveOn(touring: true);
        Assert.Same(current, _session.Current);
    }

    [Fact]
    public void Ilk_gun_Devam_ile_uc_tahmin_sonra_uc_harf_dizme_yapilir()
    {
        _session.MoveOn();
        Assert.Equal("Bu kelimeyi birkaç gün boyunca farklı yollardan soracağım.", _session.Notice);
        var tour = new List<(string Word, int Step)>();
        Outcome outcome;
        do
        {
            tour.Add((Shown, Current.Step));
            outcome = AnswerRight();
            Assert.Equal(outcome.Rest is null, tour.Count < 6);
            _session.MoveOn(touring: true);
        }
        while (_session.Current is not null);

        Assert.Equal("", _session.Notice);
        Assert.Equal([1, 1, 1, 2, 2, 2], tour.Select(t => t.Step));
        Assert.Equal(tour.Take(3).Select(t => t.Word), tour.Skip(3).Select(t => t.Word));
        Assert.Equal("Bugünlük bitti.", outcome.Rest!.Message);
        Assert.Equal($"Yarın: {string.Join(", ", _book.Words.Where(w => _progress.Words.ContainsKey(w.Text)).Select(w => w.Text))}.", outcome.Rest.Tomorrow);
    }

    [Fact]
    public void Bilinmeyen_kelimelerle_de_ayni_tur_yapilir()
    {
        _session.MoveOn();
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal("Sırada harflerinden kurmak var.", _session.Guess(null).WhatNext);
            _session.MoveOn(touring: true);
        }
        Assert.Equal(2, Current.Step);
    }

    [Fact]
    public void Turda_ayni_kelimenin_iki_adimi_yalniz_baska_kelime_kalmadiysa_art_arda_gelir()
    {
        _session.Settings = _session.Settings with { NewWordsPerDay = 1 };
        _session.MoveOn();
        var only = Shown;
        AnswerRight();
        _session.MoveOn(touring: true);
        Assert.Equal((only, 2), (Shown, Current.Step));

        // Kur adımı bekleyen iki kelime varken az önce yapılan öne geçmez.
        _progress.Words.Clear();
        _progress.CurrentWord = null;
        Put("discuss", 1).Introduced = _clock.Now;
        AnswerRight();
        _progress.Words["avoid"] = new WordProgress { Step = 2, LastShown = _clock.Now.AddHours(1), Due = _clock.Now.AddMinutes(30) };
        _session.MoveOn(touring: true);
        Assert.Equal("avoid", Shown);
    }

    [Fact]
    public void Tur_sayilan_adimlari_ve_yarina_kalan_harfleri_one_cekmez()
    {
        _session.Settings = _session.Settings with { NewWordsPerDay = 1 };
        var entry = Put("discuss", 2);
        entry.Introduced = _clock.Now;
        AnswerWrong();
        _session.MoveOn(touring: true);
        Assert.Null(_session.Current);

        for (var step = 3; step <= 7; step++)
        {
            Put("discuss", step).Introduced = _clock.Now;
            AnswerRight();
            _session.MoveOn(touring: true);
            Assert.Null(_session.Current);
        }
    }

    [Fact]
    public void Devam_denmezse_2_adim_1_saat_bekler()
    {
        _session.Settings = _session.Settings with { NewWordsPerDay = 1 };
        _session.MoveOn();
        AnswerRight();
        _session.MoveOn();
        Assert.Null(_session.Current);
        _clock.Advance(TimeSpan.FromMinutes(59));
        Assert.False(Advance());
        _clock.Advance(TimeSpan.FromMinutes(1));
        Assert.True(Advance());
    }

    [Theory]
    [InlineData(2, true, "Yarın yeniden sorarım.")]
    [InlineData(3, true, "3 gün sonra yeniden sorarım.")]
    [InlineData(4, true, "7 gün sonra yeniden sorarım.")]
    [InlineData(5, true, "14 gün sonra yeniden sorarım.")]
    [InlineData(6, true, "Öğrendin. Üç ay sonra son kez sorarım.")]
    [InlineData(7, true, "Öğrendin. Bu kelimeyi artık sormayacağım.")]
    [InlineData(2, false, "Yarın yeniden sorarım.")]
    [InlineData(6, false, "Yarın yeniden sorarım.")]
    public void Sonuc_kelimenin_ne_zaman_donecegini_soyler(int step, bool right, string expected)
    {
        Put("discuss", step);
        Assert.Equal(expected, (right ? AnswerRight() : _session.GiveUp()).WhatNext);
    }

    [Fact]
    public void Bir_kelime_daha_gunde_5_kez_denebilir_ve_ertesi_gun_siradan_sinira_donulur()
    {
        _session.Settings = _session.Settings with { NewWordsPerDay = 1 };
        void FinishTour()
        {
            for (; _session.Current is not null; _session.MoveOn(touring: true))
                AnswerRight();
        }

        _session.MoveOn();
        FinishTour();
        for (var i = 1; i <= Scheduler.ExtensionsPerDay; i++)
        {
            Assert.True(_session.Rest.CanExtend);
            _session.Extend();
            Assert.Equal((1, i + 1), (Current.Step, _progress.Words.Count));
            FinishTour();
        }
        Assert.False(_session.Rest.CanExtend);
        _session.Extend();
        Assert.Null(_session.Current);
        Assert.Equal((5, new DateOnly(2027, 1, 4)), (_store.Load().ExtendedCount, _store.Load().ExtendedOn));

        _clock.Advance(TimeSpan.FromDays(1));
        _session.MoveOn();
        FinishTour();
        Assert.Equal(7, _progress.Words.Count(w => w.Value.Introduced is not null));
    }

    // --- Yol ---

    [Fact]
    public void Dogru_yanitla_7_adim_1_saat_1_3_7_14_90_gun_arayla_gecilir_ve_6_adimda_ogrenilir()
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
            _progress.CurrentWord = entry == _progress.Words["discuss"] ? "discuss" : null;
            _session = new Session(_book, _progress, _store.Save, _clock);
        }

        Pass(2, _clock.Now.AddHours(1));
        Pass(3, LocalMidnight(1));
        Pass(4, LocalMidnight(3));
        Pass(5, LocalMidnight(7));
        Pass(6, LocalMidnight(14));
        Pass(7, LocalMidnight(90));
        AnswerRight();
        Assert.True(entry is { Finished: true, Learned: true });
    }

    [Theory]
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
    [InlineData(2)]
    [InlineData(5)]
    [InlineData(7)]
    public void Bilmiyorum_dogru_yaniti_hemen_gosterir_ve_ilerletmez(int step)
    {
        var entry = Put("discuss", step);
        Assert.True(_session.GiveUp() is { IsFinal: true, ShowNote: true });
        Assert.Equal(Math.Min(step, 5), entry.Step);
    }

    [Fact]
    public void Tahmin_olcmez_tanitir_yanlis_da_olsa_harf_dizmeye_gecer_ama_sayilmaz()
    {
        foreach (var option in new[] { null, "merak etmek", "konuşmak, görüşmek" })
        {
            var entry = Put("discuss", 1);
            Assert.True(_session.Guess(option) is { IsFinal: true, ShowNote: true });
            Assert.Equal((2, false, _clock.Now.AddHours(1)), (entry.Step, entry.Learned, entry.Due));
        }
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
        Assert.Equal("Doğrusu “discuss”.", _session.Submit("  ").Message);
        Assert.False(_session.AwaitsReply);
    }

    [Fact]
    public void Ikinci_denemede_dogru_yanit_ilerletmez()
    {
        var entry = Put("discuss", 3);
        var retry = _session.Submit("discus");
        Assert.Equal((false, "Bir harf eksik."), (retry.IsFinal, retry.Message));

        var second = _session.Submit("discuss");
        Assert.Equal(("Oldu.", "Pekişsin diye yarın bir kez daha sorarım."), (second.Message, second.WhatNext));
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
    public void Anlamdas_yanit_bir_kez_hak_yakmaz_ve_harf_sayisini_gosterir()
    {
        var entry = Put("suppose", 3);
        var also = _session.Submit("Guess");
        Assert.Equal((false, "Bu da olur, ama aradığım başka bir kelime.", "s _ _ _ _ _ _"), (also.IsFinal, also.Message, also.Pattern));
        Assert.Null(entry.WrongTry);
        Assert.Equal("Doğru.", _session.Submit("suppose").Message);
        Assert.Equal(4, entry.Step);
    }

    [Fact]
    public void Baska_harfle_baslayan_yanit_bir_kez_hak_yakmaz()
    {
        var entry = Put("discuss", 3);
        var first = _session.Submit("talk");
        Assert.Equal((false, "Aradığım kelime “d” ile başlıyor.", "d _ _ _ _ _ _"), (first.IsFinal, first.Message, first.Pattern));
        Assert.Null(entry.WrongTry);
        Assert.False(_session.Submit("speak").IsFinal);
        Assert.Equal("speak", entry.WrongTry);
        Assert.True(_session.Submit("chat").IsFinal);
        Assert.Equal(3, entry.Step);
    }

    [Fact]
    public void Son_yanlista_bicimin_nedeni_de_soylenir()
    {
        Put("discuss", 4);
        Assert.Equal("Kelime doğru. Burada -ed'li biçimi gerekiyor.", _session.Submit("discuss").Message);
        Assert.Equal("Doğrusu “discussed”. Burada -ed'li biçimi gerekiyor.", _session.Submit("discusses").Message);
    }

    [Fact]
    public void Kolay_secenin_ilk_uc_kelimesi_ellidir()
    {
        var book = WordBook.Load();
        Assert.Equal(["notice", "avoid", "worry"], LevelCheck.NewWordOrder(book.Words, Level.Easy).Take(3).Select(w => w.Text));
        Assert.All(new[] { "borrow", "empty", "hate", "furniture", "illness" }, w => Assert.Equal(Level.Easy, book.Find(w)!.Level));
        Assert.All(new[] { "seek", "reveal", "extent", "assume" }, w => Assert.Equal(Level.Medium, book.Find(w)!.Level));
    }

    [Fact]
    public void Anlamdas_yanit_ikinci_kez_hak_yakar_ama_yanlis_demez()
    {
        var entry = Put("suppose", 3);
        _session.Submit("guess");
        var second = _session.Submit("assume");
        Assert.Equal((false, "Bu da olur, ama aradığım başka bir kelime."), (second.IsFinal, second.Message));
        Assert.Equal("assume", entry.WrongTry);
        Assert.Equal("Oldu.", _session.Submit("suppose").Message);
        Assert.Equal(3, entry.Step);
    }

    [Fact]
    public void Este_kabul_edilen_oteki_yanit_dogrudur_ve_yaygini_soylenir()
    {
        var entry = Put("depend", 5);
        Assert.Equal("Doğru. “depends upon” da olur, yaygını “depends on”.", _session.Submit("Depends upon").Message);
        Assert.Equal(6, entry.Step);
        Put("depend", 5);
        Assert.Equal("Doğru.", _session.Submit("depends on").Message);
    }

    [Fact]
    public void Liste_sirasi_degisse_de_ilerleme_kelimeyle_eslesir()
    {
        Put("discuss", 4).Learned = true;
        _session.KeepDraft("disc");
        var reordered = _book with { Words = [.. _book.Words.Reverse()] };
        _session = new Session(reordered, _store.Load(), _store.Save, _clock);
        Assert.Equal(("discuss", 4, "disc"), (Shown, Current.Step, _session.Draft));
        Assert.Equal("discuss", _session.WordsByLearned()[true].Single().Text);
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
    [InlineData("damage", "damage")]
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

    [Fact]
    public void Bunu_biliyorum_sinavini_gecen_kelime_gunun_hakkindan_dusmez_gecemeyen_duser()
    {
        _session.MoveOn();
        for (var i = 0; i < 3; i++)
        {
            _session.StartExam();
            AnswerRight();
            _session.MoveOn();
        }

        var introduced = new List<int>();
        for (; _session.Current is not null; _session.MoveOn())
        {
            introduced.Add(Current.Step);
            _session.StartExam();
            _session.GiveUp();
        }
        Assert.Equal([1, 1, 1], introduced);
        Assert.Equal(6, _progress.Words.Count);
    }

    [Fact]
    public void Hep_sinavla_gecen_kisi_gunluk_alistirma_tavaninda_durur()
    {
        _session.MoveOn();
        var count = 0;
        for (; _session.Current is not null; _session.MoveOn(touring: true))
        {
            _session.StartExam();
            AnswerRight();
            count++;
        }
        Assert.Equal(25, count);
    }

    // --- Takılan kelime ---

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void Ayni_adimda_art_arda_4_basarisizlikta_kelime_harf_dizmeye_iner(int step)
    {
        var entry = Put("discuss", step);
        for (var i = 0; i < 4; i++)
        {
            Assert.Equal(step, entry.Step);
            AnswerWrong();
            _clock.Advance(entry.Due - _clock.Now);
            _session.MoveOn();
            Assert.Equal("discuss", Shown);
        }
        Assert.Equal((2, ExerciseKind.Build), (entry.Step, Current.Kind));
    }

    [Fact]
    public void Aradaki_dogru_yanit_basarisizlik_sayisini_sifirlar()
    {
        var entry = Put("discuss", 4);
        void Again(bool right)
        {
            if (right)
                AnswerRight();
            else
                AnswerWrong();
            _clock.Advance(entry.Due - _clock.Now);
            _session.MoveOn();
        }

        for (var i = 0; i < 3; i++)
            Again(right: false);
        Again(right: true);
        for (var i = 0; i < 3; i++)
            Again(right: false);
        Assert.Equal(5, entry.Step);
        Again(right: false);
        Assert.Equal(2, entry.Step);
    }

    [Fact]
    public void Yanit_dogruysa_isaretlenir_yanlista_isaretlenmez()
    {
        Put("discuss", 1);
        Assert.False(_session.Guess("merak etmek").IsRight);
        Put("discuss", 1);
        Assert.True(_session.Guess("konuşmak, görüşmek").IsRight);
        Put("discuss", 3);
        Assert.False(_session.Submit("discus").IsRight);
        Assert.True(_session.Submit("discuss").IsRight);
        Put("discuss", 3);
        Assert.False(_session.GiveUp().IsRight);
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
            Assert.True(NextOrAdvance());
            AnswerRight();
        }
        _session.MoveOn();
        Assert.Null(_session.Current);

        _clock.Advance(TimeSpan.FromMinutes(19)); // 23.59
        Assert.False(Advance());
        _clock.Advance(TimeSpan.FromMinutes(1)); // 00.00
        Assert.True(Advance());
        Assert.Equal(perDay + 1, _progress.Words.Count);
    }

    [Fact]
    public void Karistirilabilecek_kelime_ilk_uc_adimdayken_kelime_tanitilmaz()
    {
        // suppose; karışabilenler assume, estimate, guess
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
        _session.MoveOn();
        var first = Shown;
        AnswerRight();
        _session.MoveOn();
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
        _session.MoveOn();
        AnswerRight();
        _session.MoveOn();
        var before = System.Text.Json.JsonSerializer.Serialize(_progress.Words);

        _session.Settings = _session.Settings with { Level = Level.Hard };
        Assert.Equal(before, System.Text.Json.JsonSerializer.Serialize(_store.Load().Words));

        AdvanceAfter(TimeSpan.FromMinutes(10));
        Assert.Equal(_book.Words[200], Current.Word);
    }

    [Fact]
    public void Seviye_elle_verilir_icindeki_sira_sikliktir_ve_en_yakin_seviyeyle_surer()
    {
        Word[] words =
        [
            .. new[] { (1, Level.Easy), (1200, Level.Easy), (1201, Level.Medium), (1900, Level.Medium), (1901, Level.Hard), (2809, Level.Hard) }
                .Select(w => TestBook.Filler(w.Item2, $"w{w.Item1}", w.Item1)),
        ];
        IEnumerable<int> Ranks(Level level) => LevelCheck.WordsOf(words, level).Select(w => w.Rank);
        Assert.Equal([1, 1200], Ranks(Level.Easy));
        Assert.Equal([1201, 1900], Ranks(Level.Medium));
        Assert.Equal([1901, 2809], Ranks(Level.Hard));
        Assert.Equal([1901, 2809, 1201, 1900, 1, 1200], LevelCheck.NewWordOrder(words, Level.Hard).Select(w => w.Rank));
        Assert.Equal([1201, 1900, 1, 1200, 1901, 2809], LevelCheck.NewWordOrder(words, Level.Medium).Select(w => w.Rank));
        Assert.Equal([1, 1200, 1201, 1900, 1901, 2809], LevelCheck.NewWordOrder(words, Level.Easy).Select(w => w.Rank));
    }

    [Theory]
    [InlineData(100, 100, 3, 17)]
    [InlineData(1, 0, 2, 3)]
    [InlineData(0, 5, 0, 5)]
    public void Olcum_duzeyde_az_kelime_varken_de_calisir(int easy, int medium, int hard, int expectedQuestions)
    {
        IEnumerable<Word> Some(Level level, int count, int rank) => Enumerable.Range(rank, count).Select(r => TestBook.Filler(level, $"w{r}", r));
        Word[] words = [.. Some(Level.Easy, easy, 1), .. Some(Level.Medium, medium, 1201), .. Some(Level.Hard, hard, 1901)];
        var questions = LevelCheck.Questions(words);
        Assert.Equal(expectedQuestions, questions.Distinct().Count());
        Assert.Equal(expectedQuestions, questions.Count);
        Assert.Equal(Level.Hard, LevelCheck.Choose(words, questions.ToDictionary(w => w, _ => true)));
        Assert.Equal(easy > 0 ? Level.Easy : Level.Medium, LevelCheck.Choose(words, questions.ToDictionary(w => w, _ => false)));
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
        _session.MoveOn();
        Assert.Equal(1, Current.Step);
    }

    [Fact]
    public void Olcumde_bilinenlerin_yoklamasi_gunde_en_cok_3_kelimeyle_yayilir()
    {
        var questions = LevelCheck.Questions(_book.Words);
        foreach (var word in questions)
            _session.SkipAhead(word);
        var days = questions.Select(w => Scheduler.LocalDay(_progress.Words[w.Text].Due, _clock.LocalTimeZone))
            .GroupBy(d => d).OrderBy(g => g.Key).ToList();
        Assert.Equal([3, 3, 3, 3, 3, 3, 2], days.Select(g => g.Count()));
        Assert.Equal(new DateOnly(2027, 1, 18), days[0].Key);
        Assert.Equal(new DateOnly(2027, 1, 24), days[^1].Key);
        Assert.Empty(_session.WordsByLearned()[false]);

        // 15. günde yoklamalar yeni kelimeyi engellemez.
        _clock.Advance(TimeSpan.FromDays(14));
        var steps = new List<int>();
        for (_session.MoveOn(); _session.Current is not null; _session.MoveOn())
        {
            steps.Add(Current.Step);
            AnswerRight();
        }
        Assert.Equal([6, 6, 6, 1, 1, 1], steps);
        Assert.Equal(6, _session.WordsByLearned().Sum(g => g.Count()));
    }

    // --- Saat değişimi ---

    [Fact]
    public void Saat_geri_alininca_takilmaz_ve_araliklar_korunur()
    {
        _clock.SetWallClock(new DateTimeOffset(2030, 1, 1, 9, 0, 0, TimeSpan.Zero));
        _session.MoveOn();
        var first = Shown;
        AnswerRight();
        _session.MoveOn();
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
    public void Seviye_bitince_gecis_bir_kez_soylenir_ve_liste_bitince_yazar()
    {
        _session.Settings = _session.Settings with { Level = Level.Hard, NewWordsPerDay = 1 };
        foreach (var word in LevelCheck.WordsOf(_book.Words, Level.Hard).Skip(1))
            _progress.Words[word.Text] = new WordProgress { Step = 7, Finished = true };

        _progress.PracticedOn = new DateOnly(2026, 1, 1); // yöntemi anlatan ilk kart geride kaldı

        string NextDay()
        {
            AnswerRight();
            _clock.Advance(TimeSpan.FromDays(1));
            for (_session.MoveOn(); Current.Step != 1; _session.MoveOn())
                AnswerRight();
            return _session.Notice;
        }

        _session.MoveOn();
        Assert.Equal(Level.Hard, Current.Word.Level);
        Assert.Equal("", _session.Notice);

        Assert.Equal("İleri bitti, Orta kelimelerle sürüyoruz.", NextDay());
        // Yanıtlanana kadar durur; program kapanıp açılsa da.
        _session = new Session(_book, _store.Load(), _store.Save, _clock);
        Assert.NotEqual("", _session.Notice);
        _session = new Session(_book, _progress, _store.Save, _clock);
        Assert.Equal("", NextDay());

        foreach (var word in _book.Words)
            _progress.Words.TryAdd(word.Text, new WordProgress { Step = 7, Finished = true });
        for (; _session.Current is not null; _session.MoveOn(touring: true))
            AnswerRight();
        Assert.StartsWith("Listede yeni kelime kalmadı.", _session.Rest.Tomorrow);
    }

    [Fact]
    public void Harf_dizmeye_inen_kelimenin_satiri_yazabildigini_soylemez()
    {
        var entry = new WordProgress { Step = 5, LastPassed = 4 };
        for (var i = 0; i < 4; i++)
            Scheduler.Apply(entry, passed: false, _clock.Now, _clock.LocalTimeZone);
        Assert.Equal((2, 1), (entry.Step, entry.LastPassed));
    }

    [Fact]
    public void Kelime_satirinda_yazan_gun_kelimenin_gercekten_geldigi_gundur()
    {
        var ability = new Dictionary<int, string>
        {
            [1] = "Tanıştın. Bugün harflerinden kurduracağım.",
            [2] = "Harflerinden kurabiliyorsun. Yarın yazmanı isteyeceğim.",
            [3] = "Yazabiliyorsun. 3 gün sonra cümlede soracağım.",
            [4] = "Cümlede doğru yazabiliyorsun. 7 gün sonra cümlede soracağım.",
            [5] = "Cümlede doğru yazabiliyorsun. 14 gün sonra yazmanı isteyeceğim.",
            [6] = "Öğrendin. 90 gün sonra son kez soracağım.",
            [7] = "Öğrendin. Artık sormayacağım.",
        };
        foreach (var word in _book.Words.Where(w => w.Text != "discuss"))
            _progress.Words[word.Text] = new WordProgress { Step = 7, Finished = true };
        var discuss = _book.Find("discuss")!;
        for (var step = 1; step <= 7; step++)
        {
            Put("discuss", step);
            AnswerRight();
            _session.MoveOn();
            var status = _session.StatusOf(discuss);
            Assert.Equal(ability[step], status);
            if (step is 1 or 7)
                continue;

            var promised = status.Contains("Yarın") ? 1 : int.Parse(System.Text.RegularExpressions.Regex.Match(status, @"\d+").Value);
            var start = Scheduler.LocalDay(_clock.Now, _clock.LocalTimeZone);
            while (_session.Current is null)
            {
                _clock.Advance(TimeSpan.FromMinutes(30));
                _session.MoveOn();
            }
            Assert.Equal(promised, Scheduler.LocalDay(_clock.Now, _clock.LocalTimeZone).DayNumber - start.DayNumber);
        }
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

    // --- Benzetim ---

    /// <summary>Her gün sabah ve akşam oturup gelen her şeyi yanıtlar; "Devam" diyen, turu da bitirir.</summary>
    /// <returns>Gün başına yapılan alıştırma sayısı.</returns>
    private List<int> Simulate(int days, Func<int, bool> isAway, Func<bool> answersRight, Dictionary<string, int> encounters, bool touring)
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
                for (_session.MoveOn(); _session.Current is not null; _session.MoveOn(touring))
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Benzetim_hep_dogru_yapan_kelime_basina_7_karsilasma_gunde_en_cok_25(bool touring)
    {
        var encounters = new Dictionary<string, int>();
        var perDay = Simulate(120, _ => false, () => true, encounters, touring);

        Assert.InRange(perDay.Max(), 1, 25);
        var finished = _progress.Words.Where(w => w.Value.Finished).Select(w => w.Key).ToList();
        Assert.True(finished.Count >= 12, $"{finished.Count} kelime bitti");
        Assert.All(finished, word => Assert.Equal(7, encounters[word]));
        Assert.All(encounters.Values, count => Assert.InRange(count, 1, 7));
        Assert.Equal(Math.Min(120 * 3, _book.Words.Count), _progress.Words.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Benzetim_uc_gun_ara_verince_yigilma_olmaz(bool touring)
    {
        var perDay = Simulate(60, day => day is >= 30 and < 33, () => true, [], touring);
        Assert.InRange(perDay.Max(), 1, 25);
        // Birikenler bir hafta içinde erir ve yeni kelimeler yeniden günde 3'e döner.
        var introduced = _progress.Words.Values.GroupBy(w => Scheduler.LocalDay(w.Introduced!.Value, _clock.LocalTimeZone))
            .ToDictionary(g => g.Key, g => g.Count());
        var back = new DateOnly(2027, 1, 4).AddDays(33);
        Assert.All(Enumerable.Range(7, 15), i => Assert.Equal(3, introduced.GetValueOrDefault(back.AddDays(i))));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    public void Benzetim_yuzde_30_yanlis_yapan_takilmaz(int seed, bool touring)
    {
        var random = new Random(seed);
        var perDay = Simulate(120, _ => false, () => random.NextDouble() >= 0.3, [], touring);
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
        Simulate(60, _ => false, () => false, [], touring: true);
        Assert.All(_progress.Words.Values, w => Assert.Equal((2, false), (w.Step, w.Learned)));
    }
}
