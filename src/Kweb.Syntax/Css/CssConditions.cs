using System.Collections.Immutable;

namespace Kweb.Syntax.Css;

/// <summary>Kinds of nodes in a media/supports/container condition tree.</summary>
public enum CssConditionKind
{
    Not,
    And,
    Or,

    /// <summary>A media or size feature: boolean, plain (<c>name: value</c>) or range.</summary>
    Feature,

    /// <summary>A <c>@supports</c> declaration test <c>(property: value)</c>.</summary>
    Declaration,

    /// <summary>A <c>@supports selector(...)</c> test.</summary>
    Selector,

    /// <summary>A container <c>style(...)</c> query.</summary>
    Style,

    /// <summary>A container <c>scroll-state(...)</c> query.</summary>
    ScrollState,

    /// <summary>Syntactically valid but unknown (<c>&lt;general-enclosed&gt;</c>): evaluates to unknown/false.</summary>
    GeneralEnclosed,
}

/// <summary>The form of a media/size feature.</summary>
public enum CssFeatureForm
{
    None,
    Boolean,
    Plain,
    Range,
}

/// <summary>A node of a condition tree (<c>not</c>/<c>and</c>/<c>or</c> over leaves).</summary>
public sealed class CssCondition
{
    internal CssCondition(CssConditionKind kind, TextSpan span, ImmutableArray<CssCondition> children = default)
    {
        Kind = kind;
        Span = span;
        Children = children.IsDefault ? [] : children;
    }

    public CssConditionKind Kind { get; }

    public TextSpan Span { get; }

    /// <summary>Operands of <c>not</c>, <c>and</c>, <c>or</c>.</summary>
    public ImmutableArray<CssCondition> Children { get; }

    /// <summary>Feature name, property name of a declaration test, or the function name of a general-enclosed function.</summary>
    public string Name { get; internal init; } = string.Empty;

    public CssFeatureForm Form { get; internal init; }

    /// <summary>Raw component values: the feature value or the whole range expression, the declaration value, or the function arguments.</summary>
    public ImmutableArray<CssComponentValue> Values { get; internal init; } = [];

    /// <summary>Parsed argument of a <c>selector()</c> test (null if it was invalid).</summary>
    public CssSelectorList? Selectors { get; internal init; }
}

/// <summary>Media query qualifier.</summary>
public enum CssMediaQualifier
{
    None,
    Not,
    Only,
}

/// <summary>One media query. An invalid query is kept with <see cref="IsNotAll"/> set, as Media Queries 4 requires.</summary>
public sealed class CssMediaQuery
{
    internal CssMediaQuery(TextSpan span, CssMediaQualifier qualifier, string? mediaType, CssCondition? condition, bool notAll)
    {
        Span = span;
        Qualifier = qualifier;
        MediaType = mediaType;
        Condition = condition;
        IsNotAll = notAll;
    }

    public TextSpan Span { get; }

    public CssMediaQualifier Qualifier { get; }

    public string? MediaType { get; }

    public CssCondition? Condition { get; }

    /// <summary>True when the query did not parse and therefore never matches.</summary>
    public bool IsNotAll { get; }
}

/// <summary>A container query prelude: optional container name and condition.</summary>
public sealed class CssContainerQuery
{
    internal CssContainerQuery(string? name, CssCondition? condition)
    {
        Name = name;
        Condition = condition;
    }

    public string? Name { get; }

    public CssCondition? Condition { get; }
}

/// <summary>Parsers for the condition-shaped at-rule preludes and other small grammars.</summary>
public static class CssConditions
{
    public static ImmutableArray<CssMediaQuery> ParseMediaQueryList(string text, DiagnosticBag? diagnostics) =>
        ParseMediaQueryList(CssSyntaxParser.ParseComponentValueList(text, diagnostics), diagnostics);

