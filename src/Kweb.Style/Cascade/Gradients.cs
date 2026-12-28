using System.Collections.Immutable;

namespace Kweb.Style;

/// <summary>Computed forms of gradients as Blink serialises them.</summary>
internal static class Gradients
{
    public static CssGradient Computed(string function, CssValue? configuration, ImmutableArray<CssGradientStop> stops)
    {
        bool conic = function.EndsWith("conic-gradient", StringComparison.Ordinal);
        CssValue Position(CssValue v) => conic && v is CssLength { Value: 0 } ? new CssAngle(0) : v;

        // A stop with two positions is two stops (css-images-4 §3.4).
        var split = ImmutableArray.CreateBuilder<CssGradientStop>();
        foreach (CssGradientStop stop in stops)
        {
            if (stop.Color is null || stop.Positions.Length < 2)
            {
                split.Add(new CssGradientStop(stop.Color, [.. stop.Positions.Select(Position)]));
                continue;
            }

            foreach (CssValue position in stop.Positions)
            {
                split.Add(new CssGradientStop(stop.Color, [Position(position)]));
            }
        }

        return new CssGradient(function, Configuration(configuration), split.ToImmutable());
    }

    // "to bottom right" is reported horizontal side first; a trailing "at center" is the default and is dropped.
    private static CssValue? Configuration(CssValue? value)
    {
        if (value is not CssList { Separator: CssSeparator.Space } list)
        {
            return value;
        }

        ImmutableArray<CssValue> items = list.Items;
        if (items.Length == 3 && Is(items[0], "to") && (Is(items[1], "top") || Is(items[1], "bottom")))
        {
            items = [items[0], items[2], items[1]];
        }
        else if (items.Length >= 2 && Is(items[^2], "at") && Is(items[^1], "center"))
        {
            items = items.RemoveRange(items.Length - 2, 2);
        }

        return items.Length switch
        {
            0 => null,
            1 => items[0],
            _ => new CssList(items, CssSeparator.Space),
        };
    }

    private static bool Is(CssValue value, string word) => value.Text.Equals(word, StringComparison.OrdinalIgnoreCase);
}
