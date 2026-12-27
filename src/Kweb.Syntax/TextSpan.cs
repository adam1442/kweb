namespace Kweb.Syntax;

/// <summary>An immutable half-open range <c>[Start, End)</c> of UTF-16 code unit offsets in a <see cref="SourceText"/>.</summary>
public readonly record struct TextSpan : IComparable<TextSpan>
{
    /// <summary>Initializes a span from a start offset and a length.</summary>
    /// <param name="start">Zero-based start offset; must not be negative.</param>
    /// <param name="length">Number of UTF-16 code units; must not be negative.</param>
    /// <exception cref="ArgumentOutOfRangeException">An argument is negative or <c>start + length</c> overflows <see cref="int"/>.</exception>
    public TextSpan(int start, int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(start);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        if (start > int.MaxValue - length)
        {
            throw new ArgumentOutOfRangeException(nameof(length), length, "start + length overflows Int32.");
        }

        Start = start;
        Length = length;
    }

    /// <summary>Gets the zero-based start offset (inclusive).</summary>
    public int Start { get; }

    /// <summary>Gets the number of UTF-16 code units covered.</summary>
    public int Length { get; }

    /// <summary>Gets the end offset (exclusive).</summary>
    public int End => Start + Length;

    /// <summary>Gets a value indicating whether the span covers no characters.</summary>
    public bool IsEmpty => Length == 0;

    /// <summary>Creates a span from start (inclusive) and end (exclusive) offsets.</summary>
    /// <param name="start">Start offset.</param>
    /// <param name="end">End offset; must be at least <paramref name="start"/>.</param>
    /// <returns>The span <c>[start, end)</c>.</returns>
    public static TextSpan FromBounds(int start, int end)
    {
        if (end < start)
        {
            throw new ArgumentOutOfRangeException(nameof(end), end, "end must not be less than start.");
        }

        return new TextSpan(start, end - start);
    }

    /// <summary>Determines whether an offset lies inside the span (start inclusive, end exclusive).</summary>
    /// <param name="position">The offset to test.</param>
    /// <returns><see langword="true"/> when <c>Start &lt;= position &lt; End</c>.</returns>
    public bool Contains(int position) => unchecked((uint)(position - Start)) < (uint)Length;

    /// <summary>Determines whether another span lies completely inside this span.</summary>
    /// <param name="other">The span to test.</param>
    /// <returns><see langword="true"/> when <paramref name="other"/> is fully covered.</returns>
    public bool Contains(TextSpan other) => other.Start >= Start && other.End <= End;

    /// <summary>Determines whether the two spans share at least one character.</summary>
    /// <param name="other">The other span.</param>
    /// <returns><see langword="true"/> when the intersection is non-empty.</returns>
    public bool OverlapsWith(TextSpan other) => Math.Max(Start, other.Start) < Math.Min(End, other.End);

    /// <summary>Determines whether the spans overlap or touch (an empty intersection at a shared boundary counts).</summary>
    /// <param name="other">The other span.</param>
    /// <returns><see langword="true"/> when <see cref="Intersection"/> is not <see langword="null"/>.</returns>
    public bool IntersectsWith(TextSpan other) => Math.Max(Start, other.Start) <= Math.Min(End, other.End);

    /// <summary>Computes the intersection of two spans.</summary>
    /// <param name="other">The other span.</param>
    /// <returns>The (possibly empty) intersection, or <see langword="null"/> when the spans are disjoint.</returns>
    public TextSpan? Intersection(TextSpan other)
    {
        int start = Math.Max(Start, other.Start);
        int end = Math.Min(End, other.End);
        return start <= end ? new TextSpan(start, end - start) : null;
    }

    /// <summary>Orders spans by start offset, then by length.</summary>
    /// <param name="other">The span to compare with.</param>
    /// <returns>A signed comparison result.</returns>
    public int CompareTo(TextSpan other)
    {
        int byStart = Start.CompareTo(other.Start);
        return byStart != 0 ? byStart : Length.CompareTo(other.Length);
    }

    /// <summary>Determines whether the left span orders before the right span.</summary>
    /// <param name="left">Left operand.</param>
    /// <param name="right">Right operand.</param>
    /// <returns>The comparison result.</returns>
    public static bool operator <(TextSpan left, TextSpan right) => left.CompareTo(right) < 0;

    /// <summary>Determines whether the left span orders after the right span.</summary>
    /// <param name="left">Left operand.</param>
    /// <param name="right">Right operand.</param>
    /// <returns>The comparison result.</returns>
    public static bool operator >(TextSpan left, TextSpan right) => left.CompareTo(right) > 0;

    /// <summary>Determines whether the left span orders before or equal to the right span.</summary>
    /// <param name="left">Left operand.</param>
    /// <param name="right">Right operand.</param>
    /// <returns>The comparison result.</returns>
    public static bool operator <=(TextSpan left, TextSpan right) => left.CompareTo(right) <= 0;

    /// <summary>Determines whether the left span orders after or equal to the right span.</summary>
    /// <param name="left">Left operand.</param>
    /// <param name="right">Right operand.</param>
    /// <returns>The comparison result.</returns>
    public static bool operator >=(TextSpan left, TextSpan right) => left.CompareTo(right) >= 0;

    /// <summary>Formats the span as <c>[start..end)</c>.</summary>
    /// <returns>The text form.</returns>
    public override string ToString() => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"[{Start}..{End})");
}
