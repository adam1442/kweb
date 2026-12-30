using Kweb.Layout.Block;
using Kweb.Layout.Boxes;

namespace Kweb.Layout.Flex;

/// <summary>css-flexbox-1 9.9 Intrinsic sizes of flex containers (the widths of the content box).</summary>
internal static class FlexIntrinsic
{
    private sealed record Contribution(LayoutUnit Min, LayoutUnit Max, LayoutUnit RawMin, LayoutUnit RawMax, LayoutUnit Base, LayoutUnit InnerBase, LayoutUnit MinMain, LayoutUnit MaxMain, LayoutUnit Margins, double Grow, double Shrink);

    /// <summary>The min-content and max-content content-box widths of a flex container.</summary>
    public static (LayoutUnit Min, LayoutUnit Max) Of(LayoutBox box)
    {
        LayoutStyle s = box.Style;
        bool row = s.FlexDirection is "row" or "row-reverse";
        bool wrap = s.FlexWrap != "nowrap";
        LayoutUnit gap = row ? (s.ColumnGap.Resolve(null) ?? LayoutUnit.Zero) : LayoutUnit.Zero;
        var items = new List<Contribution>();
        foreach (LayoutBox child in box.Children)
        {
            if (!child.Style.IsOutOfFlow)
            {
                items.Add(row ? Row(child) : Column(child));
            }
        }

        if (!row)
        {
            LayoutUnit largestMin = items.Select(i => i.Min + i.Margins).DefaultIfEmpty().Max();
            return wrap && items.Count > 0 ? (largestMin, LayoutUnit.Max(largestMin, ColumnWrapWidth(box))) : (largestMin, items.Select(i => i.Max + i.Margins).DefaultIfEmpty().Max());
        }

        LayoutUnit gaps = gap * Math.Max(0, items.Count - 1);
        LayoutUnit max = Sum(items, c => c.RawMax, gaps);
        LayoutUnit min = wrap ? items.Select(i => i.Min + i.Margins).DefaultIfEmpty().Max() : Sum(items, c => c.RawMin, gaps);
        return (min, LayoutUnit.Max(min, max));
    }

    /// <summary>
    /// A multi-line column container is as wide as its lines: Chromium lays the items out at their max-content widths
    /// within the container's height (or max-height) and adds up the line widths and the gaps (see ADR-0033).
    /// </summary>
    private static LayoutUnit ColumnWrapWidth(LayoutBox box)
    {
        LayoutStyle s = box.Style;
        BoxStrut padding = Sizing.Padding(box, null);
        BoxStrut edges = s.Border + padding;
        LayoutUnit? height = Sizing.BlockValue(box, s.Height, null, LayoutUnit.Zero, edges.Vertical);
        if (height is { } h)
        {
            height = Sizing.ClampHeight(box, h, null, edges.Vertical, null);
        }

        var block = new BlockLayout([], box.Shaper);
        var algorithm = new FlexAlgorithm(block, box, new ConstraintSpace(LayoutUnit.Zero, null), edges.Horizontal, padding, LayoutUnit.Zero, LayoutUnit.Zero, edges, height, columnWrapIntrinsic: true);
        return algorithm.SumOfLineCrossSizes();
    }

    private static Contribution Column(LayoutBox child)
    {
        (LayoutUnit min, LayoutUnit max) = Sizing.Contribution(child);
        return new Contribution(min, max, min, max, LayoutUnit.Zero, LayoutUnit.Zero, LayoutUnit.Zero, LayoutUnit.MaxValue, LayoutUnit.Zero, 0, 0);
    }

