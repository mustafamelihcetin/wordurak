using Wordurak.Core;

namespace Wordurak.Tests;

public sealed class LayoutTests
{
    private static readonly Screen Primary = new("A", new(0, 0, 1920, 1080), new(0, 0, 1920, 1040), 1, true);
    private static readonly Screen Scaled = new("B", new(-3840, 0, 0, 2160), new(-3840, 0, 0, 2160), 1.5, false);

    [Fact]
    public void Varsayilan_yer_ana_ekranin_sag_altinda_16_iceridedir()
    {
        var (screen, place) = Layout.Resolve([Scaled, Primary], saved: null);
        Assert.Equal(new PixelRect(1804, 992, 1904, 1024), Layout.Strip(screen, place, 100, 32));
    }

    [Fact]
    public void Kelime_uzayinca_sag_kenar_yerinde_kalir()
    {
        var place = new StripPlace("B", null, 40, 40);
        Assert.Equal(Layout.Strip(Scaled, place, 100, 48).Right, Layout.Strip(Scaled, place, 400, 48).Right);
    }

    [Fact]
    public void Kayitli_yer_olcekli_ekranda_ayni_piksele_doner()
    {
        var strip = new PixelRect(-3000, 501, -2850, 549);
        Assert.Equal(strip, Layout.Strip(Scaled, Layout.PlaceOf(Scaled, strip), 150, 48));
    }

    [Fact]
    public void Kayitli_ekran_cikarilinca_ana_ekrana_takilinca_yerine_doner()
    {
        var saved = new StripPlace("B", null, 200, 300);
        Assert.Equal((Primary, new StripPlace("A", Corner.BottomRight)), Layout.Resolve([Primary], saved));
        Assert.Equal((Scaled, saved), Layout.Resolve([Primary, Scaled], saved));
    }

    [Fact]
    public void Koseler_calisma_alaninin_16_icindedir_ve_koseye_yakin_kenar_sabittir()
    {
        PixelRect At(Corner corner) => Layout.Strip(Scaled, new StripPlace("B", corner), 150, 48);
        Assert.Equal(new PixelRect(-3816, 24, -3666, 72), At(Corner.TopLeft));
        Assert.Equal(new PixelRect(-174, 24, -24, 72), At(Corner.TopRight));
        Assert.Equal(new PixelRect(-3816, 2088, -3666, 2136), At(Corner.BottomLeft));
        Assert.Equal(new PixelRect(-174, 2088, -24, 2136), At(Corner.BottomRight));
    }

    [Fact]
    public void Secilen_kose_ekran_cikarilinca_ana_ekranda_surer() =>
        Assert.Equal((Primary, new StripPlace("A", Corner.TopLeft)), Layout.Resolve([Primary], new StripPlace("B", Corner.TopLeft)));

    [Fact]
    public void Kosedeki_gosterge_cubugunun_ustune_kayar()
    {
        var strip = new PixelRect(1804, 992, 1904, 1024);
        var gauge = new PixelRect(1650, 988, 1919, 1048);
        Assert.Equal(new PixelRect(1804, 948, 1904, 980), Layout.AboveOthers(Primary, strip, [gauge]));

        var stacked = gauge with { Top = 940, Bottom = 990 };
        Assert.Equal(new PixelRect(1804, 900, 1904, 932), Layout.AboveOthers(Primary, strip, [gauge, stacked]));
    }

    [Fact]
    public void Altinda_olmayan_ve_butun_ekrani_kaplayan_pencereler_seridi_oynatmaz()
    {
        var strip = new PixelRect(1804, 992, 1904, 1024);
        PixelRect[] others = [new(0, 0, 1919, 1080), new(0, 990, 1700, 1040), new(1800, 1024, 1900, 1040)];
        Assert.Equal(strip, Layout.AboveOthers(Primary, strip, others));
    }

