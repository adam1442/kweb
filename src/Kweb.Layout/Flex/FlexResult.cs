using Kweb.Layout.Block;
using Kweb.Layout.Boxes;

namespace Kweb.Layout.Flex;

/// <summary>Fragment construction: positions in flex coordinates become physical positions (css-flexbox-1 9.1, 9.8).</summary>
internal sealed partial class FlexAlgorithm
{
    private sealed class Item(LayoutBox box, int index)
    {
        public LayoutBox Box { get; } = box;

        public LayoutStyle Style { get; } = box.Style;

        public int Index { get; } = index;

        public bool CollapseRequested { get; init; }

        public bool Collapsed { get; set; }

        public BoxStrut Margins { get; set; }

        public BoxStrut BorderPadding { get; set; }

        public LayoutUnit MainBp { get; set; }

        public LayoutUnit CrossBp { get; set; }

        public LayoutUnit MainMarginStart { get; set; }

        public LayoutUnit MainMarginEnd { get; set; }

        public LayoutUnit CrossMarginStart { get; set; }

        public LayoutUnit CrossMarginEnd { get; set; }

        public bool AutoMainStart { get; set; }

        public bool AutoMainEnd { get; set; }

        public bool AutoCrossStart { get; set; }

        public bool AutoCrossEnd { get; set; }

        public string Align { get; set; } = "stretch";

        public bool AlignSafe { get; set; }

        public bool BasisDefinite { get; set; }

        public LayoutUnit FlexBase { get; set; }

        public LayoutUnit MinMain { get; set; }

        public LayoutUnit MaxMain { get; set; }

        public LayoutUnit Hypothetical { get; set; }

        public LayoutUnit Target { get; set; }

        public bool Frozen { get; set; }

        public LayoutUnit HypotheticalCross { get; set; }

        public LayoutUnit UsedCross { get; set; }

        public bool Stretched { get; set; }

        public LayoutUnit MainPosition { get; set; }

        public LayoutUnit CrossPosition { get; set; }

        public LayoutUnit? AutoHeight { get; set; }

        public Fragment? Fragment { get; set; }

        public void Reset()
        {
            AutoHeight = null;
            Fragment = null;
            Stretched = false;
            BasisDefinite = false;
        }
    }

    private sealed class Line
    {
        public List<Item> Items { get; } = [];

        public LayoutUnit CrossSize { get; set; }

        public LayoutUnit CrossPosition { get; set; }

        public LayoutUnit FirstBefore { get; set; }

        public LayoutUnit LastAfter { get; set; }
    }

    private sealed record FlexState(List<Line> Lines, LayoutUnit InnerMain, LayoutUnit InnerCross);

    private Fragment FinalFragment(Item it)
    {
        if (it.Collapsed)
        {
            return LayoutItem(it, LayoutUnit.Zero, LayoutUnit.Zero).Fragment;
        }

        if (_row)
        {
            return it.Fragment!;
        }

        bool force = _definiteContentHeight is not null || it.AutoHeight is not { } natural || natural != it.Target;
        return LayoutItem(it, it.UsedCross, force ? it.Target : null).Fragment;
    }

