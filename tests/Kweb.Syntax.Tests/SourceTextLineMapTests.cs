using Kweb.Syntax;

namespace Kweb.Syntax.Tests;

public class SourceTextLineMapTests
{
    private static (int Start, int Length, int Break)[] Lines(string text)
    {
        SourceText source = SourceText.From(text);
        return [.. Enumerable.Range(0, source.LineCount).Select(i =>
        {
            TextLine line = source.GetLine(i);
            return (line.Start, line.Length, line.LineBreakLength);
        })];
    }

    [Fact]
    public void EmptyText_HasOneEmptyLine()
    {
        SourceText source = SourceText.From(string.Empty);
        Assert.Equal(1, source.LineCount);
        Assert.Equal(0, source.Length);
        Assert.Equal(new TextLine(0, 0, 0, 0), source.GetLine(0));
        Assert.Equal(new LinePosition(0, 0), source.GetLinePosition(0));
        Assert.Same(SourceText.Empty, SourceText.Empty);
        Assert.Equal(1, SourceText.Empty.LineCount);
    }

    [Fact]
    public void Lf_SplitsLines() =>
        Assert.Equal([(0, 1, 1), (2, 1, 1), (4, 1, 0)], Lines("a\nb\nc"));

    [Fact]
    public void Crlf_IsOneBreakOfLengthTwo() =>
        Assert.Equal([(0, 1, 2), (3, 1, 2), (6, 0, 0)], Lines("a\r\nb\r\n"));

    [Fact]
    public void Cr_AloneIsABreak() =>
        Assert.Equal([(0, 1, 1), (2, 1, 0)], Lines("a\rb"));

    [Fact]
    public void MixedBreaks_AreAllRecognised() =>
        Assert.Equal([(0, 1, 2), (3, 1, 1), (5, 1, 1), (7, 1, 0)], Lines("a\r\nb\rc\nd"));

    [Fact]
    public void ConsecutiveBreaks_ProduceEmptyLines()
    {
        // "\r", "\r\n", "\n" are three separate breaks => four empty lines.
        Assert.Equal([(0, 0, 1), (1, 0, 2), (3, 0, 1), (4, 0, 0)], Lines("\r\r\n\n"));
        // "\n\r" is LF followed by CR, never a CRLF.
        Assert.Equal([(0, 0, 1), (1, 0, 1), (2, 0, 0)], Lines("\n\r"));
    }

    [Fact]
    public void TextEndingWithBreak_HasFinalEmptyLine()
    {
        SourceText source = SourceText.From("x\n");
        Assert.Equal(2, source.LineCount);
        Assert.Equal(new TextLine(1, 2, 0, 0), source.GetLine(1));
    }

    [Fact]
    public void UnicodeLineSeparators_AreNotLineBreaks()
    {
        Assert.Equal(1, SourceText.From("a\u2028b\u2029c\u0085d\u000Be\u000Cf").LineCount);
    }

    [Fact]
    public void TextLine_ExposesSpans()
    {
        TextLine line = SourceText.From("ab\r\ncd").GetLine(0);
        Assert.Equal(new TextSpan(0, 2), line.Span);
        Assert.Equal(new TextSpan(0, 4), line.SpanIncludingLineBreak);
        Assert.Equal(2, line.End);
        Assert.Equal(4, line.EndIncludingLineBreak);
    }

    [Fact]
    public void GetLine_ValidatesRange()
    {
        SourceText source = SourceText.From("a\nb");
        Assert.Throws<ArgumentOutOfRangeException>(() => source.GetLine(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => source.GetLine(2));
        Assert.Throws<ArgumentNullException>(() => SourceText.From(null!));
    }

    [Fact]
    public void GetLineIndex_ClampsAndHandlesBoundaries()
    {
        SourceText source = SourceText.From("ab\r\ncd\nef");
        Assert.Equal(0, source.GetLineIndex(-10));
        Assert.Equal(0, source.GetLineIndex(0));
        Assert.Equal(0, source.GetLineIndex(2)); // before the CR
        Assert.Equal(0, source.GetLineIndex(3)); // between CR and LF
        Assert.Equal(1, source.GetLineIndex(4)); // first char after CRLF
        Assert.Equal(1, source.GetLineIndex(6)); // at the LF terminating line 1
        Assert.Equal(2, source.GetLineIndex(7));
        Assert.Equal(2, source.GetLineIndex(source.Length));
        Assert.Equal(2, source.GetLineIndex(int.MaxValue));
    }

    [Fact]
    public void GetText_ReturnsClampedSubstring()
    {
        SourceText source = SourceText.From("hello");
        Assert.Equal("ell", source.GetText(new TextSpan(1, 3)));
        Assert.Equal("lo", source.GetText(new TextSpan(3, 100)));
        Assert.Equal(string.Empty, source.GetText(new TextSpan(50, 5)));
        Assert.Equal('h', source[0]);
        Assert.Equal("hello", source.ToString());
    }
}
