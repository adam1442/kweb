
namespace Kweb.Syntax;

/// <summary>
/// Immutable source text with a line map. Offsets are UTF-16 code units. Line breaks are LF, CRLF and CR,
/// which is the set defined by the Language Server Protocol.
/// </summary>
/// <remarks>
/// Conversions between offsets and <see cref="LinePosition"/> never throw; out-of-range input is clamped
/// (<see cref="TryGetOffset"/> reports it instead). An offset that lies between the CR and LF of a CRLF break
/// maps to the end of that line's content. For <see cref="PositionEncoding.Utf8"/> and
/// <see cref="PositionEncoding.Utf32"/>, an offset or character that falls inside a code point snaps to the start
/// of that code point; <see cref="PositionEncoding.Utf16"/> conversions are exact.
/// </remarks>
public sealed class SourceText
{
    private readonly string _text;
    private readonly int[] _lineStarts;

    private SourceText(string text, int[] lineStarts)
    {
        _text = text;
        _lineStarts = lineStarts;
    }

    /// <summary>Gets an empty text (one empty line).</summary>
    public static SourceText Empty { get; } = From(string.Empty);

    /// <summary>Gets the number of UTF-16 code units.</summary>
    public int Length => _text.Length;

    /// <summary>Gets the number of lines. This is always at least 1; text ending in a line break has a final empty line.</summary>
    public int LineCount => _lineStarts.Length;

    /// <summary>Gets the code unit at <paramref name="index"/>.</summary>
    /// <param name="index">Zero-based offset.</param>
    /// <returns>The UTF-16 code unit.</returns>
    public char this[int index] => _text[index];

    /// <summary>Creates a source text and computes its line map.</summary>
    /// <param name="text">The text; must not be <see langword="null"/>.</param>
    /// <returns>The source text.</returns>
    public static SourceText From(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var starts = new List<int> { 0 };
        ReadOnlySpan<char> span = text;
        int i = 0;
        while (true)
        {
            int rel = span[i..].IndexOfAny('\r', '\n');
            if (rel < 0)
            {
                break;
            }

            i += rel;
            i += span[i] == '\r' && i + 1 < span.Length && span[i + 1] == '\n' ? 2 : 1;
            starts.Add(i);
        }

        return new SourceText(text, [.. starts]);
    }

    /// <summary>Gets information about one line.</summary>
    /// <param name="lineNumber">Zero-based line; must be less than <see cref="LineCount"/>.</param>
    /// <returns>The line description.</returns>
    public TextLine GetLine(int lineNumber)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(lineNumber);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(lineNumber, _lineStarts.Length);
        int start = _lineStarts[lineNumber];
        if (lineNumber == _lineStarts.Length - 1)
        {
            return new TextLine(lineNumber, start, _text.Length - start, 0);
        }

