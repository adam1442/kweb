using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Globalization;
using Kweb.Syntax.Css;

namespace Kweb.Style;

/// <summary>Parses <c>&lt;color&gt;</c> (css-color-4 and css-color-5 <c>color-mix()</c> / relative colours).</summary>
internal static class ColorParser
{
    private const string NamedTable =
        "aliceblue:f0f8ff antiquewhite:faebd7 aqua:00ffff aquamarine:7fffd4 azure:f0ffff beige:f5f5dc bisque:ffe4c4 black:000000 blanchedalmond:ffebcd blue:0000ff blueviolet:8a2be2 brown:a52a2a burlywood:deb887 cadetblue:5f9ea0 chartreuse:7fff00 chocolate:d2691e coral:ff7f50 cornflowerblue:6495ed cornsilk:fff8dc crimson:dc143c cyan:00ffff darkblue:00008b darkcyan:008b8b darkgoldenrod:b8860b darkgray:a9a9a9 darkgreen:006400 darkgrey:a9a9a9 darkkhaki:bdb76b darkmagenta:8b008b darkolivegreen:556b2f darkorange:ff8c00 darkorchid:9932cc darkred:8b0000 darksalmon:e9967a darkseagreen:8fbc8f darkslateblue:483d8b darkslategray:2f4f4f darkslategrey:2f4f4f darkturquoise:00ced1 darkviolet:9400d3 deeppink:ff1493 deepskyblue:00bfff dimgray:696969 dimgrey:696969 dodgerblue:1e90ff firebrick:b22222 floralwhite:fffaf0 forestgreen:228b22 fuchsia:ff00ff gainsboro:dcdcdc ghostwhite:f8f8ff gold:ffd700 goldenrod:daa520 gray:808080 green:008000 greenyellow:adff2f grey:808080 honeydew:f0fff0 hotpink:ff69b4 indianred:cd5c5c indigo:4b0082 ivory:fffff0 khaki:f0e68c lavender:e6e6fa lavenderblush:fff0f5 lawngreen:7cfc00 lemonchiffon:fffacd lightblue:add8e6 lightcoral:f08080 lightcyan:e0ffff lightgoldenrodyellow:fafad2 lightgray:d3d3d3 lightgreen:90ee90 lightgrey:d3d3d3 lightpink:ffb6c1 lightsalmon:ffa07a lightseagreen:20b2aa lightskyblue:87cefa lightslategray:778899 lightslategrey:778899 lightsteelblue:b0c4de lightyellow:ffffe0 lime:00ff00 limegreen:32cd32 linen:faf0e6 magenta:ff00ff maroon:800000 mediumaquamarine:66cdaa mediumblue:0000cd mediumorchid:ba55d3 mediumpurple:9370db mediumseagreen:3cb371 mediumslateblue:7b68ee mediumspringgreen:00fa9a mediumturquoise:48d1cc mediumvioletred:c71585 midnightblue:191970 mintcream:f5fffa mistyrose:ffe4e1 moccasin:ffe4b5 navajowhite:ffdead navy:000080 oldlace:fdf5e6 olive:808000 olivedrab:6b8e23 orange:ffa500 orangered:ff4500 orchid:da70d6 palegoldenrod:eee8aa palegreen:98fb98 paleturquoise:afeeee palevioletred:db7093 papayawhip:ffefd5 peachpuff:ffdab9 peru:cd853f pink:ffc0cb plum:dda0dd powderblue:b0e0e6 purple:800080 rebeccapurple:663399 red:ff0000 rosybrown:bc8f8f royalblue:4169e1 saddlebrown:8b4513 salmon:fa8072 sandybrown:f4a460 seagreen:2e8b57 seashell:fff5ee sienna:a0522d silver:c0c0c0 skyblue:87ceeb slateblue:6a5acd slategray:708090 slategrey:708090 snow:fffafa springgreen:00ff7f steelblue:4682b4 tan:d2b48c teal:008080 thistle:d8bfd8 tomato:ff6347 turquoise:40e0d0 violet:ee82ee wheat:f5deb3 white:ffffff whitesmoke:f5f5f5 yellow:ffff00 yellowgreen:9acd32";

