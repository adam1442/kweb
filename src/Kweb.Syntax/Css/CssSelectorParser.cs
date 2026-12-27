using System.Collections.Immutable;

namespace Kweb.Syntax.Css;

/// <summary>How a selector list is parsed.</summary>
public enum CssSelectorContext
{
    /// <summary>A style rule prelude (or any <c>&lt;selector-list&gt;</c>): absolute selectors, <c>&amp;</c> allowed.</summary>
    Standard,

    /// <summary>A nested style rule prelude: relative selectors; selectors without <c>&amp;</c> are implicitly nested.</summary>
    Nested,

    /// <summary>A rule inside <c>@scope</c>: relative selectors are allowed, no implicit <c>&amp;</c> is inserted when serializing.</summary>
    Scoped,

    /// <summary>A <c>&lt;relative-selector-list&gt;</c> such as the argument of <c>:has()</c>.</summary>
    Relative,
}

/// <summary>Entry points of the Selectors Level 4 parser.</summary>
public static class CssSelectors
{
    /// <summary>Parses a selector list from text; returns null (and reports why) when the list is invalid.</summary>
    public static CssSelectorList? Parse(string text, DiagnosticBag? diagnostics = null, CssSelectorContext context = CssSelectorContext.Standard)
    {
        ArgumentNullException.ThrowIfNull(text);
        var values = CssSyntaxParser.ParseComponentValueList(text, diagnostics);
        return ParseValues(values, diagnostics, context, new TextSpan(0, text.Length));
    }

    /// <summary>Parses a selector list from component values (for example the prelude of a style rule).</summary>
    public static CssSelectorList? ParseValues(ImmutableArray<CssComponentValue> values, DiagnosticBag? diagnostics, CssSelectorContext context) =>
        ParseValues(values, diagnostics, context, null);

    internal static CssSelectorList? ParseValues(ImmutableArray<CssComponentValue> values, DiagnosticBag? diagnostics, CssSelectorContext context, TextSpan? span)
    {
        var p = new CssSelectorParser(diagnostics, context);
        CssSelectorList? list = p.ParseList(values, 0, values.Length, forgiving: false, relative: context == CssSelectorContext.Relative, topLevel: true, span ?? SpanOf(values));
        if (list is null)
        {
            p.ReportFailure(span ?? SpanOf(values));
        }

        return list;
    }

    private static TextSpan SpanOf(ImmutableArray<CssComponentValue> v) =>
        v.Length == 0 ? default : TextSpan.FromBounds(v[0].Span.Start, v[^1].Span.End);
}

internal sealed class CssSelectorParser
{
    private readonly DiagnosticBag? _diagnostics;
    private readonly CssSelectorContext _context;
    private CssSelectorFeatures _features;
    private string? _error;
    private TextSpan _errorSpan;
    private bool _errorIsReported;
    private int _argDepth;
    private int _nestingSeen;

    public CssSelectorParser(DiagnosticBag? diagnostics, CssSelectorContext context)
    {
        _diagnostics = diagnostics;
        _context = context;
    }

    public void ReportFailure(TextSpan fallback)
    {
        if (_errorIsReported)
        {
            return;
        }

        _errorIsReported = true;
        _diagnostics?.Report(CssDiagnostics.InvalidSelector, _error is null ? fallback : _errorSpan, _error ?? "syntax error");
    }

    private static bool IsWs(CssComponentValue v) => v is CssToken { Kind: CssTokenKind.Whitespace };

    private bool Fail(string message, TextSpan span)
    {
        if (_error is null)
        {
            _error = message;
            _errorSpan = span;
        }

        return false;
    }

