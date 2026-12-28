namespace Kweb.Layout.Text;

/// <summary>The font properties text measurement depends on.</summary>
/// <param name="Family">Family list as computed.</param>
/// <param name="Size">Size in px.</param>
/// <param name="Weight">Weight 1-1000.</param>
/// <param name="Italic">Italic or oblique.</param>
public sealed record FontDescription(string Family, double Size, int Weight = 400, bool Italic = false);

/// <summary>Metrics of a shaped run.</summary>
/// <param name="Advance">Total advance.</param>
/// <param name="Ascent">Distance from baseline to the top of the font box.</param>
/// <param name="Descent">Distance from baseline to the bottom of the font box.</param>
public readonly record struct TextMetrics(LayoutUnit Advance, LayoutUnit Ascent, LayoutUnit Descent);

/// <summary>Text measurement boundary; implemented by the Avalonia layer, consumed by inline layout.</summary>
public interface ITextShaper
{
    /// <summary>Measures a run that must not be broken.</summary>
    /// <param name="text">The characters.</param>
    /// <param name="font">The font.</param>
    /// <returns>The metrics.</returns>
    TextMetrics Measure(ReadOnlySpan<char> text, FontDescription font);
}
