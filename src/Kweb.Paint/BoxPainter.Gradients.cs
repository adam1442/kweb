using System.Collections.Immutable;
using Kweb.Style;

namespace Kweb.Paint;

// Gradient geometry and colour stop fix-up (css-images-4 §3).
internal sealed partial class BoxPainter
{
    private Gradient? Resolve(CssGradient source, ComputedStyle style, float width, float height)
    {
        string name = source.Function;
        bool repeating = name.StartsWith("repeating-", StringComparison.Ordinal);
        GradientKind kind = name.Contains("linear", StringComparison.Ordinal) ? GradientKind.Linear
            : name.Contains("radial", StringComparison.Ordinal) ? GradientKind.Radial : GradientKind.Conic;

        ImmutableArray<CssGradientStop> stops = source.Stops;
        List<CssValue> config = source.Configuration is null ? [] : [.. Values.Parts(source.Configuration)];
        if (stops.Length > 0 && stops[0].Color is null)
        {
            // "radial-gradient(50px 80px, …)" has no keyword, so the parser keeps the sizes in front of the stops.
            config = [.. stops[0].Positions];
            stops = stops.RemoveAt(0);
        }

        if (config.Any(v => Values.Word(v) == "in"))
        {
            _diagnostics.Add("gradient:color-interpolation-method");
        }

        if (kind == GradientKind.Linear)
        {
            return Linear(config, stops, style, width, height, repeating);
        }

        var centre = new PointD(width / 2, height / 2);
        int at = config.FindIndex(v => Values.Word(v) == "at");
        if (at >= 0)
        {
            ImmutableArray<CssValue> position = [.. config.Skip(at + 1)];
            CssValue list = position.Length == 1 ? position[0] : new CssList(position, CssSeparator.Space);
            centre = new PointD(Position(list, true, width), Position(list, false, height));
            config = [.. config.Take(at)];
        }

        if (kind == GradientKind.Conic)
        {
            int from = config.FindIndex(v => Values.Word(v) == "from");
            float start = from >= 0 && config[from + 1] is CssAngle angle ? (float)angle.Value : 0;
            List<(float At, Rgba? Color)> turns = Stops(stops, style, p => p is CssAngle a ? (float)(a.Value / 360) : p is CssPercentage c ? (float)(c.Value / 100) : 0);
            (float first, float last, ImmutableArray<GradientStop> normalised) = Normalise(turns, repeating, 0, 1);
            return new Gradient(kind, centre, default, start + (first * 360), start + (last * 360), repeating, normalised);
        }

        (float rx, float ry) = Radii(config, centre, width, height);
        rx = Math.Max(rx, 0.01f);
        ry = Math.Max(ry, 0.01f);
        List<(float At, Rgba? Color)> along = Stops(stops, style, p => (float)(Values.Length(p, rx / scale) * scale / rx));
        (float inner, float outer, ImmutableArray<GradientStop> result) = Normalise(along, repeating, 0, float.MaxValue);
        return new Gradient(kind, centre, new PointD(rx * outer, ry * outer), outer > 0 ? inner / outer : 0, 1, repeating, result);
    }

    private Gradient Linear(List<CssValue> config, ImmutableArray<CssGradientStop> stops, ComputedStyle style, float width, float height, bool repeating)
    {
        double angle = 180;
        if (config.Count > 0 && config[0] is CssAngle a)
        {
            angle = a.Value;
        }
        else if (config.Any(v => Values.Word(v) == "to"))
        {
            string words = string.Join(' ', config.Select(Values.Word));
            int sx = words.Contains("left", StringComparison.Ordinal) ? -1 : words.Contains("right", StringComparison.Ordinal) ? 1 : 0;
            int sy = words.Contains("top", StringComparison.Ordinal) ? -1 : words.Contains("bottom", StringComparison.Ordinal) ? 1 : 0;

            // "Magic corners": the 50% line goes through the two other corners.
            angle = sx != 0 && sy != 0 ? Math.Atan2(sx * height, -sy * width) * 180 / Math.PI : Math.Atan2(sx, -sy) * 180 / Math.PI;
        }

        double radians = angle * Math.PI / 180;
        float dx = (float)Math.Sin(radians), dy = (float)-Math.Cos(radians);
        float length = Math.Abs(width * dx) + Math.Abs(height * dy);
        List<(float At, Rgba? Color)> list = Stops(stops, style, p => length > 0 ? (float)(Values.Length(p, length / scale) * scale / length) : 0);
        (float first, float last, ImmutableArray<GradientStop> normalised) = Normalise(list, repeating, float.MinValue, float.MaxValue);
        PointD At(float t) => new((width / 2) + (dx * length * (t - 0.5f)), (height / 2) + (dy * length * (t - 0.5f)));
        return new Gradient(GradientKind.Linear, At(first), At(last), 0, 1, repeating, normalised);
    }

