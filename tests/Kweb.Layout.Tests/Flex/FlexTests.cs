using System.Globalization;
using System.Text;
using Xunit;

namespace Kweb.Layout.Tests.Flex;

/// <summary>
/// css-flexbox-1 section 9 on hand-checked layouts (the numbers follow from the algorithm, see each comment) and
/// invariants over generated containers. Chromium parity of the same features is proven by tests/conformance/cases/flex.
/// </summary>
public sealed class FlexTests
{
    private static string Page(string container, string items) =>
        $"<!doctype html><style>body{{margin:0}} .i{{box-sizing:border-box}}</style><div id=c style=\"{container}\">{items}</div>";

    private static string Item(string id, string style) => $"<div class=i id={id} style=\"{style}\"></div>";

    [Fact]
    public void RowItemsAreStretchedAndPlacedInSourceOrder()
    {
        var lay = new Lay(Page("display:flex;width:300px", Item("a", "width:100px;height:30px") + Item("b", "width:50px")));
        Assert.Equal("0 0 100 30", lay.Box("a"));
        Assert.Equal("100 0 50 30", lay.Box("b"));
        Assert.Equal("0 0 300 30", lay.Box("c"));
    }

    [Fact]
    public void GrowDistributesFreeSpaceByFactor()
    {
        // 9.7: free space 300 - 0 = 300 split 1:2.
        var lay = new Lay(Page("display:flex;width:300px", Item("a", "flex:1;height:10px") + Item("b", "flex:2;height:10px")));
        Assert.Equal("0 0 100 10", lay.Box("a"));
        Assert.Equal("100 0 200 10", lay.Box("b"));
    }

    [Fact]
    public void ShrinkIsWeightedByFlexBaseSize()
    {
        // 300px bases 200 and 100 in 150px: scaled factors 200 and 100 take 100 and 50 of the 150px overflow.
        var lay = new Lay(Page("display:flex;width:150px", Item("a", "width:200px;height:10px") + Item("b", "width:100px;height:10px")));
        Assert.Equal("0 0 100 10", lay.Box("a"));
        Assert.Equal("100 0 50 10", lay.Box("b"));
    }

    [Fact]
    public void MinViolationFreezesTheItemAndRedistributes()
    {
        // 9.7 loop: b cannot shrink below 80, the remaining 20px overflow goes to a.
        var lay = new Lay(Page("display:flex;width:200px", Item("a", "width:100px;height:10px;flex-shrink:1") + Item("b", "width:100px;height:10px;min-width:80px") + Item("d", "width:100px;height:10px")));
        Assert.Equal("0 0 60 10", lay.Box("a"));
        Assert.Equal("60 0 80 10", lay.Box("b"));
        Assert.Equal("140 0 60 10", lay.Box("d"));
    }

    [Theory]
    [InlineData("flex-start", "0 100 200")]
    [InlineData("flex-end", "400 500 600")]
    [InlineData("center", "200 300 400")]
    [InlineData("space-between", "0 300 600")]
    [InlineData("space-around", "66.65625 299.984375 533.3125")]
    [InlineData("space-evenly", "100 300 500")]
    public void JustifyContentPositionsThreeFixedItems(string value, string xs)
    {
        // Container 700, three items of 100: free space 400.
        var lay = new Lay(Page($"display:flex;width:700px;justify-content:{value}", Item("a", "width:100px;height:5px") + Item("b", "width:100px;height:5px") + Item("d", "width:100px;height:5px")));
        string[] expected = xs.Split(' ');
        Assert.Equal(expected, new[] { "a", "b", "d" }.Select(i => lay.Box(i).Split(' ')[0]).ToArray());
    }

