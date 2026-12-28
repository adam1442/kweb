using System.Collections.Immutable;
using System.Text;
using Kweb.Layout.Block;
using Kweb.Layout.Boxes;
using Kweb.Layout.Text;
using Kweb.Style;

namespace Kweb.Layout.Inline;

/// <summary>Construction of one line box: horizontal positions, baseline alignment and fragments.</summary>
internal sealed partial class InlineLayout
{
    /// <summary>One inline box (or the root) on the current line.</summary>
    private sealed class Span
    {
        public required LayoutBox Box { get; init; }

        public Span? Parent { get; init; }

        public double Left { get; set; }

        public double Right { get; set; }

        public bool HasStart { get; set; }

        public bool HasEnd { get; set; }

        /// <summary>Font metrics rounded as Blink rounds them.</summary>
        public double TextAscent { get; set; }

        public double TextDescent { get; set; }

        /// <summary>Line-height box around the baseline.</summary>
        public double Ascent { get; set; }

        public double Descent { get; set; }

        public double XHeight { get; set; }

        /// <summary>Baseline relative to the parent's baseline, positive down.</summary>
        public double Shift { get; set; }

        /// <summary>Baseline relative to the line top.</summary>
        public double Baseline { get; set; }

        public List<object> Content { get; } = [];
    }

    private sealed class Run
    {
        public required LayoutBox Box { get; init; }

        public required FontFace Face { get; init; }

        public int Kind { get; init; }

        public string? Symbol { get; init; }

        public double Left { get; set; }

        public double Width { get; set; }

        public List<PlacedGlyph> Glyphs { get; } = [];

        public List<PlacedCharacter> Characters { get; } = [];

        public StringBuilder Text { get; } = new();

        /// <summary>Width kept and ellipsis width when the run was truncated.</summary>
        public (double Kept, double Ellipsis)? Truncation { get; set; }
    }

    private sealed record Mark(LayoutBox Box, double X);

    private sealed class Atom
    {
        public required Item Item { get; init; }

        public double Left { get; set; }

        public double Ascent { get; set; }

        public double Descent { get; set; }

        public double Shift { get; set; }
    }

    // Blink FontMetrics rounds ascent and descent separately. Its Linux "borrow 1px from the ascent" rule needs subpixel
    // positioning, which the reference Chromium does not report (measured with ua.img, ADR-0029).
    private static (double Ascent, double Descent) Round(FontMetricsData metrics) =>
        (Math.Round(metrics.Ascent, MidpointRounding.AwayFromZero), Math.Round(metrics.Descent, MidpointRounding.AwayFromZero));

    /// <summary>The baseline of an otherwise empty line of a container, from its strut.</summary>
    public static LayoutUnit StrutBaseline(ITextShaper shaper, LayoutBox box)
    {
        Span span = CreateSpan(shaper, box, null);
        return LayoutUnit.FromDouble(span.Ascent);
    }

    private static Span CreateSpan(ITextShaper shaper, LayoutBox box, Span? parent)
    {
        TextStyle style = box.Style.TextStyle;
        FontMetricsData metrics = shaper.Metrics(shaper.Match(style.Font, -1), style.Font.Size);
        (double ascent, double descent) = Round(metrics);
        var span = new Span { Box = box, Parent = parent, TextAscent = ascent, TextDescent = descent, XHeight = metrics.XHeight };
        double height = style.LineHeight is { } specified
            ? LayoutUnit.FromDouble(specified + (1.0 / 128)).ToDouble()
            : ascent + descent + Math.Round(metrics.LineGap, MidpointRounding.AwayFromZero);

        // Blink CalculateLeadingSpace: the upper half leading is floored to whole px.
        double over = Math.Floor((height - ascent - descent) / 2);
        span.Ascent = ascent + over;
        span.Descent = height - span.Ascent;
        return span;
    }

    private static double Shift(string align, Span parent, double ascent, double descent, double lineHeight)
    {
        double fontSize = parent.Box.Style.TextStyle.Font.Size;
        return align switch
        {
            "sub" => LayoutUnit.FromDouble(fontSize / 5).ToDouble() + 1,
            "super" => -(LayoutUnit.FromDouble(fontSize / 3).ToDouble() + 1),
            "text-top" => ascent - parent.TextAscent,
            "text-bottom" => parent.TextDescent - descent,
            "middle" => LayoutUnit.FromDouble((ascent - descent) / 2).ToDouble() - LayoutUnit.FromDouble(Math.Round(parent.XHeight / 2 * 64) / 64).ToDouble(),
            _ when align.Contains('%', StringComparison.Ordinal) => -lineHeight * double.Parse(align.TrimEnd('%'), System.Globalization.CultureInfo.InvariantCulture) / 100,
            _ => -TextStyle.Px(align),
        };
    }

