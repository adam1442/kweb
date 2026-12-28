#pragma warning disable CA1308 // CSS keywords are ASCII; lower-casing is the normalisation the specifications prescribe.
using System.Globalization;
using System.Text;
using Kweb.Syntax.Css;

namespace Kweb.Style;

/// <summary>The <c>system</c> descriptor of a counter style.</summary>
public enum CounterSystem
{
    /// <summary>Repeat the symbols.</summary>
    Cyclic,

    /// <summary>Each symbol once, then the fallback.</summary>
    Fixed,

    /// <summary>Repeat a symbol more often as the value grows (<c>*</c>, <c>**</c>).</summary>
    Symbolic,

    /// <summary>Bijective numeration (a, b, ..., z, aa).</summary>
    Alphabetic,

    /// <summary>Positional numeration.</summary>
    Numeric,

    /// <summary>Sums of weighted symbols (roman numerals).</summary>
    Additive,
}

/// <summary>A counter style: the definition behind <c>list-style-type</c> and <c>counter()</c> (CSS Counter Styles 3).</summary>
public sealed class CounterStyle
{
    internal CounterStyle(string name) => Name = name;

    /// <summary>The name.</summary>
    public string Name { get; }

    internal CounterSystem? System { get; set; }

    internal string? ExtendsName { get; set; }

    internal int FixedFirst { get; set; } = 1;

    internal string[]? Symbols { get; set; }

    internal (long Weight, string Symbol)[]? AdditiveSymbols { get; set; }

    internal string? NegativePrefix { get; set; }

    internal string? NegativeSuffix { get; set; }

    internal string? Prefix { get; set; }

    internal string? Suffix { get; set; }

    internal (int Length, string Symbol)? Pad { get; set; }

    internal (long Low, long High)? Range { get; set; }

    internal string? Fallback { get; set; }

    internal bool Valid { get; set; } = true;
}

/// <summary>The counter styles known to a document: the predefined ones plus <c>@counter-style</c> rules.</summary>
public sealed class CounterStyleSet
{
    private static readonly Lazy<Dictionary<string, CounterStyle>> Predefined = new(() =>
    {
        var map = new Dictionary<string, CounterStyle>(StringComparer.Ordinal);
        using Stream? stream = typeof(CounterStyleSet).Assembly.GetManifestResourceStream("Kweb.Style.ua.counter-styles.css");
        using var reader = new StreamReader(stream ?? throw new InvalidOperationException("counter-styles.css is not embedded"), Encoding.UTF8);
        foreach (CounterStyle s in ParseAll(reader.ReadToEnd()))
        {
            map[s.Name] = s;
        }

        return map;
    });

    private readonly Dictionary<string, CounterStyle> _user = new(StringComparer.Ordinal);

    /// <summary>Names of the predefined counter styles.</summary>
    public static IReadOnlyCollection<string> PredefinedNames => Predefined.Value.Keys;

    /// <summary>Whether a counter style of that name exists.</summary>
    /// <param name="name">The name (case sensitive, as in CSS counter style names).</param>
    /// <returns>True when known.</returns>
    public bool Contains(string name) => Find(name) is not null;

    /// <summary>Registers the text of one <c>@counter-style</c> rule; invalid rules are ignored.</summary>
    /// <param name="ruleText">The rule including braces.</param>
    /// <returns>True when the rule was valid.</returns>
    public bool Add(string ruleText)
    {
        ArgumentNullException.ThrowIfNull(ruleText);
        CounterStyle? style = ParseOne(ruleText);
        if (style is null || !style.Valid)
        {
            return false;
        }

        _user[style.Name] = style;
        return true;
    }

    /// <summary>The marker text of <c>list-style-type</c>: prefix, representation and suffix.</summary>
    /// <param name="name">Counter style name.</param>
    /// <param name="value">Counter value.</param>
    /// <returns>E.g. <c>"3. "</c>.</returns>
    public string Marker(string name, long value)
    {
        CounterStyle style = Find(name) ?? Find("decimal")!;
        return Effective(style, s => s.Prefix, string.Empty) + Format(style, value, 0) + Effective(style, s => s.Suffix, ". ");
    }

    /// <summary>The representation of a counter value as <c>counter(x, style)</c> produces it.</summary>
    /// <param name="name">Counter style name.</param>
    /// <param name="value">Counter value.</param>
    /// <returns>The text without prefix and suffix.</returns>
    public string Format(string name, long value) => Format(Find(name) ?? Find("decimal")!, value, 0);

