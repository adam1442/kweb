using System.Collections.Immutable;
using Kweb.Syntax.Css;

namespace Kweb.Style;

/// <summary>The type of a math expression.</summary>
[Flags]
public enum CssCalcType
{
    /// <summary>A plain number.</summary>
    Number = 0,

    /// <summary>Length.</summary>
    Length = 1,

    /// <summary>Percentage.</summary>
    Percent = 2,

    /// <summary>Angle.</summary>
    Angle = 4,

    /// <summary>Time.</summary>
    Time = 8,

    /// <summary>Resolution.</summary>
    Resolution = 16,

    /// <summary>Flex.</summary>
    Flex = 32,
}

/// <summary>A node of a calculation tree (css-values-4 §10). <c>Op</c> is "leaf", "+", "*", "/", "neg" or a function name.</summary>
public sealed class CalcNode
{
    internal CalcNode(double value, string unit)
    {
        Op = "leaf";
        Value = value;
        Unit = unit;
        Children = [];
    }

    internal CalcNode(string op, ImmutableArray<CalcNode> children, string unit = "")
    {
        Op = op;
        Children = children;
        Unit = unit;
    }

    /// <summary>Operator.</summary>
    public string Op { get; }

    /// <summary>Leaf value.</summary>
    public double Value { get; }

    /// <summary>Leaf unit ("" number, "%"), or the strategy of <c>round()</c>.</summary>
    public string Unit { get; }

    /// <summary>Operands.</summary>
    public ImmutableArray<CalcNode> Children { get; }

    internal bool IsLeaf => Op == "leaf";

    internal static CssCalcType? UnitType(string unit) => unit switch
    {
        "" => CssCalcType.Number,
        "%" => CssCalcType.Percent,
        "deg" or "grad" or "rad" or "turn" => CssCalcType.Angle,
        "s" or "ms" => CssCalcType.Time,
        "dpi" or "dpcm" or "dppx" or "x" => CssCalcType.Resolution,
        "fr" => CssCalcType.Flex,
        _ => LengthContext.IsLengthUnit(unit) ? CssCalcType.Length : null,
    };

    /// <summary>Type checking; null is a type error.</summary>
    internal CssCalcType? Type()
    {
        if (IsLeaf)
        {
            return UnitType(Unit);
        }

        var types = new CssCalcType[Children.Length];
        for (int i = 0; i < types.Length; i++)
        {
            if (Children[i].Type() is not { } t)
            {
                return null;
            }

            types[i] = t;
        }

        switch (Op)
        {
            case "neg":
                return types[0];
            case "*":
                CssCalcType product = CssCalcType.Number;
                foreach (CssCalcType t in types)
                {
                    if (t != CssCalcType.Number)
                    {
                        if (product != CssCalcType.Number)
                        {
                            return null;
                        }

                        product = t;
                    }
                }

                return product;
            case "/":
                return types[1] == CssCalcType.Number ? types[0] : null;
            case "sin" or "cos" or "tan":
                return types[0] is CssCalcType.Number or CssCalcType.Angle ? CssCalcType.Number : null;
            case "asin" or "acos" or "atan":
                return types[0] == CssCalcType.Number ? CssCalcType.Angle : null;
            case "atan2":
                return Sum(types) is null ? null : CssCalcType.Angle;
            case "pow" or "sqrt" or "exp" or "log":
                return types.All(t => t == CssCalcType.Number) ? CssCalcType.Number : null;
            case "sign":
                return CssCalcType.Number;
            default:
                return Sum(types);
        }
    }

    private static CssCalcType? Sum(CssCalcType[] types)
    {
        CssCalcType all = types[0];
        foreach (CssCalcType t in types)
        {
            if (t == all)
            {
                continue;
            }

            // Only a percentage may be added to another dimension; numbers never mix.
            const CssCalcType P = CssCalcType.Percent;
            if (t == CssCalcType.Number || all == CssCalcType.Number || ((t & ~P) != 0 && (all & ~P) != 0 && (t & ~P) != (all & ~P)) || !(t | all).HasFlag(P))
            {
                return null;
            }

            all |= t;
        }

        return all;
    }

    private static (double, string) Canonical(double v, string unit) => unit switch
    {
        "grad" => (v * 0.9, "deg"),
        "rad" => (v * 180 / Math.PI, "deg"),
        "turn" => (v * 360, "deg"),
        "ms" => (v / 1000, "s"),
        "dpi" => (v / 96, "dppx"),
        "dpcm" => (v * 2.54 / 96, "dppx"),
        "x" => (v, "dppx"),
        _ => (v, unit),
    };