    private (float X, float Y) Radii(List<CssValue> config, PointD centre, float width, float height)
    {
        bool circle = false;
        string extent = "farthest-corner";
        var lengths = new List<CssValue>();
        foreach (CssValue value in config)
        {
            string word = Values.Word(value);
            if (word == "circle")
            {
                circle = true;
            }
            else if (word.StartsWith("closest", StringComparison.Ordinal) || word.StartsWith("farthest", StringComparison.Ordinal))
            {
                extent = word;
            }
            else if (word != "ellipse")
            {
                lengths.Add(value);
            }
        }

        if (lengths.Count == 1)
        {
            float r = (float)Values.Length(lengths[0], 0) * scale;
            return (r, r);
        }

        if (lengths.Count >= 2)
        {
            return ((float)Values.Length(lengths[0], width / scale) * scale, (float)Values.Length(lengths[1], height / scale) * scale);
        }

        bool closest = extent.StartsWith("closest", StringComparison.Ordinal);
        float left = Math.Abs(centre.X), right = Math.Abs(width - centre.X), top = Math.Abs(centre.Y), bottom = Math.Abs(height - centre.Y);
        float sideX = closest ? Math.Min(left, right) : Math.Max(left, right);
        float sideY = closest ? Math.Min(top, bottom) : Math.Max(top, bottom);
        bool corner = extent.EndsWith("corner", StringComparison.Ordinal);
        if (circle)
        {
            float r = corner ? MathF.Sqrt((sideX * sideX) + (sideY * sideY)) : closest ? Math.Min(sideX, sideY) : Math.Max(sideX, sideY);
            return (r, r);
        }

        // An ellipse through the corner keeps the aspect ratio of the side variant.
        return corner ? (sideX * MathF.Sqrt(2), sideY * MathF.Sqrt(2)) : (sideX, sideY);
    }

    // Stop positions fix-up; hints are expanded into intermediate stops.
    private static List<(float At, Rgba? Color)> Stops(ImmutableArray<CssGradientStop> stops, ComputedStyle style, Func<CssValue, float> position)
    {
        var list = new List<(float At, Rgba? Color)>();
        foreach (CssGradientStop stop in stops)
        {
            Rgba? color = stop.Color is null ? null : Values.Color(stop.Color, style);
            if (stop.Positions.IsEmpty)
            {
                list.Add((float.NaN, color));
            }

            foreach (CssValue p in stop.Positions)
            {
                list.Add((position(p), color));
            }
        }

        if (list.Count == 0)
        {
            return list;
        }

        if (float.IsNaN(list[0].At))
        {
            list[0] = (0, list[0].Color);
        }

        if (float.IsNaN(list[^1].At))
        {
            list[^1] = (1, list[^1].Color);
        }

        float largest = list[0].At;
        for (int i = 1; i < list.Count; i++)
        {
            if (!float.IsNaN(list[i].At))
            {
                largest = Math.Max(largest, list[i].At);
                list[i] = (largest, list[i].Color);
            }
        }

        for (int i = 1; i < list.Count; i++)
        {
            if (float.IsNaN(list[i].At))
            {
                int end = i;
                while (float.IsNaN(list[end].At))
                {
                    end++;
                }

                float from = list[i - 1].At, step = (list[end].At - from) / (end - i + 1);
                for (int k = i; k < end; k++)
                {
                    list[k] = (from + (step * (k - i + 1)), list[k].Color);
                }
            }
        }

        return list;
    }