    public CssSelectorList? ParseList(ImmutableArray<CssComponentValue> v, int start, int end, bool forgiving, bool relative, bool topLevel, TextSpan span)
    {
        var selectors = ImmutableArray.CreateBuilder<CssComplexSelector>();
        CssSelectorFeatures saved = _features;
        _features = CssSelectorFeatures.None;
        int segStart = start;
        for (int i = start; i <= end; i++)
        {
            if (i < end && v[i] is not CssToken { Kind: CssTokenKind.Comma })
            {
                continue;
            }

            string? savedError = _error;
            TextSpan savedSpan = _errorSpan;
            var segSpan = i > segStart ? TextSpan.FromBounds(v[segStart].Span.Start, v[i - 1].Span.End) : span;
            CssComplexSelector? c = ParseComplex(v, segStart, i, relative, segSpan);
            if (c is null)
            {
                if (!forgiving)
                {
                    _features |= saved;
                    return null;
                }

                _error = savedError;
                _errorSpan = savedSpan;
                _diagnostics?.Add(Diagnostic.Create(CssDiagnostics.InvalidSelector, DiagnosticSeverity.Information, segSpan, "invalid item in a forgiving selector list is ignored"));
            }
            else
            {
                selectors.Add(c);
            }

            segStart = i + 1;
        }

        _ = topLevel;
        CssSelectorFeatures mine = _features;
        _features = saved | mine;
        return new CssSelectorList(span, selectors.ToImmutable(), forgiving, mine);
    }

    private CssComplexSelector? ParseComplex(ImmutableArray<CssComponentValue> v, int start, int end, bool relative, TextSpan segSpan)
    {
        int i = start;
        while (i < end && IsWs(v[i]))
        {
            i++;
        }

        while (end > i && IsWs(v[end - 1]))
        {
            end--;
        }

        if (i >= end)
        {
            Fail("empty selector", segSpan);
            return null;
        }

        int selStart = v[i].Span.Start;
        CssCombinator? leading = null;
        if (relative || (_context is CssSelectorContext.Nested or CssSelectorContext.Scoped && _argDepth == 0))
        {
            if (TryCombinator(v[i], out CssCombinator lc))
            {
                leading = lc;
                _features |= CssSelectorFeatures.Relative;
                i++;
                while (i < end && IsWs(v[i]))
                {
                    i++;
                }
            }
        }

        var compounds = ImmutableArray.CreateBuilder<CssCompoundSelector>();
        var combinators = ImmutableArray.CreateBuilder<CssCombinator>();
        int nestingBefore = _nestingSeen;
        while (true)
        {
            if (i >= end)
            {
                Fail("a combinator must be followed by a compound selector", segSpan);
                return null;
            }

            CssCompoundSelector? comp = ParseCompound(v, ref i, end);
            if (comp is null)
            {
                return null;
            }

            compounds.Add(comp);
            bool sawWs = false;
            while (i < end && IsWs(v[i]))
            {
                i++;
                sawWs = true;
            }

            if (i >= end)
            {
                break;
            }

            if (TryCombinator(v[i], out CssCombinator comb))
            {
                if (comb == CssCombinator.Column)
                {
                    _features |= CssSelectorFeatures.ColumnCombinator;
                    _diagnostics?.Report(CssDiagnostics.ColumnCombinatorUnsupported, v[i].Span);
                }

                combinators.Add(comb);
                i++;
                while (i < end && IsWs(v[i]))
                {
                    i++;
                }

                continue;
            }

            if (!sawWs)
            {
                Fail("unexpected " + Describe(v[i]), v[i].Span);
                return null;
            }

            combinators.Add(CssCombinator.Descendant);
        }

        // Pseudo-elements may only appear in the last compound.
        for (int k = 0; k < compounds.Count - 1; k++)
        {
            foreach (CssSimpleSelector s in compounds[k].Parts)
            {
                if (s is CssPseudoElementSelector pe && !IsTreeAbiding(pe))
                {
                    Fail("a pseudo-element must be in the last compound selector", s.Span);
                    return null;
                }
            }
        }

        bool implicitNesting = _context == CssSelectorContext.Nested && _argDepth == 0 && _nestingSeen == nestingBefore;
        return new CssComplexSelector(TextSpan.FromBounds(selStart, v[end - 1].Span.End), leading, implicitNesting, compounds.ToImmutable(), combinators.ToImmutable());
    }

    private static bool IsTreeAbiding(CssPseudoElementSelector pe) => pe.Name is "part" or "slotted";

    private static string Describe(CssComponentValue v) => v switch
    {
        CssToken t => t.Kind == CssTokenKind.Delim ? $"'{t.Value}'" : t.Kind.ToString(),
        CssFunction f => $"function {f.Name}()",
        _ => "block",
    };

