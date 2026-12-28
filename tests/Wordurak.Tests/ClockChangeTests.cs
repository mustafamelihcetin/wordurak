using Wordurak.Core;

namespace Wordurak.Tests;

/// <summary>
/// Bilgisayarın saati ya da saat dilimi değişince: hiçbir kelime gününden önce sorulmaz, hiçbiri takılmaz.
/// "Gerçek" süre, saatin gösterdiği değil testin ilerlettiği süredir.
/// </summary>
public sealed class ClockChangeTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("wordurak-test-").FullName;
    private readonly TestClock _clock = new();
    private readonly WordBook _book = TestBook.Create();
    private readonly ProgressStore _store;
    private Progress _progress = new();
    private Session _session = null!;

    public ClockChangeTests()
    {
        _store = new ProgressStore(_folder, _clock);
        // Yeni kelimeler araya girmesin: hepsi yola girmiş ve bitmiş sayılır.
        foreach (var word in _book.Words)
            _progress.Words[word.Text] = new WordProgress { Step = 7, Finished = true };
        Start();
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private void Start() => _session = new Session(_book, _progress, _store.Save, _clock);

    private void Restart()
    {
        _store.Save(_progress);
        _progress = _store.Load();
        Start();
    }

    /// <summary>Kelimeyi şu an o adıma getirip ilk denemede doğru yanıtlatır; bekleme başlar.</summary>
    private void Pass(string word, int step)
    {
        _progress.Words[word] = new WordProgress { Step = step, Due = _clock.Now.AddMinutes(-1), LastShown = _clock.Now.AddDays(-1) };
        _session.MoveOn();
        Assert.Equal(word, _session.Current!.Word.Text);
        _session.Submit(_session.Current.Answer);
        _session.MoveOn();
    }

    private Dictionary<string, DateTimeOffset> Dues() =>
        _progress.Words.Where(w => !w.Value.Finished).ToDictionary(w => w.Key, w => w.Value.Due);

    private void ShiftWall(double days) => _clock.SetWallClock(_clock.Now.AddDays(days));

    /// <summary>Kelime sorulana kadar saat saat ilerler; araya gelen öteki kelimeleri yanıtlar.</summary>
    /// <returns>Geçen gerçek süre.</returns>
    private TimeSpan WaitFor(string word, int maxDays)
    {
        for (var hours = 0; hours <= maxDays * 24; hours++)
        {
            for (_session.MoveOn(touring: true); _session.Current is { } current; _session.MoveOn(touring: true))
            {
                if (current.Word.Text == word)
                    return TimeSpan.FromHours(hours);
                _session.Submit(current.Answer);
            }
            _clock.Advance(TimeSpan.FromHours(1));
        }
        throw new Xunit.Sdk.XunitException($"{word} {maxDays} günde gelmedi");
    }

    [Theory]
    [InlineData(0.125)]
    [InlineData(3)]
    [InlineData(4000)]
    public void Saat_geri_gidip_duzelince_her_vakit_eski_degerindedir(double days)
    {
        foreach (var (word, step) in new[] { ("discuss", 2), ("suppose", 3), ("apply", 4), ("pretty", 5), ("affect", 6) })
            Pass(word, step);
        var before = Dues();

        ShiftWall(-days);
        for (var i = 0; i < 60; i++)
        {
            _clock.Advance(TimeSpan.FromSeconds(30));
            _session.Advance(TimeSpan.FromSeconds(10), inUse: false);
            _session.MoveOn(touring: true);
            Assert.Null(_session.Current);
        }
        Restart();
        _session.MoveOn(touring: true);

        ShiftWall(days);
        _session.MoveOn(touring: true);
        Assert.Null(_session.Current);
        Assert.Equal(before, Dues());

        Restart();
        Assert.Equal(before, Dues());
        // 4. adım yarından önce değil, yarın da değil: 3 gün sonra gelir.
        var waited = WaitFor("suppose", 4);
        Assert.InRange(waited, TimeSpan.FromDays(2), TimeSpan.FromDays(3));
    }

    [Theory]
    [InlineData(0.125)]
    [InlineData(3)]
    [InlineData(4000)]
    public void Saat_geride_kalirsa_kelime_takilmaz_ve_one_cekilmez(double days)
    {
        Pass("apply", 4);
        var realWait = _progress.Words["apply"].Due - _clock.Now;

        ShiftWall(-days);
        var waited = TimeSpan.Zero;
        // Program her gün yeniden açılır; bekleme baştan başlamamalı.
        while (true)
        {
            _session.MoveOn(touring: true);
            if (_session.Current is not null)
                break;
            Assert.True(waited < TimeSpan.FromDays(11), "takıldı");
            _clock.Advance(TimeSpan.FromHours(6));
            waited += TimeSpan.FromHours(6);
            if (waited.Hours == 0)
                Restart();
        }
        Assert.True(waited >= realWait, $"{waited} < {realWait}");
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4000)]
    public void Saat_gerideyken_yanitlanan_kelime_saat_duzelince_one_cekilmez(double days)
    {
        // Çok önceden gecikmiş kelime, saat gerideyken de sorulur.
        _progress.Words["discuss"] = new WordProgress { Step = 3, Due = _clock.Now.AddDays(-5000), LastShown = _clock.Now.AddDays(-5001) };
        _progress.Words["suppose"] = new WordProgress { Step = 6, Due = _clock.Now.AddDays(10), LastShown = _clock.Now };
        _session.MoveOn();
        ShiftWall(-days);
        _session.Submit("discuss");
        _session.MoveOn(touring: true);
        Assert.Null(_session.Current);

        ShiftWall(days);
        Assert.InRange(WaitFor("discuss", 4), TimeSpan.FromDays(2), TimeSpan.FromDays(3));
    }

    [Fact]
    public void Saat_kismen_duzelince_de_one_cekilmez()
    {
        Pass("apply", 4);
        ShiftWall(-4000);
        _session.MoveOn();
        _clock.Advance(TimeSpan.FromMinutes(1));
        _session.MoveOn();
        ShiftWall(3997);
        Assert.True(WaitFor("apply", 12) >= TimeSpan.FromDays(6));
    }

    [Fact]
    public void Saat_bir_sure_ileride_kaldiysa_dokunulmayan_kelime_bekler_yanitlanan_takilmaz()
    {
        Pass("apply", 4);
        var untouched = _progress.Words["apply"].Due;

        ShiftWall(6);
        Pass("discuss", 3);
        ShiftWall(-6);
        Assert.InRange(WaitFor("discuss", 5), TimeSpan.FromDays(2), TimeSpan.FromDays(3));
        Assert.Equal(untouched, _progress.Words["apply"].Due);
        _session.Submit(_session.Current!.Answer);
        WaitFor("apply", 8);
        Assert.True(_clock.Now >= untouched);
    }

    [Theory]
    [InlineData(-5)]
    [InlineData(12)]
    public void Saat_dilimi_degisince_kelime_yeni_yerin_gununden_once_gelmez(int hours)
    {
        _clock.SetWallClock(new DateTimeOffset(2027, 1, 4, 20, 0, 0, TimeSpan.Zero)); // yerel 4 Ocak 23.00
        Pass("discuss", 2);
        var due = _progress.Words["discuss"].Due;

        _clock.MoveTo(TestClock.Fixed(hours));
        WaitFor("discuss", 2);
        Assert.True(Scheduler.LocalDay(_clock.Now, _clock.LocalTimeZone) >= new DateOnly(2027, 1, 5));
        Assert.True(_clock.Now >= due);
        Assert.Equal(due, _progress.Words["discuss"].Due);
    }

    [Theory]
    [InlineData("2027-03-27T12:00:00Z", "2027-03-29T22:00:00Z")] // saat 28 Mart'ta ileri alınır
    [InlineData("2027-10-30T12:00:00Z", "2027-11-01T23:00:00Z")] // saat 31 Ekim'de geri alınır
    public void Yaz_kis_gecisinde_bekleme_yerel_gun_basinda_biter(string answered, string expectedDue)
    {
        _clock.MoveTo(TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin"));
        _clock.SetWallClock(DateTimeOffset.Parse(answered));
        Pass("discuss", 3);
        var due = DateTimeOffset.Parse(expectedDue);
        Assert.Equal(due, _progress.Words["discuss"].Due);

        _clock.SetWallClock(due.AddSeconds(-1));
        _session.MoveOn();
        Assert.Null(_session.Current);
        _clock.Advance(TimeSpan.FromSeconds(1));
        _session.MoveOn();
        Assert.Equal("discuss", _session.Current!.Word.Text);
    }
}
