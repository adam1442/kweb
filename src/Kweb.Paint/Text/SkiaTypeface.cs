using SkiaSharp;

namespace Kweb.Paint.Text;

/// <summary>The handle a font face must carry so the rasterizer can draw its glyphs.</summary>
/// <param name="Typeface">The Skia typeface of the same font file that shaped the text.</param>
public sealed record SkiaTypeface(SKTypeface Typeface);
