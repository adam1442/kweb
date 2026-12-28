using System.Collections.Immutable;

namespace Kweb.Paint;

/// <summary>Glyphs of one face drawn with one paint.</summary>
/// <param name="Face">A <see cref="Text.SkiaTypeface"/> face.</param>
/// <param name="Size">Size in device pixels.</param>
/// <param name="Glyphs">Glyph ids.</param>
/// <param name="X">Device x of each glyph origin.</param>
/// <param name="Y">Device y of each glyph origin.</param>
/// <param name="Color">Fill colour.</param>
/// <param name="Embolden">Synthetic bold.</param>
/// <param name="Skew">Synthetic oblique.</param>
/// <param name="Sigma">Gaussian blur of a text shadow.</param>
/// <param name="StrokeWidth">Outline width, 0 for fill.</param>
public sealed record GlyphItem(object Face, float Size, ImmutableArray<ushort> Glyphs, ImmutableArray<float> X, ImmutableArray<float> Y, Rgba Color, bool Embolden = false, bool Skew = false, float Sigma = 0, float StrokeWidth = 0) : PaintItem;

/// <summary>An underline, overline or line-through.</summary>
/// <param name="Left">Start.</param>
/// <param name="Top">Top of the line.</param>
/// <param name="Width">Length.</param>
/// <param name="Thickness">Thickness.</param>
/// <param name="Style">solid, double, dotted, dashed or wavy.</param>
/// <param name="Color">Colour.</param>
/// <param name="SkipInk">Glyphs the line must not cross (<c>text-decoration-skip-ink</c>).</param>
public sealed record DecorationItem(float Left, float Top, float Width, float Thickness, string Style, Rgba Color, GlyphItem? SkipInk = null) : PaintItem;
