using Kweb.Layout.Block;
using Kweb.Layout.Boxes;

namespace Kweb.Layout.Flex;

/// <summary>
/// CSS Flexible Box Layout Module Level 1, section 9 "Flex Layout Algorithm". Each method is named after the step it
/// implements. Sizes are border-box sizes; "start" and "end" of the main and cross axis follow the flex directions
/// (reversal and <c>wrap-reverse</c> are applied when positions are made physical).
/// </summary>
internal sealed partial class FlexAlgorithm
{
    private readonly BlockLayout _block;
    private readonly LayoutBox _box;
    private readonly ConstraintSpace _space;
    private readonly LayoutStyle _style;
    private readonly BoxStrut _padding;
    private readonly BoxStrut _edges;
    private readonly LayoutUnit _barWidth;
    private readonly LayoutUnit _barHeight;
    private readonly LayoutUnit _width;
    private readonly LayoutUnit _contentWidth;
    private readonly LayoutUnit? _definiteHeight;
    private readonly LayoutUnit? _definiteContentHeight;
    private readonly bool _row;
    private readonly bool _wrapReverse;
    private readonly bool _multiLine;
    private readonly bool _mainReversed;
    private readonly bool _crossFlipped;
    private readonly LayoutUnit _mainGap;
    private readonly LayoutUnit _crossGap;
    private readonly bool _columnWrapIntrinsic;

    public FlexAlgorithm(BlockLayout block, LayoutBox box, ConstraintSpace space, LayoutUnit width, BoxStrut padding, LayoutUnit barWidth, LayoutUnit barHeight, BoxStrut edges, LayoutUnit? definiteHeight, bool columnWrapIntrinsic = false)
    {
        _columnWrapIntrinsic = columnWrapIntrinsic;
        _block = block;
        _box = box;
        _space = space;
        _style = box.Style;
        _padding = padding;
        _edges = edges;
        _barWidth = barWidth;
        _barHeight = barHeight;
        _width = width;
        _contentWidth = (width - edges.Horizontal).ClampNegativeToZero();
        _definiteHeight = definiteHeight;
        _definiteContentHeight = definiteHeight is { } h ? (h - edges.Vertical).ClampNegativeToZero() : null;
        string direction = _style.FlexDirection;
        _row = direction is "row" or "row-reverse";
        _wrapReverse = _style.FlexWrap == "wrap-reverse";
        _multiLine = _style.FlexWrap != "nowrap";
        bool rtl = _style.Rtl;
        _mainReversed = _row ? (direction == "row-reverse") ^ rtl : direction == "column-reverse";
        _crossFlipped = _wrapReverse ^ (!_row && rtl);
        LayoutUnit? mainBasis = _row ? _contentWidth : _definiteContentHeight;
        LayoutUnit? crossBasis = _row ? _definiteContentHeight : _contentWidth;
        _mainGap = (_row ? _style.ColumnGap : _style.RowGap).Resolve(mainBasis) ?? LayoutUnit.Zero;
        _crossGap = (_row ? _style.RowGap : _style.ColumnGap).Resolve(crossBasis) ?? LayoutUnit.Zero;
    }

    private LayoutUnit? DefiniteMain => _row ? _contentWidth : _definiteContentHeight;

    private LayoutUnit? DefiniteCross => _row ? _definiteContentHeight : _contentWidth;

    /// <summary>Whether the writing-mode start edge of the main axis is the flex-start edge.</summary>
    private bool MainStartIsFlexStart => (_row && _style.Rtl) == _mainReversed;

    /// <summary>Whether the writing-mode start edge of the cross axis is the flex-start edge (false under wrap-reverse).</summary>
    private bool CrossStartIsFlexStart => !_wrapReverse;

    private static LayoutUnit Round(double pixels) => LayoutUnit.FromRaw((int)Math.Round(pixels * 64, MidpointRounding.AwayFromZero));

    private ConstraintSpace ItemSpace(LayoutUnit? forcedHeight, LayoutUnit? forcedWidth = null) =>
        new(_contentWidth, _definiteContentHeight) { ForcedHeight = forcedHeight, ForcedWidth = forcedWidth };

    private static LayoutUnit Clamp(LayoutUnit value, LayoutUnit min, LayoutUnit max) => LayoutUnit.Max(min, LayoutUnit.Min(value, max));

    /// <summary>Runs the algorithm and builds the container fragment.</summary>
    public LayoutResult Run()
    {
        List<Item> inFlow = GenerateFlexItems(out List<LayoutBox> outOfFlow);
        // visibility: collapse on a flex item keeps the item's box and size in Chromium (as visibility: hidden); see ADR-0032.
        FlexState state = Compute(inFlow, null);
        return BuildResult(inFlow, outOfFlow, state);
    }

    // ---- 9.1 Initial setup / 4 Flex items -------------------------------------------------------------------------

    private List<Item> GenerateFlexItems(out List<LayoutBox> outOfFlow)
    {
        outOfFlow = [];
        var items = new List<Item>();
        foreach (LayoutBox child in _box.Children)
        {
            if (child.Style.IsOutOfFlow)
            {
                outOfFlow.Add(child);
            }
            else
            {
                items.Add(new Item(child, items.Count));
            }
        }

        // 5.4 order: items are laid out in order-modified document order (stable sort).
        items = [.. items.OrderBy(i => i.Style.Order).ThenBy(i => i.Index)];
        foreach (Item item in items)
        {
            SetUpItem(item);
        }

        return items;
    }

