using System.Collections.Immutable;
using System.Globalization;
using System.Text;

namespace Kweb.Syntax.Css;

/// <summary>
/// CSS Syntax Module Level 3 tokenizer. Works directly on the original text so that spans refer to the source:
/// the preprocessing steps (CR/FF/CRLF as newline, U+0000 and lone surrogates as U+FFFD) are applied while reading.
/// Never throws; every recovery is reported as a diagnostic.
/// </summary>
public sealed class CssTokenizer
{
    private static readonly string[] AsciiStrings = BuildAsciiStrings();

    private readonly string _s;
    private readonly DiagnosticBag? _diagnostics;
    private readonly StringBuilder _sb = new();
    private readonly List<CssToken> _tokens;
    private int _p;

    private CssTokenizer(string text, DiagnosticBag? diagnostics)
    {
        _s = text;
        _diagnostics = diagnostics;
        _tokens = new List<CssToken>(Math.Max(8, text.Length / 4));
    }

    /// <summary>Tokenizes <paramref name="text"/>. The result has no trailing EOF token.</summary>
    public static ImmutableArray<CssToken> Tokenize(string text, DiagnosticBag? diagnostics = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        var t = new CssTokenizer(text, diagnostics);
        t.Run();
        return [.. t._tokens];
    }

    internal static List<CssToken> TokenizeList(string text, DiagnosticBag? diagnostics)
    {
        var t = new CssTokenizer(text, diagnostics);
        t.Run();
        return t._tokens;
    }

    private static string[] BuildAsciiStrings()
    {
        var a = new string[128];
        for (int i = 0; i < a.Length; i++)
        {
            a[i] = ((char)i).ToString();
        }

        return a;
    }

    private static bool IsNewline(int c) => c is '\n' or '\r' or '\f';

    private static bool IsWhitespace(int c) => c is '\n' or '\r' or '\f' or '\t' or ' ';

    private static bool IsDigit(int c) => c is >= '0' and <= '9';

    private static bool IsHex(int c) => c is (>= '0' and <= '9') or (>= 'a' and <= 'f') or (>= 'A' and <= 'F');

    private static bool IsNameStart(int c) => c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or '_' or >= 0x80 or 0;

    private static bool IsNameChar(int c) => IsNameStart(c) || IsDigit(c) || c == '-';

    private static bool IsNonPrintable(int c) => c is (>= 1 and <= 8) or 0x0B or (>= 0x0E and <= 0x1F) or 0x7F;

    private static int HexValue(int c) => c <= '9' ? c - '0' : (c | 0x20) - 'a' + 10;

    private int At(int index) => (uint)index < (uint)_s.Length ? _s[index] : -1;

    private bool ValidEscapeAt(int index) => At(index) == '\\' && !IsNewline(At(index + 1));

    private bool WouldStartIdentifier(int i)
    {
        int c = At(i);
        if (c == '-')
        {
            int c2 = At(i + 1);
            return IsNameStart(c2) || c2 == '-' || ValidEscapeAt(i + 1);
        }

        if (IsNameStart(c))
        {
            return true;
        }

        return c == '\\' && ValidEscapeAt(i);
    }

    private bool WouldStartNumber(int i)
    {
        int c = At(i);
        if (c is '+' or '-')
        {
            int c2 = At(i + 1);
            return IsDigit(c2) || (c2 == '.' && IsDigit(At(i + 2)));
        }

        if (c == '.')
        {
            return IsDigit(At(i + 1));
        }

        return IsDigit(c);
    }

    private void Report(DiagnosticDescriptor d, int start, int end, params object?[] args) =>
        _diagnostics?.Report(d, TextSpan.FromBounds(Math.Min(start, _s.Length), Math.Min(Math.Max(end, start), _s.Length)), args);

    private void Add(CssTokenKind kind, int start, string value = "") =>
        _tokens.Add(new CssToken(kind, TextSpan.FromBounds(start, _p), value));

