using System.Windows;
using System.Windows.Interop;
using Wordurak.Core;
using Wordurak.Ui;
using Wordurak.Win32;

namespace Wordurak.Tests;

/// <summary>Gerçek pencere tanıtıcısı isteyen testler. Pencereler ekranın çok dışında durur ve etkinleşmez.</summary>
public sealed class WindowTests
{
    private const int WM_CLOSE = 0x0010;
    private static readonly PixelRect OffScreen = new(-30000, -30000, -29900, -29950);

    [Fact]
    public void Kapatma_iletisi_karti_ve_seridi_yok_etmez_sonraki_acilis_calisir() => Sta.Run(() =>
    {
        foreach (var window in new QuietWindow[] { new StripWindow(), new CardWindow(new CardView(false)) })
        {
            Native.SetWindowPos(window.Handle, 0, OffScreen.Left, OffScreen.Top, OffScreen.Width, OffScreen.Height, Native.SWP_NOACTIVATE);
            window.Show();
            Native.SendMessage(window.Handle, WM_CLOSE, 0, 0);
            Assert.True(window.IsVisible);

            window.Hide();
            Native.SendMessage(window.Handle, WM_CLOSE, 0, 0);
            window.Show();
            Assert.True(window.IsVisible);
            window.Hide();
        }
    });

    [Fact]
    public void Kapatma_iletisi_kartta_kapatma_istegi_sayilir() => Sta.Run(() =>
    {
        var card = new CardWindow(new CardView(false));
        var asked = 0;
        card.CloseAsked += () => asked++;
        Native.SendMessage(card.Handle, WM_CLOSE, 0, 0);
        Assert.Equal(1, asked);
    });

    [Fact]
    public void Metin_boyutu_kartla_seridi_birlikte_buyutur() => Sta.Run(() =>
    {
        var screen = new Screen("A", new(-31000, -31000, -29000, -29000), new(-31000, -31000, -29000, -29000), 1, true);
        var view = new CardView(false);
        view.ShowRest(new Rest("Bugünlük bitti.", "", false, false));
        foreach (var window in new QuietWindow[] { new StripWindow(), new CardWindow(view) })
        {
            (int Width, int Height) Measured()
            {
                var size = (0, 0);
                window.Arrange(screen, (width, height) =>
                {
                    size = (width, height);
                    return new PixelRect(-30000, -30000, -30000 + width, -30000 + height);
                });
                return size;
            }

            var (width, height) = Measured();
            window.TextScale = 2;
            var scaled = Measured();
            Assert.InRange(scaled.Width, 2 * width - 2, 2 * width + 2);
            Assert.InRange(scaled.Height, 2 * height - 2, 2 * height + 2);
        }
    });
}
