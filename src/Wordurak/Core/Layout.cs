namespace Wordurak.Core;

public sealed record Screen(string Name, PixelRect Bounds, PixelRect WorkArea, double Scale, bool IsPrimary);

/// <summary>Şerit ve kartın ekrandaki yeri. Girdi ve çıktı fiziksel piksel, sabitler WPF birimidir.</summary>
public static class Layout
{
    private const double CornerMargin = 16;
    private const double CardGap = 4;
    private const double GapAboveOthers = 8;

    /// <summary>
    /// Kullanıcının seçtiği yer. Seçmediyse ana ekranın sağ altı; o ekran takılı değilse ana ekranın aynı
    /// köşesi (elle bırakıldıysa sağ altı). Kayıt silinmez, ekran takılınca geri dönülür.
    /// </summary>
    public static (Screen Screen, StripPlace Place) Resolve(IReadOnlyList<Screen> screens, StripPlace? saved)
    {
        var screen = screens.FirstOrDefault(s => s.Name == saved?.Screen);
        if (screen is not null)
            return (screen, saved!);

        var primary = screens.FirstOrDefault(s => s.IsPrimary) ?? screens[0];
        return (primary, new StripPlace(primary.Name, saved?.Corner ?? Corner.BottomRight));
    }

    /// <summary>Kelime uzayıp kısalınca köşeye yakın kenar, elle bırakıldıysa sağ kenar yerinde kalır.</summary>
    public static PixelRect Strip(Screen screen, StripPlace place, int width, int height)
    {
        var area = screen.WorkArea;
        var margin = Pixels(CornerMargin, screen);
        var (left, top) = place.Corner switch
        {
            Corner.TopLeft => (area.Left + margin, area.Top + margin),
            Corner.TopRight => (area.Right - margin - width, area.Top + margin),
            Corner.BottomLeft => (area.Left + margin, area.Bottom - margin - height),
            Corner.BottomRight => (area.Right - margin - width, area.Bottom - margin - height),
            _ => (area.Right - Pixels(place.FromRight, screen) - width, area.Bottom - Pixels(place.FromBottom, screen) - height),
        };
        return Inside(area, left, top, width, height);
    }

    /// <summary>
    /// Köşede duran küçük pencerelerin (gösterge çubuğu, dock) üstüne kayar. Yalnız ekranın alt yarısında
    /// başlayanlar sayılır: bütün ekranı kaplayan görünmez katmanlardan kaçılacak yer yoktur.
    /// </summary>
    public static PixelRect AboveOthers(Screen screen, PixelRect strip, IReadOnlyList<PixelRect> others)
    {
        var middle = (screen.WorkArea.Top + screen.WorkArea.Bottom) / 2;
        var low = others.Where(o => o.Top > middle).ToList();
        while (low.Where(o => o.Overlaps(strip)).Select(o => (int?)o.Top).Min() is { } top)
        {
            var bottom = top - Pixels(GapAboveOthers, screen);
            strip = strip with { Top = bottom - strip.Height, Bottom = bottom };
        }
        return strip;
    }

    /// <summary>Elle bırakılan şeridin kaydedilecek yeri.</summary>
    public static StripPlace PlaceOf(Screen screen, PixelRect strip) => new(
        screen.Name,
        Corner: null,
        (screen.WorkArea.Right - strip.Right) / screen.Scale,
        (screen.WorkArea.Bottom - strip.Bottom) / screen.Scale);

    /// <summary>
    /// Kart şeridin üstünde, üstte yer yoksa altında. Şerit ekranın hangi yarısındaysa o yandaki kenarları
    /// hizalıdır; kart ekranın içine doğru açılır.
    /// </summary>
    public static PixelRect Card(Screen screen, PixelRect strip, int width, int height)
    {
        var area = screen.WorkArea;
        var gap = Pixels(CardGap, screen);
        var top = strip.Top - gap - height;
        if (top < area.Top)
            top = strip.Bottom + gap;
        var onLeft = strip.Left + strip.Right < area.Left + area.Right;
        return Inside(area, onLeft ? strip.Left : strip.Right - width, top, width, height);
    }

    /// <summary>Kartın şeridi örtmeden kaplayabileceği en büyük yükseklik (fiziksel piksel).</summary>
    public static int CardRoom(Screen screen, PixelRect strip) =>
        Math.Max(strip.Top - screen.WorkArea.Top, screen.WorkArea.Bottom - strip.Bottom) - Pixels(CardGap, screen);

    /// <summary>Kart ve şeride kadarki boşluk; imleç aradan geçerken kart kapanmasın.</summary>
    public static PixelRect CardWithGap(PixelRect card, PixelRect strip) => card.Top < strip.Top
        ? card with { Bottom = Math.Max(card.Bottom, strip.Top) }
        : card with { Top = Math.Min(card.Top, strip.Bottom) };

    private static int Pixels(double units, Screen screen) => (int)Math.Round(units * screen.Scale);

    private static PixelRect Inside(PixelRect area, int left, int top, int width, int height)
    {
        left = Math.Max(area.Left, Math.Min(left, area.Right - width));
        top = Math.Max(area.Top, Math.Min(top, area.Bottom - height));
        return new PixelRect(left, top, left + width, top + height);
    }
}
