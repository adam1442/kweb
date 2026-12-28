using System.Buffers;

namespace Kweb.Dom;

internal static class DomNames
{
    private static readonly SearchValues<char> ElementNameForbidden = SearchValues.Create("\t\n\f\r \0/>");
    private static readonly SearchValues<char> AttributeNameForbidden = SearchValues.Create("\t\n\f\r \0/=>");

    public static string AsciiLower(string s)
    {
        int i = s.AsSpan().IndexOfAnyInRange('A', 'Z');
        return i < 0
            ? s
            : string.Create(s.Length, s, static (span, value) =>
            {
                for (int j = 0; j < value.Length; j++)
                {
                    span[j] = char.IsAsciiLetterUpper(value[j]) ? (char)(value[j] | 0x20) : value[j];
                }
            });
    }

    // DOM Standard "valid element local name".
    public static void ValidateElementName(string name)
    {
        bool ok = name.Length > 0 && name.AsSpan().IndexOfAny(ElementNameForbidden) < 0;
        if (ok && !char.IsAsciiLetter(name[0]))
        {
            ok = name[0] is ':' or '_' or >= '\u0080'
                && name.Skip(1).All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '.' or ':' or '_' or >= '\u0080');
        }

        if (!ok)
        {
            throw new DomException("InvalidCharacterError", "Invalid element name.");
        }
    }

    public static void ValidateAttributeName(string name)
    {
        if (name.Length == 0 || name.AsSpan().IndexOfAny(AttributeNameForbidden) >= 0)
        {
            throw new DomException("InvalidCharacterError", "Invalid attribute name.");
        }
    }
}
