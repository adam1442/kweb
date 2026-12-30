using System.Collections.Immutable;
using Kweb.Layout.Boxes;
using Kweb.Layout.Inline;

namespace Kweb.Layout.Block;

/// <summary>Block formatting contexts (CSS 2.1 9.4.1, 9.5, 10).</summary>
internal sealed partial class BlockLayout(List<string> diagnostics, Text.ITextShaper? shaper)
{
    /// <summary>Position of the box being laid out inside its block formatting context.</summary>
    internal readonly record struct BfcPosition(ExclusionSpace Exclusions, LayoutUnit X, LayoutUnit Y);

    public static bool IsFormattingContext(LayoutBox box) => box.Kind == BoxKind.Replaced || box.IsFloating || box.Style.IsOutOfFlow || box.Style.IsFlexItem || box.Style.IsGridItem
        || box.Style.IsScrollContainer || box.Style.LayoutContainment || box.Style.PaintContainment || box.Style.SizeContainment
        || box.Style.Display is not ("block" or "list-item" or "block flow" or "inline" or "contents");

    /// <summary>Whether an inline formatting context would create at least one line box (CSS 2.1 9.4.2).</summary>
    private static bool HasLineContent(LayoutBox box) => box.Children.Any(c => c.IsInFlow && c.Kind switch
    {
        BoxKind.Text => c.Style.PreservesWhiteSpace || c.Text!.Any(ch => ch is not (' ' or '\t' or '\r' or '\f' or '\n') || (ch == '\n' && c.Style.PreservesNewlines)),
        BoxKind.Inline => HasLineContent(c) || HasInlineEdges(c),
        BoxKind.WordBreak => false,
        _ => true,
    });

    private static bool HasInlineEdges(LayoutBox box)
    {
        LayoutStyle s = box.Style;
        static bool NonZero(CssSize size) => size.Px != 0 || size.Percent != 0 || size.Calc is not null;
        return s.Border.Horizontal != LayoutUnit.Zero || NonZero(s.PaddingLeft) || NonZero(s.PaddingRight) || NonZero(s.MarginLeft) || NonZero(s.MarginRight);
    }

    private static bool ZeroOrAuto(CssSize size) => size.Kind != SizeKind.Length || (size.Px == 0 && size.Percent == 0 && size.Calc is null);

    /// <summary>Whether the top and bottom margins of a box are adjoining, ignoring clearance (CSS 2.1 8.3.1).</summary>
    private static bool CollapsesThrough(LayoutBox box) => box.CollapsesThroughCache ??= ComputeCollapsesThrough(box);

    private static bool ComputeCollapsesThrough(LayoutBox box)
    {
        LayoutStyle s = box.Style;
        if (IsFormattingContext(box) || s.Border.Vertical != LayoutUnit.Zero || !ZeroOrAuto(s.MinHeight) || !ZeroOrAuto(s.Height)
            || !ZeroOrAuto(s.PaddingTop) || !ZeroOrAuto(s.PaddingBottom) || (s.AspectRatio is not null && s.Height.IsAuto))
        {
            return false;
        }

        return box.ChildrenAreInline ? !HasLineContent(box) : box.Children.All(c => !c.IsInFlow || CollapsesThrough(c));
    }

    private static bool StartCollapses(LayoutBox box, BoxStrut padding) =>
        !IsFormattingContext(box) && box.Style.Border.Top == LayoutUnit.Zero && padding.Top == LayoutUnit.Zero;

