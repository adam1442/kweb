using Kweb.Syntax;

namespace Kweb.Syntax.Tests;

public class TextSpanTests
{
    [Fact]
    public void Constructor_RejectsNegativeAndOverflowingValues()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextSpan(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextSpan(0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextSpan(int.MaxValue, 1));
    }

    [Fact]
    public void FromBounds_ComputesLengthAndRejectsReversedBounds()
    {
        TextSpan span = TextSpan.FromBounds(3, 8);
        Assert.Equal(3, span.Start);
        Assert.Equal(5, span.Length);
        Assert.Equal(8, span.End);
        Assert.Throws<ArgumentOutOfRangeException>(() => TextSpan.FromBounds(5, 4));
    }

    [Fact]
    public void Contains_IsStartInclusiveEndExclusive()
    {
        var span = new TextSpan(2, 3);
        Assert.False(span.Contains(1));
        Assert.True(span.Contains(2));
        Assert.True(span.Contains(4));
        Assert.False(span.Contains(5));
        Assert.False(new TextSpan(2, 0).Contains(2));
    }

    [Fact]
    public void ContainsSpan_RequiresFullCoverage()
    {
        var outer = new TextSpan(2, 6);
        Assert.True(outer.Contains(new TextSpan(2, 6)));
        Assert.True(outer.Contains(new TextSpan(4, 0)));
        Assert.False(outer.Contains(new TextSpan(1, 3)));
        Assert.False(outer.Contains(new TextSpan(6, 3)));
    }

    [Fact]
    public void OverlapAndIntersection_DistinguishTouchingFromOverlapping()
    {
        var a = new TextSpan(0, 5);
        var touching = new TextSpan(5, 2);
        var overlapping = new TextSpan(3, 4);
        var disjoint = new TextSpan(6, 1);

        Assert.False(a.OverlapsWith(touching));
        Assert.True(a.IntersectsWith(touching));
        Assert.Equal(new TextSpan(5, 0), a.Intersection(touching));
        Assert.True(a.OverlapsWith(overlapping));
        Assert.Equal(new TextSpan(3, 2), a.Intersection(overlapping));
        Assert.False(a.IntersectsWith(disjoint));
        Assert.Null(a.Intersection(disjoint));
    }

    [Fact]
    public void Ordering_SortsByStartThenLength()
    {
        TextSpan[] spans = [new(5, 1), new(2, 9), new(2, 3), new(0, 0)];
        Array.Sort(spans);
        Assert.Equal([new TextSpan(0, 0), new TextSpan(2, 3), new TextSpan(2, 9), new TextSpan(5, 1)], spans);
        Assert.True(new TextSpan(1, 1) < new TextSpan(2, 0));
        Assert.True(new TextSpan(2, 1) > new TextSpan(2, 0));
        Assert.True(new TextSpan(2, 1) <= new TextSpan(2, 1));
        Assert.True(new TextSpan(2, 1) >= new TextSpan(2, 1));
    }

    [Fact]
    public void ToString_UsesHalfOpenNotation()
    {
        Assert.Equal("[2..5)", new TextSpan(2, 3).ToString());
    }
}