    private void AddUnterminated(CssTokenKind kind, int start, string value) =>
        _tokens.Add(new CssToken(kind, TextSpan.FromBounds(start, _p), value) { IsUnterminated = true });

    private void Run()
    {
        while (true)
        {
            SkipComments();
            if (_p >= _s.Length)
            {
                return;
            }

            ConsumeToken();
        }
    }

    private void SkipComments()
    {
        while (_p + 1 < _s.Length && _s[_p] == '/' && _s[_p + 1] == '*')
        {
            int start = _p;
            int end = _s.IndexOf("*/", _p + 2, StringComparison.Ordinal);
            if (end < 0)
            {
                _p = _s.Length;
                Report(CssDiagnostics.UnclosedComment, start, _p);
            }
            else
            {
                _p = end + 2;
            }
        }
    }

    private void ConsumeToken()
    {
        int start = _p;
        char c = _s[_p];
        switch (c)
        {
            case '\n' or '\r' or '\f' or '\t' or ' ':
                while (_p < _s.Length && IsWhitespace(_s[_p]))
                {
                    _p++;
                }

                Add(CssTokenKind.Whitespace, start);
                return;
            case '"' or '\'':
                ConsumeString(c);
                return;
            case '#':
                if (IsNameChar(At(_p + 1)) || ValidEscapeAt(_p + 1))
                {
                    bool id = WouldStartIdentifier(_p + 1);
                    _p++;
                    string name = ConsumeName();
                    _tokens.Add(new CssToken(CssTokenKind.Hash, TextSpan.FromBounds(start, _p), name) { IsIdHash = id });
                }
                else
                {
                    Delim(start);
                }

                return;
            case '$' or '*' or '^' or '~':
                if (At(_p + 1) == '=')
                {
                    _p += 2;
                    Add(c switch { '$' => CssTokenKind.SuffixMatch, '*' => CssTokenKind.SubstringMatch, '^' => CssTokenKind.PrefixMatch, _ => CssTokenKind.IncludeMatch }, start);
                }
                else
                {
                    Delim(start);
                }

                return;
            case '|':
                if (At(_p + 1) == '=')
                {
                    _p += 2;
                    Add(CssTokenKind.DashMatch, start);
                }
                else if (At(_p + 1) == '|')
                {
                    _p += 2;
                    Add(CssTokenKind.Column, start);
                }
                else
                {
                    Delim(start);
                }

                return;
            case '(':
                _p++;
                Add(CssTokenKind.LeftParen, start);
                return;
            case ')':
                _p++;
                Add(CssTokenKind.RightParen, start);
                return;
            case ',':
                _p++;
                Add(CssTokenKind.Comma, start);
                return;
            case ':':
                _p++;
                Add(CssTokenKind.Colon, start);
                return;
            case ';':
                _p++;
                Add(CssTokenKind.Semicolon, start);
                return;
            case '[':
                _p++;
                Add(CssTokenKind.LeftBracket, start);
                return;
            case ']':
                _p++;
                Add(CssTokenKind.RightBracket, start);
                return;
            case '{':
                _p++;
                Add(CssTokenKind.LeftBrace, start);
                return;
            case '}':
                _p++;
                Add(CssTokenKind.RightBrace, start);
                return;
            case '+' or '.':
                if (WouldStartNumber(_p))
                {
                    ConsumeNumeric();
                }
                else
                {
                    Delim(start);
                }

                return;
            case '-':
                if (WouldStartNumber(_p))
                {
                    ConsumeNumeric();
                }
                else if (At(_p + 1) == '-' && At(_p + 2) == '>')
                {
                    _p += 3;
                    Add(CssTokenKind.Cdc, start);
                }
                else if (WouldStartIdentifier(_p))
                {
                    ConsumeIdentLike();
                }
                else
                {
                    Delim(start);
                }

                return;
            case '<':
                if (At(_p + 1) == '!' && At(_p + 2) == '-' && At(_p + 3) == '-')
                {
                    _p += 4;
                    Add(CssTokenKind.Cdo, start);
                }
                else
                {
                    Delim(start);
                }

                return;
            case '@':
                if (WouldStartIdentifier(_p + 1))
                {
                    _p++;
                    string name = ConsumeName();
                    Add(CssTokenKind.AtKeyword, start, name);
                }
                else
                {
                    Delim(start);
                }

                return;
            case '\\':
                if (ValidEscapeAt(_p))
                {
                    ConsumeIdentLike();
                }
                else
                {
                    Report(CssDiagnostics.InvalidEscape, _p, _p + 1);
                    Delim(start);
                }

                return;
            case 'u' or 'U':
                if (At(_p + 1) == '+' && (IsHex(At(_p + 2)) || At(_p + 2) == '?'))
                {
                    ConsumeUnicodeRange();
                }
                else
                {
                    ConsumeIdentLike();
                }

                return;
            default:
                if (IsDigit(c))
                {
                    ConsumeNumeric();
                }
                else if (IsNameStart(c))
                {
                    ConsumeIdentLike();
                }
                else
                {
                    Delim(start);
                }

                return;
        }
    }