    /// <summary>
    /// Collects the margins adjoining the top of <paramref name="box"/>: its own, and through first children those of
    /// descendants. The walk stops where clearance will separate them (CSS 2.1 9.5.2).
    /// </summary>
    private static MarginStrut StartMargins(LayoutBox box, MarginStrut strut, LayoutUnit cbWidth, ExclusionSpace exclusions, LayoutUnit baseY, ClearSides floatsSeen, ref bool separated)
    {
        strut = strut.Append(box.Style.MarginTop.ResolveOrZero(cbWidth));
        BoxStrut padding = Sizing.Padding(box, cbWidth);
        if (!StartCollapses(box, padding) || box.ChildrenAreInline)
        {
            return strut;
        }

        BoxStrut margins = Sizing.Margins(box, cbWidth);
        var metrics = new ConstraintSpace(cbWidth, null);
        LayoutUnit width = Sizing.Width(box, metrics, cbWidth - margins.Horizontal, box.Style.Border + padding, stretch: true);
        LayoutUnit inner = (width - box.Style.Border.Horizontal - padding.Horizontal).ClampNegativeToZero();
        foreach (LayoutBox child in box.Children)
        {
            if (child.IsFloating)
            {
                floatsSeen |= child.Style.Float == FloatSide.Left ? ClearSides.Left : ClearSides.Right;
                continue;
            }

            if (child.Style.IsOutOfFlow)
            {
                continue;
            }

            if (child.Style.Clear != ClearSides.None)
            {
                LayoutUnit hypothetical = baseY + strut.Append(child.Style.MarginTop.ResolveOrZero(inner)).Sum;
                if ((child.Style.Clear & floatsSeen) != 0 || exclusions.ClearBottom(child.Style.Clear) > hypothetical)
                {
                    separated = true;
                    break;
                }
            }

            strut = StartMargins(child, strut, inner, exclusions, baseY, floatsSeen, ref separated);
            if (separated || !CollapsesThrough(child))
            {
                break;
            }

            strut = strut.Append(child.Style.MarginBottom.ResolveOrZero(inner));
        }

        return strut;
    }

    /// <summary>Every margin of a box whose margins collapse through it.</summary>
    private static MarginStrut ThroughMargins(LayoutBox box, MarginStrut strut, LayoutUnit cbWidth)
    {
        strut = strut.Append(box.Style.MarginTop.ResolveOrZero(cbWidth)).Append(box.Style.MarginBottom.ResolveOrZero(cbWidth));
        if (!box.ChildrenAreInline)
        {
            foreach (LayoutBox child in box.Children.Where(c => c.IsInFlow))
            {
                strut = ThroughMargins(child, strut, cbWidth);
            }
        }

        return strut;
    }

    /// <summary>Lays out a box that establishes its own formatting context at a given border-box width.</summary>
    public LayoutResult Independent(LayoutBox box, ConstraintSpace space, LayoutUnit width) =>
        Layout(box, space, width, new BfcPosition(new ExclusionSpace(), LayoutUnit.Zero, LayoutUnit.Zero));

    /// <summary>Lays out one box whose border-box width the parent has decided.</summary>
    private LayoutResult Layout(LayoutBox box, ConstraintSpace space, LayoutUnit width, BfcPosition bfc)
    {
        LayoutStyle s = box.Style;
        BoxStrut padding = Sizing.Padding(box, space.ContainingWidth);
        if (box.Kind == BoxKind.Replaced)
        {
            LayoutSize size = Sizing.Replaced(box, space, s.Border + padding);
            size = new LayoutSize(space.ForcedWidth ?? size.Width, space.ForcedHeight ?? size.Height);
            return new LayoutResult(Create(box, size, padding, [], LayoutUnit.Zero, LayoutUnit.Zero, new LayoutRect(s.Border.Left, s.Border.Top, size.Width - s.Border.Horizontal, size.Height - s.Border.Vertical), null), default, false);
        }

        LayoutUnit bar = s.ScrollbarWidth;
        bool vertical = s.OverflowY == OverflowMode.Scroll;
        bool horizontal = s.OverflowX == OverflowMode.Scroll;
        while (true)
        {
            var exclusions = IsFormattingContext(box) ? new BfcPosition(new ExclusionSpace(), LayoutUnit.Zero, LayoutUnit.Zero) : bfc;
            LayoutResult result = Contents(box, space, width, padding, vertical ? bar : LayoutUnit.Zero, horizontal ? bar : LayoutUnit.Zero, exclusions);
            Fragment f = result.Fragment;
            // overflow:auto adds a scrollbar only when needed, which changes the content box, so lay out again.
            bool needVertical = !vertical && s.OverflowY == OverflowMode.Auto && bar > LayoutUnit.Zero
                && f.ScrollableOverflow.Bottom > f.Rect.Height - s.Border.Bottom - f.HorizontalScrollbarHeight;
            bool needHorizontal = !horizontal && s.OverflowX == OverflowMode.Auto && bar > LayoutUnit.Zero
                && f.ScrollableOverflow.Right > f.Rect.Width - s.Border.Right - f.VerticalScrollbarWidth;
            if (!needVertical && !needHorizontal)
            {
                return result;
            }

            vertical |= needVertical;
            horizontal |= needHorizontal;
        }
    }

