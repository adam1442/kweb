namespace Kweb.Style;

/// <summary>Sizes that relative units resolve against.</summary>
public sealed record LengthContext
{
    /// <summary>Computed font size of the element.</summary>
    public double FontSize { get; init; } = 16;

    /// <summary>Computed font size of the root element.</summary>
    public double RootFontSize { get; init; } = 16;

    /// <summary>Used line height in px.</summary>
    public double LineHeight { get; init; } = 18;

    /// <summary>Used line height of the root.</summary>
    public double RootLineHeight { get; init; } = 18;

    /// <summary>Font metrics source.</summary>
    public IFontMetrics Metrics { get; init; } = FallbackFontMetrics.Instance;

    /// <summary>Viewport width (also the large and dynamic width unless set).</summary>
    public double ViewportWidth { get; init; } = 800;

    /// <summary>Viewport height.</summary>
    public double ViewportHeight { get; init; } = 600;

    /// <summary>Small viewport width.</summary>
    public double? SmallViewportWidth { get; init; }

    /// <summary>Small viewport height.</summary>
    public double? SmallViewportHeight { get; init; }

    /// <summary>Dynamic viewport width.</summary>
    public double? DynamicViewportWidth { get; init; }

    /// <summary>Dynamic viewport height.</summary>
    public double? DynamicViewportHeight { get; init; }

    /// <summary>Query container width; the small viewport is used without one.</summary>
    public double? ContainerWidth { get; init; }

    /// <summary>Query container height.</summary>
    public double? ContainerHeight { get; init; }

    /// <summary>True in vertical writing modes.</summary>
    public bool Vertical { get; init; }

    internal static bool IsLengthUnit(string unit) => new LengthContext().TryToPixels(1, unit, out _);

    internal static bool IsAbsolute(string unit) => unit is "px" or "cm" or "mm" or "q" or "in" or "pt" or "pc";

    /// <summary>Converts a length to CSS pixels.</summary>
    /// <param name="value">The number.</param>
    /// <param name="unit">The lower-case unit.</param>
    /// <param name="pixels">The result.</param>
    /// <returns>False for an unknown unit.</returns>
    public bool TryToPixels(double value, string unit, out double pixels)
    {
        double f = unit switch
        {
            "px" => 1,
            "cm" => 96 / 2.54,
            "mm" => 96 / 25.4,
            "q" => 96 / 101.6,
            "in" => 96,
            "pt" => 96.0 / 72,
            "pc" => 16,
            "em" => FontSize,
            "rem" => RootFontSize,
            "ex" => Metrics.XHeight(FontSize),
            "rex" => Metrics.XHeight(RootFontSize),
            "ch" => Metrics.ZeroAdvance(FontSize),
            "rch" => Metrics.ZeroAdvance(RootFontSize),
            "cap" => Metrics.CapHeight(FontSize),
            "rcap" => Metrics.CapHeight(RootFontSize),
            "ic" => Metrics.IdeographicAdvance(FontSize),
            "ric" => Metrics.IdeographicAdvance(RootFontSize),
            "lh" => LineHeight,
            "rlh" => RootLineHeight,
            _ => double.NaN,
        };
        if (double.IsNaN(f))
        {
            f = Viewport(unit) / 100;
        }

        pixels = value * f;
        return !double.IsNaN(f);
    }

    private double Viewport(string unit)
    {
        double w = ViewportWidth, h = ViewportHeight;
        if (unit.StartsWith("cq", StringComparison.Ordinal))
        {
            w = ContainerWidth ?? SmallViewportWidth ?? w;
            h = ContainerHeight ?? SmallViewportHeight ?? h;
            unit = "v" + unit[2..];
            if (unit == "vv")
            {
                return double.NaN;
            }
        }
        else if (unit.Length > 2 && unit[0] is 's' or 'l' or 'd' && unit[1] == 'v')
        {
            if (unit[0] == 's')
            {
                (w, h) = (SmallViewportWidth ?? w, SmallViewportHeight ?? h);
            }
            else if (unit[0] == 'd')
            {
                (w, h) = (DynamicViewportWidth ?? w, DynamicViewportHeight ?? h);
            }

            unit = unit[1..];
        }

        return unit switch
        {
            "vw" => w,
            "vh" => h,
            "vi" => Vertical ? h : w,
            "vb" => Vertical ? w : h,
            "vmin" => Math.Min(w, h),
            "vmax" => Math.Max(w, h),
            _ => double.NaN,
        };
    }
}

/// <summary>Font metrics needed by <c>ex ch cap ic lh</c>. The text stack supplies real ones.</summary>
public interface IFontMetrics
{
    /// <summary>x-height in px.</summary>
    double XHeight(double fontSize);

    /// <summary>Advance of "0".</summary>
    double ZeroAdvance(double fontSize);

    /// <summary>Cap height.</summary>
    double CapHeight(double fontSize);

    /// <summary>Advance of the CJK water ideograph.</summary>
    double IdeographicAdvance(double fontSize);

    /// <summary>Line height for <c>line-height: normal</c>.</summary>
    double NormalLineHeight(double fontSize);
}

/// <summary>The css-values-4 fallback metrics (0.5em, 0.5em, 1em) with assumed cap and line heights.</summary>
public sealed class FallbackFontMetrics : IFontMetrics
{
    /// <summary>The instance.</summary>
    public static FallbackFontMetrics Instance { get; } = new();

    /// <inheritdoc/>
    public double XHeight(double fontSize) => fontSize * 0.5;

    /// <inheritdoc/>
    public double ZeroAdvance(double fontSize) => fontSize * 0.5;

    /// <inheritdoc/>
    public double CapHeight(double fontSize) => fontSize * 0.7;

    /// <inheritdoc/>
    public double IdeographicAdvance(double fontSize) => fontSize;

    /// <inheritdoc/>
    public double NormalLineHeight(double fontSize) => fontSize * 1.15;
}