    private void SetUpItem(Item it)
    {
        LayoutStyle s = it.Style;
        it.BorderPadding = s.Border + Sizing.Padding(it.Box, _contentWidth);
        it.Margins = Sizing.Margins(it.Box, _contentWidth);
        it.MainBp = _row ? it.BorderPadding.Horizontal : it.BorderPadding.Vertical;
        it.CrossBp = _row ? it.BorderPadding.Vertical : it.BorderPadding.Horizontal;
        (string keyword, bool safe) = ParseAlignment(s.AlignSelf == "auto" ? _style.AlignItems : s.AlignSelf);
        it.Align = keyword == "normal" ? "stretch" : keyword;
        it.AlignSafe = safe;
        ResolveAxisMargins(it);
    }

    /// <summary>Maps the physical margins (and their auto flags) onto the main and cross axis, start side first.</summary>
    private void ResolveAxisMargins(Item it)
    {
        LayoutStyle s = it.Style;
        BoxStrut m = it.Margins;
        if (_row)
        {
            (it.MainMarginStart, it.MainMarginEnd, it.AutoMainStart, it.AutoMainEnd) = _mainReversed
                ? (m.Right, m.Left, s.MarginRight.IsAuto, s.MarginLeft.IsAuto)
                : (m.Left, m.Right, s.MarginLeft.IsAuto, s.MarginRight.IsAuto);
            (it.CrossMarginStart, it.CrossMarginEnd, it.AutoCrossStart, it.AutoCrossEnd) = _crossFlipped
                ? (m.Bottom, m.Top, s.MarginBottom.IsAuto, s.MarginTop.IsAuto)
                : (m.Top, m.Bottom, s.MarginTop.IsAuto, s.MarginBottom.IsAuto);
        }
        else
        {
            (it.MainMarginStart, it.MainMarginEnd, it.AutoMainStart, it.AutoMainEnd) = _mainReversed
                ? (m.Bottom, m.Top, s.MarginBottom.IsAuto, s.MarginTop.IsAuto)
                : (m.Top, m.Bottom, s.MarginTop.IsAuto, s.MarginBottom.IsAuto);
            (it.CrossMarginStart, it.CrossMarginEnd, it.AutoCrossStart, it.AutoCrossEnd) = _crossFlipped
                ? (m.Right, m.Left, s.MarginRight.IsAuto, s.MarginLeft.IsAuto)
                : (m.Left, m.Right, s.MarginLeft.IsAuto, s.MarginRight.IsAuto);
        }
    }

    internal static (string Keyword, bool Safe) ParseAlignment(string value)
    {
        string[] words = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        bool safe = Array.IndexOf(words, "safe") >= 0;
        string[] rest = [.. words.Where(w => w is not ("safe" or "unsafe"))];
        string keyword = rest switch
        {
            [] => "normal",
            ["baseline"] or ["first", "baseline"] => "baseline",
            ["last", "baseline"] => "last-baseline",
            ["flow-start"] => "flex-start",
            ["flow-end"] => "flex-end",
            _ => string.Join('-', rest),
        };
        return (keyword, safe);
    }

    // ---- 9.2 Line Length Determination ----------------------------------------------------------------------------

    /// <summary>
    /// The max-content width of a multi-line column container, as Chromium computes it (FlexLayoutAlgorithm::
    /// ComputeMinMaxSizeOfMultilineColumnContainer): lay the lines out with every item as wide as its max-content
    /// contribution and add up the cross sizes of the lines and the gaps between them.
    /// </summary>
    public LayoutUnit SumOfLineCrossSizes()
    {
        List<Item> items = GenerateFlexItems(out _);
        List<Line> lines = ResolveLinesAndCrossSizes(items, null, out _);
        return lines.Aggregate(_crossGap * Math.Max(0, lines.Count - 1), (sum, line) => sum + line.CrossSize);
    }

    /// <summary>Steps 2 to 8 of section 9: flex base sizes, lines, flexible lengths and the cross size of each line.</summary>
    private List<Line> ResolveLinesAndCrossSizes(List<Item> items, List<LayoutUnit>? struts, out LayoutUnit innerMain)
    {
        foreach (Item it in items)
        {
            it.Reset();
            ResolveAxisMargins(it);
            DetermineFlexBaseSizeAndHypotheticalMainSize(it);
        }

        LayoutUnit available = DetermineAvailableMainSpace();
        List<Line> lines = CollectFlexItemsIntoFlexLines(items, available);
        innerMain = DetermineMainSizeOfContainer(lines);
        foreach (Line line in lines)
        {
            ResolveFlexibleLengths(line, innerMain);
        }

        foreach (Item it in items)
        {
            DetermineHypotheticalCrossSize(it);
        }

        for (int i = 0; i < lines.Count; i++)
        {
            CalculateCrossSizeOfEachFlexLine(lines[i], struts is not null && i < struts.Count ? struts[i] : LayoutUnit.Zero);
        }

        return lines;
    }

