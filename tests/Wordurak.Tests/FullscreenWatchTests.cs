using Wordurak.Core;

namespace Wordurak.Tests;

/// <summary>Kural sahte pencerelerle sınanır; test sırasında ekranda pencere açılmaz.</summary>
public sealed class FullscreenWatchTests
{
    private const int Own = 1;
    private const int Accepting = 5;

    private static readonly PixelRect Screen = new(0, 0, 1920, 1080);
    private static readonly WindowSnapshot Game = new(100, 50, "game.exe", Screen, Screen);
    private static readonly WindowSnapshot Editor = new(200, 60, "editor.exe", new(100, 100, 900, 700), Screen);

    private readonly TestClock _clock = new();
    private readonly FullscreenWatch _watch;
    private readonly Dictionary<nint, WindowSnapshot> _open = [];

    public FullscreenWatchTests()
    {
        _watch = new FullscreenWatch(Own, _clock);
        See(Editor);
        _clock.Advance(TimeSpan.FromSeconds(3));
        See(Editor);
        Assert.False(_watch.ShouldHide);
    }

    private bool See(WindowSnapshot? foreground, int state = Accepting)
    {
        if (foreground is not null)
            _open[foreground.Handle] = foreground;
        _watch.Update(state, foreground, handle => _open.GetValueOrDefault(handle));
        return _watch.ShouldHide;
    }

    [Fact]
    public void Kenarliksiz_tam_ekran_pencere_hemen_gizler() => Assert.True(See(Game));

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(4, true)]
    [InlineData(5, false)]
    [InlineData(6, false)]
    [InlineData(7, false)]
    public void Windows_bildirim_durumu_1_2_3_4_gizler(int state, bool hides) => Assert.Equal(hides, See(Editor, state));

    [Fact]
    public void Gorev_cubugu_olmayan_ekranda_kaplatilmis_pencere_gizlemez() =>
        Assert.False(See(Game with { Bounds = new(-8, -8, 1928, 1088), Maximized = true, HasCaption = true }));

    [Fact]
    public void Baslik_cubugu_olmayan_kaplatilmis_oyun_gizler() =>
        Assert.True(See(Game with { Maximized = true, HasCaption = false }));

    [Fact]
    public void On_pencere_olmayan_gorunmez_katman_gizlemez()
    {
        _open[300] = Game with { Handle = 300, ProcessName = "overlay.exe" };
        Assert.False(See(Editor));
    }

    public static TheoryData<string, WindowSnapshot> NotCandidates => new()
    {
        { "cloaked", Game with { Cloaked = true } },
        { "görünmez", Game with { Visible = false } },
        { "küçültülmüş", Game with { Minimized = true } },
        { "araç penceresi katmanı", Game with { ToolWindow = true } },
        { "masaüstü", Game with { ProcessName = "Explorer.EXE" } },
        { "kendi penceremiz", Game with { ProcessId = Own } },
        { "bir piksel eksik", Game with { Bounds = new(0, 0, 1920, 1079) } },
    };

    [Theory]
    [MemberData(nameof(NotCandidates))]
    public void Tam_ekran_sayilmayan_on_pencere_gizlemez(string why, WindowSnapshot window) =>
        Assert.False(See(window), why);

    [Fact]
    public void Ikinci_ekrandaki_tam_ekran_eksi_koordinatla_da_taninir()
    {
        var left = new PixelRect(-2560, -200, 0, 1240);
        Assert.True(See(Game with { Bounds = left, Screen = left }));
    }

    [Fact]
    public void Baska_ekrana_tiklansa_da_oyun_acik_oldugu_surece_gizli_kalir()
    {
        See(Game);
        for (var i = 0; i < 60; i++)
        {
            _clock.Advance(TimeSpan.FromSeconds(1));
            Assert.True(See(Editor));
        }
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void Baslikli_kaplatilmis_tam_ekran_oyun_Windows_soyleyince_hatirlanir(int state)
    {
        var captioned = Game with { Bounds = new(-8, -8, 1928, 1088), Maximized = true, HasCaption = true };
        See(captioned, state);
        for (var i = 0; i < 60; i++)
        {
            _clock.Advance(TimeSpan.FromSeconds(1));
            Assert.True(See(Editor));
        }

        // Öne gelip Windows artık tam ekran demiyorsa sıradan pencereye dönmüştür.
        See(captioned);
        _clock.Advance(TimeSpan.FromSeconds(3));
        Assert.False(See(captioned));
        Assert.False(See(Editor));
    }

    [Fact]
    public void Tam_ekran_durumu_gecikmeyle_dusunce_kaplatilmis_tarayici_gizli_tutmaz()
    {
        var browser = Game with { Handle = 400, ProcessName = "browser.exe", Maximized = true, HasCaption = true };
        See(Game, state: 3);
        _open.Remove(Game.Handle);
        Assert.True(See(browser, state: 3));
        See(browser);
        _clock.Advance(TimeSpan.FromSeconds(3));
        Assert.False(See(browser));
        Assert.False(See(Editor));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void Kilit_ve_sunum_durumunda_kaplatilmis_pencere_hatirlanmaz(int state)
    {
        See(Game with { Maximized = true, HasCaption = true }, state);
        See(Editor);
        _clock.Advance(TimeSpan.FromSeconds(3));
        Assert.False(See(Editor));
    }

    [Fact]
    public void Iki_ekranda_iki_tam_ekrandan_biri_kapaninca_gizli_kalir()
    {
        var film = Game with { Handle = 101, ProcessId = 51 };
        See(Game);
        See(film);
        _open.Remove(film.Handle);
        _clock.Advance(TimeSpan.FromSeconds(10));
        Assert.True(See(Editor));
    }

    [Fact]
    public void Oyun_kapaninca_3_saniye_kesintisiz_temizse_doner()
    {
        See(Game);
        _open.Remove(Game.Handle);
        Assert.True(See(Editor));
        _clock.Advance(TimeSpan.FromSeconds(2));
        Assert.True(See(Editor));
        Assert.True(See(Editor, state: 3));
        _clock.Advance(TimeSpan.FromSeconds(2));
        Assert.True(See(Editor));
        _clock.Advance(TimeSpan.FromSeconds(2));
        Assert.True(See(Editor));
        _clock.Advance(TimeSpan.FromSeconds(1));
        Assert.False(See(Editor));
    }

    [Fact]
    public void Pencere_numarasi_baska_surece_gecerse_eski_oyun_unutulur()
    {
        See(Game);
        _open[Game.Handle] = Game with { ProcessId = 99 };
        See(Editor);
        _clock.Advance(TimeSpan.FromSeconds(3));
        Assert.False(See(Editor));
    }

    [Fact]
    public void Program_acilirken_3_saniye_dolmadan_gorunmez()
    {
        var fresh = new FullscreenWatch(Own, _clock);
        fresh.Update(Accepting, Editor, _ => null);
        Assert.True(fresh.ShouldHide);
        _clock.Advance(TimeSpan.FromSeconds(3));
        fresh.Update(Accepting, null, _ => null);
        Assert.False(fresh.ShouldHide);
    }
}
