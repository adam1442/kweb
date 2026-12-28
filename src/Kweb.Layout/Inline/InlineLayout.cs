using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Kweb.Layout.Block;
using Kweb.Layout.Boxes;
using Kweb.Layout.Text;

namespace Kweb.Layout.Inline;

/// <summary>Result of an inline formatting context, relative to the container's content box.</summary>
internal sealed record InlineResult(List<Fragment> Fragments, LayoutUnit Height, LayoutUnit? FirstBaseline, LayoutUnit? LastBaseline, bool HasLines);

/// <summary>Line boxes (CSS 2.1 9.4.2, 10.8; css-inline-3; css-text-3).</summary>
internal sealed partial class InlineLayout(BlockLayout block, ITextShaper shaper, LayoutBox container, ConstraintSpace space, ExclusionSpace exclusions, LayoutUnit bfcX, LayoutUnit bfcY)
{
    // Blink: kMaxLinesForBalance.
    private const int MaxBalancedLines = 6;
    private const double Epsilon = 1.0 / 128;

    private TextStyle _style = container.Style.TextStyle;
    private LayoutBox? _firstLine;
    private readonly List<Fragment> _fragments = [];
    private readonly Dictionary<Item, Fragment> _atomics = [];
    private List<Item> _items = [];
    private bool _annotated;
    private double _annotationSpace;

    /// <summary>Space above the first line that an emphasis mark may use: padding and, without a border, the margin.</summary>
    public double AnnotationSpace { init => _annotationSpace = value; }

    private sealed record Line(int Start, int End, double Left, double Available, double Indent, LayoutUnit Top, bool Forced, bool Last);

    public InlineResult Layout()
    {
        _items = InlineItems.Build(container, shaper);
        LayoutAtomics();
        _annotated = _items.Exists(i => HasEmphasis(i.Box.Style.Computed));
        double available = space.ContainingWidth.ToDouble();
        if (_style.WrapStyle == "balance" && exclusions.IsEmpty && !_items.Exists(i => i.Kind == ItemKind.Float))
        {
            available = Balance(available);
        }

        var top = LayoutUnit.Zero;
        LayoutUnit? first = null, last = null;
        bool hasLines = false, previousForced = false;
        int position = 0, number = 0;
        var open = new List<Item>();
        var placedFloats = new HashSet<LayoutBox>();
        LayoutUnit? clamped = null;

        // ::first-line: the first line is built from the restyled copy, the following ones from the real items.
        List<Item>? rest = null;
        if (container.FirstLine is { } firstLine)
        {
            rest = _items;
            _firstLine = firstLine;
            _style = firstLine.Style.TextStyle;
            _items = InlineItems.Build(firstLine, shaper);
            LayoutAtomics();
        }

        while (position < _items.Count)
        {
            double indent = Indent(number == 0 || (_style.IndentEachLine && previousForced));
            Line line = NextLine(position, ref top, available, indent, placedFloats, open);
            bool clamp = _style.LineClamp > 0 && number + 1 == _style.LineClamp && line.End < _items.Count;
            (LayoutUnit height, LayoutUnit? baseline) = Place(line, open, clamp);
            if (baseline is { } b)
            {
                first ??= b;
                last = b;
                hasLines = true;
                top += height;
                number++;
                previousForced = line.Forced;
                if (clamp)
                {
                    clamped = top;
                    last = b;
                }
            }

            position = line.End;
            if (rest is not null && baseline is not null)
            {
                position = Resume(_items, rest, position);
                for (int i = 0; i < open.Count; i++)
                {
                    LayoutBox box = open[i].Box.Original ?? open[i].Box;
                    open[i] = rest.Find(item => item.Kind == ItemKind.Open && item.Box == box)!;
                }

                _items = rest;
                _firstLine = null;
                _style = container.Style.TextStyle;
                rest = null;
            }
        }

        return new InlineResult(_fragments, clamped ?? top, first, last, hasLines);
    }

