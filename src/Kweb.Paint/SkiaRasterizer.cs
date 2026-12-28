using SkiaSharp;

namespace Kweb.Paint;

/// <summary>Executes a display list on a Skia canvas whose unit is one device pixel.</summary>
public static class SkiaRasterizer
{
    /// <summary>Draws the list; the canvas state is unchanged afterwards.</summary>
    /// <param name="list">Commands.</param>
    /// <param name="canvas">Target.</param>
    public static void Draw(DisplayList list, SKCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(canvas);
        int saved = canvas.Save();
        foreach (PaintItem item in list.Items)
        {
            Draw(item, canvas);
        }

        canvas.RestoreToCount(saved);
    }

    private static SKColor Color(Rgba c) => new(c.R, c.G, c.B, c.A);

    private static SKRect Rect(RectD r) => new(r.X, r.Y, r.Right, r.Bottom);

    internal static SKRoundRect Round(RRectD shape)
    {
        var result = new SKRoundRect();
        result.SetRectRadii(
            Rect(shape.Rect),
            [
                new SKPoint(shape.TopLeft.X, shape.TopLeft.Y),
                new SKPoint(shape.TopRight.X, shape.TopRight.Y),
                new SKPoint(shape.BottomRight.X, shape.BottomRight.Y),
                new SKPoint(shape.BottomLeft.X, shape.BottomLeft.Y),
            ]);
        return result;
    }

    private static SKPath Polygon(IEnumerable<PointD> points)
    {
        var path = new SKPath();
        path.AddPoly([.. points.Select(p => new SKPoint(p.X, p.Y))], true);
        return path;
    }

    private static SKPaint Fill(Rgba color) => new() { Color = Color(color), IsAntialias = true, Style = SKPaintStyle.Fill };

    private static void Draw(PaintItem item, SKCanvas canvas)
    {
        switch (item)
        {
            case SaveItem:
                canvas.Save();
                break;
            case RestoreItem:
                canvas.Restore();
                break;
            case OpacityItem o:
                {
                    using var paint = new SKPaint { Color = new SKColor(0, 0, 0, (byte)MathF.Round(o.Opacity * 255)) };
                    canvas.SaveLayer(paint);
                    break;
                }

            case ClipItem c:
                {
                    using SKRoundRect shape = Round(c.Shape);
                    canvas.ClipRoundRect(shape, c.Exclude ? SKClipOperation.Difference : SKClipOperation.Intersect, antialias: true);
                    break;
                }

            case ClipPolygonItem c:
                {
                    using SKPath path = Polygon(c.Points);
                    canvas.ClipPath(path, SKClipOperation.Intersect, c.Antialias);
                    break;
                }

            case GlyphItem glyphs:
                Text.TextRasterizer.Draw(glyphs, canvas);
                break;
            case DecorationItem decoration:
                Text.TextRasterizer.Draw(decoration, canvas);
                break;
            case FillItem f:
                {
                    using SKPaint paint = Fill(f.Color);
                    using SKRoundRect shape = Round(f.Shape);
                    canvas.DrawRoundRect(shape, paint);
                    break;
                }

            case RingItem r:
                Ring(r, canvas);
                break;
            case PolygonItem p:
                {
                    using SKPaint paint = Fill(p.Color);
                    using SKPath path = Polygon(p.Points);
                    canvas.DrawPath(path, paint);
                    break;
                }

            case StrokeItem s:
                Stroke(s, canvas);
                break;
            case ShadowItem s:
                Shadow(s, canvas);
                break;
            case GradientItem g:
                Gradient(g, canvas);
                break;
            default:
                throw new InvalidOperationException($"unknown paint item {item.GetType().Name}");
        }
    }

    private static void Ring(RingItem ring, SKCanvas canvas)
    {
        if (ring.Outer.Rect.IsEmpty)
        {
            return;
        }

        using SKPaint paint = Fill(ring.Color);
        using SKRoundRect outer = Round(ring.Outer);
        if (ring.Inner.Rect.IsEmpty)
        {
            canvas.DrawRoundRect(outer, paint);
            return;
        }

        using SKRoundRect inner = Round(ring.Inner);
        canvas.DrawRoundRectDifference(outer, inner, paint);
    }

