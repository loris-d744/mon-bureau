using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MonBureau.Services;

/// <summary>Redimensionnement des icônes, sans passer par le rendu WPF.</summary>
public static class IconScale
{
    /// <summary>Pixels BGRA prémultipliés d'une image, à sa taille d'origine.</summary>
    public static (byte[] px, int w, int h) Pixels(BitmapSource src)
    {
        if (src.Format != PixelFormats.Pbgra32) src = new FormatConvertedBitmap(src, PixelFormats.Pbgra32, null, 0);
        int w = src.PixelWidth, h = src.PixelHeight;
        var px = new byte[w * h * 4];
        src.CopyPixels(px, w * 4, 0);
        return (px, w, h);
    }

    /// <summary>Redimensionnement carré : moyenne de zone pour réduire, bilinéaire pour agrandir.</summary>
    public static byte[] Resize(byte[] src, int from, int to)
    {
        var dst = new byte[to * to * 4];
        if (to < from)
        {
            double f = (double)from / to;
            for (int y = 0; y < to; y++)
            for (int x = 0; x < to; x++)
            {
                double x0 = x * f, x1 = x0 + f, y0 = y * f, y1 = y0 + f;
                double b = 0, g = 0, r = 0, al = 0, area = 0;
                for (int sy = (int)y0; sy < Math.Ceiling(y1) && sy < from; sy++)
                for (int sx = (int)x0; sx < Math.Ceiling(x1) && sx < from; sx++)
                {
                    double cover = (Math.Min(x1, sx + 1) - Math.Max(x0, sx)) * (Math.Min(y1, sy + 1) - Math.Max(y0, sy));
                    if (cover <= 0) continue;
                    int i = (sy * from + sx) * 4;
                    b += src[i] * cover; g += src[i + 1] * cover; r += src[i + 2] * cover; al += src[i + 3] * cover;
                    area += cover;
                }
                int o = (y * to + x) * 4;
                dst[o] = (byte)(b / area + 0.5); dst[o + 1] = (byte)(g / area + 0.5); dst[o + 2] = (byte)(r / area + 0.5); dst[o + 3] = (byte)(al / area + 0.5);
            }
            return dst;
        }
        double k = (double)from / to;
        for (int y = 0; y < to; y++)
        {
            double fy = Math.Clamp((y + 0.5) * k - 0.5, 0, from - 1);
            int y0 = (int)fy, y1 = Math.Min(y0 + 1, from - 1);
            double ty = fy - y0;
            for (int x = 0; x < to; x++)
            {
                double fx = Math.Clamp((x + 0.5) * k - 0.5, 0, from - 1);
                int x0 = (int)fx, x1 = Math.Min(x0 + 1, from - 1);
                double tx = fx - x0;
                int o = (y * to + x) * 4;
                for (int c = 0; c < 4; c++)
                {
                    double top = src[(y0 * from + x0) * 4 + c] * (1 - tx) + src[(y0 * from + x1) * 4 + c] * tx;
                    double bot = src[(y1 * from + x0) * 4 + c] * (1 - tx) + src[(y1 * from + x1) * 4 + c] * tx;
                    dst[o + c] = (byte)(top * (1 - ty) + bot * ty + 0.5);
                }
            }
        }
        return dst;
    }
}
