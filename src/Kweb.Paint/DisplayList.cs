using System.Collections.Immutable;
using Kweb.Dom;

namespace Kweb.Paint;

/// <summary>An 8-bit sRGB colour, not premultiplied.</summary>
/// <param name="R">Red.</param>
/// <param name="G">Green.</param>
/// <param name="B">Blue.</param>
/// <param name="A">Alpha.</param>
public readonly record struct Rgba(byte R, byte G, byte B, byte A = 255);

/// <summary>A point in device pixels.</summary>
/// <param name="X">X.</param>
/// <param name="Y">Y.</param>
public readonly record struct PointD(float X, float Y);

/// <summary>A rectangle in device pixels.</summary>
/// <param name="X">Left.</param>
/// <param name="Y">Top.</param>
/// <param name="Width">Width.</param>
/// <param name="Height">Height.</param>
public readonly record struct RectD(float X, float Y, float Width, float Height)
{
    /// <summary>Right edge.</summary>
    public float Right => X + Width;

    /// <summary>Bottom edge.</summary>
    public float Bottom => Y + Height;

    /// <summary>Whether the rectangle has no area.</summary>
    public bool IsEmpty => Width <= 0 || Height <= 0;

    /// <summary>Shrinks by per-side amounts (negative grows); never produces a negative size.</summary>
    /// <param name="top">Top.</param>
    /// <param name="right">Right.</param>
    /// <param name="bottom">Bottom.</param>
    /// <param name="left">Left.</param>
    /// <returns>The new rectangle.</returns>
    public RectD Inset(float top, float right, float bottom, float left) =>
        new(X + left, Y + top, Math.Max(0, Width - left - right), Math.Max(0, Height - top - bottom));

    /// <summary>Shrinks all sides.</summary>
    /// <param name="amount">Amount.</param>
    /// <returns>The new rectangle.</returns>
    public RectD Inset(float amount) => Inset(amount, amount, amount, amount);
}

/// <summary>Elliptical radius of one corner.</summary>
/// <param name="X">Horizontal radius.</param>
/// <param name="Y">Vertical radius.</param>
public readonly record struct Corner(float X, float Y);

