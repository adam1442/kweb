using Xunit;

namespace Kweb.Layout.Tests.Flex;

/// <summary>
/// Examples of https://www.w3.org/TR/css-flexbox-1/ (Candidate Recommendation Draft, read on 2026-12-29): the two
/// examples of the "Flex Lines" section and the meaning of the keywords of the <c>flex</c> shorthand (7.1.1).
/// The rendering of an example in the specification has text in the items; here they are empty boxes of fixed height.
/// </summary>
public sealed class SpecExampleTests
{
    private const string Items = "<div class=i id=a>1</div><div class=i id=b>2</div><div class=i id=c>3</div><div class=i id=d>4</div>";

    private static string Page(string item, string container) =>
        $"<!doctype html><style>body{{margin:0}} #f{{display:flex;{container}}} .i{{{item};height:20px;overflow:hidden}}</style><div id=f>{Items}</div>";

    [Fact]
    public void Example_FourButtonsWrapIntoTwoLines()
    {
        // "only three of the items fit onto a single line. They take up 240px, with 60px left over".
        var lay = new Lay(Page("width:80px", "flex-flow:row wrap;width:300px"));
        Assert.Equal("0 0 80 20", lay.Box("a"));
        Assert.Equal("80 0 80 20", lay.Box("b"));
        Assert.Equal("160 0 80 20", lay.Box("c"));
        Assert.Equal("0 20 80 20", lay.Box("d"));
    }

    [Fact]
    public void Example_FlexAutoGrowsTheItemsOfEachLine()
    {
        // "each of the three items on that line will receive 20px of extra width, each ending up 100px wide. The
        // remaining item is on a line of its own and will stretch to the entire width of the line, i.e. 300px."
        var lay = new Lay(Page("width:80px;flex:auto", "flex-flow:row wrap;width:300px"));
        Assert.Equal("0 0 100 20", lay.Box("a"));
        Assert.Equal("100 0 100 20", lay.Box("b"));
        Assert.Equal("200 0 100 20", lay.Box("c"));
        Assert.Equal("0 20 300 20", lay.Box("d"));
    }

    [Theory]
    [InlineData("initial", "100")]
    [InlineData("none", "100")]
    [InlineData("auto", "175")]
    [InlineData("1", "175")]
    [InlineData("2 0 60px", "175")]
    [InlineData("0 0 60px", "60")]
    public void FlexShorthandKeywordsExpandAsTheSpecificationTable(string value, string width)
    {
        // 7.1.1: initial is 0 1 auto, auto is 1 1 auto, none is 0 0 auto, a number n is n 1 0%. Four items of width 100px
        // in 700px: 300px of free space is shared by the growing items (each ends up with 175px), the others keep their size.
        var lay = new Lay(Page("width:100px;flex:" + value, "width:700px"));
        Assert.Equal(new[] { width, width, width, width }, new[] { "a", "b", "c", "d" }.Select(i => lay.Box(i).Split(' ')[2]).ToArray());
    }

    [Theory]
    [InlineData("flex-start", "0 50 100 150")]
    [InlineData("flex-end", "180 230 280 330")]
    [InlineData("center", "90 140 190 240")]
    [InlineData("space-between", "0 110 220 330")]
    [InlineData("space-around", "22.5 117.5 212.5 307.5")]
    [InlineData("space-evenly", "36 122 208 294")]
    public void JustifyContentFigures(string value, string expectedX)
    {
        // 8.2 (the figures of the justify-content values): four 50px items in 380px leave 180px of free space. space-between
        // puts 60px between the items, space-around gives each item 45px (half of it at the ends), space-evenly 36px everywhere.
        var lay = new Lay(Page("width:50px", "width:380px;justify-content:" + value));
        Assert.Equal(expectedX, string.Join(' ', new[] { "a", "b", "c", "d" }.Select(i => lay.Box(i).Split(' ')[0])));
    }

    [Theory]
    [InlineData("flex-start", "0")]
    [InlineData("flex-end", "80")]
    [InlineData("center", "40")]
    public void AlignItemsFigures(string value, string expectedY)
    {
        // 8.3: a 20px high item in a 100px high line sits at the cross-start, the cross-end or the middle.
        var lay = new Lay(Page("width:50px", "width:300px;height:100px;align-items:" + value));
        Assert.Equal(expectedY, lay.Box("a").Split(' ')[1]);
    }

