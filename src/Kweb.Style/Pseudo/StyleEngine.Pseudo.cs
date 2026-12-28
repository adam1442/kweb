#pragma warning disable CA1308 // CSS keywords are ASCII; lower-casing is the normalisation the specifications prescribe.
using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Kweb.Dom;
using Kweb.Dom.Selectors;
using Kweb.Style.Media;
using Kweb.Syntax.Css;

namespace Kweb.Style;

public sealed partial class StyleEngine
{
    private readonly Dictionary<(Element, PseudoElementKind), ComputedStyle?> _pseudoCache = [];
    private readonly Dictionary<(Element, PseudoElementKind), GeneratedBox?> _generated = [];
    private bool _generatedValid;

    /// <summary>
    /// Hands a new host environment to the engine. Rules are collected again only when a media feature that some
    /// <c>@media</c>/<c>@import</c> condition mentions changed; a viewport size change recomputes styles for viewport units.
    /// </summary>
    /// <param name="environment">The new environment.</param>
    /// <returns>True when styles may have changed.</returns>
    public bool SetMediaEnvironment(MediaEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        IReadOnlySet<string> changed = (_options.Media ?? new MediaEnvironment()).ChangedFeatures(environment);
        bool size = changed.Contains("width") || changed.Contains("height");
        _options = _options with
        {
            Media = environment,
            Lengths = size ? _options.Lengths with { ViewportWidth = environment.Width, ViewportHeight = environment.Height } : _options.Lengths,
        };
        if (changed.Overlaps(_mediaFeatures))
        {
            Invalidate();
            return true;
        }

        if (size)
        {
            _allDirty = true;
        }

        return size;
    }

    /// <summary>Re-evaluates the container queries below <paramref name="container"/> after layout changed its size.</summary>
    /// <param name="container">The query container.</param>
    public void InvalidateContainerQueries(Element container)
    {
        ArgumentNullException.ThrowIfNull(container);
        // Container rules and cq* units both depend on the size.
        if (_hasContainerRules || _options.ContainerQueries is not null)
        {
            _dirty.UnionWith(container.DescendantElements());
            _generatedValid = false;
        }
    }

    /// <summary>Marks every style stale after the fonts behind <see cref="StyleEngineOptions.FontMetrics"/> changed.</summary>
    public void InvalidateFontMetrics()
    {
        _matched.Clear();
        _pseudoCache.Clear();
        if (_document.DocumentElement is { } root)
        {
            _dirty.Add(root);
            _dirty.UnionWith(root.DescendantElements());
        }

        _generatedValid = false;
    }

    /// <summary>The computed style of a pseudo-element, or null when no rule of the cascade styles it.</summary>
    /// <param name="element">The originating element.</param>
    /// <param name="kind">The pseudo-element.</param>
    /// <returns>The style (inheriting from the element), or null.</returns>
    public ComputedStyle? GetPseudoStyle(Element element, PseudoElementKind kind)
    {
        ArgumentNullException.ThrowIfNull(element);
        Recalc();
        if (!_styles.TryGetValue(element, out ComputedStyle? parent))
        {
            return null;
        }

        if (_pseudoCache.TryGetValue((element, kind), out ComputedStyle? cached))
        {
            return cached;
        }

        string name = PseudoElementNames.Of(kind);
        var matches = new List<RuleMatch<Rule>>();
        _index.Match(element, matches, new SelectorContext(), null);
        ComputedStyle? result = null;
        if (matches.Any(m => string.Equals(m.PseudoElement, name, StringComparison.OrdinalIgnoreCase)))
        {
            ComputedStyle? root = _document.DocumentElement is { } r ? _styles.GetValueOrDefault(r) : null;
            result = Cascade(element, parent, root, matches, name);
        }

        _pseudoCache[(element, kind)] = result;
        return result;
    }