    public static ImmutableArray<CssMediaQuery> ParseMediaQueryList(ImmutableArray<CssComponentValue> values, DiagnosticBag? diagnostics)
    {
        var result = ImmutableArray.CreateBuilder<CssMediaQuery>();
        var trimmed = CssSerializer.Trim(values);
        if (trimmed.Length == 0)
        {
            return [];
        }

        int start = 0;
        for (int i = 0; i <= trimmed.Length; i++)
        {
            if (i < trimmed.Length && trimmed[i] is not CssToken { Kind: CssTokenKind.Comma })
            {
                continue;
            }

            var seg = CssSerializer.Trim([.. trimmed.AsSpan(start, i - start)]);
            TextSpan span = seg.Length > 0 ? TextSpan.FromBounds(seg[0].Span.Start, seg[^1].Span.End) : i < trimmed.Length ? trimmed[i].Span : trimmed[^1].Span;
            CssMediaQuery? q = ParseMediaQuery(seg, span);
            if (q is null)
            {
                diagnostics?.Report(CssDiagnostics.InvalidMediaQuery, span);
                result.Add(new CssMediaQuery(span, CssMediaQualifier.None, null, null, true));
            }
            else
            {
                result.Add(q);
            }

            start = i + 1;
        }

        return result.ToImmutable();
    }

    public static CssCondition? ParseSupportsCondition(string text, DiagnosticBag? diagnostics)
    {
        var values = CssSerializer.Trim(CssSyntaxParser.ParseComponentValueList(text, diagnostics));
        return ParseSupportsCondition(values, diagnostics);
    }

    public static CssCondition? ParseSupportsCondition(ImmutableArray<CssComponentValue> values, DiagnosticBag? diagnostics)
    {
        var trimmed = CssSerializer.Trim(values);
        CssCondition? c = trimmed.Length == 0 ? null : ParseCondition(trimmed, 0, trimmed.Length, Mode.Supports, allowOr: true);
        if (c is null)
        {
            diagnostics?.Report(CssDiagnostics.InvalidCondition, trimmed.Length > 0 ? TextSpan.FromBounds(trimmed[0].Span.Start, trimmed[^1].Span.End) : default, "@supports");
        }

        return c;
    }

    public static CssContainerQuery? ParseContainerQuery(string text, DiagnosticBag? diagnostics) =>
        ParseContainerQuery(CssSyntaxParser.ParseComponentValueList(text, diagnostics), diagnostics);

    public static CssContainerQuery? ParseContainerQuery(ImmutableArray<CssComponentValue> values, DiagnosticBag? diagnostics)
    {
        var v = CssSerializer.Trim(values);
        string? name = null;
        int i = 0;
        if (v.Length > 0 && v[0] is CssToken { Kind: CssTokenKind.Ident } id && !id.IsIdent("not") && !id.IsIdent("and") && !id.IsIdent("or") && !id.IsIdent("none"))
        {
            name = id.Value;
            i = 1;
            while (i < v.Length && IsWs(v[i]))
            {
                i++;
            }
        }

        if (i >= v.Length)
        {
            if (name is not null)
            {
                return new CssContainerQuery(name, null);
            }

            diagnostics?.Report(CssDiagnostics.InvalidCondition, default, "@container");
            return null;
        }

        CssCondition? c = ParseCondition(v, i, v.Length, Mode.Container, allowOr: true);
        if (c is null)
        {
            diagnostics?.Report(CssDiagnostics.InvalidCondition, TextSpan.FromBounds(v[i].Span.Start, v[^1].Span.End), "@container");
            return null;
        }

        return new CssContainerQuery(name, c);
    }

    /// <summary>Parses <c>from | to | &lt;percentage&gt;</c> lists; returns offsets in percent (0..100) or default if invalid.</summary>
    public static ImmutableArray<double> ParseKeyframeSelectors(ImmutableArray<CssComponentValue> values)
    {
        var b = ImmutableArray.CreateBuilder<double>();
        var v = CssSerializer.Trim(values);
        int start = 0;
        for (int i = 0; i <= v.Length; i++)
        {
            if (i < v.Length && v[i] is not CssToken { Kind: CssTokenKind.Comma })
            {
                continue;
            }

            var seg = CssSerializer.Trim([.. v.AsSpan(start, i - start)]);
            if (seg.Length != 1 || seg[0] is not CssToken t)
            {
                return default;
            }

            if (t.IsIdent("from"))
            {
                b.Add(0);
            }
            else if (t.IsIdent("to"))
            {
                b.Add(100);
            }
            else if (t.Kind == CssTokenKind.Percentage && t.Number is >= 0 and <= 100)
            {
                b.Add(t.Number);
            }
            else
            {
                return default;
            }

            start = i + 1;
        }

        return b.ToImmutable();
    }