    /// <summary>Simplifies (css-values-4 §10.10). With a context, relative lengths become px.</summary>
    internal CalcNode Simplify(LengthContext? context)
    {
        if (IsLeaf)
        {
            (double v, string u) = Canonical(Value, Unit);
            if ((context is not null || LengthContext.IsAbsolute(u)) && (context ?? new LengthContext()).TryToPixels(v, u, out double px))
            {
                return new CalcNode(px, "px");
            }

            return new CalcNode(v, u);
        }

        ImmutableArray<CalcNode> c = [.. Children.Select(x => x.Simplify(context))];
        switch (Op)
        {
            case "neg":
                return c[0].Scale(-1);
            case "+":
                var terms = new List<CalcNode>();
                foreach (CalcNode child in c.SelectMany(x => x.Op == "+" ? x.Children : [x]))
                {
                    int i = child.IsLeaf ? terms.FindIndex(t => t.IsLeaf && t.Unit == child.Unit) : -1;
                    if (i < 0)
                    {
                        terms.Add(child);
                    }
                    else
                    {
                        terms[i] = new CalcNode(terms[i].Value + child.Value, child.Unit);
                    }
                }

                return terms.Count == 1 ? terms[0] : new CalcNode("+", [.. terms]);
            case "*":
                double factor = 1;
                CalcNode? other = null;
                foreach (CalcNode child in c)
                {
                    if (child.IsLeaf && child.Unit.Length == 0)
                    {
                        factor *= child.Value;
                    }
                    else
                    {
                        other = child;
                    }
                }

                return other is null ? new CalcNode(factor, string.Empty) : other.Scale(factor);
            case "/":
                return c[1].IsLeaf ? c[0].Scale(1 / c[1].Value) : new CalcNode("/", c);
            default:
                return Evaluate(c) ?? new CalcNode(Op, c, Unit);
        }
    }

    private CalcNode Scale(double f)
    {
        if (IsLeaf)
        {
            return new CalcNode(Value * f, Unit);
        }

        if (Op == "+")
        {
            return new CalcNode("+", [.. Children.Select(x => x.Scale(f))]);
        }

        return f == 1 ? this : new CalcNode("*", [this, new CalcNode(f, string.Empty)]);
    }

    private CalcNode? Evaluate(ImmutableArray<CalcNode> c)
    {
        if (!c.All(x => x.IsLeaf))
        {
            return null;
        }

        string unit = c[0].Unit;
        if (c.Any(x => x.Unit != unit) || (unit.Length > 0 && unit is not ("px" or "deg" or "s" or "dppx" or "%" or "fr")))
        {
            return null;
        }

        // Percentages cannot be compared before their basis is known (it may be negative).
        if (unit == "%" && Op is not ("calc"))
        {
            return null;
        }

        double a = c[0].Value;
        double b = c.Length > 1 ? c[1].Value : 0;
        double Radians(double v) => unit == "deg" ? v * Math.PI / 180 : v;
        double Degrees(double v) => v * 180 / Math.PI;
        CalcNode N(double v) => new(v, string.Empty);
        CalcNode Same(double v) => new(v, unit);
        return Op switch
        {
            "calc" => c[0],
            "min" => Same(c.Min(x => x.Value)),
            "max" => Same(c.Max(x => x.Value)),
            "clamp" => Same(Math.Max(a, Math.Min(b, c[2].Value))),
            "abs" => Same(Math.Abs(a)),
            "sign" => N(Math.Sign(a)),
            "sin" => N(Math.Sin(Radians(a))),
            "cos" => N(Math.Cos(Radians(a))),
            "tan" => N(Math.Tan(Radians(a))),
            "asin" => new CalcNode(Degrees(Math.Asin(a)), "deg"),
            "acos" => new CalcNode(Degrees(Math.Acos(a)), "deg"),
            "atan" => new CalcNode(Degrees(Math.Atan(a)), "deg"),
            "atan2" => new CalcNode(Degrees(Math.Atan2(a, b)), "deg"),
            "pow" => N(Math.Pow(a, b)),
            "sqrt" => N(Math.Sqrt(a)),
            "hypot" => Same(Math.Sqrt(c.Sum(x => x.Value * x.Value))),
            "log" => N(c.Length > 1 ? Math.Log(a) / Math.Log(b) : Math.Log(a)),
            "exp" => N(Math.Exp(a)),
            "mod" => Same(Mod(a, b)),
            "rem" => Same(b == 0 || double.IsInfinity(a) ? double.NaN : double.IsInfinity(b) ? a : a % b),
            "round" => Same(Round(Unit, a, b)),
            _ => null,
        };
    }

    private static double Mod(double a, double b)
    {
        if (b == 0 || double.IsInfinity(a))
        {
            return double.NaN;
        }

        if (double.IsInfinity(b))
        {
            return double.IsNegative(a) == double.IsNegative(b) ? a : double.NaN;
        }

        return a - (b * Math.Floor(a / b));
    }

