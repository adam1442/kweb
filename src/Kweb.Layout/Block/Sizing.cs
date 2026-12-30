using Kweb.Layout.Boxes;

namespace Kweb.Layout.Block;

/// <summary>Widths, heights and intrinsic sizes (CSS 2.1 10, css-sizing-3, css-sizing-4 aspect-ratio).</summary>
internal static class Sizing
{
    public static BoxStrut Padding(LayoutBox box, LayoutUnit? basis)
    {
        LayoutStyle s = box.Style;
        return new BoxStrut(
            s.PaddingTop.ResolveOrZero(basis),
            s.PaddingRight.ResolveOrZero(basis),
            s.PaddingBottom.ResolveOrZero(basis),
            s.PaddingLeft.ResolveOrZero(basis));
    }

    public static BoxStrut Margins(LayoutBox box, LayoutUnit? basis)
    {
        LayoutStyle s = box.Style;
        return new BoxStrut(
            s.MarginTop.ResolveOrZero(basis),
            s.MarginRight.ResolveOrZero(basis),
            s.MarginBottom.ResolveOrZero(basis),
            s.MarginLeft.ResolveOrZero(basis));
    }

    /// <summary>Converts a resolved width/height to a border-box size according to box-sizing.</summary>
    internal static LayoutUnit ToBorderBox(LayoutStyle style, LayoutUnit value, LayoutUnit borderPadding) =>
        style.BorderBox ? LayoutUnit.Max(value, borderPadding) : value.ClampNegativeToZero() + borderPadding;

    /// <summary>One of width, min-width or max-width as a border-box width; null when it does not constrain.</summary>
    private static LayoutUnit? InlineValue(LayoutBox box, CssSize size, LayoutUnit cb, LayoutUnit available, LayoutUnit bp, LayoutUnit sides)
    {
        switch (size.Kind)
        {
            case SizeKind.Length:
                return ToBorderBox(box.Style, size.Resolve(cb)!.Value, sides);
            case SizeKind.MinContent:
                return Intrinsic(box).Min + bp;
            case SizeKind.MaxContent:
                return Intrinsic(box).Max + bp;
            case SizeKind.FitContent:
                (LayoutUnit min, LayoutUnit max) = Intrinsic(box);
                return LayoutUnit.Min(max + bp, LayoutUnit.Max(min + bp, available));
            case SizeKind.Stretch:
                return LayoutUnit.Max(available, bp);
            default:
                return null;
        }
    }

    /// <summary>A height property as a border-box height; null for auto, keywords and unresolvable percentages.</summary>
    public static LayoutUnit? BlockValue(LayoutBox box, CssSize size, LayoutUnit? cbHeight, LayoutUnit marginSum, LayoutUnit sides) => size.Kind switch
    {
        SizeKind.Length => size.Resolve(cbHeight) is { } v ? ToBorderBox(box.Style, v, sides) : null,
        SizeKind.Stretch => cbHeight is { } cb ? LayoutUnit.Max(cb - marginSum, sides) : null,
        _ => null,
    };

    private static bool HasRatio(LayoutBox box) => box.Style.AspectRatio is > 0;

    internal static LayoutUnit WidthFromRatio(LayoutStyle s, LayoutUnit height, BoxStrut bp)
    {
        bool borderBox = s.BorderBox && !s.AspectRatioAuto;
        LayoutUnit h = borderBox ? height : (height - bp.Vertical).ClampNegativeToZero();
        LayoutUnit w = LayoutUnit.FromDouble(h.ToDouble() * s.AspectRatio!.Value);
        return borderBox ? LayoutUnit.Max(w, bp.Horizontal) : w + bp.Horizontal;
    }

    public static LayoutUnit HeightFromRatio(LayoutStyle s, LayoutUnit width, BoxStrut bp)
    {
        bool borderBox = s.BorderBox && !s.AspectRatioAuto;
        LayoutUnit w = borderBox ? width : (width - bp.Horizontal).ClampNegativeToZero();
        LayoutUnit h = LayoutUnit.FromDouble(w.ToDouble() / s.AspectRatio!.Value);
        return borderBox ? LayoutUnit.Max(h, bp.Vertical) : h + bp.Vertical;
    }