    private static Contribution Row(LayoutBox child)
    {
        LayoutStyle s = child.Style;
        BoxStrut bpBox = s.Border + Sizing.Padding(child, null);
        LayoutUnit bp = bpBox.Horizontal;
        LayoutUnit margins = Sizing.Margins(child, null).Horizontal;
        (LayoutUnit intrinsicMin, LayoutUnit intrinsicMax) = Sizing.Intrinsic(child);
        intrinsicMin += bp;
        intrinsicMax += bp;
        LayoutUnit? specified = s.Width is { Kind: SizeKind.Length, IsFixed: true } w ? Sizing.ToBorderBox(s, w.Resolve(null)!.Value, bp) : null;
        LayoutUnit basis = s.FlexBasisContent ? intrinsicMax
            : s.FlexBasis is { Kind: SizeKind.Length, IsFixed: true } fb ? Sizing.ToBorderBox(s, fb.Resolve(null)!.Value, bp)
            : specified ?? intrinsicMax;
        LayoutUnit maxMain = s.MaxWidth is { Kind: SizeKind.Length, IsFixed: true } mx ? Sizing.ToBorderBox(s, mx.Resolve(null)!.Value, bp) : LayoutUnit.MaxValue;
        LayoutUnit minMain;
        if (s.MinWidth is { Kind: SizeKind.Length, IsFixed: true } mn)
        {
            minMain = Sizing.ToBorderBox(s, mn.Resolve(null)!.Value, bp);
        }
        else if (s.MinWidth.IsAuto && s.OverflowX is OverflowMode.Visible or OverflowMode.Clip)
        {
            minMain = specified is { } sp ? LayoutUnit.Min(sp, intrinsicMin) : intrinsicMin;
        }
        else
        {
            minMain = bp;
        }

        minMain = LayoutUnit.Min(LayoutUnit.Max(minMain, bp), maxMain);
        LayoutUnit Clamp(LayoutUnit v) => LayoutUnit.Max(minMain, LayoutUnit.Min(v, maxMain));

        // The contribution starts as the width (or the content size) but never below the content size, is limited by the flex base size
        // when the item cannot grow (or shrink), and by the used minimum and maximum.
        LayoutUnit Raw(LayoutUnit content) => Clamp(LayoutUnit.Max(specified ?? content, content));

        LayoutUnit Contribute(LayoutUnit content)
        {
            LayoutUnit c = Raw(content);
            if (s.FlexGrow == 0 && c > basis)
            {
                c = basis;
            }

            if (s.FlexShrink == 0 && c < basis)
            {
                c = basis;
            }

            return Clamp(c);
        }

        return new Contribution(Contribute(intrinsicMin), Contribute(intrinsicMax), Raw(intrinsicMin), Raw(intrinsicMax), basis, (basis - bp).ClampNegativeToZero(), minMain, maxMain, margins, s.FlexGrow, s.FlexShrink);
    }

    private static LayoutUnit Sum(List<Contribution> items, Func<Contribution, LayoutUnit> contribution, LayoutUnit gaps)
    {
        // 9.9.1: the chosen flex fraction of the line decides how far each item grows or shrinks from its flex base size.
        double chosen = double.NegativeInfinity;
        foreach (Contribution item in items)
        {
            double diff = (contribution(item) - item.Base).ToDouble();
            double scaledShrink = item.Shrink * item.InnerBase.ToDouble();
            double fraction = diff > 0 ? (item.Grow == 0 ? 0 : item.Grow >= 1 ? diff / item.Grow : diff * item.Grow)
                : diff < 0 ? (scaledShrink == 0 ? double.NegativeInfinity : diff / scaledShrink)
                : 0;
            chosen = Math.Max(chosen, fraction);
        }

        double growSum = items.Sum(i => i.Grow), shrinkSum = items.Sum(i => i.Shrink);
        if (chosen > 0 && growSum < 1)
        {
            chosen = growSum == 0 ? 0 : chosen / growSum;
        }
        else if (chosen < 0 && shrinkSum < 1 && !double.IsInfinity(chosen))
        {
            chosen *= shrinkSum;
        }

        LayoutUnit total = gaps;
        foreach (Contribution item in items)
        {
            double size = item.Base.ToDouble();
            if (chosen > 0)
            {
                size += chosen * item.Grow;
            }
            else if (item.Shrink > 0)
            {
                // The chosen fraction is not positive and the item can shrink: it contributes its own (min- or max-content) contribution.
                size = LayoutUnit.Min(contribution(item), item.Base).ToDouble();
            }

            LayoutUnit clamped = LayoutUnit.Max(item.MinMain, LayoutUnit.Min(LayoutUnit.FromDouble(size), item.MaxMain));
            total += clamped + item.Margins;
        }

        return total;
    }
}
