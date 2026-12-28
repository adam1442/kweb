using System.Collections.Immutable;
using Kweb.Style;

namespace Kweb.Layout.Text;

/// <summary>A text decoration propagated to a text run by a decorating box (css-text-decor-4 2).</summary>
/// <param name="Style">Computed style of the decorating box.</param>
public sealed record TextDecoration(ComputedStyle Style);

/// <summary>A glyph placed relative to its text fragment's left edge and baseline.</summary>
/// <param name="Id">Glyph id.</param>
/// <param name="X">Offset from the left edge.</param>
/// <param name="Y">Offset from the baseline, positive down.</param>
public readonly record struct PlacedGlyph(ushort Id, double X, double Y);

/// <summary>A rendered character: its DOM source and horizontal extent inside the fragment.</summary>
/// <param name="SourceOffset">UTF-16 offset in the DOM text node, or -1 for generated characters.</param>
/// <param name="X">Left edge relative to the fragment.</param>
/// <param name="Width">Advance.</param>
public readonly record struct PlacedCharacter(int SourceOffset, double X, double Width);

/// <summary>Emphasis marks of a text run (css-text-decor-4 3), one glyph per marked character.</summary>
/// <param name="Face">Face of the mark.</param>
/// <param name="Size">Size of the mark in px (half the text size).</param>
/// <param name="Glyphs">Positions relative to the fragment's left edge; Y is relative to the text baseline.</param>
public sealed record EmphasisMarks(FontFace Face, double Size, ImmutableArray<PlacedGlyph> Glyphs);

/// <summary>The content of a text fragment.</summary>
public sealed class TextContent
{
    internal TextContent()
    {
    }

    /// <summary>The DOM text node, if the text comes from one.</summary>
    public Kweb.Dom.Text? Source { get; internal init; }

    /// <summary>Style of the element that owns the text.</summary>
    public ComputedStyle? Style { get; internal init; }

    /// <summary>The face.</summary>
    public required FontFace Face { get; init; }

    /// <summary>Font size in px.</summary>
    public required double FontSize { get; init; }

    /// <summary>Glyphs.</summary>
    public required ImmutableArray<PlacedGlyph> Glyphs { get; init; }

    /// <summary>Characters in logical order, for hit testing and ranges.</summary>
    public required ImmutableArray<PlacedCharacter> Characters { get; init; }

    /// <summary>The rendered text (after white space processing and transforms).</summary>
    public required string Text { get; init; }

    /// <summary>A list marker drawn as a shape instead of glyphs: disc, circle, square or a disclosure triangle.</summary>
    public string? Symbol { get; internal init; }

    /// <summary>Distance from the fragment top to the baseline.</summary>
    public required double Ascent { get; init; }

    /// <summary>Metrics of the face.</summary>
    public required FontMetricsData Metrics { get; init; }

    /// <summary>Emphasis marks, if <c>text-emphasis-style</c> asks for them.</summary>
    public EmphasisMarks? Emphasis { get; internal init; }

    /// <summary>Decorations, outermost first.</summary>
    public ImmutableArray<TextDecoration> Decorations { get; internal init; } = [];

    /// <summary>The offset (into <see cref="Text"/>) of the caret position nearest to a horizontal position.</summary>
    /// <param name="x">Position relative to the fragment.</param>
    /// <returns>An index from 0 to the text length.</returns>
    public int PositionAt(double x)
    {
        for (int i = 0; i < Characters.Length; i++)
        {
            if (x < Characters[i].X + (Characters[i].Width / 2))
            {
                return i;
            }
        }

        return Characters.Length;
    }

    /// <summary>The horizontal extent of a character range, for selection painting.</summary>
    /// <param name="start">First index.</param>
    /// <param name="end">End index, exclusive.</param>
    /// <returns>Left edge and width relative to the fragment; zero width for an empty range.</returns>
    public (double X, double Width) RangeExtent(int start, int end)
    {
        start = Math.Clamp(start, 0, Characters.Length);
        end = Math.Clamp(end, start, Characters.Length);
        if (start == end)
        {
            return (start < Characters.Length ? Characters[start].X : Characters.Length == 0 ? 0 : Characters[^1].X + Characters[^1].Width, 0);
        }

        double left = Characters[start].X;
        return (left, Characters[end - 1].X + Characters[end - 1].Width - left);
    }
}