    private FlexState Compute(List<Item> items, List<LayoutUnit>? struts)
    {
        List<Line> lines = ResolveLinesAndCrossSizes(items, struts, out LayoutUnit innerMain);
        LayoutUnit innerCross = DetermineCrossSizeOfContainer(lines);
        AlignLines(lines, innerCross);
        foreach (Line line in lines)
        {
            foreach (Item it in line.Items)
            {
                DetermineUsedCrossSizeOfEachItem(it, line);
            }

            MainAxisAlignment(line, innerMain);
            CrossAxisAlignment(line);
        }

        return new FlexState(lines, innerMain, innerCross);
    }

    private LayoutUnit DetermineAvailableMainSpace()
    {
        if (_row)
        {
            return _contentWidth;
        }

        if (_definiteContentHeight is { } h)
        {
            return h;
        }

        // An indefinite column: lines break at max-height when there is one.
        return ContainerMainLimits().Max;
    }

    private (LayoutUnit Min, LayoutUnit Max) ContainerMainLimits()
    {
        LayoutUnit sides = _edges.Vertical;
        LayoutUnit sizing = _style.Border.Vertical + _padding.Vertical;
        LayoutUnit min = (Sizing.ClampHeight(_box, LayoutUnit.Zero, _space.ContainingHeight, sizing, null) - sides).ClampNegativeToZero();
        LayoutUnit maxBox = Sizing.ClampHeight(_box, LayoutUnit.MaxValue, _space.ContainingHeight, sizing, null);
        return (min, maxBox == LayoutUnit.MaxValue ? maxBox : (maxBox - sides).ClampNegativeToZero());
    }

    /// <summary>9.2 step 3: the flex base size and the hypothetical main size of an item.</summary>
    private void DetermineFlexBaseSizeAndHypotheticalMainSize(Item it)
    {
        LayoutStyle s = it.Style;
        CssSize property = _row ? s.Width : s.Height;
        CssSize effective = s.FlexBasisContent ? CssSize.Auto : s.FlexBasis.IsAuto ? property : s.FlexBasis;
        LayoutUnit? basis = null;
        switch (effective.Kind)
        {
            case SizeKind.Length:
                if (effective.Resolve(DefiniteMain) is { } resolved)
                {
                    basis = Sizing.ToBorderBox(s, resolved, it.MainBp);
                    it.BasisDefinite = true;
                }

                break;
            case SizeKind.MinContent:
                basis = _row ? Sizing.Intrinsic(it.Box).Min + it.MainBp : ColumnAutoHeight(it);
                break;
            case SizeKind.MaxContent:
                basis = _row ? Sizing.Intrinsic(it.Box).Max + it.MainBp : ColumnAutoHeight(it);
                break;
            case SizeKind.FitContent:
                if (_row)
                {
                    (LayoutUnit min, LayoutUnit max) = Sizing.Intrinsic(it.Box);
                    LayoutUnit room = _contentWidth - it.MainMarginStart - it.MainMarginEnd;
                    basis = LayoutUnit.Min(max + it.MainBp, LayoutUnit.Max(min + it.MainBp, room));
                }
                else
                {
                    basis = ColumnAutoHeight(it);
                }

                break;
            case SizeKind.Stretch:
                if (DefiniteMain is { } main)
                {
                    basis = LayoutUnit.Max(main - it.MainMarginStart - it.MainMarginEnd, it.MainBp);
                    it.BasisDefinite = true;
                }

                break;
            default:
                break;
        }

        it.FlexBase = basis ?? ContentBasedSize(it);
        it.MinMain = LayoutUnit.Max(DetermineMinimumMainSize(it), it.MainBp);
        it.MaxMain = DetermineMaximumMainSize(it);
        it.Hypothetical = Clamp(it.FlexBase, it.MinMain, it.MaxMain);
    }

    /// <summary>
    /// The style of an item with its preferred aspect ratio resolved: the author's ratio applies to the box named by
    /// <c>box-sizing</c>, the natural ratio of a replaced element to its content box (css-sizing-4 aspect-ratio).
    /// </summary>
    private static LayoutStyle? RatioStyle(Item it)
    {
        LayoutStyle s = it.Style;
        bool natural = !(s.AspectRatio is > 0 && !(s.AspectRatioAuto && it.Box.NaturalSize?.Ratio is > 0));
        double? ratio = natural ? it.Box.NaturalSize?.Ratio : s.AspectRatio;
        return ratio is > 0 ? s with { AspectRatio = ratio, AspectRatioAuto = false, BorderBox = s.BorderBox && !natural } : null;
    }

    private LayoutUnit ContentBasedSize(Item it)
    {
        LayoutStyle s = it.Style;
        if (_row)
        {
            // 9.2 3.B: a preferred aspect ratio and a definite cross size give the flex base size.
            if (RatioStyle(it) is { } ratioStyle && s.Width.IsAuto && DefiniteCrossSizeOf(it) is { } cross)
            {
                return Sizing.WidthFromRatio(ratioStyle, cross, it.BorderPadding);
            }

            if (it.Box.Kind == BoxKind.Replaced)
            {
                return WithoutMainLimits(it, () => Sizing.Replaced(it.Box, ItemSpace(null), it.BorderPadding).Width);
            }

            return Sizing.Intrinsic(it.Box).Max + it.MainBp;
        }

        if (it.Box.Kind == BoxKind.Replaced)
        {
            LayoutUnit width = ColumnItemWidth(it, _contentWidth);
            if (s.Height.IsAuto && RatioStyle(it) is { } ratioStyle)
            {
                return Sizing.HeightFromRatio(ratioStyle, width, it.BorderPadding);
            }

            return WithoutMainLimits(it, () => Sizing.Replaced(it.Box, ItemSpace(null, width), it.BorderPadding).Height);
        }

        return ColumnAutoHeight(it);
    }

