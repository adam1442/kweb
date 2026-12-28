namespace Kweb.Layout.Text;

/// <summary>The font properties text measurement depends on.</summary>
/// <param name="Family">Family list as computed.</param>
/// <param name="Size">Size in px.</param>
/// <param name="Weight">Weight 1-1000.</param>
/// <param name="Italic">Italic or oblique.</param>
/// <param name="Stretch">Width as a percentage, 100 is normal.</param>
public sealed record FontDescription(string Family, double Size, int Weight = 400, bool Italic = false, double Stretch = 100);

/// <summary>A font face chosen for a description.</summary>
/// <param name="Key">Identity of the face including synthetic styles.</param>
/// <param name="Handle">Renderer-specific typeface object, opaque to layout.</param>
/// <param name="SyntheticBold">Emboldening must be applied when painting.</param>
/// <param name="SyntheticOblique">A skew must be applied when painting.</param>
public sealed record FontFace(string Key, object Handle, bool SyntheticBold = false, bool SyntheticOblique = false);

/// <summary>Unrounded metrics of a face at a size, in px; distances are positive away from the baseline.</summary>
/// <param name="Ascent">Above the baseline.</param>
/// <param name="Descent">Below the baseline.</param>
/// <param name="LineGap">Recommended extra spacing.</param>
/// <param name="XHeight">Height of lowercase x.</param>
/// <param name="UnderlinePosition">Top of the underline below the baseline.</param>
/// <param name="UnderlineThickness">Underline thickness.</param>
/// <param name="StrikeoutPosition">Top of the strikeout above the baseline.</param>
/// <param name="CapHeight">Height of capital letters.</param>
public readonly record struct FontMetricsData(double Ascent, double Descent, double LineGap, double XHeight, double UnderlinePosition, double UnderlineThickness, double StrikeoutPosition, double CapHeight = 0)
{
    /// <summary>Ascent of the em box: the OS/2 typographic ascender and descender scaled to sum to the size.</summary>
    public double EmAscent { get; init; }

    /// <summary>Descent of the em box.</summary>
    public double EmDescent { get; init; }
}

/// <summary>One positioned glyph of a shaped run.</summary>
/// <param name="Id">Glyph id in the face.</param>
/// <param name="Cluster">UTF-16 index, relative to the shaped string, of the cluster the glyph belongs to.</param>
/// <param name="Advance">Horizontal advance in px.</param>
/// <param name="OffsetX">Horizontal offset from the pen position.</param>
/// <param name="OffsetY">Vertical offset, positive down.</param>
public readonly record struct ShapedGlyph(ushort Id, int Cluster, double Advance, double OffsetX = 0, double OffsetY = 0);

/// <summary>Font matching, metrics and shaping; implemented by the Avalonia layer, consumed by inline layout.</summary>
public interface ITextShaper
{
    /// <summary>css-fonts-4 matching: the first face of the family list that has a glyph for the code point.</summary>
    /// <param name="font">The description.</param>
    /// <param name="codePoint">A code point, or -1 for the primary face.</param>
    /// <returns>The face.</returns>
    FontFace Match(FontDescription font, int codePoint);

    /// <summary>Metrics of a face.</summary>
    /// <param name="face">The face.</param>
    /// <param name="size">Size in px.</param>
    /// <returns>The metrics.</returns>
    FontMetricsData Metrics(FontFace face, double size);

    /// <summary>Shapes a left-to-right run of one face.</summary>
    /// <param name="text">The run.</param>
    /// <param name="face">The face.</param>
    /// <param name="size">Size in px.</param>
    /// <param name="features">OpenType features such as <c>liga=0</c>.</param>
    /// <returns>Glyphs in visual order.</returns>
    IReadOnlyList<ShapedGlyph> Shape(string text, FontFace face, double size, IReadOnlyList<string> features);
}
