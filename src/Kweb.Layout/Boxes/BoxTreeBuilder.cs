using System.Globalization;
using Kweb.Dom;
using Kweb.Style;

namespace Kweb.Layout.Boxes;

/// <summary>Builds the box tree from the DOM and computed styles (css-display-3, CSS 2.1 9.2).</summary>
internal sealed class BoxTreeBuilder(StyleEngine styles, LayoutOptions options, List<string> diagnostics)
{
    // Blink's HTML tree builder limits element nesting to 512; this also bounds layout recursion.
    private const int MaxDepth = 512;

    public LayoutBox? Build(Document document)
    {
        styles.Recalc();
        if (document.DocumentElement is not { } root || styles.GetComputedStyle(root) is not { } computed)
        {
            return null;
        }

        var style = LayoutStyle.From(computed, options.ScrollbarWidth);
        if (style.Display == "none")
        {
            return null;
        }

        var box = new LayoutBox(BoxKind.Block, style with { Float = FloatSide.None, Position = "static", Display = "flow-root" }, root);
        Fill(box, Collect(root, style, 0));
        Decorate(box, []);
        return box;
    }

    // css-text-decor-4 2: decorations propagate to in-flow descendants, but not into floats, positioned or atomic boxes.
    private void Decorate(LayoutBox box, System.Collections.Immutable.ImmutableArray<Text.TextDecoration> inherited)
    {
        bool atomic = box.Kind == BoxKind.Replaced || box.Style.Display.StartsWith("inline-", StringComparison.Ordinal);
        var current = !box.IsInFlow || atomic ? [] : inherited;
        if (box.Kind != BoxKind.Text && !box.IsAnonymous && box.Style.Computed is { } computed
            && box.Style.TextStyle is not null && computed.GetPropertyValue("text-decoration-line") is not ("none" or ""))
        {
            current = current.Add(new Text.TextDecoration(computed));
        }

        AdjustFontSize(box);
        box.Decorations = current;
        box.Shaper = options.TextShaper;
        if (box.OutsideMarker is { } marker)
        {
            Decorate(marker, []);
        }
        foreach (LayoutBox child in box.Children)
        {
            Decorate(child, current);
        }
    }

