using System.Collections.Immutable;

namespace Kweb.Syntax.Css;

/// <summary>Why an entry-point of <see cref="CssSyntaxParser"/> produced no value.</summary>
public enum CssParseError
{
    None,
    Empty,
    Invalid,
    ExtraInput,
}

/// <summary>Result of a "parse a ..." entry point: a value or an error class.</summary>
public readonly record struct CssParseResult<T>(T? Value, CssParseError Error)
    where T : class;

/// <summary>Base of the entries produced by the generic CSS Syntax algorithms.</summary>
public abstract class CssRawItem
{
    private protected CssRawItem(TextSpan span) => Span = span;

    public TextSpan Span { get; }
}

/// <summary>A declaration as produced by "consume a declaration": name, component values, important flag.</summary>
public sealed class CssRawDeclaration : CssRawItem
{
    internal CssRawDeclaration(TextSpan span, string name, TextSpan nameSpan, ImmutableArray<CssComponentValue> value, bool important)
        : base(span)
    {
        Name = name;
        NameSpan = nameSpan;
        Value = value;
        Important = important;
    }

    public string Name { get; }

    public TextSpan NameSpan { get; }

    /// <summary>The value exactly as the algorithm returns it (whitespace kept, <c>!important</c> removed).</summary>
    public ImmutableArray<CssComponentValue> Value { get; }

    public bool Important { get; }
}

/// <summary>A qualified rule: prelude and <c>{}</c> block.</summary>
public sealed class CssRawQualifiedRule : CssRawItem
{
    internal CssRawQualifiedRule(TextSpan span, ImmutableArray<CssComponentValue> prelude, CssSimpleBlock block)
        : base(span)
    {
        Prelude = prelude;
        Block = block;
    }

    public ImmutableArray<CssComponentValue> Prelude { get; }

    public CssSimpleBlock Block { get; }
}

/// <summary>An at-rule: name, prelude and optional <c>{}</c> block.</summary>
public sealed class CssRawAtRule : CssRawItem
{
    internal CssRawAtRule(TextSpan span, string name, TextSpan nameSpan, ImmutableArray<CssComponentValue> prelude, CssSimpleBlock? block)
        : base(span)
    {
        Name = name;
        NameSpan = nameSpan;
        Prelude = prelude;
        Block = block;
    }

    public string Name { get; }

    public TextSpan NameSpan { get; }

    public ImmutableArray<CssComponentValue> Prelude { get; }

    public CssSimpleBlock? Block { get; }
}

/// <summary>A construct that error recovery dropped (the "error" entries of the css-parsing-tests data).</summary>
public sealed class CssRawInvalid : CssRawItem
{
    internal CssRawInvalid(TextSpan span, string reason)
        : base(span) => Reason = reason;

    public string Reason { get; }
}

/// <summary>The generic CSS Syntax Level 3 entry points over text. All of them recover from every error and never throw.</summary>
public static class CssSyntaxParser
{
    /// <summary>Maximum bracket nesting that is folded into blocks; deeper brackets stay plain tokens (bounded stack for tools).</summary>
    public const int MaxNesting = 256;

    public static ImmutableArray<CssComponentValue> ParseComponentValueList(string text, DiagnosticBag? diagnostics = null) =>
        Fold(text, diagnostics);

    public static CssParseResult<CssComponentValue> ParseComponentValue(string text, DiagnosticBag? diagnostics = null)
    {
        var values = Fold(text, diagnostics);
        int i = SkipWhitespace(values, 0);
        if (i >= values.Length)
        {
            return new(null, CssParseError.Empty);
        }

        var v = values[i];
        i = SkipWhitespace(values, i + 1);
        return i < values.Length ? new(null, CssParseError.ExtraInput) : new(v, CssParseError.None);
    }

    public static ImmutableArray<CssRawItem> ParseStylesheet(string text, DiagnosticBag? diagnostics = null) =>
        new CssRawParser(Fold(text, diagnostics), diagnostics).ConsumeRuleList(topLevel: true);