    private static bool IsLineRelative(string align) => align is "top" or "bottom";

    private (LayoutUnit Height, LayoutUnit? Baseline) Place(Line line, List<Item> open, bool clamp)
    {
        Span root = CreateSpan(shaper, _firstLine ?? container, null);
        var spans = new List<Span> { root };
        Span current = root;
        var atoms = new List<Atom>();
        var outOfFlow = new List<(Item Item, double X)>();
        var runs = new List<Run>();
        Run? run = null;
        bool real = line.Forced;
        double x = line.Indent;

        Span Open(Item item, bool first)
        {
            Span span = CreateSpan(shaper, item.Box, current);
            span.Left = x + (first ? Sizing.Margins(item.Box, space.ContainingWidth).Left.ToDouble() : 0);
            span.HasStart = first || item.Box.Style.TextStyle.CloneDecorationBreak;
            current.Content.Add(span);
            spans.Add(span);
            return span;
        }

        void CloseSpan(double right, bool end)
        {
            current.Right = right;
            current.HasEnd = end || current.Box.Style.TextStyle.CloneDecorationBreak;
            current = current.Parent!;
            run = null;
        }

        foreach (Item item in open)
        {
            current = Open(item, item.Box.Style.TextStyle.CloneDecorationBreak);
            if (item.Box.Style.TextStyle.CloneDecorationBreak)
            {
                x += Edge(item.Box, true);
            }
        }

        // The last character that is not a hanging space.
        int visibleEnd = line.End;
        while (visibleEnd > line.Start && (_items[visibleEnd - 1].Hangs || _items[visibleEnd - 1].Kind is ItemKind.Open or ItemKind.Close or ItemKind.Break or ItemKind.OutOfFlow or ItemKind.Float))
        {
            visibleEnd--;
        }

        double visibleRight = x;
        int spaces = 0, pendingSpaces = 0;
        bool content = false, inked = false;
        for (int i = line.Start; i < line.End; i++)
        {
            Item item = _items[i];
            switch (item.Kind)
            {
                case ItemKind.Open:
                    run = null;
                    current = Open(item, true);
                    open.Add(item);
                    x += Edge(item.Box, true);
                    real |= Edge(item.Box, true) != 0;
                    break;
                case ItemKind.Close:
                    x += Edge(item.Box, false);
                    real |= Edge(item.Box, false) != 0;
                    CloseSpan(x - Sizing.Margins(item.Box, space.ContainingWidth).Right.ToDouble(), true);
                    open.RemoveAt(open.Count - 1);
                    break;
                case ItemKind.Atomic:
                    run = null;
                    real = true;
                    content = true;
                    var atom = new Atom { Item = item, Left = x };
                    atoms.Add(atom);
                    current.Content.Add(atom);
                    x += item.Advance;
                    break;
                case ItemKind.OutOfFlow:
                    outOfFlow.Add((item, x));
                    break;
                case ItemKind.Break:
                    real = true;
                    // A br or preserved newline is a zero-width box of the current font.
                    current.Content.Add(new Mark(item.Box, x));
                    run = null;

                    break;
                case ItemKind.Text:
                    if (item.Collapsible && (!content || i >= visibleEnd))
                    {
                        break;
                    }

                    real = true;
                    content = true;
                    bool hyphen = item.Char == '\u00AD' && i >= visibleEnd - 1 && line.End < _items.Count;
                    double advance = item.Char == '\t' ? TabAdvance(item, x) : hyphen ? HyphenWidth(item) : item.Advance;
                    int kind = item.Char == '\t' ? 1 : hyphen ? 2 : i >= visibleEnd && !item.Collapsible && !line.Forced && !line.Last ? 3 : item.Char == ' ' && !item.Collapsible && item.Box.Style.TextStyle.Wrap && !inked ? 4 : 0;
                    inked |= item.Char != ' ';
                    if (run is null || run.Box != item.Box || run.Face != item.Face || run.Kind != kind || kind is 1 or 2)
                    {
                        run = new Run { Box = item.Box, Face = item.Face!, Left = x, Kind = kind, Symbol = item.Symbol };
                        runs.Add(run);
                        current.Content.Add(run);
                    }

                    if (hyphen)
                    {
                        double pen = x - run.Left;
                        foreach (ShapedGlyph g in shaper.Shape("\u2010", item.Face!, item.Box.Style.TextStyle.Font.Size, []))
                        {
                            run.Glyphs.Add(new PlacedGlyph(g.Id, pen + g.OffsetX, g.OffsetY));
                            pen += g.Advance;
                        }
                    }
                    else if (item.Glyphs is not null && item.Char is not (' ' or '\t'))
                    {
                        double pen = x - run.Left;
                        foreach (ShapedGlyph g in item.Glyphs)
                        {
                            run.Glyphs.Add(new PlacedGlyph(g.Id, pen + g.OffsetX, g.OffsetY));
                            pen += g.Advance;
                        }
                    }

                    run.Characters.Add(new PlacedCharacter(item.Source, x - run.Left, advance));
                    run.Text.Append(item.Char);
                    x += advance;
                    run.Width = x - run.Left;
                    if (i < visibleEnd)
                    {
                        if (item.Char == ' ')
                        {
                            pendingSpaces++;
                        }
                        else
                        {
                            spaces += pendingSpaces;
                            pendingSpaces = 0;
                        }
                    }

                    break;
                default:
                    break;
            }

            if (i < visibleEnd)
            {
                visibleRight = x;
            }
        }

        while (current != root)
        {
            current.Right = x;
            current.HasEnd = current.Box.Style.TextStyle.CloneDecorationBreak;
            if (current.HasEnd)
            {
                x += Edge(current.Box, false);
                current.Right = x - Sizing.Margins(current.Box, space.ContainingWidth).Right.ToDouble();
                visibleRight = x;
            }

            current = current.Parent!;
        }

        if (!real)
        {
            // An inline element that generates no line box still has an empty box at the line start (CSSOM View).
            for (int i = line.Start; i < line.End; i++)
            {
                if (_items[i] is { Kind: ItemKind.Open, Box: { Element: not null, Pseudo: null } empty })
                {
                    var rect = new LayoutRect(LayoutUnit.FromDouble(line.Indent + line.Left), line.Top, LayoutUnit.Zero, LayoutUnit.Zero);
                    _fragments.Add(EmptyInline(empty, rect));
                }
            }

            foreach ((Item item, double at) in outOfFlow)
            {
                _fragments.Add(block.OutOfFlow(item.Box, space, LayoutUnit.FromDouble(at), line.Top));
            }

            return (LayoutUnit.Zero, null);
        }

        // Vertical alignment: each aligned subtree is measured relative to its own baseline.
        var lineRelative = new List<(object Root, string Align, double Ascent, double Descent)>();
        (double Ascent, double Descent) Measure(Span span)
        {
            double ascent = span.Ascent, descent = span.Descent;
            foreach (object child in span.Content)
            {
                double childAscent, childDescent, shift;
                string align;
                if (child is Span inner)
                {
                    align = inner.Box.Style.TextStyle.VerticalAlign;
                    var subtree = Measure(inner);
                    if (IsLineRelative(align))
                    {
                        lineRelative.Add((inner, align, subtree.Ascent, subtree.Descent));
                        continue;
                    }

                    shift = inner.Shift = align == "baseline" ? 0 : Shift(align, span, inner.Ascent, inner.Descent, inner.Ascent + inner.Descent);
                    (childAscent, childDescent) = subtree;
                }
                else if (child is Atom atom)
                {
                    Fragment fragment = _atomics[atom.Item];
                    LayoutBox box = atom.Item.Box;
                    bool useLast = box.Kind != BoxKind.Replaced && !box.Style.IsScrollContainer && fragment.LastBaseline is not null;
                    double height = (fragment.Rect.Height + fragment.Margin.Vertical).ToDouble();
                    atom.Ascent = useLast ? (fragment.LastBaseline!.Value + fragment.Margin.Top).ToDouble() : height;
                    atom.Descent = height - atom.Ascent;
                    align = box.Style.TextStyle.VerticalAlign;
                    if (IsLineRelative(align))
                    {
                        lineRelative.Add((atom, align, atom.Ascent, atom.Descent));
                        continue;
                    }

                    double lineHeight = box.Style.TextStyle.LineHeight ?? (CreateSpan(shaper, box, null) is { } own ? own.Ascent + own.Descent : 0);
                    shift = atom.Shift = align == "baseline" ? 0 : Shift(align, span, atom.Ascent, atom.Descent, lineHeight);
                    (childAscent, childDescent) = (atom.Ascent, atom.Descent);
                }
                else if (child is Mark)
                {
                    continue;
                }
                else
                {
                    // line-height: normal also covers fallback fonts used by the text.
                    var text = (Run)child;
                    if (span.Box.Style.TextStyle.LineHeight is not null || text.Face == shaper.Match(span.Box.Style.TextStyle.Font, -1))
                    {
                        continue;
                    }

                    FontMetricsData metrics = shaper.Metrics(text.Face, span.Box.Style.TextStyle.Font.Size);
                    (childAscent, childDescent) = Round(metrics);
                    double gap = Math.Round(metrics.LineGap, MidpointRounding.AwayFromZero);
                    childAscent += Math.Floor(gap / 2);
                    childDescent += gap - Math.Floor(gap / 2);
                    shift = 0;
                }

                ascent = Math.Max(ascent, childAscent - shift);
                descent = Math.Max(descent, childDescent + shift);
            }

            return (ascent, descent);
        }

        (double top, double bottom) = Measure(root);
        foreach ((_, string align, double a, double d) in lineRelative)
        {
            double extra = a + d - (top + bottom);
            if (extra > 0)
            {
                if (align == "top")
                {
                    bottom += extra;
                }
                else
                {
                    top += extra;
                }
            }
        }

        double height = top + bottom;
        _lineHeight = height;
        root.Baseline = top;
        void Resolve(Span span)
        {
            foreach (object child in span.Content)
            {
                if (child is Span inner)
                {
                    var found = lineRelative.Find(e => ReferenceEquals(e.Root, inner));
                    inner.Baseline = found.Root is null ? span.Baseline + inner.Shift : found.Align == "top" ? found.Ascent : height - found.Descent;
                    Resolve(inner);
                }
            }
        }

        Resolve(root);

        // Horizontal alignment (css-text-3 6).
        double free = line.Available - visibleRight;
        bool rtl = container.Style.Rtl;
        string textAlign = line.Last || clamp ? _style.AlignLast : _style.Align;
        if (textAlign == "auto")
        {
            textAlign = _style.Align == "justify" ? "start" : _style.Align;
        }

        double offset = textAlign switch
        {
            "center" or "-webkit-center" => Math.Max(0, free / 2),
            "right" or "-webkit-right" => free,
            "end" => rtl ? 0 : free,
            "start" => rtl ? free : 0,
            _ => 0,
        };
        offset = Math.Max(offset, 0) + line.Left;
        if (textAlign == "justify" && free > 0 && spaces > 0)
        {
            Justify(root, free / spaces);
        }

        if (_style.Ellipsis && container.Style.OverflowX != OverflowMode.Visible && visibleRight > line.Available + Epsilon)
        {
            Truncate(runs, line.Available, clamp: false);
        }
        else if (clamp)
        {
            Truncate(runs, line.Available, clamp: true);
        }

        double annotation = _annotated ? Annotate(root, height) : 0;
        LayoutUnit lineTop = line.Top + LayoutUnit.FromDouble(annotation);
        LayoutUnit baseline = lineTop + LayoutUnit.FromDouble(root.Baseline);
        if (_firstLine is { Style.Computed: { } paint } && HasDecoration(_firstLine))
        {
            // The background of ::first-line covers the text of the line, like a fictional inline box.
            LayoutUnit width = LayoutUnit.FromDoubleCeil(Math.Max(0, visibleRight - line.Indent));
            LayoutUnit tall = LayoutUnit.FromDouble(root.TextAscent + root.TextDescent);
            _fragments.Add(new Fragment
            {
                Kind = BoxKind.Inline,
                PaintStyle = paint,
                Rect = new LayoutRect(LayoutUnit.FromDouble(line.Indent + offset), lineTop + LayoutUnit.FromDouble(root.Baseline - root.TextAscent), width, tall),
                ScrollableOverflow = new LayoutRect(LayoutUnit.Zero, LayoutUnit.Zero, width, tall),
            });
        }

        _fragments.AddRange(Emit(root, LayoutUnit.Zero, LayoutUnit.Zero, offset, lineTop));
        foreach ((Item item, double at) in outOfFlow)
        {
            _fragments.Add(block.OutOfFlow(item.Box, space, LayoutUnit.FromDouble(at + offset), lineTop));
        }

        return (LayoutUnit.FromDouble(height + annotation), baseline);
    }