    private static void Stroke(StrokeItem s, SKCanvas canvas)
    {
        using SKPaint paint = Fill(s.Color);
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = s.Width;
        paint.StrokeCap = s.RoundCap ? SKStrokeCap.Round : SKStrokeCap.Butt;
        using SKPathEffect? dash = s.Gap > 0 ? SKPathEffect.CreateDash([s.Dash, s.Gap], 0) : null;
        paint.PathEffect = dash;
        if (s.Shape is { } shape)
        {
            // A path (not DrawRoundRect) so that the dash phase starts where Blink's path starts.
            using SKRoundRect rounded = Round(shape);
            using var path = new SKPath();
            // Start index 0 matched Chromium's dash phase best of the eight possible (measured, ADR-0027).
            path.AddRoundRect(rounded, SKPathDirection.Clockwise, 0);
            canvas.DrawPath(path, paint);
        }
        else
        {
            canvas.DrawLine(s.From.X, s.From.Y, s.To.X, s.To.Y, paint);
        }
    }

    private static void Shadow(ShadowItem s, SKCanvas canvas)
    {
        using SKPaint paint = Fill(s.Color);
        using SKMaskFilter? blur = s.Sigma > 0 ? SKMaskFilter.CreateBlur(SKBlurStyle.Normal, s.Sigma) : null;
        paint.MaskFilter = blur;
        using SKRoundRect shape = Round(s.Shape);
        if (!s.Inset)
        {
            canvas.DrawRoundRect(shape, paint);
            return;
        }

        // Everything around the hole, far enough out that the blurred outer edge stays outside the clip.
        SKRect bounds = canvas.LocalClipBounds;
        bounds.Union(Rect(s.Shape.Rect));
        bounds.Inflate((s.Sigma * 4) + 4, (s.Sigma * 4) + 4);
        using var path = new SKPath { FillType = SKPathFillType.EvenOdd };
        path.AddRect(bounds);
        if (!s.Shape.Rect.IsEmpty)
        {
            path.AddRoundRect(shape);
        }

        canvas.DrawPath(path, paint);
    }

    private static void Gradient(GradientItem item, SKCanvas canvas)
    {
        if (item.Period is not { } period)
        {
            Image(item, canvas, Rect(item.Tile));
            return;
        }

        // Like Chromium: one period is recorded and repeated by a filtering shader, so fractional tile edges blend.
        using var recorder = new SKPictureRecorder();
        var cell = new SKRect(0, 0, period.X, period.Y);
        using (SKCanvas tile = recorder.BeginRecording(cell))
        {
            Image(item with { Tile = item.Tile with { X = 0, Y = 0 } }, tile, new SKRect(0, 0, item.Tile.Width, item.Tile.Height));
        }

        using SKPicture picture = recorder.EndRecording();
        using SKShader shader = SKShader.CreatePicture(
            picture, SKShaderTileMode.Repeat, SKShaderTileMode.Repeat, SKFilterMode.Linear, SKMatrix.CreateTranslation(item.Tile.X, item.Tile.Y), cell);
        using var paint = new SKPaint { Shader = shader };
        canvas.DrawRect(canvas.LocalClipBounds, paint);
    }

    private static void Image(GradientItem item, SKCanvas canvas, SKRect target)
    {
        Gradient g = item.Gradient;
        SKColor[] colors = [.. g.Stops.Select(s => Color(s.Color))];
        float[] offsets = [.. g.Stops.Select(s => s.Offset)];
        SKShaderTileMode mode = g.Repeating ? SKShaderTileMode.Repeat : SKShaderTileMode.Clamp;
        var centre = new SKPoint(item.Tile.X + g.Start.X, item.Tile.Y + g.Start.Y);
        using SKShader shader = g.Kind switch
        {
            GradientKind.Linear => SKShader.CreateLinearGradient(centre, new SKPoint(item.Tile.X + g.End.X, item.Tile.Y + g.End.Y), colors, offsets, mode),
            GradientKind.Radial => SKShader.CreateTwoPointConicalGradient(
                centre, g.End.X * g.StartValue, centre, g.End.X, colors, offsets, mode, SKMatrix.CreateScale(1, g.End.Y / g.End.X, centre.X, centre.Y)),
            _ => SKShader.CreateSweepGradient(centre, colors, offsets, mode, g.StartValue, g.EndValue, SKMatrix.CreateRotationDegrees(g.End.X - 90, centre.X, centre.Y)),
        };
        using var paint = new SKPaint { Shader = shader, IsDither = true, IsAntialias = false };
        canvas.DrawRect(target, paint);
    }
}