    private void Delim(int start)
    {
        char c = _s[_p];
        string v;
        if (c < 128)
        {
            v = AsciiStrings[c];
            _p++;
        }
        else
        {
            // Only reachable for U+FFFE-style non-name code points; none exist (>= U+0080 are name code points).
            v = c.ToString();
            _p++;
        }

        _tokens.Add(new CssToken(CssTokenKind.Delim, TextSpan.FromBounds(start, _p), v));
    }

    private void AppendCodePointAt(StringBuilder sb)
    {
        char c = _s[_p];
        if (c == '\0')
        {
            sb.Append('\uFFFD');
            _p++;
        }
        else if (char.IsHighSurrogate(c) && _p + 1 < _s.Length && char.IsLowSurrogate(_s[_p + 1]))
        {
            sb.Append(c).Append(_s[_p + 1]);
            _p += 2;
        }
        else if (char.IsSurrogate(c))
        {
            sb.Append('\uFFFD');
            _p++;
        }
        else
        {
            sb.Append(c);
            _p++;
        }
    }

    private string ConsumeName()
    {
        int begin = _p;
        while (_p < _s.Length)
        {
            char ch = _s[_p];
            if (ch < 0x80 && ch != 0)
            {
                if (IsNameChar(ch))
                {
                    _p++;
                    continue;
                }

                break;
            }

            if (ch >= 0x80 && !char.IsSurrogate(ch))
            {
                _p++;
                continue;
            }

            break;
        }

        if (_p >= _s.Length || (_s[_p] != '\\' && _s[_p] != '\0' && !char.IsSurrogate(_s[_p])))
        {
            return _s.Substring(begin, _p - begin);
        }

        // Slow path: escapes, NUL, surrogates.
        _sb.Clear();
        _sb.Append(_s, begin, _p - begin);
        while (_p < _s.Length)
        {
            char ch = _s[_p];
            if (IsNameChar(ch))
            {
                AppendCodePointAt(_sb);
            }
            else if (char.IsSurrogate(ch))
            {
                AppendCodePointAt(_sb);
            }
            else if (ch == '\\' && ValidEscapeAt(_p))
            {
                _p++;
                ConsumeEscape(_sb);
            }
            else
            {
                break;
            }
        }

        return _sb.ToString();
    }

