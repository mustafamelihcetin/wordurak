using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Wordurak.Ui;

/// <summary>Simge: yuvarlak köşeli yeşil kare, sağ altında tek nokta. Köşede duran kelimeyi anlatır.</summary>
internal static class IconArt
{
    public static BitmapSource Draw(int size)
    {
        // Küçük boylarda tam piksele oturur; yoksa noktanın çevresi bulanık bir halka olur.
        var (center, radius) = size <= 24
            ? (Math.Round(size * 0.68), Math.Round(size * 0.18))
            : (size * 0.68, size * 0.14);
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.DrawRoundedRectangle(Palette.Brush(Color.FromRgb(0x3F, 0x8A, 0x70)), null,
                new Rect(0, 0, size, size), size * 0.22, size * 0.22);
            context.DrawEllipse(Palette.Brush(Color.FromRgb(0xF7, 0xF6, 0xF2)), null,
                new Point(center, center), radius, radius);
        }

        var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    /// <summary>Verilen boyları içeren .ico dosyası (her boy PNG olarak).</summary>
    public static byte[] Ico(params int[] sizes)
    {
        var images = sizes.Select(size =>
        {
            var encoder = new PngBitmapEncoder { Frames = { BitmapFrame.Create(Draw(size)) } };
            using var png = new MemoryStream();
            encoder.Save(png);
            return png.ToArray();
        }).ToList();

        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write((short)0);
        writer.Write((short)1);
        writer.Write((short)sizes.Length);
        var offset = 6 + 16 * sizes.Length;
        for (var i = 0; i < sizes.Length; i++)
        {
            var side = (byte)(sizes[i] == 256 ? 0 : sizes[i]);
            writer.Write(side);
            writer.Write(side);
            writer.Write((short)0);
            writer.Write((short)1);
            writer.Write((short)32);
            writer.Write(images[i].Length);
            writer.Write(offset);
            offset += images[i].Length;
        }
        images.ForEach(writer.Write);
        writer.Flush();
        return stream.ToArray();
    }
}
