using System.Collections.Immutable;
using Kweb.Layout.Text;
using Kweb.Style;

namespace Kweb.Paint;

internal sealed partial class BoxPainter
{
    /// <summary>Text painting order of css-text-decor-4: shadows, underline and overline, text, line-through.</summary>
    public void Text(TextContent text, double x, double y, double width, double height)
    {
        if (text.Style is not { } style || style.GetPropertyValue("visibility") != "visible")
        {
            return;
        }

        Highlight(text, x, y, height);
        if (text.Symbol is { } symbol)
        {
            Symbol(symbol, Values.Color(style, "color"), x, y, width, height, text.FontSize, text.Ascent);
            return;
        }

        // Glyph baselines snap to device pixels; horizontal positions stay fractional.
        double baseline = Math.Round((y + text.Ascent) * scale);
        ImmutableArray<ushort> ids = [.. text.Glyphs.Select(g => g.Id)];
        ImmutableArray<float> gx = [.. text.Glyphs.Select(g => (float)((x + g.X) * scale))];
        ImmutableArray<float> gy = [.. text.Glyphs.Select(g => (float)(baseline + (g.Y * scale)))];
        Rgba color = Values.Color(style, "color");
        var glyphs = new GlyphItem(text.Face.Handle, (float)(text.FontSize * scale), ids, gx, gy, color, text.Face.SyntheticBold, text.Face.SyntheticOblique);

        foreach (CssValue layer in Values.Layers(style.GetValue("text-shadow")).Reverse())
        {
            if (layer is CssShadow shadow)
            {
                (float dx, float dy, float blur, _) = ShadowLengths(shadow);
                Add(glyphs with
                {
                    X = [.. gx.Select(v => v + dx)],
                    Y = [.. gy.Select(v => v + dy)],
                    Color = Values.Color(shadow.Color, style),
                    Sigma = blur / 2,
                });
            }
        }

        var through = new List<DecorationItem>();
        foreach (TextDecoration decoration in text.Decorations)
        {
            ComputedStyle owner = decoration.Style;
            string lines = owner.GetPropertyValue("text-decoration-line");
            Rgba ink = Values.Color(owner, "text-decoration-color");
            string kind = owner.GetPropertyValue("text-decoration-style");
            string specified = owner.GetPropertyValue("text-decoration-thickness");
            double fontSize = Layout.Boxes.TextStyle.Px(owner.GetPropertyValue("font-size"), text.FontSize);
            double thickness = specified == "from-font" ? text.Metrics.UnderlineThickness
                : specified.Contains('%', StringComparison.Ordinal) ? fontSize * double.Parse(specified.TrimEnd('%'), System.Globalization.CultureInfo.InvariantCulture) / 100
                : Layout.Boxes.TextStyle.Px(specified, fontSize / 10);
            float t = (float)Math.Max(1, Math.Round(thickness * scale));
            float left = (float)(x * scale), length = (float)(width * scale);
            GlyphItem? skip = owner.GetPropertyValue("text-decoration-skip-ink") == "none" ? null : glyphs;
            double offset = Layout.Boxes.TextStyle.Px(owner.GetPropertyValue("text-underline-offset"), 0);
            if (lines.Contains("underline", StringComparison.Ordinal))
            {
                // Blink, auto position: the gap below the baseline is half the thickness, at least 1px.
                double gap = owner.GetPropertyValue("text-underline-position").Contains("under", StringComparison.Ordinal)
                    ? (height - text.Ascent) * scale
                    : Math.Max(1, Math.Ceiling(thickness / 2)) * scale;
                Add(new DecorationItem(left, (float)(baseline + gap + (offset * scale)), length, t, kind, ink, skip));
            }

            if (lines.Contains("overline", StringComparison.Ordinal))
            {
                Add(new DecorationItem(left, (float)(y * scale), length, t, kind, ink, skip));
            }

            if (lines.Contains("line-through", StringComparison.Ordinal))
            {
                double middle = baseline - (text.Metrics.XHeight * scale / 2);
                through.Add(new DecorationItem(left, (float)Math.Round(middle - (t / 2)), length, t, kind, ink));
            }
        }

        double stroke = Layout.Boxes.TextStyle.Px(style.GetPropertyValue("-webkit-text-stroke-width"), 0);
        Add(glyphs);
        if (text.Emphasis is { } emphasis)
        {
            Add(new GlyphItem(
                emphasis.Face.Handle,
                (float)(emphasis.Size * scale),
                [.. emphasis.Glyphs.Select(g => g.Id)],
                [.. emphasis.Glyphs.Select(g => (float)((x + g.X) * scale))],
                [.. emphasis.Glyphs.Select(g => (float)(baseline + (g.Y * scale)))],
                Values.Color(style, "text-emphasis-color"),
                emphasis.Face.SyntheticBold,
                emphasis.Face.SyntheticOblique));
        }

        if (stroke > 0)
        {
            Add(glyphs with { Color = Values.Color(style, "-webkit-text-stroke-color"), StrokeWidth = (float)(stroke * scale) });
        }

        foreach (DecorationItem item in through)
        {
            Add(item);
        }
    }

    private void Highlight(TextContent text, double x, double y, double height)
    {
        foreach (TextHighlight highlight in Highlights.Where(h => h.Node == text.Source))
        {
            int first = -1, last = -1;
            for (int i = 0; i < text.Characters.Length; i++)
            {
                int offset = text.Characters[i].SourceOffset;
                if (offset >= highlight.Start && offset < highlight.End)
                {
                    first = first < 0 ? i : first;
                    last = i;
                }
            }

            if (first >= 0)
            {
                (double left, double width) = text.RangeExtent(first, last + 1);
                var rect = new RectD((float)((x + left) * scale), (float)(y * scale), (float)(width * scale), (float)(height * scale));
                Add(new FillItem(new RRectD(rect), highlight.Background));
            }
        }
    }

    private void Symbol(string symbol, Rgba color, double x, double y, double width, double height, double fontSize, double ascent)
    {
        if (symbol.StartsWith("disclosure", StringComparison.Ordinal))
        {
            // Blink draws the triangles in a square of 0.66em; here it stands on the baseline.
            double side = fontSize * 0.66;
            PointD At(double u, double v) => new((float)((x + (u * side)) * scale), (float)((y + ascent - side + (v * side)) * scale));
            Add(new PolygonItem(
                symbol switch
                {
                    "disclosure-open" => [At(0, 0.07), At(1, 0.07), At(0.5, 0.93)],
                    "disclosure-closed-rtl" => [At(1, 0), At(0.07, 0.5), At(1, 1)],
                    _ => [At(0, 0), At(0.93, 0.5), At(0, 1)],
                },
                color));
            return;
        }

        var rect = new RectD((float)(x * scale), (float)(y * scale), (float)(width * scale), (float)(height * scale));
        if (symbol == "square")
        {
            Add(new FillItem(new RRectD(rect), color));
            return;
        }

        var corner = new Corner(rect.Width / 2, rect.Height / 2);
        var shape = new RRectD(rect, corner, corner, corner, corner);
        if (symbol == "disc")
        {
            Add(new FillItem(shape, color));
            return;
        }

        float line = (float)scale;
        Add(new SaveItem());
        Add(new ClipItem(shape.Inset(line, line, line, line), Exclude: true));
        Add(new FillItem(shape, color));
        Add(new RestoreItem());
    }
}
