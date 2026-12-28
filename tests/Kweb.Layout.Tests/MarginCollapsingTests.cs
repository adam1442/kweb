namespace Kweb.Layout.Tests;

public sealed class MarginCollapsingTests
{
    private const string Reset = "<!doctype html><style>body{margin:0}div{margin:0}.c{height:10px}</style>";

    // CSS 2.1 8.3.1: max of positives plus min of negatives.
    [Theory]
    [InlineData(20, 30, 30)]
    [InlineData(30, 20, 30)]
    [InlineData(20, 0, 20)]
    [InlineData(20, -10, 10)]
    [InlineData(-10, 20, 10)]
    [InlineData(-10, -20, -20)]
    [InlineData(-20, -10, -20)]
    [InlineData(0, -10, -10)]
    public void Adjacent_siblings(int bottom, int top, int gap)
    {
        var lay = new Lay($"{Reset}<div id=a class=c style='margin-bottom:{bottom}px'></div><div id=b class=c style='margin-top:{top}px'></div>");
        Assert.Equal($"0 {10 + gap} 800 10", lay.Box("b"));
    }

    [Theory]
    [InlineData("", 30, 30)]
    [InlineData("padding-top:1px", 10, 41)]
    [InlineData("border-top:1px solid", 10, 41)]
    [InlineData("overflow:hidden", 10, 40)]
    [InlineData("display:flow-root", 10, 40)]
    [InlineData("overflow:clip", 30, 30)]
    [InlineData("contain:layout", 10, 40)]
    [InlineData("height:50px", 30, 30)]
    public void Parent_and_first_child(string parent, int parentTop, int childTop)
    {
        var lay = new Lay($"{Reset}<div id=p style='margin-top:10px;{parent}'><div id=c class=c style='margin-top:30px'></div></div>");
        Assert.Equal(parentTop, lay.Geometry.BoundingRect(lay.Element("p")).Y.Round());
        Assert.Equal(childTop, lay.Geometry.BoundingRect(lay.Element("c")).Y.Round());
    }

    [Theory]
    [InlineData("", 10, 40)]
    [InlineData("padding-bottom:1px", 41, 51)]
    [InlineData("border-bottom:1px solid", 41, 51)]
    [InlineData("overflow:hidden", 40, 50)]
    [InlineData("height:10px", 10, 20)]
    [InlineData("min-height:5px", 40, 50)]
    [InlineData("min-height:0", 10, 40)]
    public void Parent_and_last_child(string parent, int height, int nextTop)
    {
        var lay = new Lay($"{Reset}<div id=p style='margin-bottom:10px;{parent}'><div class=c style='margin-bottom:30px'></div></div><div id=n class=c></div>");
        Assert.Equal(height, lay.Geometry.BoundingRect(lay.Element("p")).Height.Round());
        Assert.Equal(nextTop, lay.Geometry.BoundingRect(lay.Element("n")).Y.Round());
    }

    [Theory]
    [InlineData("", 40)]
    [InlineData("height:0", 40)]
    [InlineData("min-height:1px", 61)]
    [InlineData("padding-top:1px", 61)]
    [InlineData("border-top:1px solid", 61)]
    [InlineData("overflow:hidden", 60)]
    public void Empty_blocks(string empty, int nextTop)
    {
        // a(10) | empty margins 20/30 | n: all collapse to 30 when the empty block is self-collapsing.
        var lay = new Lay($"{Reset}<div class=c></div><div id=e style='margin:20px 0 30px;{empty}'></div><div id=n class=c></div>");
        Assert.Equal(nextTop, lay.Geometry.BoundingRect(lay.Element("n")).Y.Round());
        Assert.Equal(30, lay.Geometry.BoundingRect(lay.Element("e")).Y.Round());
    }

    [Fact]
    public void Nested_first_children_and_empty_siblings_share_one_margin()
    {
        var lay = new Lay($"{Reset}<div class=c></div><div id=p><div style='margin:5px 0'></div><div style='margin-top:15px'><div id=c class=c style='margin-top:25px'></div></div></div>");
        Assert.Equal("0 35 800 10", lay.Box("c"));
        Assert.Equal("0 35 800 10", lay.Box("p"));
    }

    [Fact]
    public void Root_margins_do_not_collapse()
    {
        var lay = new Lay("<!doctype html><style>html{margin-top:5px}body{margin:8px}p{margin:16px 0;height:1px}</style><p id=p></p>");
        Assert.Equal("8 21 784 1", lay.Box("p"));
    }

    [Fact]
    public void Clearance_stops_parent_child_collapsing()
    {
        var lay = new Lay($"{Reset}<div style='float:left;width:10px;height:50px'></div><div id=p><div id=c class=c style='clear:left;margin-top:20px'></div></div>");
        Assert.Equal("0 0 800 60", lay.Box("p"));
        Assert.Equal("0 50 800 10", lay.Box("c"));
    }

    [Fact]
    public void Clearance_is_not_applied_when_the_margin_already_clears()
    {
        var lay = new Lay($"{Reset}<div style='float:left;width:10px;height:10px'></div><div class=c></div><div id=c class=c style='clear:left;margin-top:20px'></div>");
        Assert.Equal("0 30 800 10", lay.Box("c"));
    }

    [Fact]
    public void Float_inside_the_parent_forces_clearance_of_a_following_child()
    {
        var lay = new Lay($"{Reset}<div id=p><div id=f style='float:left;width:10px;height:5px'></div><div id=c class=c style='clear:both;margin-top:30px'></div></div>");
        Assert.Equal("0 0 10 5", lay.Box("f"));
        Assert.Equal("0 0 800 15", lay.Box("p"));
        Assert.Equal("0 5 800 10", lay.Box("c"));
    }
}
