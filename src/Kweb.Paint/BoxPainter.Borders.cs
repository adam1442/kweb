using System.Collections.Immutable;
using Kweb.Style;

namespace Kweb.Paint;

// Border and outline styles. Dash, double, groove/ridge and inset/outset rules follow Blink's
// box_border_painter.cc and styled_stroke_data.cc (docs/decisions/0027-avalonia-render-path.md).
internal sealed partial class BoxPainter
{
    private static readonly string[] SideNames = ["top", "right", "bottom", "left"];

    private readonly record struct Edge(float Width, string Style, Rgba Color)
    {
        public bool Visible => Width > 0 && Style is not ("none" or "hidden") && Color.A > 0;
    }

    private void Border(ComputedStyle style, BoxGeometry box)
    {
        float[] widths = [box.Widths.Top, box.Widths.Right, box.Widths.Bottom, box.Widths.Left];
        var edges = new Edge[4];
        for (int i = 0; i < 4; i++)
        {
            string line = style.GetPropertyValue($"border-{SideNames[i]}-style");

            // Blink draws double borders thinner than three pixels as solid.
            CssValue? declared = style.GetValue($"border-{SideNames[i]}-color");

            // Blink shades a 3D border whose colour is currentcolor from #eeeeee, whatever `color` is (crbug.com/316559).
            Rgba color = line is "inset" or "outset" or "groove" or "ridge" && declared is not CssColorValue
                ? new Rgba(238, 238, 238)
                : Values.Color(declared, style);
            edges[i] = new Edge(widths[i], (line == "double" && widths[i] < 3) || (line is "groove" or "ridge" && widths[i] < 2) ? "solid" : line, color);
        }

        Edges(box.Border, edges);
    }

    public void Outline(ComputedStyle style, BoxGeometry box)
    {
        string line = style.GetPropertyValue("outline-style");
        double width = Values.Length(style.GetValue("outline-width"), 0) * scale;
        if (line is "none" or "hidden" || width <= 0)
        {
            return;
        }

        float w = width < 1 ? 1 : (float)Math.Floor(width);
        float offset = (float)Math.Truncate(Values.Length(style.GetValue("outline-offset"), 0) * scale);
        offset = Math.Max(offset, -(float)Math.Floor(Math.Min(box.Border.Rect.Width, box.Border.Rect.Height) / 2));
        Rgba color = Values.Color(style, "outline-color");
        var edge = new Edge(w, line == "auto" ? "solid" : line, color);
        if (edge.Style == "double" && w < 3)
        {
            edge = edge with { Style = "solid" };
        }

        Edges(box.Border.Outset(offset + w), [edge, edge, edge, edge]);
    }

    private void Edges(RRectD outer, Edge[] edges)
    {
        if (outer.Rect.IsEmpty || !edges.Any(e => e.Visible))
        {
            return;
        }

        RRectD inner = outer.Inset(edges[0].Width, edges[1].Width, edges[2].Width, edges[3].Width);
        bool uniform = edges.All(e => e.Visible && e.Color == edges[0].Color && e.Style == edges[0].Style);
        if (uniform && edges[0].Style == "solid")
        {
            Add(new RingItem(outer, inner, edges[0].Color));
            return;
        }

        if (uniform && edges[0].Style == "double")
        {
            RRectD Stripe(float fraction) => outer.Inset(
                Round(edges[0].Width * fraction),
                Round(edges[1].Width * fraction),
                Round(edges[2].Width * fraction),
                Round(edges[3].Width * fraction));
            Add(new RingItem(outer, Stripe(1f / 3), edges[0].Color));
            Add(new RingItem(Stripe(2f / 3), inner, edges[0].Color));
            return;
        }

        bool sameWidth = edges.All(e => e.Width == edges[0].Width);
        if (uniform && sameWidth && outer.IsRounded && edges[0].Style is "dashed" or "dotted")
        {
            DashedRing(outer, inner, edges[0]);
            return;
        }

        for (int side = 0; side < 4; side++)
        {
            if (edges[side].Visible)
            {
                Side(side, outer, inner, edges);
            }
        }
    }

    private void DashedRing(RRectD outer, RRectD inner, Edge edge)
    {
        // Blink's centre outsets are whole (CSS) pixels.
        float half = MathF.Floor(edge.Width / scale / 2) * scale;
        RRectD centre = outer.Inset(half, half, half, half);
        // Blink passes an int path length; the DPR 2 reference shows it is measured in CSS px.
        float length = MathF.Floor(Perimeter(centre) / scale) * scale;
        (float dash, float gap, bool round) = DashPattern(edge.Style, edge.Width, length, closed: true);
        Add(new SaveItem());
        Add(new ClipItem(outer));
        Add(new ClipItem(inner, Exclude: true));
        // Dashes are stroked wider than the border and cut by the ring clip, so their sides are anti-aliased once.
        float stroke = round ? edge.Width : edge.Width * 2.2f;
        Add(new StrokeItem(default, default, centre, stroke, edge.Color, dash, gap, round));
        Add(new RestoreItem());
    }

