using System.Text;

namespace Kweb.Style;

/// <summary>
/// The counter styles CSS Counter Styles 3 defines by algorithm instead of by descriptors: the Chinese longhand styles
/// (section 7.1) and <c>ethiopic-numeric</c> (section 7.2). https://www.w3.org/TR/css-counter-styles-3/#complex-predefined-counters
/// </summary>
internal static class Algorithmic
{
    private sealed record Chinese(string Digits, string Markers, string Negative, bool Informal);

    private static readonly Dictionary<string, Chinese> Styles = new(StringComparer.Ordinal)
    {
        ["simp-chinese-informal"] = new("零一二三四五六七八九", "十百千", "负", true),
        ["simp-chinese-formal"] = new("零壹贰叁肆伍陆柒捌玖", "拾佰仟", "负", false),
        ["trad-chinese-informal"] = new("零一二三四五六七八九", "十百千", "負", true),
        ["trad-chinese-formal"] = new("零壹貳參肆伍陸柒捌玖", "拾佰仟", "負", false),
    };

    public static IReadOnlyCollection<string> Names => [.. Styles.Keys, "ethiopic-numeric"];

    public static bool TryFormat(string name, long value, out string text)
    {
        if (Styles.TryGetValue(name, out Chinese? style) && value is >= -9999 and <= 9999)
        {
            text = Format(style, value);
            return true;
        }

        if (name == "ethiopic-numeric" && value >= 1)
        {
            text = Ethiopic(value);
            return true;
        }

        // Out of range values use the fallback of the rule with the same name (cjk-decimal).
        text = string.Empty;
        return false;
    }

    private static string Format(Chinese style, long value)
    {
        if (value == 0)
        {
            return style.Digits[..1];
        }

        long rest = Math.Abs(value);
        var digits = new List<int>();
        for (; rest != 0; rest /= 10)
        {
            digits.Add((int)(rest % 10));
        }

        var text = new StringBuilder(value < 0 ? style.Negative : string.Empty);
        bool pendingZero = false;
        for (int place = digits.Count - 1; place >= 0; place--)
        {
            int digit = digits[place];
            if (digit == 0)
            {
                pendingZero = true;
                continue;
            }

            if (pendingZero)
            {
                text.Append(style.Digits[0]);
                pendingZero = false;
            }

            // Informal styles drop the "one" of the tens for 10 to 19.
            if (!(style.Informal && digit == 1 && place == 1 && digits.Count == 2))
            {
                text.Append(style.Digits[digit]);
            }

            if (place > 0)
            {
                text.Append(style.Markers[place - 1]);
            }
        }

        return text.ToString();
    }

    // Section 7.2: groups of two digits from the right, separated alternately by the hundred and ten-thousand signs.
    private static string Ethiopic(long value)
    {
        if (value == 1)
        {
            return "\u1369";
        }

        var groups = new List<int>();
        for (long rest = value; rest != 0; rest /= 100)
        {
            groups.Add((int)(rest % 100));
        }

        var text = new StringBuilder();
        for (int index = groups.Count - 1; index >= 0; index--)
        {
            int group = groups[index];
            bool odd = index % 2 == 1;
            bool dropDigits = group == 0 || (group == 1 && (index == groups.Count - 1 || odd));
            if (!dropDigits)
            {
                if (group >= 10)
                {
                    text.Append((char)(0x1372 + (group / 10) - 1));
                }

                if (group % 10 != 0)
                {
                    text.Append((char)(0x1369 + (group % 10) - 1));
                }
            }

            if (odd && group != 0)
            {
                text.Append('\u137B');
            }
            else if (!odd && index != 0)
            {
                text.Append('\u137C');
            }
        }

        return text.ToString();
    }
}
