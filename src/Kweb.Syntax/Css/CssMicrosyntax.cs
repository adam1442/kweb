using System.Collections.Immutable;
using System.Globalization;
using System.Text;

namespace Kweb.Syntax.Css;

/// <summary>The <c>An+B</c> value: matches positions <c>A*n+B</c> for n &gt;= 0.</summary>
public readonly record struct CssAnPlusB(int A, int B)
{
    /// <summary>Serializes per CSS Syntax §9.1 ("Serializing &lt;an+b&gt;").</summary>
    public override string ToString()
    {
        if (A == 0)
        {
            return B.ToString(CultureInfo.InvariantCulture);
        }

        var sb = new StringBuilder();
        if (A == 1)
        {
            sb.Append('n');
        }
        else if (A == -1)
        {
            sb.Append("-n");
        }
        else
        {
            sb.Append(A.ToString(CultureInfo.InvariantCulture)).Append('n');
        }

        if (B > 0)
        {
            sb.Append('+').Append(B.ToString(CultureInfo.InvariantCulture));
        }
        else if (B < 0)
        {
            sb.Append(B.ToString(CultureInfo.InvariantCulture));
        }

        return sb.ToString();
    }
}

/// <summary>A validated <c>&lt;urange&gt;</c>.</summary>
public readonly record struct CssUnicodeRange(int Start, int End)
{
    public override string ToString() => Start == End
        ? string.Create(CultureInfo.InvariantCulture, $"U+{Start:X}")
        : string.Create(CultureInfo.InvariantCulture, $"U+{Start:X}-{End:X}");
}

/// <summary>Parsers for the CSS micro-syntaxes that are shared between selectors, at-rules and descriptors.</summary>
public static class CssMicrosyntax
{
    private const int MaxCodePoint = 0x10FFFF;

    public static bool TryParseAnPlusB(string text, out CssAnPlusB result) =>
        TryParseAnPlusB(CssSyntaxParser.ParseComponentValueList(text).AsSpan(), out result);

    /// <summary>Parses <c>&lt;an+b&gt;</c> (CSS Syntax §6) from component values, ignoring surrounding whitespace.</summary>
    public static bool TryParseAnPlusB(ReadOnlySpan<CssComponentValue> values, out CssAnPlusB result)
    {
        result = default;
        int i = 0;
        int n = values.Length;
        while (i < n && IsWs(values[i]))
        {
            i++;
        }

        while (n > i && IsWs(values[n - 1]))
        {
            n--;
        }

        if (i >= n || values[i] is not CssToken t)
        {
            return false;
        }

        int a;
        switch (t.Kind)
        {
            case CssTokenKind.Number:
                if (!t.IsInteger || i + 1 != n)
                {
                    return false;
                }

                result = new CssAnPlusB(0, Clamp(t.Number));
                return true;
            case CssTokenKind.Dimension:
                {
                    if (!t.IsInteger)
                    {
                        return false;
                    }

                    a = Clamp(t.Number);
                    string unit = CssAscii.Lower(t.Value);
                    return AfterN(unit, a, values, i + 1, n, ref result, allowBare: true);
                }

            case CssTokenKind.Ident:
                {
                    string v = CssAscii.Lower(t.Value);
                    if (v == "odd" || v == "even")
                    {
                        if (i + 1 != n)
                        {
                            return false;
                        }

                        result = new CssAnPlusB(2, v == "odd" ? 1 : 0);
                        return true;
                    }

                    if (v[0] == '-')
                    {
                        return AfterN(v[1..], -1, values, i + 1, n, ref result, allowBare: true);
                    }

                    return AfterN(v, 1, values, i + 1, n, ref result, allowBare: true);
                }

            case CssTokenKind.Delim when t.IsDelim('+'):
                {
                    if (i + 1 >= n || values[i + 1] is not CssToken { Kind: CssTokenKind.Ident } id || id.Span.Start != t.Span.End)
                    {
                        return false;
                    }

                    return AfterN(CssAscii.Lower(id.Value), 1, values, i + 2, n, ref result, allowBare: true);
                }

            default:
                return false;
        }
    }

