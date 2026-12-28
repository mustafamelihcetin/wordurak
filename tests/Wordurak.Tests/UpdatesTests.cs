using Wordurak.Core;

namespace Wordurak.Tests;

internal sealed class TestFeed : IUpdateFeed
{
    public bool CanUpdate { get; set; }
    public string? Downloaded { get; set; }
    public string? New { get; set; }
    public Exception? Error { get; set; }
    public int Checks { get; private set; }
    public int Downloads { get; private set; }

    public Task<string?> Find()
    {
        Checks++;
        return Error is null ? Task.FromResult(New) : Task.FromException<string?>(Error);
    }

    public Task Download()
    {
        Downloads++;
        return Task.CompletedTask;
    }
}

public sealed class UpdatesTests
{
    private readonly TestClock _clock = new(new DateTimeOffset(2027, 1, 4, 9, 0, 0, TimeSpan.Zero));
    private readonly TestFeed _feed = new() { CanUpdate = true };
    private bool _automatic = true;

    private Updates Create() => new(_feed, () => _automatic, _clock);

    private async Task After(Updates updates, TimeSpan time)
    {
        _clock.Advance(time);
        await updates.Tick();
    }

    [Fact]
    public async Task Acilistan_iki_dakika_sonra_sonra_gunde_bir_bakar()
    {
        var updates = Create();
        await After(updates, TimeSpan.FromMinutes(1));
        Assert.Equal(0, _feed.Checks);
        await After(updates, TimeSpan.FromMinutes(1));
        Assert.Equal((1, UpdateState.UpToDate), (_feed.Checks, updates.State));
        await After(updates, TimeSpan.FromHours(23));
        Assert.Equal(1, _feed.Checks);
        await After(updates, TimeSpan.FromHours(1));
        Assert.Equal(2, _feed.Checks);
    }

    [Fact]
    public async Task Kapaliyken_kendiliginden_baglanmaz_dugme_yine_calisir()
    {
        _automatic = false;
        _feed.New = "0.2.0";
        var updates = Create();
        await After(updates, TimeSpan.FromDays(3));
        Assert.Equal(0, _feed.Checks);
        await updates.Check();
        Assert.Equal((UpdateState.Ready, "0.2.0", 1), (updates.State, updates.Version, _feed.Downloads));
        Assert.False(updates.ShouldInstall(TimeSpan.FromHours(5)));
    }

    [Fact]
    public async Task Hazir_surum_yalniz_kimse_yokken_kurulur_ve_bir_daha_indirilmez()
    {
        _feed.New = "0.2.0";
        var updates = Create();
        await After(updates, TimeSpan.FromMinutes(2));
        Assert.False(updates.ShouldInstall(TimeSpan.FromMinutes(9)));
        Assert.True(updates.ShouldInstall(TimeSpan.FromMinutes(10)));
        await After(updates, TimeSpan.FromDays(2));
        Assert.Equal((1, 1), (_feed.Checks, _feed.Downloads));
    }

    [Fact]
    public async Task Hata_programi_durdurmaz_dort_saat_sonra_yeniden_denenir()
    {
        _feed.Error = new IOException("ağ yok");
        var updates = Create();
        await After(updates, TimeSpan.FromMinutes(2));
        Assert.Equal((UpdateState.Failed, (string?)null), (updates.State, updates.Version));
        await After(updates, TimeSpan.FromHours(3));
        Assert.Equal(1, _feed.Checks);
        _feed.Error = null;
        await After(updates, TimeSpan.FromHours(1));
        Assert.Equal(UpdateState.UpToDate, updates.State);
    }

    [Fact]
    public async Task Kurulmamis_kopya_hic_baglanmaz()
    {
        _feed.CanUpdate = false;
        var updates = Create();
        await After(updates, TimeSpan.FromDays(3));
        await updates.Check();
        Assert.Equal(0, _feed.Checks);
    }

    [Fact]
    public async Task Kurulamayan_surum_dort_saat_yeniden_denenmez()
    {
        _feed.Downloaded = _feed.New = "0.2.0";
        var updates = new Updates(_feed, () => true, _clock, triedToInstall: true);
        Assert.Equal((UpdateState.Failed, false), (updates.State, updates.MayInstall));
        await After(updates, TimeSpan.FromHours(3));
        Assert.False(updates.ShouldInstall(TimeSpan.FromHours(3)));
        await After(updates, TimeSpan.FromHours(1));
        Assert.True(updates.MayInstall);
    }

    [Fact]
    public void Kapaliyken_inmis_surum_acilista_ve_cikista_kurulmaz()
    {
        _feed.Downloaded = "0.2.0";
        Assert.True(Create().MayInstall);
        _automatic = false;
        Assert.False(Create().MayInstall);
    }

    [Fact]
    public void Onceden_inmis_surum_acilista_hazirdir()
    {
        _feed.Downloaded = "0.2.0";
        Assert.Equal((UpdateState.Ready, "0.2.0"), (Create().State, Create().Version));
    }
}