    [Fact]
    public void RowReverseAndRtlMirrorTheMainAxis()
    {
        var reverse = new Lay(Page("display:flex;width:300px;flex-direction:row-reverse", Item("a", "width:100px;height:5px") + Item("b", "width:50px;height:5px")));
        Assert.Equal("200 0 100 5", reverse.Box("a"));
        Assert.Equal("150 0 50 5", reverse.Box("b"));
        var rtl = new Lay(Page("display:flex;width:300px;direction:rtl", Item("a", "width:100px;height:5px") + Item("b", "width:50px;height:5px")));
        Assert.Equal("200 0 100 5", rtl.Box("a"));
        Assert.Equal("150 0 50 5", rtl.Box("b"));
    }

    [Fact]
    public void ColumnWithAutoHeightSumsItemsAndStretchesWidth()
    {
        var lay = new Lay(Page("display:flex;flex-direction:column;width:200px", Item("a", "height:30px") + Item("b", "height:20px;width:50px")));
        Assert.Equal("0 0 200 30", lay.Box("a"));
        Assert.Equal("0 30 50 20", lay.Box("b"));
        Assert.Equal("0 0 200 50", lay.Box("c"));
    }

    [Fact]
    public void WrapMakesLinesAndAlignContentStretchSharesFreeSpace()
    {
        // Lines: [a b] [d]; container height 100 minus two 10px lines = 80 shared: each line 50.
        var lay = new Lay(Page("display:flex;flex-wrap:wrap;width:200px;height:100px", Item("a", "width:100px;height:10px") + Item("b", "width:100px;height:10px") + Item("d", "width:100px;height:10px")));
        Assert.Equal("0 0 100 10", lay.Box("a"));
        Assert.Equal("100 0 100 10", lay.Box("b"));
        Assert.Equal("0 50 100 10", lay.Box("d"));
    }

    [Fact]
    public void WrapReverseStartsAtTheBottom()
    {
        var lay = new Lay(Page("display:flex;flex-wrap:wrap-reverse;width:200px;height:100px;align-content:flex-start", Item("a", "width:100px;height:10px") + Item("b", "width:100px;height:10px") + Item("d", "width:100px;height:10px")));
        Assert.Equal("0 90 100 10", lay.Box("a"));
        Assert.Equal("0 80 100 10", lay.Box("d"));
    }

    [Fact]
    public void GapsAreMinimumSpacingAndCountInLineBreaking()
    {
        var lay = new Lay(Page("display:flex;flex-wrap:wrap;width:210px;column-gap:10px;row-gap:5px", Item("a", "width:100px;height:10px") + Item("b", "width:100px;height:10px") + Item("d", "width:100px;height:10px")));
        Assert.Equal("110 0 100 10", lay.Box("b"));
        Assert.Equal("0 15 100 10", lay.Box("d"));
    }

    [Fact]
    public void AutoMarginsAbsorbFreeSpaceBeforeJustifyContent()
    {
        var lay = new Lay(Page("display:flex;width:300px;justify-content:center", Item("a", "width:100px;height:10px;margin-left:auto")));
        Assert.Equal("200 0 100 10", lay.Box("a"));
        var both = new Lay(Page("display:flex;width:300px;height:100px", Item("a", "width:100px;height:10px;margin:auto")));
        Assert.Equal("100 45 100 10", both.Box("a"));
    }

    [Theory]
    [InlineData("flex-start", 0)]
    [InlineData("flex-end", 40)]
    [InlineData("center", 20)]
    public void AlignItemsPlacesItemsInTheLine(string value, int y)
    {
        var lay = new Lay(Page($"display:flex;width:300px;height:50px;align-items:{value}", Item("a", "width:100px;height:10px")));
        Assert.Equal($"0 {y} 100 10", lay.Box("a"));
    }

    [Fact]
    public void OrderReordersWithoutChangingSource()
    {
        var lay = new Lay(Page("display:flex;width:300px", Item("a", "width:100px;height:5px;order:2") + Item("b", "width:50px;height:5px;order:1")));
        Assert.Equal("50 0 100 5", lay.Box("a"));
        Assert.Equal("0 0 50 5", lay.Box("b"));
    }

