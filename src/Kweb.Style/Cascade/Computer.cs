using System.Collections.Immutable;
using Kweb.Syntax.Css;

namespace Kweb.Style;

/// <summary>Specified value to computed value.</summary>
internal static class Computer
{
    private static readonly Dictionary<string, double> FontSizes = new(StringComparer.Ordinal)
    {
        // Blink's table for the default medium size of 16px.
        ["xx-small"] = 9, ["x-small"] = 10, ["small"] = 13, ["medium"] = 16, ["large"] = 18, ["x-large"] = 24, ["xx-large"] = 32, ["xxx-large"] = 48,
    };

    public static bool IsWidthProperty(string name) => name is "outline-width" or "column-rule-width" || (name.StartsWith("border-", StringComparison.Ordinal) && name.EndsWith("-width", StringComparison.Ordinal));

    private static bool NonNegative(string name) => name is "width" or "height" or "flex-basis" or "row-gap" or "column-gap" or "column-width" or "perspective" or "line-height" or "font-size"
        || name.StartsWith("padding-", StringComparison.Ordinal) || name.StartsWith("min-", StringComparison.Ordinal) || name.StartsWith("max-", StringComparison.Ordinal)
        || name.EndsWith("-radius", StringComparison.Ordinal) || name.EndsWith("-duration", StringComparison.Ordinal) || IsWidthProperty(name);

    public static CssValue FontSize(CssValue v, double parent, LengthContext context)
    {
        // Font-relative units in font-size refer to the parent's font.
        LengthContext c = context with { FontSize = parent };
        double px = v switch
        {
            CssKeyword k when FontSizes.TryGetValue(k.Name, out double s) => s,
            CssKeyword { Name: "smaller" } => parent / 1.2,
            CssKeyword { Name: "larger" } => parent * 1.2,
            CssPercentage p => parent * p.Value / 100,
            CssLength l when c.TryToPixels(l.Value, l.Unit, out double r) => r,
            CssCalc calc => Resolve(calc.Root.Simplify(c), parent),
            _ => parent,
        };
        return new CssLength(Math.Max(0, px));
    }

    // Replaces percentages with a known basis.
    private static double Resolve(CalcNode n, double basis)
    {
        CalcNode Replace(CalcNode x) => x.IsLeaf
            ? x.Unit == "%" ? new CalcNode(x.Value / 100 * basis, "px") : x
            : new CalcNode(x.Op, [.. x.Children.Select(Replace)], x.Unit);
        CalcNode s = Replace(n).Simplify(null);
        return s.IsLeaf && double.IsFinite(s.Value) ? s.Value : 0;
    }

    public static CssValue FontWeight(CssValue v, double parent) => v switch
    {
        CssKeyword { Name: "normal" } => new CssNumber(400),
        CssKeyword { Name: "bold" } => new CssNumber(700),
        CssKeyword { Name: "bolder" } => new CssNumber(parent < 350 ? 400 : parent < 550 ? 700 : Math.Max(parent, 900)),
        CssKeyword { Name: "lighter" } => new CssNumber(parent < 100 ? parent : parent < 550 ? 100 : parent < 750 ? 400 : 700),
        CssCalc { Root: var r } when r.Simplify(null) is { IsLeaf: true } s => new CssNumber(Math.Clamp(s.Value, 1, 1000)),
        _ => v,
    };

