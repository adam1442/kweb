using SkiaSharp;

namespace Kweb.Conformance.Compare.Tests;

public class PixelComparerTests
{
    private static readonly SKColor White = SKColors.White;
    private static readonly SKColor Black = SKColors.Black;
    private static readonly Tolerance TextFree = Tolerance.DefaultFor(false);
    private static readonly Tolerance WithText = Tolerance.DefaultFor(true);

    private static PixelBuffer Square(int left) => TestData.Image((x, y) => x >= left && x < left + 10 && y >= 10 && y < 20 ? Black : White);

    [Fact]
    public void Identical_images_have_no_differences()
    {
        PixelResult r = PixelComparer.Compare(Square(10), Square(10), Tolerance.Strict);
        Assert.Equal(0, r.Differing);
        Assert.Equal(0, r.AntiAliasIgnored);
        Assert.Equal(0.0, r.MaxPerceptualDelta);
        Assert.Equal(40 * 30, r.Total);
    }

    [Fact]
    public void One_pixel_shift_of_a_sharp_edge_counts_two_columns()
    {
        PixelResult r = PixelComparer.Compare(Square(10), Square(11), TextFree);
        Assert.Equal(20, r.Differing); // 10 rows x (one column leaving + one column entering)
        Assert.True(r.Fraction > 0.0 && r.Fraction < 0.02);
    }

    [Fact]
    public void Colour_change_is_not_mistaken_for_anti_aliasing()
    {
        PixelBuffer a = TestData.Image((x, y) => x < 10 && y < 10 ? new SKColor(255, 0, 0) : White);
        PixelBuffer b = TestData.Image((x, y) => x < 10 && y < 10 ? new SKColor(0, 0, 255) : White);
        PixelResult r = PixelComparer.Compare(a, b, WithText);
        Assert.Equal(100, r.Differing);
        Assert.Equal(0, r.AntiAliasIgnored);
        Assert.True(r.MaxPerceptualDelta > 0.1);
    }

    private static PixelBuffer Edge(byte grey) => TestData.Image((x, _) => x < 10 ? White : x == 10 ? new SKColor(grey, grey, grey) : Black);

    [Fact]
    public void Anti_aliasing_only_change_is_ignored_when_allowed()
    {
        PixelResult ignored = PixelComparer.Compare(Edge(128), Edge(100), WithText);
        Assert.Equal(0, ignored.Differing);
        Assert.Equal(30, ignored.AntiAliasIgnored);
    }

    [Fact]
    public void Anti_aliasing_change_is_counted_when_not_allowed()
    {
        PixelResult counted = PixelComparer.Compare(Edge(128), Edge(100), TextFree);
        Assert.Equal(30, counted.Differing);
        Assert.Equal(0, counted.AntiAliasIgnored);
    }

    [Theory]
    [InlineData(24, 0)] // exactly the allowed per-channel delta: not a difference
    [InlineData(25, 1)] // one above: counted
    public void Channel_delta_threshold_edge(int delta, int expectedDiffering)
    {
        PixelBuffer a = PixelBuffer.Solid(1, 1, new SKColor(100, 100, 100));
        PixelBuffer b = PixelBuffer.Solid(1, 1, new SKColor((byte)(100 + delta), 100, 100));
        Assert.Equal(expectedDiffering, PixelComparer.Compare(a, b, TextFree).Differing);
    }

    [Fact]
    public void Strict_tolerance_counts_the_smallest_difference()
    {
        PixelBuffer a = PixelBuffer.Solid(1, 1, new SKColor(100, 100, 100));
        PixelBuffer b = PixelBuffer.Solid(1, 1, new SKColor(101, 100, 100));
        Assert.Equal(1, PixelComparer.Compare(a, b, Tolerance.Strict).Differing);
    }

    [Fact]
    public void Yiq_delta_is_a_symmetric_distance_bounded_by_the_published_maximum()
    {
        var c1 = new SKColor(200, 30, 90);
        var c2 = new SKColor(10, 220, 140);
        Assert.Equal(0.0, PixelComparer.Delta(c1, c1));
        Assert.Equal(PixelComparer.Delta(c1, c2), PixelComparer.Delta(c2, c1), 9);
        Assert.InRange(PixelComparer.Delta(c1, c2), 1, PixelComparer.MaxDelta);
        // The paper states 35215 as the maximum; the value derived from the same weights must agree within rounding of the NTSC matrix.
        Assert.InRange(PixelComparer.MaxDelta, 35000, 35400);
    }

    [Fact]
    public void Transparent_pixels_are_compared_on_white()
    {
        Assert.Equal(0.0, PixelComparer.Delta(new SKColor(0, 0, 0, 0), White));
        Assert.True(PixelComparer.Delta(new SKColor(0, 0, 0, 128), White) > 0);
    }

    [Fact]
    public void Different_sizes_are_rejected()
    {
        Assert.Throws<ArgumentException>(() => PixelComparer.Compare(PixelBuffer.Solid(2, 2, White), PixelBuffer.Solid(3, 2, White), TextFree));
    }

    [Fact]
    public void Png_round_trip_preserves_pixels()
    {
        PixelBuffer a = Square(5);
        string dir = TestData.TempDir();
        string path = Path.Combine(dir, "x.png");
        File.WriteAllBytes(path, a.EncodePng());
        PixelBuffer b = PixelBuffer.Decode(path);
        Assert.Equal(0, PixelComparer.Compare(a, b, Tolerance.Strict).Differing);
        Directory.Delete(dir, true);
    }
}