    private LayoutResult Contents(LayoutBox box, ConstraintSpace space, LayoutUnit width, BoxStrut padding, LayoutUnit barWidth, LayoutUnit barHeight, BfcPosition bfc)
    {
        LayoutStyle s = box.Style;
        bool isContext = IsFormattingContext(box);
        BoxStrut edges = s.Border + padding + new BoxStrut(LayoutUnit.Zero, barWidth, barHeight, LayoutUnit.Zero);
        LayoutUnit contentWidth = (width - edges.Horizontal).ClampNegativeToZero();
        LayoutUnit contentTop = s.Border.Top + padding.Top;
        LayoutUnit contentLeft = s.Border.Left + padding.Left;

        BoxStrut sizingEdges = s.Border + padding;
        LayoutUnit marginSum = Sizing.Margins(box, space.ContainingWidth).Vertical;
        LayoutUnit? specified = Sizing.BlockValue(box, s.Height, space.ContainingHeight, marginSum, sizingEdges.Vertical);
        LayoutUnit? ratio = specified is null && s.AspectRatio is > 0 ? Sizing.HeightFromRatio(s, width, sizingEdges) : null;
        LayoutUnit? definite = space.ForcedHeight ?? ((specified ?? ratio) is { } h ? LayoutUnit.Max(Sizing.ClampHeight(box, h, space.ContainingHeight, sizingEdges.Vertical, null), edges.Vertical) : null);
        if (s.IsGridContainer)
        {
            return new Kweb.Layout.Grid.GridAlgorithm(this, box, space, width, padding, barWidth, barHeight, edges, definite).Run();
        }

        if (s.IsFlexContainer)
        {
            return FlexContents(box, space, width, padding, barWidth, barHeight, edges, definite);
        }

        var childSpace = new ConstraintSpace(contentWidth, definite is { } d ? (d - edges.Vertical).ClampNegativeToZero() : null);

        var children = new List<Fragment>(box.Children.Count);
        LayoutUnit cursor = contentTop;
        var pending = default(MarginStrut);
        bool atStart = StartCollapses(box, padding);
        bool endBlocked = false;
        bool hasClearance = false;
        LayoutUnit endContent = contentTop;

        LayoutUnit? lineBaseline = null, lastLineBaseline = null;
        if (box.ChildrenAreInline && shaper is not null)
        {
            InlineResult lines = new Inline.InlineLayout(this, shaper, box, childSpace, bfc.Exclusions, bfc.X + contentLeft, bfc.Y + contentTop)
            {
                AnnotationSpace = (padding.Top + (s.Border.Top == LayoutUnit.Zero && !isContext ? space.MarginAbove : LayoutUnit.Zero)).ToDouble(),
            }.Layout();
            children.AddRange(lines.Fragments.Select(f => f.MoveTo(f.Rect.X + contentLeft, f.Rect.Y + contentTop, f.Margin)));
            lineBaseline = lines.FirstBaseline + contentTop;
            lastLineBaseline = lines.LastBaseline + contentTop;
            if (lines.HasLines)
            {
                atStart = false;
                cursor = contentTop + lines.Height;
                endContent = cursor;
            }
        }
        else if (box.ChildrenAreInline)
        {
            if (HasLineContent(box))
            {
                Report("inline-content-not-laid-out");
                atStart = false;
            }

            // Inline layout is not part of block layout; floats and positioned boxes among inline content still take part.
            foreach (LayoutBox child in box.Children.Where(c => !c.IsInFlow))
            {
                children.Add(child.IsFloating
                    ? Float(child, childSpace, bfc, contentLeft, cursor)
                    : OutOfFlow(child, childSpace, contentLeft, cursor));
            }
        }
        else
        {
            foreach (LayoutBox child in box.Children)
            {
                LayoutUnit position = atStart ? cursor : cursor + pending.Sum;
                if (child.Style.IsOutOfFlow)
                {
                    children.Add(OutOfFlow(child, childSpace, contentLeft, position));
                    continue;
                }

                if (child.IsFloating)
                {
                    children.Add(Float(child, childSpace, bfc, contentLeft, position));
                    continue;
                }

                bool through = CollapsesThrough(child);
                BoxStrut margins = Sizing.Margins(child, contentWidth);
                bool separated = false;
                MarginStrut start = StartMargins(child, default, contentWidth, bfc.Exclusions, bfc.Y + position, ClearSides.None, ref separated);
                LayoutUnit top = atStart ? cursor : cursor + pending.Union(start).Sum;
                bool cleared = false;
                if (child.Style.Clear != ClearSides.None)
                {
                    LayoutUnit floats = bfc.Exclusions.ClearBottom(child.Style.Clear);
                    if (floats > bfc.Y + top)
                    {
                        top = floats - bfc.Y;
                        cleared = true;
                    }
                }

                (Fragment fragment, LayoutResult result, LayoutUnit borderTop) = InFlow(child, childSpace with { MarginAbove = atStart ? space.MarginAbove : pending.Union(start).Sum }, bfc, contentLeft, top, margins, s.Rtl, s.TextStyle.Align);
                children.Add(fragment);
                // A box with clearance inside it is not collapsed through: its top and bottom margins no longer adjoin.
                if (through && !result.HasClearance)
                {
                    MarginStrut all = ThroughMargins(child, default, contentWidth);
                    if (cleared)
                    {
                        // The margins of a cleared empty box collapse with following siblings but not with the parent's bottom.
                        cursor = borderTop - start.Sum;
                        pending = all;
                        atStart = false;
                        endBlocked = true;
                        hasClearance = true;
                    }
                    else if (!atStart)
                    {
                        pending = pending.Union(all);
                    }

                    endContent = LayoutUnit.Max(endContent, borderTop);
                }
                else
                {
                    cursor = borderTop + fragment.Rect.Height;
                    pending = result.EndMargin;
                    hasClearance |= cleared || result.HasClearance;
                    atStart = false;
                    endBlocked = false;
                    endContent = cursor + margins.Bottom;
                }
            }
        }

        var own = default(MarginStrut).Append(Sizing.Margins(box, space.ContainingWidth).Bottom);
        bool endCollapses = !isContext && !endBlocked && s.Border.Bottom == LayoutUnit.Zero && padding.Bottom == LayoutUnit.Zero
            && specified is null && ratio is null && ZeroOrAuto(s.MinHeight);
        LayoutUnit contentBottom = cursor;
        if (!atStart)
        {
            if (endCollapses)
            {
                own = own.Union(pending);
            }
            else
            {
                contentBottom += pending.Sum;
            }
        }

        if (isContext && !bfc.Exclusions.IsEmpty)
        {
            // CSS 2.1 10.6.7: a formatting context root grows to contain its floats.
            contentBottom = LayoutUnit.Max(contentBottom, bfc.Exclusions.LowestBottom);
        }

        Fragment? marker = null;
        LayoutUnit markerShift = LayoutUnit.Zero;
        if (box.OutsideMarker is { } markerBox && shaper is not null)
        {
            LayoutUnit at = lineBaseline ?? FirstBaselineOf(children) ?? (contentTop + Inline.InlineLayout.StrutBaseline(shaper, box));
            marker = Inline.InlineLayout.Marker(this, shaper, markerBox, contentLeft, at);
            // Blink UnpositionedListMarker: a marker that rises above the content pushes the content down.
            if (marker.Rect.Y < contentTop && marker.Children.All(c => c.Content?.Symbol is null))
            {
                markerShift = contentTop - marker.Rect.Y;
                for (int i = 0; i < children.Count; i++)
                {
                    Fragment c = children[i];
                    children[i] = c.MoveTo(c.Rect.X, c.Rect.Y + markerShift, c.Margin);
                }

                marker = marker.MoveTo(marker.Rect.X, contentTop, marker.Margin);
                contentBottom = LayoutUnit.Max(contentBottom + markerShift, contentTop + marker.Rect.Height);
                endContent += markerShift;
                lineBaseline += markerShift;
                lastLineBaseline += markerShift;
            }
        }

        LayoutUnit auto = s.SizeContainment ? edges.Vertical : (contentBottom - contentTop).ClampNegativeToZero() + edges.Vertical;
        LayoutUnit height = definite ?? Sizing.ClampHeight(box, auto, space.ContainingHeight, edges.Vertical, auto);
        if (ratio is not null && s.MinHeight.IsAuto && !s.IsScrollContainer)
        {
            // css-sizing-4 automatic minimum size in the ratio-dependent axis.
            height = Sizing.ClampHeight(box, LayoutUnit.Max(height, auto), space.ContainingHeight, edges.Vertical, auto);
        }

        var size = new LayoutSize(width, height);
        LayoutRect overflow = Overflow(box, size, padding, barWidth, barHeight, children, endContent);
        LayoutUnit? baseline = lineBaseline ?? FirstBaselineOf(children);
        LayoutUnit? last = lastLineBaseline ?? children.Select(c => c.LastBaseline is { } b ? c.Rect.Y + b : (LayoutUnit?)null).LastOrDefault(b => b is not null);
        if (marker is not null)
        {
            children.Add(marker);
        }

        if (marker is not null)
        {
            children.Add(marker);
        }

        return new LayoutResult(Create(box, size, padding, [.. children], barWidth, barHeight, overflow, baseline, last), own, hasClearance);
    }