    public static CssValue Compute(PropertyDefinition property, CssValue v, LengthContext context, CssColor currentColor)
    {
        string name = property.Name;
        CssValue result = Walk(v, context, currentColor, NonNegative(name), property.Syntax!.Contains("<integer", StringComparison.Ordinal));
        if (IsWidthProperty(name))
        {
            double? w = result switch
            {
                CssKeyword { Name: "hairline" } => 1,
                CssKeyword { Name: "thin" } => 1,
                CssKeyword { Name: "medium" } => 3,
                CssKeyword { Name: "thick" } => 5,
                CssLength l => l.Value,
                _ => null,
            };
            // Blink snaps border widths to whole pixels: (0,1) becomes 1, larger values are floored.
            return w is { } px ? new CssLength(px <= 0 ? 0 : px < 1 ? 1 : Math.Floor(px)) : result;
        }

        switch (name)
        {
            // The computed value of the counter properties always carries the integer (CSS Lists 3, section 4).
            case "counter-reset" or "counter-increment" or "counter-set" when result is not CssKeyword:
                return WithCounterDefaults(result, name == "counter-increment" ? 1 : 0);
            case "box-shadow" when result is CssShadow or CssList:
                static CssValue Spread(CssValue x) => x is CssShadow { Spread: null } s ? new CssShadow(s.Color, s.X, s.Y, s.Blur, new CssLength(0), s.Inset) : x;
                return result is CssList shadows ? new CssList([.. shadows.Items.Select(Spread)], CssSeparator.Comma) : Spread(result);
            case "line-height" when result is CssPercentage p:
                return new CssLength(context.FontSize * p.Value / 100);
            case "line-height" when result is CssCalc c && c.Root.Type() != CssCalcType.Number:
                return new CssLength(Math.Max(0, Resolve(c.Root, context.FontSize)));
            case "opacity":
                double? o = result switch { CssNumber n => n.Value, CssPercentage pc => pc.Value / 100, _ => null };
                return o is { } x ? new CssNumber(Math.Clamp(x, 0, 1)) : result;
            case "font-stretch" when result is CssKeyword k:
                double? s = k.Name switch
                {
                    "ultra-condensed" => 50, "extra-condensed" => 62.5, "condensed" => 75, "semi-condensed" => 87.5, "normal" => 100,
                    "semi-expanded" => 112.5, "expanded" => 125, "extra-expanded" => 150, "ultra-expanded" => 200, _ => null,
                };
                return s is { } pct ? new CssPercentage(pct) : result;
            case "word-spacing" when result is CssKeyword { Name: "normal" }:
                return new CssLength(0);
            case "border-spacing" when result is CssList { Separator: CssSeparator.Space, Items: [var bx, var by] } && bx.Equals(by):
                return bx;
            case "grid-auto-flow" when result is CssList { Items: [CssKeyword { Name: "row" }, CssKeyword { Name: "dense" } dense] }:
                return dense;
            case "transform-origin" when result is CssKeyword or CssList { Items.Length: 2 }:
                return Position(result);
            case "justify-items" when result is CssKeyword { Name: "legacy" }:
                return new CssKeyword("normal");
            case "align-content" or "align-items" or "align-self" or "justify-content" or "justify-items" or "justify-self":
                // Chromium serialises the flex-relative position keywords as flow-start and flow-end.
                return FlowPosition(result);
            case "background-position" or "object-position":
                return result is CssList { Separator: CssSeparator.Comma } layers
                    ? new CssList([.. layers.Items.Select(Position)], CssSeparator.Comma)
                    : Position(result);
            default:
                return result;
        }
    }

    private static CssValue FlowPosition(CssValue value) => value switch
    {
        CssKeyword { Name: "flex-start" } => new CssKeyword("flow-start"),
        CssKeyword { Name: "flex-end" } => new CssKeyword("flow-end"),
        CssList list => new CssList([.. list.Items.Select(FlowPosition)], list.Separator),
        _ => value,
    };

    private static CssValue WithCounterDefaults(CssValue value, long defaultValue)
    {
        static IEnumerable<CssValue> Flatten(CssValue v) => v is CssList list ? list.Items.SelectMany(Flatten) : [v];
        var items = ImmutableArray.CreateBuilder<CssValue>();
        CssValue[] flat = [.. Flatten(value)];
        if (flat is [{ Text: "none" }])
        {
            return value;
        }

        for (int i = 0; i < flat.Length; i++)
        {
            items.Add(flat[i]);
            if (flat[i] is not CssIdent)
            {
                continue;
            }

            if (i + 1 < flat.Length && flat[i + 1] is not CssIdent)
            {
                items.Add(flat[++i]);
            }
            else
            {
                items.Add(new CssInteger(defaultValue));
            }
        }

        return new CssList(items.ToImmutable(), CssSeparator.Space);
    }

