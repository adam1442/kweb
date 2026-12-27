namespace Kweb.Syntax;

/// <summary>A zero-based line and character position. The unit of <see cref="Character"/> depends on a <see cref="PositionEncoding"/>.</summary>
public readonly record struct LinePosition : IComparable<LinePosition>
{
    /// <summary>Initializes a position.</summary>
    /// <param name="line">Zero-based line; must not be negative.</param>
    /// <param name="character">Zero-based character within the line; must not be negative.</param>
    public LinePosition(int line, int character)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(line);
        ArgumentOutOfRangeException.ThrowIfNegative(character);
        Line = line;
        Character = character;
    }

    /// <summary>Gets the zero-based line.</summary>
    public int Line { get; }

    /// <summary>Gets the zero-based character within the line.</summary>
    public int Character { get; }

    /// <summary>Orders positions by line, then character.</summary>
    /// <param name="other">The position to compare with.</param>
    /// <returns>A signed comparison result.</returns>
    public int CompareTo(LinePosition other)
    {
        int byLine = Line.CompareTo(other.Line);
        return byLine != 0 ? byLine : Character.CompareTo(other.Character);
    }

    /// <summary>Determines whether the left position is before the right position.</summary>
    /// <param name="left">Left operand.</param>
    /// <param name="right">Right operand.</param>
    /// <returns>The comparison result.</returns>
    public static bool operator <(LinePosition left, LinePosition right) => left.CompareTo(right) < 0;

    /// <summary>Determines whether the left position is after the right position.</summary>
    /// <param name="left">Left operand.</param>
    /// <param name="right">Right operand.</param>
    /// <returns>The comparison result.</returns>
    public static bool operator >(LinePosition left, LinePosition right) => left.CompareTo(right) > 0;

    /// <summary>Determines whether the left position is before or equal to the right position.</summary>
    /// <param name="left">Left operand.</param>
    /// <param name="right">Right operand.</param>
    /// <returns>The comparison result.</returns>
    public static bool operator <=(LinePosition left, LinePosition right) => left.CompareTo(right) <= 0;

    /// <summary>Determines whether the left position is after or equal to the right position.</summary>
    /// <param name="left">Left operand.</param>
    /// <param name="right">Right operand.</param>
    /// <returns>The comparison result.</returns>
    public static bool operator >=(LinePosition left, LinePosition right) => left.CompareTo(right) >= 0;

    /// <summary>Formats the position as <c>line:character</c> (zero-based).</summary>
    /// <returns>The text form.</returns>
    public override string ToString() => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{Line}:{Character}");
}

/// <summary>A range between two <see cref="LinePosition"/> values (end exclusive).</summary>
/// <param name="Start">Start position.</param>
/// <param name="End">End position.</param>
public readonly record struct LinePositionSpan(LinePosition Start, LinePosition End);