    // Blink ComputeAnnotationOverflow and SetAnnotationOverflow, restricted to emphasis marks: a mark that does not fit
    // in the half leading pushes the line down, after borrowing the space the previous line left free. Returns the shift.
    private double Annotate(Span root, double height)
    {
        double contentOver = root.Baseline, contentUnder = root.Baseline;
        bool markOver = false, markUnder = false;
        void Walk(Span span)
        {
            foreach (object child in span.Content)
            {
                if (child is Span inner)
                {
                    Walk(inner);
                    continue;
                }

                double over, under;
                if (child is Atom atom)
                {
                    over = span.Baseline + atom.Shift - atom.Ascent;
                    under = span.Baseline + atom.Shift + atom.Descent;
                }
                else if (child is Run run)
                {
                    TextStyle style = run.Box.Style.TextStyle;
                    FontMetricsData metrics = shaper.Metrics(run.Face, style.Font.Size);
                    (double ascent, double descent) = Round(metrics);
                    over = span.Baseline - ascent + Math.Floor(Math.Max(0, ascent - metrics.EmAscent));
                    under = span.Baseline + descent - Math.Floor(Math.Max(0, descent - metrics.EmDescent));
                    ComputedStyle? computed = run.Box.Style.Computed;
                    if (HasEmphasis(computed))
                    {
                        // The mark is the em box of a font of half the size.
                        double mark = Math.Round(style.Font.Size / 2, MidpointRounding.AwayFromZero);
                        if (computed!.GetPropertyValue("text-emphasis-position").Contains("under", StringComparison.Ordinal))
                        {
                            under = span.Baseline + descent + mark;
                            markUnder = true;
                        }
                        else
                        {
                            over = span.Baseline - ascent - mark;
                            markOver = true;
                        }
                    }
                }
                else
                {
                    continue;
                }

                contentOver = Math.Min(contentOver, over);
                contentUnder = Math.Max(contentUnder, under);
            }
        }

        Walk(root);
        double size = _style.Font.Size;
        if (contentUnder - contentOver < size)
        {
            double half = Math.Max(0, (height - size) / 2);
            (contentOver, contentUnder) = (half, height - half);
        }

        contentOver = markOver ? contentOver : Math.Max(contentOver, 0);
        contentUnder = markUnder ? contentUnder : Math.Min(contentUnder, height);
        double overflowOver = Math.Max(0, -contentOver), spaceOver = Math.Max(0, contentOver);
        double shift = overflowOver;
        if (_annotationSpace < 0 && spaceOver > 0)
        {
            shift = -Math.Min(spaceOver, -_annotationSpace);
        }

        if (overflowOver > 0 && _annotationSpace > 0)
        {
            shift = Math.Max(0, overflowOver - _annotationSpace);
        }

        _annotationSpace = height - contentUnder;
        return shift;
    }