    /// <summary>The flex base size ignores the item's own minimum and maximum main size (they clamp the hypothetical size instead).</summary>
    private static LayoutUnit WithoutMainLimits(Item it, Func<LayoutUnit> measure)
    {
        LayoutBox box = it.Box;
        LayoutStyle saved = box.Style;
        box.Style = saved with { MinWidth = CssSize.Auto, MaxWidth = new CssSize(SizeKind.None), MinHeight = CssSize.Auto, MaxHeight = new CssSize(SizeKind.None) };
        try
        {
            return measure();
        }
        finally
        {
            box.Style = saved;
        }
    }

    /// <summary>The border-box cross size of a row item when it is definite before layout (a specified height, or stretching into a definite line).</summary>
    private LayoutUnit? DefiniteCrossSizeOf(Item it)
    {
        LayoutStyle s = it.Style;
        if (Sizing.BlockValue(it.Box, s.Height, _definiteContentHeight, LayoutUnit.Zero, it.CrossBp) is { } specified)
        {
            return Sizing.ClampHeight(it.Box, specified, _definiteContentHeight, it.CrossBp, null);
        }

        if (it.Align == "stretch" && !it.AutoCrossStart && !it.AutoCrossEnd && !_multiLine && _definiteContentHeight is { } inner)
        {
            return Sizing.ClampHeight(it.Box, (inner - it.CrossMarginStart - it.CrossMarginEnd).ClampNegativeToZero(), _definiteContentHeight, it.CrossBp, null);
        }

        return null;
    }

    /// <summary>The height of a column item with an automatic height at the width it would have in the cross axis.</summary>
    private LayoutUnit ColumnAutoHeight(Item it)
    {
        if (it.AutoHeight is { } cached)
        {
            return cached;
        }

        LayoutBox box = it.Box;
        LayoutStyle saved = box.Style;
        LayoutUnit width = ColumnItemWidth(it, _contentWidth);
        // A preferred aspect ratio gives the base size from the width; the automatic minimum height (content size) must not
        // lift it (that minimum is applied by DetermineMinimumMainSize), so it is dropped here.
        CssSize minHeight = saved.AspectRatio is > 0 && box.Kind != BoxKind.Replaced ? CssSize.Zero : CssSize.Auto;
        box.Style = saved with { Height = CssSize.Auto, MinHeight = minHeight, MaxHeight = new CssSize(SizeKind.None) };
        try
        {
            LayoutUnit height = box.Kind == BoxKind.Replaced
                ? Sizing.Replaced(box, ItemSpace(null, width), it.BorderPadding).Height
                : _block.Independent(box, ItemSpace(null, width), width).Fragment.Rect.Height;
            it.AutoHeight = height;
            return height;
        }
        finally
        {
            box.Style = saved;
        }
    }

    /// <summary>The border-box width of a column item: stretched to the available cross size, or shrink-to-fit.</summary>
    private LayoutUnit ColumnItemWidth(Item it, LayoutUnit availableCross)
    {
        if (_columnWrapIntrinsic)
        {
            return IntrinsicCrossSize(it);
        }

        bool stretch = it.Align == "stretch" && !it.AutoCrossStart && !it.AutoCrossEnd;
        LayoutUnit available = (availableCross - it.Margins.Horizontal).ClampNegativeToZero();
        if (it.Box.Kind == BoxKind.Replaced && !(stretch && it.Style.Width.IsAuto))
        {
            return Sizing.Replaced(it.Box, ItemSpace(null), it.BorderPadding).Width;
        }

        return Sizing.Width(it.Box, ItemSpace(null), available, it.BorderPadding, stretch);
    }