    private static double Round(string strategy, double a, double b)
    {
        if (b == 0)
        {
            return double.NaN;
        }

        double step = Math.Abs(b);
        double lower = Math.Floor(a / step) * step;
        double upper = lower == a ? a : lower + step;
        return strategy switch
        {
            "up" => upper,
            "down" => lower,
            "to-zero" => Math.Abs(lower) < Math.Abs(upper) ? lower : upper,
            _ => a - lower < upper - a ? lower : upper,
        };
    }

    internal string Serialize(bool nested)
    {
        if (IsLeaf)
        {
            return double.IsFinite(Value) ? CssFormat.Number(Value) + Unit : CssFormat.Number(Value) + (Unit.Length == 0 ? string.Empty : " * 1" + Unit);
        }

        switch (Op)
        {
            case "+":
                // css-values-4 §10.13: number, percentage, then dimensions ordered by unit, then the rest.
                var b = new System.Text.StringBuilder(nested ? "(" : string.Empty);
                bool first = true;
                foreach (CalcNode t in Children.OrderBy(x => !x.IsLeaf ? 3 : x.Unit.Length == 0 ? 0 : x.Unit == "%" ? 1 : 2).ThenBy(x => x.Unit, StringComparer.Ordinal))
                {
                    CalcNode term = t;
                    if (!first)
                    {
                        bool negative = t.IsLeaf && t.Value < 0;
                        b.Append(negative ? " - " : " + ");
                        term = negative ? t.Scale(-1) : t;
                    }

                    b.Append(term.Serialize(true));
                    first = false;
                }

                return b.Append(nested ? ")" : string.Empty).ToString();
            case "*":
            case "/":
                string s = string.Join(" " + Op + " ", Children.Select(x => x.Serialize(true)));
                return nested ? "(" + s + ")" : s;
            case "neg":
                return "-1 * " + Children[0].Serialize(true);
            default:
                string strategy = Op == "round" && Unit is not ("" or "nearest") ? Unit + ", " : string.Empty;
                return Op + "(" + strategy + string.Join(", ", Children.Select(x => x.Serialize(false))) + ")";
        }
    }
}

/// <summary>A math function value that could not be reduced to a single value.</summary>
public sealed class CssCalc : CssValue
{
    internal CssCalc(CalcNode root) => Root = root;

    /// <summary>The calculation tree.</summary>
    public CalcNode Root { get; }

    private protected override string Serialize() =>
        Root.IsLeaf || Root.Op is "+" or "*" or "/" or "neg" ? "calc(" + Root.Serialize(false) + ")" : Root.Serialize(false);
}