    /// <summary>
    /// The style <paramref name="element"/> (or one of its pseudo-elements) would have if it inherited from
    /// <paramref name="parent"/>. Layout uses it for the fictional tag sequence of <c>::first-line</c> (css-pseudo-4).
    /// </summary>
    /// <param name="element">A styled element.</param>
    /// <param name="parent">The style to inherit from.</param>
    /// <param name="kind">The pseudo-element, or null for the element itself.</param>
    /// <returns>The style.</returns>
    public ComputedStyle GetStyleInheritingFrom(Element element, ComputedStyle parent, PseudoElementKind? kind = null)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(parent);
        Recalc();
        var matches = new List<RuleMatch<Rule>>();
        _index.Match(element, matches, new SelectorContext(), null);
        ComputedStyle? root = _document.DocumentElement is { } r ? _styles.GetValueOrDefault(r) : null;
        return Cascade(element, parent, root, matches, kind is { } k ? PseudoElementNames.Of(k) : null);
    }

    /// <summary>
    /// The generated box of <c>::before</c>, <c>::after</c> or <c>::marker</c> with counters, quotes and attributes resolved,
    /// or null when the pseudo-element generates no box.
    /// </summary>
    /// <param name="element">The originating element.</param>
    /// <param name="kind">Before, after or marker.</param>
    /// <returns>The box description for layout.</returns>
    public GeneratedBox? GetGeneratedBox(Element element, PseudoElementKind kind)
    {
        ArgumentNullException.ThrowIfNull(element);
        Recalc();
        if (!_generatedValid)
        {
            ResolveGenerated();
        }

        return _generated.GetValueOrDefault((element, kind));
    }

    private bool _hasContainerRules;

    private sealed class Counter(long value, List<Counter> frame)
    {
        public long Value { get; set; } = value;

        public List<Counter> Frame { get; } = frame;
    }

    // One tree-order walk assigns counter values, quote depth and list markers (CSS Lists 3, section 4).
    private void ResolveGenerated()
    {
        _generated.Clear();
        _pseudoCache.Clear();
        _generatedValid = true;
        if (_document.DocumentElement is not { } root)
        {
            return;
        }

        var names = new Dictionary<string, List<Counter>>(StringComparer.Ordinal);
        var frames = new Stack<List<Counter>>();
        var frameNames = new Stack<List<string>>();
        frames.Push([]);
        frameNames.Push([]);
        int quoteDepth = 0;
        var stack = new Stack<(Element Element, bool Exit)>();
        stack.Push((root, false));
        while (stack.Count > 0)
        {
            (Element e, bool exit) = stack.Pop();
            if (exit)
            {
                Pseudo(e, PseudoElementKind.After);
                Pop();
                continue;
            }

            ComputedStyle? style = _styles.GetValueOrDefault(e);
            string display = style?.GetPropertyValue("display") ?? "none";
            if (style is null || display == "none")
            {
                continue;
            }

            bool box = display != "contents";
            if (box)
            {
                ApplyCounters(e, style, display);
            }

            frames.Push([]);
            frameNames.Push([]);
            if (box && display.Contains("list-item", StringComparison.Ordinal))
            {
                Marker(e, style);
            }

            Pseudo(e, PseudoElementKind.Before);
            stack.Push((e, true));
            for (Node? c = e.LastChild; c is not null; c = c.PreviousSibling)
            {
                if (c is Element child)
                {
                    stack.Push((child, false));
                }
            }
        }

        void Pop()
        {
            List<Counter> frame = frames.Pop();
            List<string> frameName = frameNames.Pop();
            for (int i = frame.Count - 1; i >= 0; i--)
            {
                List<Counter> list = names[frameName[i]];
                list.RemoveAt(list.Count - 1);
            }
        }

        Counter? Innermost(string name) => names.TryGetValue(name, out List<Counter>? l) && l.Count > 0 ? l[^1] : null;

        void Instantiate(string name, long value)
        {
            // The element's own counters live in the frame of its parent (siblings share the scope).
            List<Counter> frame = frames.Peek();
            List<string> frameName = frameNames.Peek();
            if (!names.TryGetValue(name, out List<Counter>? list))
            {
                names[name] = list = [];
            }

            if (list.Count > 0 && ReferenceEquals(list[^1].Frame, frame))
            {
                // The innermost counter was made by this element or a previous sibling: replace it.
                int at = frame.IndexOf(list[^1]);
                list.RemoveAt(list.Count - 1);
                frame.RemoveAt(at);
                frameName.RemoveAt(at);
            }

            var counter = new Counter(value, frame);
            list.Add(counter);
            frame.Add(counter);
            frameName.Add(name);
        }

        void ApplyCounters(Element e, ComputedStyle style, string display)
        {
            bool IsListItem() => display.Contains("list-item", StringComparison.Ordinal);
            List<(string Name, long Value)> reset = ParseCounters(style.GetPropertyValue("counter-reset"), 0);
            List<(string Name, long Value)> increment = ParseCounters(style.GetPropertyValue("counter-increment"), 1);
            List<(string Name, long Value)> set = ParseCounters(style.GetPropertyValue("counter-set"), 0);
            bool reversed = ListOwner(e) is { LocalName: "ol" } po && po.HasAttribute("reversed");
            // Lists own a list-item counter implicitly (Chromium reports counter-reset: none for them).
            if (e.IsHtml && e.LocalName is "ol" or "ul" or "menu" or "dir" && !reset.Exists(r => r.Name == "list-item"))
            {
                reset.Add(("list-item", 0));
            }

            if (e.LocalName == "ol" && e.IsHtml)
            {
                int at = reset.FindIndex(r => r.Name == "list-item");
                if (at >= 0)
                {
                    long? start = e.GetAttribute("start") is { } sa && long.TryParse(sa.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long sv) ? sv : null;
                    bool rev = e.HasAttribute("reversed");
                    long first = start ?? (rev ? OwnedItems(e) : 1);
                    reset[at] = ("list-item", rev ? first + 1 : first - 1);
                }
            }

            foreach ((string name, long value) in reset)
            {
                Instantiate(name, value);
            }

            if (IsListItem() && !increment.Any(i => i.Name == "list-item"))
            {
                increment.Add(("list-item", reversed ? -1 : 1));
            }

            foreach ((string name, long value) in increment)
            {
                (Innermost(name) ?? Make(name)).Value += value;
            }

            if (e.LocalName == "li" && e.IsHtml && e.GetAttribute("value") is { } va && long.TryParse(va.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long lv))
            {
                set.Add(("list-item", lv));
            }

            foreach ((string name, long value) in set)
            {
                (Innermost(name) ?? Make(name)).Value = value;
            }

            Counter Make(string name)
            {
                Instantiate(name, 0);
                return Innermost(name)!;
            }
        }

        void Pseudo(Element e, PseudoElementKind kind)
        {
            ComputedStyle? ps = GetPseudoStyle(e, kind);
            if (ps is null || ps.GetPropertyValue("display") == "none")
            {
                return;
            }

            string content = ps.GetPropertyValue("content");
            if (content is "none" or "normal" or "")
            {
                return;
            }

            // The pseudo-element is the first or last child of e: its own counters live in e's child frame.
            foreach ((string name, long value) in ParseCounters(ps.GetPropertyValue("counter-reset"), 0))
            {
                Instantiate(name, value);
            }

            foreach ((string name, long value) in ParseCounters(ps.GetPropertyValue("counter-increment"), 1))
            {
                if (Innermost(name) is null)
                {
                    Instantiate(name, 0);
                }

                Innermost(name)!.Value += value;
            }

            foreach ((string name, long value) in ParseCounters(ps.GetPropertyValue("counter-set"), 0))
            {
                if (Innermost(name) is null)
                {
                    Instantiate(name, 0);
                }

                Innermost(name)!.Value = value;
            }

            (List<GeneratedPart> parts, string? alt) = ResolveContent(e, content, ps, ref quoteDepth, Innermost, names);
            _generated[(e, kind)] = new GeneratedBox(e, kind, ps, parts, alt);
        }

        void Marker(Element e, ComputedStyle style)
        {
            ComputedStyle ms = GetPseudoStyle(e, PseudoElementKind.Marker) ?? style;
            string content = ms.GetPropertyValue("content");
            if (content is not ("normal" or "none" or ""))
            {
                (List<GeneratedPart> parts, string? alt) = ResolveContent(e, content, ms, ref quoteDepth, Innermost, names);
                _generated[(e, PseudoElementKind.Marker)] = new GeneratedBox(e, PseudoElementKind.Marker, ms, parts, alt);
                return;
            }

            if (content == "none")
            {
                return;
            }

            var result = new List<GeneratedPart>();
            if (ms.GetValue("list-style-image") is CssUrl image)
            {
                result.Add(new GeneratedImage(image.Url));
            }
            else
            {
                long value = Innermost("list-item")?.Value ?? 0;
                string type = ms.GetPropertyValue("list-style-type");
                if (type == "none")
                {
                    return;
                }

                string text = ms.GetValue("list-style-type") is CssString s
                    ? s.Value
                    : _registered.CounterStyles.Marker(type, value);
                result.Add(new GeneratedText(text));
            }

            _generated[(e, PseudoElementKind.Marker)] = new GeneratedBox(e, PseudoElementKind.Marker, ms, result, null);
        }
    }

    // The list an item belongs to is its nearest ol, ul or menu ancestor (HTML Standard, "the li element").
    private static Element? ListOwner(Element item)
    {
        for (Element? p = item.ParentElement; p is not null; p = p.ParentElement)
        {
            if (p.IsHtml && p.LocalName is "ol" or "ul" or "menu")
            {
                return p;
            }
        }

        return null;
    }

    private int OwnedItems(Element list) => list.DescendantElements()
        .Count(c => c.IsHtml && c.LocalName == "li" && ReferenceEquals(ListOwner(c), list) && _styles.GetValueOrDefault(c)?.GetPropertyValue("display") != "none");

    private static List<(string Name, long Value)> ParseCounters(string text, long defaultValue)
    {
        var result = new List<(string, long)>();
        if (text is "" or "none")
        {
            return result;
        }

        ImmutableArray<CssComponentValue> values = CssSyntaxParser.ParseComponentValueList(text, null);
        string? pending = null;
        foreach (CssComponentValue v in values)
        {
            switch (v)
            {
                case CssToken { Kind: CssTokenKind.Ident } id:
                    if (pending is not null)
                    {
                        result.Add((pending, defaultValue));
                    }

                    pending = id.Value;
                    break;
                case CssToken { Kind: CssTokenKind.Number } n when pending is not null:
                    result.Add((pending, (long)n.Number));
                    pending = null;
                    break;
                default:
                    break;
            }
        }

        if (pending is not null)
        {
            result.Add((pending, defaultValue));
        }

        return result;
    }

    private (List<GeneratedPart>, string?) ResolveContent(
        Element element, string content, ComputedStyle style, ref int quoteDepth, Func<string, Counter?> innermost, Dictionary<string, List<Counter>> names)
    {
        var parts = new List<GeneratedPart>();
        var alt = new StringBuilder();
        bool inAlt = false;
        void Add(string text)
        {
            if (inAlt)
            {
                alt.Append(text);
            }
            else if (parts.Count > 0 && parts[^1] is GeneratedText last)
            {
                parts[^1] = new GeneratedText(last.Text + text);
            }
            else
            {
                parts.Add(new GeneratedText(text));
            }
        }

        string[] quotes = QuotePairs(style.GetPropertyValue("quotes"));
        foreach (CssComponentValue v in CssSyntaxParser.ParseComponentValueList(content, null))
        {
            switch (v)
            {
                case CssToken { Kind: CssTokenKind.Whitespace }:
                    break;
                case CssToken { Kind: CssTokenKind.Delim } d when d.IsDelim('/'):
                    inAlt = true;
                    break;
                case CssToken { Kind: CssTokenKind.QuotedString } q:
                    Add(q.Value);
                    break;
                case CssToken { Kind: CssTokenKind.Url } u when !inAlt:
                    parts.Add(new GeneratedImage(u.Value));
                    break;
                case CssToken { Kind: CssTokenKind.Ident } id:
                    switch (id.Value.ToLowerInvariant())
                    {
                        case "open-quote":
                            if (quotes.Length > 0)
                            {
                                Add(quotes[Math.Min(quoteDepth, quotes.Length / 2 - 1) * 2]);
                            }

                            quoteDepth++;
                            break;
                        case "close-quote":
                            if (quoteDepth > 0)
                            {
                                quoteDepth--;
                                if (quotes.Length > 0)
                                {
                                    Add(quotes[(Math.Min(quoteDepth, quotes.Length / 2 - 1) * 2) + 1]);
                                }
                            }

                            break;
                        case "no-open-quote":
                            quoteDepth++;
                            break;
                        case "no-close-quote":
                            quoteDepth = Math.Max(0, quoteDepth - 1);
                            break;
                        default:
                            break;
                    }

                    break;
                case CssFunction f:
                    ImmutableArray<CssComponentValue> args = f.Value;
                    List<List<CssComponentValue>> split = SplitCommas(args);
                    switch (f.Name.ToLowerInvariant())
                    {
                        case "counter" when split.Count is 1 or 2 && Name(split[0]) is { } cn:
                            Add(_registered.CounterStyles.Format(StyleName(split, 1), innermost(cn)?.Value ?? 0));
                            break;
                        case "counters" when split.Count is 2 or 3 && Name(split[0]) is { } csn && split[1] is [CssToken { Kind: CssTokenKind.QuotedString } sep]:
                            string style2 = StyleName(split, 2);
                            Add(string.Join(sep.Value, (names.TryGetValue(csn, out List<Counter>? list) && list.Count > 0 ? list.Select(c => c.Value) : [0L]).Select(v => _registered.CounterStyles.Format(style2, v))));
                            break;
                        case "attr" when Name(split[0]) is { } an:
                            Add(element.GetAttribute(an) ?? string.Empty);
                            break;
                        case "url":
                        case "image-set":
                            if (!inAlt && f.Name.Equals("url", StringComparison.OrdinalIgnoreCase) && args is [CssToken { Kind: CssTokenKind.QuotedString } uq, ..])
                            {
                                parts.Add(new GeneratedImage(uq.Value));
                            }

                            break;
                        default:
                            break;
                    }

                    break;
                default:
                    break;
            }
        }

        return (parts, inAlt ? alt.ToString() : null);

        static string? Name(List<CssComponentValue> l) => l.Where(x => x is not CssToken { Kind: CssTokenKind.Whitespace }).ToList() is [CssToken { Kind: CssTokenKind.Ident } t] ? t.Value : null;
        static string StyleName(List<List<CssComponentValue>> l, int index) => l.Count > index && Name(l[index]) is { } s ? s : "decimal";
    }

    private static List<List<CssComponentValue>> SplitCommas(ImmutableArray<CssComponentValue> values)
    {
        var result = new List<List<CssComponentValue>> { new() };
        foreach (CssComponentValue v in values)
        {
            if (v is CssToken { Kind: CssTokenKind.Comma })
            {
                result.Add([]);
            }
            else if (v is not CssToken { Kind: CssTokenKind.Whitespace })
            {
                result[^1].Add(v);
            }
        }

        return result;
    }

    // Pairs of open/close strings, outermost first. "auto" gives the English quotes (the document language is not consulted yet).
    private static string[] QuotePairs(string computed)
    {
        if (computed == "none")
        {
            return [string.Empty, string.Empty];
        }

        string[] strings = [.. CssSyntaxParser.ParseComponentValueList(computed, null).OfType<CssToken>().Where(t => t.Kind == CssTokenKind.QuotedString).Select(t => t.Value)];
        return strings.Length >= 2 && strings.Length % 2 == 0 ? strings : ["\u201C", "\u201D", "\u2018", "\u2019"];
    }
}