        int next = _lineStarts[lineNumber + 1];
        int breakLength = next - start >= 2 && _text[next - 2] == '\r' && _text[next - 1] == '\n' ? 2 : 1;
        return new TextLine(lineNumber, start, next - start - breakLength, breakLength);
    }

    /// <summary>Finds the line containing an offset. The offset is clamped to <c>[0, Length]</c>.</summary>
    /// <param name="offset">Zero-based offset.</param>
    /// <returns>The zero-based line index.</returns>
    public int GetLineIndex(int offset)
    {
        offset = Math.Clamp(offset, 0, _text.Length);
        int index = Array.BinarySearch(_lineStarts, offset);
        return index >= 0 ? index : ~index - 1;
    }

    /// <summary>Converts an offset to a line/character position. The offset is clamped to <c>[0, Length]</c>.</summary>
    /// <param name="offset">Zero-based offset in UTF-16 code units.</param>
    /// <param name="encoding">Unit of the resulting character.</param>
    /// <returns>The position.</returns>
    public LinePosition GetLinePosition(int offset, PositionEncoding encoding = PositionEncoding.Utf16)
    {
        offset = Math.Clamp(offset, 0, _text.Length);
        TextLine line = GetLine(GetLineIndex(offset));
        int effective = Math.Min(offset, line.End);
        int character = effective - line.Start;
        if (encoding != PositionEncoding.Utf16)
        {
            character = CountUnits(line, effective, encoding);
        }

        return new LinePosition(line.LineNumber, character);
    }

    /// <summary>Converts a line/character position to an offset, clamping out-of-range input.</summary>
    /// <remarks>A line beyond the last line yields <see cref="Length"/>; a character beyond the line content yields the end of the content.</remarks>
    /// <param name="position">The position.</param>
    /// <param name="encoding">Unit of <see cref="LinePosition.Character"/>.</param>
    /// <returns>An offset in <c>[0, Length]</c>.</returns>
    public int GetOffset(LinePosition position, PositionEncoding encoding = PositionEncoding.Utf16)
    {
        if (position.Line >= _lineStarts.Length)
        {
            return _text.Length;
        }

        TextLine line = GetLine(position.Line);
        if (encoding == PositionEncoding.Utf16)
        {
            return line.Start + Math.Min(position.Character, line.Length);
        }

        _ = Walk(line, position.Character, encoding, out int offset);
        return offset;
    }

    /// <summary>Converts a position to an offset only if it denotes a real location.</summary>
    /// <param name="position">The position.</param>
    /// <param name="encoding">Unit of <see cref="LinePosition.Character"/>.</param>
    /// <param name="offset">The offset when the method returns <see langword="true"/>; otherwise the clamped offset.</param>
    /// <returns><see langword="false"/> when the line does not exist, the character exceeds the line content, or (for UTF-8/UTF-32) it points inside a code point.</returns>
    public bool TryGetOffset(LinePosition position, PositionEncoding encoding, out int offset)
    {
        if (position.Line >= _lineStarts.Length)
        {
            offset = _text.Length;
            return false;
        }

        TextLine line = GetLine(position.Line);
        if (encoding == PositionEncoding.Utf16)
        {
            bool inRange = position.Character <= line.Length;
            offset = line.Start + Math.Min(position.Character, line.Length);
            return inRange;
        }

        return Walk(line, position.Character, encoding, out offset);
    }

    /// <summary>Converts a span to a line-position span.</summary>
    /// <param name="span">The span (clamped to the text).</param>
    /// <param name="encoding">Unit of the resulting characters.</param>
    /// <returns>The line-position span.</returns>
    public LinePositionSpan GetLinePositionSpan(TextSpan span, PositionEncoding encoding = PositionEncoding.Utf16) =>
        new(GetLinePosition(span.Start, encoding), GetLinePosition(span.End, encoding));

    /// <summary>Converts a line-position span to a text span, clamping out-of-range input. A reversed range yields an empty span at the start.</summary>
    /// <param name="span">The line-position span.</param>
    /// <param name="encoding">Unit of the characters.</param>
    /// <returns>The text span.</returns>
    public TextSpan GetTextSpan(LinePositionSpan span, PositionEncoding encoding = PositionEncoding.Utf16)
    {
        int start = GetOffset(span.Start, encoding);
        int end = Math.Max(start, GetOffset(span.End, encoding));
        return TextSpan.FromBounds(start, end);
    }

    /// <summary>Gets the text covered by a span. The span is clamped to the text.</summary>
    /// <param name="span">The span.</param>
    /// <returns>The substring.</returns>
    public string GetText(TextSpan span)
    {
        int start = Math.Min(span.Start, _text.Length);
        int end = Math.Min(span.End, _text.Length);
        return _text[start..end];
    }

    /// <summary>Returns the full text.</summary>
    /// <returns>The text.</returns>
    public override string ToString() => _text;

    private bool Walk(TextLine line, int targetCharacter, PositionEncoding encoding, out int offset)
    {
        int units = 0;
        int i = line.Start;
        while (i < line.End)
        {
            int chars = CodePointLength(i, line.End);
            int width = UnitWidth(i, chars, encoding);
            if (units + width > targetCharacter)
            {
                offset = i;
                return units == targetCharacter;
            }

            units += width;
            i += chars;
        }

        offset = line.End;
        return units == targetCharacter;
    }

    private int CountUnits(TextLine line, int end, PositionEncoding encoding)
    {
        int units = 0;
        int i = line.Start;
        while (i < end)
        {
            // Pairs are detected against the whole line, so a pair split by 'end' is snapped out below, not mistaken for lone surrogates.
            int chars = CodePointLength(i, line.End);
            if (i + chars > end)
            {
                break;
            }

            units += UnitWidth(i, chars, encoding);
            i += chars;
        }

        return units;
    }

    private int CodePointLength(int index, int limit) =>
        char.IsHighSurrogate(_text[index]) && index + 1 < limit && char.IsLowSurrogate(_text[index + 1]) ? 2 : 1;

    private int UnitWidth(int index, int chars, PositionEncoding encoding)
    {
        if (encoding == PositionEncoding.Utf32)
        {
            return 1;
        }

        if (chars == 2)
        {
            return 4;
        }

        char c = _text[index];
        if (c < 0x80)
        {
            return 1;
        }

        return c < 0x800 ? 2 : 3;
    }
}
