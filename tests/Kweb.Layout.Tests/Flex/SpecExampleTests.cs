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
}