    // The item of the real list that corresponds to items[end] of the ::first-line list. Both come from the same DOM, so
    // items are matched by kind, box and source offset (and ordinal, for generated text without a DOM source).
    private static int Resume(List<Item> items, List<Item> rest, int end)
    {
        if (end >= items.Count)
        {
            return rest.Count;
        }

        Item target = items[end];
        LayoutBox box = target.Box.Original ?? target.Box;
        bool Same(Item item) => item.Kind == target.Kind && (item.Box.Original ?? item.Box) == box && item.Source == target.Source;
        int ordinal = items.Take(end).Count(Same);
        for (int i = 0; i < rest.Count; i++)
        {
            if (Same(rest[i]) && ordinal-- == 0)
            {
                return i;
            }
        }

        return rest.Count;
    }

    private double Indent(bool firstLine)
    {
        double indent = _style.Indent.ResolveOrZero(space.ContainingWidth).ToDouble();
        return firstLine != _style.IndentHanging ? indent : 0;
    }

    private void LayoutAtomics()
    {
        foreach (Item item in _items.Where(i => i.Kind == ItemKind.Atomic))
        {
            LayoutBox box = item.Box;
            BoxStrut margins = Sizing.Margins(box, space.ContainingWidth);
            BoxStrut bp = box.Style.Border + Sizing.Padding(box, space.ContainingWidth);
            LayoutUnit width = box.Kind == BoxKind.Replaced
                ? Sizing.Replaced(box, space, bp).Width
                : Sizing.Width(box, space, space.ContainingWidth - margins.Horizontal, bp, stretch: false);
            Fragment fragment = block.Independent(box, space, width).Fragment;
            _atomics[item] = fragment.MoveTo(LayoutUnit.Zero, LayoutUnit.Zero, margins);
            item.Advance = (fragment.Rect.Width + margins.Horizontal).ToDouble();
        }
    }

    private double Edge(LayoutBox box, bool start)
    {
        BoxStrut margins = Sizing.Margins(box, space.ContainingWidth), padding = Sizing.Padding(box, space.ContainingWidth);
        return (start ? margins.Left + box.Style.Border.Left + padding.Left : margins.Right + box.Style.Border.Right + padding.Right).ToDouble();
    }

    private double Width(Item item, double x) => item.Kind switch
    {
        ItemKind.Open => Edge(item.Box, true),
        ItemKind.Close => Edge(item.Box, false),
        ItemKind.Text when item.Char == '\t' => TabAdvance(item, x),
        ItemKind.Text or ItemKind.Atomic => item.Advance,
        _ => 0,
    };

    private double TabAdvance(Item item, double x)
    {
        TextStyle style = item.Box.Style.TextStyle;
        double spaceWidth = shaper.Shape(" ", item.Face!, style.Font.Size, []).Sum(g => g.Advance) + style.LetterSpacing + style.WordSpacing;
        double stop = style.TabSizeIsLength ? style.TabSize : style.TabSize * spaceWidth;
        if (stop <= 0)
        {
            return 0;
        }

        // css-text-3 4.2: a stop closer than 0.5ch is skipped.
        double half = shaper.Shape("0", item.Face!, style.Font.Size, []).Sum(g => g.Advance) / 2;
        double distance = ((Math.Floor((x + Epsilon) / stop) + 1) * stop) - x;
        return distance < half ? distance + stop : distance;
    }

    private double HyphenWidth(Item item) => shaper.Shape("\u2010", item.Face!, item.Box.Style.TextStyle.Font.Size, []).Sum(g => g.Advance);

