using System.Text;
using Kweb.Syntax;

namespace Kweb.Syntax.Tests;

/// <summary>
/// Randomised (seeded, therefore reproducible) property tests. The expected positions come from a naive
/// reference implementation that shares no code with <see cref="SourceText"/>.
/// </summary>
public class SourceTextRoundTripTests
{
    private static readonly string[] Alphabet =
        ["a", "b", " ", "\t", "\n", "\r", "\r\n", "\u00e9", "\u4e2d", "\U0001F600", "\U0001F468\u200D\U0001F469", "\u0627\u0644"];

    public static TheoryData<int> Seeds => [.. Enumerable.Range(1, 200)];

    private static string RandomText(int seed)
    {
        var random = new Random(seed);
        int pieces = random.Next(0, 40);
        var sb = new StringBuilder();
        for (int i = 0; i < pieces; i++)
        {
            sb.Append(Alphabet[random.Next(Alphabet.Length)]);
        }

        return sb.ToString();
    }

    private static string Escape(string text) => string.Concat(text.Select(c => c < 0x80 && c >= 0x20 ? c.ToString() : $"\\u{(int)c:X4}"));

    private static int Width(Rune rune, PositionEncoding encoding) => encoding switch
    {
        PositionEncoding.Utf16 => rune.Utf16SequenceLength,
        PositionEncoding.Utf8 => rune.Utf8SequenceLength,
        _ => 1,
    };

    /// <summary>Reference oracle: scans characters one by one; an offset inside a CRLF or (UTF-8/32) inside a code point snaps back.</summary>
    private static (int Line, int Character, int NormalizedOffset) Reference(string text, int offset, PositionEncoding encoding)
    {
        int line = 0;
        int lineStart = 0;
        int i = 0;
        while (i < offset)
        {
            if (text[i] == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
            {
                if (i + 2 <= offset)
                {
                    line++;
                    i += 2;
                    lineStart = i;
                }
                else
                {
                    // offset is between CR and LF: position is the end of the content of this line.
                    return (line, Count(text, lineStart, i, encoding), i);
                }
            }
            else if (text[i] == '\r' || text[i] == '\n')
            {
                line++;
                i++;
                lineStart = i;
            }
            else
            {
                i++;
            }
        }

        int end = offset;
        if (encoding != PositionEncoding.Utf16 && end > lineStart && end < text.Length
            && char.IsLowSurrogate(text[end]) && char.IsHighSurrogate(text[end - 1]))
        {
            end--;
        }

        return (line, Count(text, lineStart, end, encoding), end);
    }

    private static int Count(string text, int from, int to, PositionEncoding encoding)
    {
        if (encoding == PositionEncoding.Utf16)
        {
            return to - from;
        }

        int total = 0;
        int i = from;
        while (i < to)
        {
            Rune.DecodeFromUtf16(text.AsSpan(i), out Rune rune, out int consumed);
            total += Width(rune, encoding);
            i += consumed;
        }

        return total;
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void OffsetToPositionToOffset_RoundTripsForEveryOffsetAndEncoding(int seed)
    {
        string text = RandomText(seed);
        SourceText source = SourceText.From(text);

        foreach (PositionEncoding encoding in Enum.GetValues<PositionEncoding>())
        {
            for (int offset = 0; offset <= text.Length; offset++)
            {
                (int line, int character, int normalized) = Reference(text, offset, encoding);

                LinePosition position = source.GetLinePosition(offset, encoding);
                Assert.True(
                    position.Line == line && position.Character == character,
                    $"seed {seed}, {encoding}, offset {offset}: expected {line}:{character} but got {position}; text={Escape(text)}");

                int back = source.GetOffset(position, encoding);
                Assert.True(back == normalized, $"seed {seed}, {encoding}, offset {offset}: round trip gave {back}, expected {normalized}");

                Assert.True(source.TryGetOffset(position, encoding, out int tryOffset));
                Assert.Equal(normalized, tryOffset);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void LineMap_PartitionsTheTextExactly(int seed)
    {
        string text = RandomText(seed);
        SourceText source = SourceText.From(text);
        string[] expected = System.Text.RegularExpressions.Regex.Split(text, "\r\n|\r|\n");

        Assert.Equal(expected.Length, source.LineCount);
        int cursor = 0;
        for (int i = 0; i < source.LineCount; i++)
        {
            TextLine line = source.GetLine(i);
            Assert.Equal(cursor, line.Start);
            Assert.Equal(expected[i], source.GetText(line.Span));
            cursor = line.EndIncludingLineBreak;
        }

        Assert.Equal(text.Length, cursor);
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void PositionsAreMonotonic(int seed)
    {
        string text = RandomText(seed);
        SourceText source = SourceText.From(text);
        LinePosition previous = default;
        for (int offset = 0; offset <= text.Length; offset++)
        {
            LinePosition current = source.GetLinePosition(offset);
            Assert.True(current >= previous, $"seed {seed}: position decreased at offset {offset}");
            previous = current;
        }
    }
}