    /// <summary>9.2 step 3 and 4.5: the used minimum main size, including the automatic minimum size.</summary>
    private LayoutUnit DetermineMinimumMainSize(Item it)
    {
        LayoutStyle s = it.Style;
        CssSize min = _row ? s.MinWidth : s.MinHeight;
        LayoutUnit? basis = DefiniteMain;
        switch (min.Kind)
        {
            case SizeKind.Length:
                return min.Resolve(basis) is { } v ? Sizing.ToBorderBox(s, v, it.MainBp) : it.MainBp;
            case SizeKind.MinContent:
            case SizeKind.MaxContent:
            case SizeKind.FitContent:
                return _row ? Sizing.Intrinsic(it.Box).Min + it.MainBp : ColumnAutoHeight(it);
            case SizeKind.Auto:
                break;
            default:
                return it.MainBp;
        }

        OverflowMode overflow = _row ? s.OverflowX : s.OverflowY;
        if (overflow is OverflowMode.Hidden or OverflowMode.Scroll or OverflowMode.Auto)
        {
            return it.MainBp;
        }

        CssSize property = _row ? s.Width : s.Height;
        LayoutUnit? specified = property.Kind == SizeKind.Length && property.Resolve(basis) is { } p ? Sizing.ToBorderBox(s, p, it.MainBp) : null;
        LayoutUnit content = _row
            ? (it.Box.Kind == BoxKind.Replaced ? Sizing.Replaced(it.Box, ItemSpace(null), it.BorderPadding).Width : Sizing.Intrinsic(it.Box).Min + it.MainBp)
            : ColumnMinContent(it);
        LayoutUnit result = specified is { } sp ? LayoutUnit.Min(sp, content) : content;
        if (_row && s.AspectRatio is > 0 && s.Width.IsAuto && it.Box.Kind != BoxKind.Replaced && DefiniteCrossSizeOf(it) is { } cross)
        {
            // css-sizing-4: a transferred size suggestion replaces the content size of a box with a preferred aspect ratio.
            result = LayoutUnit.Min(content, Sizing.WidthFromRatio(s, cross, it.BorderPadding));
        }

        return LayoutUnit.Min(result, DetermineMaximumMainSize(it));
    }

    private LayoutUnit ColumnMinContent(Item it) => it.Box.Kind == BoxKind.Replaced
        ? Sizing.Replaced(it.Box, ItemSpace(null), it.BorderPadding).Height
        : ColumnAutoHeight(it);

    private LayoutUnit DetermineMaximumMainSize(Item it)
    {
        LayoutStyle s = it.Style;
        CssSize max = _row ? s.MaxWidth : s.MaxHeight;
        return max.Kind switch
        {
            SizeKind.Length => max.Resolve(DefiniteMain) is { } v ? Sizing.ToBorderBox(s, v, it.MainBp) : LayoutUnit.MaxValue,
            SizeKind.MinContent => _row ? Sizing.Intrinsic(it.Box).Min + it.MainBp : ColumnAutoHeight(it),
            SizeKind.MaxContent or SizeKind.FitContent => _row ? Sizing.Intrinsic(it.Box).Max + it.MainBp : ColumnAutoHeight(it),
            _ => LayoutUnit.MaxValue,
        };
    }

    // ---- 9.3 Main Size Determination ------------------------------------------------------------------------------

    private List<Line> CollectFlexItemsIntoFlexLines(List<Item> items, LayoutUnit available)
    {
        var lines = new List<Line>();
        var current = new Line();
        LayoutUnit sum = LayoutUnit.Zero;
        foreach (Item it in items)
        {
            LayoutUnit outer = it.Hypothetical + it.MainMarginStart + it.MainMarginEnd;
            LayoutUnit gap = current.Items.Count > 0 ? _mainGap : LayoutUnit.Zero;
            if (_multiLine && current.Items.Count > 0 && sum + gap + outer > available)
            {
                lines.Add(current);
                current = new Line();
                sum = LayoutUnit.Zero;
                gap = LayoutUnit.Zero;
            }

            current.Items.Add(it);
            sum += gap + outer;
        }

        if (current.Items.Count > 0 || lines.Count == 0)
        {
            lines.Add(current);
        }

        return lines;
    }

    private LayoutUnit DetermineMainSizeOfContainer(List<Line> lines)
    {
        if (DefiniteMain is { } definite)
        {
            return definite;
        }

        // An indefinite column: the sum of the hypothetical main sizes of the largest line, within min-height and max-height.
        LayoutUnit largest = LayoutUnit.Zero;
        foreach (Line line in lines)
        {
            LayoutUnit sum = _mainGap * Math.Max(0, line.Items.Count - 1);
            foreach (Item it in line.Items)
            {
                sum += it.Hypothetical + it.MainMarginStart + it.MainMarginEnd;
            }

            largest = LayoutUnit.Max(largest, sum);
        }

        if (_style.SizeContainment)
        {
            largest = LayoutUnit.Zero;
        }

        (LayoutUnit min, LayoutUnit max) = ContainerMainLimits();
        return Clamp(largest, min, max);
    }

    // ---- 9.7 Resolving Flexible Lengths ---------------------------------------------------------------------------

    private static LayoutUnit OuterMain(Item it, LayoutUnit size) => size + it.MainMarginStart + it.MainMarginEnd;