    // The length Skia measures for the rounded path, as Blink's Path::length does.
    private static float Perimeter(RRectD shape)
    {
        using var rounded = SkiaRasterizer.Round(shape);
        using var path = new SkiaSharp.SKPath();
        path.AddRoundRect(rounded, SkiaSharp.SKPathDirection.Clockwise, 0);
        using var measure = new SkiaSharp.SKPathMeasure(path, false);
        return measure.Length;
    }

    private static (float Dash, float Gap, bool Round) DashPattern(string style, float width, float length, bool closed)
    {
        if (style == "dotted" && width > 3)
        {
            return length < 2 * width ? (0, 2 * width, true) : (0, BestGap(length, width, width, closed) + width - 0.01f, true);
        }

        float dash = style == "dashed" ? width * (width >= 3 ? 2 : 3) : width;
        float gap = style == "dashed" ? width * (width >= 3 ? 1 : 2) : width;
        if (length <= dash * 2)
        {
            return (length, 0, false);
        }

        float twoDashes = (2 * dash) + gap + (closed ? gap : 0);
        if (length <= twoDashes)
        {
            float m = length / twoDashes;
            return (dash * m, gap * m, false);
        }

        return (dash, style == "dashed" ? BestGap(length, dash, gap, closed) : gap, false);
    }

    private static float BestGap(float length, float dash, float gap, bool closed)
    {
        float available = closed ? length : length + gap;
        float min = MathF.Floor(available / (dash + gap));
        float max = min + 1;
        float minGap = (length - (min * dash)) / (closed ? min : min - 1);
        float maxGap = (length - (max * dash)) / (closed ? max : max - 1);
        return maxGap <= 0 || Math.Abs(minGap - gap) < Math.Abs(maxGap - gap) ? minGap : maxGap;
    }

    // One side: clip to the mitre polygon (corner to inner corner), then draw the line style over the whole side.
    private void Side(int side, RRectD outer, RRectD inner, Edge[] edges)
    {
        Edge edge = edges[side];
        RectD o = outer.Rect, i = inner.Rect;
        PointD[] outerCorners = [new(o.X, o.Y), new(o.Right, o.Y), new(o.Right, o.Bottom), new(o.X, o.Bottom)];
        PointD[] innerCorners = [new(i.X, i.Y), new(i.Right, i.Y), new(i.Right, i.Bottom), new(i.X, i.Bottom)];
        Corner[] radii = [outer.TopLeft, outer.TopRight, outer.BottomRight, outer.BottomLeft];
        int first = side, second = (side + 1) % 4;

        PointD Mitre(int corner)
        {
            PointD a = outerCorners[corner], b = innerCorners[corner];
            if (!outer.IsRounded)
            {
                return b;
            }

            // Extend the mitre line past the inner curve so the whole curved corner is covered.
            float dx = b.X - a.X, dy = b.Y - a.Y;
            float tx = dx == 0 ? float.MaxValue : Math.Max(radii[corner].X, Math.Abs(dx)) / Math.Abs(dx);
            float ty = dy == 0 ? float.MaxValue : Math.Max(radii[corner].Y, Math.Abs(dy)) / Math.Abs(dy);
            float t = Math.Min(tx, ty);
            t = t == float.MaxValue ? 1 : t;
            return new PointD(a.X + (dx * t), a.Y + (dy * t));
        }

        ImmutableArray<PointD> polygon = [outerCorners[first], outerCorners[second], Mitre(second), Mitre(first)];
        bool horizontal = side is 0 or 2;
        bool topLeft = side is 0 or 3;

        if (edge.Style == "solid" && !outer.IsRounded)
        {
            Add(new PolygonItem(polygon, edge.Color));
            return;
        }

        Add(new SaveItem());
        // Anti-aliased mitres would leave a visible seam between two sides of the same colour.
        Add(new ClipPolygonItem(polygon, Antialias: edge.Style == "solid" && edges.Any(e => e.Color != edge.Color)));
        switch (edge.Style)
        {
            case "dashed" or "dotted":
                {
                    Add(new ClipItem(outer));
                    Add(new ClipItem(inner, Exclude: true));
                    DashedSide(side, o, edge);
                    break;
                }

            case "double":
                {
                    RRectD Stripe(float fraction) => outer.Inset(
                        Round(edges[0].Width * fraction),
                        Round(edges[1].Width * fraction),
                        Round(edges[2].Width * fraction),
                        Round(edges[3].Width * fraction));
                    Add(new RingItem(outer, Stripe(1f / 3), edge.Color));
                    Add(new RingItem(Stripe(2f / 3), inner, edge.Color));
                    break;
                }

            case "groove" or "ridge":
                {
                    // Blink splits odd widths by coordinate: the larger half is above or left of the smaller one.
                    RRectD middle = outer.Inset(
                        MathF.Ceiling(edges[0].Width / 2),
                        MathF.Floor(edges[1].Width / 2),
                        MathF.Floor(edges[2].Width / 2),
                        MathF.Ceiling(edges[3].Width / 2));
                    bool groove = edge.Style == "groove";
                    Add(new RingItem(outer, middle, Shade(edge.Color, groove == topLeft)));
                    Add(new RingItem(middle, inner, Shade(edge.Color, groove != topLeft)));
                    break;
                }

            case "inset" or "outset":
                Add(new RingItem(outer, inner, Shade(edge.Color, (edge.Style == "inset") == topLeft)));
                break;

            default:
                Add(new RingItem(outer, inner, edge.Color));
                break;
        }

        Add(new RestoreItem());
    }