    /// <summary>
    /// The used border-box width (CSS 2.1 10.3 and 10.4). <paramref name="stretch"/> selects between filling the available
    /// space (in-flow blocks) and shrink-to-fit (floats, absolutely positioned boxes).
    /// </summary>
    /// <param name="box">The box.</param>
    /// <param name="space">Containing block.</param>
    /// <param name="available">Width left for the border box once margins are removed.</param>
    /// <param name="bp">Border, padding and scrollbar widths.</param>
    /// <param name="stretch">Whether auto fills.</param>
    public static LayoutUnit Width(LayoutBox box, ConstraintSpace space, LayoutUnit available, BoxStrut bp, bool stretch)
    {
        LayoutStyle s = box.Style;
        LayoutUnit cb = space.ContainingWidth;
        LayoutUnit sides = bp.Horizontal;
        LayoutUnit? width = InlineValue(box, s.Width, cb, available, sides, sides);
        bool fromRatio = false;
        if (width is null)
        {
            if (HasRatio(box) && BlockValue(box, s.Height, space.ContainingHeight, LayoutUnit.Zero, bp.Vertical) is { } h)
            {
                width = WidthFromRatio(s, ClampHeight(box, h, space.ContainingHeight, bp.Vertical, null), bp);
                fromRatio = true;
            }
            else if (stretch)
            {
                width = LayoutUnit.Max(available, sides);
            }
            else
            {
                (LayoutUnit min, LayoutUnit max) = Intrinsic(box);
                width = LayoutUnit.Min(max + sides, LayoutUnit.Max(min + sides, available));
            }
        }

        LayoutUnit result = width.Value;
        if (InlineValue(box, s.MaxWidth, cb, available, sides, sides) is { } maximum)
        {
            result = LayoutUnit.Min(result, maximum);
        }

        LayoutUnit? minimum = InlineValue(box, s.MinWidth, cb, available, sides, sides);
        if (minimum is null && fromRatio && !s.IsScrollContainer)
        {
            minimum = Intrinsic(box).Min + sides;
        }

        return LayoutUnit.Max(result, minimum ?? sides);
    }

    /// <summary>Applies min-width and max-width to a border-box width (CSS 2.1 10.4); the maximum wins over nothing, the minimum over the maximum.</summary>
    public static LayoutUnit ClampWidth(LayoutBox box, LayoutUnit width, LayoutUnit cb, LayoutUnit available, BoxStrut bp)
    {
        LayoutStyle s = box.Style;
        LayoutUnit sides = bp.Horizontal;
        LayoutUnit result = width;
        if (InlineValue(box, s.MaxWidth, cb, available, sides, sides) is { } maximum)
        {
            result = LayoutUnit.Min(result, maximum);
        }

        return LayoutUnit.Max(result, InlineValue(box, s.MinWidth, cb, available, sides, sides) ?? sides);
    }

    /// <summary>Applies min-height and max-height to a border-box height (CSS 2.1 10.7).</summary>
    public static LayoutUnit ClampHeight(LayoutBox box, LayoutUnit height, LayoutUnit? cbHeight, LayoutUnit sides, LayoutUnit? contentHeight)
    {
        LayoutStyle s = box.Style;
        LayoutUnit? Value(CssSize size) => size.Kind is SizeKind.MinContent or SizeKind.MaxContent or SizeKind.FitContent
            ? contentHeight
            : BlockValue(box, size, cbHeight, LayoutUnit.Zero, sides);

        if (Value(s.MaxHeight) is { } max)
        {
            height = LayoutUnit.Min(height, max);
        }

        return LayoutUnit.Max(height, Value(s.MinHeight) ?? sides);
    }

