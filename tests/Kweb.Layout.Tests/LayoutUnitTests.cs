using Kweb.Layout.Text;

namespace Kweb.Layout.Tests;

public sealed class LayoutUnitTests
{
    [Theory]
    [InlineData(1.0, 64)]
    [InlineData(0.01, 0)]
    [InlineData(0.999, 63)]
    [InlineData(-0.999, -63)]
    [InlineData(33.333333, 2133)]
    [InlineData(double.NaN, 0)]
    [InlineData(1e30, int.MaxValue)]
    [InlineData(-1e30, int.MinValue)]
    public void Conversion_truncates_and_saturates(double px, int raw) => Assert.Equal(raw, LayoutUnit.FromDouble(px).RawValue);

    [Theory]
    [InlineData(32, 1, 0, 1)]
    [InlineData(31, 0, 0, 1)]
    [InlineData(-32, 0, -1, 0)]
    [InlineData(-33, -1, -1, 0)]
    [InlineData(65, 1, 1, 2)]
    public void Rounding(int raw, int round, int floor, int ceiling)
    {
        var u = LayoutUnit.FromRaw(raw);
        Assert.Equal((round, floor, ceiling), (u.Round(), u.Floor(), u.Ceiling()));
    }

    [Fact]
    public void Arithmetic_saturates()
    {
        Assert.Equal(LayoutUnit.MaxValue, LayoutUnit.MaxValue + LayoutUnit.FromInt(1));
        Assert.Equal(LayoutUnit.MinValue, LayoutUnit.MinValue - LayoutUnit.FromInt(1));
        Assert.Equal(LayoutUnit.MaxValue, -LayoutUnit.MinValue);
        Assert.Equal(LayoutUnit.MaxValue, LayoutUnit.MaxValue * 2);
        Assert.Equal(LayoutUnit.MaxValue, LayoutUnit.FromInt(1) / LayoutUnit.Zero);
        Assert.Equal(LayoutUnit.FromInt(6), LayoutUnit.FromInt(2) * LayoutUnit.FromInt(3));
        Assert.Equal(21, (LayoutUnit.FromInt(1) / 3).RawValue);
    }

    [Theory]
    [InlineData(10.5, 0.0, 11)]
    [InlineData(10.5, 0.5, 10)]
    [InlineData(0.1, 0.0, 1)]
    public void Snapping_depends_on_the_position(double size, double at, int expected) =>
        Assert.Equal(expected, LayoutUnit.FromDouble(size).SnapSize(LayoutUnit.FromDouble(at)));

    [Fact]
    public void Fake_shaper_is_deterministic()
    {
        var shaper = new FakeTextShaper();
        var font = new FontDescription("any", 16);
        TextMetrics m = shaper.Measure("abcd", font);
        Assert.Equal(LayoutUnit.FromInt(64), m.Advance);
        Assert.Equal(m.Ascent + m.Descent, LayoutUnit.FromInt(16));
        Assert.Equal(m, shaper.Measure("abcd", font));
    }
}

/// <summary>Every character is a square of the font size, baseline at 0.8.</summary>
internal sealed class FakeTextShaper : ITextShaper
{
    public TextMetrics Measure(ReadOnlySpan<char> text, FontDescription font)
    {
        var ascent = LayoutUnit.FromDouble(font.Size * 0.8);
        return new TextMetrics(LayoutUnit.FromDouble(font.Size * text.Length), ascent, LayoutUnit.FromDouble(font.Size) - ascent);
    }
}
