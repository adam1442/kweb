using System.Collections.Concurrent;
using Kweb.Syntax.Css;
using Kweb.Syntax.Html;

namespace Kweb.Dom.Selectors;

/// <summary>Context of a match.</summary>
public sealed record SelectorContext
{
    /// <summary>The <c>:scope</c> element; the document element when null.</summary>
    public Element? Scope { get; init; }

    /// <summary>Namespace prefixes declared by <c>@namespace</c>.</summary>
    public IReadOnlyDictionary<string, HtmlNamespace>? Namespaces { get; init; }
}

/// <summary>A compiled selector list, for <c>matches</c> and <c>querySelector</c>.</summary>
public sealed class SelectorQuery
{
    private const int CacheLimit = 512;
    private static readonly ConcurrentDictionary<string, SelectorQuery> Cache = new(StringComparer.Ordinal);
    private readonly CompiledSelector[] _selectors;

    private SelectorQuery(CompiledSelector[] selectors) => _selectors = selectors;

    /// <summary>Compiles selector text.</summary>
    /// <param name="selectors">The text.</param>
    /// <returns>The query.</returns>
    /// <exception cref="DomException"><c>SyntaxError</c> for invalid selectors.</exception>
    public static SelectorQuery Compile(string selectors)
    {
        ArgumentNullException.ThrowIfNull(selectors);
        if (Cache.TryGetValue(selectors, out SelectorQuery? cached))
        {
            return cached;
        }

        CssSelectorList list = CssSelectors.Parse(selectors) ?? throw new DomException("SyntaxError", "Invalid selector: " + selectors);
        SelectorQuery query = Compile(list);
        if (Cache.Count >= CacheLimit)
        {
            Cache.Clear();
        }

        Cache[selectors] = query;
        return query;
    }

    /// <summary>Compiles a parsed list.</summary>
    /// <param name="selectors">The list.</param>
    /// <param name="parent">What <c>&amp;</c> refers to.</param>
    /// <returns>The query.</returns>
    public static SelectorQuery Compile(CssSelectorList selectors, CssSelectorList? parent = null)
    {
        ArgumentNullException.ThrowIfNull(selectors);
        return new SelectorQuery(CompiledSelector.CompileList(selectors, parent));
    }

    /// <summary>Whether any selector without a pseudo-element matches.</summary>
    /// <param name="element">The element.</param>
    /// <param name="scope">The <c>:scope</c> element.</param>
    /// <returns>Match result.</returns>
    public bool Matches(Element element, Element? scope) => Matches(element, new SelectorContext { Scope = scope });

    /// <summary>Whether any selector without a pseudo-element matches.</summary>
    /// <param name="element">The element.</param>
    /// <param name="context">The context.</param>
    /// <returns>Match result.</returns>
    public bool Matches(Element element, SelectorContext context)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(context);
        foreach (CompiledSelector s in _selectors)
        {
            if (s.PseudoElement is null && SelectorMatcher.Matches(s, element, context))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The first matching descendant in tree order.</summary>
    /// <param name="root">The root, which is also the scope when it is an element.</param>
    /// <returns>The element or null.</returns>
    public Element? QueryFirst(Node root)
    {
        ArgumentNullException.ThrowIfNull(root);
        var context = new SelectorContext { Scope = root as Element };
        foreach (Element e in root.DescendantElements())
        {
            if (Matches(e, context))
            {
                return e;
            }
        }

        return null;
    }

    /// <summary>All matching descendants in tree order.</summary>
    /// <param name="root">The root, which is also the scope when it is an element.</param>
    /// <returns>A static list.</returns>
    public IReadOnlyList<Element> QueryAll(Node root)
    {
        ArgumentNullException.ThrowIfNull(root);
        var context = new SelectorContext { Scope = root as Element };
        return root.DescendantElements().Where(e => Matches(e, context)).ToList();
    }
}

// Right-to-left matching. The failure kinds prune backtracking (the technique used by Blink's SelectorChecker).
internal static class SelectorMatcher
{
    private enum Result
    {
        Matched,
        FailsLocally,
        FailsAllSiblings,
        FailsCompletely,
    }

    // Matches the originating element; the caller decides what to do with a pseudo-element.
    public static bool Matches(CompiledSelector selector, Element element, SelectorContext context) =>
        !selector.NeverMatches && Match(selector, selector.Compounds.Length - 1, element, context, null) == Result.Matched;