    private static bool HasEmphasis(ComputedStyle? computed) =>
        computed?.GetPropertyValue("text-emphasis-style") is { Length: > 0 } style && style != "none";

    // Distributes the free space over the expansion opportunities (inter-word only).
    private static void Justify(Span root, double extra)
    {
        double shift = 0;
        void Walk(Span span)
        {
            span.Left += shift;
            foreach (object child in span.Content)
            {
                if (child is Span inner)
                {
                    Walk(inner);
                }
                else if (child is Atom atom)
                {
                    atom.Left += shift;
                }
                else if (child is Run run)
                {
                    run.Left += shift;
                    double inside = 0;
                    var starts = run.Characters.Select(c => c.X).ToList();
                    for (int i = 0; i < run.Characters.Count; i++)
                    {
                        PlacedCharacter c = run.Characters[i];
                        double grow = run.Text[i] == ' ' ? extra : 0;
                        run.Characters[i] = c with { X = c.X + inside, Width = c.Width + grow };
                        inside += grow;
                    }

                    for (int g = 0; g < run.Glyphs.Count; g++)
                    {
                        PlacedGlyph glyph = run.Glyphs[g];
                        int before = Enumerable.Range(0, starts.Count).Count(i => run.Text[i] == ' ' && starts[i] < glyph.X - Epsilon);
                        run.Glyphs[g] = glyph with { X = glyph.X + (before * extra) };
                    }

                    run.Width += inside;
                    shift += inside;
                }
            }

            span.Right += shift;
        }

        Walk(root);
    }