    /// <summary>Parses a comma-separated list of <c>&lt;layer-name&gt;</c>; each name is its dot-separated parts. Returns default if invalid.</summary>
    public static ImmutableArray<ImmutableArray<string>> ParseLayerNames(ImmutableArray<CssComponentValue> values)
    {
        var v = CssSerializer.Trim(values);
        var result = ImmutableArray.CreateBuilder<ImmutableArray<string>>();
        if (v.Length == 0)
        {
            return [];
        }

        int start = 0;
        for (int i = 0; i <= v.Length; i++)
        {
            if (i < v.Length && v[i] is not CssToken { Kind: CssTokenKind.Comma })
            {
                continue;
            }

            var name = ParseLayerName(CssSerializer.Trim([.. v.AsSpan(start, i - start)]));
            if (name.IsDefault)
            {
                return default;
            }

            result.Add(name);
            start = i + 1;
        }

        return result.ToImmutable();
    }

    internal static ImmutableArray<string> ParseLayerName(ImmutableArray<CssComponentValue> seg)
    {
        var parts = ImmutableArray.CreateBuilder<string>();
        int i = 0;
        while (true)
        {
            if (i >= seg.Length || seg[i] is not CssToken { Kind: CssTokenKind.Ident } id || id.Value.Length == 0)
            {
                return default;
            }

            parts.Add(id.Value);
            i++;
            if (i == seg.Length)
            {
                return parts.ToImmutable();
            }

            if (seg[i] is not CssToken dot || !dot.IsDelim('.') || dot.Span.Start != seg[i - 1].Span.End || i + 1 >= seg.Length || seg[i + 1].Span.Start != dot.Span.End)
            {
                return default;
            }

            i++;
        }
    }

    internal enum Mode
    {
        Media,
        Supports,
        Container,
    }

    private static bool IsWs(CssComponentValue v) => v is CssToken { Kind: CssTokenKind.Whitespace };

    private static CssMediaQuery? ParseMediaQuery(ImmutableArray<CssComponentValue> seg, TextSpan span)
    {
        if (seg.Length == 0)
        {
            return null;
        }

        int i = 0;
        var qualifier = CssMediaQualifier.None;
        if (seg[0] is CssToken { Kind: CssTokenKind.Ident } first && (first.IsIdent("not") || first.IsIdent("only")) && seg.Length > 1 && IsWs(seg[1]))
        {
            // "not (a) and (b)" is a condition when followed by a paren block; otherwise a qualifier before a media type.
            int j = 1;
            while (j < seg.Length && IsWs(seg[j]))
            {
                j++;
            }

            if (j < seg.Length && seg[j] is CssToken { Kind: CssTokenKind.Ident })
            {
                qualifier = first.IsIdent("not") ? CssMediaQualifier.Not : CssMediaQualifier.Only;
                i = j;
            }
        }

        if (seg[i] is CssToken { Kind: CssTokenKind.Ident } type && !IsReserved(type.Value))
        {
            int j = i + 1;
            while (j < seg.Length && IsWs(seg[j]))
            {
                j++;
            }

            if (j == seg.Length)
            {
                return new CssMediaQuery(span, qualifier, type.Value, null, false);
            }

            if (seg[j] is CssToken { Kind: CssTokenKind.Ident } and1 && and1.IsIdent("and") && j > i + 1)
            {
                j++;
                if (j >= seg.Length || !IsWs(seg[j]))
                {
                    return null;
                }

                CssCondition? cond = ParseCondition(seg, j, seg.Length, Mode.Media, allowOr: false);
                return cond is null ? null : new CssMediaQuery(span, qualifier, type.Value, cond, false);
            }

            return null;
        }

        if (qualifier != CssMediaQualifier.None)
        {
            return null;
        }

        CssCondition? c = ParseCondition(seg, 0, seg.Length, Mode.Media, allowOr: true);
        return c is null ? null : new CssMediaQuery(span, CssMediaQualifier.None, null, c, false);
    }