    internal CounterStyle? Find(string name) => _user.TryGetValue(name, out CounterStyle? u) ? u : Predefined.Value.GetValueOrDefault(name);

    private T Effective<T>(CounterStyle style, Func<CounterStyle, T?> get, T fallback)
        where T : class
    {
        CounterStyle? s = style;
        for (int i = 0; i < 16 && s is not null; i++)
        {
            if (get(s) is { } v)
            {
                return v;
            }

            s = s.ExtendsName is { } e ? Find(e) : null;
        }

        return fallback;
    }

    private (long, long) RangeOf(CounterStyle style, CounterSystem system)
    {
        CounterStyle? s = style;
        for (int i = 0; i < 16 && s is not null; i++)
        {
            if (s.Range is { } r)
            {
                return r;
            }

            s = s.ExtendsName is { } e ? Find(e) : null;
        }

        return system switch
        {
            CounterSystem.Alphabetic or CounterSystem.Symbolic => (1, long.MaxValue),
            CounterSystem.Additive => (0, long.MaxValue),
            _ => (long.MinValue, long.MaxValue),
        };
    }

    // Resolves "extends" chains to the style that owns the algorithm.
    private CounterStyle? Algorithm(CounterStyle style)
    {
        CounterStyle? s = style;
        for (int i = 0; i < 16 && s is not null; i++)
        {
            if (s.System is not null)
            {
                return s;
            }

            s = s.ExtendsName is { } e ? Find(e) : null;
        }

        return null;
    }

    private string Format(CounterStyle style, long value, int depth)
    {
        if (Algorithmic.TryFormat(style.Name, value, out string algorithmic))
        {
            return algorithmic;
        }

        CounterStyle? owner = Algorithm(style);
        if (owner is null || depth > 16)
        {
            return DecimalFallback(value);
        }

        CounterSystem system = owner.System!.Value;
        (long low, long high) = RangeOf(style, system);
        bool negativeAware = system is not (CounterSystem.Cyclic or CounterSystem.Fixed);
        string? rep = null;
        if (value >= low && value <= high)
        {
            long magnitude = negativeAware ? Math.Abs(value) : value;
            rep = Generate(owner, system, magnitude);
        }

        if (rep is null)
        {
            string fallback = Effective(style, s => s.Fallback, "decimal");
            return Find(fallback) is { } fb && !ReferenceEquals(fb, style) ? Format(fb, value, depth + 1) : DecimalFallback(value);
        }

        string prefix = "-";
        string suffix = string.Empty;
        bool negative = negativeAware && value < 0;
        CounterStyle? negOwner = style;
        for (int i = 0; i < 16 && negOwner is not null; i++)
        {
            if (negOwner.NegativePrefix is not null)
            {
                prefix = negOwner.NegativePrefix;
                suffix = negOwner.NegativeSuffix ?? string.Empty;
                break;
            }

            negOwner = negOwner.ExtendsName is { } e ? Find(e) : null;
        }

        if (Effective(style, s => s.Pad is { } p ? p.Symbol : null, string.Empty) is { Length: > 0 } padSymbol)
        {
            CounterStyle? padOwner = style;
            int length = 0;
            for (int i = 0; i < 16 && padOwner is not null; i++)
            {
                if (padOwner.Pad is { } p)
                {
                    length = p.Length;
                    break;
                }

                padOwner = padOwner.ExtendsName is { } e ? Find(e) : null;
            }

            int current = new StringInfo(rep).LengthInTextElements + (negative ? new StringInfo(prefix + suffix).LengthInTextElements : 0);
            var sb = new StringBuilder();
            for (int i = current; i < length; i++)
            {
                sb.Append(padSymbol);
            }

            rep = sb.Append(rep).ToString();
        }

        return negative ? prefix + rep + suffix : rep;
    }

    private static string DecimalFallback(long value) => value.ToString(CultureInfo.InvariantCulture);