    private static Result Match(CompiledSelector s, int index, Element e, SelectorContext context, Element? anchor)
    {
        foreach (Simple simple in s.Compounds[index])
        {
            if (!MatchSimple(simple, e, context))
            {
                return Result.FailsLocally;
            }
        }

        if (index == 0)
        {
            return anchor is null || Related(anchor, s.Leading, e) ? Result.Matched : Result.FailsLocally;
        }

        switch (s.Combinators[index - 1])
        {
            case CssCombinator.Descendant:
                for (Element? p = e.ParentElement; p is not null; p = p.ParentElement)
                {
                    Result r = Match(s, index - 1, p, context, anchor);
                    if (r is Result.Matched or Result.FailsCompletely)
                    {
                        return r;
                    }
                }

                return Result.FailsCompletely;
            case CssCombinator.Child:
                if (e.ParentElement is not { } parent)
                {
                    return Result.FailsCompletely;
                }

                Result pr = Match(s, index - 1, parent, context, anchor);
                return pr is Result.Matched or Result.FailsCompletely ? pr : Result.FailsAllSiblings;
            case CssCombinator.NextSibling:
                return e.PreviousElementSibling is { } previous ? Match(s, index - 1, previous, context, anchor) : Result.FailsAllSiblings;
            case CssCombinator.SubsequentSibling:
                for (Element? p = e.PreviousElementSibling; p is not null; p = p.PreviousElementSibling)
                {
                    Result r = Match(s, index - 1, p, context, anchor);
                    if (r != Result.FailsLocally)
                    {
                        return r;
                    }
                }

                return Result.FailsAllSiblings;
            default:
                return Result.FailsCompletely;
        }
    }

    private static bool Related(Element anchor, CssCombinator combinator, Element e)
    {
        switch (combinator)
        {
            case CssCombinator.Child:
                return ReferenceEquals(e.ParentNode, anchor);
            case CssCombinator.Descendant:
                return !ReferenceEquals(anchor, e) && anchor.Contains(e);
            case CssCombinator.NextSibling:
                return ReferenceEquals(e.PreviousElementSibling, anchor);
            case CssCombinator.SubsequentSibling:
                for (Element? p = e.PreviousElementSibling; p is not null; p = p.PreviousElementSibling)
                {
                    if (ReferenceEquals(p, anchor))
                    {
                        return true;
                    }
                }

                return false;
            default:
                return false;
        }
    }