    /// <summary>9.8 Definite and indefinite sizes, then the container fragment with the static positions of positioned children.</summary>
    private LayoutResult BuildResult(List<Item> inFlow, List<LayoutBox> outOfFlow, FlexState state)
    {
        LayoutStyle s = _style;
        LayoutUnit contentLeft = s.Border.Left + _padding.Left;
        LayoutUnit contentTop = s.Border.Top + _padding.Top;
        LayoutUnit mainSize = state.InnerMain, crossSize = state.InnerCross;
        var children = new List<Fragment>();
        var placed = new List<(Item Item, Fragment Fragment)>();

        foreach (Line line in state.Lines)
        {
            foreach (Item it in line.Items)
            {
                Fragment f = FinalFragment(it);
                LayoutUnit itemMain = _row ? f.Rect.Width : f.Rect.Height;
                LayoutUnit itemCross = _row ? f.Rect.Height : f.Rect.Width;
                LayoutUnit mainPos = _mainReversed ? mainSize - (it.MainPosition + itemMain) : it.MainPosition;
                LayoutUnit crossPos = _crossFlipped ? crossSize - (it.CrossPosition + itemCross) : it.CrossPosition;
                BoxStrut margin = PhysicalMargins(it);
                LayoutUnit x = contentLeft + (_row ? mainPos : crossPos);
                LayoutUnit y = contentTop + (_row ? crossPos : mainPos);
                Fragment positioned = f.MoveTo(x, y, margin);
                placed.Add((it, positioned));
            }
        }

        foreach (Item it in inFlow.Where(i => i.Collapsed))
        {
            placed.Add((it, FinalFragment(it).MoveTo(contentLeft, contentTop, it.Margins)));
        }

        foreach ((Item item, Fragment fragment) in placed.OrderBy(p => inFlow.IndexOf(p.Item)))
        {
            _ = item;
            children.Add(fragment);
        }

        foreach (LayoutBox child in outOfFlow)
        {
            children.Add(StaticPosition(child, contentLeft, contentTop, mainSize, crossSize));
        }

        LayoutUnit contentHeight = _row ? crossSize : mainSize;
        LayoutUnit auto = (s.SizeContainment ? LayoutUnit.Zero : contentHeight) + _edges.Vertical;
        LayoutUnit height = _definiteHeight ?? Sizing.ClampHeight(_box, auto, _space.ContainingHeight, _edges.Vertical, auto);
        var size = new LayoutSize(_width, height);
        LayoutRect overflow = BlockLayout.Overflow(_box, size, _padding, _barWidth, _barHeight, children, contentTop + contentHeight);
        (LayoutUnit? baseline, LayoutUnit? last) = ContainerBaselines(state, placed);
        Fragment container = BlockLayout.Create(_box, size, _padding, [.. children], _barWidth, _barHeight, overflow, baseline, last);
        var own = default(MarginStrut).Append(Sizing.Margins(_box, _space.ContainingWidth).Bottom);
        return new LayoutResult(container, own, false);
    }

    private BoxStrut PhysicalMargins(Item it) => _row
        ? new BoxStrut(
            _crossFlipped ? it.CrossMarginEnd : it.CrossMarginStart,
            _mainReversed ? it.MainMarginStart : it.MainMarginEnd,
            _crossFlipped ? it.CrossMarginStart : it.CrossMarginEnd,
            _mainReversed ? it.MainMarginEnd : it.MainMarginStart)
        : new BoxStrut(
            _mainReversed ? it.MainMarginEnd : it.MainMarginStart,
            _crossFlipped ? it.CrossMarginStart : it.CrossMarginEnd,
            _mainReversed ? it.MainMarginStart : it.MainMarginEnd,
            _crossFlipped ? it.CrossMarginEnd : it.CrossMarginStart);

    /// <summary>9.1 and 8.? baselines of the container: the baseline-aligned items of the first (last) line, else its first (last) item.</summary>
    private (LayoutUnit? First, LayoutUnit? Last) ContainerBaselines(FlexState state, List<(Item Item, Fragment Fragment)> placed)
    {
        if (placed.Count == 0 || state.Lines.Count == 0 || state.Lines[0].Items.Count == 0)
        {
            return (null, null);
        }

        Fragment Of(Item it) => placed.First(p => p.Item == it).Fragment;
        Line firstLine = state.Lines[0], lastLine = state.Lines[^1];
        Item first = (_row ? firstLine.Items.Find(i => i.Align == "baseline" && !i.AutoCrossStart && !i.AutoCrossEnd) : null) ?? firstLine.Items[0];
        Item last = (_row ? lastLine.Items.Find(i => i.Align == "last-baseline" && !i.AutoCrossStart && !i.AutoCrossEnd) : null) ?? lastLine.Items[^1];
        Fragment ff = Of(first), lf = Of(last);
        return (ff.Rect.Y + (ff.Baseline ?? ff.Rect.Height), lf.Rect.Y + (lf.LastBaseline ?? lf.Baseline ?? lf.Rect.Height));
    }