    // Chromium light-scheme defaults; not verified against the pinned Chromium (ADR-0024).
    private const string SystemTable =
        "accentcolor:0075ff accentcolortext:ffffff activetext:ff0000 buttonborder:767676 buttonface:efefef buttontext:000000 canvas:ffffff canvastext:000000 field:ffffff fieldtext:000000 graytext:808080 highlight:3390ff highlighttext:ffffff linktext:0000ee mark:ffff00 marktext:000000 selecteditem:1967d2 selecteditemtext:ffffff visitedtext:551a8b";

    private static readonly FrozenDictionary<string, CssColor> Named = Table(NamedTable);
    private static readonly FrozenDictionary<string, CssColor> System = Table(SystemTable);

    public static bool IsNamed(string lower) => Named.ContainsKey(lower);

    public static bool IsSystem(string lower) => System.ContainsKey(lower);

    private static FrozenDictionary<string, CssColor> Table(string text) => text.Split(' ').Select(e => e.Split(':')).ToFrozenDictionary(
        e => e[0], e => Hex(e[1])!.Value, StringComparer.Ordinal);

    private static CssColor? Hex(string h)
    {
        if (h.Length is not (3 or 4 or 6 or 8) || !h.All(char.IsAsciiHexDigit))
        {
            return null;
        }

        if (h.Length < 6)
        {
            h = string.Concat(h.Select(c => new string(c, 2)));
        }

        int V(int i) => int.Parse(h.AsSpan(i, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return CssColor.FromRgb(V(0), V(2), V(4), h.Length == 8 ? V(6) / 255.0 : 1);
    }

    /// <summary>Parses a colour. <c>currentcolor</c> resolves to <paramref name="current"/>; without it the parse of a
    /// function depending on it fails, so callers keep the specified value.</summary>
    public static CssColor? Parse(CssComponentValue v, LengthContext? context = null, CssColor? current = null)
    {
        switch (v)
        {
            case CssToken { Kind: CssTokenKind.Ident } id:
                string name = id.Value.ToLowerInvariant();
                return name == "transparent" ? CssColor.Transparent
                    : name == "currentcolor" ? current
                    : Named.TryGetValue(name, out CssColor c) || System.TryGetValue(name, out c) ? c : null;
            case CssToken { Kind: CssTokenKind.Hash } hash:
                return Hex(hash.Value);
            case CssFunction f:
                string fn = f.Name.ToLowerInvariant();
                return fn switch
                {
                    "rgb" or "rgba" => Function(f, "rgb", context, current),
                    "hsl" or "hsla" => Function(f, "hsl", context, current),
                    "hwb" or "lab" or "lch" or "oklab" or "oklch" or "color" => Function(f, fn, context, current),
                    "color-mix" => Mix(f, context, current),
                    "light-dark" => Split(f.Value) is { Count: 2 } two && two[0].Count == 1 ? Parse(two[0][0], context, current) : null,
                    _ => null,
                };
            default:
                return null;
        }
    }

    private static List<List<CssComponentValue>> Split(ImmutableArray<CssComponentValue> values)
    {
        var result = new List<List<CssComponentValue>> { new() };
        foreach (CssComponentValue x in values)
        {
            if (x is CssToken { Kind: CssTokenKind.Comma })
            {
                result.Add([]);
            }
            else if (x is not CssToken { Kind: CssTokenKind.Whitespace })
            {
                result[^1].Add(x);
            }
        }

        return result;
    }

    private static bool IsIdent(CssComponentValue x, string name) => x is CssToken { Kind: CssTokenKind.Ident } t && t.Value.Equals(name, StringComparison.OrdinalIgnoreCase);

    private static CssColor? Function(CssFunction f, string fn, LengthContext? context, CssColor? current)
    {
        List<CssComponentValue> a = [.. f.Value.Where(x => x is not CssToken { Kind: CssTokenKind.Whitespace })];
        bool legacy = a.Any(x => x is CssToken { Kind: CssTokenKind.Comma });
        CssColor? origin = null;
        if (a.Count > 1 && IsIdent(a[0], "from"))
        {
            if (legacy || Parse(a[1], context, current) is not { } o)
            {
                return null;
            }

            origin = o;
            a.RemoveRange(0, 2);
        }

        CssColorSpace space = fn switch
        {
            "lab" => CssColorSpace.Lab,
            "lch" => CssColorSpace.Lch,
            "oklab" => CssColorSpace.Oklab,
            "oklch" => CssColorSpace.Oklch,
            "hsl" => CssColorSpace.Hsl,
            "hwb" => CssColorSpace.Hwb,
            "rgb" => CssColorSpace.Legacy,
            _ => CssColorSpace.Srgb,
        };
        if (fn == "color")
        {
            if (a.Count == 0 || a[0] is not CssToken { Kind: CssTokenKind.Ident } s)
            {
                return null;
            }

            string sn = s.Value.ToLowerInvariant();
            sn = sn == "xyz" ? "xyz-d65" : sn;
            CssColorSpace? found = Enumerable.Range((int)CssColorSpace.Srgb, CssColorSpace.XyzD65 - CssColorSpace.Srgb + 1)
                .Select(i => (CssColorSpace?)i).FirstOrDefault(x => CssColor.SpaceName(x!.Value) == sn);
            if (found is null)
            {
                return null;
            }

            space = found.Value;
            a.RemoveAt(0);
        }

        CssComponentValue? alphaToken = null;
        if (legacy)
        {
            // value, value, value [, alpha]
            if (fn is not ("rgb" or "hsl") || a.Count is not (5 or 7) || a.Where((x, i) => i % 2 == 1).Any(x => x is not CssToken { Kind: CssTokenKind.Comma }))
            {
                return null;
            }

            a = [.. a.Where((_, i) => i % 2 == 0)];
            CssTokenKind[] kinds = [.. a.Take(3).Select(x => x is CssToken t ? t.Kind : CssTokenKind.Ident)];
            bool ok = fn == "rgb" ? kinds.Distinct().Count() == 1 || a.Any(x => x is CssFunction)
                : kinds[1] is CssTokenKind.Percentage && kinds[2] is CssTokenKind.Percentage;
            if (!ok || a.Any(x => IsIdent(x, "none")))
            {
                return null;
            }

            if (a.Count == 4)
            {
                alphaToken = a[3];
                a.RemoveAt(3);
            }
        }
        else
        {
            int slash = a.FindIndex(x => x is CssToken { Kind: CssTokenKind.Delim, Value: "/" });
            if (slash >= 0)
            {
                if (slash != a.Count - 2)
                {
                    return null;
                }

                alphaToken = a[^1];
                a.RemoveRange(slash, 2);
            }
        }

        if (a.Count != 3)
        {
            return null;
        }

        Dictionary<string, double>? vars = null;
        double originAlpha = 1;
        if (origin is { } from)
        {
            CssColor c = from.ConvertTo(space);
            double k = space == CssColorSpace.Legacy ? 255 : 1;
            originAlpha = c.Alpha;
            string[] keys = fn switch
            {
                "rgb" => ["r", "g", "b"],
                "hsl" => ["h", "s", "l"],
                "hwb" => ["h", "w", "b"],
                "lab" or "oklab" => ["l", "a", "b"],
                "lch" or "oklch" => ["l", "c", "h"],
                _ => space is CssColorSpace.XyzD50 or CssColorSpace.XyzD65 ? ["x", "y", "z"] : ["r", "g", "b"],
            };
            static double Z(double d) => double.IsNaN(d) ? 0 : d;
            vars = new(StringComparer.Ordinal) { [keys[0]] = Z(c.C1 * k), [keys[1]] = Z(c.C2 * k), [keys[2]] = Z(c.C3 * k), ["alpha"] = Z(c.Alpha) };
        }

        // Reference value of 100% per channel (css-color-4 §4-9); NaN marks a hue.
        double[] percent = space switch
        {
            CssColorSpace.Legacy => [255, 255, 255],
            CssColorSpace.Hsl or CssColorSpace.Hwb => [double.NaN, 100, 100],
            CssColorSpace.Lab => [100, 125, 125],
            CssColorSpace.Lch => [100, 150, double.NaN],
            CssColorSpace.Oklab => [1, 0.4, 0.4],
            CssColorSpace.Oklch => [1, 0.4, double.NaN],
            _ => [1, 1, 1],
        };
        var channel = new double[3];
        for (int i = 0; i < 3; i++)
        {
            if (Channel(a[i], percent[i], vars, context) is not { } value)
            {
                return null;
            }

            channel[i] = value;
        }

        double alpha = originAlpha;
        if (alphaToken is not null)
        {
            if (Channel(alphaToken, 1, vars, context) is not { } al)
            {
                return null;
            }

            alpha = double.IsNaN(al) ? al : Math.Clamp(al, 0, 1);
        }

        if (space == CssColorSpace.Legacy && origin is null && (double.IsNaN(alpha) || channel.Any(double.IsNaN)))
        {
            // Chromium keeps missing components of modern rgb() as color(srgb ...).
            return new CssColor(CssColorSpace.Srgb, channel[0] / 255, channel[1] / 255, channel[2] / 255, alpha);
        }

        if (space == CssColorSpace.Legacy)
        {
            var rgb = new CssColor(CssColorSpace.Legacy, Math.Clamp(channel[0] / 255, 0, 1), Math.Clamp(channel[1] / 255, 0, 1), Math.Clamp(channel[2] / 255, 0, 1), alpha);

            // Relative rgb() results are serialized as color(srgb ...).
            return origin is null ? rgb : new CssColor(CssColorSpace.Srgb, channel[0] / 255, channel[1] / 255, channel[2] / 255, alpha);
        }

        if (space is CssColorSpace.Hsl or CssColorSpace.Hwb)
        {
            var hc = new CssColor(space, channel[0], Math.Max(channel[1], 0), space == CssColorSpace.Hwb ? Math.Max(channel[2], 0) : channel[2], alpha);
            CssColor srgb = hc.ConvertTo(CssColorSpace.Srgb);
            return srgb with { Space = origin is null ? CssColorSpace.Legacy : CssColorSpace.Srgb };
        }

        if (space is CssColorSpace.Lab or CssColorSpace.Lch or CssColorSpace.Oklab or CssColorSpace.Oklch)
        {
            channel[0] = double.IsNaN(channel[0]) ? channel[0] : Math.Clamp(channel[0], 0, space is CssColorSpace.Lab or CssColorSpace.Lch ? 100 : 1);
            if (space is CssColorSpace.Lch or CssColorSpace.Oklch)
            {
                channel[1] = double.IsNaN(channel[1]) ? channel[1] : Math.Max(channel[1], 0);
                channel[2] = double.IsNaN(channel[2]) ? channel[2] : ((channel[2] % 360) + 360) % 360;
            }
        }

        return new CssColor(space, channel[0], channel[1], channel[2], alpha);
    }

    private static double? Channel(CssComponentValue v, double percent, Dictionary<string, double>? vars, LengthContext? context)
    {
        switch (v)
        {
            case CssToken { Kind: CssTokenKind.Number } n:
                return n.Number;
            case CssToken { Kind: CssTokenKind.Percentage } p when !double.IsNaN(percent):
                return p.Number / 100 * percent;
            case CssToken { Kind: CssTokenKind.Dimension } d when double.IsNaN(percent):
                return CalcNode.UnitType(d.Value.ToLowerInvariant()) == CssCalcType.Angle ? new CalcNode(d.Number, d.Value.ToLowerInvariant()).Simplify(null).Value : null;
            case CssToken { Kind: CssTokenKind.Ident } id:
                string k = id.Value.ToLowerInvariant();
                return k == "none" ? double.NaN : vars is not null && vars.TryGetValue(k, out double x) ? x : null;
            case CssFunction when MathParser.Parse(v, vars) is { } tree:
                CalcNode s = tree.Simplify(context);
                if (!s.IsLeaf)
                {
                    return null;
                }

                double r = s.Unit == "%" ? s.Value / 100 * percent : s.Value;
                return double.IsNaN(r) ? 0 : r;
            default:
                return null;
        }
    }

    private static CssColor? Mix(CssFunction f, LengthContext? context, CssColor? current)
    {
        List<List<CssComponentValue>> parts = Split(f.Value);
        if (parts.Count != 3 || parts[0].Count < 2 || !IsIdent(parts[0][0], "in") || parts[0][1] is not CssToken { Kind: CssTokenKind.Ident } st)
        {
            return null;
        }

        CssColorSpace? space = st.Value.ToLowerInvariant() switch
        {
            "srgb" => CssColorSpace.Srgb,
            "srgb-linear" => CssColorSpace.SrgbLinear,
            "display-p3" => CssColorSpace.DisplayP3,
            "a98-rgb" => CssColorSpace.A98Rgb,
            "prophoto-rgb" => CssColorSpace.ProPhotoRgb,
            "rec2020" => CssColorSpace.Rec2020,
            "xyz" or "xyz-d65" => CssColorSpace.XyzD65,
            "xyz-d50" => CssColorSpace.XyzD50,
            "lab" => CssColorSpace.Lab,
            "lch" => CssColorSpace.Lch,
            "oklab" => CssColorSpace.Oklab,
            "oklch" => CssColorSpace.Oklch,
            "hsl" => CssColorSpace.Hsl,
            "hwb" => CssColorSpace.Hwb,
            _ => null,
        };
        if (space is not { } sp)
        {
            return null;
        }

        int hueIndex = sp switch { CssColorSpace.Lch or CssColorSpace.Oklch => 2, CssColorSpace.Hsl or CssColorSpace.Hwb => 0, _ => -1 };
        string method = "shorter";
        if (parts[0].Count > 2)
        {
            if (hueIndex < 0 || parts[0].Count != 4 || !IsIdent(parts[0][3], "hue") || parts[0][2] is not CssToken mt
                || mt.Value.ToLowerInvariant() is not ("shorter" or "longer" or "increasing" or "decreasing"))
            {
                return null;
            }

            method = mt.Value.ToLowerInvariant();
        }

        var colors = new CssColor[2];
        var weights = new double?[2];
        for (int i = 0; i < 2; i++)
        {
            CssColor? color = null;
            foreach (CssComponentValue x in parts[i + 1])
            {
                if (x is CssToken { Kind: CssTokenKind.Percentage } p && weights[i] is null && p.Number is >= 0 and <= 100)
                {
                    weights[i] = p.Number / 100;
                }
                else if (color is null && Parse(x, context, current) is { } c)
                {
                    color = c;
                }
                else
                {
                    return null;
                }
            }

            if (color is not { } col)
            {
                return null;
            }

            colors[i] = col.ConvertTo(sp);
        }

        double p1 = weights[0] ?? (weights[1] is { } w2 ? 1 - w2 : 0.5);
        double p2 = weights[1] ?? (1 - p1);
        double sum = p1 + p2;
        if (sum <= 0)
        {
            return null;
        }

        double multiplier = Math.Min(sum, 1);
        (p1, p2) = (p1 / sum, p2 / sum);
        double a1 = double.IsNaN(colors[0].Alpha) ? 1 : colors[0].Alpha, a2 = double.IsNaN(colors[1].Alpha) ? 1 : colors[1].Alpha;
        double alpha = (a1 * p1) + (a2 * p2);
        double[] x1 = [colors[0].C1, colors[0].C2, colors[0].C3], x2 = [colors[1].C1, colors[1].C2, colors[1].C3];
        var r = new double[3];
        for (int i = 0; i < 3; i++)
        {
            double u = double.IsNaN(x1[i]) ? x2[i] : x1[i], v = double.IsNaN(x2[i]) ? u : x2[i];
            if (i == hueIndex)
            {
                if (double.IsNaN(u))
                {
                    r[i] = 0;
                    continue;
                }

                double d = v - u;
                u += method switch
                {
                    "shorter" => d > 180 ? 360 : d < -180 ? -360 : 0,
                    "longer" => d is > 0 and < 180 ? 360 : d is > -180 and <= 0 ? -360 : 0,
                    "increasing" => d < 0 ? -360 : 0,
                    _ => d > 0 ? 360 : 0,
                };
                r[i] = ((((u * p1) + (v * p2)) % 360) + 360) % 360;
            }
            else
            {
                r[i] = alpha == 0 ? 0 : ((u * a1 * p1) + (v * a2 * p2)) / alpha;
            }
        }

        var mixed = new CssColor(sp, r[0], r[1], r[2], alpha * multiplier);
        return sp is CssColorSpace.Hsl or CssColorSpace.Hwb ? mixed.ConvertTo(CssColorSpace.Srgb) : mixed;
    }
}