    private static string? Generate(CounterStyle s, CounterSystem system, long value)
    {
        string[] symbols = s.Symbols ?? [];
        int n = symbols.Length;
        switch (system)
        {
            case CounterSystem.Cyclic:
                return n == 0 ? null : symbols[(int)(((value - 1) % n + n) % n)];
            case CounterSystem.Fixed:
                long index = value - s.FixedFirst;
                return n > 0 && index >= 0 && index < n ? symbols[index] : null;
            case CounterSystem.Symbolic:
                if (n == 0 || value < 1)
                {
                    return null;
                }

                long repeats = (value - 1) / n + 1;
                string symbol = symbols[(int)((value - 1) % n)];
                return repeats > 4096 ? null : string.Concat(Enumerable.Repeat(symbol, (int)repeats));
            case CounterSystem.Alphabetic:
                if (n < 2 || value < 1)
                {
                    return null;
                }

                var parts = new Stack<string>();
                for (long v = value; v != 0; v /= n)
                {
                    v--;
                    parts.Push(symbols[(int)(v % n)]);
                }

                return string.Concat(parts);
            case CounterSystem.Numeric:
                if (n < 2)
                {
                    return null;
                }

                if (value == 0)
                {
                    return symbols[0];
                }

                var digits = new Stack<string>();
                for (long v = value; v != 0; v /= n)
                {
                    digits.Push(symbols[(int)(v % n)]);
                }

                return string.Concat(digits);
            default:
                (long Weight, string Symbol)[] table = s.AdditiveSymbols ?? [];
                if (value == 0)
                {
                    foreach ((long w, string sym) in table)
                    {
                        if (w == 0)
                        {
                            return sym;
                        }
                    }

                    return null;
                }

                var sb = new StringBuilder();
                long rest = value;
                foreach ((long w, string sym) in table)
                {
                    if (w <= 0 || rest == 0)
                    {
                        continue;
                    }

                    long count = rest / w;
                    if (count > 4096)
                    {
                        return null;
                    }

                    for (long k = 0; k < count; k++)
                    {
                        sb.Append(sym);
                    }

                    rest -= count * w;
                }

                return rest == 0 ? sb.ToString() : null;
        }
    }

    internal static IEnumerable<CounterStyle> ParseAll(string css)
    {
        int i = 0;
        while ((i = css.IndexOf("@counter-style", i, StringComparison.Ordinal)) >= 0)
        {
            int open = css.IndexOf('{', i);
            int close = open < 0 ? -1 : css.IndexOf('}', open);
            if (close < 0)
            {
                yield break;
            }

            if (ParseOne(css[i..(close + 1)]) is { Valid: true } style)
            {
                yield return style;
            }

            i = close + 1;
        }
    }