    /// <summary>
    /// css-flexbox-1 4.1: the static position of a positioned child is that of a sole flex item of the container, aligned
    /// by justify-content and align-self. Insets of positioned boxes belong to positioning (prompt 13).
    /// </summary>
    private Fragment StaticPosition(LayoutBox child, LayoutUnit contentLeft, LayoutUnit contentTop, LayoutUnit mainSize, LayoutUnit crossSize)
    {
        Fragment f = _block.OutOfFlow(child, ItemSpace(null), LayoutUnit.Zero, LayoutUnit.Zero);
        LayoutUnit outerWidth = f.Rect.Width + f.Margin.Horizontal, outerHeight = f.Rect.Height + f.Margin.Vertical;
        LayoutUnit outerMain = _row ? outerWidth : outerHeight, outerCross = _row ? outerHeight : outerWidth;
        (string justify, bool justifySafe) = ParseAlignment(_style.JustifyContent);
        string mainKeyword = justify is "space-between" or "stretch" or "normal" ? "flex-start" : justify is "space-around" or "space-evenly" ? "center" : justify;
        (LayoutUnit mainOffset, _) = Distribute(mainKeyword, justifySafe, mainSize - outerMain, 1, MainStartIsFlexStart, _mainReversed, _row);
        (string align, bool alignSafe) = ParseAlignment(child.Style.AlignSelf == "auto" ? _style.AlignItems : child.Style.AlignSelf);
        string crossKeyword = align is "normal" or "stretch" or "baseline" or "last-baseline" ? "flex-start" : align;
        (LayoutUnit crossOffset, _) = Distribute(crossKeyword, alignSafe, crossSize - outerCross, 1, CrossStartIsFlexStart, _crossFlipped, !_row);
        LayoutUnit mainPos = _mainReversed ? mainSize - (mainOffset + outerMain) : mainOffset;
        LayoutUnit crossPos = _crossFlipped ? crossSize - (crossOffset + outerCross) : crossOffset;
        LayoutUnit x = contentLeft + (_row ? mainPos : crossPos), y = contentTop + (_row ? crossPos : mainPos);
        return f.MoveTo(x + f.Margin.Left, y + f.Margin.Top, f.Margin);
    }
}

/// <summary>css-flexbox-1 9.9 Intrinsic sizes of flex containers.</summary>
internal static class FlexIntrinsic
{
    /// <summary>The min-content and max-content content-box widths of a flex container, from the contributions of its items.</summary>
    public static (LayoutUnit Min, LayoutUnit Max) Of(LayoutBox box)
    {
        LayoutStyle s = box.Style;
        bool row = s.FlexDirection is "row" or "row-reverse";
        bool wrap = s.FlexWrap != "nowrap";
        LayoutUnit gap = row ? (s.ColumnGap.Resolve(null) ?? LayoutUnit.Zero) : LayoutUnit.Zero;
        LayoutUnit sumMin = LayoutUnit.Zero, sumMax = LayoutUnit.Zero, largestMin = LayoutUnit.Zero, largestMax = LayoutUnit.Zero;
        int count = 0;
        foreach (LayoutBox child in box.Children)
        {
            if (child.Style.IsOutOfFlow || child.Style.VisibilityCollapse)
            {
                continue;
            }

            (LayoutUnit min, LayoutUnit max) = Contribution(child, row);
            sumMin += min;
            sumMax += max;
            largestMin = LayoutUnit.Max(largestMin, min);
            largestMax = LayoutUnit.Max(largestMax, max);
            count++;
        }

        if (!row)
        {
            return (largestMin, largestMax);
        }

        LayoutUnit gaps = gap * Math.Max(0, count - 1);
        return (wrap ? largestMin : sumMin + gaps, sumMax + gaps);
    }

    // A definite flex-basis stands in for the width in a row container.
    private static (LayoutUnit Min, LayoutUnit Max) Contribution(LayoutBox child, bool row)
    {
        LayoutStyle saved = child.Style;
        if (row && !saved.FlexBasisContent && saved.FlexBasis is { Kind: SizeKind.Length, IsFixed: true })
        {
            child.Style = saved with { Width = saved.FlexBasis };
        }

        try
        {
            return Sizing.Contribution(child);
        }
        finally
        {
            child.Style = saved;
        }
    }
}
