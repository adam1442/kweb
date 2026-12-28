namespace Kweb.Layout.Tests;

public sealed class FloatTests
{
    private static Lay Container(string content) => new(
        "<!doctype html><style>body{margin:0}#c{width:100px;display:flow-root}.l{float:left}.r{float:right}</style><div id=c>" + content + "</div>");

    private static string F(string id, string side, int w, int h) => $"<div id={id} class={side} style='width:{w}px;height:{h}px'></div>";

    // CSS 2.1 9.5.1 rules 1-3: floats stay inside the containing block and do not overlap each other.
    [Fact]
    public void Left_and_right_floats_line_up()
    {
        var lay = Container(F("a", "l", 30, 10) + F("b", "l", 30, 10) + F("x", "r", 20, 10) + F("y", "r", 20, 10));
        Assert.Equal("0 0 30 10", lay.Box("a"));
        Assert.Equal("30 0 30 10", lay.Box("b"));
        Assert.Equal("80 0 20 10", lay.Box("x"));
        Assert.Equal("60 0 20 10", lay.Box("y"));
    }

    // Rule 7: a float that does not fit moves down until it does.
    [Fact]
    public void A_float_that_does_not_fit_moves_below_the_shortest_blocking_float()
    {
        var lay = Container(F("a", "l", 60, 30) + F("b", "r", 30, 10) + F("d", "l", 40, 10));
        Assert.Equal("60 10 40 10", lay.Box("d"));
    }

    // Rules 5 and 6: a float is never higher than an earlier float.
    [Fact]
    public void A_later_float_is_not_higher_than_an_earlier_one()
    {
        var lay = Container(F("a", "l", 60, 10) + F("b", "l", 60, 10) + F("d", "r", 10, 10));
        Assert.Equal("0 10 60 10", lay.Box("b"));
        Assert.Equal("90 10 10 10", lay.Box("d"));
    }

    // Rule 1 and 9: an over-wide float still starts at the edge.
    [Fact]
    public void An_overwide_float_overflows_the_containing_block()
    {
        Assert.Equal("0 0 130 10", Container(F("a", "l", 130, 10)).Box("a"));
        Assert.Equal("-30 0 130 10", Container(F("a", "r", 130, 10)).Box("a"));
    }

    [Fact]
    public void Margins_of_floats_do_not_collapse()
    {
        var lay = Container("<div style='height:10px;margin-bottom:10px'></div><div id=f class=l style='width:10px;height:10px;margin:5px'></div>");
        Assert.Equal("5 25 10 10", lay.Box("f"));
    }

    [Fact]
    public void Clear_on_floats()
    {
        var lay = Container(F("a", "l", 20, 10) + "<div id=b class=l style='clear:left;width:20px;height:10px'></div>");
        Assert.Equal("0 10 20 10", lay.Box("b"));
    }

    [Fact]
    public void Formatting_context_roots_sit_beside_floats_and_move_down_when_too_wide()
    {
        var lay = Container(F("a", "l", 30, 20) + "<div id=b style='overflow:hidden;height:10px'></div><div id=w style='overflow:hidden;width:90px;height:10px'></div>");
        Assert.Equal("30 0 70 10", lay.Box("b"));
        Assert.Equal("0 20 90 10", lay.Box("w"));
    }

    [Fact]
    public void Ordinary_blocks_flow_behind_floats()
    {
        var lay = Container(F("a", "l", 30, 20) + "<div id=b style='height:10px'></div>");
        Assert.Equal("0 0 100 10", lay.Box("b"));
        Assert.Equal("0 0 100 20", lay.Box("c"));
    }

    [Fact]
    public void Auto_width_floats_shrink_to_fit()
    {
        var lay = Container("<div id=f class=l><div style='width:25px;height:5px'></div><div style='width:40px;height:5px'></div></div>");
        Assert.Equal("0 0 40 10", lay.Box("f"));
    }
}