    private static bool TryCombinator(CssComponentValue v, out CssCombinator c)
    {
        c = default;
        if (v is not CssToken t)
        {
            return false;
        }

        if (t.Kind == CssTokenKind.Column)
        {
            c = CssCombinator.Column;
            return true;
        }

        if (t.Kind != CssTokenKind.Delim)
        {
            return false;
        }

        switch (t.DelimChar)
        {
            case '>':
                c = CssCombinator.Child;
                return true;
            case '+':
                c = CssCombinator.NextSibling;
                return true;
            case '~':
                c = CssCombinator.SubsequentSibling;
                return true;
            default:
                return false;
        }
    }

    private CssCompoundSelector? ParseCompound(ImmutableArray<CssComponentValue> v, ref int i, int end)
    {
        var parts = ImmutableArray.CreateBuilder<CssSimpleSelector>();
        int start = v[i].Span.Start;
        bool seenPseudoElement = false;

        // optional type / universal selector with namespace
        if (TryParseTypeSelector(v, ref i, end, out CssTypeSelector? type, out bool typeFailed))
        {
            parts.Add(type!);
        }
        else if (typeFailed)
        {
            return null;
        }

        while (i < end)
        {
            CssComponentValue cv = v[i];
            if (cv is CssToken t)
            {
                switch (t.Kind)
                {
                    case CssTokenKind.Hash:
                        if (!t.IsIdHash)
                        {
                            Fail("'#" + t.Value + "' is not a valid id selector", t.Span);
                            return null;
                        }

                        parts.Add(new CssIdSelector(t.Span, t.Value));
                        i++;
                        continue;
                    case CssTokenKind.Delim when t.DelimChar == '.':
                        if (i + 1 < end && v[i + 1] is CssToken { Kind: CssTokenKind.Ident } cls && cls.Span.Start == t.Span.End)
                        {
                            parts.Add(new CssClassSelector(TextSpan.FromBounds(t.Span.Start, cls.Span.End), cls.Value));
                            i += 2;
                            continue;
                        }

                        Fail("'.' must be followed by a class name", t.Span);
                        return null;
                    case CssTokenKind.Delim when t.DelimChar == '&':
                        _nestingSeen++;
                        _features |= CssSelectorFeatures.NestingSelector;
                        parts.Add(new CssNestingSelector(t.Span));
                        i++;
                        continue;
                    case CssTokenKind.Colon:
                        {
                            CssSimpleSelector? p = ParsePseudo(v, ref i, end, seenPseudoElement);
                            if (p is null)
                            {
                                return null;
                            }

                            seenPseudoElement |= p is CssPseudoElementSelector;
                            parts.Add(p);
                            continue;
                        }

                    default:
                        break;
                }
            }
            else if (cv is CssSimpleBlock { Opener: CssTokenKind.LeftBracket } block)
            {
                CssAttributeSelector? attr = ParseAttribute(block);
                if (attr is null)
                {
                    return null;
                }

                parts.Add(attr);
                i++;
                continue;
            }

            break;
        }

        if (parts.Count == 0)
        {
            Fail("expected a selector but found " + Describe(v[i]), v[i].Span);
            return null;
        }

        return new CssCompoundSelector(TextSpan.FromBounds(start, parts[^1].Span.End), parts.ToImmutable());
    }

    private bool TryParseTypeSelector(ImmutableArray<CssComponentValue> v, ref int i, int end, out CssTypeSelector? result, out bool failed)
    {
        result = null;
        failed = false;
        int j = i;
        int startPos = v[i].Span.Start;
        bool hasFirst = ReadNameOrStar(v, ref j, end, out string? first, out _);
        string? ns = null;
        string? name;
        if (j < end && v[j] is CssToken bar && bar.IsDelim('|') && (!hasFirst || v[j - 1].Span.End == bar.Span.Start))
        {
            int k = j + 1;
            if (k < end && v[k].Span.Start == bar.Span.End && ReadNameOrStar(v, ref k, end, out name, out _))
            {
                ns = hasFirst ? first : string.Empty;
                j = k;
            }
            else
            {
                Fail("expected a name or '*' after '|'", bar.Span);
                failed = true;
                return false;
            }
        }
        else if (hasFirst)
        {
            name = first;
        }
        else
        {
            return false;
        }

        result = new CssTypeSelector(TextSpan.FromBounds(startPos, v[j - 1].Span.End), ns, name!);
        i = j;
        return true;
    }

