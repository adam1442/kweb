using Kweb.Layout.Text;
using Kweb.Style;

namespace Kweb.Avalonia.Text;

/// <summary>Font relative units from the primary face of a family list, as Blink computes them.</summary>
internal sealed class ShaperFontMetrics(AvaloniaTextShaper shaper, string family, int weight, bool italic) : IFontMetrics
{
    private static readonly FallbackFontMetrics Fallback = FallbackFontMetrics.Instance;

    public double XHeight(double fontSize) => Metrics(fontSize)?.XHeight ?? Fallback.XHeight(fontSize);

    public double CapHeight(double fontSize) => Metrics(fontSize)?.CapHeight ?? Fallback.CapHeight(fontSize);

    public double ZeroAdvance(double fontSize) => Advance("0", fontSize, Fallback.ZeroAdvance(fontSize));

    public double IdeographicAdvance(double fontSize) => Advance("\u6C34", fontSize, Fallback.IdeographicAdvance(fontSize));

    public double NormalLineHeight(double fontSize) => Metrics(fontSize) is { } metrics
        ? Math.Round(metrics.Ascent, MidpointRounding.AwayFromZero) + Math.Round(metrics.Descent, MidpointRounding.AwayFromZero)
            + Math.Round(metrics.LineGap, MidpointRounding.AwayFromZero)
        : Fallback.NormalLineHeight(fontSize);

    private FontFace? Face(double size) => shaper.Find(new FontDescription(family, size, weight, italic), -1);

    private FontMetricsData? Metrics(double size) => Face(size) is { } face ? shaper.Metrics(face, size) : null;

    // A font without the glyph uses the css-values-4 fallback.
    private double Advance(string sample, double size, double fallback)
    {
        if (Face(size) is not { } face)
        {
            return fallback;
        }

        IReadOnlyList<ShapedGlyph> glyphs = shaper.Shape(sample, face, size, []);
        return glyphs.Count == 0 || glyphs.Any(g => g.Id == 0) ? fallback : glyphs.Sum(g => g.Advance);
    }
}
