using System.Collections.Immutable;
using Kweb.Syntax.Css;

namespace Kweb.Style;

/// <summary>A colour keyword as specified (named, system or <c>currentcolor</c>).</summary>
public sealed class CssColorKeyword(string name) : CssValue
{
    /// <summary>The lower-case keyword.</summary>
    public string Name { get; } = name;

    private protected override string Serialize() => Name;
}

/// <summary>A colour function that needs <c>currentcolor</c> or computed lengths.</summary>
public sealed class CssColorFunction : CssValue
{
    internal CssColorFunction(CssFunction source) => Source = source;

    internal CssFunction Source { get; }

    private protected override string Serialize() => CssSerializer.SerializeValues([Source]);
}

/// <summary>Turns component values into typed values.</summary>
internal static class ValueParser
{
    /// <summary>Validates against the property grammar and returns the typed specified value, or null.</summary>
    public static CssValue? Parse(PropertyDefinition property, ImmutableArray<CssComponentValue> tokens)
    {
        if (property.Syntax is null)
        {
            return null;
        }

        var marks = new List<(CssToken, LeafKind)>();
        return GrammarMatcher.Matches(property.Syntax, tokens, marks) ? Shape(property.Name, Build(tokens, marks)) : null;
    }

    /// <summary>Validates against a syntax string (used by <c>@property</c>).</summary>
    public static CssValue? ParseSyntax(string syntax, ImmutableArray<CssComponentValue> tokens)
    {
        var marks = new List<(CssToken, LeafKind)>();
        return GrammarMatcher.Matches(syntax, tokens, marks) ? Build(tokens, marks) : null;
    }

    private static CssValue Build(ImmutableArray<CssComponentValue> tokens, List<(CssToken, LeafKind)> marks)
    {
        var kinds = new Dictionary<CssToken, LeafKind>(ReferenceEqualityComparer.Instance);
        foreach ((CssToken t, LeafKind k) in marks)
        {
            kinds[t] = k;
        }

        return List(GrammarMatcher.Significant(tokens), kinds);
    }

    private static CssValue List(ImmutableArray<CssComponentValue> v, Dictionary<CssToken, LeafKind> kinds)
    {
        foreach (CssSeparator sep in (ReadOnlySpan<CssSeparator>)[CssSeparator.Comma, CssSeparator.Slash])
        {
            var parts = new List<ImmutableArray<CssComponentValue>>();
            int start = 0;
            for (int i = 0; i < v.Length; i++)
            {
                if (v[i] is CssToken t && (sep == CssSeparator.Comma ? t.Kind == CssTokenKind.Comma : t.Kind == CssTokenKind.Delim && t.Value == "/"))
                {
                    parts.Add(v[start..i]);
                    start = i + 1;
                }
            }

            if (parts.Count > 0)
            {
                parts.Add(v[start..]);
                return new CssList([.. parts.Select(p => List(p, kinds))], sep);
            }
        }

        return v.Length == 1 ? Item(v[0], kinds) : new CssList([.. v.Select(x => Item(x, kinds))], CssSeparator.Space);
    }

    private static CssValue Item(CssComponentValue v, Dictionary<CssToken, LeafKind> kinds)
    {
        switch (v)
        {
            case CssToken t:
                bool marked = kinds.TryGetValue(t, out LeafKind kind);
                switch (t.Kind)
                {
                    case CssTokenKind.Ident:
                        return marked && kind == LeafKind.Color ? new CssColorKeyword(t.Value.ToLowerInvariant())
                            : marked && kind == LeafKind.CustomIdent ? new CssIdent(t.Value)
                            : new CssKeyword(t.Value.ToLowerInvariant());
                    case CssTokenKind.Number:
                        return marked && kind == LeafKind.Length ? new CssLength(0)
                            : marked && kind == LeafKind.Integer ? new CssInteger((long)t.Number)
                            : new CssNumber(t.Number);
                    case CssTokenKind.Percentage:
                        return new CssPercentage(t.Number);
                    case CssTokenKind.Dimension:
                        string unit = t.Value.ToLowerInvariant();
                        return CalcNode.UnitType(unit) switch
                        {
                            CssCalcType.Angle => new CssAngle(t.Number, unit),
                            CssCalcType.Time => new CssTime(t.Number, unit),
                            CssCalcType.Resolution => new CssResolution(t.Number, unit),
                            CssCalcType.Flex => new CssFlex(t.Number),
                            _ => new CssLength(t.Number, unit),
                        };
                    case CssTokenKind.QuotedString:
                        return new CssString(t.Value);
                    case CssTokenKind.Url:
                        return new CssUrl(t.Value);
                    case CssTokenKind.Hash:
                        return ColorParser.Parse(t) is { } hc ? new CssColorValue(hc) : new CssIdent("#" + t.Value);
                    default:
                        return new CssKeyword(t.Value);
                }

            case CssSimpleBlock b:
                return new CssLineNames([.. b.Value.OfType<CssToken>().Where(x => x.Kind == CssTokenKind.Ident).Select(x => x.Value)]);
            case CssFunction f:
                return Function(f, kinds);
            default:
                return new CssKeyword(string.Empty);
        }
    }