    [Fact]
    public void AlignItemsStretchFillsTheLineOfAnAutoHeightItem()
    {
        // 8.3 stretch: an item with height auto gets the cross size of its line (the definite 100px of the container).
        var lay = new Lay("<!doctype html><style>body{margin:0}</style><div id=c style=\"display:flex;width:300px;height:100px\"><div id=a style=\"width:50px\"></div></div>");
        Assert.Equal("0 0 50 100", lay.Box("a"));
    }

    [Fact]
    public void AutoMarginsAbsorbPositiveFreeSpaceBeforeJustifyContent()
    {
        // 8.1: free space 300px; one auto margin takes all of it (b is pushed to the end), two auto margins share it
        // (150px each) and justify-content has nothing left to distribute.
        var one = new Lay("<!doctype html><style>body{margin:0}</style><div style=\"display:flex;width:400px;justify-content:center\"><div id=a style=\"width:50px;height:10px\"></div><div id=b style=\"width:50px;height:10px;margin-left:auto\"></div></div>");
        Assert.Equal("0 0 50 10", one.Box("a"));
        Assert.Equal("350 0 50 10", one.Box("b"));
        var both = new Lay("<!doctype html><style>body{margin:0}</style><div style=\"display:flex;width:400px\"><div id=a style=\"width:50px;height:10px\"></div><div id=b style=\"width:50px;height:10px;margin:0 auto\"></div></div>");
        Assert.Equal("200 0 50 10", both.Box("b"));
    }

    [Fact]
    public void MarginAutoCentersAnItemInBothAxes()
    {
        // 8.1: the example of centering with margin: auto in a 200x200 flex container.
        var lay = new Lay("<!doctype html><style>body{margin:0}</style><div style=\"display:flex;width:200px;height:200px\"><div id=a style=\"width:50px;height:50px;margin:auto\"></div></div>");
        Assert.Equal("75 75 50 50", lay.Box("a"));
    }

    [Fact]
    public void ResolvingFlexibleLengthsFreezesMinViolationsAndRepeats()
    {
        // 9.7: bases 100 and 100 in 150px. The first pass shrinks both to 75; a (min-width 90) is clamped up, which is a
        // min violation, so it is frozen at 90 and the loop repeats: b takes the remaining 60.
        var lay = new Lay("<!doctype html><style>body{margin:0}</style><div style=\"display:flex;width:150px\"><div id=a style=\"flex:0 1 100px;min-width:90px;height:10px\"></div><div id=b style=\"flex:0 1 100px;min-width:0;height:10px\"></div></div>");
        Assert.Equal("0 0 90 10", lay.Box("a"));
        Assert.Equal("90 0 60 10", lay.Box("b"));
    }

    [Fact]
    public void OrderPlacesItemsInOrderModifiedDocumentOrder()
    {
        // 5.4: items are laid out by ascending order, ties keep document order.
        var lay = new Lay("<!doctype html><style>body{margin:0}</style><div style=\"display:flex;width:300px\"><div id=a style=\"width:50px;height:10px;order:2\"></div><div id=b style=\"width:60px;height:10px\"></div><div id=c style=\"width:70px;height:10px;order:-1\"></div></div>");
        Assert.Equal("0 0 70 10", lay.Box("c"));
        Assert.Equal("70 0 60 10", lay.Box("b"));
        Assert.Equal("130 0 50 10", lay.Box("a"));
    }

    [Fact]
    public void WrapReverseStacksTheLinesFromTheCrossEnd()
    {
        // 5.3: wrap-reverse swaps cross-start and cross-end. Two lines share the free 60px of the 100px container
        // (align-content: normal stretches them to 50px each); the first line is the lower one and its items sit at the cross-start (the bottom).
        var lay = new Lay(Page("width:80px", "width:300px;height:100px;flex-flow:row wrap-reverse"));
        Assert.Equal("0 80 80 20", lay.Box("a"));
        Assert.Equal("0 30 80 20", lay.Box("d"));
    }
}