    private static LayoutUnit? FirstBaselineOf(List<Fragment> children) =>
        children.Select(c => c.Baseline is { } b ? c.Rect.Y + b : (LayoutUnit?)null).FirstOrDefault(b => b is not null);

    internal static LayoutRect Overflow(LayoutBox box, LayoutSize size, BoxStrut padding, LayoutUnit barWidth, LayoutUnit barHeight, List<Fragment> children, LayoutUnit endContent)
    {
        LayoutStyle s = box.Style;
        var paddingBox = new LayoutRect(
            s.Border.Left,
            s.Border.Top,
            (size.Width - s.Border.Horizontal - barWidth).ClampNegativeToZero(),
            (size.Height - s.Border.Vertical - barHeight).ClampNegativeToZero());
        LayoutUnit left = paddingBox.X, right = paddingBox.Right, bottom = paddingBox.Bottom;
        foreach (Fragment child in children.SelectMany(Scrollable))
        {
            LayoutRect r = child.IsScrollContainer || child.ContainsPaint
                ? new LayoutRect(child.Rect.X, child.Rect.Y, child.Rect.Width, child.Rect.Height)
                : new LayoutRect(child.Rect.X, child.Rect.Y, child.Rect.Width, child.Rect.Height)
                    .Union(child.ScrollableOverflow.Translate(child.Rect.X, child.Rect.Y));
            // The line box, and so the overflow, includes the end margin of an inline box.
            right = LayoutUnit.Max(right, child.Kind == BoxKind.Inline ? r.Right + child.Margin.Right : r.Right);
            if (s.IsScrollContainer)
            {
                // The end padding follows the child's margin box (a negative margin pulls it in), not its own overflow.
                right = LayoutUnit.Max(right, child.Rect.Right + child.Margin.Right + padding.Right);
            }

            if (s.Rtl)
            {
                // css-overflow-3: the inline-start side of a right-to-left box is the left one, so overflow there is scrollable (to the negative scroll range).
                left = LayoutUnit.Min(left, r.X);
            }

            bottom = LayoutUnit.Max(bottom, r.Bottom);
        }

        if (s.IsScrollContainer && children.Count > 0)
        {
            // css-overflow-3: scroll containers include the end padding after the in-flow content.
            bottom = LayoutUnit.Max(bottom, endContent + padding.Bottom);
        }

        return new LayoutRect(left, paddingBox.Y, right - left, bottom - paddingBox.Y);
    }

