using System.Collections.Immutable;
using Kweb.Layout;
using Kweb.Style;

namespace Kweb.Paint;

/// <summary>The snapped boxes of one fragment, in device pixels.</summary>
/// <param name="Border">Border box.</param>
/// <param name="Padding">Padding box.</param>
/// <param name="Content">Content box.</param>
/// <param name="Widths">Border widths: top, right, bottom, left.</param>
internal readonly record struct BoxGeometry(RRectD Border, RRectD Padding, RRectD Content, (float Top, float Right, float Bottom, float Left) Widths);

/// <summary>Emits the decorations of boxes: shadows, backgrounds, borders and outlines.</summary>
internal sealed partial class BoxPainter(float scale)
{
    public float DeviceScale => scale;

    public IReadOnlyList<TextHighlight> Highlights { get; init; } = [];


    private readonly ImmutableArray<PaintItem>.Builder _items = ImmutableArray.CreateBuilder<PaintItem>();
    private readonly ImmutableArray<HitRegion>.Builder _hits = ImmutableArray.CreateBuilder<HitRegion>();
    private readonly SortedSet<string> _diagnostics = new(StringComparer.Ordinal);

    public void Add(PaintItem item) => _items.Add(item);

    public void Hit(HitRegion region) => _hits.Add(region);

    public DisplayList ToDisplayList() => new(_items.ToImmutable(), _hits.ToImmutable(), [.. _diagnostics]);

    public BoxGeometry Geometry(Fragment fragment, ComputedStyle style, double x, double y)
    {
        double w = fragment.Rect.Width.ToDouble(), h = fragment.Rect.Height.ToDouble();

        // Blink paints the pixel-snapped border box: each edge is rounded to a device pixel.
        RectD border = Snap(x, y, w, h);
        float top = Width(fragment.Border.Top), right = Width(fragment.Border.Right), bottom = Width(fragment.Border.Bottom), left = Width(fragment.Border.Left);
        RRectD outer = Rounded(style, border, w, h);
        RRectD padding = outer.Inset(top, right, bottom, left);
        RRectD content = padding.Inset(
            Width(fragment.Padding.Top),
            Width(fragment.Padding.Right),
            Width(fragment.Padding.Bottom),
            Width(fragment.Padding.Left));
        return new BoxGeometry(outer, padding, content, (top, right, bottom, left));
    }

    public void Box(ComputedStyle style, BoxGeometry box, bool background)
    {
        ImmutableArray<CssValue> shadows = style.GetValue("box-shadow") is CssKeyword ? [] : Values.Layers(style.GetValue("box-shadow"));
        for (int i = shadows.Length - 1; i >= 0; i--)
        {
            if (shadows[i] is CssShadow { Inset: false } shadow)
            {
                OuterShadow(shadow, style, box);
            }
        }

        if (background)
        {
            Background(style, box, box.Border.Rect, null);
        }

        for (int i = shadows.Length - 1; i >= 0; i--)
        {
            if (shadows[i] is CssShadow { Inset: true } shadow)
            {
                InsetShadow(shadow, style, box);
            }
        }

        Border(style, box);
    }

    private RectD Snap(double x, double y, double width, double height)
    {
        float left = Round(x * scale), top = Round(y * scale);
        return new RectD(left, top, Round((x + width) * scale) - left, Round((y + height) * scale) - top);
    }

    private static float Round(double v) => (float)Math.Floor(v + 0.5);

    // Border widths are whole device pixels; anything non-zero stays at least one pixel (css-values-4 snapping).
    private float Width(LayoutUnit width)
    {
        double v = width.ToDouble() * scale;
        return v <= 0 ? 0 : v < 1 ? 1 : (float)Math.Floor(v);
    }

    private RRectD Rounded(ComputedStyle style, RectD snapped, double width, double height)
    {
        Corner Read(string name)
        {
            if (style.GetValue(name) is not { } value)
            {
                return default;
            }

            ImmutableArray<CssValue> parts = Values.Parts(value);
            float x = (float)Values.Length(parts[0], width) * scale;
            float y = (float)Values.Length(parts[parts.Length > 1 ? 1 : 0], height) * scale;
            return x > 0 && y > 0 ? new Corner(x, y) : default;
        }

        Corner tl = Read("border-top-left-radius"), tr = Read("border-top-right-radius");
        Corner br = Read("border-bottom-right-radius"), bl = Read("border-bottom-left-radius");

        // css-backgrounds-3 §5.5: scale all radii down when adjacent curves would overlap.
        float factor = 1;
        void Limit(float length, float sum)
        {
            if (sum > length && sum > 0)
            {
                factor = Math.Min(factor, length / sum);
            }
        }

        Limit(snapped.Width, tl.X + tr.X);
        Limit(snapped.Width, bl.X + br.X);
        Limit(snapped.Height, tl.Y + bl.Y);
        Limit(snapped.Height, tr.Y + br.Y);
        Corner Scaled(Corner c) => new(c.X * factor, c.Y * factor);
        return new RRectD(snapped, Scaled(tl), Scaled(tr), Scaled(br), Scaled(bl));
    }

    private (float X, float Y, float Blur, float Spread) ShadowLengths(CssShadow shadow) => (
        (float)Values.Length(shadow.X, 0) * scale,
        (float)Values.Length(shadow.Y, 0) * scale,
        (float)Values.Length(shadow.Blur, 0) * scale,
        (float)Values.Length(shadow.Spread, 0) * scale);

    private void OuterShadow(CssShadow shadow, ComputedStyle style, BoxGeometry box)
    {
        Rgba color = Values.Color(shadow.Color, style);
        (float x, float y, float blur, float spread) = ShadowLengths(shadow);
        RRectD shape = box.Border.Outset(spread).Offset(x, y);
        if (color.A == 0 || shape.Rect.IsEmpty)
        {
            return;
        }

        // css-backgrounds-3 §7.1: clipped inside the border box; the blur radius is twice the standard deviation.
        Add(new SaveItem());
        Add(new ClipItem(box.Border, Exclude: true));
        Add(new ShadowItem(shape, color, blur / 2, Inset: false));
        Add(new RestoreItem());
    }

    private void InsetShadow(CssShadow shadow, ComputedStyle style, BoxGeometry box)
    {
        Rgba color = Values.Color(shadow.Color, style);
        (float x, float y, float blur, float spread) = ShadowLengths(shadow);
        if (color.A == 0 || box.Padding.Rect.IsEmpty)
        {
            return;
        }

        Add(new SaveItem());
        Add(new ClipItem(box.Padding));
        Add(new ShadowItem(box.Padding.Outset(-spread).Offset(x, y), color, blur / 2, Inset: true));
        Add(new RestoreItem());
    }
}