    // text-overflow: ellipsis and line clamping: glyphs that do not fit are replaced; geometry is unchanged.
    private void Truncate(List<Run> runs, double available, bool clamp)
    {
        if (runs.Count == 0)
        {
            return;
        }

        foreach (Run run in runs.AsEnumerable().Reverse())
        {
            TextStyle style = run.Box.Style.TextStyle;
            IReadOnlyList<ShapedGlyph> dots = shaper.Shape("\u2026", run.Face, style.Font.Size, []);
            double width = dots.Sum(g => g.Advance);
            double limit = available - run.Left - width;
            int keep = run.Characters.Count(c => c.X + c.Width <= limit + Epsilon);
            if (keep == 0 && run != runs[0])
            {
                run.Glyphs.Clear();
                continue;
            }

            keep = Math.Max(keep, clamp ? 0 : 1);
            double pen = keep == 0 ? 0 : run.Characters[keep - 1].X + run.Characters[keep - 1].Width;
            run.Glyphs.RemoveAll(g => g.X >= pen - Epsilon);
            run.Truncation = (pen, width);
            foreach (ShapedGlyph g in dots)
            {
                run.Glyphs.Add(new PlacedGlyph(g.Id, pen + g.OffsetX, g.OffsetY));
                pen += g.Advance;
            }

            break;
        }
    }

