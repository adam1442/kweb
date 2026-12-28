using System.Collections.Immutable;
using Kweb.Style;

namespace Kweb.Paint;

// Background colour and gradient layers (css-backgrounds-3 and css-images-4).
internal sealed partial class BoxPainter
{
    private const int MaxTiles = 4096;

    public static bool HasBackground(ComputedStyle style) =>
        style.GetValue("background-color") is CssColorValue { Color.Alpha: > 0 } or CssColorKeyword
        || Values.Layers(style.GetValue("background-image")).Any(v => v is CssImage);

    public void CanvasBackground(ComputedStyle style, BoxGeometry rootBox, RectD canvas) => Background(style, rootBox, canvas, new RRectD(canvas));

    private void Background(ComputedStyle style, BoxGeometry box, RectD area, RRectD? canvas)
    {
        ImmutableArray<CssValue> images = Values.Layers(style.GetValue("background-image"));
        ImmutableArray<CssValue> clips = Values.Layers(style.GetValue("background-clip"));

        static CssValue? Cycle(ImmutableArray<CssValue> values, int i) => values.IsEmpty ? null : values[i % values.Length];

        RRectD Area(CssValue? name, RRectD fallback) => name is null ? fallback : Values.Word(name) switch
        {
            "padding-box" => box.Padding,
            "content-box" => box.Content,
            "border-box" => box.Border,
            _ => fallback,
        };

        int count = Math.Max(1, images.Length);
        Rgba color = Values.Color(style, "background-color");
        RRectD colorArea = canvas ?? Area(Cycle(clips, count - 1), box.Border);
        if (color.A > 0 && !colorArea.Rect.IsEmpty)
        {
            Add(new FillItem(colorArea, color));
        }

        ImmutableArray<CssValue> origins = Values.Layers(style.GetValue("background-origin"));
        ImmutableArray<CssValue> positions = Values.Layers(style.GetValue("background-position"));
        ImmutableArray<CssValue> sizes = Values.Layers(style.GetValue("background-size"));
        ImmutableArray<CssValue> repeats = Values.Layers(style.GetValue("background-repeat"));
        for (int i = images.Length - 1; i >= 0; i--)
        {
            if (images[i] is not CssGradient gradient)
            {
                if (images[i] is CssUrl)
                {
                    _diagnostics.Add("background-image:url");
                }

                continue;
            }

            RRectD clip = canvas ?? Area(Cycle(clips, i), box.Border);
            RectD origin = Area(Cycle(origins, i), box.Padding).Rect;
            if (clip.Rect.IsEmpty || origin.IsEmpty)
            {
                continue;
            }

            Layer(gradient, style, clip, origin, Cycle(positions, i), Cycle(sizes, i), Cycle(repeats, i));
        }
    }

    private void Layer(CssGradient gradient, ComputedStyle style, RRectD clip, RectD origin, CssValue? position, CssValue? size, CssValue? repeat)
    {
        // Gradients have no natural size: auto, cover and contain all give the positioning area.
        float width = origin.Width, height = origin.Height;
        if (size is not null && Values.Word(size) is not ("auto" or "cover" or "contain"))
        {
            ImmutableArray<CssValue> parts = Values.Parts(size);
            width = Values.Word(parts[0]) == "auto" ? origin.Width : (float)Values.Length(parts[0], origin.Width / scale) * scale;
            height = parts.Length < 2 || Values.Word(parts[1]) == "auto" ? origin.Height : (float)Values.Length(parts[1], origin.Height / scale) * scale;
        }

        (string x, string y) = Repeat(repeat);
        (float tileW, float stepX, float startX, int countX) = Axis(x, width, origin.X, origin.Width, clip.Rect.X, clip.Rect.Width, position, horizontal: true);
        (float tileH, float stepY, float startY, int countY) = Axis(y, height, origin.Y, origin.Height, clip.Rect.Y, clip.Rect.Height, position, horizontal: false);
        if (tileW <= 0 || tileH <= 0)
        {
            return;
        }

        if ((long)countX * countY > MaxTiles)
        {
            _diagnostics.Add("background:too-many-tiles");
            return;
        }

        Gradient? resolved = Resolve(gradient, style, tileW, tileH);
        if (resolved is null)
        {
            return;
        }

        Add(new SaveItem());
        Add(new ClipItem(clip));
        for (int row = 0; row < countY; row++)
        {
            for (int column = 0; column < countX; column++)
            {
                Add(new GradientItem(new RectD(startX + (column * stepX), startY + (row * stepY), tileW, tileH), resolved));
            }
        }

        Add(new RestoreItem());
    }

    private static (string X, string Y) Repeat(CssValue? repeat)
    {
        if (repeat is null)
        {
            return ("repeat", "repeat");
        }

        ImmutableArray<CssValue> parts = Values.Parts(repeat);
        string first = Values.Word(parts[0]);
        return first switch
        {
            "repeat-x" => ("repeat", "no-repeat"),
            "repeat-y" => ("no-repeat", "repeat"),
            _ => (first, parts.Length > 1 ? Values.Word(parts[1]) : first),
        };
    }

    private (float Size, float Step, float Start, int Count) Axis(
        string repeat, float size, float origin, float originSize, float clip, float clipSize, CssValue? position, bool horizontal)
    {
        if (size <= 0)
        {
            return (0, 0, 0, 0);
        }

        if (repeat == "round")
        {
            size = originSize / Math.Max(1, MathF.Round(originSize / size));
        }

        float offset = Position(position, horizontal, originSize - size);
        float step = size;
        if (repeat == "space")
        {
            int fit = (int)MathF.Floor(originSize / size);
            if (fit < 2)
            {
                return (size, size, origin + offset, 1);
            }

            step = size + ((originSize - (fit * size)) / (fit - 1));
            offset = 0;
        }

        float start = origin + offset;
        if (repeat == "no-repeat")
        {
            return (size, step, start, 1);
        }

        start -= MathF.Ceiling((start - clip) / step) * step;
        int count = (int)Math.Min(MaxTiles + 1, MathF.Ceiling((clip + clipSize - start) / step));
        return (size, step, start, Math.Max(0, count));
    }

    // background-position with one to four components; "free" is the positioning area minus the image.
    private float Position(CssValue? position, bool horizontal, float free)
    {
        if (position is null)
        {
            return 0;
        }

        ImmutableArray<CssValue> parts = Values.Parts(position);
        string near = horizontal ? "left" : "top", far = horizontal ? "right" : "bottom";
        float Offset(CssValue v) => (float)Values.Length(v, free / scale) * scale;

        for (int i = 0; i < parts.Length; i++)
        {
            string word = Values.Word(parts[i]);
            if (word == near || word == far)
            {
                bool paired = parts.Length > 2 && i + 1 < parts.Length && parts[i + 1] is not (CssKeyword or CssIdent);
                float offset = paired ? Offset(parts[i + 1]) : 0;
                return word == near ? offset : free - offset;
            }
        }

        if (parts.Length > 2)
        {
            return free / 2;
        }

        if (parts.Length == 1)
        {
            string word = Values.Word(parts[0]);
            return word is "center" or "top" or "bottom" or "left" or "right" || !horizontal ? free / 2 : Offset(parts[0]);
        }

        // Two values: keywords of the other axis swap the order ("top left").
        bool swapped = Values.Word(parts[0]) is "top" or "bottom" || Values.Word(parts[1]) is "left" or "right";
        CssValue mine = parts[horizontal != swapped ? 0 : 1];
        return Values.Word(mine) == "center" ? free / 2 : Offset(mine);
    }
}
