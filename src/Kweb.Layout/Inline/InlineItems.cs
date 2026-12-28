using System.Globalization;
using System.Text;
using Kweb.Layout.Boxes;
using Kweb.Layout.Text;

namespace Kweb.Layout.Inline;

internal enum ItemKind
{
    Text,
    Open,
    Close,
    Atomic,
    Break,
    Float,
    OutOfFlow,
}

/// <summary>One entry of the flat inline item list; a text item is one UTF-16 code unit (the model bidi reordering will use).</summary>
internal sealed class Item
{
    public required ItemKind Kind { get; init; }

    public required LayoutBox Box { get; init; }

    public char Char { get; init; }

    /// <summary>Offset in the DOM text node, or -1.</summary>
    public int Source { get; init; } = -1;

    public double Advance { get; set; }

    public FontFace? Face { get; set; }

    /// <summary>Glyphs of the cluster starting at this character.</summary>
    public List<ShapedGlyph>? Glyphs { get; set; }

    /// <summary>A marker painted as a shape instead of its glyphs (the disclosure triangles).</summary>
    public string? Symbol { get; set; }

    public bool BreakBefore { get; set; }

    public bool Collapsible => Kind == ItemKind.Text && Char == ' ' && Box.Style.TextStyle.Collapse is "collapse" or "preserve-breaks";

    /// <summary>A space that may hang at the end of a line (css-text-3 4.1.3).</summary>
    public bool Hangs => Kind == ItemKind.Text && Char is ' ' or '\t' && Box.Style.TextStyle.Collapse != "break-spaces" && (Collapsible || Box.Style.TextStyle.Wrap);
}

/// <summary>Flattens an inline formatting context: white space processing, transforms, shaping and break opportunities.</summary>
internal static class InlineItems
{
    private const char Object = '\uFFFC';

    public static List<Item> Build(LayoutBox container, ITextShaper shaper)
    {
        var items = new List<Item>();
        var state = new Collapser();
        Append(container, items, state);
        Shape(items, shaper);
        InsideMarkers(items, shaper);
        Breaks(items);
        return items;
    }

    // Blink draws disc, circle and square markers as a symbol box: margin -1px, width (ascent*2/3+1)/2+2, margin 1em.
    // The disclosure triangles are 0.66em wide with a 0.4em end margin (both in layout units, truncated).
    private static void InsideMarkers(List<Item> items, ITextShaper shaper)
    {
        for (int i = 0; i < items.Count; i++)
        {
            LayoutBox box = items[i].Box;
            if (items[i].Kind != ItemKind.Open || box.Pseudo != Kweb.Style.PseudoElementKind.Marker)
            {
                continue;
            }

            double size = box.Style.TextStyle.Font.Size;
            string marker = string.Concat(box.Children.Select(c => c.Text)).Trim();
            string? symbol = marker switch
            {
                "\u25B8" => "disclosure-closed",
                "\u25BE" => "disclosure-open",
                "\u25C2" => "disclosure-closed-rtl",
                _ => null,
            };
            double? advance = marker switch
            {
                "\u2022" or "\u25E6" or "\u25AA" or "\u25FE" => size + 7,
                "\u25B8" or "\u25BE" or "\u25C2" => (Math.Floor(size * 0.66 * 64) + Math.Floor(size * 0.4 * 64)) / 64,
                _ => null,
            };
            if (advance is not { } width)
            {
                continue;
            }

            bool first = true;
            for (int k = i + 1; k < items.Count && items[k].Kind != ItemKind.Close; k++)
            {
                if (symbol is not null)
                {
                    // Drawn as a shape, so neither the glyph nor the metrics of a fallback font take part.
                    items[k].Symbol = symbol;
                    items[k].Glyphs = null;
                    items[k].Face = shaper.Match(items[k].Box.Style.TextStyle.Font, -1);
                }

                items[k].Advance = first ? width : 0;
                first = false;
            }
        }
    }

    private sealed class Collapser
    {
        public bool PreviousSpace = true;
        public bool WordStart = true;
    }

    private static void Append(LayoutBox box, List<Item> items, Collapser state)
    {
        foreach (LayoutBox child in box.Children)
        {
            if (child.Style.IsOutOfFlow)
            {
                items.Add(new Item { Kind = ItemKind.OutOfFlow, Box = child });
            }
            else if (child.IsFloating)
            {
                items.Add(new Item { Kind = ItemKind.Float, Box = child });
            }
            else if (child.Kind == BoxKind.Text)
            {
                AppendText(child, items, state);
            }
            else if (child.Kind == BoxKind.LineBreak)
            {
                items.Add(new Item { Kind = ItemKind.Break, Box = child, Char = '\n' });
                state.PreviousSpace = true;
                state.WordStart = true;
            }
            else if (child.Kind == BoxKind.WordBreak)
            {
                items.Add(new Item { Kind = ItemKind.Text, Box = box, Char = '\u200B' });
            }
            else if (child.Kind == BoxKind.Inline)
            {
                items.Add(new Item { Kind = ItemKind.Open, Box = child });
                Append(child, items, state);
                items.Add(new Item { Kind = ItemKind.Close, Box = child });
            }
            else
            {
                items.Add(new Item { Kind = ItemKind.Atomic, Box = child, Char = Object });
                state.PreviousSpace = false;
                state.WordStart = false;
            }
        }
    }

