using SkiaSharp;

namespace Kweb.Conformance.Compare;

/// <summary>Outcome of a pixel comparison; <see cref="Diff"/> is a visual aid, never an input to the verdict.</summary>
internal sealed record PixelResult(long Total, long Differing, long AntiAliasIgnored, double MaxPerceptualDelta, PixelBuffer Diff)
{
    public double Fraction => Total == 0 ? 0 : (double)Differing / Total;
}

/// <summary>
/// Own implementation of a perceptual, anti-aliasing-aware image comparison (see docs/decisions/0019-conformance-harness.md).
/// <list type="bullet">
/// <item>Perceptual distance: squared distance in the YIQ (NTSC) colour space with the weights published by Kotsarenko and Ramos (2010).</item>
/// <item>Contract (SPEC section 4): a pixel "differs" when any channel differs by more than the tolerance's channel delta.</item>
/// <item>Anti-aliasing: a differing pixel is ignored (text cases only) when it lies on a luminance slope between two flat regions
/// in either image, after the idea of Vysniauskas (2009): few equal neighbours, both a darker and a brighter neighbour,
/// and the extreme neighbour belongs to a flat area in both images.</item>
/// </list>
/// </summary>
internal static class PixelComparer
{
    // Weights from the paper; the YIQ rows are the NTSC transform.
    private const double WeightY = 0.5053;
    private const double WeightI = 0.299;
    private const double WeightQ = 0.1957;

    /// <summary>Largest possible YIQ delta; the quadratic form is convex, so the maximum is attained at a corner of the +-255 cube.</summary>
    public static double MaxDelta { get; } = ComputeMaxDelta();

    public static PixelResult Compare(PixelBuffer a, PixelBuffer b, Tolerance tol)
    {
        if (a.Width != b.Width || a.Height != b.Height)
        {
            throw new ArgumentException("images must have identical dimensions", nameof(b));
        }

        int w = a.Width;
        int h = a.Height;
        var diff = new SKColor[a.Pixels.Length];
        long differing = 0;
        long aaIgnored = 0;
        double maxDelta = 0;

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                SKColor pa = a.At(x, y);
                SKColor pb = b.At(x, y);
                int index = (y * w) + x;
                (double ra, double ga, double ba) = OnWhite(pa);
                (double rb, double gb, double bb) = OnWhite(pb);
                double dr = ra - rb;
                double dg = ga - gb;
                double db = ba - bb;
                int channelMax = (int)Math.Round(Math.Max(Math.Abs(dr), Math.Max(Math.Abs(dg), Math.Abs(db))), MidpointRounding.AwayFromZero);

                if (channelMax <= tol.ChannelDelta)
                {
                    diff[index] = Faded(pa);
                    continue;
                }

                maxDelta = Math.Max(maxDelta, Yiq(dr, dg, db));
                if (tol.IgnoreAntiAliasing && (IsAntiAliased(a, b, x, y) || IsAntiAliased(b, a, x, y)))
                {
                    aaIgnored++;
                    diff[index] = new SKColor(255, 221, 0);
                }
                else
                {
                    differing++;
                    diff[index] = new SKColor(255, 0, 0);
                }
            }
        }

        return new PixelResult((long)w * h, differing, aaIgnored, maxDelta / MaxDelta, new PixelBuffer(w, h, diff));
    }

    /// <summary>Perceptual distance between two colours (alpha composited on white), unnormalised: 0 .. <see cref="MaxDelta"/>.</summary>
    public static double Delta(SKColor p, SKColor q)
    {
        (double r1, double g1, double b1) = OnWhite(p);
        (double r2, double g2, double b2) = OnWhite(q);
        return Yiq(r1 - r2, g1 - g2, b1 - b2);
    }

    private static double Yiq(double dr, double dg, double db)
    {
        double y = (dr * 0.299) + (dg * 0.587) + (db * 0.114);
        double i = (dr * 0.595716) - (dg * 0.274453) - (db * 0.321263);
        double q = (dr * 0.211456) - (dg * 0.522591) + (db * 0.311135);
        return (WeightY * y * y) + (WeightI * i * i) + (WeightQ * q * q);
    }

    private static double ComputeMaxDelta()
    {
        double max = 0;
        double[] corner = [-255, 255];
        foreach (double r in corner)
        {
            foreach (double g in corner)
            {
                foreach (double bl in corner)
                {
                    max = Math.Max(max, Yiq(r, g, bl));
                }
            }
        }

        return max;
    }

    private static (double R, double G, double B) OnWhite(SKColor c)
    {
        double a = c.Alpha / 255.0;
        return (255 + ((c.Red - 255) * a), 255 + ((c.Green - 255) * a), 255 + ((c.Blue - 255) * a));
    }

    private static double Brightness(SKColor c)
    {
        (double r, double g, double b) = OnWhite(c);
        return (r * 0.299) + (g * 0.587) + (b * 0.114);
    }

    private static SKColor Faded(SKColor c)
    {
        byte grey = (byte)(255 - ((255 - (int)Math.Round(Brightness(c))) * 0.2));
        return new SKColor(grey, grey, grey);
    }

    private static bool IsAntiAliased(PixelBuffer img, PixelBuffer other, int x, int y)
    {
        int x0 = Math.Max(x - 1, 0);
        int y0 = Math.Max(y - 1, 0);
        int x1 = Math.Min(x + 1, img.Width - 1);
        int y1 = Math.Min(y + 1, img.Height - 1);
        int equal = (x == x0 || x == x1 || y == y0 || y == y1) ? 1 : 0;
        double centre = Brightness(img.At(x, y));
        double min = 0;
        double max = 0;
        (int X, int Y) darkest = (0, 0);
        (int X, int Y) brightest = (0, 0);

        for (int nx = x0; nx <= x1; nx++)
        {
            for (int ny = y0; ny <= y1; ny++)
            {
                if (nx == x && ny == y)
                {
                    continue;
                }

                double d = Brightness(img.At(nx, ny)) - centre;
                if (Math.Abs(d) < 1e-9)
                {
                    if (++equal > 2)
                    {
                        return false;
                    }
                }
                else if (d < min)
                {
                    min = d;
                    darkest = (nx, ny);
                }
                else if (d > max)
                {
                    max = d;
                    brightest = (nx, ny);
                }
            }
        }

        if (min == 0 || max == 0)
        {
            return false;
        }

        return (InFlatArea(img, darkest.X, darkest.Y) && InFlatArea(other, darkest.X, darkest.Y))
            || (InFlatArea(img, brightest.X, brightest.Y) && InFlatArea(other, brightest.X, brightest.Y));
    }

    private static bool InFlatArea(PixelBuffer img, int x, int y)
    {
        int x0 = Math.Max(x - 1, 0);
        int y0 = Math.Max(y - 1, 0);
        int x1 = Math.Min(x + 1, img.Width - 1);
        int y1 = Math.Min(y + 1, img.Height - 1);
        int equal = (x == x0 || x == x1 || y == y0 || y == y1) ? 1 : 0;
        SKColor c = img.At(x, y);
        for (int nx = x0; nx <= x1; nx++)
        {
            for (int ny = y0; ny <= y1; ny++)
            {
                if ((nx != x || ny != y) && img.At(nx, ny) == c && ++equal > 2)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