    private static bool ReadNameOrStar(ImmutableArray<CssComponentValue> v, ref int j, int end, out string? name, out bool star)
    {
        name = null;
        star = false;
        if (j >= end || v[j] is not CssToken t)
        {
            return false;
        }

        if (t.Kind == CssTokenKind.Ident)
        {
            name = t.Value;
            j++;
            return true;
        }

        if (t.IsDelim('*'))
        {
            name = "*";
            star = true;
            j++;
            return true;
        }

        return false;
    }

    private CssAttributeSelector? ParseAttribute(CssSimpleBlock block)
    {
        var inner = CssSerializer.Trim(block.Value);
        int i = 0;
        int n = inner.Length;
        if (!block.IsClosed)
        {
            // An unclosed attribute selector at EOF is still accepted per Selectors 4 (the block is auto-closed).
        }

        string? ns = null;
        string? name = null;
        if (n == 0)
        {
            Fail("empty attribute selector", block.Span);
            return null;
        }

        // [ns|name], [*|name], [|name], [name]
        int j = 0;
        string? first = null;
        bool leadingBar = inner[0] is CssToken lb && lb.IsDelim('|');
        if (!leadingBar)
        {
            if (!ReadNameOrStar(inner, ref j, n, out first, out _))
            {
                Fail("expected an attribute name", block.Span);
                return null;
            }
        }
        else
        {
            first = string.Empty;
        }

        if (j < n && inner[j] is CssToken bar && bar.IsDelim('|') && !(j + 1 < n && inner[j + 1] is CssToken eq && eq.IsDelim('=')))
        {
            ns = first;
            j++;
            if (!ReadNameOrStar(inner, ref j, n, out name, out bool star) || star)
            {
                Fail("expected an attribute name after '|'", block.Span);
                return null;
            }
        }
        else
        {
            if (first!.Length == 0 || first == "*")
            {
                Fail("expected an attribute name", block.Span);
                return null;
            }

            name = first;
        }

        i = j;
        SkipWs(inner, ref i, n);
        if (i >= n)
        {
            return new CssAttributeSelector(block.Span, ns, name!, CssAttributeMatch.Exists, null, false, CssAttributeCase.Default);
        }

        CssAttributeMatch match;
        if (inner[i] is CssToken op)
        {
            match = op.Kind switch
            {
                CssTokenKind.IncludeMatch => CssAttributeMatch.Includes,
                CssTokenKind.DashMatch => CssAttributeMatch.DashMatch,
                CssTokenKind.PrefixMatch => CssAttributeMatch.Prefix,
                CssTokenKind.SuffixMatch => CssAttributeMatch.Suffix,
                CssTokenKind.SubstringMatch => CssAttributeMatch.Substring,
                CssTokenKind.Delim when op.DelimChar == '=' => CssAttributeMatch.Equals,
                _ => CssAttributeMatch.Exists,
            };
            if (match == CssAttributeMatch.Exists)
            {
                Fail("unknown attribute operator", op.Span);
                return null;
            }
        }
        else
        {
            Fail("unexpected content in attribute selector", inner[i].Span);
            return null;
        }

        i++;
        SkipWs(inner, ref i, n);
        if (i >= n || inner[i] is not CssToken val || val.Kind is not (CssTokenKind.Ident or CssTokenKind.QuotedString))
        {
            Fail("attribute value must be an identifier or a string", block.Span);
            return null;
        }

        i++;
        SkipWs(inner, ref i, n);
        var cs = CssAttributeCase.Default;
        if (i < n)
        {
            if (inner[i] is CssToken { Kind: CssTokenKind.Ident } flag && (flag.IsIdent("i") || flag.IsIdent("s")))
            {
                cs = flag.IsIdent("i") ? CssAttributeCase.Insensitive : CssAttributeCase.Sensitive;
                i++;
                SkipWs(inner, ref i, n);
            }

            if (i < n)
            {
                Fail("unexpected content after the attribute value", inner[i].Span);
                return null;
            }
        }

        return new CssAttributeSelector(block.Span, ns, name!, match, val.Value, val.Kind == CssTokenKind.QuotedString, cs);
    }