/// <summary>A rounded rectangle (css-backgrounds-3 border-radius).</summary>
/// <param name="Rect">Bounds.</param>
/// <param name="TopLeft">Top left corner.</param>
/// <param name="TopRight">Top right corner.</param>
/// <param name="BottomRight">Bottom right corner.</param>
/// <param name="BottomLeft">Bottom left corner.</param>
public readonly record struct RRectD(RectD Rect, Corner TopLeft = default, Corner TopRight = default, Corner BottomRight = default, Corner BottomLeft = default)
{
    /// <summary>Whether any corner is curved.</summary>
    public bool IsRounded => Curved(TopLeft) || Curved(TopRight) || Curved(BottomRight) || Curved(BottomLeft);

    /// <summary>The inner edge after removing per-side widths: radii shrink by the adjacent widths.</summary>
    /// <param name="top">Top width.</param>
    /// <param name="right">Right width.</param>
    /// <param name="bottom">Bottom width.</param>
    /// <param name="left">Left width.</param>
    /// <returns>The inner shape.</returns>
    public RRectD Inset(float top, float right, float bottom, float left) => new(
        Rect.Inset(top, right, bottom, left),
        Shrink(TopLeft, left, top),
        Shrink(TopRight, right, top),
        Shrink(BottomRight, right, bottom),
        Shrink(BottomLeft, left, bottom));

    /// <summary>Grows for a shadow spread or outline (css-backgrounds-3 §7.1.1 corner adjustment).</summary>
    /// <param name="amount">Outset; negative shrinks.</param>
    /// <returns>The new shape.</returns>
    public RRectD Outset(float amount) => new(
        Rect.Inset(-amount),
        Grow(TopLeft, amount),
        Grow(TopRight, amount),
        Grow(BottomRight, amount),
        Grow(BottomLeft, amount));

    /// <summary>Moves the shape.</summary>
    /// <param name="dx">X offset.</param>
    /// <param name="dy">Y offset.</param>
    /// <returns>The moved shape.</returns>
    public RRectD Offset(float dx, float dy) => this with { Rect = Rect with { X = Rect.X + dx, Y = Rect.Y + dy } };

    /// <summary>Whether a point is inside the shape.</summary>
    /// <param name="x">X.</param>
    /// <param name="y">Y.</param>
    /// <returns>True when inside.</returns>
    public bool Contains(float x, float y)
    {
        RectD r = Rect;
        if (x < r.X || x >= r.Right || y < r.Y || y >= r.Bottom)
        {
            return false;
        }

        return InCorner(TopLeft, r.X + TopLeft.X - x, r.Y + TopLeft.Y - y)
            && InCorner(TopRight, x - (r.Right - TopRight.X), r.Y + TopRight.Y - y)
            && InCorner(BottomRight, x - (r.Right - BottomRight.X), y - (r.Bottom - BottomRight.Y))
            && InCorner(BottomLeft, r.X + BottomLeft.X - x, y - (r.Bottom - BottomLeft.Y));
    }

    private static bool InCorner(Corner c, float dx, float dy) =>
        !Curved(c) || dx <= 0 || dy <= 0 || (dx * dx / (c.X * c.X)) + (dy * dy / (c.Y * c.Y)) <= 1;

    private static bool Curved(Corner c) => c.X > 0 && c.Y > 0;

    private static Corner Shrink(Corner c, float x, float y)
    {
        float rx = Math.Max(0, c.X - x), ry = Math.Max(0, c.Y - y);
        return rx > 0 && ry > 0 ? new Corner(rx, ry) : default;
    }

    private static Corner Grow(Corner c, float amount)
    {
        if (!Curved(c))
        {
            return default;
        }

        static float One(float r, float s)
        {
            if (s <= 0 || r >= s)
            {
                return Math.Max(0, r + s);
            }

            float ratio = (r / s) - 1;
            return r + (s * (1 + (ratio * ratio * ratio)));
        }

        return new Corner(One(c.X, amount), One(c.Y, amount));
    }
}

/// <summary>Geometry of a gradient.</summary>
public enum GradientKind
{
    /// <summary>Linear.</summary>
    Linear,

    /// <summary>Radial.</summary>
    Radial,

    /// <summary>Conic.</summary>
    Conic,
}

/// <summary>A resolved colour stop.</summary>
/// <param name="Offset">Position within the gradient, 0..1.</param>
/// <param name="Color">Colour.</param>
public readonly record struct GradientStop(float Offset, Rgba Color);

/// <summary>A resolved gradient, relative to its image tile.</summary>
/// <param name="Kind">Geometry.</param>
/// <param name="Start">Linear: start point. Radial and conic: centre.</param>
/// <param name="End">Linear: end point. Radial: horizontal and vertical radius of the last stop. Conic: X is the "from" angle.</param>
/// <param name="StartValue">Radial: inner radius fraction. Conic: start angle in CSS degrees.</param>
/// <param name="EndValue">Conic: end angle in CSS degrees.</param>
/// <param name="Repeating">Whether the stop range repeats.</param>
/// <param name="Stops">Stops.</param>
public sealed record Gradient(GradientKind Kind, PointD Start, PointD End, float StartValue, float EndValue, bool Repeating, ImmutableArray<GradientStop> Stops);

/// <summary>One drawing command. Coordinates are device pixels.</summary>
public abstract record PaintItem;

/// <summary>Saves the canvas state.</summary>
public sealed record SaveItem : PaintItem;

/// <summary>Restores the state saved by the matching save or layer.</summary>
public sealed record RestoreItem : PaintItem;

/// <summary>Starts a group composited with one alpha (CSS opacity).</summary>
/// <param name="Opacity">Alpha, 0..1.</param>
public sealed record OpacityItem(float Opacity) : PaintItem;

/// <summary>Intersects the clip with a shape, or removes the shape from it.</summary>
/// <param name="Shape">Shape.</param>
/// <param name="Exclude">Remove instead of intersect.</param>
public sealed record ClipItem(RRectD Shape, bool Exclude = false) : PaintItem;