    private void ConsumeEscape(StringBuilder sb)
    {
        // The backslash has been consumed.
        if (_p >= _s.Length)
        {
            sb.Append('\uFFFD');
            return;
        }

        int c = _s[_p];
        if (IsHex(c))
        {
            int value = 0;
            int n = 0;
            while (n < 6 && _p < _s.Length && IsHex(_s[_p]))
            {
                value = (value * 16) + HexValue(_s[_p]);
                _p++;
                n++;
            }

            if (_p < _s.Length && IsWhitespace(_s[_p]))
            {
                if (_s[_p] == '\r' && _p + 1 < _s.Length && _s[_p + 1] == '\n')
                {
                    _p++;
                }

                _p++;
            }

            if (value == 0 || (value >= 0xD800 && value <= 0xDFFF) || value > 0x10FFFF)
            {
                sb.Append('\uFFFD');
            }
            else
            {
                sb.Append(char.ConvertFromUtf32(value));
            }

            return;
        }

        AppendCodePointAt(sb);
    }

    private void ConsumeIdentLike()
    {
        int start = _p;
        string name = ConsumeName();
        if (At(_p) == '(')
        {
            _p++;
            if (name.Length == 3 && string.Equals(name, "url", StringComparison.OrdinalIgnoreCase))
            {
                int q = _p;
                while (IsWhitespace(At(q)) && IsWhitespace(At(q + 1)))
                {
                    q++;
                }

                int c1 = At(q);
                int c2 = IsWhitespace(c1) ? At(q + 1) : c1;
                if (c2 is '"' or '\'')
                {
                    _p = q;
                    Add(CssTokenKind.Function, start, name);
                    return;
                }

                ConsumeUrl(start);
                return;
            }

            Add(CssTokenKind.Function, start, name);
            return;
        }

        Add(CssTokenKind.Ident, start, name);
    }

    private void ConsumeUrl(int start)
    {
        while (IsWhitespace(At(_p)))
        {
            _p++;
        }

        _sb.Clear();
        while (true)
        {
            if (_p >= _s.Length)
            {
                Report(CssDiagnostics.UnclosedUrl, start, _p);
                AddUnterminated(CssTokenKind.Url, start, _sb.ToString());
                return;
            }

            char c = _s[_p];
            if (c == ')')
            {
                _p++;
                Add(CssTokenKind.Url, start, _sb.ToString());
                return;
            }

            if (IsWhitespace(c))
            {
                while (IsWhitespace(At(_p)))
                {
                    _p++;
                }

                if (_p >= _s.Length)
                {
                    Report(CssDiagnostics.UnclosedUrl, start, _p);
                    AddUnterminated(CssTokenKind.Url, start, _sb.ToString());
                    return;
                }

                if (_s[_p] == ')')
                {
                    _p++;
                    Add(CssTokenKind.Url, start, _sb.ToString());
                    return;
                }

                BadUrlRemnants(start);
                return;
            }

            if (c is '"' or '\'' or '(' || (IsNonPrintable(c)))
            {
                BadUrlRemnants(start);
                return;
            }

            if (c == '\\')
            {
                if (ValidEscapeAt(_p))
                {
                    _p++;
                    ConsumeEscape(_sb);
                    continue;
                }

                BadUrlRemnants(start);
                return;
            }

            AppendCodePointAt(_sb);
        }
    }

    private void BadUrlRemnants(int start)
    {
        while (_p < _s.Length)
        {
            char c = _s[_p];
            if (c == ')')
            {
                _p++;
                break;
            }

            if (ValidEscapeAt(_p))
            {
                _p++;
                _sb.Clear();
                ConsumeEscape(_sb);
            }
            else
            {
                _p++;
            }
        }

        Report(CssDiagnostics.BadUrl, start, _p);
        Add(CssTokenKind.BadUrl, start);
    }