    /// <summary>CSS 2.1 10.3.2, 10.4 (table) and 10.6.2: the border-box size of a replaced box.</summary>
    public static LayoutSize Replaced(LayoutBox box, ConstraintSpace space, BoxStrut bp)
    {
        LayoutStyle s = box.Style;
        ReplacedSize natural = box.NaturalSize ?? new ReplacedSize(0, 0, null);
        double? ratio = s.AspectRatio is { } r && !(s.AspectRatioAuto && natural.Ratio is > 0) ? r
            : natural.Ratio;
        double bpx = bp.Horizontal.ToDouble(), bpy = bp.Vertical.ToDouble();
        double? Content(CssSize size, LayoutUnit? basis, double edges) =>
            size.Resolve(basis) is { } v ? Math.Max(0, v.ToDouble() - (s.BorderBox ? edges : 0)) : null;

        double? w = Content(s.Width, space.ContainingWidth, bpx), h = Content(s.Height, space.ContainingHeight, bpy);
        bool autoW = w is null, autoH = h is null;
        double width = w ?? (h is { } hv && ratio is { } a ? hv * a : natural.Width ?? (ratio is { } b && natural.Height is { } nh ? nh * b : 300));
        double height = h ?? (ratio is { } c ? width / c : natural.Height ?? 150);

        double minW = Content(s.MinWidth, space.ContainingWidth, bpx) ?? 0, minH = Content(s.MinHeight, space.ContainingHeight, bpy) ?? 0;
        double maxW = Math.Max(minW, Content(s.MaxWidth, space.ContainingWidth, bpx) ?? double.MaxValue);
        double maxH = Math.Max(minH, Content(s.MaxHeight, space.ContainingHeight, bpy) ?? double.MaxValue);
        double cw = Math.Clamp(width, minW, maxW), ch = Math.Clamp(height, minH, maxH);
        if (ratio is { } q && autoW && autoH && width > 0 && height > 0)
        {
            bool overW = width > maxW, underW = width < minW, overH = height > maxH, underH = height < minH;
            (cw, ch) = (overW, underW, overH, underH) switch
            {
                (true, _, true, _) => maxW / width <= maxH / height ? (maxW, Math.Max(minH, maxW / q)) : (Math.Max(minW, maxH * q), maxH),
                (_, true, _, true) => minW / width <= minH / height ? (Math.Min(maxW, minH * q), minH) : (minW, Math.Min(maxH, minW / q)),
                (_, true, true, _) => (minW, maxH),
                (true, _, _, true) => (maxW, minH),
                (true, _, _, _) => (maxW, Math.Max(maxW / q, minH)),
                (_, true, _, _) => (minW, Math.Min(minW / q, maxH)),
                (_, _, true, _) => (Math.Max(maxH * q, minW), maxH),
                (_, _, _, true) => (Math.Min(minH * q, maxW), minH),
                _ => (width, height),
            };
        }
        else if (ratio is { } z)
        {
            if (autoW && !autoH && ch != height)
            {
                cw = Math.Clamp(ch * z, minW, maxW);
            }

            if (autoH && !autoW && cw != width)
            {
                ch = Math.Clamp(cw / z, minH, maxH);
            }
        }

        return new LayoutSize(LayoutUnit.FromDouble(cw) + bp.Horizontal, LayoutUnit.FromDouble(ch) + bp.Vertical);
    }

    /// <summary>css-sizing-3 min-content and max-content widths of the content box, cached per box.</summary>
    public static (LayoutUnit Min, LayoutUnit Max) Intrinsic(LayoutBox box)
    {
        if (box.IntrinsicCache is { } cached)
        {
            return cached;
        }

        LayoutUnit min = LayoutUnit.Zero, max = LayoutUnit.Zero;
        if (box.Kind == BoxKind.Replaced)
        {
            LayoutSize size = Replaced(box, new ConstraintSpace(LayoutUnit.Zero, null), default);
            min = max = size.Width;
        }
        else if (!box.Style.SizeContainment && box.Style.IsGridContainer)
        {
            (min, max) = Grid.GridIntrinsic.Of(box);
        }
        else if (!box.Style.SizeContainment && box.Style.IsFlexContainer)
        {
            (min, max) = Flex.FlexIntrinsic.Of(box);
        }
        else if (!box.Style.SizeContainment && box.ChildrenAreInline && box.Shaper is { } shaper)
        {
            (min, max) = Inline.InlineLayout.Intrinsic(box, shaper);
        }
        else if (!box.Style.SizeContainment && !box.ChildrenAreInline)
        {
            LayoutUnit leftFloats = LayoutUnit.Zero, rightFloats = LayoutUnit.Zero;
            foreach (LayoutBox child in box.Children)
            {
                if (child.Style.IsOutOfFlow)
                {
                    continue;
                }

                (LayoutUnit childMin, LayoutUnit childMax) = Contribution(child);
                min = LayoutUnit.Max(min, childMin);
                if (child.Style.Clear != ClearSides.None)
                {
                    max = LayoutUnit.Max(max, leftFloats + rightFloats);
                    leftFloats = child.Style.Clear.HasFlag(ClearSides.Left) ? LayoutUnit.Zero : leftFloats;
                    rightFloats = child.Style.Clear.HasFlag(ClearSides.Right) ? LayoutUnit.Zero : rightFloats;
                }

                if (child.IsFloating)
                {
                    if (child.Style.Float == FloatSide.Left)
                    {
                        leftFloats += childMax;
                    }
                    else
                    {
                        rightFloats += childMax;
                    }
                }
                else
                {
                    LayoutUnit floats = leftFloats + rightFloats;
                    max = LayoutUnit.Max(max, BlockLayout.IsFormattingContext(child) ? floats + childMax : LayoutUnit.Max(floats, childMax));
                    leftFloats = rightFloats = LayoutUnit.Zero;
                }
            }

            max = LayoutUnit.Max(max, leftFloats + rightFloats);
        }

        var result = (min.ClampNegativeToZero(), LayoutUnit.Max(min, max).ClampNegativeToZero());
        box.IntrinsicCache = result;
        return result;
    }