    // Culled inline boxes contribute their content; hanging spaces contribute nothing.
    private static IEnumerable<Fragment> Scrollable(Fragment fragment) => fragment.IsHanging ? []
        : fragment.IsCulled ? fragment.Children.SelectMany(Scrollable).Select(c => c.MoveTo(c.Rect.X + fragment.Rect.X, c.Rect.Y + fragment.Rect.Y, c.Margin))
        : [fragment];

    internal static Fragment Create(LayoutBox box, LayoutSize size, BoxStrut padding, ImmutableArray<Fragment> children, LayoutUnit barWidth, LayoutUnit barHeight, LayoutRect overflow, LayoutUnit? baseline, LayoutUnit? lastBaseline = null) => new()
    {
        Element = box.Element,
        Pseudo = box.Pseudo,
        Kind = box.Kind,
        Rect = new LayoutRect(LayoutUnit.Zero, LayoutUnit.Zero, size.Width, size.Height),
        Children = children,
        Baseline = baseline,
        LastBaseline = lastBaseline,
        Border = box.Style.Border,
        Padding = padding,
        VerticalScrollbarWidth = barWidth,
        HorizontalScrollbarHeight = barHeight,
        ScrollableOverflow = overflow,
        IsScrollContainer = box.Style.IsScrollContainer,
        IsFormattingContextRoot = IsFormattingContext(box),
        Isolation = box.Style.Isolation,
        ContainsLayout = box.Style.LayoutContainment,
        ContainsPaint = box.Style.PaintContainment,
    };

