using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Globalization;
using System.Runtime.CompilerServices;
using Kweb.Syntax.Css;

namespace Kweb.Style;

/// <summary>What a token was matched as; drives typed value construction.</summary>
internal enum LeafKind
{
    Keyword,
    CustomIdent,
    Length,
    Integer,
    Number,
    Color,
}

internal enum NodeKind
{
    Sequence,
    All,
    Any,
    One,
    Repeat,
    Keyword,
    Literal,
    Type,
    Property,
    Function,
}

internal sealed class GrammarNode(NodeKind kind, string text = "", GrammarNode[]? children = null)
{
    public NodeKind Kind { get; } = kind;

    public string Text { get; } = text;

    public GrammarNode[] Children { get; } = children ?? [];

    public int Min { get; init; } = 1;

    public int Max { get; init; } = 1;

    public bool Comma { get; init; }

    public double Low { get; init; } = double.NegativeInfinity;

    public double High { get; init; } = double.PositiveInfinity;
}

/// <summary>Parser for the value definition syntax of css-values-4 §2.</summary>
internal static class GrammarParser
{
    private static readonly ConcurrentDictionary<string, GrammarNode> Cache = new(StringComparer.Ordinal);

    public static GrammarNode Parse(string syntax) => Cache.GetOrAdd(syntax, static s =>
    {
        List<string> tokens = Lex(s);
        int i = 0;
        GrammarNode n = Level(tokens, ref i, 0);
        return i == tokens.Count ? n : throw new FormatException("unparsable value syntax: " + s);
    });

    private static List<string> Lex(string s)
    {
        var t = new List<string>();
        for (int i = 0; i < s.Length;)
        {
            char c = s[i];
            int end = i + 1;
            if (char.IsWhiteSpace(c))
            {
                i++;
                continue;
            }

            if (c == '<')
            {
                end = s.IndexOf('>', i) + 1;
            }
            else if (c == '\'')
            {
                end = s.IndexOf('\'', i + 1) + 1;
            }
            else if (c == '{')
            {
                end = s.IndexOf('}', i) + 1;
            }
            else if (c is '|' or '&' && i + 1 < s.Length && s[i + 1] == c)
            {
                end = i + 2;
            }
            else if (char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '@')
            {
                while (end < s.Length && (char.IsAsciiLetterOrDigit(s[end]) || s[end] is '-' or '_'))
                {
                    end++;
                }

                if (end < s.Length && s[end] == '(')
                {
                    end++;
                }
            }

            if (end <= i)
            {
                throw new FormatException("unterminated token in " + s);
            }

            t.Add(s[i..end]);
            i = end;
        }

        return t;
    }

    // Precedence, loosest first: | , || , && , juxtaposition.
    private static GrammarNode Level(List<string> t, ref int i, int level)
    {
        if (level == 3)
        {
            var seq = new List<GrammarNode>();
            while (i < t.Count && t[i] is not ("]" or ")" or "|" or "||" or "&&"))
            {
                seq.Add(Term(t, ref i));
            }

            return seq.Count == 1 ? seq[0] : new GrammarNode(NodeKind.Sequence, children: [.. seq]);
        }

        (string op, NodeKind kind) = level switch { 0 => ("|", NodeKind.One), 1 => ("||", NodeKind.Any), _ => ("&&", NodeKind.All) };
        var items = new List<GrammarNode> { Level(t, ref i, level + 1) };
        while (i < t.Count && t[i] == op)
        {
            i++;
            items.Add(Level(t, ref i, level + 1));
        }

        return items.Count == 1 ? items[0] : new GrammarNode(kind, children: [.. items]);
    }

