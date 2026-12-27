using Kweb.Syntax;

namespace Kweb.Syntax.Tests;

public class SourceTextPositionTests
{
    private const string Emoji = "\U0001F600"; // U+1F600: 2 UTF-16 units, 4 UTF-8 bytes, 1 code point

    [Fact]
    public void OffsetsAtLineEnds_MapToContentEndNotToNextLine()
    {
        SourceText source = SourceText.From("ab\r\ncd\n");
        Assert.Equal(new LinePosition(0, 2), source.GetLinePosition(2)); // before CR
        Assert.Equal(new LinePosition(0, 2), source.GetLinePosition(3)); // between CR and LF snaps to content end
        Assert.Equal(new LinePosition(1, 0), source.GetLinePosition(4));
        Assert.Equal(new LinePosition(1, 2), source.GetLinePosition(6)); // before LF
        Assert.Equal(new LinePosition(2, 0), source.GetLinePosition(7)); // end of text: final empty line
    }

    [Fact]
    public void GetOffset_ClampsCharacterToLineContent()
    {
        SourceText source = SourceText.From("ab\r\ncd");
        Assert.Equal(2, source.GetOffset(new LinePosition(0, 2)));
        Assert.Equal(2, source.GetOffset(new LinePosition(0, 50))); // never lands inside or past the break
        Assert.Equal(6, source.GetOffset(new LinePosition(1, 50)));
    }

    [Fact]
    public void OutOfRange_IsClamped()
    {
        SourceText source = SourceText.From("ab\ncd");
        Assert.Equal(new LinePosition(0, 0), source.GetLinePosition(-100));
        Assert.Equal(new LinePosition(1, 2), source.GetLinePosition(1000));
        Assert.Equal(5, source.GetOffset(new LinePosition(99, 0)));
        Assert.Equal(5, source.GetOffset(new LinePosition(2, 0)));
        Assert.Equal(new TextSpan(0, 5), source.GetTextSpan(new LinePositionSpan(new LinePosition(0, 0), new LinePosition(9, 9))));
    }

    [Fact]
    public void TryGetOffset_ReportsInvalidPositions()
    {
        SourceText source = SourceText.From("ab\ncd");
        Assert.True(source.TryGetOffset(new LinePosition(1, 2), PositionEncoding.Utf16, out int ok));
        Assert.Equal(5, ok);
        Assert.False(source.TryGetOffset(new LinePosition(0, 3), PositionEncoding.Utf16, out int past));
        Assert.Equal(2, past);
        Assert.False(source.TryGetOffset(new LinePosition(2, 0), PositionEncoding.Utf16, out int noLine));
        Assert.Equal(5, noLine);
    }

    [Fact]
    public void SurrogatePair_CountsAsTwoUtf16UnitsFourUtf8BytesOneCodePoint()
    {
        SourceText source = SourceText.From("a" + Emoji + "b");
        Assert.Equal(4, source.Length);

        Assert.Equal(new LinePosition(0, 3), source.GetLinePosition(3, PositionEncoding.Utf16));
        Assert.Equal(new LinePosition(0, 5), source.GetLinePosition(3, PositionEncoding.Utf8));
        Assert.Equal(new LinePosition(0, 2), source.GetLinePosition(3, PositionEncoding.Utf32));

        Assert.Equal(3, source.GetOffset(new LinePosition(0, 3), PositionEncoding.Utf16));
        Assert.Equal(3, source.GetOffset(new LinePosition(0, 5), PositionEncoding.Utf8));
        Assert.Equal(3, source.GetOffset(new LinePosition(0, 2), PositionEncoding.Utf32));
    }

    [Fact]
    public void OffsetInsideSurrogatePair_SnapsToPairStartForUtf8AndUtf32ButIsExactForUtf16()
    {
        SourceText source = SourceText.From("a" + Emoji + "b");
        Assert.Equal(new LinePosition(0, 2), source.GetLinePosition(2, PositionEncoding.Utf16));
        Assert.Equal(new LinePosition(0, 1), source.GetLinePosition(2, PositionEncoding.Utf8));
        Assert.Equal(new LinePosition(0, 1), source.GetLinePosition(2, PositionEncoding.Utf32));
        Assert.Equal(2, source.GetOffset(new LinePosition(0, 2), PositionEncoding.Utf16));
    }