    private Fragment EmptyInline(LayoutBox box, LayoutRect rect) => new()
    {
        Element = box.Element,
        Kind = BoxKind.Inline,
        Rect = rect,
        Margin = Sizing.Margins(box, space.ContainingWidth),
    };

    // Blink creates no box fragment for an inline element without box decorations; its rects are those of its content.
    private static bool HasDecoration(LayoutBox box) => box.Style.Computed is { } style
        && (style.GetPropertyValue("background-color") is not ("rgba(0, 0, 0, 0)" or "transparent")
            || style.GetPropertyValue("background-image") != "none" || style.GetPropertyValue("position") != "static"
            || style.GetPropertyValue("outline-style") != "none" || style.GetPropertyValue("box-shadow") != "none");

    private List<Fragment> Emit(Span span, LayoutUnit originX, LayoutUnit originY, double offset, LayoutUnit lineTop)
    {
        var result = new List<Fragment>();
        foreach (object child in span.Content)
        {
            if (child is Span inner)
            {
                LayoutBox box = inner.Box;
                BoxStrut padding = Sizing.Padding(box, space.ContainingWidth), border = box.Style.Border;
                padding = new BoxStrut(padding.Top, inner.HasEnd ? padding.Right : LayoutUnit.Zero, padding.Bottom, inner.HasStart ? padding.Left : LayoutUnit.Zero);
                border = new BoxStrut(border.Top, inner.HasEnd ? border.Right : LayoutUnit.Zero, border.Bottom, inner.HasStart ? border.Left : LayoutUnit.Zero);
                LayoutUnit left = LayoutUnit.FromDouble(inner.Left + offset);
                LayoutUnit width = LayoutUnit.FromDoubleCeil(Math.Max(0, inner.Right - inner.Left));
                LayoutUnit top = lineTop + LayoutUnit.FromDouble(inner.Baseline - inner.TextAscent) - padding.Top - border.Top;
                LayoutUnit height = LayoutUnit.FromDouble(inner.TextAscent + inner.TextDescent) + padding.Vertical + border.Vertical;
                BoxStrut margins = Sizing.Margins(box, space.ContainingWidth);
                // Only an end edge on this fragment keeps its margin (Blink counts it in scrollable overflow).
                margins = new BoxStrut(margins.Top, inner.HasEnd ? margins.Right : LayoutUnit.Zero, margins.Bottom, inner.HasStart ? margins.Left : LayoutUnit.Zero);
                result.Add(new Fragment
                {
                    Element = box.Element,
                    Pseudo = box.Pseudo,
                    Kind = BoxKind.Inline,
                    Rect = new LayoutRect(left - originX, top - originY, width, height),
                    Margin = margins,
                    Border = border,
                    Padding = padding,
                    Children = [.. Emit(inner, left, top, offset, lineTop)],
                    IsCulled = border == default && padding == default && margins == default && !HasDecoration(box),
                    ScrollableOverflow = new LayoutRect(LayoutUnit.Zero, LayoutUnit.Zero, width, height),
                });
            }
            else if (child is Mark mark)
            {
                Span at = CreateSpan(shaper, mark.Box, null);
                LayoutUnit left = LayoutUnit.FromDouble(mark.X + offset);
                LayoutUnit top = lineTop + LayoutUnit.FromDouble(span.Baseline - at.TextAscent);
                result.Add(new Fragment
                {
                    Element = mark.Box.Kind == BoxKind.LineBreak ? mark.Box.Element : null,
                    Kind = BoxKind.LineBreak,
                    Rect = new LayoutRect(left - originX, top - originY, LayoutUnit.Zero, LayoutUnit.FromDouble(at.TextAscent + at.TextDescent)),
                });
            }
            else if (child is Atom atom)
            {
                Fragment fragment = _atomics[atom.Item];
                string align = atom.Item.Box.Style.TextStyle.VerticalAlign;
                double atomTop = align == "top" ? 0
                    : align == "bottom" ? double.NaN
                    : span.Baseline + atom.Shift - atom.Ascent;
                LayoutUnit y = double.IsNaN(atomTop)
                    ? lineTop + LayoutUnit.FromDouble(_lineHeight - atom.Ascent - atom.Descent)
                    : lineTop + LayoutUnit.FromDouble(atomTop);
                LayoutUnit left = LayoutUnit.FromDouble(atom.Left + offset) + fragment.Margin.Left;
                result.Add(fragment.MoveTo(left - originX, y + fragment.Margin.Top - originY, fragment.Margin));
            }
            else
            {
                var run = (Run)child;
                TextStyle style = run.Box.Style.TextStyle;
                FontMetricsData metrics = shaper.Metrics(run.Face, style.Font.Size);
                (double ascent, double descent) = Round(metrics);
                LayoutUnit left = LayoutUnit.FromDouble(run.Left + offset);
                LayoutUnit width = LayoutUnit.FromDoubleCeil(Math.Max(0, run.Width));
                LayoutUnit top = lineTop + LayoutUnit.FromDouble(span.Baseline - ascent);
                LayoutUnit height = LayoutUnit.FromDouble(ascent + descent);
                result.Add(new Fragment
                {
                    Element = run.Box.Source?.ParentNode as Kweb.Dom.Element,
                    Kind = BoxKind.Text,
                    Rect = new LayoutRect(left - originX, top - originY, width, height),
                    ScrollableOverflow = new LayoutRect(LayoutUnit.Zero, LayoutUnit.Zero, width, height),
                    IsHanging = run.Kind == 3,
                    Truncation = run.Truncation is { } cut ? (LayoutUnit.FromDoubleCeil(cut.Kept), LayoutUnit.FromDoubleCeil(cut.Ellipsis)) : null,
                    Content = new TextContent
                    {
                        Source = run.Box.Source,
                        Style = run.Box.Style.Computed,
                        Face = run.Face,
                        FontSize = style.Font.Size,
                        Glyphs = [.. run.Glyphs],
                        Characters = [.. run.Characters],
                        Text = run.Text.ToString(),
                        Ascent = ascent,
                        Metrics = metrics,
                        Decorations = run.Box.Decorations,
                        Emphasis = Emphasis(run, ascent, descent),
                        Symbol = run.Symbol,
                    },
                });
            }
        }

        return result;
    }