    private static CssValue Function(CssFunction f, Dictionary<CssToken, LeafKind> kinds)
    {
        string name = f.Name.ToLowerInvariant();
        if (MathParser.Parse(f) is { } calc)
        {
            return new CssCalc(calc.Simplify(null));
        }

        if (name is "rgb" or "rgba" or "hsl" or "hsla" or "hwb" or "lab" or "lch" or "oklab" or "oklch" or "color" or "color-mix" or "light-dark")
        {
            bool contextual = DependsOnContext(f);
            return !contextual && ColorParser.Parse(f) is { } c ? new CssColorValue(c) : new CssColorFunction(f);
        }

        if (name == "url" && GrammarMatcher.Significant(f.Value) is [CssToken s])
        {
            return new CssUrl(s.Value);
        }

        ImmutableArray<CssComponentValue> args = GrammarMatcher.Significant(f.Value);
        if (name.EndsWith("-gradient", StringComparison.Ordinal))
        {
            return Gradient(name, args, kinds);
        }

        return new CssFunctionValue(name, args.IsEmpty ? null : List(args, kinds));
    }

    private static bool DependsOnContext(CssFunction f) => f.Value.Any(x => x switch
    {
        CssToken { Kind: CssTokenKind.Ident } t => t.Value.Equals("currentcolor", StringComparison.OrdinalIgnoreCase),
        CssToken { Kind: CssTokenKind.Dimension } d => !LengthContext.IsAbsolute(d.Value.ToLowerInvariant()) && CalcNode.UnitType(d.Value.ToLowerInvariant()) == CssCalcType.Length,
        CssFunction inner => DependsOnContext(inner),
        _ => false,
    });

    private static CssGradient Gradient(string name, ImmutableArray<CssComponentValue> args, Dictionary<CssToken, LeafKind> kinds)
    {
        CssValue? configuration = null;
        var stops = ImmutableArray.CreateBuilder<CssGradientStop>();
        int start = 0;
        for (int i = 0; i <= args.Length; i++)
        {
            if (i < args.Length && args[i] is not CssToken { Kind: CssTokenKind.Comma })
            {
                continue;
            }

            ImmutableArray<CssComponentValue> part = args[start..i];
            start = i + 1;
            CssValue? color = null;
            var positions = ImmutableArray.CreateBuilder<CssValue>();
            foreach (CssComponentValue x in part)
            {
                if (color is null && ColorParser.Parse(x, null, default(CssColor)) is not null)
                {
                    color = x is CssToken { Kind: CssTokenKind.Ident } k ? new CssColorKeyword(k.Value.ToLowerInvariant()) : Item(x, kinds);
                }
                else
                {
                    positions.Add(x is CssToken { Kind: CssTokenKind.Number, Number: 0 } ? new CssLength(0) : Item(x, kinds));
                }
            }

            bool first = stops.Count == 0 && configuration is null && color is null && i < args.Length
                && positions.Any(v => v is CssKeyword or CssAngle || positions.Count > 2);
            if (first)
            {
                configuration = positions.Count == 1 ? positions[0] : new CssList(positions.ToImmutable(), CssSeparator.Space);
            }
            else
            {
                stops.Add(new CssGradientStop(color, positions.ToImmutable()));
            }
        }

        return new CssGradient(name, configuration, stops.ToImmutable());
    }

    // Property-specific typed shapes.
    private static CssValue Shape(string property, CssValue value)
    {
        static IEnumerable<CssValue> Items(CssValue v, CssSeparator s) => v is CssList l && l.Separator == s ? l.Items : [v];
        static CssValue Commas(List<CssValue> items) => items.Count == 1 ? items[0] : new CssList([.. items], CssSeparator.Comma);
        switch (property)
        {
            case "font-family":
                return Commas([.. Items(value, CssSeparator.Comma).Select(Family)]);
            case "box-shadow" or "text-shadow" when value is not CssKeyword:
                return Commas([.. Items(value, CssSeparator.Comma).Select(s => Shadow([.. Items(s, CssSeparator.Space)]))]);
            case "grid-template-columns" or "grid-template-rows" or "grid-auto-columns" or "grid-auto-rows" when value is not CssKeyword and not (CssList { Separator: not CssSeparator.Space }):
                return new CssTrackList([.. Items(value, CssSeparator.Space)]);
            default:
                return value;
        }
    }

    private static CssValue Family(CssValue v)
    {
        string name = v switch
        {
            CssString s => s.Value,
            CssList l => string.Join(" ", l.Items.Select(i => i is CssKeyword k ? k.Name : i is CssIdent d ? d.Name : i.Text)),
            CssIdent d => d.Name,
            CssKeyword k => k.Name,
            _ => v.Text,
        };
        bool generic = v is CssKeyword or CssIdent && name.ToLowerInvariant() is "serif" or "sans-serif" or "monospace" or "cursive" or "fantasy" or "system-ui" or "math" or "ui-serif" or "ui-sans-serif" or "ui-monospace" or "ui-rounded";
        return new CssFontFamily(generic ? name.ToLowerInvariant() : name, generic);
    }

    private static CssValue Shadow(List<CssValue> parts)
    {
        CssValue? color = parts.FirstOrDefault(p => p is CssColorValue or CssColorKeyword or CssColorFunction);
        bool inset = parts.Any(p => p is CssKeyword { Name: "inset" });
        List<CssValue> n = [.. parts.Where(p => p is CssLength or CssCalc)];
        return n.Count < 2 ? new CssList([.. parts], CssSeparator.Space) : new CssShadow(color, n[0], n[1], n.ElementAtOrDefault(2), n.ElementAtOrDefault(3), inset);
    }
}