    private void ResolveFlexibleLengths(Line line, LayoutUnit innerMain)
    {
        List<Item> items = line.Items;
        LayoutUnit gaps = _mainGap * Math.Max(0, items.Count - 1);
        LayoutUnit hypotheticalSum = gaps;
        foreach (Item it in items)
        {
            hypotheticalSum += OuterMain(it, it.Hypothetical);
            it.Frozen = false;
            it.Target = it.FlexBase;
        }

        bool grow = hypotheticalSum < innerMain;
        double Factor(Item it) => grow ? it.Style.FlexGrow : it.Style.FlexShrink;

        // 7.3 Size inflexible items.
        foreach (Item it in items)
        {
            if (Factor(it) == 0 || (grow && it.FlexBase > it.Hypothetical) || (!grow && it.FlexBase < it.Hypothetical))
            {
                it.Frozen = true;
                it.Target = it.Hypothetical;
            }
        }

        LayoutUnit Free()
        {
            LayoutUnit used = gaps;
            foreach (Item it in items)
            {
                used += OuterMain(it, it.Frozen ? it.Target : it.FlexBase);
            }

            return innerMain - used;
        }

        double initialFree = Free().ToDouble();
        while (items.Exists(i => !i.Frozen))
        {
            List<Item> unfrozen = [.. items.Where(i => !i.Frozen)];
            double remaining = Free().ToDouble();
            double sumFactors = unfrozen.Sum(Factor);
            if (sumFactors < 1)
            {
                double scaled = initialFree * sumFactors;
                if (Math.Abs(scaled) < Math.Abs(remaining))
                {
                    remaining = scaled;
                }
            }

            foreach (Item it in unfrozen)
            {
                it.Target = it.FlexBase;
            }

            if (remaining != 0)
            {
                if (grow)
                {
                    foreach (Item it in unfrozen)
                    {
                        it.Target = it.FlexBase + Round(remaining * it.Style.FlexGrow / sumFactors);
                    }
                }
                else
                {
                    double sumScaled = unfrozen.Sum(i => i.Style.FlexShrink * (i.FlexBase - i.MainBp).ToDouble());
                    if (sumScaled > 0)
                    {
                        foreach (Item it in unfrozen)
                        {
                            double scaled = it.Style.FlexShrink * (it.FlexBase - it.MainBp).ToDouble();
                            it.Target = it.FlexBase + Round(remaining * scaled / sumScaled);
                        }
                    }
                }
            }

            // 7.4.5 Fix min/max violations, then freeze according to the total violation.
            LayoutUnit totalViolation = LayoutUnit.Zero;
            var violations = new Dictionary<Item, LayoutUnit>();
            foreach (Item it in unfrozen)
            {
                LayoutUnit clamped = Clamp(it.Target, it.MinMain, it.MaxMain);
                violations[it] = clamped - it.Target;
                totalViolation += clamped - it.Target;
                it.Target = clamped;
            }

            foreach (Item it in unfrozen)
            {
                LayoutUnit v = violations[it];
                if (totalViolation == LayoutUnit.Zero || (totalViolation > LayoutUnit.Zero && v > LayoutUnit.Zero) || (totalViolation < LayoutUnit.Zero && v < LayoutUnit.Zero))
                {
                    it.Frozen = true;
                }
            }
        }
    }

    // ---- 9.4 Cross Size Determination -----------------------------------------------------------------------------

    private void DetermineHypotheticalCrossSize(Item it)
    {
        if (_row)
        {
            LayoutResult result = LayoutItem(it, it.Target, null);
            it.Fragment = result.Fragment;
            it.HypotheticalCross = result.Fragment.Rect.Height;
        }
        else
        {
            it.HypotheticalCross = _columnWrapIntrinsic ? IntrinsicCrossSize(it)
                : it.Box.Kind == BoxKind.Replaced
                ? Sizing.Replaced(it.Box, ItemSpace(null), it.BorderPadding).Width
                : Sizing.Width(it.Box, ItemSpace(null), (_contentWidth - it.Margins.Horizontal).ClampNegativeToZero(), it.BorderPadding, stretch: false);
        }

        it.UsedCross = it.HypotheticalCross;
    }

    /// <summary>While measuring a multi-line column container an item is as wide as its max-content contribution.</summary>
    private static LayoutUnit IntrinsicCrossSize(Item it) =>
        (Sizing.Contribution(it.Box).Max - it.Margins.Horizontal).ClampNegativeToZero();

    private LayoutResult LayoutItem(Item it, LayoutUnit borderWidth, LayoutUnit? forcedHeight) =>
        _block.Independent(it.Box, ItemSpace(forcedHeight, borderWidth), borderWidth);

    /// <summary>
    /// The distance from the margin-box cross-start edge to the baseline. In a row container it is the item's own
    /// baseline (synthesized from the border box when it has none). In a column container the cross axis is the inline
    /// axis of the items, which has no baselines; Chromium synthesizes one from the border box: the line-left border
    /// edge, for first and last baselines alike, in either direction (ADR-0034). Only the placement of the group differs
    /// (first: against the cross-start edge of the line, last: against the cross-end edge). The cross-start edge is the
    /// physical right edge when <c>_crossFlipped</c> (wrap-reverse, or rtl without it).
    /// </summary>
    private LayoutUnit BaselineFromCrossStart(Item it, bool last, LayoutUnit crossSize)
    {
        if (!_row)
        {
            return it.CrossMarginStart + (_crossFlipped ? crossSize : LayoutUnit.Zero);
        }

        Fragment f = it.Fragment!;
        LayoutUnit fromTop = (last ? f.LastBaseline ?? f.Baseline : f.Baseline) ?? f.Rect.Height;
        LayoutUnit fromMarginTop = it.Margins.Top + fromTop;
        return _crossFlipped ? it.Margins.Top + f.Rect.Height + it.Margins.Bottom - fromMarginTop : fromMarginTop;
    }