    private static void SkipWs(ImmutableArray<CssComponentValue> v, ref int i, int n)
    {
        while (i < n && IsWs(v[i]))
        {
            i++;
        }
    }

    private CssSimpleSelector? ParsePseudo(ImmutableArray<CssComponentValue> v, ref int i, int end, bool afterPseudoElement)
    {
        var colon = (CssToken)v[i];
        int j = i + 1;
        bool isElement = false;
        if (j < end && v[j] is CssToken { Kind: CssTokenKind.Colon } c2 && c2.Span.Start == colon.Span.End)
        {
            isElement = true;
            j++;
        }

        if (j >= end || v[j].Span.Start != v[j - 1].Span.End)
        {
            Fail("expected a pseudo-class or pseudo-element name after ':'", colon.Span);
            return null;
        }

        string name;
        ImmutableArray<CssComponentValue> args = default;
        bool functional;
        TextSpan span;
        if (v[j] is CssToken { Kind: CssTokenKind.Ident } id)
        {
            name = CssAscii.Lower(id.Value);
            functional = false;
            span = TextSpan.FromBounds(colon.Span.Start, id.Span.End);
        }
        else if (v[j] is CssFunction fn)
        {
            name = CssAscii.Lower(fn.Name);
            functional = true;
            args = fn.Value;
            span = TextSpan.FromBounds(colon.Span.Start, fn.Span.End);
        }
        else
        {
            Fail("expected a pseudo-class or pseudo-element name after ':'", v[j].Span);
            return null;
        }

        i = j + 1;
        if (isElement || (!functional && CssSelectorVocabulary.LegacyPseudoElements.Contains(name)))
        {
            return ParsePseudoElement(name, functional, args, span, legacy: !isElement);
        }

        if (afterPseudoElement && !CssSelectorVocabulary.AllowedAfterPseudoElement.Contains(name))
        {
            Fail($"':{name}' cannot follow a pseudo-element", span);
            return null;
        }

        return ParsePseudoClass(name, functional, args, span);
    }

    private CssSimpleSelector? ParsePseudoElement(string name, bool functional, ImmutableArray<CssComponentValue> args, TextSpan span, bool legacy)
    {
        if (_argDepth > 0)
        {
            Fail("pseudo-elements are not allowed inside functional pseudo-classes", span);
            return null;
        }

        _features |= CssSelectorFeatures.PseudoElement;
        if (functional)
        {
            if (!CssSelectorVocabulary.FunctionalPseudoElements.Contains(name))
            {
                Report(CssDiagnostics.UnknownPseudoElement, span, name);
                return FailNull($"unknown functional pseudo-element '::{name}()'", span);
            }

            var trimmed = CssSerializer.Trim(args);
            switch (name)
            {
                case "slotted":
                case "cue":
                case "cue-region":
                    {
                        _features |= CssSelectorFeatures.ShadowSelectors;
                        if (name == "slotted")
                        {
                            _diagnostics?.Report(CssDiagnostics.ShadowSelectorUnsupported, span, "::slotted()");
                        }

                        CssSelectorList? sl = ParseArgumentList(trimmed, span, relative: false, forgiving: false, compoundOnly: name == "slotted");
                        return sl is null ? null : new CssPseudoElementSelector(span, name, true, false) { Selectors = sl };
                    }

                case "part":
                    {
                        _features |= CssSelectorFeatures.ShadowSelectors;
                        _diagnostics?.Report(CssDiagnostics.ShadowSelectorUnsupported, span, "::part()");
                        if (!AllIdents(trimmed, requireOne: true))
                        {
                            return FailNull("::part() takes one or more identifiers", span);
                        }

                        return new CssPseudoElementSelector(span, name, true, false) { RawArguments = trimmed };
                    }

                case "highlight":
                    if (trimmed.Length != 1 || trimmed[0] is not CssToken { Kind: CssTokenKind.Ident })
                    {
                        return FailNull("::highlight() takes one identifier", span);
                    }

                    return new CssPseudoElementSelector(span, name, true, false) { RawArguments = trimmed };
                default:
                    // view-transition-*: <pt-name-selector> = '*' | <custom-ident>; picker(): ident.
                    if (trimmed.Length != 1 || trimmed[0] is not CssToken t || !(t.Kind == CssTokenKind.Ident || t.IsDelim('*')))
                    {
                        return FailNull($"::{name}() takes one identifier or '*'", span);
                    }

                    return new CssPseudoElementSelector(span, name, true, false) { RawArguments = trimmed };
            }
        }

        if (!CssSelectorVocabulary.PseudoElements.Contains(name))
        {
            Report(CssDiagnostics.UnknownPseudoElement, span, name);
            return FailNull($"unknown pseudo-element '::{name}'", span);
        }

        return new CssPseudoElementSelector(span, name, false, legacy);
    }

