using System.Globalization;

#pragma warning disable CA2225 // LayoutUnit is a numeric primitive; named operator alternates add no value.

namespace Kweb.Layout;

/// <summary>
/// Fixed point length in 1/64 CSS px stored in an int32 with saturating arithmetic, following Blink's
/// <c>platform/geometry/layout_unit.h</c> (ADR-0026): conversion from floating point truncates toward zero,
/// <see cref="Round"/> rounds half up, multiplication and division truncate.
/// </summary>
public readonly record struct LayoutUnit : IComparable<LayoutUnit>
{
    private const int Denominator = 64;

    private LayoutUnit(int raw) => RawValue = raw;

    /// <summary>The number of 1/64 px steps.</summary>
    public int RawValue { get; }

    /// <summary>Zero.</summary>
    public static LayoutUnit Zero => default;

    /// <summary>Largest representable length.</summary>
    public static LayoutUnit MaxValue => new(int.MaxValue);

    /// <summary>Smallest representable length.</summary>
    public static LayoutUnit MinValue => new(int.MinValue);

    /// <summary>Creates a value from raw 1/64 steps.</summary>
    /// <param name="raw">Steps.</param>
    /// <returns>The length.</returns>
    public static LayoutUnit FromRaw(int raw) => new(raw);

    /// <summary>Whole pixels, saturating.</summary>
    /// <param name="pixels">Pixels.</param>
    /// <returns>The length.</returns>
    public static LayoutUnit FromInt(int pixels) => new(Saturate((long)pixels * Denominator));

    /// <summary>Truncating conversion (NaN becomes zero, infinities saturate).</summary>
    /// <param name="pixels">Pixels.</param>
    /// <returns>The length.</returns>
    public static LayoutUnit FromDouble(double pixels) => new(Saturate(pixels * Denominator));

    /// <summary>Conversion rounding up to the next 1/64.</summary>
    /// <param name="pixels">Pixels.</param>
    /// <returns>The length.</returns>
    public static LayoutUnit FromDoubleCeil(double pixels) => new(Saturate(Math.Ceiling(pixels * Denominator)));

    /// <summary>The value in pixels.</summary>
    /// <returns>Pixels.</returns>
    public double ToDouble() => RawValue / (double)Denominator;

    /// <summary>Nearest whole pixel, halves toward positive infinity.</summary>
    /// <returns>Pixels.</returns>
    public int Round() => Saturate((long)RawValue + (Denominator / 2)) >> 6;

    /// <summary>Whole pixels, rounding down.</summary>
    /// <returns>Pixels.</returns>
    public int Floor() => RawValue >> 6;

    /// <summary>Whole pixels, rounding up.</summary>
    /// <returns>Pixels.</returns>
    public int Ceiling() => (int)(((long)RawValue + Denominator - 1) >> 6);

    /// <summary>Blink's <c>SnapSizeToPixel</c>: the pixel width of a box of this size at <paramref name="location"/>.</summary>
    /// <param name="location">Position of the box edge.</param>
    /// <returns>Pixels; a size above 4/64 px never snaps to zero.</returns>
    public int SnapSize(LayoutUnit location)
    {
        var fraction = new LayoutUnit(location.RawValue % Denominator);
        int result = (fraction + this).Round() - fraction.Round();
        return result == 0 && Math.Abs(RawValue) > 4 ? Math.Sign(RawValue) : result;
    }

    /// <inheritdoc/>
    public int CompareTo(LayoutUnit other) => RawValue.CompareTo(other.RawValue);

    /// <inheritdoc/>
    public override string ToString() => ToDouble().ToString("0.######", CultureInfo.InvariantCulture);

    /// <summary>The larger value.</summary>
    /// <param name="a">First.</param>
    /// <param name="b">Second.</param>
    /// <returns>The maximum.</returns>
    public static LayoutUnit Max(LayoutUnit a, LayoutUnit b) => a.RawValue >= b.RawValue ? a : b;

    /// <summary>The smaller value.</summary>
    /// <param name="a">First.</param>
    /// <param name="b">Second.</param>
    /// <returns>The minimum.</returns>
    public static LayoutUnit Min(LayoutUnit a, LayoutUnit b) => a.RawValue <= b.RawValue ? a : b;

    /// <summary>Clamps negative values to zero.</summary>
    /// <returns>The value or zero.</returns>
    public LayoutUnit ClampNegativeToZero() => RawValue < 0 ? Zero : this;

    /// <summary>Saturating addition.</summary>
    public static LayoutUnit operator +(LayoutUnit a, LayoutUnit b) => new(Saturate((long)a.RawValue + b.RawValue));

    /// <summary>Saturating subtraction.</summary>
    public static LayoutUnit operator -(LayoutUnit a, LayoutUnit b) => new(Saturate((long)a.RawValue - b.RawValue));

    /// <summary>Saturating negation.</summary>
    public static LayoutUnit operator -(LayoutUnit a) => new(Saturate(-(long)a.RawValue));

    /// <summary>Saturating multiplication, truncating.</summary>
    public static LayoutUnit operator *(LayoutUnit a, LayoutUnit b) => new(Saturate((long)a.RawValue * b.RawValue / Denominator));

    /// <summary>Scales by an integer.</summary>
    public static LayoutUnit operator *(LayoutUnit a, int b) => new(Saturate((long)a.RawValue * b));

    /// <summary>Divides by an integer, truncating toward zero.</summary>
    public static LayoutUnit operator /(LayoutUnit a, int b) => new(a.RawValue / b);

    /// <summary>Ratio division, truncating; division by zero saturates.</summary>
    public static LayoutUnit operator /(LayoutUnit a, LayoutUnit b) => b.RawValue == 0
        ? (a.RawValue >= 0 ? MaxValue : MinValue)
        : new(Saturate((long)a.RawValue * Denominator / b.RawValue));

    /// <summary>Less than.</summary>
    public static bool operator <(LayoutUnit a, LayoutUnit b) => a.RawValue < b.RawValue;

    /// <summary>Greater than.</summary>
    public static bool operator >(LayoutUnit a, LayoutUnit b) => a.RawValue > b.RawValue;

    /// <summary>Less than or equal.</summary>
    public static bool operator <=(LayoutUnit a, LayoutUnit b) => a.RawValue <= b.RawValue;

    /// <summary>Greater than or equal.</summary>
    public static bool operator >=(LayoutUnit a, LayoutUnit b) => a.RawValue >= b.RawValue;

    private static int Saturate(long v) => (int)Math.Clamp(v, int.MinValue, int.MaxValue);

    private static int Saturate(double v) => double.IsNaN(v) ? 0 : v >= int.MaxValue ? int.MaxValue : v <= int.MinValue ? int.MinValue : (int)v;
}
