using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Kweb.Conformance.Compare;

/// <summary>
/// Normalises computed-style strings as required by SPEC section 4: colours become rgb()/rgba(), numbers are rounded
/// to three decimals, white space is collapsed. It never changes case or reorders tokens, so real differences stay visible.
/// </summary>
internal static partial class StyleNormalizer
{
    public static string Normalize(string value)
    {
        string s = WhiteSpace().Replace(value.Trim(), " ");
        s = HexColor().Replace(s, m => FromHex(m.Groups[1].Value) ?? m.Value);
        s = RgbFunction().Replace(s, m => CanonicalRgb(m.Groups[2].Value) ?? m.Value);
        s = Decimal().Replace(s, m => Round(m.Value));
        return s;
    }

    private static string Round(string number)
    {
        double v = double.Parse(number, NumberStyles.Float, CultureInfo.InvariantCulture);
        double r = Math.Round(v, 3, MidpointRounding.AwayFromZero);
        return r == 0 ? "0" : r.ToString("0.###", CultureInfo.InvariantCulture);
    }

    private static string? FromHex(string hex)
    {
        int[] c;
        switch (hex.Length)
        {
            case 3:
            case 4:
                c = [.. hex.Select(ch => Convert.ToInt32(new string(ch, 2), 16))];
                break;
            case 6:
            case 8:
                c = [.. Enumerable.Range(0, hex.Length / 2).Select(i => Convert.ToInt32(hex.Substring(i * 2, 2), 16))];
                break;
            default:
                return null;
        }

        double a = c.Length == 4 ? c[3] / 255.0 : 1.0;
        return Format(c[0], c[1], c[2], a);
    }

    private static string? CanonicalRgb(string args)
    {
        string[] parts = args.Split([',', ' ', '/'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length is not (3 or 4))
        {
            return null;
        }

        double[] v = new double[4];
        v[3] = 1.0;
        for (int i = 0; i < parts.Length; i++)
        {
            string p = parts[i];
            bool pct = p[^1] == '%';
            if (!double.TryParse(pct ? p[..^1] : p, NumberStyles.Float, CultureInfo.InvariantCulture, out double n))
            {
                return null;
            }

            v[i] = i == 3 ? (pct ? n / 100.0 : n) : (pct ? n * 2.55 : n);
        }

        return Format(v[0], v[1], v[2], v[3]);
    }

    private static string Format(double r, double g, double b, double a)
    {
        string Channel(double x) => Math.Round(x, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture);
        var sb = new StringBuilder();
        if (Math.Abs(a - 1.0) < 0.0005)
        {
            sb.Append(CultureInfo.InvariantCulture, $"rgb({Channel(r)}, {Channel(g)}, {Channel(b)})");
        }
        else
        {
            sb.Append(CultureInfo.InvariantCulture, $"rgba({Channel(r)}, {Channel(g)}, {Channel(b)}, {Round(a.ToString("R", CultureInfo.InvariantCulture))})");
        }

        return sb.ToString();
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhiteSpace();

    [GeneratedRegex(@"#([0-9a-fA-F]{3,8})\b")]
    private static partial Regex HexColor();

    [GeneratedRegex(@"\b(rgba?)\(([^)]*)\)", RegexOptions.IgnoreCase)]
    private static partial Regex RgbFunction();

    [GeneratedRegex(@"-?\d*\.\d+")]
    private static partial Regex Decimal();
}