    private void ReportUnsupported(LayoutBox box)
    {
        string d = box.Style.Display;
        if (d.Contains("table", StringComparison.Ordinal))
        {
            Report("unsupported-display:" + d);
        }

        if (box.Style.Position != "static")
        {
            Report("unsupported-position:" + box.Style.Position);
        }
    }

    internal void ReportGrid(string diagnostic) => Report(diagnostic);

    private void Report(string diagnostic)
    {
        if (!diagnostics.Contains(diagnostic))
        {
            diagnostics.Add(diagnostic);
        }
    }

    /// <summary>An in-flow block-level child: width, auto margins (CSS 2.1 10.3.3) and position beside floats (9.5).</summary>
    private (Fragment Fragment, LayoutResult Result, LayoutUnit Top) InFlow(LayoutBox child, ConstraintSpace space, BfcPosition bfc, LayoutUnit contentLeft, LayoutUnit top, BoxStrut margins, bool rtl, string parentAlign)
    {
        ReportUnsupported(child);
        LayoutStyle s = child.Style;
        BoxStrut bp = s.Border + Sizing.Padding(child, space.ContainingWidth);
        bool replaced = child.Kind == BoxKind.Replaced;
        LayoutUnit cb = space.ContainingWidth;
        bool avoidsFloats = IsFormattingContext(child) && !bfc.Exclusions.IsEmpty;
        LayoutUnit lineLeft = bfc.X + contentLeft;
        LayoutUnit probe = LayoutUnit.FromRaw(1);
        while (true)
        {
            LayoutUnit left = lineLeft, right = lineLeft + cb;
            bool beside = false;
            LayoutUnit next = LayoutUnit.MaxValue;
            if (avoidsFloats)
            {
                var band = bfc.Exclusions.Band(bfc.Y + top, probe, lineLeft, lineLeft + cb);
                beside = band.HasFloats;
                next = band.NextBottom;

                // Margins may overlap floats; the border box may not.
                left = LayoutUnit.Max(lineLeft + margins.Left, band.Left) - margins.Left;
                right = LayoutUnit.Min(lineLeft + cb - margins.Right, band.Right) + margins.Right;
            }

            LayoutUnit room = right - left;
            LayoutUnit available = room - margins.Horizontal;
            LayoutUnit width = replaced
                ? Sizing.Replaced(child, space, bp).Width
                : Sizing.Width(child, space, available, bp, stretch: true);
            if (beside && width > available.ClampNegativeToZero())
            {
                top = next - bfc.Y;
                continue;
            }

            // CSS 2.1 10.3.3: resolve auto margins; over-constrained values give up the end side.
            bool autoLeft = s.MarginLeft.IsAuto, autoRight = s.MarginRight.IsAuto;
            LayoutUnit free = room - width - margins.Horizontal;
            LayoutUnit marginLeft = margins.Left, marginRight = margins.Right;
            if (autoLeft && autoRight)
            {
                marginLeft = (free / 2).ClampNegativeToZero();
                marginRight = free - marginLeft;
            }
            else if (autoLeft && free > LayoutUnit.Zero)
            {
                marginLeft = free;
            }
            else if (autoRight && free > LayoutUnit.Zero)
            {
                marginRight = free;
            }
            else if (rtl)
            {
                marginLeft = room - width - marginRight;
            }
            else
            {
                marginRight = room - width - marginLeft;
            }

            // text-align: -webkit-* of the containing block moves block children whose inline margins are not auto
            // (Blink WebkitTextAlignAndJustifySelfOffset).
            LayoutUnit shift = autoLeft || autoRight ? LayoutUnit.Zero : parentAlign switch
            {
                "-webkit-center" => free.ClampNegativeToZero() / 2,
                "-webkit-right" when !rtl => free.ClampNegativeToZero(),
                "-webkit-left" when rtl => free.ClampNegativeToZero(),
                _ => LayoutUnit.Zero,
            };

            // The containing block's direction decides which side is the start.
            LayoutUnit x = left - bfc.X + (rtl ? room - width - marginRight - shift : marginLeft + shift);
            var position = new BfcPosition(bfc.Exclusions, bfc.X + x, bfc.Y + top);
            LayoutResult result = Layout(child, space, width, position);
            if (avoidsFloats && result.Fragment.Rect.Height > probe)
            {
                var band = bfc.Exclusions.Band(bfc.Y + top, result.Fragment.Rect.Height, lineLeft, lineLeft + cb);
                if (band.HasFloats && (bfc.X + x < band.Left || bfc.X + x + width > band.Right))
                {
                    probe = result.Fragment.Rect.Height;
                    continue;
                }
            }

            // Chromium reports the specified value of an over-constrained margin; an auto margin reaches the containing
            // block edge, also when floats narrow the space (csswg-drafts#9174).
            var used = new BoxStrut(
                margins.Top,
                autoRight ? cb - (x - contentLeft) - width : margins.Right,
                margins.Bottom,
                autoLeft ? x - contentLeft : margins.Left);
            return (result.Fragment.MoveTo(x, top, used), result, top);
        }
    }