    [Fact]
    public void Calisma_alani_kuculunce_serit_icinde_kalir()
    {
        var small = Primary with { WorkArea = new(0, 0, 800, 600) };
        var strip = Layout.Strip(small, new StripPlace("A", null, 1800, 1000), 100, 32);
        Assert.Equal(new PixelRect(0, 0, 100, 32), strip);
    }

    [Fact]
    public void Kart_4_yukarida_yer_yoksa_asagidadir_ve_bosluk_karta_sayilir()
    {
        var low = new PixelRect(1804, 992, 1904, 1024);
        var above = Layout.Card(Primary, low, 304, 260);
        Assert.Equal(new PixelRect(1600, 728, 1904, 988), above);
        Assert.True(Layout.CardWithGap(above, low).Contains(1850, 990));

        var high = new PixelRect(10, 10, 110, 42);
        var below = Layout.Card(Primary, high, 304, 260);
        Assert.Equal(new PixelRect(10, 46, 314, 306), below);
        Assert.True(Layout.CardWithGap(below, high).Contains(50, 44));
    }

    [Fact]
    public void Kart_yazarken_acik_kalir_sonuc_okunmadan_kapanmaz()
    {
        var clock = new TestClock();
        var hover = new HoverTracker(clock);
        void Pass(bool overCard)
        {
            for (var i = 0; i < 20; i++)
            {
                clock.Advance(TimeSpan.FromMilliseconds(50));
                hover.Update(false, overCard);
            }
        }

        hover.Update(true, false);
        clock.Advance(TimeSpan.FromMilliseconds(300));
        hover.Update(true, false);
        hover.Pin();
        Pass(overCard: false);
        Assert.True(hover.IsOpen);

        hover.UnpinWhenPointerReturns();
        Pass(overCard: false);
        Assert.True(hover.IsOpen);
        Pass(overCard: true);
        Assert.True(hover.IsOpen);
        Pass(overCard: false);
        Assert.False(hover.IsOpen);
    }

    [Fact]
    public void Klavyeyle_acilan_kart_imlec_gelmeden_kapanmaz()
    {
        var clock = new TestClock();
        var hover = new HoverTracker(clock);
        hover.Pin();
        for (var i = 0; i < 40; i++)
        {
            clock.Advance(TimeSpan.FromMilliseconds(50));
            hover.Update(false, false);
        }
        Assert.True(hover.IsOpen);
    }

    [Theory]
    [InlineData(Corner.BottomRight)]
    [InlineData(Corner.TopLeft)]
    public void Kart_ayrilan_yerden_buyuk_degilse_seridi_ortmez_ve_ekrandan_tasmaz(Corner corner)
    {
        // 1366x768, %150, metin boyutu %200
        var small = new Screen("C", new(0, 0, 1366, 768), new(0, 0, 1366, 696), 1.5, true);
        var strip = Layout.Strip(small, new StripPlace("C", corner), 300, 96);
        var card = Layout.Card(small, strip, 912, Layout.CardRoom(small, strip));
        Assert.False(card.Overlaps(strip));
        Assert.True(card.Top >= 0 && card.Bottom <= 696 && card.Left >= 0 && card.Right <= 1366);
    }

    [Fact]
    public void Kart_300_ms_durunca_acilir_300_ms_ayrilinca_kapanir()
    {
        var clock = new TestClock();
        var hover = new HoverTracker(clock);
        bool After(int ms, bool strip, bool card)
        {
            clock.Advance(TimeSpan.FromMilliseconds(ms));
            hover.Update(strip, card);
            return hover.IsOpen;
        }

        Assert.False(After(0, true, false));
        Assert.False(After(250, true, false));
        Assert.False(After(10, false, false)); // geçerken üstünden geçti
        Assert.False(After(100, true, false));
        Assert.True(After(300, true, false));

        Assert.True(After(50, false, false));
        Assert.True(After(200, false, true)); // boşluktan karta geçti
        Assert.True(After(5000, false, true));
        Assert.True(After(50, false, false));
        Assert.False(After(300, false, false));
    }
}