/// <summary>Parses math functions.</summary>
internal static class MathParser
{
    private static readonly HashSet<string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        "calc", "min", "max", "clamp", "round", "mod", "rem", "abs", "sign", "sin", "cos", "tan", "asin", "acos", "atan", "atan2", "pow", "sqrt", "hypot", "log", "exp",
    };

    public static bool IsMathFunction(CssComponentValue v) => v is CssFunction f && Names.Contains(f.Name);

    /// <summary>Returns a type-checked tree, or null when invalid.</summary>
    public static CalcNode? Parse(CssComponentValue v, IReadOnlyDictionary<string, double>? variables = null)
    {
        if (v is not CssFunction f || !Names.Contains(f.Name))
        {
            return null;
        }

        CalcNode? n = Function(f, variables, 0);
        return n?.Type() is null ? null : n;
    }

    private static CalcNode? Function(CssFunction f, IReadOnlyDictionary<string, double>? variables, int depth)
    {
        if (depth > 32)
        {
            return null;
        }

        string name = f.Name.ToLowerInvariant();
        List<List<CssComponentValue>> args = Split(f.Value);
        string strategy = string.Empty;
        if (name == "round" && args.Count > 0 && args[0].Count(t => !IsSpace(t)) == 1
            && args[0].First(t => !IsSpace(t)) is CssToken { Kind: CssTokenKind.Ident } s
            && s.Value.ToLowerInvariant() is "nearest" or "up" or "down" or "to-zero")
        {
            strategy = s.Value.ToLowerInvariant();
            args.RemoveAt(0);
        }

        var nodes = new List<CalcNode>();
        foreach (List<CssComponentValue> a in args)
        {
            if (name == "clamp" && a.Count(t => !IsSpace(t)) == 1 && a.First(t => !IsSpace(t)) is CssToken { Kind: CssTokenKind.Ident } none && none.Value.Equals("none", StringComparison.OrdinalIgnoreCase))
            {
                // clamp(none, v, max) and clamp(min, v, none).
                nodes.Add(new CalcNode(double.NaN, "none"));
                continue;
            }

            if (Sum(a, variables, depth + 1) is not { } node)
            {
                return null;
            }

            nodes.Add(node);
        }

        if (name == "clamp" && nodes.Count == 3 && (nodes[0].Unit == "none" || nodes[2].Unit == "none"))
        {
            (bool lo, bool hi) = (nodes[0].Unit == "none", nodes[2].Unit == "none");
            return lo && hi ? new CalcNode("calc", [nodes[1]]) : lo ? new CalcNode("min", [nodes[1], nodes[2]]) : new CalcNode("max", [nodes[0], nodes[1]]);
        }

        if (name == "round" && nodes.Count == 1)
        {
            nodes.Add(new CalcNode(1, string.Empty));
        }

        (int min, int max) = name switch
        {
            "min" or "max" or "hypot" => (1, 64),
            "clamp" => (3, 3),
            "round" or "mod" or "rem" or "atan2" or "pow" => (2, 2),
            "log" => (1, 2),
            _ => (1, 1),
        };
        return nodes.Count >= min && nodes.Count <= max ? new CalcNode(name, [.. nodes], strategy) : null;
    }

    private static bool IsSpace(CssComponentValue v) => v is CssToken { Kind: CssTokenKind.Whitespace };

    private static List<List<CssComponentValue>> Split(IEnumerable<CssComponentValue> values)
    {
        var result = new List<List<CssComponentValue>> { new() };
        foreach (CssComponentValue v in values)
        {
            if (v is CssToken { Kind: CssTokenKind.Comma })
            {
                result.Add([]);
            }
            else
            {
                result[^1].Add(v);
            }
        }

        return result;
    }

    private static CalcNode? Sum(List<CssComponentValue> t, IReadOnlyDictionary<string, double>? variables, int depth)
    {
        int i = 0;
        CalcNode? Value()
        {
            while (i < t.Count && IsSpace(t[i]))
            {
                i++;
            }

            if (i >= t.Count || depth > 32)
            {
                return null;
            }

            CssComponentValue v = t[i++];
            switch (v)
            {
                case CssToken { Kind: CssTokenKind.Number } n:
                    return new CalcNode(n.Number, string.Empty);
                case CssToken { Kind: CssTokenKind.Percentage } p:
                    return new CalcNode(p.Number, "%");
                case CssToken { Kind: CssTokenKind.Dimension } d:
                    string unit = d.Value.ToLowerInvariant();
                    return CalcNode.UnitType(unit) is null ? null : new CalcNode(d.Number, unit);
                case CssToken { Kind: CssTokenKind.Ident } id:
                    string k = id.Value.ToLowerInvariant();
                    if (variables is not null && variables.TryGetValue(k, out double val))
                    {
                        return new CalcNode(val, string.Empty);
                    }

                    double c = k switch { "e" => Math.E, "pi" => Math.PI, "infinity" => double.PositiveInfinity, "-infinity" => double.NegativeInfinity, "nan" => double.NaN, _ => 0 };
                    return c == 0 ? null : new CalcNode(c, string.Empty);
                case CssSimpleBlock { Opener: CssTokenKind.LeftParen } b:
                    return Sum([.. b.Value], variables, depth + 1);
                case CssFunction f when Names.Contains(f.Name):
                    return Function(f, variables, depth + 1);
                default:
                    return null;
            }
        }

        // Returns the operator at the cursor and whether white space surrounds it.
        char Peek(out bool spaced)
        {
            int j = i;
            while (j < t.Count && IsSpace(t[j]))
            {
                j++;
            }

            spaced = j > i && j + 1 < t.Count && IsSpace(t[j + 1]);
            return j < t.Count && t[j] is CssToken { Kind: CssTokenKind.Delim } d ? d.Value[0] : '\0';
        }

        void Advance()
        {
            while (IsSpace(t[i]))
            {
                i++;
            }

            i++;
        }

        CalcNode? Product()
        {
            CalcNode? left = Value();
            while (left is not null && Peek(out _) is '*' or '/')
            {
                char op = Peek(out _);
                Advance();
                CalcNode? right = Value();
                left = right is null ? null : new CalcNode(op.ToString(), [left, right]);
            }

            return left;
        }

        CalcNode? sum = Product();
        while (sum is not null && Peek(out bool spaced) is '+' or '-')
        {
            char op = Peek(out _);
            if (!spaced)
            {
                return null;
            }

            Advance();
            CalcNode? right = Product();
            sum = right is null ? null : new CalcNode("+", [sum, op == '-' ? new CalcNode("neg", [right]) : right]);
        }

        while (i < t.Count && IsSpace(t[i]))
        {
            i++;
        }

        return i == t.Count ? sum : null;
    }
}
