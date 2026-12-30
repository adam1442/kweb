using Kweb.Layout.Block;
using Kweb.Layout.Boxes;

namespace Kweb.Layout.Grid;

/// <summary>
/// css-grid-1 11.1 Grid Sizing Algorithm and 10 Alignment: sizes the columns, then the rows, aligns the tracks, lays the items out
/// in their grid areas and builds the container fragment. Placement is <see cref="GridPlacer"/>, track sizing <see cref="TrackSizer"/>.
/// </summary>
internal sealed class GridAlgorithm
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
    private readonly bool _rtl;
    private readonly Dictionary<GridItem, (LayoutUnit Area, Fragment Fragment)> _probes = [];
    private readonly double[][] _start = new double[2][];
    private readonly double[][] _size = new double[2][];
    private GridSetup _grid = null!;

    public GridAlgorithm(BlockLayout block, LayoutBox box, ConstraintSpace space, LayoutUnit width, BoxStrut padding, LayoutUnit barWidth, LayoutUnit barHeight, BoxStrut edges, LayoutUnit? definiteHeight)
    {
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
        _rtl = _style.Rtl;
    }

    private static LayoutUnit Round(double pixels) => LayoutUnit.FromRaw((int)Math.Round(pixels * 64, MidpointRounding.AwayFromZero));

    public LayoutResult Run()
    {
        double columnGap = _style.ColumnGap.Resolve(_contentWidth)?.ToDouble() ?? 0;
        // A percentage row gap of a container with an indefinite height is 0 in the first pass and resolves against the height of that pass in the second.
        double rowGap = _style.RowGap.Resolve(_definiteContentHeight ?? LayoutUnit.Zero)?.ToDouble() ?? 0;

        // The inner height limits of an automatic height (min-height and max-height), for repeat() and for the sizing steps that redo with them.
        LayoutUnit minInner = (Sizing.ClampHeight(_box, LayoutUnit.Zero, _space.ContainingHeight, _edges.Vertical, null) - _edges.Vertical).ClampNegativeToZero();
        LayoutUnit maxBorder = Sizing.ClampHeight(_box, LayoutUnit.MaxValue, _space.ContainingHeight, _edges.Vertical, null);
        double? maxInner = maxBorder == LayoutUnit.MaxValue ? null : (maxBorder - _edges.Vertical).ClampNegativeToZero().ToDouble();
        double? minInnerOrNull = minInner > LayoutUnit.Zero ? minInner.ToDouble() : null;

        _grid = GridSetup.Create(_box, [
            new AxisInput(_contentWidth.ToDouble(), null, null, columnGap),
            new AxisInput(_definiteContentHeight?.ToDouble(), minInnerOrNull, maxInner, rowGap)]);
        string? unsupported = _grid.Style.Columns.Unsupported ?? _grid.Style.Rows.Unsupported;
        if (unsupported is not null)
        {
            _block.ReportGrid(unsupported == "subgrid" ? "KWEB2310:subgrid-not-supported" : "KWEB2311:masonry-not-supported");
        }

        // 11.1 step 1: columns.
        (List<Track> columns, double[] columnGaps) = _grid.BuildTracks(0, _contentWidth.ToDouble(), columnGap);
        var columnSizer = new TrackSizer(columns, columnGaps, [.. _grid.Items.Select(i => GridIntrinsic.ColumnItem(i, columns, columnGaps))], SizingMode.Definite, _contentWidth.ToDouble());
        columnSizer.Run();
        if (StretchesAutoTracks(_style.JustifyContent))
        {
            columnSizer.StretchAutoTracks(_contentWidth.ToDouble());
        }

        PlaceTracks(0, columns, columnGaps, _contentWidth.ToDouble(), _style.JustifyContent);

        // 11.1 step 2: rows, using the column sizes to find the inline size of the items.
        ComputeBaselineShims();
        LayoutUnit contentHeight;
        List<Track> rows;
        double[] rowGaps;
        if (_definiteContentHeight is { } fixedHeight)
        {
            (rows, rowGaps) = SizeRows(SizingMode.Definite, fixedHeight.ToDouble(), rowGap, fixedHeight.ToDouble());
            contentHeight = fixedHeight;
        }
        else
        {
            (rows, rowGaps) = SizeRows(SizingMode.Indefinite, 0, rowGap, null);
            double total = rows.Sum(t => t.Base) + rowGaps.Sum();
            double clamped = Math.Max(minInner.ToDouble(), maxInner is { } m ? Math.Min(total, m) : total);
            bool percentRows = _grid.Style.Rows.HasPercentage || _grid.Style.AutoRows.Any(HasPercentage);
            double secondGap = _style.RowGap.HasPercent ? _style.RowGap.Resolve(Round(clamped))?.ToDouble() ?? rowGap : rowGap;
            if (Math.Abs(clamped - total) > 1e-6 || percentRows || Math.Abs(secondGap - rowGap) > 1e-6)
            {
                // 11.6 and 11.7: redo with the clamped inner size as the (now definite) available space; percentage rows, which
                // behaved as auto while the height was indefinite, now resolve against that height (second pass, 11.1 note).
                (rows, rowGaps) = SizeRows(SizingMode.Definite, clamped, secondGap, percentRows ? clamped : null);
            }

            contentHeight = Round(clamped);
        }

        PlaceTracks(1, rows, rowGaps, contentHeight.ToDouble(), _style.AlignContent);
        return BuildResult(contentHeight);
    }

    private static bool HasPercentage(TrackSize t) => HasPercentage(t.Min) || HasPercentage(t.Max);

    private static bool HasPercentage(Breadth b) => b.Kind is BreadthKind.Fixed or BreadthKind.FitContent && b.Size.HasPercent;

    private (List<Track> Tracks, double[] Gaps) SizeRows(SizingMode mode, double available, double gap, double? basis)
    {
        (List<Track> rows, double[] gaps) = _grid.BuildTracks(1, basis, gap);
        var sizer = new TrackSizer(rows, gaps, [.. _grid.Items.Select(i => RowItem(i, rows, gaps))], mode, available);
        sizer.Run();
        if (mode == SizingMode.Definite && StretchesAutoTracks(_style.AlignContent))
        {
            sizer.StretchAutoTracks(available);
        }

        return (rows, gaps);
    }

    private static bool StretchesAutoTracks(string contentAlignment) => contentAlignment.Split(' ')[0] is "normal" or "stretch";

    // ---- 10.? Alignment of the tracks (justify-content, align-content) --------------------------------------------------

    private void PlaceTracks(int axis, List<Track> tracks, double[] gaps, double containerSize, string alignment)
    {
        double used = tracks.Sum(t => t.Base) + gaps.Sum();
        double free = containerSize - used;
        (string keyword, bool safe) = Flex.FlexAlgorithm.ParseAlignment(alignment);
        List<int> real = [.. Enumerable.Range(0, tracks.Count).Where(i => !tracks[i].Collapsed)];
        double offset = 0, spacing = 0;
        int n = real.Count;
        bool Rtl() => axis == 0 && _rtl;
        string position = keyword switch
        {
            "left" => axis == 0 ? (Rtl() ? "end" : "start") : "start",
            "right" => axis == 0 ? (Rtl() ? "start" : "end") : "start",
            "flex-start" or "start" or "self-start" or "normal" or "stretch" or "baseline" => "start",
            "flex-end" or "end" or "self-end" or "last-baseline" => "end",
            _ => keyword,
        };
        if (position is "space-between" or "space-around" or "space-evenly")
        {
            if (free <= 0 || n == 0)
            {
                // The fallback alignments: start for space-between, safe center for the others.
                position = position == "space-between" ? "start" : "safe-center";
            }
            else
            {
                (offset, spacing) = position switch
                {
                    "space-between" => n > 1 ? (0.0, free / (n - 1)) : (0.0, 0.0),
                    "space-around" => (free / n / 2, free / n),
                    _ => (free / (n + 1), free / (n + 1)),
                };
                position = "done";
            }
        }

        switch (position)
        {
            case "end":
                offset = safe && free < 0 ? 0 : free;
                break;
            case "center":
                offset = safe && free < 0 ? 0 : free / 2;
                break;
            case "safe-center":
                offset = Math.Max(0, free / 2);
                break;
        }

        _start[axis] = new double[tracks.Count];
        _size[axis] = new double[tracks.Count];
        double at = offset;
        for (int i = 0; i < tracks.Count; i++)
        {
            _start[axis][i] = at;
            _size[axis][i] = tracks[i].Base;
            at += tracks[i].Base;
            if (i < gaps.Length)
            {
                at += gaps[i] + (!tracks[i].Collapsed && !tracks[i + 1].Collapsed ? spacing : 0);
            }
        }
    }

    private double AreaStart(GridItem it, int axis) => _start[axis][it.Start[axis]];

    private double AreaSize(GridItem it, int axis) => _start[axis][it.End(axis) - 1] + _size[axis][it.End(axis) - 1] - _start[axis][it.Start[axis]];

    private LayoutUnit AreaWidth(GridItem it) => Round(AreaSize(it, 0));

    // ---- self alignment ----------------------------------------------------------------------------------------------------

    /// <summary>The effective self-alignment keyword of an item in one axis: start, end, center, stretch, baseline or last-baseline.</summary>
    private (string Keyword, bool Safe) SelfAlignment(GridItem it, bool inlineAxis)
    {
        string value = inlineAxis ? it.Placement.JustifySelf : it.Style.AlignSelf;
        if (value == "auto")
        {
            value = inlineAxis ? _grid.Style.JustifyItems : _style.AlignItems;
        }

        (string keyword, bool safe) = Flex.FlexAlgorithm.ParseAlignment(value);
        // css-grid-1 6.2: replaced items behave as start. An item with a preferred aspect ratio is stretched in the inline axis only while
        // the block axis is normal too; an explicit block-axis alignment makes the width follow from the ratio instead (observed in Chromium).
        bool replaced = it.Box.Kind == BoxKind.Replaced;
        bool ratioItem = !replaced && it.Style.AspectRatio is > 0;
        keyword = keyword switch
        {
            "normal" => replaced || (ratioItem && inlineAxis && !IsNormal(it, false)) ? "start" : "stretch",
            "flex-start" or "start" => "start",
            "flex-end" or "end" => "end",
            "self-start" => inlineAxis && it.Style.Rtl != _rtl ? "end" : "start",
            "self-end" => inlineAxis && it.Style.Rtl != _rtl ? "start" : "end",
            "left" => inlineAxis ? (_rtl ? "end" : "start") : "start",
            "right" => inlineAxis ? (_rtl ? "start" : "end") : "start",
            "center" or "stretch" or "baseline" or "last-baseline" => keyword,
            _ => "start",
        };
        return (keyword, safe);
    }

    /// <summary>Whether the self-alignment of an item in one axis is the keyword <c>normal</c> (after <c>auto</c> resolved to the container's value).</summary>
    private bool IsNormal(GridItem it, bool inlineAxis)
    {
        string value = inlineAxis ? it.Placement.JustifySelf : it.Style.AlignSelf;
        if (value == "auto")
        {
            value = inlineAxis ? _grid.Style.JustifyItems : _style.AlignItems;
        }

        return Flex.FlexAlgorithm.ParseAlignment(value).Keyword == "normal";
    }

    private static LayoutUnit AlignOffset(string keyword, bool safe, LayoutUnit free) => keyword switch
    {
        "end" or "last-baseline" => safe && free < LayoutUnit.Zero ? LayoutUnit.Zero : free,
        "center" => safe && free < LayoutUnit.Zero ? LayoutUnit.Zero : free / 2,
        _ => LayoutUnit.Zero,
    };

    // ---- item layout ----------------------------------------------------------------------------------------------------

    /// <summary>The used border-box width of an item in a grid area of the given width (css-grid-1 6.2 stretch, css-align-3).</summary>
    private LayoutUnit UsedWidth(GridItem it, LayoutUnit area)
    {
        LayoutStyle s = it.Style;
        BoxStrut bp = s.Border + Sizing.Padding(it.Box, area);
        BoxStrut margins = Sizing.Margins(it.Box, area);
        LayoutUnit available = (area - margins.Horizontal).ClampNegativeToZero();
        (string keyword, _) = SelfAlignment(it, true);
        bool stretch = keyword == "stretch" && !s.MarginLeft.IsAuto && !s.MarginRight.IsAuto;
        var space = new ConstraintSpace(area, null);
        if (it.Box.Kind == BoxKind.Replaced)
        {
            return stretch && s.Width.IsAuto ? LayoutUnit.Max(available, bp.Horizontal) : Sizing.Replaced(it.Box, space, bp).Width;
        }

        return Sizing.Width(it.Box, space, available, bp, stretch);
    }

    /// <summary>Lays an item out at its used width without a forced height (the block size its content asks for).</summary>
    private Fragment Probe(GridItem it, LayoutUnit area)
    {
        if (_probes.TryGetValue(it, out var cached) && cached.Area == area)
        {
            return cached.Fragment;
        }

        LayoutUnit width = UsedWidth(it, area);
        Fragment fragment = _block.Independent(it.Box, new ConstraintSpace(area, null) { ForcedWidth = it.Box.Kind == BoxKind.Replaced ? width : null }, width).Fragment;
        _probes[it] = (area, fragment);
        return fragment;
    }

    private SizingItem RowItem(GridItem it, List<Track> rows, double[] gaps)
    {
        List<Track> spanned = rows.GetRange(it.Start[1], it.Span[1]);
        bool autoMinimum = !it.Style.IsScrollContainer && spanned.Any(t => t.MinKind == BreadthKind.Auto)
            && (spanned.Count == 1 || !spanned.Any(t => t.IsFlex));
        LayoutUnit Area() => AreaWidth(it);
        double Content() => (Probe(it, Area()).Rect.Height + Sizing.Margins(it.Box, Area()).Vertical).ToDouble() + it.ShimStart + it.ShimEnd;
        double Minimum()
        {
            LayoutStyle s = it.Style;
            bool automatic = s.Height.Kind is SizeKind.Auto or SizeKind.Stretch or SizeKind.FitContent || s.Height.HasPercent;
            if (!automatic)
            {
                return Content();
            }

            LayoutUnit sides = (s.Border + Sizing.Padding(it.Box, Area())).Vertical;
            LayoutUnit margins = Sizing.Margins(it.Box, Area()).Vertical;
            if (s.MinHeight.Kind == SizeKind.Length && s.MinHeight.Resolve(null) is { } fixedMinimum)
            {
                return (LayoutUnit.Max(Sizing.ToBorderBox(s, fixedMinimum, sides), sides) + margins).ToDouble() + it.ShimStart + it.ShimEnd;
            }

            if (!autoMinimum)
            {
                return (sides + margins).ToDouble() + it.ShimStart + it.ShimEnd;
            }

            // 6.6: with only fixed maximums in the span, the automatic minimum is clamped to what fits the span (never below the box's own sides).
            return GridIntrinsic.FixedSpanLimit(spanned, gaps, it.Start[1]) is { } cap
                ? Math.Max((sides + margins).ToDouble() + it.ShimStart + it.ShimEnd, Math.Min(Content(), cap + (sides + margins).ToDouble() + it.ShimStart + it.ShimEnd))
                : Content();
        }

        return new SizingItem(it.Start[1], it.End(1), Minimum, Content, Content);
    }

    /// <summary>11.5 step 1: baseline-aligned items of a row share a baseline; the shim is extra margin on the start (first) or end (last) side.</summary>
    private void ComputeBaselineShims()
    {
        foreach (bool last in new[] { false, true })
        {
            string wanted = last ? "last-baseline" : "baseline";
            var groups = _grid.Items
                .Where(i => SelfAlignment(i, false).Keyword == wanted && !i.Style.MarginTop.IsAuto && !i.Style.MarginBottom.IsAuto)
                .GroupBy(i => last ? i.End(1) : i.Start[1]);
            foreach (IGrouping<int, GridItem> group in groups)
            {
                var measured = group.Select(i =>
                {
                    Fragment f = Probe(i, AreaWidth(i));
                    BoxStrut m = Sizing.Margins(i.Box, AreaWidth(i));
                    double ascent = (m.Top + (f.Baseline ?? f.Rect.Height)).ToDouble();
                    double descent = (f.Rect.Height - (f.LastBaseline ?? f.Baseline ?? f.Rect.Height) + m.Bottom).ToDouble();
                    return (Item: i, Ascent: ascent, Descent: descent);
                }).ToList();
                double maxAscent = measured.Max(x => x.Ascent), maxDescent = measured.Max(x => x.Descent);
                foreach ((GridItem item, double ascent, double descent) in measured)
                {
                    if (last)
                    {
                        item.ShimEnd = maxDescent - descent;
                    }
                    else
                    {
                        item.ShimStart = maxAscent - ascent;
                    }
                }
            }
        }
    }

    // ---- fragment construction -------------------------------------------------------------------------------------------

    private LayoutResult BuildResult(LayoutUnit contentHeight)
    {
        LayoutStyle s = _style;
        LayoutUnit contentLeft = s.Border.Left + _padding.Left, contentTop = s.Border.Top + _padding.Top;
        var children = new List<Fragment>();
        var placed = new List<(GridItem Item, Fragment Fragment)>();
        foreach (GridItem item in _grid.Items)
        {
            Fragment f = Place(item, contentLeft, contentTop);
            placed.Add((item, f));
            children.Add(f);
        }

        LayoutUnit auto = (s.SizeContainment ? LayoutUnit.Zero : contentHeight) + _edges.Vertical;
        LayoutUnit height = _definiteHeight ?? Sizing.ClampHeight(_box, auto, _space.ContainingHeight, _edges.Vertical, auto);
        var size = new LayoutSize(_width, height);
        for (int i = 0; i < _grid.OutOfFlow.Count; i++)
        {
            children.Add(PositionedChild(_grid.OutOfFlow[i], _grid.PositionedLines[i], contentLeft, contentTop, contentHeight, (height - _edges.Vertical).ClampNegativeToZero()));
        }

        // The grid areas are part of the scrollable overflow; positioned children only when the container is their containing block.
        LayoutUnit rowsEnd = _start[1].Length > 0 ? Round(_start[1][^1] + _size[1][^1]) : LayoutUnit.Zero;
        List<Fragment> overflowChildren = s.Position == "static" ? [.. placed.Select(p => p.Fragment)] : children;
        LayoutRect overflow = BlockLayout.Overflow(_box, size, _padding, _barWidth, _barHeight, overflowChildren, contentTop + LayoutUnit.Max(contentHeight, rowsEnd));
        (LayoutUnit? first, LayoutUnit? last) = ContainerBaselines(placed);
        Fragment container = BlockLayout.Create(_box, size, _padding, [.. children], _barWidth, _barHeight, overflow, first, last);
        var own = default(MarginStrut).Append(Sizing.Margins(_box, _space.ContainingWidth).Bottom);
        return new LayoutResult(container, own, false);
    }

    private Fragment Place(GridItem it, LayoutUnit contentLeft, LayoutUnit contentTop)
    {
        LayoutStyle s = it.Style;
        LayoutUnit areaWidth = AreaWidth(it), areaHeight = Round(AreaSize(it, 1));
        BoxStrut m = Sizing.Margins(it.Box, areaWidth);
        BoxStrut bp = s.Border + Sizing.Padding(it.Box, areaWidth);
        LayoutUnit width = UsedWidth(it, areaWidth);

        // Block axis: stretch fills the area (css-grid-1 6.2), within min-height and max-height. An item with an aspect ratio is only
        // forced to the area height when the block-axis alignment is an explicit stretch (a normal one sizes it from its width).
        (string blockKeyword, bool blockSafe) = SelfAlignment(it, false);
        bool autoTop = s.MarginTop.IsAuto, autoBottom = s.MarginBottom.IsAuto;
        LayoutUnit? forcedHeight = null;
        bool ratio = s.AspectRatio is > 0 && it.Box.Kind != BoxKind.Replaced;
        if (blockKeyword == "stretch" && s.Height.IsAuto && !autoTop && !autoBottom && (!ratio || !IsNormal(it, false)))
        {
            forcedHeight = Sizing.ClampHeight(it.Box, (areaHeight - m.Vertical - LayoutUnit.FromDouble(it.ShimStart + it.ShimEnd)).ClampNegativeToZero(), areaHeight, bp.Vertical, null);
            if (ratio && s.Width.IsAuto && SelfAlignment(it, true).Keyword != "stretch")
            {
                // The block size is definite, so the inline size is transferred through the ratio (css-sizing-4 5.1).
                LayoutUnit available = (areaWidth - m.Horizontal).ClampNegativeToZero();
                width = Sizing.ClampWidth(it.Box, Sizing.WidthFromRatio(s, forcedHeight.Value, bp), areaWidth, available, bp);
            }
        }

        bool replaced = it.Box.Kind == BoxKind.Replaced;
        var space = new ConstraintSpace(areaWidth, areaHeight) { ForcedHeight = forcedHeight, ForcedWidth = replaced ? width : null };
        Fragment f = _block.Independent(it.Box, space, width).Fragment;

        // Inline axis (logical: from the inline-start edge, mirrored for rtl).
        (string inlineKeyword, bool inlineSafe) = SelfAlignment(it, true);
        bool autoStart = _rtl ? s.MarginRight.IsAuto : s.MarginLeft.IsAuto, autoEnd = _rtl ? s.MarginLeft.IsAuto : s.MarginRight.IsAuto;
        LayoutUnit startMargin = _rtl ? m.Right : m.Left, endMargin = _rtl ? m.Left : m.Right;
        LayoutUnit freeInline = areaWidth - f.Rect.Width - startMargin - endMargin;
        LayoutUnit inlineOffset;
        if ((autoStart || autoEnd) && freeInline > LayoutUnit.Zero)
        {
            if (autoStart && autoEnd)
            {
                startMargin += freeInline / 2;
                endMargin += freeInline - (freeInline / 2);
            }
            else if (autoStart)
            {
                startMargin += freeInline;
            }
            else
            {
                endMargin += freeInline;
            }

            inlineOffset = startMargin;
        }
        else
        {
            inlineOffset = startMargin + (autoStart || autoEnd ? LayoutUnit.Zero : AlignOffset(inlineKeyword, inlineSafe, freeInline));
        }

        LayoutUnit logicalStart = Round(AreaStart(it, 0)) + inlineOffset;
        LayoutUnit x = _rtl ? _contentWidth - (logicalStart + f.Rect.Width) : logicalStart;

        // Block axis.
        LayoutUnit top = m.Top, bottom = m.Bottom;
        LayoutUnit freeBlock = areaHeight - f.Rect.Height - top - bottom;
        LayoutUnit blockOffset;
        if ((autoTop || autoBottom) && freeBlock > LayoutUnit.Zero)
        {
            if (autoTop && autoBottom)
            {
                top += freeBlock / 2;
                bottom += freeBlock - (freeBlock / 2);
            }
            else if (autoTop)
            {
                top += freeBlock;
            }
            else
            {
                bottom += freeBlock;
            }

            blockOffset = top;
        }
        else if (blockKeyword == "baseline")
        {
            blockOffset = top + LayoutUnit.FromDouble(it.ShimStart);
        }
        else if (blockKeyword == "last-baseline")
        {
            blockOffset = areaHeight - LayoutUnit.FromDouble(it.ShimEnd) - bottom - f.Rect.Height;
        }
        else
        {
            blockOffset = top + (autoTop || autoBottom ? LayoutUnit.Zero : AlignOffset(blockKeyword, blockSafe, freeBlock));
        }

        LayoutUnit y = Round(AreaStart(it, 1)) + blockOffset;
        var physical = new BoxStrut(top, _rtl ? startMargin : endMargin, bottom, _rtl ? endMargin : startMargin);
        return f.MoveTo(contentLeft + x, contentTop + y, physical);
    }

    private (LayoutUnit? First, LayoutUnit? Last) ContainerBaselines(List<(GridItem Item, Fragment Fragment)> placed)
    {
        if (placed.Count == 0)
        {
            return (null, null);
        }

        // css-grid-1 8.5: the first (last) baseline comes from the first (last) row's first (last) item in grid order.
        int firstRow = placed.Min(p => p.Item.Start[1]), lastRow = placed.Max(p => p.Item.End(1) - 1);
        var inFirst = placed.Where(p => p.Item.Start[1] == firstRow).OrderBy(p => p.Item.Start[0]).ThenBy(p => p.Item.Index).ToList();
        var inLast = placed.Where(p => p.Item.End(1) - 1 == lastRow).OrderBy(p => p.Item.Start[0]).ThenBy(p => p.Item.Index).ToList();
        (GridItem fi, Fragment ff) = inFirst.FirstOrDefault(p => SelfAlignment(p.Item, false).Keyword == "baseline") is { Item: not null } b ? b : inFirst[0];
        (GridItem li, Fragment lf) = inLast.FirstOrDefault(p => SelfAlignment(p.Item, false).Keyword == "last-baseline") is { Item: not null } lb ? lb : inLast[^1];
        _ = fi;
        _ = li;
        return (ff.Rect.Y + (ff.Baseline ?? ff.Rect.Height), lf.Rect.Y + (lf.LastBaseline ?? lf.Baseline ?? lf.Rect.Height));
    }

    /// <summary>
    /// css-grid-1 9.2 and 9.3: the containing block of a positioned child is its grid area when the grid container is positioned (a
    /// line that is auto or outside the implicit grid is the padding edge); otherwise the child is laid out as a sole item of the
    /// content box. Insets belong to prompt 13: only the static position, aligned by the self-alignment properties, is computed.
    /// </summary>
    private Fragment PositionedChild(LayoutBox child, (int? Start, int? End)[] lines, LayoutUnit contentLeft, LayoutUnit contentTop, LayoutUnit contentHeight, LayoutUnit finalContentHeight)
    {
        if (_style.Position == "static")
        {
            return StaticPosition(child, contentLeft, contentTop, LayoutUnit.Zero, _contentWidth, LayoutUnit.Zero, contentHeight, _definiteContentHeight);
        }

        LayoutUnit paddingInlineStart = _rtl ? _padding.Right : _padding.Left, paddingInlineEnd = _rtl ? _padding.Left : _padding.Right;
        (LayoutUnit inlineStart, LayoutUnit inlineEnd) = AreaEdges(0, lines[0], -paddingInlineStart, _contentWidth + paddingInlineEnd);
        (LayoutUnit blockStart, LayoutUnit blockEnd) = AreaEdges(1, lines[1], -_padding.Top, finalContentHeight + _padding.Bottom);
        LayoutUnit areaWidth = (inlineEnd - inlineStart).ClampNegativeToZero(), areaHeight = (blockEnd - blockStart).ClampNegativeToZero();
        return StaticPosition(child, contentLeft, contentTop, inlineStart, areaWidth, blockStart, areaHeight, areaHeight);
    }

    private (LayoutUnit Start, LayoutUnit End) AreaEdges(int axis, (int? Start, int? End) lines, LayoutUnit paddingStart, LayoutUnit paddingEnd)
    {
        double[] starts = _start[axis], sizes = _size[axis];
        LayoutUnit At(int line, bool endSide) => starts.Length == 0
            ? LayoutUnit.Zero
            : Round(endSide ? (line > 0 ? starts[line - 1] + sizes[line - 1] : starts[0]) : (line < starts.Length ? starts[line] : starts[^1] + sizes[^1]));
        return (lines.Start is { } a ? At(a, false) : paddingStart, lines.End is { } b ? At(b, true) : paddingEnd);
    }

    private Fragment StaticPosition(LayoutBox child, LayoutUnit contentLeft, LayoutUnit contentTop, LayoutUnit areaX, LayoutUnit areaWidth, LayoutUnit areaY, LayoutUnit areaHeight, LayoutUnit? definiteHeight)
    {
        Fragment f = _block.OutOfFlow(child, new ConstraintSpace(areaWidth, definiteHeight), LayoutUnit.Zero, LayoutUnit.Zero);
        var item = new GridItem(child, 0);
        LayoutUnit outerWidth = f.Rect.Width + f.Margin.Horizontal, outerHeight = f.Rect.Height + f.Margin.Vertical;
        (string inlineKeyword, bool inlineSafe) = SelfAlignment(item, true);
        (string blockKeyword, bool blockSafe) = SelfAlignment(item, false);
        LayoutUnit inlineOffset = areaX + AlignOffset(inlineKeyword == "stretch" ? "start" : inlineKeyword, inlineSafe, areaWidth - outerWidth);
        LayoutUnit blockOffset = areaY + AlignOffset(blockKeyword == "stretch" ? "start" : blockKeyword, blockSafe, areaHeight - outerHeight);
        LayoutUnit x = _rtl ? _contentWidth - inlineOffset - outerWidth : inlineOffset;
        return f.MoveTo(contentLeft + x + f.Margin.Left, contentTop + blockOffset + f.Margin.Top, f.Margin);
    }
}
