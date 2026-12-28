using System.Collections.Immutable;
using Kweb.Layout;
using Kweb.Layout.Boxes;
using Kweb.Style;

namespace Kweb.Paint;

/// <summary>Reads computed values.</summary>
internal static class Values
{
    public static Rgba Color(CssValue? value, ComputedStyle style)
    {
        CssColor color = value is CssColorValue c ? c.Color : style.Color;
        (byte r, byte g, byte b, byte a) = color.ToRgba32();
        return new Rgba(r, g, b, a);
    }

    public static Rgba Color(ComputedStyle style, string property) => Color(style.GetValue(property), style);

    /// <summary>A length or percentage in CSS px.</summary>
    public static double Length(CssValue? value, double basis) =>
        CssSize.From(value).Resolve(LayoutUnit.FromDouble(basis)) is { } unit ? unit.ToDouble() : 0;

    public static ImmutableArray<CssValue> Layers(CssValue? value) => value switch
    {
        null => [],
        CssList { Separator: CssSeparator.Comma } list => list.Items,
        _ => [value],
    };

    public static ImmutableArray<CssValue> Parts(CssValue value) => value is CssList { Separator: CssSeparator.Space } list ? list.Items : [value];

    // CSS keywords are ASCII case-insensitive and compared in lower case (css-values-4).
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Globalization", "CA1308", Justification = "CSS keywords are lower case.")]
    public static string Word(CssValue value) => value.Text.ToLowerInvariant();
}
