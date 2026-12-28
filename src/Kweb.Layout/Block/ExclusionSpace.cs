using Kweb.Layout.Boxes;

namespace Kweb.Layout.Block;

/// <summary>The float margin boxes of one block formatting context, in its border-box coordinates.</summary>
internal sealed class ExclusionSpace
{
    private readonly List<(FloatSide Side, LayoutRect Rect)> _floats = [];
    private LayoutUnit _lastTop = LayoutUnit.MinValue;

    public bool IsEmpty => _floats.Count == 0;

    /// <summary>CSS 2.1 9.5.2: the bottom outer edge of the lowest float on the cleared sides, or MinValue.</summary>
    public LayoutUnit ClearBottom(ClearSides clear)
    {
        LayoutUnit bottom = LayoutUnit.MinValue;
        foreach ((FloatSide side, LayoutRect rect) in _floats)
        {
            if ((side == FloatSide.Left && clear.HasFlag(ClearSides.Left)) || (side == FloatSide.Right && clear.HasFlag(ClearSides.Right)))
            {
                bottom = LayoutUnit.Max(bottom, rect.Bottom);
            }
        }

        return bottom;
    }

    /// <summary>The bottom of the lowest float, or MinValue.</summary>
    public LayoutUnit LowestBottom => ClearBottom(ClearSides.Left | ClearSides.Right);

    /// <summary>
    /// The horizontal band between floats for a vertical range, within [left, right]. This is what shortens line boxes
    /// (CSS 2.1 9.5) and keeps formatting context roots beside floats.
    /// </summary>
    public (LayoutUnit Left, LayoutUnit Right, bool HasFloats, LayoutUnit NextBottom) Band(LayoutUnit y, LayoutUnit height, LayoutUnit left, LayoutUnit right)
    {
        LayoutUnit end = y + LayoutUnit.Max(height, LayoutUnit.FromRaw(1));
        LayoutUnit next = LayoutUnit.MaxValue;
        bool any = false;
        foreach ((FloatSide side, LayoutRect rect) in _floats)
        {
            if (rect.Height <= LayoutUnit.Zero || rect.Top() >= end || rect.Bottom <= y)
            {
                continue;
            }

            any = true;
            next = LayoutUnit.Min(next, rect.Bottom);
            if (side == FloatSide.Left)
            {
                left = LayoutUnit.Max(left, rect.Right);
            }
            else
            {
                right = LayoutUnit.Min(right, rect.X);
            }
        }

        return (left, right, any, next);
    }

    /// <summary>CSS 2.1 9.5.1 rules 1-9: the highest position at or below <paramref name="minTop"/>, then as far to the side as possible.</summary>
    public LayoutPoint Place(FloatSide side, LayoutSize outer, LayoutUnit minTop, LayoutUnit left, LayoutUnit right)
    {
        LayoutUnit y = LayoutUnit.Max(minTop, _lastTop);
        while (true)
        {
            var band = Band(y, outer.Height, left, right);
            if (!band.HasFloats || outer.Width <= band.Right - band.Left)
            {
                LayoutUnit x = side == FloatSide.Left ? band.Left : band.Right - outer.Width;
                _floats.Add((side, new LayoutRect(x, y, outer.Width, outer.Height)));
                _lastTop = y;
                return new LayoutPoint(x, y);
            }

            y = band.NextBottom;
        }
    }
}

internal static class RectExtensions
{
    public static LayoutUnit Top(this LayoutRect rect) => rect.Y;
}