    private static bool IsReserved(string s) =>
        s.Equals("not", StringComparison.OrdinalIgnoreCase) || s.Equals("only", StringComparison.OrdinalIgnoreCase) ||
        s.Equals("and", StringComparison.OrdinalIgnoreCase) || s.Equals("or", StringComparison.OrdinalIgnoreCase) ||
        s.Equals("layer", StringComparison.OrdinalIgnoreCase);

    internal static CssCondition? ParseCondition(ImmutableArray<CssComponentValue> v, int start, int end, Mode mode, bool allowOr)
    {
        while (start < end && IsWs(v[start]))
        {
            start++;
        }

        while (end > start && IsWs(v[end - 1]))
        {
            end--;
        }

        if (start >= end)
        {
            return null;
        }

        TextSpan span = TextSpan.FromBounds(v[start].Span.Start, v[end - 1].Span.End);
        if (v[start] is CssToken { Kind: CssTokenKind.Ident } not && not.IsIdent("not"))
        {
            int j = start + 1;
            if (j >= end || !IsWs(v[j]))
            {
                return null;
            }

            while (j < end && IsWs(v[j]))
            {
                j++;
            }

            if (j != end - 1)
            {
                return null;
            }

            CssCondition? child = ParseInParens(v[j], mode);
            return child is null ? null : new CssCondition(CssConditionKind.Not, span, [child]);
        }

        var operands = ImmutableArray.CreateBuilder<CssCondition>();
        CssCondition? first = ParseInParens(v[start], mode);
        if (first is null)
        {
            return null;
        }

        operands.Add(first);
        int i = start + 1;
        string? op = null;
        while (i < end)
        {
            if (!IsWs(v[i]))
            {
                return null;
            }

            while (i < end && IsWs(v[i]))
            {
                i++;
            }

            if (i >= end || v[i] is not CssToken { Kind: CssTokenKind.Ident } word)
            {
                return null;
            }

            string w = CssAscii.Lower(word.Value);
            if (w is not ("and" or "or") || (w == "or" && !allowOr) || (op is not null && op != w))
            {
                return null;
            }

            op = w;
            i++;
            if (i >= end || !IsWs(v[i]))
            {
                return null;
            }

            while (i < end && IsWs(v[i]))
            {
                i++;
            }

            if (i >= end)
            {
                return null;
            }

            CssCondition? next = ParseInParens(v[i], mode);
            if (next is null)
            {
                return null;
            }

            operands.Add(next);
            i++;
        }

        return op is null ? first : new CssCondition(op == "and" ? CssConditionKind.And : CssConditionKind.Or, span, operands.ToImmutable());
    }

    private static CssCondition? ParseInParens(CssComponentValue cv, Mode mode)
    {
        if (cv is CssSimpleBlock { Opener: CssTokenKind.LeftParen } block)
        {
            var inner = CssSerializer.Trim(block.Value);
            if (inner.Length > 0 && (inner[0] is CssSimpleBlock { Opener: CssTokenKind.LeftParen } || (inner[0] is CssToken { Kind: CssTokenKind.Ident } id && id.IsIdent("not") && inner.Length > 1 && IsWs(inner[1])) || inner[0] is CssFunction))
            {
                CssCondition? nested = ParseCondition(inner, 0, inner.Length, mode, allowOr: true);
                if (nested is not null)
                {
                    return nested;
                }
            }

            return ParseFeature(inner, block.Span, mode) ?? new CssCondition(CssConditionKind.GeneralEnclosed, block.Span) { Values = inner };
        }

        if (cv is CssFunction f)
        {
            var args = CssSerializer.Trim(f.Value);
            string name = CssAscii.Lower(f.Name);
            if (mode == Mode.Container && name == "style")
            {
                return new CssCondition(CssConditionKind.Style, f.Span) { Name = name, Values = args };
            }

            if (mode == Mode.Container && name == "scroll-state")
            {
                return new CssCondition(CssConditionKind.ScrollState, f.Span) { Name = name, Values = args };
            }

            if (mode == Mode.Supports && name == "selector")
            {
                CssSelectorList? sl = CssSelectors.ParseValues(args, null, CssSelectorContext.Standard);
                return new CssCondition(CssConditionKind.Selector, f.Span) { Name = name, Values = args, Selectors = sl };
            }

            return new CssCondition(CssConditionKind.GeneralEnclosed, f.Span) { Name = name, Values = args };
        }

        return null;
    }