    internal static CounterStyle? ParseOne(string rule)
    {
        int open = rule.IndexOf('{', StringComparison.Ordinal);
        int close = rule.LastIndexOf('}');
        const string Keyword = "@counter-style";
        if (open < 0 || close < open || !rule.TrimStart().StartsWith(Keyword, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        int start = rule.IndexOf(Keyword, StringComparison.OrdinalIgnoreCase) + Keyword.Length;
        string name = rule[start..open].Trim();
        if (name.Length == 0 || name.Contains(' ', StringComparison.Ordinal) || name.ToLowerInvariant() is "none" or "decimal-bogus" or "inherit" or "initial" or "unset" or "default")
        {
            return null;
        }

        var style = new CounterStyle(name);
        foreach (CssDeclarationSyntax d in CssStylesheetParser.ParseDeclarations(rule[(open + 1)..close], null))
        {
            var values = d.Value.Where(v => v is not CssToken { Kind: CssTokenKind.Whitespace }).ToList();
            switch (d.NormalizedName)
            {
                case "system":
                    ParseSystem(style, values);
                    break;
                case "symbols":
                    style.Symbols = Symbols(values) ?? Invalid<string[]>(style);
                    break;
                case "additive-symbols":
                    style.AdditiveSymbols = Additive(values) ?? Invalid<(long, string)[]>(style);
                    break;
                case "negative":
                    string[]? neg = Symbols(values);
                    if (neg is { Length: 1 or 2 })
                    {
                        style.NegativePrefix = neg[0];
                        style.NegativeSuffix = neg.Length > 1 ? neg[1] : string.Empty;
                    }

                    break;
                case "prefix" when Symbols(values) is [var p]:
                    style.Prefix = p;
                    break;
                case "suffix" when Symbols(values) is [var q]:
                    style.Suffix = q;
                    break;
                case "pad" when values is [CssToken { Kind: CssTokenKind.Number, IsInteger: true } len, ..] && Symbols(values.Skip(1).ToList()) is [var padSymbol] && len.Number >= 0:
                    style.Pad = ((int)len.Number, padSymbol);
                    break;
                case "range":
                    style.Range = Range(values);
                    break;
                case "fallback" when values is [CssToken { Kind: CssTokenKind.Ident } f]:
                    style.Fallback = f.Value;
                    break;
                default:
                    break;
            }
        }

        // Descriptors required by the system (Counter Styles 3, section 3).
        if (style.Valid && style.System is { } sys && style.ExtendsName is null)
        {
            style.Valid = sys switch
            {
                CounterSystem.Additive => style.AdditiveSymbols is { Length: > 0 },
                CounterSystem.Cyclic or CounterSystem.Fixed or CounterSystem.Symbolic => style.Symbols is { Length: > 0 },
                _ => style.Symbols is { Length: > 1 },
            };
        }

        return style;
    }

    private static T? Invalid<T>(CounterStyle style)
        where T : class
    {
        style.Valid = false;
        return null;
    }

    private static void ParseSystem(CounterStyle style, List<CssComponentValue> values)
    {
        if (values is not [CssToken { Kind: CssTokenKind.Ident } word, .. var rest])
        {
            style.Valid = false;
            return;
        }

        switch (word.Value.ToLowerInvariant())
        {
            case "cyclic":
                style.System = CounterSystem.Cyclic;
                break;
            case "symbolic":
                style.System = CounterSystem.Symbolic;
                break;
            case "alphabetic":
                style.System = CounterSystem.Alphabetic;
                break;
            case "numeric":
                style.System = CounterSystem.Numeric;
                break;
            case "additive":
                style.System = CounterSystem.Additive;
                break;
            case "fixed":
                style.System = CounterSystem.Fixed;
                if (rest is [CssToken { Kind: CssTokenKind.Number, IsInteger: true } first])
                {
                    style.FixedFirst = (int)first.Number;
                }

                break;
            case "extends" when rest is [CssToken { Kind: CssTokenKind.Ident } parent]:
                style.ExtendsName = parent.Value;
                break;
            default:
                style.Valid = false;
                break;
        }
    }

    private static string[]? Symbols(List<CssComponentValue> values)
    {
        var result = new List<string>();
        foreach (CssComponentValue v in values)
        {
            if (v is CssToken { Kind: CssTokenKind.QuotedString or CssTokenKind.Ident } t)
            {
                result.Add(t.Value);
            }
            else
            {
                // Image symbols (url()) cannot be rendered as text.
                return null;
            }
        }

        return [.. result];
    }

    private static (long, string)[]? Additive(List<CssComponentValue> values)
    {
        var result = new List<(long, string)>();
        int i = 0;
        while (i < values.Count)
        {
            if (values[i] is not CssToken { Kind: CssTokenKind.Number, IsInteger: true } weight || i + 1 >= values.Count
                || values[i + 1] is not CssToken { Kind: CssTokenKind.QuotedString or CssTokenKind.Ident } symbol)
            {
                // The tuples are written weight symbol; the spec also allows symbol weight? No: weight first only.
                return null;
            }

            result.Add(((long)weight.Number, symbol.Value));
            i += 2;
            if (i < values.Count)
            {
                if (values[i] is not CssToken { Kind: CssTokenKind.Comma })
                {
                    return null;
                }

                i++;
            }
        }

        // Weights must be strictly descending.
        for (int k = 1; k < result.Count; k++)
        {
            if (result[k].Item1 >= result[k - 1].Item1)
            {
                return null;
            }
        }

        return [.. result];
    }

    private static (long, long)? Range(List<CssComponentValue> values)
    {
        if (values is [CssToken { Kind: CssTokenKind.Ident } auto] && auto.Value.Equals("auto", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (values.Count != 2)
        {
            return null;
        }

        static long? Bound(CssComponentValue v, long infinite) => v switch
        {
            CssToken { Kind: CssTokenKind.Number, IsInteger: true } n => (long)n.Number,
            CssToken { Kind: CssTokenKind.Ident } i when i.Value.Equals("infinite", StringComparison.OrdinalIgnoreCase) => infinite,
            _ => null,
        };

        return Bound(values[0], long.MinValue) is { } lo && Bound(values[1], long.MaxValue) is { } hi && lo <= hi ? (lo, hi) : null;
    }
}
