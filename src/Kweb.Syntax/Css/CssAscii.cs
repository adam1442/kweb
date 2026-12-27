namespace Kweb.Syntax.Css;

/// <summary>ASCII-only case handling, which is what CSS keywords and identifiers use (non-ASCII letters never fold).</summary>
internal static class CssAscii
{
    public static string Lower(string s)
    {
        int i = 0;
        while (i < s.Length && s[i] is not (>= 'A' and <= 'Z'))
        {
            i++;
        }

        if (i == s.Length)
        {
            return s;
        }

        return string.Create(s.Length, s, static (span, src) =>
        {
            for (int k = 0; k < span.Length; k++)
            {
                char c = src[k];
                span[k] = c is >= 'A' and <= 'Z' ? (char)(c + 32) : c;
            }
        });
    }

    public static bool Eq(string a, string lowerAscii) => string.Equals(a, lowerAscii, StringComparison.OrdinalIgnoreCase) && IsAscii(a);

    private static bool IsAscii(string s)
    {
        foreach (char c in s)
        {
            if (c >= 0x80)
            {
                return false;
            }
        }

        return true;
    }
}