    [Fact]
    public void CharacterInsideCodePoint_SnapsDownAndTryGetOffsetRejectsIt()
    {
        SourceText source = SourceText.From("a" + Emoji + "b");
        // UTF-8 byte offsets: a=0, emoji=1..4, b=5. Character 3 is in the middle of the emoji.
        Assert.Equal(1, source.GetOffset(new LinePosition(0, 3), PositionEncoding.Utf8));
        Assert.False(source.TryGetOffset(new LinePosition(0, 3), PositionEncoding.Utf8, out int offset));
        Assert.Equal(1, offset);
        Assert.True(source.TryGetOffset(new LinePosition(0, 5), PositionEncoding.Utf8, out offset));
        Assert.Equal(3, offset);
    }

    [Fact]
    public void MultiByteCharacters_HaveCorrectUtf8Widths()
    {
        // 'é' = 2 bytes, '中' = 3 bytes, '€' = 3 bytes
        SourceText source = SourceText.From("\u00e9\u4e2d\u20ac!");
        Assert.Equal(new LinePosition(0, 8), source.GetLinePosition(3, PositionEncoding.Utf8));
        Assert.Equal(new LinePosition(0, 3), source.GetLinePosition(3, PositionEncoding.Utf16));
        Assert.Equal(new LinePosition(0, 3), source.GetLinePosition(3, PositionEncoding.Utf32));
        Assert.Equal(2, source.GetOffset(new LinePosition(0, 5), PositionEncoding.Utf8));
    }

    [Fact]
    public void LoneSurrogates_CountAsOneUnitAndThreeBytes()
    {
        SourceText source = SourceText.From("\ud83d" + "x" + "\ude00");
        Assert.Equal(new LinePosition(0, 3), source.GetLinePosition(3, PositionEncoding.Utf32));
        Assert.Equal(new LinePosition(0, 7), source.GetLinePosition(3, PositionEncoding.Utf8));
    }

    [Fact]
    public void Positions_OnLaterLinesAreRelativeToLineStart()
    {
        SourceText source = SourceText.From("x" + Emoji + "\r\n" + Emoji + "y");
        // Line 1 starts at offset 5: [emoji (5,6)] [y (7)].
        Assert.Equal(new LinePosition(1, 2), source.GetLinePosition(7));
        Assert.Equal(new LinePosition(1, 4), source.GetLinePosition(7, PositionEncoding.Utf8));
        Assert.Equal(new LinePosition(1, 1), source.GetLinePosition(7, PositionEncoding.Utf32));
        Assert.Equal(7, source.GetOffset(new LinePosition(1, 1), PositionEncoding.Utf32));
    }

    [Fact]
    public void SpanConversion_RoundTrips()
    {
        SourceText source = SourceText.From("one\ntwo\r\nthree");
        var span = new TextSpan(2, 7);
        LinePositionSpan lps = source.GetLinePositionSpan(span);
        Assert.Equal(new LinePosition(0, 2), lps.Start);
        Assert.Equal(new LinePosition(2, 0), lps.End);
        Assert.Equal(span, source.GetTextSpan(lps));
    }

    [Fact]
    public void ReversedLinePositionSpan_YieldsEmptySpanAtStart()
    {
        SourceText source = SourceText.From("abc\ndef");
        var reversed = new LinePositionSpan(new LinePosition(1, 2), new LinePosition(0, 1));
        Assert.Equal(new TextSpan(6, 0), source.GetTextSpan(reversed));
    }

    [Fact]
    public void LinePosition_ValidatesAndOrders()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new LinePosition(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LinePosition(0, -1));
        Assert.True(new LinePosition(0, 9) < new LinePosition(1, 0));
        Assert.True(new LinePosition(1, 1) > new LinePosition(1, 0));
        Assert.True(new LinePosition(1, 1) <= new LinePosition(1, 1));
        Assert.True(new LinePosition(1, 1) >= new LinePosition(1, 1));
        Assert.Equal("2:5", new LinePosition(2, 5).ToString());
    }
}