    private static GrammarNode Term(List<string> t, ref int i)
    {
        string tok = t[i++];
        GrammarNode node;
        if (tok == "[")
        {
            node = Level(t, ref i, 0);
            i++;
        }
        else if (tok[0] == '<')
        {
            string body = tok[1..^1].Trim();
            if (body.StartsWith('\''))
            {
                node = new GrammarNode(NodeKind.Property, body.Trim('\'', ' '));
            }
            else
            {
                double low = double.NegativeInfinity, high = double.PositiveInfinity;
                int r = body.IndexOf('[', StringComparison.Ordinal);
                if (r >= 0)
                {
                    string[] bounds = body[(r + 1)..body.IndexOf(']', StringComparison.Ordinal)].Split(',');
                    low = Bound(bounds[0], low);
                    high = Bound(bounds[^1], high);
                    body = body[..r].Trim();
                }

                node = new GrammarNode(NodeKind.Type, body) { Low = low, High = high };
            }
        }
        else if (tok[0] == '\'')
        {
            node = new GrammarNode(NodeKind.Literal, tok[1..^1]);
        }
        else if (tok.Length > 1 && tok[^1] == '(')
        {
            GrammarNode inner = Level(t, ref i, 0);
            i++;
            node = new GrammarNode(NodeKind.Function, tok[..^1].ToLowerInvariant(), [inner]);
        }
        else if (char.IsAsciiLetterOrDigit(tok[0]) || tok[0] is '-' or '_')
        {
            node = new GrammarNode(NodeKind.Keyword, tok.ToLowerInvariant());
        }
        else
        {
            node = new GrammarNode(NodeKind.Literal, tok);
        }

        while (i < t.Count)
        {
            string m = t[i];
            int min, max;
            bool comma = false;
            if (m == "*")
            {
                (min, max) = (0, int.MaxValue);
            }
            else if (m == "+")
            {
                (min, max) = (1, int.MaxValue);
            }
            else if (m == "?")
            {
                (min, max) = (0, 1);
            }
            else if (m == "#")
            {
                (min, max, comma) = (1, int.MaxValue, true);
                if (i + 1 < t.Count && t[i + 1][0] == '{')
                {
                    (min, max) = Counts(t[++i]);
                }
            }
            else if (m[0] == '{')
            {
                (min, max) = Counts(m);
            }
            else if (m == "!")
            {
                i++;
                continue;
            }
            else
            {
                break;
            }

            i++;
            node = new GrammarNode(NodeKind.Repeat, children: [node]) { Min = min, Max = max, Comma = comma };
        }

        return node;
    }

    private static (int, int) Counts(string m)
    {
        string[] p = m.Trim('{', '}').Split(',');
        int min = int.Parse(p[0], CultureInfo.InvariantCulture);
        return (min, p.Length == 1 ? min : p[1].Trim() is "" or "∞" ? int.MaxValue : int.Parse(p[1], CultureInfo.InvariantCulture));
    }

    private static double Bound(string s, double fallback)
    {
        s = s.Trim();
        int i = 0;
        while (i < s.Length && (char.IsAsciiDigit(s[i]) || s[i] is '-' or '+' or '.'))
        {
            i++;
        }

        return double.TryParse(s.AsSpan(0, i), CultureInfo.InvariantCulture, out double v) ? v : fallback;
    }
}

/// <summary>Backtracking matcher of component values against a value grammar.</summary>
internal sealed class GrammarMatcher
{
    private static readonly Dictionary<string, string> Types = GeneratedProperties.CreateTypes();
    private static readonly HashSet<string> Wide = new(StringComparer.OrdinalIgnoreCase) { "initial", "inherit", "unset", "revert", "revert-layer", "revert-rule", "default" };

    private readonly ImmutableArray<CssComponentValue> _tokens;
    private readonly List<(CssToken Token, LeafKind Kind)> _marks;
    private long _budget;
    private int _depth;

    private GrammarMatcher(ImmutableArray<CssComponentValue> tokens, List<(CssToken, LeafKind)> marks)
    {
        _tokens = tokens;
        _marks = marks;
        _budget = 20000 + (200L * tokens.Length);
    }

    public static ImmutableArray<CssComponentValue> Significant(ImmutableArray<CssComponentValue> v) =>
        [.. v.Where(x => x is not CssToken { Kind: CssTokenKind.Whitespace })];

    /// <summary>True when the whole value matches; marks receive the roles of the tokens.</summary>
    public static bool Matches(string syntax, ImmutableArray<CssComponentValue> value, List<(CssToken, LeafKind)> marks)
    {
        var m = new GrammarMatcher(Significant(value), marks);
        GrammarNode root = GrammarParser.Parse(syntax);
        bool Run() => m.Match(root, 0, double.NegativeInfinity, double.PositiveInfinity, end => end == m._tokens.Length);
        if (Weight(value) <= ShortValue)
        {
            return Run();
        }

        // Continuations need stack in proportion to the list length, and default stacks differ by platform
        // (Windows threads are small), so long values are matched on a thread with a known, large stack.
        bool result = false;
        var thread = new Thread(() => result = Run(), LongValueStack);
        thread.Start();
        thread.Join();
        return result;
    }

    private const int ShortValue = 24;
    private const int LongValueStack = 16 * 1024 * 1024;