    /// <summary>9.4 steps 8 and 9: the cross size of each flex line.</summary>
    private void CalculateCrossSizeOfEachFlexLine(Line line, LayoutUnit strut)
    {
        LayoutUnit firstBefore = LayoutUnit.Zero, firstAfter = LayoutUnit.Zero, lastBefore = LayoutUnit.Zero, lastAfter = LayoutUnit.Zero;
        LayoutUnit largest = LayoutUnit.Zero;
        bool anyFirst = false, anyLast = false;
        foreach (Item it in line.Items)
        {
            LayoutUnit outer = it.HypotheticalCross + it.CrossMarginStart + it.CrossMarginEnd;
            bool baselineAligned = !it.AutoCrossStart && !it.AutoCrossEnd;
            if (baselineAligned && it.Align == "baseline")
            {
                LayoutUnit before = BaselineFromCrossStart(it, false, it.HypotheticalCross);
                firstBefore = LayoutUnit.Max(firstBefore, before);
                firstAfter = LayoutUnit.Max(firstAfter, outer - before);
                anyFirst = true;
            }
            else if (baselineAligned && it.Align == "last-baseline")
            {
                LayoutUnit before = BaselineFromCrossStart(it, true, it.HypotheticalCross);
                lastBefore = LayoutUnit.Max(lastBefore, before);
                lastAfter = LayoutUnit.Max(lastAfter, outer - before);
                anyLast = true;
            }
            else
            {
                largest = LayoutUnit.Max(largest, outer);
            }
        }

        if (anyFirst)
        {
            largest = LayoutUnit.Max(largest, firstBefore + firstAfter);
        }

        if (anyLast)
        {
            largest = LayoutUnit.Max(largest, lastBefore + lastAfter);
        }

        line.FirstBefore = firstBefore;
        line.LastAfter = lastAfter;
        largest = LayoutUnit.Max(largest, strut);
        if (!_multiLine)
        {
            largest = DefiniteCross ?? ClampCross(largest);
        }

        line.CrossSize = largest;
    }

    private LayoutUnit ClampCross(LayoutUnit crossContent)
    {
        if (!_row)
        {
            return crossContent;
        }

        LayoutUnit sizing = _style.Border.Vertical + _padding.Vertical;
        LayoutUnit sides = _edges.Vertical;
        LayoutUnit clamped = Sizing.ClampHeight(_box, crossContent + sides, _space.ContainingHeight, sizing, crossContent + sides);
        return (clamped - sides).ClampNegativeToZero();
    }

    /// <summary>9.4 step 15: the cross size of the container.</summary>
    private LayoutUnit DetermineCrossSizeOfContainer(List<Line> lines)
    {
        if (DefiniteCross is { } definite)
        {
            return definite;
        }

        LayoutUnit sum = _crossGap * Math.Max(0, lines.Count - 1);
        foreach (Line line in lines)
        {
            sum += line.CrossSize;
        }

        return ClampCross(_style.SizeContainment ? LayoutUnit.Zero : sum);
    }

    /// <summary>9.4 step 16 and align-content: packs the flex lines of a multi-line container.</summary>
    private void AlignLines(List<Line> lines, LayoutUnit innerCross)
    {
        if (!_multiLine)
        {
            lines[0].CrossPosition = LayoutUnit.Zero;
            return;
        }

        LayoutUnit sum = _crossGap * Math.Max(0, lines.Count - 1);
        foreach (Line line in lines)
        {
            sum += line.CrossSize;
        }

        LayoutUnit free = innerCross - sum;
        (string keyword, bool safe) = ParseAlignment(_style.AlignContent);
        if (keyword is "normal" or "stretch")
        {
            if (free > LayoutUnit.Zero)
            {
                LayoutUnit each = free / lines.Count;
                foreach (Line line in lines)
                {
                    line.CrossSize += each;
                }
            }

            keyword = "flex-start";
            free = LayoutUnit.Zero;
        }

        (LayoutUnit leading, LayoutUnit between) = Distribute(keyword, safe, free, lines.Count, CrossStartIsFlexStart, _crossFlipped, !_row);
        LayoutUnit position = leading;
        foreach (Line line in lines)
        {
            line.CrossPosition = position;
            position += line.CrossSize + _crossGap + between;
        }
    }

    /// <summary>9.4 step 11: stretch auto-sized items to the line (and lay them out again with that definite size).</summary>
    private void DetermineUsedCrossSizeOfEachItem(Item it, Line line)
    {
        LayoutStyle s = it.Style;
        LayoutUnit room = (line.CrossSize - it.CrossMarginStart - it.CrossMarginEnd).ClampNegativeToZero();
        bool crossAuto = (_row ? s.Height : s.Width).IsAuto;
        it.Stretched = it.Align == "stretch" && crossAuto && !it.AutoCrossStart && !it.AutoCrossEnd;
        if (!it.Stretched)
        {
            return;
        }

        if (_row)
        {
            LayoutUnit height = Sizing.ClampHeight(it.Box, room, _definiteContentHeight, it.CrossBp, null);
            it.UsedCross = LayoutUnit.Max(height, it.CrossBp);
            if (it.UsedCross != it.HypotheticalCross)
            {
                it.Fragment = LayoutItem(it, it.Target, it.UsedCross).Fragment;
            }
        }
        else
        {
            it.UsedCross = Sizing.Width(it.Box, ItemSpace(null), room, it.BorderPadding, stretch: true);
        }
    }