    // css-text-decor-4 3: a mark at half the font size is centred over (or under) each character that is not a space or
    // punctuation. Annotate makes room for them in the line.
    private EmphasisMarks? Emphasis(Run run, double ascent, double descent)
    {
        ComputedStyle? computed = run.Box.Style.Computed;
        string style = computed?.GetPropertyValue("text-emphasis-style") ?? "none";
        if (computed is null || style is "none" or "")
        {
            return null;
        }

        bool open = style.Contains("open", StringComparison.Ordinal);
        string mark = style[0] is '"' or '\'' ? System.Globalization.StringInfo.GetNextTextElement(style.Trim('"', '\''))
            : style.Contains("double-circle", StringComparison.Ordinal) ? (open ? "\u25CE" : "\u25C9")
            : style.Contains("triangle", StringComparison.Ordinal) ? (open ? "\u25B3" : "\u25B2")
            : style.Contains("sesame", StringComparison.Ordinal) ? (open ? "\uFE46" : "\uFE45")
            : style.Contains("dot", StringComparison.Ordinal) ? (open ? "\u25E6" : "\u2022")
            : open ? "\u25CB" : "\u25CF";
        if (mark.Length == 0)
        {
            return null;
        }

        TextStyle text = run.Box.Style.TextStyle;
        double size = text.Font.Size / 2;
        FontFace face = shaper.Match(text.Font with { Size = size }, char.ConvertToUtf32(mark, 0));
        IReadOnlyList<ShapedGlyph> glyphs = shaper.Shape(mark, face, size, []);
        FontMetricsData metrics = shaper.Metrics(face, size);
        double width = glyphs.Sum(g => g.Advance);
        bool under = computed.GetPropertyValue("text-emphasis-position").Contains("under", StringComparison.Ordinal);
        double baseline = under ? descent + metrics.Ascent : -(ascent + metrics.Descent);
        var placed = ImmutableArray.CreateBuilder<PlacedGlyph>();
        for (int i = 0; i < run.Characters.Count; i++)
        {
            char c = run.Text[i];
            // css-text-decor-4 3.5: punctuation is skipped, except symbols that Unicode files under punctuation.
            bool symbol = "#%\u2030\u2031\u066A\u0609\u060A&\u204A@\u00A7\u00B6\u204B\u2053\u303D".Contains(c, StringComparison.Ordinal);
            if (char.IsWhiteSpace(c) || (char.IsPunctuation(c) && !symbol) || char.IsControl(c) || char.IsLowSurrogate(c))
            {
                continue;
            }

            double pen = run.Characters[i].X + ((run.Characters[i].Width - width) / 2);
            foreach (ShapedGlyph g in glyphs)
            {
                placed.Add(new PlacedGlyph(g.Id, pen + g.OffsetX, baseline + g.OffsetY));
                pen += g.Advance;
            }
        }

        return new EmphasisMarks(face, size, placed.ToImmutable());
    }