    public static ImmutableArray<CssRawItem> ParseRuleList(string text, DiagnosticBag? diagnostics = null) =>
        new CssRawParser(Fold(text, diagnostics), diagnostics).ConsumeRuleList(topLevel: false);

    public static CssParseResult<CssRawItem> ParseRule(string text, DiagnosticBag? diagnostics = null)
    {
        var values = Fold(text, diagnostics);
        var p = new CssRawParser(values, diagnostics);
        p.SkipWs();
        if (p.AtEnd)
        {
            return new(null, CssParseError.Empty);
        }

        CssRawItem item = p.ConsumeRule(topLevel: false);
        p.SkipWs();
        if (item is CssRawInvalid)
        {
            return new(null, CssParseError.Invalid);
        }

        return p.AtEnd ? new(item, CssParseError.None) : new(null, CssParseError.ExtraInput);
    }

    public static CssParseResult<CssRawDeclaration> ParseDeclaration(string text, DiagnosticBag? diagnostics = null)
    {
        var values = Fold(text, diagnostics);
        var p = new CssRawParser(values, diagnostics);
        p.SkipWs();
        if (p.AtEnd)
        {
            return new(null, CssParseError.Empty);
        }

        var d = p.ConsumeDeclaration(nested: false, stopAtSemicolon: false);
        return d is null ? new(null, CssParseError.Invalid) : new(d, CssParseError.None);
    }

    /// <summary>Parse a block's contents: declarations, at-rules and nested qualified rules.</summary>
    public static ImmutableArray<CssRawItem> ParseBlockContents(string text, DiagnosticBag? diagnostics = null) =>
        new CssRawParser(Fold(text, diagnostics), diagnostics).ConsumeBlockContents(allowQualifiedRules: true);

    /// <summary>Parse a list of declarations: declarations and at-rules; anything else is recorded as invalid.</summary>
    public static ImmutableArray<CssRawItem> ParseDeclarationList(string text, DiagnosticBag? diagnostics = null) =>
        new CssRawParser(Fold(text, diagnostics), diagnostics).ConsumeBlockContents(allowQualifiedRules: false);

    internal static ImmutableArray<CssComponentValue> Fold(string text, DiagnosticBag? diagnostics)
    {
        ArgumentNullException.ThrowIfNull(text);
        var tokens = CssTokenizer.TokenizeList(text, diagnostics);
        return Fold(tokens, text.Length, diagnostics);
    }

    internal static ImmutableArray<CssComponentValue> Fold(List<CssToken> tokens, int textLength, DiagnosticBag? diagnostics)
    {
        var stack = new List<Frame>();
        var cur = new List<CssComponentValue>(tokens.Count);
        int lastEnd = 0;
        bool reportedDepth = false;
        foreach (CssToken t in tokens)
        {
            lastEnd = t.Span.End;
            CssTokenKind closer = t.Kind switch
            {
                CssTokenKind.Function or CssTokenKind.LeftParen => CssTokenKind.RightParen,
                CssTokenKind.LeftBracket => CssTokenKind.RightBracket,
                CssTokenKind.LeftBrace => CssTokenKind.RightBrace,
                _ => CssTokenKind.Eof,
            };
            if (closer != CssTokenKind.Eof)
            {
                if (stack.Count < MaxNesting)
                {
                    stack.Add(new Frame(t, closer, cur));
                    cur = new List<CssComponentValue>();
                    continue;
                }

                if (!reportedDepth)
                {
                    reportedDepth = true;
                    diagnostics?.Report(CssDiagnostics.NestingTooDeep, t.Span, MaxNesting);
                }

                cur.Add(t);
                continue;
            }

            if (t.Kind is CssTokenKind.RightParen or CssTokenKind.RightBracket or CssTokenKind.RightBrace
                && stack.Count > 0 && stack[^1].Closer == t.Kind)
            {
                Frame f = stack[^1];
                stack.RemoveAt(stack.Count - 1);
                var node = Make(f, cur, t.Span.End, closed: true);
                cur = f.Parent;
                cur.Add(node);
                continue;
            }

            cur.Add(t);
        }

        while (stack.Count > 0)
        {
            Frame f = stack[^1];
            stack.RemoveAt(stack.Count - 1);
            int end = Math.Max(lastEnd, f.Open.Span.End);
            diagnostics?.Report(CssDiagnostics.UnclosedBlock, TextSpan.FromBounds(f.Open.Span.Start, end), f.Closer == CssTokenKind.RightBrace ? "{} block" : f.Closer == CssTokenKind.RightBracket ? "[] block" : f.Open.Kind == CssTokenKind.Function ? "function" : "() block");
            var node = Make(f, cur, end, closed: false);
            cur = f.Parent;
            cur.Add(node);
        }

        _ = textLength;
        return [.. cur];
    }