    /// <summary>Greedy line filling; spaces at the end of a line hang and do not count.</summary>
    private Line NextLine(int start, ref LayoutUnit top, double width, double indent, HashSet<LayoutBox> placedFloats, List<Item>? open = null)
    {
        // As in Blink, continued box-decoration-break: clone boxes take room with their start edges only.
        List<Item> cloned = [.. (open ?? []).Where(i => i.Box.Style.TextStyle.CloneDecorationBreak)];
        LayoutUnit probe = LayoutUnit.FromDouble(StrutLineHeight());
        while (true)
        {
            (double left, double available, LayoutUnit next, bool floats) = Band(top, probe, width);
            double used = indent + cloned.Sum(i => Edge(i.Box, true));
            bool content = false, restart = false;
            int k = start;
            while (k < _items.Count)
            {
                int end = k + 1;
                while (end < _items.Count && !_items[end].BreakBefore && _items[end - 1].Kind != ItemKind.Break)
                {
                    end++;
                }

                double segment = 0, visible = 0;
                for (int i = k; i < end; i++)
                {
                    Item item = _items[i];
                    double w = item.Collapsible && !content && segment == 0 ? 0 : Width(item, used + segment);
                    segment += w;
                    if (w != 0 && !item.Hangs)
                    {
                        visible = segment;
                    }
                }

                if (_items[end - 1].Char == '\u00AD' && end < _items.Count)
                {
                    visible += HyphenWidth(_items[end - 1]);
                }

                for (int i = k; i < end; i++)
                {
                    Item item = _items[i];
                    if (item.Kind == ItemKind.Float && !placedFloats.Contains(item.Box))
                    {
                        BoxStrut margins = Sizing.Margins(item.Box, space.ContainingWidth);
                        BoxStrut bp = item.Box.Style.Border + Sizing.Padding(item.Box, space.ContainingWidth);
                        double outer = (margins.Horizontal + (item.Box.Kind == BoxKind.Replaced
                            ? Sizing.Replaced(item.Box, space, bp).Width
                            : Sizing.Width(item.Box, space, space.ContainingWidth - margins.Horizontal, bp, stretch: false))).ToDouble();

                        // A float goes on the current line when it fits beside what is already there.
                        LayoutUnit y = used + visible + outer <= available + Epsilon || !content ? top : top + probe;
                        _fragments.Add(block.Float(item.Box, space, new BlockLayout.BfcPosition(exclusions, bfcX, bfcY), LayoutUnit.Zero, y));
                        placedFloats.Add(item.Box);
                        (left, available, next, floats) = Band(top, probe, width);
                    }
                }

                if (used + visible > available + Epsilon)
                {
                    if (content)
                    {
                        break;
                    }

                    if (floats && next != LayoutUnit.MaxValue && next - bfcY > top)
                    {
                        top = next - bfcY;
                        restart = true;
                        break;
                    }

                    if (EmergencyBreak(k, end, available - used) is { } cut)
                    {
                        k = cut;
                        break;
                    }
                }

                used += segment;
                content |= HasContent(k, end);
                k = end;
                if (_items[k - 1].Kind == ItemKind.Break)
                {
                    break;
                }
            }

            if (!restart)
            {
                // Trailing floats and closing tags stay with the last line.
                bool forced = k > start && _items[k - 1].Kind == ItemKind.Break;
                return new Line(start, k, left, available, indent, top, forced, forced || k >= _items.Count);
            }
        }
    }

    // overflow-wrap (and word-break: break-word): break inside an otherwise unbreakable segment.
    private int? EmergencyBreak(int start, int end, double room)
    {
        double used = 0;
        int? cut = null;
        for (int i = start; i < end; i++)
        {
            Item item = _items[i];
            TextStyle style = item.Box.Style.TextStyle;
            bool breakable = item.Kind == ItemKind.Text && style.Wrap && !char.IsLowSurrogate(item.Char)
                && (style.OverflowWrap is "anywhere" or "break-word" || style.WordBreak == "break-word")
                && CharUnicodeInfo.GetUnicodeCategory(item.Char) is not (UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark);
            double before = used;
            used += Width(item, used);

            // Keep the last opportunity whose head fits; with none, take the first one.
            if (breakable && i > start && _items[i - 1].Kind == ItemKind.Text && (before <= room + Epsilon || cut is null))
            {
                cut = i;
            }

            if (used > room + Epsilon && cut is not null)
            {
                return cut;
            }
        }

        return used > room + Epsilon ? cut : null;
    }

    private bool HasContent(int start, int end)
    {
        for (int i = start; i < end; i++)
        {
            Item item = _items[i];
            if ((item.Kind == ItemKind.Text && !item.Collapsible) || item.Kind is ItemKind.Atomic or ItemKind.Break)
            {
                return true;
            }
        }

        return false;
    }

