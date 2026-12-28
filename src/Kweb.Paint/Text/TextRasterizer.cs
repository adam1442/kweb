using SkiaSharp;

namespace Kweb.Paint.Text;

/// <summary>Draws glyph runs and decorations: grayscale anti-aliasing, subpixel positioning, no hinting (the reference Chromium flags).</summary>
internal static class TextRasterizer
{
    private static SKFont Font(GlyphItem item) => new(((SkiaTypeface)item.Face).Typeface, item.Size)
    {
        Edging = SKFontEdging.Antialias,
        Hinting = SKFontHinting.None,
        Subpixel = true,
        LinearMetrics = true,
        Embolden = item.Embolden,
        SkewX = item.Skew ? -0.25f : 0,
    };

    private static SKTextBlob? Blob(GlyphItem item, SKFont font)
    {
        if (item.Glyphs.IsEmpty)
        {
            return null;
        }

        using var builder = new SKTextBlobBuilder();
        var points = new SKPoint[item.Glyphs.Length];
        for (int i = 0; i < points.Length; i++)
        {
            points[i] = new SKPoint(item.X[i], item.Y[i]);
        }

        SKPositionedRunBuffer run = builder.AllocatePositionedRun(font, points.Length);
        item.Glyphs.AsSpan().CopyTo(run.Glyphs);
        points.CopyTo(run.Positions);
        return builder.Build();
    }

    public static void Draw(GlyphItem item, SKCanvas canvas)
    {
        using SKFont font = Font(item);
        using SKTextBlob? blob = Blob(item, font);
        if (blob is null)
        {
            return;
        }

        using var paint = new SKPaint { Color = new SKColor(item.Color.R, item.Color.G, item.Color.B, item.Color.A), IsAntialias = true };
        using SKMaskFilter? blur = item.Sigma > 0 ? SKMaskFilter.CreateBlur(SKBlurStyle.Normal, item.Sigma) : null;
        paint.MaskFilter = blur;
        if (item.StrokeWidth > 0)
        {
            paint.Style = SKPaintStyle.Stroke;
            paint.StrokeWidth = item.StrokeWidth;
        }

        canvas.DrawText(blob, 0, 0, paint);
    }

    public static void Draw(DecorationItem item, SKCanvas canvas)
    {
        float t = item.Thickness;
        using var paint = new SKPaint { Color = new SKColor(item.Color.R, item.Color.G, item.Color.B, item.Color.A), IsAntialias = item.Style is "wavy" or "dotted" };
        canvas.Save();
        if (item.SkipInk is { } glyphs)
        {
            using SKFont font = Font(glyphs);
            using SKTextBlob? blob = Blob(glyphs, font);
            float[] cuts = blob?.GetIntercepts(item.Top, item.Top + t, paint) ?? [];
            for (int i = 0; i + 1 < cuts.Length; i += 2)
            {
                // Blink leaves one line thickness of space on each side of the ink.
                canvas.ClipRect(new SKRect(cuts[i] - t, item.Top - (t * 4), cuts[i + 1] + t, item.Top + (t * 5)), SKClipOperation.Difference);
            }
        }

        var rect = new SKRect(item.Left, item.Top, item.Left + item.Width, item.Top + t);
        switch (item.Style)
        {
            case "double":
                canvas.DrawRect(rect, paint);
                rect.Offset(0, t * 2);
                canvas.DrawRect(rect, paint);
                break;
            case "dotted" or "dashed":
                float length = item.Style == "dotted" ? t : t * 3;
                for (float x = rect.Left; x < rect.Right; x += length * 2)
                {
                    canvas.DrawRect(new SKRect(x, rect.Top, Math.Min(x + length, rect.Right), rect.Bottom), paint);
                }

                break;
            case "wavy":
                paint.Style = SKPaintStyle.Stroke;
                paint.StrokeWidth = t;
                using (var path = new SKPath())
                {
                    float step = t * 2.5f, middle = item.Top + (t / 2);
                    path.MoveTo(rect.Left, middle);
                    float sign = -1;
                    for (float x = rect.Left; x < rect.Right; x += step * 2)
                    {
                        path.QuadTo(x + step, middle + (sign * t * 3), x + (step * 2), middle);
                        sign = -sign;
                    }

                    canvas.ClipRect(new SKRect(rect.Left, item.Top - (t * 4), rect.Right, item.Top + (t * 5)));
                    canvas.DrawPath(path, paint);
                }

                break;
            default:
                canvas.DrawRect(rect, paint);
                break;
        }

        canvas.Restore();
    }
}