    private static CssComponentValue Make(Frame f, List<CssComponentValue> items, int end, bool closed)
    {
        var span = TextSpan.FromBounds(f.Open.Span.Start, end);
        ImmutableArray<CssComponentValue> value = [.. items];
        return f.Open.Kind == CssTokenKind.Function
            ? new CssFunction(span, f.Open.Value, value, closed)
            : new CssSimpleBlock(span, f.Open.Kind, value, closed);
    }

    private static int SkipWhitespace(ImmutableArray<CssComponentValue> v, int i)
    {
        while (i < v.Length && v[i] is CssToken { Kind: CssTokenKind.Whitespace })
        {
            i++;
        }

        return i;
    }

    private readonly record struct Frame(CssToken Open, CssTokenKind Closer, List<CssComponentValue> Parent);
}

/// <summary>The "consume ..." algorithms of CSS Syntax over a folded component-value list.</summary>
internal sealed class CssRawParser
{
    private readonly ImmutableArray<CssComponentValue> _v;
    private readonly DiagnosticBag? _diagnostics;
    private int _i;

    public CssRawParser(ImmutableArray<CssComponentValue> values, DiagnosticBag? diagnostics)
    {
        _v = values;
        _diagnostics = diagnostics;
    }

    public bool AtEnd => _i >= _v.Length;

    public static ImmutableArray<CssRawItem> BlockContents(CssSimpleBlock block, DiagnosticBag? diagnostics, bool allowQualifiedRules = true) =>
        new CssRawParser(block.Value, diagnostics).ConsumeBlockContents(allowQualifiedRules);

    public static ImmutableArray<CssRawItem> RuleList(CssSimpleBlock block, DiagnosticBag? diagnostics) =>
        new CssRawParser(block.Value, diagnostics).ConsumeRuleList(topLevel: false);

    public void SkipWs()
    {
        while (_i < _v.Length && _v[_i] is CssToken { Kind: CssTokenKind.Whitespace })
        {
            _i++;
        }
    }

    public ImmutableArray<CssRawItem> ConsumeRuleList(bool topLevel)
    {
        var items = ImmutableArray.CreateBuilder<CssRawItem>();
        while (_i < _v.Length)
        {
            if (_v[_i] is CssToken t)
            {
                if (t.Kind == CssTokenKind.Whitespace || (topLevel && t.Kind is CssTokenKind.Cdo or CssTokenKind.Cdc))
                {
                    _i++;
                    continue;
                }
            }

            int before = _i;
            items.Add(ConsumeRule(topLevel));
            if (_i == before)
            {
                _i++;
            }
        }

        return items.ToImmutable();
    }

    public CssRawItem ConsumeRule(bool topLevel)
    {
        _ = topLevel;
        if (_v[_i] is CssToken { Kind: CssTokenKind.AtKeyword })
        {
            return ConsumeAtRule(nested: false);
        }

        return ConsumeQualifiedRule(stopAtSemicolon: false, nested: false);
    }