    /// <summary>CSS 2.1 9.5.1 and 10.3.5: a float is shrink-to-fit and placed by the exclusion space of its context.</summary>
    internal Fragment Float(LayoutBox child, ConstraintSpace space, BfcPosition bfc, LayoutUnit contentLeft, LayoutUnit y)
    {
        ReportUnsupported(child);
        BoxStrut margins = Sizing.Margins(child, space.ContainingWidth);
        BoxStrut bp = child.Style.Border + Sizing.Padding(child, space.ContainingWidth);
        LayoutUnit width = child.Kind == BoxKind.Replaced
            ? Sizing.Replaced(child, space, bp).Width
            : Sizing.Width(child, space, space.ContainingWidth - margins.Horizontal, bp, stretch: false);
        Fragment fragment = Independent(child, space, width).Fragment;
        LayoutUnit left = bfc.X + contentLeft;
        LayoutUnit minTop = LayoutUnit.Max(bfc.Y + y, bfc.Exclusions.ClearBottom(child.Style.Clear));
        var outer = new LayoutSize(fragment.Rect.Width + margins.Horizontal, fragment.Rect.Height + margins.Vertical);
        LayoutPoint at = bfc.Exclusions.Place(child.Style.Float, outer, minTop, left, left + space.ContainingWidth);
        return fragment.MoveTo(at.X - bfc.X + margins.Left, at.Y - bfc.Y + margins.Top, margins);
    }

    /// <summary>An absolutely positioned box with auto insets: shrink-to-fit at its static position. Insets are not applied.</summary>
    internal Fragment OutOfFlow(LayoutBox child, ConstraintSpace space, LayoutUnit x, LayoutUnit y)
    {
        ReportUnsupported(child);
        BoxStrut margins = Sizing.Margins(child, space.ContainingWidth);
        BoxStrut bp = child.Style.Border + Sizing.Padding(child, space.ContainingWidth);
        LayoutUnit width = child.Kind == BoxKind.Replaced
            ? Sizing.Replaced(child, space, bp).Width
            : Sizing.Width(child, space, space.ContainingWidth - margins.Horizontal, bp, stretch: false);
        return Independent(child, space, width).Fragment.MoveTo(x + margins.Left, y + margins.Top, margins);
    }
}