    // css-fonts-5 font-size-adjust: scale the used size so that the x-height is the requested share of font-size.
    // Only the ex-height metric is supported; other metrics and from-font leave the size unchanged.
    private void AdjustFontSize(LayoutBox box)
    {
        if (options.TextShaper is not { } shaper || box.Style.Computed is not { } computed)
        {
            return;
        }

        string value = computed.GetPropertyValue("font-size-adjust");
        if (value.StartsWith("ex-height ", StringComparison.Ordinal))
        {
            value = value[10..];
        }

        if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double adjust))
        {
            return;
        }

        TextStyle text = box.Style.TextStyle;
        double specified = TextStyle.Px(computed.GetPropertyValue("font-size"), 16);
        double aspect = shaper.Metrics(shaper.Match(text.Font, -1), specified).XHeight / specified;
        if (aspect > 0)
        {
            box.Style = box.Style with { TextStyle = text with { Font = text.Font with { Size = specified * adjust / aspect } } };
        }
    }

    // css-pseudo-4 2.2: the first letter (with adjacent punctuation) of the block's first formatted line gets its own box.
    private static bool FirstLetter(LayoutBox parent, Element element, LayoutStyle style)
    {
        for (int i = 0; i < parent.Children.Count; i++)
        {
            LayoutBox child = parent.Children[i];
            if (!child.IsInFlow)
            {
                continue;
            }

            if (child.Kind is BoxKind.Inline or BoxKind.Block && !child.Style.Display.StartsWith("inline-", StringComparison.Ordinal))
            {
                if (child.Children.Count == 0)
                {
                    continue;
                }

                return FirstLetter(child, element, style);
            }

            if (child.Kind != BoxKind.Text)
            {
                return true;
            }

            string text = child.Text!;
            if (string.IsNullOrWhiteSpace(text))
            {
                continue;
            }

            (int start, int end) = FirstLetterRange(text);
            if (end > start)
            {
                parent.Replace(i, Split(child, element, style, start, end));
            }

            return true;
        }

        return false;
    }

    private static (int Start, int End) FirstLetterRange(string text)
    {
        int start = 0;
        while (start < text.Length && char.IsWhiteSpace(text[start]))
        {
            start++;
        }

        int end = start;
        while (end < text.Length && char.IsPunctuation(text, end))
        {
            end++;
        }

        if (end >= text.Length || char.IsWhiteSpace(text[end]))
        {
            return (start, start);
        }

        end += StringInfo.GetNextTextElementLength(text, end);

        // Following punctuation belongs to the letter, except opening and dash punctuation.
        while (end < text.Length && char.GetUnicodeCategory(text, end) is UnicodeCategory.ClosePunctuation
            or UnicodeCategory.FinalQuotePunctuation or UnicodeCategory.InitialQuotePunctuation or UnicodeCategory.OtherPunctuation)
        {
            end++;
        }

        return (start, end);
    }

    private static List<LayoutBox> Split(LayoutBox source, Element element, LayoutStyle style, int start, int end)
    {
        LayoutBox Piece(LayoutStyle s, int from, int to) =>
            new(BoxKind.Text, s) { Text = source.Text![from..to], Source = source.Source, SourceStart = source.SourceStart + from };

        style = Blockify(style);
        bool floating = style.Float != FloatSide.None;
        var letter = new LayoutBox(floating ? BoxKind.Block : BoxKind.Inline, style, element, PseudoElementKind.FirstLetter);
        letter.Add(Piece(style.Anonymous(), start, end));
        letter.ChildrenAreInline = true;

        var result = new List<LayoutBox>();
        if (start > 0)
        {
            result.Add(Piece(source.Style, 0, start));
        }

        result.Add(letter);
        if (end < source.Text!.Length)
        {
            result.Add(Piece(source.Style, end, source.Text.Length));
        }

        return result;
    }

    /// <summary>The boxes generated by the contents of an element (pseudo-elements included, contents hoisted).</summary>
    private List<LayoutBox> Collect(Element element, LayoutStyle style, int depth)
    {
        var result = new List<LayoutBox>();
        if (style.ListMarkerInside)
        {
            Pseudo(element, PseudoElementKind.Marker, result);
        }

        Pseudo(element, PseudoElementKind.Before, result);
        for (Node? node = element.FirstChild; node is not null; node = node.NextSibling)
        {
            if (node is Kweb.Dom.Text text)
            {
                if (text.Data.Length > 0)
                {
                    result.Add(new LayoutBox(BoxKind.Text, style.Anonymous()) { Text = text.Data, Source = text });
                }
            }
            else if (node is Element child)
            {
                Generate(child, result, depth + 1);
            }
        }

        Pseudo(element, PseudoElementKind.After, result);
        return result;
    }

    private void Generate(Element element, List<LayoutBox> result, int depth)
    {
        if (depth > MaxDepth)
        {
            if (!diagnostics.Contains("max-depth"))
            {
                diagnostics.Add("max-depth");
            }

            return;
        }

        if (styles.GetComputedStyle(element) is not { } computed)
        {
            return;
        }

        var style = LayoutStyle.From(computed, options.ScrollbarWidth);
        if (style.Display == "none")
        {
            return;
        }

        string name = element.LocalName;
        bool isReplaced = name is "img" or "video" or "canvas" or "iframe" or "embed" or "object" or "svg";
        if (style.Display == "contents")
        {
            // css-display-3 appendix B: replaced elements and br/wbr with display:contents generate nothing.
            if (!isReplaced && name is not ("br" or "wbr" or "input" or "select" or "textarea"))
            {
                result.AddRange(Collect(element, style, depth));
            }

            return;
        }

        // An embed without a resource has no box, as in Chromium.
        if (name == "embed" && !element.HasAttribute("src") && !element.HasAttribute("type"))
        {
            return;
        }

        if (name is "br" or "wbr")
        {
            result.Add(new LayoutBox(name == "br" ? BoxKind.LineBreak : BoxKind.WordBreak, style, element));
            return;
        }

        style = Blockify(style);
        if (isReplaced)
        {
            result.Add(new LayoutBox(BoxKind.Replaced, style, element) { NaturalSize = options.ReplacedSizes?.GetNaturalSize(element) ?? DefaultSize(element) });
            return;
        }

        bool inline = style.Display is "inline" or "inline flow" or "ruby" or "ruby-text";
        var box = new LayoutBox(inline ? BoxKind.Inline : BoxKind.Block, style, element);
        // The options of a select live in its widget, not in the box tree (form control rendering is prompt 16).
        List<LayoutBox> children = name == "select" ? [] : Collect(element, style, depth);
        if (inline)
        {
            SplitInline(box, children, result);
        }
        else
        {
            Fill(box, children);
            if (style.Display == "list-item" && !style.ListMarkerInside)
            {
                var marker = new List<LayoutBox>();
                Pseudo(element, PseudoElementKind.Marker, marker);
                box.OutsideMarker = marker.Count > 0 ? marker[0] : null;
            }

            if (styles.GetPseudoStyle(element, PseudoElementKind.FirstLetter) is { } letter)
            {
                FirstLetter(box, element, LayoutStyle.From(letter, options.ScrollbarWidth));
            }

            result.Add(box);
        }
    }

    private static ReplacedSize DefaultSize(Element element)
    {
        string name = element.LocalName;
        if (name is "img" or "object" or "embed")
        {
            return new ReplacedSize(0, 0, null);
        }

        if (name != "canvas")
        {
            return new ReplacedSize(300, 150, null);
        }

        // HTML: the canvas bitmap dimensions (width/height attributes, default 300x150) are its natural size and ratio.
        double Dimension(string attribute, int fallback) =>
            int.TryParse(element.GetAttribute(attribute), NumberStyles.None, CultureInfo.InvariantCulture, out int v) ? v : fallback;
        double w = Dimension("width", 300), h = Dimension("height", 150);
        return new ReplacedSize(w, h, w > 0 && h > 0 ? w / h : null);
    }

    private static LayoutStyle Blockify(LayoutStyle style)
    {
        if (style.Float == FloatSide.None && !style.IsOutOfFlow)
        {
            return style;
        }

        string display = style.Display.StartsWith("inline-", StringComparison.Ordinal) ? style.Display[7..]
            : style.Display is "inline" || style.Display.StartsWith("table-", StringComparison.Ordinal) ? "block"
            : style.Display;
        return style with { Display = display == "block" && style.Display == "inline-block" ? "flow-root" : display };
    }

    private void Pseudo(Element element, PseudoElementKind kind, List<LayoutBox> result)
    {
        if (styles.GetGeneratedBox(element, kind) is not { } generated)
        {
            return;
        }

        var style = LayoutStyle.From(generated.Style, options.ScrollbarWidth);
        if (style.Display == "none")
        {
            return;
        }

        style = Blockify(style);
        bool inline = style.Display is "inline" or "contents";
        var box = new LayoutBox(inline ? BoxKind.Inline : BoxKind.Block, style, element, kind);
        var parts = new List<LayoutBox>();
        foreach (GeneratedPart part in generated.Parts)
        {
            if (part is GeneratedText { Text.Length: > 0 } text)
            {
                parts.Add(new LayoutBox(BoxKind.Text, style.Anonymous()) { Text = text.Text });
            }
        }

        if (inline)
        {
            SplitInline(box, parts, result);
        }
        else
        {
            Fill(box, parts);
            result.Add(box);
        }
    }

    /// <summary>CSS 2.1 9.2.1.1: an inline box containing block-level boxes is split around them.</summary>
    private static void SplitInline(LayoutBox inline, List<LayoutBox> children, List<LayoutBox> result)
    {
        LayoutBox current = inline;
        bool split = false;
        foreach (LayoutBox child in children)
        {
            if (child.IsInFlow && !child.IsInlineLevel)
            {
                result.Add(current);
                result.Add(child);
                current = new LayoutBox(BoxKind.Inline, inline.Style, inline.Element, inline.Pseudo);
                split = true;
            }
            else
            {
                current.Add(child);
            }
        }

        current.ChildrenAreInline = true;
        if (!split || current.Children.Count > 0 || inline.Element is not null)
        {
            result.Add(current);
        }
    }

    /// <summary>Adds children to a block container, creating anonymous block boxes and pruning collapsible white space.</summary>
    private static void Fill(LayoutBox box, List<LayoutBox> children)
    {
        bool hasBlock = children.Exists(c => c.IsInFlow && !c.IsInlineLevel);
        var run = new List<LayoutBox>();

        void Flush()
        {
            bool content = run.Exists(c => c.IsInFlow && !IsCollapsibleSpace(c));
            if (!content)
            {
                foreach (LayoutBox c in run.Where(c => !c.IsInFlow))
                {
                    box.Add(c);
                }
            }
            else if (hasBlock)
            {
                var anonymous = new LayoutBox(BoxKind.Block, box.Style.Anonymous()) { ChildrenAreInline = true };
                run.ForEach(anonymous.Add);
                box.Add(anonymous);
            }
            else
            {
                run.ForEach(box.Add);
                box.ChildrenAreInline = true;
            }

            run.Clear();
        }

        foreach (LayoutBox child in children)
        {
            if (child.IsInFlow && !child.IsInlineLevel)
            {
                Flush();
                box.Add(child);
            }
            else
            {
                run.Add(child);
            }
        }

        Flush();
    }

    private static bool IsCollapsibleSpace(LayoutBox box) => box.Kind == BoxKind.Text && !box.Style.PreservesWhiteSpace
        && box.Text!.All(c => c is ' ' or '\t' or '\r' or '\f' || (c == '\n' && !box.Style.PreservesNewlines));
}