    public ImmutableArray<CssRawItem> ConsumeBlockContents(bool allowQualifiedRules)
    {
        var items = ImmutableArray.CreateBuilder<CssRawItem>();
        while (_i < _v.Length)
        {
            if (_v[_i] is CssToken { Kind: CssTokenKind.Whitespace or CssTokenKind.Semicolon })
            {
                _i++;
                continue;
            }

            int before = _i;
            if (_v[_i] is CssToken { Kind: CssTokenKind.AtKeyword })
            {
                items.Add(ConsumeAtRule(nested: true));
            }
            else
            {
                int mark = _i;
                var decl = ConsumeDeclaration(nested: true);
                if (decl is not null)
                {
                    items.Add(decl);
                }
                else
                {
                    int declEnd = _i;
                    _i = mark;
                    if (allowQualifiedRules)
                    {
                        items.Add(ConsumeQualifiedRule(stopAtSemicolon: true, nested: true));
                    }
                    else
                    {
                        _i = declEnd;
                        var span = SpanOf(mark, _i);
                        _diagnostics?.Report(CssDiagnostics.InvalidDeclaration, span, "not a declaration");
                        items.Add(new CssRawInvalid(span, "invalid"));
                    }
                }
            }

            if (_i == before)
            {
                _i++;
            }
        }

        return items.ToImmutable();
    }

    public CssRawItem ConsumeAtRule(bool nested)
    {
        var kw = (CssToken)_v[_i];
        int start = _i;
        _i++;
        var prelude = ImmutableArray.CreateBuilder<CssComponentValue>();
        while (true)
        {
            if (_i >= _v.Length)
            {
                break;
            }

            CssComponentValue cv = _v[_i];
            if (cv is CssToken t)
            {
                if (t.Kind == CssTokenKind.Semicolon)
                {
                    _i++;
                    break;
                }

                if (t.Kind == CssTokenKind.RightBrace && nested)
                {
                    break;
                }
            }
            else if (cv is CssSimpleBlock { Opener: CssTokenKind.LeftBrace } b)
            {
                _i++;
                return new CssRawAtRule(SpanOf(start, _i), kw.Value, kw.Span, prelude.ToImmutable(), b);
            }

            prelude.Add(cv);
            _i++;
        }

        return new CssRawAtRule(SpanOf(start, _i), kw.Value, kw.Span, prelude.ToImmutable(), null);
    }

    public CssRawItem ConsumeQualifiedRule(bool stopAtSemicolon, bool nested)
    {
        int start = _i;
        var prelude = ImmutableArray.CreateBuilder<CssComponentValue>();
        while (true)
        {
            if (_i >= _v.Length)
            {
                return Invalid(start, "end of input before '{'");
            }

            CssComponentValue cv = _v[_i];
            if (cv is CssToken t)
            {
                if (stopAtSemicolon && t.Kind == CssTokenKind.Semicolon)
                {
                    return Invalid(start, "';' before '{'");
                }

                if (t.Kind == CssTokenKind.RightBrace && nested)
                {
                    return Invalid(start, "'}' before '{'");
                }
            }
            else if (cv is CssSimpleBlock { Opener: CssTokenKind.LeftBrace } b)
            {
                if (LooksLikeCustomPropertyStart(prelude))
                {
                    _i++;
                    if (nested)
                    {
                        SkipBadDeclarationRemnants(nested: true);
                    }

                    return Invalid(start, "custom property value is not a rule");
                }

                _i++;
                return new CssRawQualifiedRule(SpanOf(start, _i), prelude.ToImmutable(), b);
            }

            prelude.Add(cv);
            _i++;
        }
    }