    // css-text-3 4.1.1 (collapsing and segment break transformation) and 2.1 (text-transform).
    private static void AppendText(LayoutBox box, List<Item> items, Collapser state)
    {
        TextStyle style = box.Style.TextStyle;
        string text = box.Text!;
        bool preserveSpaces = style.Collapse is "preserve" or "break-spaces" or "preserve-spaces";
        bool preserveBreaks = style.Collapse is "preserve" or "break-spaces" or "preserve-breaks";
        CultureInfo culture = Culture(box);
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            int source = box.Source is null ? -1 : box.SourceStart + i;
            if (c == '\r')
            {
                c = ' ';
            }

            if (c == '\n' && preserveBreaks)
            {
                // Collapsible spaces before a preserved segment break are removed.
                for (int k = items.Count - 1; k >= 0 && !preserveSpaces; k--)
                {
                    if (items[k].Kind is ItemKind.Open or ItemKind.Close)
                    {
                        continue;
                    }

                    if (items[k].Collapsible)
                    {
                        items.RemoveAt(k);
                    }

                    break;
                }

                items.Add(new Item { Kind = ItemKind.Break, Box = box, Char = '\n', Source = source });
                state.PreviousSpace = true;
                state.WordStart = true;
                continue;
            }

            if (!preserveSpaces && c is ' ' or '\t' or '\n' or '\f')
            {
                bool nextToZeroWidth = c == '\n' && ((i > 0 && text[i - 1] == '\u200B') || (i + 1 < text.Length && text[i + 1] == '\u200B'));
                if (!state.PreviousSpace && !nextToZeroWidth)
                {
                    items.Add(new Item { Kind = ItemKind.Text, Box = box, Char = ' ', Source = source });
                    state.PreviousSpace = true;
                }

                state.WordStart = true;
                continue;
            }

            string transformed = culture.Name == "lt" ? Lithuanian(text, i, style.Transform, state.WordStart) : Transform(c, style.Transform, state.WordStart, culture);
            foreach (char output in transformed)
            {
                items.Add(new Item { Kind = ItemKind.Text, Box = box, Char = output, Source = source });
            }

            state.PreviousSpace = false;
            state.WordStart = c is ' ' or '\t' or '\n' || (state.WordStart && char.IsPunctuation(c));
        }
    }

    private static CultureInfo Culture(LayoutBox box)
    {
        for (Kweb.Dom.Element? e = box.Source?.ParentNode as Kweb.Dom.Element; e is not null; e = e.ParentElement)
        {
            if (e.GetAttribute("lang") is { } lang)
            {
                string primary = lang.Split('-')[0].ToUpperInvariant();
                return primary is "TR" or "AZ" ? CultureInfo.GetCultureInfo("tr")
                    : primary == "LT" ? CultureInfo.GetCultureInfo("lt")
                    : CultureInfo.InvariantCulture;
            }
        }

        return CultureInfo.InvariantCulture;
    }

    // Unicode SpecialCasing.txt, Lithuanian: lowercase i and j keep their dot under further accents; uppercase drops U+0307.
    private static string Lithuanian(string text, int i, string transform, bool wordStart)
    {
        char c = text[i];
        bool lower = transform == "lowercase";
        bool upper = transform == "uppercase" || (transform == "capitalize" && wordStart);
        bool accented = i + 1 < text.Length && text[i + 1] is >= '\u0300' and <= '\u0314';
        if (lower)
        {
            switch (c)
            {
                case '\u00CC':
                    return "i\u0307\u0300";
                case '\u00CD':
                    return "i\u0307\u0301";
                case '\u0128':
                    return "i\u0307\u0303";
                case 'I' or 'J' or '\u012E' when accented:
                    return char.ToLowerInvariant(c) + "\u0307";
            }
        }

        if (upper && c == '\u0307' && i > 0 && text[i - 1] is 'i' or 'j' or '\u012F')
        {
            return string.Empty;
        }

        return Transform(c, transform, wordStart, CultureInfo.InvariantCulture);
    }

    private static string Transform(char c, string transform, bool wordStart, CultureInfo culture)
    {
        bool turkic = culture.Name == "tr";
        switch (transform)
        {
            case "uppercase":
            case "capitalize" when wordStart:
                return c switch
                {
                    'i' when turkic => "\u0130",
                    'ß' when transform == "uppercase" => "SS",
                    'ß' => "Ss",
                    '\u0131' => "I",
                    _ => char.ToUpperInvariant(c).ToString(),
                };
            case "lowercase":
                return c switch
                {
                    'I' when turkic => "\u0131",
                    '\u0130' => turkic ? "i" : "i\u0307",
                    _ => char.ToLowerInvariant(c).ToString(),
                };
            default:
                return c.ToString();
        }
    }

    // Runs of one face and font are shaped together, across inline box boundaries.
    private static void Shape(List<Item> items, ITextShaper shaper)
    {
        var run = new List<Item>();
        var text = new StringBuilder();
        TextStyle? current = null;

        void Flush()
        {
            if (run.Count == 0)
            {
                return;
            }

            List<string> features = [.. current!.Features.Split(',', StringSplitOptions.RemoveEmptyEntries)];
            if (current.LetterSpacing != 0)
            {
                features.Add("liga=0");
                features.Add("clig=0");
            }

            foreach (ShapedGlyph glyph in shaper.Shape(text.ToString(), run[0].Face!, current.Font.Size, features))
            {
                Item item = run[Math.Clamp(glyph.Cluster, 0, run.Count - 1)];
                (item.Glyphs ??= []).Add(glyph);
                item.Advance += glyph.Advance;
            }

            foreach (Item item in run)
            {
                // letter-spacing applies after every typographic unit, word-spacing to word separators.
                if (!char.IsLowSurrogate(item.Char) && item.Char != '\u200B')
                {
                    item.Advance += current.LetterSpacing;
                }

                if (item.Char is ' ' or '\u00A0')
                {
                    item.Advance += current.WordSpacing;
                }
            }

            run.Clear();
            text.Clear();
        }

        for (int i = 0; i < items.Count; i++)
        {
            Item item = items[i];
            if (item.Kind is ItemKind.Open or ItemKind.Close or ItemKind.OutOfFlow or ItemKind.Float)
            {
                continue;
            }

            // Tabs, soft hyphens and zero width spaces have no glyph of their own in the run.
            if (item.Kind != ItemKind.Text || item.Char is '\t' or '\u00AD' or '\u200B')
            {
                Flush();
                if (item.Kind == ItemKind.Text)
                {
                    item.Face = shaper.Match(item.Box.Style.TextStyle.Font, -1);
                }

                continue;
            }

            TextStyle style = item.Box.Style.TextStyle;
            if (char.IsLowSurrogate(item.Char) && run.Count > 0)
            {
                item.Face = run[^1].Face;
            }
            else
            {
                int codePoint = char.IsHighSurrogate(item.Char) && i + 1 < items.Count && char.IsLowSurrogate(items[i + 1].Char)
                    ? char.ConvertToUtf32(item.Char, items[i + 1].Char)
                    : item.Char;
                item.Face = shaper.Match(style.Font, codePoint);
            }

            if (run.Count > 0 && (run[0].Face != item.Face || current!.Font != style.Font || current.Features != style.Features || current.LetterSpacing != style.LetterSpacing))
            {
                Flush();
            }

            current = style;
            run.Add(item);
            text.Append(item.Char);
        }

        Flush();
    }

    private static void Breaks(List<Item> items)
    {
        var content = new StringBuilder();
        var map = new List<int>();
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].Kind is ItemKind.Text or ItemKind.Atomic or ItemKind.Break)
            {
                content.Append(items[i].Char);
                map.Add(i);
            }
        }

        string text = content.ToString();
        var cache = new Dictionary<LineBreakOptions, bool[]>();
        for (int t = 1; t < map.Count; t++)
        {
            Item previous = items[map[t - 1]], item = items[map[t]];
            TextStyle before = previous.Box.Style.TextStyle, after = item.Box.Style.TextStyle;
            bool allowed;
            if (previous.Kind == ItemKind.Break)
            {
                allowed = true;
            }
            else if (!before.Wrap)
            {
                allowed = false;
            }
            else
            {
                var options = new LineBreakOptions(
                    after.LineBreakStrictness is "normal" or "loose",
                    after.WordBreak == "break-all",
                    after.WordBreak == "keep-all",
                    after.LineBreakStrictness == "anywhere");
                if (!cache.TryGetValue(options, out bool[]? opportunities))
                {
                    cache[options] = opportunities = LineBreaker.Opportunities(text, options);
                }

                allowed = opportunities[t];
                if (previous.Char == '\u00AD' && after.HyphensNone)
                {
                    allowed = false;
                }

                // break-spaces: every preserved space is followed by an opportunity.
                if (before.Collapse == "break-spaces" && previous.Char is ' ' or '\t')
                {
                    allowed = true;
                }
            }

            if (!allowed)
            {
                continue;
            }

            // Opening tags belong to the following line.
            int at = map[t];
            while (at > 0 && items[at - 1].Kind == ItemKind.Open)
            {
                at--;
            }

            items[at].BreakBefore = true;
        }
    }
}