    private double _lineHeight;

    /// <summary>The outside marker of a list item, placed before the principal block's first line.</summary>
    public static Fragment Marker(BlockLayout block, ITextShaper shaper, LayoutBox marker, LayoutUnit contentLeft, LayoutUnit baseline)
    {
        (_, LayoutUnit max) = Intrinsic(marker, shaper);
        var space = new ConstraintSpace(max + LayoutUnit.FromInt(1), null);
        InlineResult lines = new InlineLayout(block, shaper, marker, space, new ExclusionSpace(), LayoutUnit.Zero, LayoutUnit.Zero).Layout();
        TextStyle style = marker.Style.TextStyle;
        (double ascent, _) = Round(shaper.Metrics(shaper.Match(style.Font, -1), style.Font.Size));
        string text = string.Concat(marker.Children.Select(c => c.Text)).Trim();
        string? symbol = text switch { "\u2022" => "disc", "\u25E6" => "circle", "\u25AA" or "\u25FE" => "square", _ => null };
        var children = lines.Fragments;
        LayoutUnit x = contentLeft - max, y = baseline - (lines.FirstBaseline ?? LayoutUnit.Zero);
        var size = new LayoutSize(max, lines.Height);
        if (symbol is not null)
        {
            // Blink ListMarker: symbols start at -(ascent * 2/3) - 7 - 1 and are drawn at (1, 3 * (a - a * 2/3) / 2).
            int a = (int)ascent, bullet = ((a * 2 / 3) + 1) / 2;
            x = contentLeft - LayoutUnit.FromInt((a * 2 / 3) + 8);
            y = baseline - LayoutUnit.FromInt(a);
            size = new LayoutSize(LayoutUnit.FromInt(bullet + 2), lines.Height);
            children =
            [
                new Fragment
                {
                    Kind = BoxKind.Text,
                    Rect = new LayoutRect(LayoutUnit.FromInt(1), LayoutUnit.FromInt(3 * (a - (a * 2 / 3)) / 2), LayoutUnit.FromInt(bullet), LayoutUnit.FromInt(bullet)),
                    Content = new TextContent
                    {
                        Style = marker.Style.Computed,
                        Face = shaper.Match(style.Font, -1),
                        FontSize = style.Font.Size,
                        Glyphs = [],
                        Characters = [],
                        Text = text,
                        Ascent = a,
                        Metrics = shaper.Metrics(shaper.Match(style.Font, -1), style.Font.Size),
                        Symbol = symbol,
                    },
                },
            ];
        }

        return new Fragment
        {
            Element = marker.Element,
            Pseudo = marker.Pseudo,
            Kind = BoxKind.Block,
            Rect = new LayoutRect(x, y, size.Width, size.Height),
            Children = [.. children],
            ScrollableOverflow = new LayoutRect(LayoutUnit.Zero, LayoutUnit.Zero, size.Width, size.Height),
        };
    }
}