    private static bool Any(CompiledSelector[] list, Element e, SelectorContext context)
    {
        foreach (CompiledSelector s in list)
        {
            if (s.PseudoElement is null && Matches(s, e, context))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Has(CompiledSelector[] list, Element anchor, SelectorContext context)
    {
        foreach (CompiledSelector s in list)
        {
            if (s.NeverMatches || s.PseudoElement is not null)
            {
                continue;
            }

            int last = s.Compounds.Length - 1;
            bool siblings = s.Leading is CssCombinator.NextSibling or CssCombinator.SubsequentSibling;
            for (Element? root = siblings ? anchor.NextElementSibling : anchor; root is not null; root = siblings ? root.NextElementSibling : null)
            {
                if (siblings && Match(s, last, root, context, anchor) == Result.Matched)
                {
                    return true;
                }

                foreach (Element candidate in root.DescendantElements())
                {
                    if (Match(s, last, candidate, context, anchor) == Result.Matched)
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private static bool IsRoot(Element e) => e.ParentNode is Document;

    private static bool MatchSimple(Simple simple, Element e, SelectorContext context)
    {
        switch (simple)
        {
            case IdSimple id:
                return e.IdValue is { } value && string.Equals(value, id.Id, IdClassComparison(e));
            case ClassSimple c:
                StringComparison comparison = IdClassComparison(e);
                foreach (string name in e.Classes)
                {
                    if (string.Equals(name, c.Name, comparison))
                    {
                        return true;
                    }
                }

                return false;
            case TypeSimple t:
                return NamespaceMatches(t.Namespace, e.Namespace, context)
                    && (t.Name == "*" || string.Equals(e.LocalName, e.IsHtml ? t.LowerName : t.Name, StringComparison.Ordinal));
            case AttributeSimple a:
                return MatchAttribute(a, e, context);
            case PseudoSimple p:
                return MatchPseudo(p, e, context);
            case IsSimple logical:
                return Any(logical.List, e, context) != logical.Negated;
            case HasSimple has:
                return Has(has.List, e, context);
            case NthSimple nth:
                return MatchNth(nth, e, context);
            case LangSimple lang:
                string language = e.Language;
                return Array.Exists(lang.Ranges, r => LanguageMatches(r, language));
            case DirSimple dir:
                return e.Directionality == dir.Direction;
            case NestingSimple nesting:
                return nesting.Parent is { } parent ? Any(parent, e, context) : IsScope(e, context);
            default:
                return false;
        }
    }

    private static bool IsScope(Element e, SelectorContext context) => context.Scope is { } scope ? ReferenceEquals(e, scope) : IsRoot(e);

    private static StringComparison IdClassComparison(Element e) =>
        e.NodeDocument.QuirksMode == HtmlQuirksMode.Quirks ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private static bool NamespaceMatches(string? prefix, HtmlNamespace actual, SelectorContext context) => prefix switch
    {
        null or "*" => true,
        "" => actual == HtmlNamespace.None,
        _ => context.Namespaces is { } map && map.TryGetValue(prefix, out HtmlNamespace ns) && ns == actual,
    };

    private static bool MatchAttribute(AttributeSimple a, Element e, SelectorContext context)
    {
        string name = e.IsHtml ? a.LowerName : a.Name;
        foreach (DomAttribute attribute in e.Attributes)
        {
            // Without a prefix the selector refers to attributes in no namespace.
            bool namespaceOk = a.Namespace is null ? attribute.Namespace == HtmlNamespace.None : NamespaceMatches(a.Namespace, attribute.Namespace, context);
            if (!namespaceOk || !string.Equals(attribute.LocalName, name, StringComparison.Ordinal))
            {
                continue;
            }

            bool insensitive = a.Case == CssAttributeCase.Insensitive
                || (a.Case == CssAttributeCase.Default && e.IsHtml && attribute.Namespace == HtmlNamespace.None && HtmlCaseInsensitive(name));
            StringComparison comparison = insensitive ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            string actual = attribute.Value;
            string wanted = a.Value;

            // OrdinalIgnoreCase also folds non-ASCII letters; selectors require ASCII folding only.
            if (insensitive)
            {
                actual = DomNames.AsciiLower(actual);
                wanted = DomNames.AsciiLower(wanted);
                comparison = StringComparison.Ordinal;
            }

            bool matched = a.Match switch
            {
                CssAttributeMatch.Exists => true,
                CssAttributeMatch.Equals => string.Equals(actual, wanted, comparison),
                CssAttributeMatch.Includes => wanted.Length > 0 && wanted.AsSpan().IndexOfAny("\t\n\f\r ") < 0 && Array.IndexOf(DomTokenList.Split(actual), wanted) >= 0,
                CssAttributeMatch.DashMatch => string.Equals(actual, wanted, comparison) || actual.StartsWith(wanted + "-", comparison),
                CssAttributeMatch.Prefix => wanted.Length > 0 && actual.StartsWith(wanted, comparison),
                CssAttributeMatch.Suffix => wanted.Length > 0 && actual.EndsWith(wanted, comparison),
                CssAttributeMatch.Substring => wanted.Length > 0 && actual.Contains(wanted, comparison),
                _ => false,
            };
            if (matched)
            {
                return true;
            }
        }

        return false;
    }

    // HTML Standard, "Case-sensitivity of selectors".
    private static bool HtmlCaseInsensitive(string name) => name is "accept" or "accept-charset" or "align" or "alink" or "axis" or "bgcolor"
        or "charset" or "checked" or "clear" or "codetype" or "color" or "compact" or "declare" or "defer" or "dir" or "direction" or "disabled"
        or "enctype" or "face" or "frame" or "hreflang" or "http-equiv" or "lang" or "language" or "link" or "media" or "method" or "multiple"
        or "nohref" or "noresize" or "noshade" or "nowrap" or "readonly" or "rel" or "rev" or "rules" or "scope" or "scrolling" or "selected"
        or "shape" or "target" or "text" or "type" or "valign" or "valuetype" or "vlink";

    private static bool MatchPseudo(PseudoSimple p, Element e, SelectorContext context)
    {
        switch (p.Kind)
        {
            case PseudoKind.Root:
                return IsRoot(e);
            case PseudoKind.Scope:
                return IsScope(e, context);
            case PseudoKind.Empty:
                // Chromium: white space text makes an element non-empty (Selectors 4 differs, see ADR-0023).
                for (Node? c = e.FirstChild; c is not null; c = c.NextSibling)
                {
                    if (c is Element || c is Text { Data.Length: > 0 })
                    {
                        return false;
                    }
                }

                return true;
            case PseudoKind.FirstChild:
                return e.PreviousElementSibling is null;
            case PseudoKind.LastChild:
                return e.NextElementSibling is null;
            case PseudoKind.OnlyChild:
                return e.PreviousElementSibling is null && e.NextElementSibling is null;
            case PseudoKind.FirstOfType:
                return !HasSiblingOfType(e, forward: false);
            case PseudoKind.LastOfType:
                return !HasSiblingOfType(e, forward: true);
            case PseudoKind.OnlyOfType:
                return !HasSiblingOfType(e, forward: false) && !HasSiblingOfType(e, forward: true);
            case PseudoKind.Defined:
                return !e.IsHtml || !e.LocalName.Contains('-', StringComparison.Ordinal) || Flag(e, ElementState.Defined);
            case PseudoKind.Link:
                return e.Kind is HtmlElementKind.Anchor or HtmlElementKind.Area && e.HasAttribute("href");
            case PseudoKind.Disabled:
                return CanBeDisabled(e) && IsDisabled(e);
            case PseudoKind.Enabled:
                return CanBeDisabled(e) && !IsDisabled(e);
            case PseudoKind.Checked:
                return IsChecked(e);
            case PseudoKind.Required:
                return CanBeRequired(e) && (e.HasAttribute("required") || Flag(e, ElementState.Required));
            case PseudoKind.Optional:
                return CanBeRequired(e) && !e.HasAttribute("required") && !Flag(e, ElementState.Required);
            case PseudoKind.ReadWrite:
                return IsReadWrite(e);
            case PseudoKind.ReadOnly:
                return e.IsHtml && !IsReadWrite(e);
            case PseudoKind.Default:
                return IsDefault(e);
            case PseudoKind.Open:
                return e.Kind is HtmlElementKind.Details or HtmlElementKind.Dialog && e.HasAttribute("open");
            case PseudoKind.Indeterminate:
                return Flag(e, ElementState.Indeterminate) || (e.IsHtml && e.LocalName == "progress" && !e.HasAttribute("value"))
                    || IsInUncheckedRadioGroup(e);
            case PseudoKind.State:
                return Flag(e, p.State);
            default:
                return false;
        }
    }

    // HTML Standard, pseudo-classes: a radio button whose group contains no checked radio button is :indeterminate.
    private static bool IsInUncheckedRadioGroup(Element e)
    {
        if (!IsRadio(e) || IsChecked(e))
        {
            return false;
        }

        string? name = e.GetAttribute("name");
        if (string.IsNullOrEmpty(name))
        {
            return true;
        }

        Element? form = FormOwner(e);
        Element root = e;
        while (root.ParentElement is { } parent)
        {
            root = parent;
        }

        return !root.DescendantElements().Any(o => IsRadio(o) && o.GetAttribute("name") == name && IsChecked(o) && ReferenceEquals(FormOwner(o), form));

        static bool IsRadio(Element x) => x.IsHtml && x.LocalName == "input" && string.Equals(x.GetAttribute("type"), "radio", StringComparison.OrdinalIgnoreCase);

        static Element? FormOwner(Element x)
        {
            Element? p = x.ParentElement;
            while (p is not null && !(p.IsHtml && p.LocalName == "form"))
            {
                p = p.ParentElement;
            }

            return p;
        }
    }

    private static bool Flag(Element e, ElementState state) => (e.State & state) != 0;

    private static bool HasSiblingOfType(Element e, bool forward)
    {
        for (Element? s = forward ? e.NextElementSibling : e.PreviousElementSibling; s is not null; s = forward ? s.NextElementSibling : s.PreviousElementSibling)
        {
            if (SameType(s, e))
            {
                return true;
            }
        }

        return false;
    }

    private static bool SameType(Element a, Element b) => a.Namespace == b.Namespace && string.Equals(a.LocalName, b.LocalName, StringComparison.Ordinal);

    private static bool MatchNth(NthSimple nth, Element e, SelectorContext context)
    {
        int index = 1;
        if (nth.Of is { } of && !Any(of, e, context))
        {
            return false;
        }

        if (!nth.OfType && nth.Of is null && e.ParentNode is { } parent)
        {
            index = parent.ElementChildIndex(e, nth.FromEnd);
        }
        else
        {
            for (Element? s = Step(e, nth.FromEnd); s is not null; s = Step(s, nth.FromEnd))
            {
                if (nth.OfType ? SameType(s, e) : nth.Of is null || Any(nth.Of, s, context))
                {
                    index++;
                }
            }
        }

        // index = A*n + B for some n >= 0.
        long difference = (long)index - nth.B;
        return nth.A == 0 ? difference == 0 : difference % nth.A == 0 && difference / nth.A >= 0;

        static Element? Step(Element x, bool forward) => forward ? x.NextElementSibling : x.PreviousElementSibling;
    }

    // RFC 4647 §3.3.2 extended filtering, as required by Selectors 4 for :lang().
    private static bool LanguageMatches(string range, string tag)
    {
        if (range.Length == 0 || tag.Length == 0)
        {
            return range.Length == 0 && tag.Length == 0;
        }

        string[] r = range.Split('-');
        string[] t = tag.Split('-');
        if (r[0] != "*" && !string.Equals(r[0], t[0], StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        int ti = 1;
        for (int ri = 1; ri < r.Length;)
        {
            if (r[ri] == "*")
            {
                ri++;
            }
            else if (ti >= t.Length)
            {
                return false;
            }
            else if (string.Equals(r[ri], t[ti], StringComparison.OrdinalIgnoreCase))
            {
                ri++;
                ti++;
            }
            else if (t[ti].Length == 1)
            {
                return false;
            }
            else
            {
                ti++;
            }
        }

        return true;
    }

    private static bool CanBeDisabled(Element e) => e.Kind is HtmlElementKind.Button or HtmlElementKind.Input or HtmlElementKind.Select
        or HtmlElementKind.TextArea or HtmlElementKind.OptGroup or HtmlElementKind.Option or HtmlElementKind.FieldSet;

    private static bool CanBeRequired(Element e) => e.Kind is HtmlElementKind.Input or HtmlElementKind.Select or HtmlElementKind.TextArea;

    private static bool IsDisabled(Element e)
    {
        if (e.HasAttribute("disabled") || Flag(e, ElementState.Disabled))
        {
            return true;
        }

        if (e.Kind == HtmlElementKind.OptGroup)
        {
            return false;
        }

        if (e.Kind == HtmlElementKind.Option)
        {
            return e.ParentElement is { Kind: HtmlElementKind.OptGroup } group && group.HasAttribute("disabled");
        }

        // A disabled fieldset disables its descendants, except those in its first legend.
        for (Element child = e; child.ParentElement is { } p; child = p)
        {
            if (p.Kind == HtmlElementKind.FieldSet && p.HasAttribute("disabled")
                && !ReferenceEquals(child, p.Children.FirstOrDefault(c => c.Kind == HtmlElementKind.Legend)))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsDefault(Element e)
    {
        if (!e.IsHtml)
        {
            return false;
        }

        string type = DomNames.AsciiLower(e.GetAttribute("type") ?? string.Empty);
        if (e.LocalName == "option")
        {
            return e.HasAttribute("selected");
        }

        if (e.LocalName == "input" && type is "checkbox" or "radio")
        {
            return e.HasAttribute("checked");
        }

        bool submit = (e.LocalName == "button" && type is "" or "submit") || (e.LocalName == "input" && type is "submit" or "image");
        if (!submit)
        {
            return false;
        }

        for (Element? f = e.ParentElement; f is not null; f = f.ParentElement)
        {
            if (f.LocalName == "form")
            {
                foreach (Element d in f.DescendantElements())
                {
                    string t = DomNames.AsciiLower(d.GetAttribute("type") ?? string.Empty);
                    if ((d.LocalName == "button" && t is "" or "submit") || (d.LocalName == "input" && t is "submit" or "image"))
                    {
                        return ReferenceEquals(d, e);
                    }
                }
            }
        }

        return false;
    }

    private static bool IsChecked(Element e)
    {
        bool option = e.Kind == HtmlElementKind.Option;
        if (!option && !(e.Kind == HtmlElementKind.Input && (IsType(e, "checkbox") || IsType(e, "radio"))))
        {
            return false;
        }

        return Flag(e, ElementState.CheckedDirty) ? Flag(e, ElementState.Checked) : e.HasAttribute(option ? "selected" : "checked");

        static bool IsType(Element e, string type) => string.Equals(e.GetAttribute("type"), type, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsReadWrite(Element e)
    {
        if (e.Kind is HtmlElementKind.Input or HtmlElementKind.TextArea)
        {
            string type = DomNames.AsciiLower(e.GetAttribute("type") ?? string.Empty);
            bool textual = e.Kind == HtmlElementKind.TextArea
                || type is not ("hidden" or "range" or "color" or "checkbox" or "radio" or "file" or "submit" or "image" or "reset" or "button");
            return textual && !e.HasAttribute("readonly") && !IsDisabled(e);
        }

        for (Element? x = e; x is not null; x = x.ParentElement)
        {
            if (x.GetAttribute("contenteditable") is { } editable)
            {
                string v = DomNames.AsciiLower(editable);
                if (v is "" or "true" or "plaintext-only")
                {
                    return true;
                }

                if (v == "false")
                {
                    return false;
                }
            }
        }

        return false;
    }
}