/// <summary>Intersects the clip with a polygon.</summary>
/// <param name="Points">Corners.</param>
/// <param name="Antialias">Whether the edges are anti-aliased.</param>
public sealed record ClipPolygonItem(ImmutableArray<PointD> Points, bool Antialias) : PaintItem;

/// <summary>Fills a shape.</summary>
/// <param name="Shape">Shape.</param>
/// <param name="Color">Colour.</param>
public sealed record FillItem(RRectD Shape, Rgba Color) : PaintItem;

/// <summary>Fills the ring between two shapes.</summary>
/// <param name="Outer">Outer edge.</param>
/// <param name="Inner">Inner edge.</param>
/// <param name="Color">Colour.</param>
public sealed record RingItem(RRectD Outer, RRectD Inner, Rgba Color) : PaintItem;

/// <summary>Fills a polygon, anti-aliased.</summary>
/// <param name="Points">Corners.</param>
/// <param name="Color">Colour.</param>
public sealed record PolygonItem(ImmutableArray<PointD> Points, Rgba Color) : PaintItem;

/// <summary>Strokes a line or a closed shape with a dash pattern.</summary>
/// <param name="From">Line start (ignored for shapes).</param>
/// <param name="To">Line end (ignored for shapes).</param>
/// <param name="Shape">Closed centre line, or null for a line.</param>
/// <param name="Width">Stroke width.</param>
/// <param name="Color">Colour.</param>
/// <param name="Dash">Dash length; 0 with round caps makes dots.</param>
/// <param name="Gap">Gap length; 0 means solid.</param>
/// <param name="RoundCap">Round line caps.</param>
public sealed record StrokeItem(PointD From, PointD To, RRectD? Shape, float Width, Rgba Color, float Dash, float Gap, bool RoundCap) : PaintItem;

/// <summary>Fills a blurred shape (outer box-shadow), or everything around a blurred hole (inset).</summary>
/// <param name="Shape">The shadow shape, or the hole of an inset shadow.</param>
/// <param name="Color">Colour.</param>
/// <param name="Sigma">Gaussian standard deviation: half the blur radius.</param>
/// <param name="Inset">Paint outside the shape.</param>
public sealed record ShadowItem(RRectD Shape, Rgba Color, float Sigma, bool Inset) : PaintItem;

/// <summary>Draws a gradient image: one tile, or with a period, tiles repeated over the current clip.</summary>
/// <param name="Tile">The image rectangle; the gradient is relative to it.</param>
/// <param name="Gradient">Gradient.</param>
/// <param name="Period">Distance between tile origins when the image repeats with fractional geometry.</param>
public sealed record GradientItem(RectD Tile, Gradient Gradient, PointD? Period = null) : PaintItem;

/// <summary>A box that can receive pointer events.</summary>
/// <param name="Element">Element.</param>
/// <param name="Shape">Border box.</param>
/// <param name="Clips">Ancestor clips.</param>
public sealed record HitRegion(Element Element, RRectD Shape, ImmutableArray<RRectD> Clips);

/// <summary>Drawing commands in painting order, plus hit-test data.</summary>
/// <param name="Items">Commands.</param>
/// <param name="HitRegions">Hit regions, bottom first.</param>
/// <param name="Diagnostics">Painting features that were met but are not implemented.</param>
public sealed record DisplayList(ImmutableArray<PaintItem> Items, ImmutableArray<HitRegion> HitRegions, ImmutableArray<string> Diagnostics)
{
    /// <summary>The topmost element at a point in device pixels.</summary>
    /// <param name="x">X.</param>
    /// <param name="y">Y.</param>
    /// <returns>The element, or null.</returns>
    public Element? HitTest(float x, float y)
    {
        for (int i = HitRegions.Length - 1; i >= 0; i--)
        {
            HitRegion region = HitRegions[i];
            if (region.Shape.Contains(x, y) && region.Clips.All(c => c.Contains(x, y)))
            {
                return region.Element;
            }
        }

        return null;
    }
}
