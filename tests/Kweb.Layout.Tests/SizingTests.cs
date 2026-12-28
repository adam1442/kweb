namespace Kweb.Layout.Tests;

public sealed class SizingTests
{
    private static string Box(string style, string inner = "", string parent = "width:400px")
    {
        var lay = new Lay($"<!doctype html><style>body{{margin:0}}</style><div style='{parent}'><div id=t style='{style}'>{inner}</div></div>");
        return lay.Box("t");
    }

    private const string Items = "<div style='float:left;width:60px;height:10px'></div><div style='float:left;width:90px;height:10px'></div>";

    [Theory]
    [InlineData("height:10px", "0 0 400 10")]
    [InlineData("width:50%;height:10px", "0 0 200 10")]
    [InlineData("width:calc(50% - 20px);height:10px", "0 0 180 10")]
    [InlineData("width:100px;height:10px;margin:0 auto", "150 0 100 10")]
    [InlineData("width:100px;height:10px;margin-left:auto", "300 0 100 10")]
    [InlineData("width:500px;height:10px;margin:0 auto", "0 0 500 10")]
    [InlineData("height:10px;max-width:100px;margin:0 auto", "150 0 100 10")]
    [InlineData("width:10px;min-width:40px;max-width:20px;height:10px", "0 0 40 10")]
    [InlineData("width:100px;height:10px;padding:10%;border:2px solid", "0 0 184 94")]
    [InlineData("width:100px;height:50px;padding:10px;box-sizing:border-box", "0 0 100 50")]
    [InlineData("width:10px;height:50px;padding:20px;box-sizing:border-box", "0 0 40 50")]
    [InlineData("height:10px;margin:0 30px 0 20px", "20 0 350 10")]
    [InlineData("width:100px;aspect-ratio:2", "0 0 100 50")]
    [InlineData("height:100px;aspect-ratio:3/2", "0 0 150 100")]
    [InlineData("width:100px;aspect-ratio:1;box-sizing:border-box;padding:10px", "0 0 100 100")]
    [InlineData("width:100px;aspect-ratio:auto 2/1;padding:10px", "0 0 120 70")]
    [InlineData("height:50%", "0 0 400 0")]
    public void Widths_and_heights(string style, string expected) => Assert.Equal(expected, Box(style));

    [Theory]
    [InlineData("width:min-content", "0 0 90 20")]
    [InlineData("width:max-content", "0 0 150 10")]
    [InlineData("width:fit-content", "0 0 150 10")]
    [InlineData("width:stretch;margin:0 10px", "10 0 380 10")]
    [InlineData("float:left", "0 0 150 10")]
    [InlineData("position:absolute", "0 0 150 10")]
    public void Intrinsic_keywords(string style, string expected) => Assert.Equal(expected, Box(style + ";overflow:hidden", Items));

    [Theory]
    [InlineData("height:50%", "0 0 400 100")]
    [InlineData("height:50%;min-height:150px", "0 0 400 150")]
    [InlineData("max-height:10%;height:100px", "0 0 400 20")]
    [InlineData("height:stretch;margin:10px 0", "0 10 400 180")]
    public void Percentages_of_a_definite_height(string style, string expected) => Assert.Equal(expected, Box(style, parent: "width:400px;height:200px;display:flow-root"));

    [Fact]
    public void Aspect_ratio_grows_to_its_content_unless_it_scrolls()
    {
        const string Tall = "<div style='height:80px'></div>";
        Assert.Equal("0 0 100 80", Box("width:100px;aspect-ratio:2", Tall));
        Assert.Equal("0 0 100 50", Box("width:100px;aspect-ratio:2;overflow:hidden", Tall));
    }

    [Fact]
    public void Rtl_over_constrained_blocks_stick_to_the_right() => Assert.Equal("300 0 100 10", Box("width:100px;height:10px", parent: "width:400px;direction:rtl"));

    [Fact]
    public void Replaced_elements_keep_their_ratio()
    {
        var lay = new Lay("<!doctype html><style>body{margin:0}canvas,iframe{display:block;border:0}</style><canvas id=a></canvas><canvas id=b style='width:100px'></canvas><canvas id=c style='max-width:60px'></canvas><iframe id=d></iframe>");
        Assert.Equal("0 0 300 150", lay.Box("a"));
        Assert.Equal("0 150 100 50", lay.Box("b"));
        Assert.Equal("0 200 60 30", lay.Box("c"));
        Assert.Equal("0 230 300 150", lay.Box("d"));
    }
}