    internal static CssCondition? ParseFeature(ImmutableArray<CssComponentValue> inner, TextSpan span, Mode mode)
    {
        if (inner.Length == 0)
        {
            return null;
        }

        if (mode == Mode.Supports)
        {
            if (inner[0] is CssToken { Kind: CssTokenKind.Ident } prop)
            {
                int k = 1;
                while (k < inner.Length && IsWs(inner[k]))
                {
                    k++;
                }

                if (k < inner.Length && inner[k] is CssToken { Kind: CssTokenKind.Colon })
                {
                    return new CssCondition(CssConditionKind.Declaration, span) { Name = prop.Value, Values = CssSerializer.Trim([.. inner.AsSpan(k + 1, inner.Length - k - 1)]) };
                }
            }

            return null;
        }

        if (inner.Length == 1 && inner[0] is CssToken { Kind: CssTokenKind.Ident } bare)
        {
            return new CssCondition(CssConditionKind.Feature, span) { Name = CssAscii.Lower(bare.Value), Form = CssFeatureForm.Boolean, Values = inner };
        }

        if (inner[0] is CssToken { Kind: CssTokenKind.Ident } name)
        {
            int k = 1;
            while (k < inner.Length && IsWs(inner[k]))
            {
                k++;
            }

            if (k < inner.Length && inner[k] is CssToken { Kind: CssTokenKind.Colon })
            {
                var value = CssSerializer.Trim([.. inner.AsSpan(k + 1, inner.Length - k - 1)]);
                if (value.Length == 0)
                {
                    return null;
                }

                return new CssCondition(CssConditionKind.Feature, span) { Name = CssAscii.Lower(name.Value), Form = CssFeatureForm.Plain, Values = value };
            }
        }

        string? rangeName = ValidateRange(inner);
        return rangeName is null ? null : new CssCondition(CssConditionKind.Feature, span) { Name = CssAscii.Lower(rangeName), Form = CssFeatureForm.Range, Values = inner };
    }

    /// <summary>Validates the three range forms and returns the feature name, or null.</summary>
    private static string? ValidateRange(ImmutableArray<CssComponentValue> v)
    {
        // Split into operands (runs of non-operator values) and comparison operators.
        var operands = new List<List<CssComponentValue>>();
        var ops = new List<string>();
        var cur = new List<CssComponentValue>();
        int i = 0;
        while (i < v.Length)
        {
            if (v[i] is CssToken t && t.Kind == CssTokenKind.Delim && t.DelimChar is '<' or '>' or '=')
            {
                string op = t.Value;
                if (t.DelimChar != '=' && i + 1 < v.Length && v[i + 1] is CssToken eq && eq.IsDelim('=') && eq.Span.Start == t.Span.End)
                {
                    op += "=";
                    i++;
                }

                if (cur.Count == 0 || operands.Count >= 3)
                {
                    return null;
                }

                operands.Add(cur);
                cur = [];
                ops.Add(op);
            }
            else if (!IsWs(v[i]))
            {
                cur.Add(v[i]);
            }

            i++;
        }

        if (cur.Count == 0)
        {
            return null;
        }

        operands.Add(cur);
        if (operands.Count != ops.Count + 1 || ops.Count is < 1 or > 2)
        {
            return null;
        }

        static bool IsName(List<CssComponentValue> o) => o.Count == 1 && o[0] is CssToken { Kind: CssTokenKind.Ident };
        if (ops.Count == 1)
        {
            if (IsName(operands[0]) && !IsName(operands[1]))
            {
                return ((CssToken)operands[0][0]).Value;
            }

            if (IsName(operands[1]) && !IsName(operands[0]))
            {
                return ((CssToken)operands[1][0]).Value;
            }

            if (IsName(operands[0]) && IsName(operands[1]))
            {
                return ((CssToken)operands[0][0]).Value;
            }

            return null;
        }

        bool lt = ops[0][0] == '<' && ops[1][0] == '<';
        bool gt = ops[0][0] == '>' && ops[1][0] == '>';
        if (!(lt || gt) || ops[0] == "=" || ops[1] == "=" || !IsName(operands[1]))
        {
            return null;
        }

        return ((CssToken)operands[1][0]).Value;
    }
}