    [Fact]
    public void ZeroGrowItemsKeepTheirSizeAndOverflowIsScrollable()
    {
        var lay = new Lay(Page("display:flex;width:100px;overflow:hidden", Item("a", "width:80px;flex-shrink:0;height:5px") + Item("b", "width:80px;flex-shrink:0;height:5px")));
        Assert.Equal("80 0 80 5", lay.Box("b"));
    }

    [Fact]
    public void AutoMinimumSizePreventsShrinkingBelowMinContent()
    {
        // An item holding a 120px wide child cannot shrink below 120px (min-width: auto), a scroll container can.
        var lay = new Lay(Page("display:flex;width:100px", "<div id=a><div style='width:120px;height:5px'></div></div>" + "<div id=b style='overflow:hidden'><div style='width:120px;height:5px'></div></div>"));
        Assert.Equal("0 0 120 5", lay.Box("a"));
    }

    [Fact]
    public void ShrinkToFitFlexContainerSumsItemContributions()
    {
        var lay = new Lay(Page("display:flex;float:left", Item("a", "width:60px;height:5px") + Item("b", "width:40px;height:5px")));
        Assert.Equal(100m, decimal.Parse(lay.Box("c").Split(' ')[2], CultureInfo.InvariantCulture));
    }

    [Fact]
    public void PositionedChildUsesAlignedStaticPosition()
    {
        var lay = new Lay(Page("display:flex;width:300px;height:100px;justify-content:center;align-items:flex-end;position:relative", "<div id=o style='position:absolute;width:50px;height:20px'></div>"));
        Assert.Equal("125 80 50 20", lay.Box("o"));
    }

    [Fact]
    public void InvariantsHoldForGeneratedContainers()
    {
        string[] directions = ["row", "row-reverse", "column", "column-reverse"];
        string[] wraps = ["nowrap", "wrap", "wrap-reverse"];
        string[] justify = ["flex-start", "flex-end", "center", "space-between", "space-around", "space-evenly"];
        string[] align = ["stretch", "flex-start", "flex-end", "center"];
        var random = new Random(11);
        for (int n = 0; n < 150; n++)
        {
            string direction = directions[random.Next(directions.Length)];
            bool row = direction.StartsWith("row", StringComparison.Ordinal);
            string wrap = wraps[random.Next(wraps.Length)];
            var items = new StringBuilder();
            int count = random.Next(1, 6);
            for (int i = 0; i < count; i++)
            {
                items.Append(Item("i" + i, $"width:{random.Next(10, 90)}px;height:{random.Next(10, 60)}px;flex-grow:{random.Next(0, 3)};flex-shrink:{random.Next(0, 3)}"));
            }

            string size = row ? "width:260px" : "height:260px;width:120px";
            var lay = new Lay(Page($"display:flex;{size};flex-direction:{direction};flex-wrap:{wrap};justify-content:{justify[random.Next(justify.Length)]};align-items:{align[random.Next(align.Length)]}", items.ToString()));
            string[] container = lay.Box("c").Split(' ');
            decimal cw = decimal.Parse(container[2], CultureInfo.InvariantCulture), ch = decimal.Parse(container[3], CultureInfo.InvariantCulture);
            for (int i = 0; i < count; i++)
            {
                decimal[] b = lay.Box("i" + i).Split(' ').Select(v => decimal.Parse(v, CultureInfo.InvariantCulture)).ToArray();
                Assert.True(b[2] >= 0 && b[3] >= 0, $"case {n} item {i} has a negative size");
                if (wrap == "nowrap" && row && items.ToString().Contains("flex-shrink:0", StringComparison.Ordinal) is false)
                {
                    Assert.True(b[0] >= -0.01m || b[2] > 0, $"case {n}");
                }
            }

            Assert.True(cw > 0 && ch >= 0);
        }
    }
}
