using Wordurak.Core;

namespace Wordurak.Tests;

public sealed class ProgressStoreTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("wordurak-test-").FullName;
    private readonly TestClock _clock = new();
    private readonly ProgressStore _store;

    public ProgressStoreTests() => _store = new ProgressStore(_folder, _clock);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string Main => Path.Combine(_folder, "progress.json");
    private string Backup => Path.Combine(_folder, "progress.backup.json");

    private static Progress WithStep(int step) => new() { Words = { ["discuss"] = new WordProgress { Step = step } } };

    private static Settings Chosen { get; } = new()
    {
        Level = Level.Hard,
        NewWordsPerDay = 5,
        Appearance = Appearance.Dark,
        Place = new StripPlace(@"\\.\DISPLAY2", Corner.TopLeft, 16, 40.5),
    };

    [Fact]
    public void Kayit_butun_alanlariyla_geri_okunur()
    {
        var time = new DateTimeOffset(2027, 1, 4, 9, 0, 0, TimeSpan.Zero);
        _store.Save(new Progress
        {
            Words =
            {
                ["discuss"] = new WordProgress
                {
                    Step = 3, Introduced = time, LastShown = time.AddDays(1), Due = time.AddDays(15), Learned = true, Finished = true,
                    Exam = true, WrongTry = "discus", AlsoForgiven = true, Draft = "disc",
                },
            },
            CurrentWord = "discuss",
            CurrentSince = time,
            PracticedOn = new DateOnly(2027, 1, 3),
            PracticedCount = 7,
            LevelAsked = true,
            HiddenOn = new DateOnly(2027, 1, 4),
            Settings = Chosen,
        });

        var read = _store.Load();
        var word = read.Words["discuss"];
        Assert.Equal((3, time, time.AddDays(1), time.AddDays(15), true, true),
            (word.Step, word.Introduced, word.LastShown, word.Due, word.Learned, word.Finished));
        Assert.Equal((true, "discus", true, "disc"), (word.Exam, word.WrongTry, word.AlsoForgiven, word.Draft));
        Assert.Equal(("discuss", time), (read.CurrentWord, read.CurrentSince));
        Assert.Equal((new DateOnly(2027, 1, 3), 7), (read.PracticedOn, read.PracticedCount));
        Assert.True(read.LevelAsked);
        Assert.Equal(new DateOnly(2027, 1, 4), read.HiddenOn);
        Assert.Equal(Chosen, read.Settings);
    }

    /// <summary>
    /// Yayımlanmış kayıt biçimi. Bu dosya değiştirilmez: bugünkü kullanıcıların diskinde duran budur ve her
    /// sürüm onu aynı kelime, adım ve ayarla açmak zorundadır.
    /// </summary>
    [Fact]
    public void Github_surumunun_ilerlemesi_bir_kez_tasinir_eskisi_degismez()
    {
        _store.Save(WithStep(4));
        var old = File.ReadAllBytes(Main);
        var folder = Path.Combine(_folder, "store");
        ProgressStore.CopyOnce(_folder, folder);
        var store = new ProgressStore(folder, new TestClock());
        Assert.Equal(4, store.Load().Words["discuss"].Step);

        store.Save(WithStep(5));
        ProgressStore.CopyOnce(_folder, folder); // ikinci açılış yeni kaydı ezmez
        Assert.Equal(5, store.Load().Words["discuss"].Step);
        Assert.Equal(old, File.ReadAllBytes(Main));

        ProgressStore.CopyOnce(Path.Combine(_folder, "yok"), Path.Combine(_folder, "bos"));
        Assert.False(Directory.Exists(Path.Combine(_folder, "bos")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("{ yarım")]
    public void Eski_kaydin_asli_eksik_ya_da_bozuksa_yedegi_tasinir(string? main)
    {
        _store.Save(WithStep(3));
        _store.Save(WithStep(4)); // yedekte 3. adım kalır
        File.Delete(Main);
        if (main is not null)
            File.WriteAllText(Main, main);

        var folder = Path.Combine(_folder, "store");
        ProgressStore.CopyOnce(_folder, folder);
        Assert.Equal(3, new ProgressStore(folder, new TestClock()).Load().Words["discuss"].Step);
    }

    [Fact]
    public void Yayimlanmis_kayit_bicimi_her_surumde_acilir()
    {
        using (var sample = typeof(ProgressStoreTests).Assembly.GetManifestResourceStream("saved-v2.json")!)
        using (var file = File.Create(Main))
            sample.CopyTo(file);

        var read = _store.Load();
        Assert.Equal([("discuss", 4, false), ("apply", 7, true), ("avoid", 6, false)],
            read.Words.Select(w => (w.Key, w.Value.Step, w.Value.Learned)));
        Assert.Equal(new DateTimeOffset(2026, 12, 24, 21, 0, 0, TimeSpan.Zero), read.Words["discuss"].Due);
        Assert.Equal(("discusd", "disc", "discuss"), (read.Words["discuss"].WrongTry, read.Words["discuss"].Draft, read.CurrentWord));
        Assert.True(read.LevelAsked);
        Assert.Equal(new Settings
        {
            Level = Level.Hard, NewWordsPerDay = 5, Appearance = Appearance.Dark, Place = new StripPlace(@"\\.\DISPLAY1", Corner.BottomLeft),
        }, read.Settings);
        Assert.Empty(Directory.GetFiles(_folder, "*.other-version-*"));
    }

    [Theory]
    [InlineData("Due", "9999-12-31T23:59:59+00:00")]
    [InlineData("WaitFrom", "9999-12-31T23:59:59+00:00")]
    [InlineData("LastShown", "9990-01-01T00:00:00+00:00")]
    [InlineData("DueOn", "9999-12-31")]
    public void Olanaksiz_tarihli_kayit_yerine_yedek_acilir(string field, string date)
    {
        _store.Save(WithStep(2));
        _store.Save(WithStep(3));
        File.WriteAllText(Main, $$"""{ "Version": 2, "Words": { "discuss": { "Step": 4, "{{field}}": "{{date}}" } } }""");
        Assert.Equal(2, _store.Load().Words["discuss"].Step);
    }

    [Theory]
    [InlineData("SteadyTime")]
    [InlineData("LastClock")]
    [InlineData("CurrentSince")]
    public void Olanaksiz_saatli_kayit_yerine_yedek_acilir(string field)
    {
        _store.Save(WithStep(2));
        _store.Save(WithStep(3));
        File.WriteAllText(Main, $$"""{ "Version": 2, "{{field}}": "9999-12-31T23:59:59+00:00" }""");
        Assert.Equal(2, _store.Load().Words["discuss"].Step);
    }

    [Fact]
    public void Kayit_yoksa_bos_baslar() => Assert.Empty(_store.Load().Words);

    [Theory]
    [InlineData("")]
    [InlineData("{ \"Words\": {")]
    [InlineData("null")]
    [InlineData("\0\0\0\0")]
    [InlineData("{ \"Version\": 2, \"Words\": { \"discuss\": { \"Step\": 9 } } }")]
    public void Bozuk_kayit_yerine_yedek_acilir_ve_yedek_sonraki_kayitta_ezilmez(string broken)
    {
        _store.Save(WithStep(2));
        _store.Save(WithStep(3));
        File.WriteAllText(Main, broken);

        Assert.Equal(2, _store.Load().Words["discuss"].Step);
        Assert.Equal(broken, File.ReadAllText(Assert.Single(Directory.GetFiles(_folder, "progress.corrupt-*.json"))));

        _store.Save(WithStep(4));
        Assert.Equal(4, _store.Load().Words["discuss"].Step);
        Assert.Contains("\"Step\": 2", File.ReadAllText(Backup));
    }

    [Fact]
    public void Eski_surum_kaydi_okunmaz_saklanir_ve_bos_baslar()
    {
        const string old = """{ "Words": { "discuss": { "Step": 2, "FinalCheck": false } }, "LevelCheckOffered": true, "Place": null }""";
        File.WriteAllText(Main, old);
        File.WriteAllText(Backup, old);

        var progress = _store.Load();
        Assert.Empty(progress.Words);
        Assert.False(progress.LevelAsked);
        Assert.Equal([old, old], Directory.GetFiles(_folder, "*.other-version-*.json").Select(File.ReadAllText));
    }

    [Theory]
    [InlineData("""{ "Level": "Expert", "NewWordsPerDay": 5, "Appearance": "Dark", "Place": null }""", Level.Medium, 5, Appearance.Dark)]
    [InlineData("""{ "Level": 7, "NewWordsPerDay": 4, "Appearance": "Dark" }""", Level.Medium, 3, Appearance.Dark)]
    [InlineData("""{ "Level": "Hard", "NewWordsPerDay": "çok", "Appearance": { }, "Place": 5 }""", Level.Hard, 3, Appearance.System)]
    [InlineData("""{ "Place": { "Corner": "Middle", "Screen": "A" } }""", Level.Medium, 3, Appearance.System)]
    [InlineData("""{ "Place": { "Corner": "TopLeft" } }""", Level.Medium, 3, Appearance.System)]
    [InlineData("null", Level.Medium, 3, Appearance.System)]
    [InlineData("[]", Level.Medium, 3, Appearance.System)]
    public void Bozuk_ayar_yalniz_kendisi_varsayilana_doner_ilerleme_durur(string settings, Level level, int perDay, Appearance appearance)
    {
        File.WriteAllText(Main, $$"""{ "Version": 2, "Words": { "discuss": { "Step": 4 } }, "Settings": {{settings}} }""");
        var progress = _store.Load();
        Assert.Equal(new Settings { Level = level, NewWordsPerDay = perDay, Appearance = appearance }, progress.Settings);
        Assert.Equal(4, progress.Words["discuss"].Step);
    }

    [Fact]
    public void Eksik_ayar_varsayilandir()
    {
        File.WriteAllText(Main, """{ "Version": 2 }""");
        Assert.Equal(new Settings(), _store.Load().Settings);
    }

    [Fact]
    public void Yedek_de_bozuksa_ikisi_de_saklanir_ve_bos_baslar()
    {
        File.WriteAllText(Main, "bozuk 1");
        File.WriteAllText(Backup, "bozuk 2");

        Assert.Empty(_store.Load().Words);
        Assert.Equal(["bozuk 1", "bozuk 2"],
            Directory.GetFiles(_folder, "*.corrupt-*.json").Select(File.ReadAllText).Order());
    }

    [Fact]
    public void Kayit_yarida_kesilip_ana_dosya_yoksa_yedek_acilir()
    {
        _store.Save(WithStep(2));
        File.Move(Main, Backup);
        File.WriteAllText(Path.Combine(_folder, "progress.tmp"), "{ yarım");
        Assert.Equal(2, _store.Load().Words["discuss"].Step);
    }

    [Fact]
    public async Task Dosya_kisa_sure_kilitliyse_beklenir_ve_okunur()
    {
        _store.Save(WithStep(2));
        var locked = File.Open(Main, FileMode.Open, FileAccess.Read, FileShare.None);
        var release = Task.Run(async () =>
        {
            await Task.Delay(700);
            locked.Dispose();
        });
        Assert.Equal(2, new ProgressStore(_folder, _clock).Load().Words["discuss"].Step);
        await release;
    }

    [Fact]
    public void Dosya_kilitliyse_bos_baslamak_yerine_hata_verir()
    {
        _store.Save(WithStep(2));
        using var locked = File.Open(Main, FileMode.Open, FileAccess.Read, FileShare.None);
        Assert.Throws<IOException>(() => _store.Load());
    }
}
