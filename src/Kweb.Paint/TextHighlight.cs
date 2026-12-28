namespace Kweb.Paint;

/// <summary>A highlighted DOM text range (selection), painted behind the glyphs.</summary>
/// <param name="Node">The text node.</param>
/// <param name="Start">First UTF-16 offset.</param>
/// <param name="End">End offset, exclusive.</param>
/// <param name="Background">Highlight colour.</param>
public sealed record TextHighlight(Kweb.Dom.Text Node, int Start, int End, Rgba Background);