    // ---- 9.5 Main-Axis Alignment ----------------------------------------------------------------------------------

    private void MainAxisAlignment(Line line, LayoutUnit innerMain)
    {
        List<Item> items = line.Items;
        LayoutUnit used = _mainGap * Math.Max(0, items.Count - 1);
        int autoCount = 0;
        foreach (Item it in items)
        {
            used += OuterMain(it, it.Target);
            autoCount += (it.AutoMainStart ? 1 : 0) + (it.AutoMainEnd ? 1 : 0);
        }

        LayoutUnit free = innerMain - used;
        LayoutUnit leading = LayoutUnit.Zero, between = LayoutUnit.Zero;
        if (autoCount > 0 && free > LayoutUnit.Zero)
        {
            // 12. Distribute positive free space equally among the auto margins.
            LayoutUnit share = free / autoCount;
            foreach (Item it in items)
            {
                it.MainMarginStart = it.AutoMainStart ? share : it.MainMarginStart;
                it.MainMarginEnd = it.AutoMainEnd ? share : it.MainMarginEnd;
            }
        }
        else
        {
            (string keyword, bool safe) = ParseAlignment(_style.JustifyContent);
            (leading, between) = Distribute(keyword, safe, free, items.Count, MainStartIsFlexStart, _mainReversed, _row);
        }

        LayoutUnit position = leading;
        foreach (Item it in items)
        {
            it.MainPosition = position + it.MainMarginStart;
            position += OuterMain(it, it.Target) + _mainGap + between;
        }
    }

    /// <summary>
    /// The leading space and the space between items for a content-distribution or position keyword (css-align-3 and
    /// css-flexbox-1 8.2). Positions are in the order flex-start to flex-end.
    /// </summary>
    internal static (LayoutUnit Leading, LayoutUnit Between) Distribute(string keyword, bool safe, LayoutUnit free, int count, bool startIsFlexStart, bool flexStartIsHigh, bool horizontalAxis)
    {
        LayoutUnit zero = LayoutUnit.Zero;
        LayoutUnit At(bool end) => end ? free : zero;
        LayoutUnit leading = zero, between = zero;
        bool overflowAware = true;
        switch (keyword)
        {
            case "flex-end":
                leading = free;
                break;
            case "start" or "self-start":
                leading = At(!startIsFlexStart);
                break;
            case "end" or "self-end":
                leading = At(startIsFlexStart);
                break;
            case "left":
                leading = horizontalAxis ? At(flexStartIsHigh) : At(!startIsFlexStart);
                break;
            case "right":
                leading = horizontalAxis ? At(!flexStartIsHigh) : At(startIsFlexStart);
                break;
            case "center":
                leading = free / 2;
                break;
            case "space-between":
                if (free > zero && count > 1)
                {
                    between = free / (count - 1);
                }

                overflowAware = false;
                break;
            case "space-around":
                if (free > zero && count > 0)
                {
                    between = free / count;
                    leading = between / 2;
                }
                else
                {
                    // css-align-3: the fallback is safe center, which starts at the start edge when the items overflow.
                    leading = free > zero ? free / 2 : zero;
                }

                break;
            case "space-evenly":
                if (free > zero && count > 0)
                {
                    between = free / (count + 1);
                    leading = between;
                }
                else
                {
                    leading = free > zero ? free / 2 : zero;
                }

                break;
            default:
                overflowAware = false;
                break;
        }

        if (safe && overflowAware && free < zero && between == zero)
        {
            leading = startIsFlexStart ? zero : free;
        }

        return (leading, between);
    }

    // ---- 9.6 Cross-Axis Alignment ---------------------------------------------------------------------------------

    private void CrossAxisAlignment(Line line)
    {
        foreach (Item it in line.Items)
        {
            LayoutUnit outer = it.UsedCross + it.CrossMarginStart + it.CrossMarginEnd;
            LayoutUnit free = line.CrossSize - outer;
            bool autoMargin = it.AutoCrossStart || it.AutoCrossEnd;
            LayoutUnit offset = LayoutUnit.Zero;
            if (autoMargin)
            {
                if (free > LayoutUnit.Zero)
                {
                    LayoutUnit share = free / ((it.AutoCrossStart ? 1 : 0) + (it.AutoCrossEnd ? 1 : 0));
                    it.CrossMarginStart = it.AutoCrossStart ? share : it.CrossMarginStart;
                    it.CrossMarginEnd = it.AutoCrossEnd ? share : it.CrossMarginEnd;
                }
            }
            else if (it.Align == "baseline")
            {
                offset = line.FirstBefore - BaselineFromCrossStart(it, false, it.UsedCross);
            }
            else if (it.Align == "last-baseline")
            {
                offset = line.CrossSize - line.LastAfter - BaselineFromCrossStart(it, true, it.UsedCross);
            }
            else
            {
                string keyword = it.Align is "baseline" or "last-baseline" or "stretch" ? "flex-start" : it.Align;
                (offset, _) = Distribute(keyword, it.AlignSafe, free, 1, CrossStartIsFlexStart, _crossFlipped, !_row);
            }

            it.CrossPosition = line.CrossPosition + offset + it.CrossMarginStart;
        }
    }
}