    private void Report(DiagnosticDescriptor d, TextSpan span, string name) => _diagnostics?.Report(d, span, name);

    private CssSimpleSelector? ParsePseudoClass(string name, bool functional, ImmutableArray<CssComponentValue> args, TextSpan span)
    {
        if (!functional)
        {
            if (!CssSelectorVocabulary.PseudoClasses.Contains(name))
            {
                Report(CssDiagnostics.UnknownPseudoClass, span, name);
                return FailNull($"unknown pseudo-class ':{name}'", span);
            }

            if (name == "host")
            {
                _features |= CssSelectorFeatures.ShadowSelectors;
                _diagnostics?.Report(CssDiagnostics.ShadowSelectorUnsupported, span, ":host");
            }

            return new CssPseudoClassSelector(span, name, false);
        }

        var trimmed = CssSerializer.Trim(args);
        switch (name)
        {
            case "is":
            case "where":
                {
                    CssSelectorList? l = ParseArgumentList(trimmed, span, relative: false, forgiving: true, compoundOnly: false);
                    return l is null ? null : new CssPseudoClassSelector(span, name, true) { Selectors = l };
                }

            case "not":
            case "current":
                {
                    CssSelectorList? l = ParseArgumentList(trimmed, span, relative: false, forgiving: false, compoundOnly: false);
                    return l is null ? null : new CssPseudoClassSelector(span, name, true) { Selectors = l };
                }

            case "has":
                {
                    CssSelectorList? l = ParseArgumentList(trimmed, span, relative: true, forgiving: false, compoundOnly: false);
                    return l is null ? null : new CssPseudoClassSelector(span, name, true) { Selectors = l };
                }

            case "host":
            case "host-context":
                {
                    _features |= CssSelectorFeatures.ShadowSelectors;
                    _diagnostics?.Report(CssDiagnostics.ShadowSelectorUnsupported, span, ":" + name + "()");
                    CssSelectorList? l = ParseArgumentList(trimmed, span, relative: false, forgiving: false, compoundOnly: true);
                    return l is null ? null : new CssPseudoClassSelector(span, name, true) { Selectors = l };
                }

            case "nth-child":
            case "nth-last-child":
                return ParseNth(name, trimmed, span, allowOf: true);
            case "nth-of-type":
            case "nth-last-of-type":
            case "nth-col":
            case "nth-last-col":
                return ParseNth(name, trimmed, span, allowOf: false);
            case "lang":
                {
                    // <ident> | <string> list
                    bool ok = trimmed.Length > 0;
                    bool expectValue = true;
                    foreach (CssComponentValue cv in trimmed)
                    {
                        if (IsWs(cv))
                        {
                            continue;
                        }

                        if (expectValue)
                        {
                            ok &= cv is CssToken { Kind: CssTokenKind.Ident or CssTokenKind.QuotedString };
                        }
                        else
                        {
                            ok &= cv is CssToken { Kind: CssTokenKind.Comma };
                        }

                        expectValue = !expectValue;
                    }

                    ok &= !expectValue;
                    return ok ? new CssPseudoClassSelector(span, name, true) { RawArguments = trimmed } : FailNull($":lang() takes a comma-separated list of identifiers or strings", span);
                }

            case "dir":
                return trimmed.Length == 1 && trimmed[0] is CssToken { Kind: CssTokenKind.Ident } d && (d.IsIdent("ltr") || d.IsIdent("rtl"))
                    ? new CssPseudoClassSelector(span, name, true) { RawArguments = trimmed }
                    : FailNull(":dir() takes ltr or rtl", span);
            case "state":
                return trimmed.Length == 1 && trimmed[0] is CssToken { Kind: CssTokenKind.Ident }
                    ? new CssPseudoClassSelector(span, name, true) { RawArguments = trimmed }
                    : FailNull(":state() takes one identifier", span);
            case "active-view-transition-type":
                return AllIdentsCommaSeparated(trimmed)
                    ? new CssPseudoClassSelector(span, name, true) { RawArguments = trimmed }
                    : FailNull(":active-view-transition-type() takes identifiers", span);
            default:
                Report(CssDiagnostics.UnknownPseudoClass, span, name + "()");
                return FailNull($"unknown functional pseudo-class ':{name}()'", span);
        }
    }