    private static CssValue Position(CssValue v)
    {
        ImmutableArray<CssValue> p = v is CssList { Separator: CssSeparator.Space } l ? l.Items : [v];
        static string? Word(CssValue x) => (x as CssKeyword)?.Name;
        static CssValue Percent(CssValue x) => Word(x) switch
        {
            "left" or "top" => new CssPercentage(0),
            "right" or "bottom" => new CssPercentage(100),
            "center" => new CssPercentage(50),
            _ => x,
        };
        CssValue a, b;
        if (p.Length == 1)
        {
            (a, b) = Word(p[0]) is "top" or "bottom" ? ((CssValue)new CssPercentage(50), Percent(p[0])) : (Percent(p[0]), (CssValue)new CssPercentage(50));
        }
        else if (p.Length == 2)
        {
            bool swapped = Word(p[0]) is "top" or "bottom" || Word(p[1]) is "left" or "right";
            (a, b) = (Percent(p[swapped ? 1 : 0]), Percent(p[swapped ? 0 : 1]));
        }
        else if (p.Length == 4 && p[1] is CssLength first && p[3] is CssLength second)
        {
            // "right 5px bottom 10px" computes to offsets from the start edges: calc(100% - 5px) calc(100% - 10px).
            static CssValue From(CssValue side, CssLength offset) => Word(side) is "right" or "bottom"
                ? new CssCalc(new CalcNode("+", [new CalcNode(100, "%"), new CalcNode(-offset.Value, "px")], "%"))
                : offset;
            (a, b) = (From(p[0], first), From(p[2], second));
            (a, b) = Word(p[0]) is "top" or "bottom" ? (b, a) : (a, b);
        }
        else
        {
            return v;
        }

        return new CssList([a, b], CssSeparator.Space);
    }

    private static CssValue Walk(CssValue v, LengthContext context, CssColor current, bool nonNegative, bool integer)
    {
        CssValue Next(CssValue x) => Walk(x, context, current, nonNegative, integer);
        CssValue? Maybe(CssValue? x) => x is null ? null : Next(x);
        switch (v)
        {
            case CssLength l when context.TryToPixels(l.Value, l.Unit, out double px):
                return new CssLength(px);
            case CssAngle a when a.Unit != "deg":
                return new CssAngle(new CalcNode(a.Value, a.Unit).Simplify(null).Value);
            case CssTime { Unit: "ms" } t:
                return new CssTime(t.Value / 1000);
            case CssColorKeyword { Name: not "currentcolor" } k:
                return new CssColorValue(ColorParser.Parse(Shorthands.Tokens(k.Name)[0]) ?? CssColor.Transparent);
            case CssColorFunction f:
                return ColorParser.Parse(f.Source, context, current) is { } color ? new CssColorValue(color) : f;
            case CssCalc calc:
                CalcNode s = calc.Root.Simplify(context);
                if (!s.IsLeaf)
                {
                    return new CssCalc(s);
                }

                double n = double.IsNaN(s.Value) ? 0 : Math.Clamp(s.Value, -33554400, 33554400);
                n = nonNegative ? Math.Max(0, n) : n;
                return s.Unit switch
                {
                    "px" => new CssLength(n),
                    "%" => new CssPercentage(n),
                    "deg" => new CssAngle(n),
                    "s" => new CssTime(n),
                    "dppx" => new CssResolution(n),
                    "" => integer ? new CssInteger((long)Math.Floor(n + 0.5)) : new CssNumber(n),
                    _ => new CssCalc(s),
                };
            case CssList list:
                return new CssList([.. list.Items.Select(Next)], list.Separator);
            case CssFunctionValue fv:
                return new CssFunctionValue(fv.Name, Maybe(fv.Arguments));
            case CssTrackList tl:
                return new CssTrackList([.. tl.Items.Select(Next)]);
            case CssShadow sh:
                // Blink's computed form always has a colour, blur and (for box shadows) spread.
                return new CssShadow(sh.Color is null or CssColorKeyword { Name: "currentcolor" } ? new CssColorValue(current) : Next(sh.Color), Next(sh.X), Next(sh.Y), Maybe(sh.Blur) ?? new CssLength(0), Maybe(sh.Spread), sh.Inset);
            case CssGradient g:
                return Gradients.Computed(g.Function, Maybe(g.Configuration), [.. g.Stops.Select(x => new CssGradientStop(Maybe(x.Color), [.. x.Positions.Select(Next)]))]);
            default:
                return v;
        }
    }
}