    /// <summary>Parses a single <c>&lt;urange&gt;</c> (a unicode-range token) and validates it.</summary>
    public static bool TryParseUnicodeRange(ReadOnlySpan<CssComponentValue> values, out CssUnicodeRange range)
    {
        range = default;
        int i = 0;
        int n = values.Length;
        while (i < n && IsWs(values[i]))
        {
            i++;
        }

        while (n > i && IsWs(values[n - 1]))
        {
            n--;
        }

        if (n - i != 1 || values[i] is not CssToken { Kind: CssTokenKind.UnicodeRange } t)
        {
            return false;
        }

        if (t.RangeStart > t.RangeEnd || t.RangeEnd > MaxCodePoint)
        {
            return false;
        }

        range = new CssUnicodeRange(t.RangeStart, t.RangeEnd);
        return true;
    }

    /// <summary>Parses the comma-separated <c>&lt;urange&gt;#</c> value of the <c>unicode-range</c> descriptor.</summary>
    public static bool TryParseUnicodeRangeList(ReadOnlySpan<CssComponentValue> values, out ImmutableArray<CssUnicodeRange> ranges)
    {
        var b = ImmutableArray.CreateBuilder<CssUnicodeRange>();
        int start = 0;
        for (int i = 0; i <= values.Length; i++)
        {
            if (i == values.Length || values[i] is CssToken { Kind: CssTokenKind.Comma })
            {
                if (!TryParseUnicodeRange(values[start..i], out CssUnicodeRange r))
                {
                    ranges = default;
                    return false;
                }

                b.Add(r);
                start = i + 1;
            }
        }

        ranges = b.ToImmutable();
        return true;
    }

    public static bool TryParseUnicodeRangeList(string text, out ImmutableArray<CssUnicodeRange> ranges) =>
        TryParseUnicodeRangeList(CssSyntaxParser.ParseComponentValueList(text).AsSpan(), out ranges);

    private static bool AfterN(string unit, int a, ReadOnlySpan<CssComponentValue> v, int i, int n, ref CssAnPlusB result, bool allowBare)
    {
        _ = allowBare;
        if (unit == "n")
        {
            while (i < n && IsWs(v[i]))
            {
                i++;
            }

            if (i == n)
            {
                result = new CssAnPlusB(a, 0);
                return true;
            }

            if (v[i] is not CssToken t)
            {
                return false;
            }

            if (t.Kind == CssTokenKind.Number && t.IsInteger && t.HasSign && i + 1 == n)
            {
                result = new CssAnPlusB(a, Clamp(t.Number));
                return true;
            }

            if (t.IsDelim('+') || t.IsDelim('-'))
            {
                int sign = t.IsDelim('-') ? -1 : 1;
                i++;
                while (i < n && IsWs(v[i]))
                {
                    i++;
                }

                if (i + 1 == n && v[i] is CssToken { Kind: CssTokenKind.Number, IsInteger: true, HasSign: false } num)
                {
                    result = new CssAnPlusB(a, sign * Clamp(num.Number));
                    return true;
                }
            }

            return false;
        }

        if (unit == "n-")
        {
            while (i < n && IsWs(v[i]))
            {
                i++;
            }

            if (i + 1 == n && v[i] is CssToken { Kind: CssTokenKind.Number, IsInteger: true, HasSign: false } num)
            {
                result = new CssAnPlusB(a, -Clamp(num.Number));
                return true;
            }

            return false;
        }

        if (unit.Length > 2 && unit.StartsWith("n-", StringComparison.Ordinal) && IsAllDigits(unit.AsSpan(2)) && i == n)
        {
            result = new CssAnPlusB(a, -ParseDigits(unit.AsSpan(2)));
            return true;
        }

        return false;
    }

    private static bool IsWs(CssComponentValue v) => v is CssToken { Kind: CssTokenKind.Whitespace };

    private static bool IsAllDigits(ReadOnlySpan<char> s)
    {
        foreach (char c in s)
        {
            if (c is < '0' or > '9')
            {
                return false;
            }
        }

        return s.Length > 0;
    }

    private static int ParseDigits(ReadOnlySpan<char> s)
    {
        long v = 0;
        foreach (char c in s)
        {
            v = Math.Min((v * 10) + (c - '0'), int.MaxValue);
        }

        return (int)v;
    }

    private static int Clamp(double d) => d >= int.MaxValue ? int.MaxValue : d <= int.MinValue ? int.MinValue : (int)d;
}