    private static Rgba Mix(Rgba a, Rgba b, float t)
    {
        // Interpolation in premultiplied sRGB.
        float alpha = a.A + ((b.A - a.A) * t);
        byte Channel(byte x, byte y) => alpha <= 0 ? (byte)0 : (byte)Math.Clamp(MathF.Round(((x * a.A) + (((y * b.A) - (x * a.A)) * t)) / alpha), 0, 255);
        return new Rgba(Channel(a.R, b.R), Channel(a.G, b.G), Channel(a.B, b.B), (byte)Math.Clamp(MathF.Round(alpha), 0, 255));
    }

    private static Rgba Sample(List<(float At, Rgba Color)> stops, float at)
    {
        if (at <= stops[0].At)
        {
            return stops[0].Color;
        }

        for (int i = 1; i < stops.Count; i++)
        {
            if (at <= stops[i].At)
            {
                float span = stops[i].At - stops[i - 1].At;
                return span <= 0 ? stops[i].Color : Mix(stops[i - 1].Color, stops[i].Color, (at - stops[i - 1].At) / span);
            }
        }

        return stops[^1].Color;
    }

    // Maps the stop range onto 0..1 and returns the range in the original units.
    private static (float First, float Last, ImmutableArray<GradientStop> Stops) Normalise(
        List<(float At, Rgba? Color)> input, bool repeating, float minimum, float maximum)
    {
        const int Samples = 32;
        var colors = new List<(float At, Rgba Color)>();
        for (int i = 0; i < input.Count; i++)
        {
            (float at, Rgba? color) = input[i];
            if (color is { } c)
            {
                if (colors.Count > 0 && input[i - 1].Color is not null && colors[^1].Color.A != c.A)
                {
                    (float from, Rgba start) = colors[^1];
                    for (int k = 1; k < Samples; k++)
                    {
                        float t = (float)k / Samples;
                        colors.Add((from + ((at - from) * t), Mix(start, c, t)));
                    }
                }

                colors.Add((at, c));
            }
            else if (colors.Count > 0 && i + 1 < input.Count && input[i + 1] is { Color: { } next } following)
            {
                (float from, Rgba start) = colors[^1];
                float hint = following.At > from ? Math.Clamp((at - from) / (following.At - from), 0.0001f, 0.9999f) : 0.5f;
                for (int k = 1; k < Samples; k++)
                {
                    float t = (float)k / Samples;
                    colors.Add((from + ((following.At - from) * t), Mix(start, next, MathF.Pow(t, MathF.Log(0.5f) / MathF.Log(hint)))));
                }
            }
        }

        if (colors.Count == 0)
        {
            return (0, 1, [new(0, default), new(1, default)]);
        }

        float first = colors[0].At, last = colors[^1].At;
        if (!repeating)
        {
            // Clamping outside the range gives the same picture, so widen to at least the box.
            first = Math.Min(first, 0);
            last = Math.Max(last, 1);
            colors.Insert(0, (first, colors[0].Color));
            colors.Add((last, colors[^1].Color));
        }

        // Radial and conic geometry cannot start before zero or end after a full turn.
        float low = Math.Max(first, minimum), high = Math.Min(last, maximum);
        if (!repeating && (low > first || high < last))
        {
            List<(float At, Rgba Color)> cut = [(low, Sample(colors, low)), .. colors.Where(s => s.At > low && s.At < high), (high, Sample(colors, high))];
            colors = cut;
            first = low;
            last = high;
        }

        if (last - first <= 0.0001f)
        {
            // A zero-length repeating range paints the average; the last colour is a close stand-in.
            Rgba c = colors[^1].Color;
            return (0, 1, [new(0, c), new(1, c)]);
        }

        if (repeating && first < minimum)
        {
            float shift = MathF.Ceiling((minimum - first) / (last - first)) * (last - first);
            colors = [.. colors.Select(s => (s.At + shift, s.Color))];
            first += shift;
            last += shift;
        }

        return (first, last, [.. colors.Select(s => new GradientStop((s.At - first) / (last - first), s.Color))]);
    }
}
