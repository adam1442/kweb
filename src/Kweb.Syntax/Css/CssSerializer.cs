using System.Collections.Immutable;
using System.Globalization;
using System.Text;

namespace Kweb.Syntax.Css;

/// <summary>Serialization of CSS values back to text (CSSOM identifier/string rules; token sequences re-tokenize identically).</summary>
public static partial class CssSerializer
{
    /// <summary>CSSOM "serialize an identifier".</summary>
    public static string SerializeIdentifier(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var sb = new StringBuilder(value.Length + 4);
        AppendIdentifier(sb, value);
        return sb.ToString();
    }

    /// <summary>CSSOM "serialize a string" (double quotes).</summary>
    public static string SerializeString(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var sb = new StringBuilder(value.Length + 2);
        AppendString(sb, value);
        return sb.ToString();
    }

    /// <summary>Serializes component values, inserting <c>/**/</c> where adjacent tokens would otherwise merge.</summary>
    public static string SerializeValues(IEnumerable<CssComponentValue> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var sb = new StringBuilder();
        AppendValues(sb, values);
        return sb.ToString();
    }

    internal static void AppendIdentifier(StringBuilder sb, string value)
    {
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            if (c == '\0')
            {
                sb.Append('\uFFFD');
            }
            else if (c is (>= '\u0001' and <= '\u001F') or '\u007F')
            {
                AppendHexEscape(sb, c);
            }
            else if (i == 0 && c is >= '0' and <= '9')
            {
                AppendHexEscape(sb, c);
            }
            else if (i == 1 && c is >= '0' and <= '9' && value[0] == '-')
            {
                AppendHexEscape(sb, c);
            }
            else if (i == 0 && c == '-' && value.Length == 1)
            {
                sb.Append("\\-");
            }
            else if (c >= 0x80 || c is '-' or '_' or (>= '0' and <= '9') or (>= 'A' and <= 'Z') or (>= 'a' and <= 'z'))
            {
                sb.Append(c);
            }
            else
            {
                sb.Append('\\').Append(c);
            }
        }
    }

    internal static void AppendName(StringBuilder sb, string value)
    {
        foreach (char c in value)
        {
            if (c == '\0')
            {
                sb.Append('\uFFFD');
            }
            else if (c is (>= '\u0001' and <= '\u001F') or '\u007F')
            {
                AppendHexEscape(sb, c);
            }
            else if (c >= 0x80 || c is '-' or '_' or (>= '0' and <= '9') or (>= 'A' and <= 'Z') or (>= 'a' and <= 'z'))
            {
                sb.Append(c);
            }
            else
            {
                sb.Append('\\').Append(c);
            }
        }
    }

    internal static void AppendString(StringBuilder sb, string value)
    {
        sb.Append('"');
        foreach (char c in value)
        {
            if (c == '\0')
            {
                sb.Append('\uFFFD');
            }
            else if (c is (>= '\u0001' and <= '\u001F') or '\u007F')
            {
                AppendHexEscape(sb, c);
            }
            else if (c is '"' or '\\')
            {
                sb.Append('\\').Append(c);
            }
            else
            {
                sb.Append(c);
            }
        }

        sb.Append('"');
    }

    private static void AppendHexEscape(StringBuilder sb, char c) =>
        sb.Append('\\').Append(((int)c).ToString("x", CultureInfo.InvariantCulture)).Append(' ');

    internal static void AppendValues(StringBuilder sb, IEnumerable<CssComponentValue> values)
    {
        // Iterative to stay safe for deep trees: explicit stack of enumerators.
        var state = new WriterState();
        foreach (CssComponentValue v in values)
        {
            WriteValue(sb, v, state);
        }
    }

    private sealed class WriterState
    {
        public CssToken? Prev;
        public bool SkipNextWhitespace;
    }

    private static void WriteValue(StringBuilder sb, CssComponentValue v, WriterState st)
    {
        switch (v)
        {
            case CssToken t:
                if (t.Kind == CssTokenKind.Whitespace && (st.SkipNextWhitespace || st.Prev is { Kind: CssTokenKind.Whitespace }))
                {
                    return;
                }

                st.SkipNextWhitespace = false;
                if (st.Prev is not null && NeedsComment(st.Prev, t))
                {
                    sb.Append("/**/");
                }

                WriteToken(sb, t);
                st.Prev = t;
                if (t.Kind == CssTokenKind.BadString || t.IsDelim('\\'))
                {
                    st.SkipNextWhitespace = true;
                }

                break;
            case CssFunction f:
                {
                    var fn = new CssToken(CssTokenKind.Function, f.Span, f.Name);
                    if (st.Prev is not null && NeedsComment(st.Prev, fn))
                    {
                        sb.Append("/**/");
                    }

                    st.SkipNextWhitespace = false;
                    AppendIdentifier(sb, f.Name);
                    sb.Append('(');
                    var inner = new WriterState();
                    foreach (CssComponentValue c in f.Value)
                    {
                        WriteValue(sb, c, inner);
                    }

                    sb.Append(')');
                    st.Prev = RightParenMarker;
                    break;
                }

            case CssSimpleBlock b:
                {
                    st.SkipNextWhitespace = false;
                    char open = b.Opener switch { CssTokenKind.LeftBrace => '{', CssTokenKind.LeftBracket => '[', _ => '(' };
                    char close = b.Opener switch { CssTokenKind.LeftBrace => '}', CssTokenKind.LeftBracket => ']', _ => ')' };
                    sb.Append(open);
                    var inner = new WriterState();
                    foreach (CssComponentValue c in b.Value)
                    {
                        WriteValue(sb, c, inner);
                    }

                    sb.Append(close);
                    st.Prev = RightParenMarker;
                    break;
                }
        }
    }

    private static readonly CssToken RightParenMarker = new(CssTokenKind.RightParen, default);

    internal static void WriteToken(StringBuilder sb, CssToken t)
    {
        switch (t.Kind)
        {
            case CssTokenKind.Ident:
                AppendIdentifier(sb, t.Value);
                break;
            case CssTokenKind.Function:
                AppendIdentifier(sb, t.Value);
                sb.Append('(');
                break;
            case CssTokenKind.AtKeyword:
                sb.Append('@');
                AppendIdentifier(sb, t.Value);
                break;
            case CssTokenKind.Hash:
                sb.Append('#');
                AppendName(sb, t.Value);
                break;
            case CssTokenKind.QuotedString:
                AppendString(sb, t.Value);
                break;
            case CssTokenKind.BadString:
                sb.Append("\"\n");
                break;
            case CssTokenKind.Url:
                sb.Append("url(");
                foreach (char c in t.Value)
                {
                    if (c is ' ' or '\t' or '\n' or '\r' or '\f' or '"' or '\'' or '(' or ')' or '\\' or (>= '\u0001' and <= '\u001F') or '\u007F')
                    {
                        AppendHexEscape(sb, c);
                    }
                    else
                    {
                        sb.Append(c == '\0' ? '\uFFFD' : c);
                    }
                }

                sb.Append(')');
                break;
            case CssTokenKind.BadUrl:
                sb.Append("url(a b)");
                break;
            case CssTokenKind.Delim:
                if (t.Value == "\\")
                {
                    sb.Append("\\\n");
                }
                else
                {
                    sb.Append(t.Value);
                }

                break;
            case CssTokenKind.Number:
                AppendNumber(sb, t);
                break;
            case CssTokenKind.Percentage:
                AppendNumber(sb, t);
                sb.Append('%');
                break;
            case CssTokenKind.Dimension:
                AppendNumber(sb, t);
                AppendUnit(sb, t.Value);
                break;
            case CssTokenKind.UnicodeRange:
                sb.Append(new CssUnicodeRange(t.RangeStart, t.RangeEnd).ToString());
                break;
            case CssTokenKind.Whitespace:
                sb.Append(' ');
                break;
            case CssTokenKind.Cdo:
                sb.Append("<!--");
                break;
            case CssTokenKind.Cdc:
                sb.Append("-->");
                break;
            case CssTokenKind.Colon:
                sb.Append(':');
                break;
            case CssTokenKind.Semicolon:
                sb.Append(';');
                break;
            case CssTokenKind.Comma:
                sb.Append(',');
                break;
            case CssTokenKind.LeftBracket:
                sb.Append('[');
                break;
            case CssTokenKind.RightBracket:
                sb.Append(']');
                break;
            case CssTokenKind.LeftParen:
                sb.Append('(');
                break;
            case CssTokenKind.RightParen:
                sb.Append(')');
                break;
            case CssTokenKind.LeftBrace:
                sb.Append('{');
                break;
            case CssTokenKind.RightBrace:
                sb.Append('}');
                break;
            case CssTokenKind.IncludeMatch:
                sb.Append("~=");
                break;
            case CssTokenKind.DashMatch:
                sb.Append("|=");
                break;
            case CssTokenKind.PrefixMatch:
                sb.Append("^=");
                break;
            case CssTokenKind.SuffixMatch:
                sb.Append("$=");
                break;
            case CssTokenKind.SubstringMatch:
                sb.Append("*=");
                break;
            case CssTokenKind.Column:
                sb.Append("||");
                break;
        }
    }

    private static void AppendNumber(StringBuilder sb, CssToken t)
    {
        double d = double.IsNaN(t.Number) ? 0 : Math.Clamp(t.Number, -float.MaxValue, float.MaxValue);
        string s = d.ToString("R", CultureInfo.InvariantCulture).Replace('E', 'e');

        if (!t.IsInteger && s.AsSpan().IndexOfAny('.', 'e') < 0)
        {
            s += ".0";
        }

        if (t.IsInteger && s.AsSpan().IndexOfAny('.', 'e') >= 0)
        {
            s = ((decimal)Math.Clamp(d, -7.9e27, 7.9e27)).ToString(CultureInfo.InvariantCulture);
        }

        if (t.HasSign && s[0] != '-')
        {
            sb.Append('+');
        }

        sb.Append(s);
    }

    private static void AppendUnit(StringBuilder sb, string unit)
    {
        if (unit.Length >= 2 && unit[0] is 'e' or 'E' && (IsDigit(unit[1]) || (unit[1] == '-' && unit.Length > 2 && IsDigit(unit[2]))))
        {
            AppendHexEscape(sb, unit[0]);
            AppendIdentifier(sb, unit[1..]);
            return;
        }

        AppendIdentifier(sb, unit);
    }

    private static bool IsDigit(char c) => c is >= '0' and <= '9';

    private static int Class(CssToken t) => t.Kind switch
    {
        CssTokenKind.Ident => 1,
        CssTokenKind.Function => 2,
        CssTokenKind.Url or CssTokenKind.BadUrl => 3,
        CssTokenKind.Number => 4,
        CssTokenKind.Percentage => 5,
        CssTokenKind.Dimension => 6,
        CssTokenKind.UnicodeRange => 7,
        CssTokenKind.AtKeyword => 8,
        CssTokenKind.Hash => 9,
        CssTokenKind.Delim => 10,
        CssTokenKind.LeftParen => 11,
        _ => 0,
    };

    /// <summary>True when writing <paramref name="b"/> directly after <paramref name="a"/> would change how the text tokenizes.</summary>
    private static bool NeedsComment(CssToken a, CssToken b)
    {
        int ca = Class(a);
        int cb = Class(b);
        if (ca == 0 && a.Kind is not (CssTokenKind.Cdo or CssTokenKind.Cdc))
        {
            return false;
        }

        bool bIdentLike = cb is 1 or 2 or 3;
        bool bNumeric = cb is 4 or 5 or 6;
        bool bDash = b.IsDelim('-');
        bool bCdc = b.Kind == CssTokenKind.Cdc;
        switch (ca)
        {
            case 1:
                return bIdentLike || bDash || bNumeric || bCdc || cb == 11 || cb == 7 || (a.Value == "--" && b.IsDelim('>'));
            case 8:
            case 9:
            case 6:
                return bIdentLike || bDash || bNumeric || cb == 7 || b.Kind == CssTokenKind.Cdc;
            case 4:
                return bIdentLike || bNumeric || cb == 7 || b.IsDelim('%') || bCdc;
            case 7:
                return cb is 1 or 2 or 4 || b.IsDelim('?') || b.IsDelim('-') || cb is 5 or 6 || bCdc;
            case 10:
                char c = a.DelimChar;
                if (c is '#' or '-')
                {
                    return bIdentLike || bDash || bNumeric || cb == 7 || bCdc;
                }

                if (c == '@')
                {
                    return bIdentLike || bDash || cb == 7 || bCdc;
                }

                if (c is '.' or '+')
                {
                    return bNumeric;
                }

                if (c is '$' or '*' or '^' or '~')
                {
                    return b.IsDelim('=') || b.Kind == CssTokenKind.IncludeMatch;
                }

                if (c == '|')
                {
                    return b.IsDelim('=') || b.IsDelim('|') || b.Kind is CssTokenKind.Column or CssTokenKind.DashMatch;
                }

                if (c == '/')
                {
                    return b.IsDelim('*');
                }

                if (c == '<')
                {
                    return false;
                }

                return false;
            default:
                return a.Kind == CssTokenKind.Cdo && false;
        }
    }

    internal static ImmutableArray<CssComponentValue> Trim(ImmutableArray<CssComponentValue> v)
    {
        int s = 0;
        int e = v.Length;
        while (s < e && v[s] is CssToken { Kind: CssTokenKind.Whitespace })
        {
            s++;
        }

        while (e > s && v[e - 1] is CssToken { Kind: CssTokenKind.Whitespace })
        {
            e--;
        }

        return s == 0 && e == v.Length ? v : [.. v.AsSpan(s, e - s)];
    }
}