    // Number of significant tokens including those inside functions.
    private static int Weight(ImmutableArray<CssComponentValue> value) =>
        value.Sum(x => x switch { CssFunction f => 1 + Weight(f.Value), CssToken { Kind: CssTokenKind.Whitespace } => 0, _ => 1 });

    private bool Match(GrammarNode n, int p, double low, double high, Func<int, bool> next)
    {
        // Continuations recurse once per list item, so the guard is the real stack, not a small constant.
        if (--_budget < 0 || _depth > 40000 || !RuntimeHelpers.TryEnsureSufficientExecutionStack())
        {
            return false;
        }

        _depth++;
        int mark = _marks.Count;
        bool ok = MatchCore(n, p, low, high, next);
        _depth--;
        if (!ok && _marks.Count > mark)
        {
            _marks.RemoveRange(mark, _marks.Count - mark);
        }

        return ok;
    }

    private bool MatchCore(GrammarNode n, int p, double low, double high, Func<int, bool> next)
    {
        CssComponentValue? v = p < _tokens.Length ? _tokens[p] : null;
        switch (n.Kind)
        {
            case NodeKind.Sequence:
                bool Seq(int i, int at)
                {
                    if (i == n.Children.Length)
                    {
                        return next(at);
                    }

                    GrammarNode child = n.Children[i];
                    if (Match(child, at, low, high, e => Seq(i + 1, e)))
                    {
                        return true;
                    }

                    // A comma next to omitted terms is omitted too (css-values-4 §2.6).
                    return child is { Kind: NodeKind.Literal, Text: "," } && (at == p || at == _tokens.Length) && Seq(i + 1, at);
                }

                return Seq(0, p);
            case NodeKind.One:
                foreach (GrammarNode c in n.Children)
                {
                    if (Match(c, p, low, high, next))
                    {
                        return true;
                    }
                }

                return false;
            case NodeKind.All:
            case NodeKind.Any:
                bool Pick(long used, int count, int at)
                {
                    for (int i = 0; i < n.Children.Length; i++)
                    {
                        if ((used & (1L << i)) == 0 && Match(n.Children[i], at, low, high, e => e > at && Pick(used | (1L << i), count + 1, e)))
                        {
                            return true;
                        }
                    }

                    if (n.Kind == NodeKind.Any)
                    {
                        return count > 0 && next(at);
                    }

                    // Every unused term of && must be able to match nothing.
                    for (int i = 0; i < n.Children.Length; i++)
                    {
                        if ((used & (1L << i)) == 0 && !Match(n.Children[i], at, low, high, e => e == at))
                        {
                            return false;
                        }
                    }

                    return next(at);
                }

                return Pick(0, 0, p);
            case NodeKind.Repeat:
                bool Again(int count, int at)
                {
                    if (count < n.Max && at < _tokens.Length)
                    {
                        int start = at;
                        if (n.Comma && count > 0)
                        {
                            start = _tokens[at] is CssToken { Kind: CssTokenKind.Comma } ? at + 1 : -1;
                        }

                        if (start >= 0 && Match(n.Children[0], start, low, high, e => e > start && Again(count + 1, e)))
                        {
                            return true;
                        }
                    }

                    return count >= n.Min && next(at);
                }

                return Again(0, p);
            case NodeKind.Keyword:
                if (v is CssToken { Kind: CssTokenKind.Ident } id && id.Value.Equals(n.Text, StringComparison.OrdinalIgnoreCase))
                {
                    _marks.Add((id, LeafKind.Keyword));
                    return next(p + 1);
                }

                return false;
            case NodeKind.Literal:
                if (v is CssSimpleBlock b && n.Text == "[")
                {
                    return false;
                }

                bool literal = v is CssToken t && (n.Text == "," ? t.Kind == CssTokenKind.Comma : t.Kind == CssTokenKind.Delim && t.Value == n.Text);
                return literal && next(p + 1);
            case NodeKind.Property:
                return PropertyRegistry.Find(n.Text)?.Syntax is { } ps && Match(GrammarParser.Parse(ps), p, Math.Max(low, n.Low), Math.Min(high, n.High), next);
            case NodeKind.Function:
                if (v is CssFunction f && f.Name.Equals(n.Text, StringComparison.OrdinalIgnoreCase))
                {
                    var inner = new GrammarMatcher(Significant(f.Value), _marks);
                    return inner.Match(n.Children[0], 0, double.NegativeInfinity, double.PositiveInfinity, e => e == inner._tokens.Length) && next(p + 1);
                }

                return false;
            default:
                return MatchType(n, p, Math.Max(low, n.Low), Math.Min(high, n.High), next);
        }
    }