    private CssSimpleSelector? FailNull(string message, TextSpan span)
    {
        Fail(message, span);
        return null;
    }

    private static bool AllIdents(ImmutableArray<CssComponentValue> v, bool requireOne)
    {
        int count = 0;
        foreach (CssComponentValue cv in v)
        {
            if (IsWs(cv))
            {
                continue;
            }

            if (cv is not CssToken { Kind: CssTokenKind.Ident })
            {
                return false;
            }

            count++;
        }

        return !requireOne || count > 0;
    }

    private static bool AllIdentsCommaSeparated(ImmutableArray<CssComponentValue> v)
    {
        bool expect = true;
        foreach (CssComponentValue cv in v)
        {
            if (IsWs(cv))
            {
                continue;
            }

            if (expect ? cv is not CssToken { Kind: CssTokenKind.Ident } : cv is not CssToken { Kind: CssTokenKind.Comma })
            {
                return false;
            }

            expect = !expect;
        }

        return !expect;
    }

    private CssSelectorList? ParseArgumentList(ImmutableArray<CssComponentValue> args, TextSpan span, bool relative, bool forgiving, bool compoundOnly)
    {
        if (args.Length == 0 && !forgiving)
        {
            Fail("empty selector argument", span);
            return null;
        }

        _argDepth++;
        CssSelectorList? l = ParseList(args, 0, args.Length, forgiving, relative, topLevel: false, span);
        _argDepth--;
        if (l is not null && compoundOnly)
        {
            foreach (CssComplexSelector c in l.Selectors)
            {
                if (c.Compounds.Length != 1 || c.LeadingCombinator is not null)
                {
                    Fail("this pseudo-class/element takes a compound selector", c.Span);
                    return null;
                }
            }
        }

        return l;
    }

    private CssSimpleSelector? ParseNth(string name, ImmutableArray<CssComponentValue> args, TextSpan span, bool allowOf)
    {
        int ofIndex = -1;
        if (allowOf)
        {
            for (int k = 0; k < args.Length; k++)
            {
                if (args[k] is CssToken { Kind: CssTokenKind.Ident } t && t.IsIdent("of") && k > 0 && IsWs(args[k - 1]) && k + 1 < args.Length && IsWs(args[k + 1]))
                {
                    ofIndex = k;
                    break;
                }
            }
        }

        var nthPart = ofIndex >= 0 ? args.AsSpan(0, ofIndex) : args.AsSpan();
        if (!CssMicrosyntax.TryParseAnPlusB(nthPart, out CssAnPlusB nth))
        {
            _diagnostics?.Report(CssDiagnostics.InvalidAnPlusB, span);
            return FailNull($"invalid An+B in :{name}()", span);
        }

        CssSelectorList? of = null;
        if (ofIndex >= 0)
        {
            var rest = CssSerializer.Trim([.. args.AsSpan(ofIndex + 1, args.Length - ofIndex - 1)]);
            of = ParseArgumentList(rest, span, relative: false, forgiving: false, compoundOnly: false);
            if (of is null)
            {
                return null;
            }
        }

        if (name is "nth-col" or "nth-last-col")
        {
            _diagnostics?.Report(CssDiagnostics.ColumnCombinatorUnsupported, span);
        }

        return new CssPseudoClassSelector(span, name, true) { Nth = nth, Selectors = of };
    }
}
