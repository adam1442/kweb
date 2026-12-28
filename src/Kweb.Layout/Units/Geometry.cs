namespace Kweb.Layout;

/// <summary>A point.</summary>
/// <param name="X">Horizontal position.</param>
/// <param name="Y">Vertical position.</param>
public readonly record struct LayoutPoint(LayoutUnit X, LayoutUnit Y);

/// <summary>A size.</summary>
/// <param name="Width">Width.</param>
/// <param name="Height">Height.</param>
public readonly record struct LayoutSize(LayoutUnit Width, LayoutUnit Height);

/// <summary>A rectangle.</summary>
/// <param name="X">Left.</param>
/// <param name="Y">Top.</param>
/// <param name="Width">Width.</param>
/// <param name="Height">Height.</param>
public readonly record struct LayoutRect(LayoutUnit X, LayoutUnit Y, LayoutUnit Width, LayoutUnit Height)
{
    /// <summary>Right edge.</summary>
    public LayoutUnit Right => X + Width;

    /// <summary>Bottom edge.</summary>
    public LayoutUnit Bottom => Y + Height;

    /// <summary>The smallest rectangle containing both (empty rectangles still contribute their edges).</summary>
    /// <param name="other">The other rectangle.</param>
    /// <returns>The union.</returns>
    public LayoutRect Union(LayoutRect other)
    {
        LayoutUnit x = LayoutUnit.Min(X, other.X), y = LayoutUnit.Min(Y, other.Y);
        return new(x, y, LayoutUnit.Max(Right, other.Right) - x, LayoutUnit.Max(Bottom, other.Bottom) - y);
    }

    /// <summary>The rectangle moved by an offset.</summary>
    /// <param name="dx">Horizontal offset.</param>
    /// <param name="dy">Vertical offset.</param>
    /// <returns>The moved rectangle.</returns>
    public LayoutRect Translate(LayoutUnit dx, LayoutUnit dy) => new(X + dx, Y + dy, Width, Height);
}

/// <summary>Widths of the four sides of a margin, border or padding.</summary>
/// <param name="Top">Top.</param>
/// <param name="Right">Right.</param>
/// <param name="Bottom">Bottom.</param>
/// <param name="Left">Left.</param>
public readonly record struct BoxStrut(LayoutUnit Top, LayoutUnit Right, LayoutUnit Bottom, LayoutUnit Left)
{
    /// <summary>Left plus right.</summary>
    public LayoutUnit Horizontal => Left + Right;

    /// <summary>Top plus bottom.</summary>
    public LayoutUnit Vertical => Top + Bottom;

    /// <summary>Side by side sum.</summary>
    public static BoxStrut operator +(BoxStrut a, BoxStrut b) => new(a.Top + b.Top, a.Right + b.Right, a.Bottom + b.Bottom, a.Left + b.Left);

    /// <summary>Named form of the addition operator.</summary>
    /// <param name="left">First.</param>
    /// <param name="right">Second.</param>
    /// <returns>The sum.</returns>
    public static BoxStrut Add(BoxStrut left, BoxStrut right) => left + right;
}