    private bool Leaf(CssToken t, LeafKind kind, int p, Func<int, bool> next)
    {
        _marks.Add((t, kind));
        return next(p + 1);
    }

    private bool MatchType(GrammarNode n, int p, double low, double high, Func<int, bool> next)
    {
        if (p >= _tokens.Length)
        {
            return false;
        }

        CssComponentValue v = _tokens[p];
        CssToken? t = v as CssToken;
        bool InRange() => t!.Number >= low && t.Number <= high;
        bool Fn(CssCalcType wanted) => MathParser.Parse(v) is { } c && c.Type() is { } type
            && (type == wanted || (wanted == CssCalcType.Number && type == CssCalcType.Number)) && next(p + 1);
        bool Dimension(CssCalcType wanted) => t is { Kind: CssTokenKind.Dimension } && CalcNode.UnitType(t.Value.ToLowerInvariant()) == wanted && InRange() && next(p + 1);
        switch (n.Text)
        {
            case "length":
                if (t is { Kind: CssTokenKind.Number, Number: 0 })
                {
                    return Leaf(t, LeafKind.Length, p, next);
                }

                return Dimension(CssCalcType.Length) || Fn(CssCalcType.Length);
            case "percentage":
                return (t is { Kind: CssTokenKind.Percentage } && InRange() && next(p + 1)) || Fn(CssCalcType.Percent);
            case "length-percentage":
                // Mixed calc() is only valid here.
                if (MathParser.Parse(v)?.Type() == (CssCalcType.Length | CssCalcType.Percent))
                {
                    return next(p + 1);
                }

                break;
            case "number":
                return (t is { Kind: CssTokenKind.Number } && InRange() && Leaf(t, LeafKind.Number, p, next)) || Fn(CssCalcType.Number);
            case "integer":
                return (t is { Kind: CssTokenKind.Number, IsInteger: true } && InRange() && Leaf(t, LeafKind.Integer, p, next)) || Fn(CssCalcType.Number);
            case "zero":
                return t is { Kind: CssTokenKind.Number, Number: 0 } && next(p + 1);
            case "angle":
                return Dimension(CssCalcType.Angle) || Fn(CssCalcType.Angle);
            case "time":
                return Dimension(CssCalcType.Time) || Fn(CssCalcType.Time);
            case "resolution":
                return Dimension(CssCalcType.Resolution) || Fn(CssCalcType.Resolution);
            case "flex":
                return Dimension(CssCalcType.Flex);
            case "string":
                return t is { Kind: CssTokenKind.QuotedString } && next(p + 1);
            case "url":
                bool url = t is { Kind: CssTokenKind.Url } || (v is CssFunction { Name: var un } uf && un.Equals("url", StringComparison.OrdinalIgnoreCase)
                    && Significant(uf.Value) is [CssToken { Kind: CssTokenKind.QuotedString }]);
                return url && next(p + 1);
            case "custom-ident":
            case "counter-name":
            case "counter-style-name":
            case "keyframes-name":
                return t is { Kind: CssTokenKind.Ident } && !Wide.Contains(t.Value) && Leaf(t, LeafKind.CustomIdent, p, next);
            case "ident":
                return t is { Kind: CssTokenKind.Ident } && Leaf(t, LeafKind.CustomIdent, p, next);
            case "dashed-ident":
            case "custom-property-name":
                return t is { Kind: CssTokenKind.Ident } && t.Value.StartsWith("--", StringComparison.Ordinal) && Leaf(t, LeafKind.CustomIdent, p, next);
            case "color":
                // currentcolor is assumed known here; it is substituted at computed-value time.
                if (ColorParser.Parse(v, null, default(CssColor)) is null)
                {
                    return false;
                }

                return t is null ? next(p + 1) : Leaf(t, LeafKind.Color, p, next);
            case "declaration-value":
            case "any-value":
                return next(_tokens.Length);
            case "line-names":
                return v is CssSimpleBlock { Opener: CssTokenKind.LeftBracket } names
                    && Significant(names.Value).All(x => x is CssToken { Kind: CssTokenKind.Ident }) && next(p + 1);
        }

        return Types.TryGetValue(n.Text, out string? syntax)
            && Match(GrammarParser.Parse(syntax), p, low, high, next);
    }
}
