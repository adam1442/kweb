namespace Kweb.Syntax;

/// <summary>Describes one line of a <see cref="SourceText"/>.</summary>
/// <param name="LineNumber">Zero-based line number.</param>
/// <param name="Start">Offset of the first character of the line.</param>
/// <param name="Length">Length of the line content, excluding the line break.</param>
/// <param name="LineBreakLength">Length of the terminating line break: 0 (last line), 1 (LF or CR) or 2 (CRLF).</param>
public readonly record struct TextLine(int LineNumber, int Start, int Length, int LineBreakLength)
{
    /// <summary>Gets the offset just past the line content (the start of the line break, if any).</summary>
    public int End => Start + Length;

    /// <summary>Gets the offset just past the line break (the start of the next line).</summary>
    public int EndIncludingLineBreak => End + LineBreakLength;

    /// <summary>Gets the span of the line content, excluding the line break.</summary>
    public TextSpan Span => new(Start, Length);

    /// <summary>Gets the span of the line including its line break.</summary>
    public TextSpan SpanIncludingLineBreak => new(Start, Length + LineBreakLength);
}