    public CssRawDeclaration? ConsumeDeclaration(bool nested, bool stopAtSemicolon = true)
    {
        int start = _i;
        if (_i >= _v.Length || _v[_i] is not CssToken { Kind: CssTokenKind.Ident } name)
        {
            SkipBadDeclarationRemnants(nested);
            return null;
        }

        _i++;
        SkipWs();
        if (_i >= _v.Length || _v[_i] is not CssToken { Kind: CssTokenKind.Colon })
        {
            SkipBadDeclarationRemnants(nested);
            return null;
        }

        _i++;
        int valueStart = _i;
        while (_i < _v.Length && !(stopAtSemicolon && _v[_i] is CssToken { Kind: CssTokenKind.Semicolon }))
        {
            if (nested && _v[_i] is CssToken { Kind: CssTokenKind.RightBrace })
            {
                break;
            }

            _i++;
        }

        int valueEnd = _i;
        int end = valueEnd;
        bool important = false;
        int a = LastNonWhitespace(valueStart, end);
        if (a >= valueStart && _v[a] is CssToken { Kind: CssTokenKind.Ident } imp && imp.IsIdent("important"))
        {
            int b = LastNonWhitespace(valueStart, a);
            if (b >= valueStart && _v[b] is CssToken bang && bang.IsDelim('!'))
            {
                important = true;
                end = b;
            }
        }

        var value = _v.AsSpan(valueStart, end - valueStart).ToArray();
        bool custom = name.Value.StartsWith("--", StringComparison.Ordinal);
        if (!custom)
        {
            bool hasBlock = false;
            bool hasOther = false;
            foreach (CssComponentValue cv in value)
            {
                if (cv is CssSimpleBlock { Opener: CssTokenKind.LeftBrace })
                {
                    hasBlock = true;
                }
                else if (cv is not CssToken { Kind: CssTokenKind.Whitespace })
                {
                    hasOther = true;
                }
            }

            if (hasBlock && hasOther)
            {
                return null;
            }
        }

        return new CssRawDeclaration(SpanOf(start, valueEnd), name.Value, name.Span, [.. value], important);
    }

    private static bool LooksLikeCustomPropertyStart(ImmutableArray<CssComponentValue>.Builder prelude)
    {
        int n = 0;
        foreach (CssComponentValue cv in prelude)
        {
            if (cv is CssToken { Kind: CssTokenKind.Whitespace })
            {
                continue;
            }

            if (n == 0)
            {
                if (cv is not CssToken { Kind: CssTokenKind.Ident } id || !id.Value.StartsWith("--", StringComparison.Ordinal))
                {
                    return false;
                }
            }
            else
            {
                return cv is CssToken { Kind: CssTokenKind.Colon };
            }

            n++;
        }

        return false;
    }

    private int LastNonWhitespace(int lo, int hi)
    {
        int k = hi - 1;
        while (k >= lo && _v[k] is CssToken { Kind: CssTokenKind.Whitespace })
        {
            k--;
        }

        return k;
    }

    private void SkipBadDeclarationRemnants(bool nested)
    {
        while (_i < _v.Length)
        {
            if (_v[_i] is CssToken { Kind: CssTokenKind.Semicolon })
            {
                _i++;
                return;
            }

            if (nested && _v[_i] is CssToken { Kind: CssTokenKind.RightBrace })
            {
                return;
            }

            _i++;
        }
    }

    private CssRawInvalid Invalid(int start, string reason)
    {
        var span = SpanOf(start, _i);
        _diagnostics?.Report(CssDiagnostics.InvalidQualifiedRule, span, reason);
        return new CssRawInvalid(span, reason);
    }

    private TextSpan SpanOf(int from, int to)
    {
        if (_v.Length == 0 || from >= _v.Length)
        {
            int p = _v.Length == 0 ? 0 : _v[^1].Span.End;
            return new TextSpan(p, 0);
        }

        int end = to > from ? _v[Math.Min(to, _v.Length) - 1].Span.End : _v[from].Span.End;
        return TextSpan.FromBounds(_v[from].Span.Start, end);
    }
}
