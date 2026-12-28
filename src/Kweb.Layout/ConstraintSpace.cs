namespace Kweb.Layout;

/// <summary>The inputs a parent gives a child box.</summary>
/// <param name="ContainingWidth">Content width of the containing block (percentage basis of widths, margins and paddings).</param>
/// <param name="ContainingHeight">Definite content height of the containing block, or null when indefinite.</param>
public readonly record struct ConstraintSpace(LayoutUnit ContainingWidth, LayoutUnit? ContainingHeight)
{
    /// <summary>The collapsed margin above the box being laid out.</summary>
    internal LayoutUnit MarginAbove { get; init; }

    /// <summary>A border-box height decided by the parent (a stretched or flexed flex item); it counts as definite.</summary>
    internal LayoutUnit? ForcedHeight { get; init; }

    /// <summary>A border-box width decided by the parent; only replaced boxes read it, other boxes get the width as an argument.</summary>
    internal LayoutUnit? ForcedWidth { get; init; }
}

/// <summary>A positive and a negative margin that collapse together (CSS 2.1 8.3.1).</summary>
/// <param name="Positive">Largest positive margin.</param>
/// <param name="Negative">Most negative margin.</param>
public readonly record struct MarginStrut(LayoutUnit Positive, LayoutUnit Negative)
{
    /// <summary>The collapsed margin.</summary>
    public LayoutUnit Sum => Positive + Negative;

    /// <summary>The strut including another margin.</summary>
    /// <param name="margin">A margin.</param>
    /// <returns>The new strut.</returns>
    public MarginStrut Append(LayoutUnit margin) => new(LayoutUnit.Max(Positive, margin), LayoutUnit.Min(Negative, margin));

    /// <summary>The strut of two adjoining struts.</summary>
    /// <param name="other">The other strut.</param>
    /// <returns>The new strut.</returns>
    public MarginStrut Union(MarginStrut other) => new(LayoutUnit.Max(Positive, other.Positive), LayoutUnit.Min(Negative, other.Negative));
}

/// <summary>The output of laying out a box.</summary>
/// <param name="Fragment">The fragment, positioned at the origin.</param>
/// <param name="EndMargin">The margins adjoining the bottom of the box.</param>
/// <param name="HasClearance">Whether clearance separated margins of in-flow descendants.</param>
public sealed record LayoutResult(Fragment Fragment, MarginStrut EndMargin, bool HasClearance);
