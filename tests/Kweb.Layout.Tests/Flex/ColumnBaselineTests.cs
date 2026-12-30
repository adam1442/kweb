using Xunit;

namespace Kweb.Layout.Tests.Flex;

/// <summary>
/// Baseline alignment in the cross axis of column containers (ADR-0034). The cross axis of a column container is the
/// inline axis of its items, which has no baselines, so one is synthesized from the border box: as Chromium does it is
/// the line-left border edge for first and last baselines alike (css-align-3 9.1: flex items synthesize from their
/// border edges); a last baseline only moves the group to the cross-end edge of the line. Chromium parity is proven by tests/conformance/cases/flex/baseline-column-*.
/// </summary>
public sealed class ColumnBaselineTests
{
    private const string Items =
        "<div id=a style=\"width:40px;height:30px;margin-left:30px\"></div>" +
        "<div id=b style=\"width:90px;height:30px;margin-right:25px\"></div>" +
        "<div id=c style=\"width:60px;height:30px;margin:0 10px\"></div>";

    private static Lay Column(string align) =>
        new($"<!doctype html><style>body{{margin:0}}</style><div style=\"display:flex;flex-direction:column;width:300px;height:200px;align-items:{align}\">{Items}</div>");

    [Fact]
    public void FirstBaselinesLineUpTheLeftBorderEdges()
    {
        // The largest start margin (30px) decides where the shared baseline is; every border box starts there.
        var lay = Column("baseline");
        Assert.Equal("30 0 40 30", lay.Box("a"));
        Assert.Equal("30 30 90 30", lay.Box("b"));
        Assert.Equal("30 60 60 30", lay.Box("c"));
    }

    [Fact]
    public void LastBaselinesLineUpTheSameEdgeAndPackTheGroupAtTheCrossEnd()
    {
        // The group is 30px (largest left margin) + 115px (b: 90px + 25px margin) wide and flush with the end of the line
        // (300px): the shared left edges are at 300 - 115 = 185px (observed in Chromium, ADR-0034).
        var lay = Column("last baseline");
        Assert.Equal("185 0 40 30", lay.Box("a"));
        Assert.Equal("185 30 90 30", lay.Box("b"));
        Assert.Equal("185 60 60 30", lay.Box("c"));
    }

    [Theory]
    [InlineData("baseline", "60")]
    [InlineData("last baseline", "60")]
    public void BaselineAlignmentWidensTheIntrinsicWidthOfAWrappingColumnContainer(string align, string width)
    {
        // The WPT test css/css-flexbox/intrinsic-size/col-wrap-baseline-001: the first line (items with margins on opposite
        // sides, 10px wide) is 50px wide when baseline aligned, plus the 10px of the item that wraps into a second line.
        var lay = new Lay($"<!doctype html><style>body{{margin:0}}</style><div id=f style=\"display:flex;flex-flow:column wrap;height:100px;width:max-content;align-items:{align}\">" +
                          "<div style=\"width:10px;flex:0 0 40px;margin-left:20px\"></div><div style=\"width:10px;flex:0 0 40px;margin-right:20px\"></div><div style=\"width:10px;flex:0 0 100px\"></div></div>");
        Assert.Equal(width, lay.Box("f").Split(' ')[2]);
    }
}