    // DrawDashedOrDottedBoxSide and DrawLineWithStyle: a stroke along the middle of the side.
    private void DashedSide(int side, RectD o, Edge edge)
    {
        float width = edge.Width;
        bool horizontal = side is 0 or 2;
        float length = horizontal ? o.Width : o.Height;
        float start = horizontal ? o.X : o.Y, end = start + length;
        float corner = side switch { 0 => o.Y, 1 => o.Right - width, 2 => o.Bottom - width, _ => o.X };
        float middle = corner + MathF.Floor(width / 2);
        (float dash, float gap, bool round) = DashPattern(edge.Style, width, length, closed: false);
        if (round)
        {
            start += width / 2;
            end -= width / 2;
        }
        else if (edge.Style == "dotted" && gap > 0)
        {
            (start, end) = EnforceDotsAtEndpoints(start, end, middle, (int)length, (int)width, horizontal, edge.Color);
        }

        float cross = middle + (width % 2 == 1 ? 0.5f : 0);
        PointD from = horizontal ? new PointD(start, cross) : new PointD(cross, start);
        PointD to = horizontal ? new PointD(end, cross) : new PointD(cross, end);
        Add(new StrokeItem(from, to, null, width, edge.Color, dash, gap, round));
    }

    // Blink draws whole first and last dots of thin dotted lines itself and shortens the dashed line between them.
    private (float Start, float End) EnforceDotsAtEndpoints(float start, float end, float middle, int length, int width, bool horizontal, Rgba color)
    {
        int mod4 = length % 4, mod6 = length % 6;
        bool startDot = false, endDot = false;
        int startGrowth = 0, offset = 0, endGrowth = 0;
        if ((width == 1 && length % 2 == 0) || (width == 3 && mod6 == 0))
        {
            (startDot, startGrowth, offset) = (true, 1, 1);
        }

        if ((width == 2 && mod4 is 0 or 1) || (width == 3 && mod6 is 1 or 2))
        {
            (startDot, offset) = (true, -1);
        }

        endDot = (width == 2 && mod4 == 0) || (width == 3 && mod6 == 1);
        if ((width == 2 && mod4 == 3) || (width == 3 && mod6 is 4 or 5))
        {
            (startDot, offset) = (true, 1);
        }

        if (width == 3 && mod6 == 5)
        {
            endDot = true;
        }
        else if (width == 3 && mod6 == 0)
        {
            (endDot, endGrowth) = (true, 1);
        }

        float edge = middle - MathF.Floor(width / 2f);
        void Dot(float at, float size) => Add(new FillItem(
            new RRectD(horizontal ? new RectD(at, edge, size, width) : new RectD(edge, at, width, size)), color));
        if (startDot)
        {
            Dot(start, width + startGrowth);
            start += (2 * width) + offset;
        }

        if (endDot)
        {
            Dot(end - width - endGrowth, width + endGrowth);
            end -= width + endGrowth + 1;
        }

        return (start, end);
    }

    // BoxBorderPainter::CalculateInsetOutsetColor with Color::Dark and Color::Light.
    private static Rgba Shade(Rgba c, bool darken)
    {
        static float Linear(byte v)
        {
            float s = v / 255f;
            return s <= 0.04045f ? s / 12.92f : MathF.Pow((s + 0.055f) / 1.055f, 2.4f);
        }

        float luminance = (0.2126f * Linear(c.R)) + (0.7152f * Linear(c.G)) + (0.0722f * Linear(c.B));
        if (luminance <= 0.014443844f)
        {
            return darken ? Light(c) : Light(Light(c));
        }

        if (darken)
        {
            return Dark(c);
        }

        return luminance > 0.83077f ? c : Light(c);
    }

    private static Rgba Scale(Rgba c, float multiplier)
    {
        byte Channel(byte v) => (byte)Math.Clamp((int)(multiplier * (v / 255f) * 255.99998f), 0, 255);
        return new Rgba(Channel(c.R), Channel(c.G), Channel(c.B), c.A);
    }

    private static Rgba Dark(Rgba c)
    {
        if (c is { R: 255, G: 255, B: 255, A: 255 })
        {
            return new Rgba(0xAB, 0xAB, 0xAB);
        }

        float v = Math.Max(c.R, Math.Max(c.G, c.B)) / 255f;
        return Scale(c, v == 0 ? 0 : Math.Max(0, (v - 0.33f) / v));
    }

    private static Rgba Light(Rgba c)
    {
        if (c is { R: 0, G: 0, B: 0 })
        {
            return new Rgba(0x54, 0x54, 0x54, c.A);
        }

        float v = Math.Max(c.R, Math.Max(c.G, c.B)) / 255f;
        return Scale(c, Math.Min(1, v + 0.33f) / v);
    }
}