    private (double Left, double Available, LayoutUnit Next, bool Floats) Band(LayoutUnit top, LayoutUnit probe, double width)
    {
        if (exclusions.IsEmpty)
        {
            return (0, width, LayoutUnit.MaxValue, false);
        }

        var band = exclusions.Band(bfcY + top, probe, bfcX, bfcX + space.ContainingWidth);
        double left = (band.Left - bfcX).ToDouble();
        return (left, Math.Min(width, (band.Right - band.Left).ToDouble()), band.NextBottom, band.HasFloats);
    }

    private double StrutLineHeight()
    {
        FontMetricsData metrics = shaper.Metrics(shaper.Match(_style.Font, -1), _style.Font.Size);
        (double a, double d) = Round(metrics);
        return _style.LineHeight ?? (a + d + Math.Round(metrics.LineGap, MidpointRounding.AwayFromZero));
    }

    // text-wrap: balance: the narrowest width that keeps the greedy number of lines (up to six lines).
    private double Balance(double width)
    {
        int Count(double w)
        {
            var top = LayoutUnit.Zero;
            var floats = new HashSet<LayoutBox>();
            int count = 0, position = 0;
            while (position < _items.Count && count <= MaxBalancedLines)
            {
                position = NextLine(position, ref top, w, Indent(count == 0), floats).End;
                count++;
            }

            return count;
        }

        int lines = Count(width);
        if (lines is < 2 or > MaxBalancedLines)
        {
            return width;
        }

        double low = 0, high = width;
        while (high - low > 1.0 / 64)
        {
            double middle = (low + high) / 2;
            if (Count(middle) > lines)
            {
                low = middle;
            }
            else
            {
                high = middle;
            }
        }

        return high;
    }

    /// <summary>css-sizing-3: min-content breaks at every opportunity, max-content only at forced breaks.</summary>
    public static (LayoutUnit Min, LayoutUnit Max) Intrinsic(LayoutBox box, ITextShaper shaper)
    {
        LayoutUnit Measure(double width)
        {
            var space = new ConstraintSpace(LayoutUnit.Zero, null);
            var inline = new InlineLayout(new BlockLayout([], shaper), shaper, box, space, new ExclusionSpace(), LayoutUnit.Zero, LayoutUnit.Zero);
            inline._items = InlineItems.Build(box, shaper);
            double widest = 0, floats = 0;
            var placed = new HashSet<LayoutBox>(inline._items.Where(i => i.Kind == ItemKind.Float).Select(i => i.Box));
            foreach (Item item in inline._items.Where(i => i.Kind is ItemKind.Atomic or ItemKind.Float))
            {
                (LayoutUnit min, LayoutUnit max) = Sizing.Contribution(item.Box);
                double value = (width == 0 ? min : max).ToDouble();
                if (item.Kind == ItemKind.Atomic)
                {
                    item.Advance = value;
                }
                else
                {
                    floats = width == 0 ? Math.Max(floats, value) : floats + value;
                }
            }

            var top = LayoutUnit.Zero;
            for (int position = 0, number = 0; position < inline._items.Count; number++)
            {
                double indent = inline.Indent(number == 0);
                Line line = inline.NextLine(position, ref top, width, indent, placed);
                double used = indent, visible = 0;
                bool content = false;
                for (int i = line.Start; i < line.End; i++)
                {
                    Item item = inline._items[i];
                    double w = item.Collapsible && !content ? 0 : inline.Width(item, used);
                    content |= inline.HasContent(i, i + 1);
                    used += w;
                    if (w != 0 && !item.Hangs)
                    {
                        visible = used;
                    }
                }

                if (width == 0 && inline._items[line.End - 1].Char == '\u00AD')
                {
                    visible += inline.HyphenWidth(inline._items[line.End - 1]);
                }

                widest = Math.Max(widest, width == 0 ? visible : visible + floats);
                position = line.End;
            }

            return LayoutUnit.FromDoubleCeil(Math.Max(widest, floats));
        }

        return (Measure(0), Measure(1e7));
    }
}
