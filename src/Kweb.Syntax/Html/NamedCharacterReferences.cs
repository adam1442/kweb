using System.Globalization;

namespace Kweb.Syntax.Html;

/// <summary>The WHATWG named character reference table (generated from entities.json) with allocation-free longest-prefix lookup.</summary>
internal static partial class NamedCharacterReferences
{
    private static readonly Dictionary<string, string> Map = Build();
    private static readonly Dictionary<string, string>.AlternateLookup<ReadOnlySpan<char>> Lookup = Map.GetAlternateLookup<ReadOnlySpan<char>>();

    /// <summary>
    /// Finds the longest reference at the start of <paramref name="afterAmpersand"/> (the text following an ampersand).
    /// </summary>
    /// <returns>True when a reference matched; <paramref name="consumed"/> excludes the ampersand.</returns>
    internal static bool TryMatch(ReadOnlySpan<char> afterAmpersand, out string value, out int consumed, out bool endsWithSemicolon)
    {
        int run = 0;
        int max = Math.Min(afterAmpersand.Length, MaxNameLength);
        while (run < max && char.IsAsciiLetterOrDigit(afterAmpersand[run]))
        {
            run++;
        }

        if (run < afterAmpersand.Length && afterAmpersand[run] == ';' && run + 1 <= MaxNameLength &&
            Lookup.TryGetValue(afterAmpersand[..(run + 1)], out string? withSemicolon))
        {
            value = withSemicolon;
            consumed = run + 1;
            endsWithSemicolon = true;
            return true;
        }

        for (int length = run; length >= 2; length--)
        {
            if (Lookup.TryGetValue(afterAmpersand[..length], out string? legacy))
            {
                value = legacy;
                consumed = length;
                endsWithSemicolon = false;
                return true;
            }
        }

        value = string.Empty;
        consumed = 0;
        endsWithSemicolon = false;
        return false;
    }

    private static Dictionary<string, string> Build()
    {
        var map = new Dictionary<string, string>(EntryCount, StringComparer.Ordinal);
        ReadOnlySpan<char> table = Table;
        while (!table.IsEmpty)
        {
            int space = table.IndexOf(' ');
            ReadOnlySpan<char> entry = space < 0 ? table : table[..space];
            table = space < 0 ? default : table[(space + 1)..];
            int colon = entry.IndexOf(':');
            string name = new(entry[..colon]);
            ReadOnlySpan<char> codes = entry[(colon + 1)..];
            string text = string.Empty;
            while (!codes.IsEmpty)
            {
                int comma = codes.IndexOf(',');
                ReadOnlySpan<char> code = comma < 0 ? codes : codes[..comma];
                codes = comma < 0 ? default : codes[(comma + 1)..];
                text += char.ConvertFromUtf32(int.Parse(code, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture));
            }

            map.Add(name, text);
        }

        return map;
    }
}