    private void ConsumeString(char ending)
    {
        int start = _p;
        _p++;
        _sb.Clear();
        while (true)
        {
            if (_p >= _s.Length)
            {
                Report(CssDiagnostics.UnclosedString, start, _p);
                AddUnterminated(CssTokenKind.QuotedString, start, _sb.ToString());
                return;
            }

            char c = _s[_p];
            if (c == ending)
            {
                _p++;
                Add(CssTokenKind.QuotedString, start, _sb.ToString());
                return;
            }

            if (IsNewline(c))
            {
                Report(CssDiagnostics.NewlineInString, start, _p);
                Add(CssTokenKind.BadString, start);
                return;
            }

            if (c == '\\')
            {
                if (_p + 1 >= _s.Length)
                {
                    _p++;
                    continue;
                }

                if (IsNewline(_s[_p + 1]))
                {
                    _p += _s[_p + 1] == '\r' && _p + 2 < _s.Length && _s[_p + 2] == '\n' ? 3 : 2;
                    continue;
                }

                _p++;
                ConsumeEscape(_sb);
                continue;
            }

            AppendCodePointAt(_sb);
        }
    }

    private void ConsumeNumeric()
    {
        int start = _p;
        bool integer = true;
        bool sign = false;
        if (_s[_p] is '+' or '-')
        {
            sign = true;
            _p++;
        }

        while (IsDigit(At(_p)))
        {
            _p++;
        }

        if (At(_p) == '.' && IsDigit(At(_p + 1)))
        {
            integer = false;
            _p += 2;
            while (IsDigit(At(_p)))
            {
                _p++;
            }
        }

        if (At(_p) is 'e' or 'E')
        {
            int c1 = At(_p + 1);
            if (IsDigit(c1) || (c1 is '+' or '-' && IsDigit(At(_p + 2))))
            {
                integer = false;
                _p += c1 is '+' or '-' ? 3 : 2;
                while (IsDigit(At(_p)))
                {
                    _p++;
                }
            }
        }

        int numberEnd = _p;
        double value = ParseNumber(start, numberEnd);
        CssToken token;
        if (WouldStartIdentifier(_p))
        {
            string unit = ConsumeName();
            token = new CssToken(CssTokenKind.Dimension, TextSpan.FromBounds(start, _p), unit);
        }
        else if (At(_p) == '%')
        {
            _p++;
            token = new CssToken(CssTokenKind.Percentage, TextSpan.FromBounds(start, _p));
        }
        else
        {
            token = new CssToken(CssTokenKind.Number, TextSpan.FromBounds(start, _p));
        }

        token.Number = value;
        token.IsInteger = integer;
        token.HasSign = sign;
        token.NumberLength = numberEnd - start;
        _tokens.Add(token);
    }

    private double ParseNumber(int start, int end)
    {
        int i = start;
        bool neg = false;
        if (_s[i] is '+' or '-')
        {
            neg = _s[i] == '-';
            i++;
        }

        if (end - i <= 15)
        {
            long v = 0;
            int j = i;
            while (j < end && IsDigit(_s[j]))
            {
                v = (v * 10) + (_s[j] - '0');
                j++;
            }

            if (j == end)
            {
                return neg ? -v : v;
            }
        }

        return double.Parse(_s.AsSpan(start, end - start), NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    private void ConsumeUnicodeRange()
    {
        int start = _p;
        _p += 2;
        int digits = 0;
        int lo = 0;
        int hi = 0;
        while (digits < 6 && IsHex(At(_p)))
        {
            int h = HexValue(_s[_p]);
            lo = (lo * 16) + h;
            hi = (hi * 16) + h;
            _p++;
            digits++;
        }

        int questions = 0;
        while (digits < 6 && At(_p) == '?')
        {
            lo *= 16;
            hi = (hi * 16) + 15;
            _p++;
            digits++;
            questions++;
        }

        if (questions == 0)
        {
            hi = lo;
            if (At(_p) == '-' && IsHex(At(_p + 1)))
            {
                _p++;
                int end = 0;
                int n = 0;
                while (n < 6 && IsHex(At(_p)))
                {
                    end = (end * 16) + HexValue(_s[_p]);
                    _p++;
                    n++;
                }

                hi = end;
            }
        }

        _tokens.Add(new CssToken(CssTokenKind.UnicodeRange, TextSpan.FromBounds(start, _p)) { RangeStart = lo, RangeEnd = hi });
    }
}
