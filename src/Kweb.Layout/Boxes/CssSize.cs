using Kweb.Style;

namespace Kweb.Layout.Boxes;

internal enum SizeKind
{
    Auto,
    None,
    Length,
    MinContent,
    MaxContent,
    FitContent,
    Stretch,
}

/// <summary>A computed size, margin or padding value, resolved against a percentage basis at layout time.</summary>
internal readonly record struct CssSize(SizeKind Kind, float Px = 0, float Percent = 0, CalcNode? Calc = null)
{
    public static CssSize Auto => new(SizeKind.Auto);

    public static CssSize Zero => new(SizeKind.Length);

    public bool IsAuto => Kind == SizeKind.Auto;

    public bool HasPercent => Percent != 0 || (Calc is not null && ContainsPercent(Calc));

    public bool IsFixed => Kind == SizeKind.Length && !HasPercent;

    /// <summary>The length against a basis; null for keywords and for percentages of an indefinite basis.</summary>
    public LayoutUnit? Resolve(LayoutUnit? basis)
    {
        if (Kind != SizeKind.Length || (basis is null && HasPercent))
        {
            return null;
        }

        float max = basis is { } b ? (float)b.ToDouble() : 0;
        if (Calc is not null)
        {
            return LayoutUnit.FromDouble((float)Evaluate(Calc, max));
        }

        // Blink: LayoutUnit(static_cast<float>(maximum_value * percent / 100.0f)).
        return Percent != 0 ? LayoutUnit.FromDouble(max * Percent / 100.0f) : LayoutUnit.FromDouble(Px);
    }

    /// <summary>Resolution for margins and paddings: unresolvable values are zero.</summary>
    public LayoutUnit ResolveOrZero(LayoutUnit? basis) => Resolve(basis) ?? LayoutUnit.Zero;

    public static CssSize From(CssValue? value) => value switch
    {
        CssLength l => new(SizeKind.Length, (float)l.Value),
        CssPercentage p => new(SizeKind.Length, Percent: (float)p.Value),
        CssNumber n => new(SizeKind.Length, (float)n.Value),
        CssCalc c => new(SizeKind.Length, Calc: c.Root),
        CssKeyword k => Keyword(k.Name),
        CssFunctionValue { Name: "fit-content" } f => FitContent(From(f.Arguments)),
        _ => Auto,
    };

    private static CssSize FitContent(CssSize argument) => argument with { Kind = SizeKind.FitContent };

    private static CssSize Keyword(string name) => name switch
    {
        "none" => new(SizeKind.None),
        "min-content" or "-webkit-min-content" => new(SizeKind.MinContent),
        "max-content" or "-webkit-max-content" => new(SizeKind.MaxContent),
        "fit-content" or "-webkit-fit-content" => new(SizeKind.FitContent, Percent: float.NaN),
        "stretch" or "-webkit-fill-available" => new(SizeKind.Stretch),
        _ => Auto,
    };

    private static bool ContainsPercent(CalcNode node) => node.Unit == "%" && node.Children.IsEmpty || node.Children.Any(ContainsPercent);

    private static double Evaluate(CalcNode n, double basis)
    {
        if (n.Children.IsEmpty)
        {
            return n.Unit == "%" ? basis * n.Value / 100 : n.Value;
        }

        double First() => Evaluate(n.Children[0], basis);
        return n.Op switch
        {
            "+" => n.Children.Sum(c => Evaluate(c, basis)),
            "*" => n.Children.Aggregate(1.0, (a, c) => a * Evaluate(c, basis)),
            "/" => First() / Evaluate(n.Children[1], basis),
            "neg" => -First(),
            "min" => n.Children.Min(c => Evaluate(c, basis)),
            "max" => n.Children.Max(c => Evaluate(c, basis)),
            "clamp" => Math.Max(First(), Math.Min(Evaluate(n.Children[1], basis), Evaluate(n.Children[2], basis))),
            "abs" => Math.Abs(First()),
            _ => First(),
        };
    }
}