    /// <summary>The margin-box min/max contribution of a child; percentages behave as auto (css-sizing-3 5.2).</summary>
    public static (LayoutUnit Min, LayoutUnit Max) Contribution(LayoutBox child)
    {
        LayoutStyle s = child.Style;
        BoxStrut bp = s.Border + Padding(child, null);
        if (s.OverflowY == OverflowMode.Scroll)
        {
            bp += new BoxStrut(LayoutUnit.Zero, s.ScrollbarWidth, LayoutUnit.Zero, LayoutUnit.Zero);
        }

        LayoutUnit sides = bp.Horizontal;
        LayoutUnit margins = Margins(child, null).Horizontal;
        LayoutUnit min, max;
        LayoutUnit? Fixed(CssSize size) => size.Kind switch
        {
            SizeKind.Length when size.IsFixed => ToBorderBox(s, size.Resolve(null)!.Value, sides),
            SizeKind.MinContent => Intrinsic(child).Min + sides,
            SizeKind.MaxContent => Intrinsic(child).Max + sides,
            _ => null,
        };

        if (Fixed(s.Width) is { } width)
        {
            min = max = width;
        }
        else if (HasRatio(child) && child.Kind != BoxKind.Replaced && s.Height.IsFixed)
        {
            LayoutUnit h = ClampHeight(child, BlockValue(child, s.Height, null, LayoutUnit.Zero, bp.Vertical)!.Value, null, bp.Vertical, null);
            min = max = WidthFromRatio(s, h, bp);
        }
        else
        {
            (min, max) = Intrinsic(child);
            min += sides;
            max += sides;
            if (child.Kind == BoxKind.Replaced && s.Width.HasPercent)
            {
                min = LayoutUnit.Zero;
            }
        }

        if (Fixed(s.MaxWidth) is { } maximum)
        {
            min = LayoutUnit.Min(min, maximum);
            max = LayoutUnit.Min(max, maximum);
        }

        LayoutUnit minimum = Fixed(s.MinWidth) ?? (child.Kind == BoxKind.Replaced && s.Width.HasPercent ? LayoutUnit.Zero : sides);

        // css-sizing-4 size transfers: a definite min-height becomes a minimum width, capped by a definite max-width only.
        if (HasRatio(child) && child.Kind != BoxKind.Replaced && s.Width.IsAuto && !s.Height.IsFixed && s.MinHeight.IsFixed)
        {
            LayoutUnit transferred = WidthFromRatio(s, BlockValue(child, s.MinHeight, null, LayoutUnit.Zero, bp.Vertical)!.Value, bp);
            if (s.MaxWidth.IsFixed)
            {
                transferred = LayoutUnit.Min(transferred, ToBorderBox(s, s.MaxWidth.Resolve(null)!.Value, sides));
            }

            minimum = LayoutUnit.Max(minimum, transferred);
        }
        return (LayoutUnit.Max(min, minimum) + margins, LayoutUnit.Max(max, minimum) + margins);
    }
}
