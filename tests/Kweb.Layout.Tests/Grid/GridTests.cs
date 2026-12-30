using Xunit;

namespace Kweb.Layout.Tests.Grid;

/// <summary>
/// css-grid-1 on hand-computed layouts: every expected number follows from the algorithm (see the comment of each test).
/// Chromium parity of the same features is proven by tests/conformance/cases/grid.
/// </summary>
public sealed class GridTests
{
    private static string Page(string container, string items) =>
        $"<!doctype html><style>body{{margin:0}} .i{{box-sizing:border-box}}</style><div id=c style=\"{container}\">{items}</div>";

    private static string Item(string id, string style = "") => $"<div class=i id={id} style=\"height:10px;{style}\"></div>";

    [Fact]
    public void FlexibleTracksShareTheLeftoverSpace()
    {
        // 11.7.1: leftover 400 - 100 = 300, flex factor sum 3, 1fr = 100.
        var lay = new Lay(Page("display:grid;width:400px;grid-template-columns:100px 1fr 2fr", Item("a") + Item("b") + Item("d")));
        Assert.Equal("0 0 100 10", lay.Box("a"));
        Assert.Equal("100 0 100 10", lay.Box("b"));
        Assert.Equal("200 0 200 10", lay.Box("d"));
    }

    [Fact]
    public void AutoFillCreatesAsManyTracksAsFit()
    {
        // 7.2.3.2: floor(350 / 100) = 3 repetitions, the fourth item starts a new row.
        var lay = new Lay(Page("display:grid;width:350px;grid-template-columns:repeat(auto-fill,100px)", Item("a") + Item("b") + Item("d") + Item("e")));
        Assert.Equal("200 0 100 10", lay.Box("d"));
        Assert.Equal("0 10 100 10", lay.Box("e"));
    }

    [Fact]
    public void AutoFitCollapsesEmptyTracks()
    {
        // 4 repetitions fit, the two empty ones collapse, the two 1fr tracks share 400px.
        var lay = new Lay(Page("display:grid;width:400px;grid-template-columns:repeat(auto-fit,minmax(100px,1fr))", Item("a") + Item("b")));
        Assert.Equal("0 0 200 10", lay.Box("a"));
        Assert.Equal("200 0 200 10", lay.Box("b"));
    }

    [Fact]
    public void RepeatedLineNamesAreNumberedPerOccurrence()
    {
        // 7.2.3.1 and 8.1.1: repeat(2, [a] 50px [b]) has the lines 1 [a], 2 [b a], 3 [b]; "a 2" is line 2 and "b 2" is line 3.
        var lay = new Lay(Page("display:grid;width:200px;grid-template-columns:repeat(2, [a] 50px [b])",
            Item("x", "grid-column:a 2 / b 2") + Item("y", "grid-column:a 2 / span 1")));
        Assert.Equal("50 0 50 10", lay.Box("x"));
        Assert.Equal("50 10 50 10", lay.Box("y"));
    }

    [Fact]
    public void GuttersAreSubtractedBeforeTheFlexFractionIsFound()
    {
        // 11.7.1 (find the size of an fr): leftover = 400 - 2 * 20 of gutters = 360, three 1fr tracks of 120.
        var lay = new Lay(Page("display:grid;width:400px;column-gap:20px;grid-template-columns:repeat(3, 1fr)", Item("a") + Item("b") + Item("d")));
        Assert.Equal("0 0 120 10", lay.Box("a"));
        Assert.Equal("140 0 120 10", lay.Box("b"));
        Assert.Equal("280 0 120 10", lay.Box("d"));
    }

    [Fact]
    public void PositionedChildrenOfAPositionedGridContainerFillTheirGridArea()
    {
        // 9.2: the containing block is the grid area bounded by the named lines; an auto line is the padding edge, a line outside the
        // implicit grid is treated as auto and creates no track. Padding box: 420 x 120 (content 400 x 100, padding 10).
        const string fill = "position:absolute;width:100%;height:100%;";
        var lay = new Lay(Page("display:grid;position:relative;width:400px;padding:10px;grid-template-columns:100px 100px;grid-template-rows:50px 50px",
            Item("p", fill + "grid-column:2 / 3;grid-row:1 / 2") + Item("q", fill) + Item("r", fill + "grid-column:2 / 9;grid-row:2 / 3")));
        Assert.Equal("110 10 100 50", lay.Box("p"));
        Assert.Equal("0 0 420 120", lay.Box("q"));
        Assert.Equal("110 60 310 50", lay.Box("r"));
    }

    [Fact]
    public void AutoFillKeepsEmptyTracks()
    {
        var lay = new Lay(Page("display:grid;width:400px;grid-template-columns:repeat(auto-fill,minmax(100px,1fr))", Item("a") + Item("b")));
        Assert.Equal("0 0 100 10", lay.Box("a"));
        Assert.Equal("100 0 100 10", lay.Box("b"));
    }

    [Fact]
    public void NamedAreasPlaceItems()
    {
        var lay = new Lay(Page(
            "display:grid;width:300px;grid-template-areas:'h h' 's m';grid-template-columns:100px 1fr;grid-template-rows:20px 30px",
            "<div class=i id=h style=\"grid-area:h\"></div><div class=i id=s style=\"grid-area:s\"></div><div class=i id=m style=\"grid-area:m\"></div>"));
        Assert.Equal("0 0 300 20", lay.Box("h"));
        Assert.Equal("0 20 100 30", lay.Box("s"));
        Assert.Equal("100 20 200 30", lay.Box("m"));
    }

    [Theory]
    [InlineData("row", "100 10 50 10")]
    [InlineData("row dense", "100 0 50 10")]
    public void DensePackingBackfillsHoles(string flow, string expected)
    {
        // 8.5: a (2 columns) and b (2 columns) do not share a row of 3 columns; c fills the hole only with dense packing.
        var lay = new Lay(Page($"display:grid;width:150px;grid-template-columns:repeat(3,50px);grid-auto-flow:{flow}",
            Item("a", "grid-column:span 2") + Item("b", "grid-column:span 2") + Item("d")));
        Assert.Equal("0 0 100 10", lay.Box("a"));
        Assert.Equal("0 10 100 10", lay.Box("b"));
        Assert.Equal(expected, lay.Box("d"));
    }

    [Fact]
    public void GapsSeparateTracks()
    {
        var lay = new Lay(Page("display:grid;grid-template-columns:50px 50px;column-gap:10px;row-gap:5px", Item("a") + Item("b") + Item("d")));
        Assert.Equal("60 0 50 10", lay.Box("b"));
        Assert.Equal("0 15 50 10", lay.Box("d"));
    }

    [Fact]
    public void SpanningItemGrowsIntrinsicTracksThenAutoTracksStretch()
    {
        // 11.5.1 and 11.8: columns 80 and 40 grow by 40 each to hold the 200px item, then 100px of free space is split equally.
        var lay = new Lay(Page("display:grid;width:300px;grid-template-columns:auto auto",
            Item("a", "width:80px") + Item("b", "width:40px") + Item("w", "width:200px;grid-column:1 / 3")));
        Assert.Equal("0 0 80 10", lay.Box("a"));
        Assert.Equal("170 0 40 10", lay.Box("b"));
        Assert.Equal("0 10 200 10", lay.Box("w"));
    }

    [Fact]
    public void AutomaticMinimumKeepsFlexibleTracksFromShrinkingBelowContent()
    {
        // 6.6 and 11.7.1: 1fr cannot be smaller than its 150px item, so the first track is inflexible and the second gets nothing.
        var lay = new Lay(Page("display:grid;width:100px;grid-template-columns:1fr 1fr", Item("a", "width:150px") + Item("b")));
        Assert.Equal("150 0 0 10", lay.Box("b"));
    }

    [Fact]
    public void JustifyContentCentersTheTracks()
    {
        var lay = new Lay(Page("display:grid;width:400px;grid-template-columns:100px 100px;justify-content:center", Item("a") + Item("b")));
        Assert.Equal("100 0 100 10", lay.Box("a"));
        Assert.Equal("200 0 100 10", lay.Box("b"));
    }

    [Fact]
    public void RightToLeftReversesTheColumns()
    {
        var lay = new Lay(Page("display:grid;direction:rtl;width:300px;grid-template-columns:100px 100px", Item("a") + Item("b")));
        Assert.Equal("200 0 100 10", lay.Box("a"));
        Assert.Equal("100 0 100 10", lay.Box("b"));
    }

    [Fact]
    public void AlignItemsCentersInTheArea()
    {
        var lay = new Lay(Page("display:grid;grid-template-columns:100px;grid-template-rows:100px;align-items:center", Item("a", "width:20px")));
        Assert.Equal("0 45 20 10", lay.Box("a"));
    }

    [Fact]
    public void LinesCanBeNumberedNegativeAndSpanned()
    {
        var lay = new Lay(Page("display:grid;grid-template-columns:repeat(4,50px)",
            Item("a", "grid-column:2 / span 2") + Item("b", "grid-column:-2")));
        Assert.Equal("50 0 100 10", lay.Box("a"));
        Assert.Equal("150 0 50 10", lay.Box("b"));
    }

    [Fact]
    public void NamedLinesResolveByName()
    {
        var lay = new Lay(Page("display:grid;grid-template-columns:[start] 100px [mid] 100px [end]",
            Item("a", "grid-column:mid / end") + Item("b", "grid-column:start / mid")));
        Assert.Equal("100 0 100 10", lay.Box("a"));

        // b has a definite column but an automatic row; its column is before the cursor of a, so sparse packing starts a new row (8.5).
        Assert.Equal("0 10 100 10", lay.Box("b"));
    }

    [Fact]
    public void PercentageTracksResolveAgainstTheContainer()
    {
        var lay = new Lay(Page("display:grid;width:400px;grid-template-columns:25% 75%", Item("a") + Item("b")));
        Assert.Equal("100 0 300 10", lay.Box("b"));
    }

    [Fact]
    public void InlineGridShrinksToItsTracks()
    {
        var lay = new Lay(Page("display:inline-grid;grid-template-columns:50px auto", Item("a", "width:50px") + Item("b", "width:30px")), shaper: new FakeTextShaper());
        Assert.Equal("80", lay.Box("c").Split(' ')[2]);
    }

    [Fact]
    public void AutoMarginsAbsorbTheFreeSpace()
    {
        var lay = new Lay(Page("display:grid;grid-template-columns:100px", Item("a", "width:40px;margin-left:auto")));
        Assert.Equal("60 0 40 10", lay.Box("a"));
    }

    [Fact]
    public void ExplicitRowsAndImplicitRowsUseAutoRows()
    {
        var lay = new Lay(Page("display:grid;grid-template-columns:50px;grid-template-rows:20px;grid-auto-rows:30px", Item("a", "height:auto") + Item("b", "height:auto")));
        Assert.Equal("0 20 50 30", lay.Box("b"));
        Assert.Equal("0 0 800 50", lay.Box("c"));
    }

    [Fact]
    public void ColumnFlowFillsColumnsFirst()
    {
        var lay = new Lay(Page("display:grid;grid-template-rows:10px 10px;grid-auto-flow:column;grid-auto-columns:40px", Item("a") + Item("b") + Item("d")));
        Assert.Equal("0 10 40 10", lay.Box("b"));
        Assert.Equal("40 0 40 10", lay.Box("d"));
    }

    [Fact]
    public void SubgridIsReportedAndTreatedAsNone()
    {
        var lay = new Lay(Page("display:grid;width:100px;grid-template-columns:subgrid", Item("a")));
        Assert.Equal("0 0 100 10", lay.Box("a"));
        Assert.Contains("KWEB2310:subgrid-not-supported", lay.Tree.Diagnostics);
    }

    [Fact]
    public void SpanningItemsFinishGrowthLimitsOfEarlierSpans()
    {
        // 11.5.1: the span-2 item leaves 25px tracks with finite growth limits, so the span-3 item (200px) is accommodated "beyond
        // limits" equally: 30 + 25 + 25 = 80, 120px more, 40 each: 70, 65, 65.
        var lay = new Lay(Page("display:grid;width:200px;grid-template-columns:auto auto auto",
            Item("a", "width:30px;grid-column:1") + Item("b", "width:50px;grid-column:2 / 4") + Item("w", "width:200px;grid-column:1 / 4")));
        Assert.Equal("70 0 50 10", lay.Box("b"));
    }

    [Fact]
    public void PercentageRowGapResolvesAgainstTheFirstPassHeight()
    {
        // Blink: rows 20 + 20 = 40 and a first-pass gap of 5px give 45; the gap then is 5px + 2% of 45 (the container stays 45 high).
        var lay = new Lay(Page("display:grid;grid-template-columns:100px;row-gap:calc(5px + 2%)", Item("a", "height:20px") + Item("b", "height:20px")));
        Assert.Equal("0 25.890625 100 20", lay.Box("b"));
        Assert.Equal("0 0 800 45", lay.Box("c"));
    }

    [Fact]
    public void AspectRatioItemsFollowTheirStretchedAxis()
    {
        // 150x70 cells. Both axes stretched explicitly: the area is filled and the ratio is ignored. Normal inline alignment next to an
        // explicit block stretch behaves as start: height 70, width 70 * 3 = 210 (observed in Chromium, tests/conformance grid.normal-replaced-like-start).
        var lay = new Lay(Page("display:grid;width:400px;grid-template-columns:150px 150px;grid-template-rows:70px 70px",
            Item("a", "height:auto;aspect-ratio:2") + Item("b", "height:auto;aspect-ratio:1;width:40px")
            + Item("d", "height:auto;aspect-ratio:1;justify-self:stretch;align-self:stretch") + Item("e", "height:auto;aspect-ratio:3;align-self:stretch")));
        Assert.Equal("0 0 150 75", lay.Box("a"));
        Assert.Equal("150 0 40 40", lay.Box("b"));
        Assert.Equal("0 70 150 70", lay.Box("d"));
        Assert.Equal("150 70 210 70", lay.Box("e"));
    }

    [Fact]
    public void RightToLeftOverflowTowardsTheInlineStartSideIsScrollable()
    {
        // 150px wide rtl container, tracks of 100px: the second column sits at x = -50, so scrollWidth is 200 (Chromium: grid.rtl-overflow).
        var lay = new Lay(Page("display:grid;direction:rtl;width:150px;grid-template-columns:100px 100px", Item("a") + Item("b")));
        Assert.Equal("50 0 100 10", lay.Box("a"));
        Assert.Equal("-50 0 100 10", lay.Box("b"));
        Assert.Equal(200, lay.Geometry.ScrollSizeRaw(lay.Element("c")).Width.ToDouble());
    }

    [Fact]
    public void AutomaticMinimumIsClampedByAFixedMaximumTrack()
    {
        // 6.6: the item spans only a track with a fixed maximum (0px), so its automatic minimum (100px of content) is clamped to what fits the span;
        // the box's own padding (2 * 5px) is the floor. WPT grid-item-min-width-margin-box-001, grid-item-min-height-border-box-001.
        string content = "<div style=\"width:100px;height:10px\"></div>";
        const string Grid = "display:grid;width:300px;grid-template-columns:minmax(auto,0px)";
        var plain = new Lay(Page(Grid, "<div class=i id=a>" + content + "</div>"));
        Assert.Equal("0 0 0 10", plain.Box("a"));
        var padded = new Lay(Page(Grid, "<div class=i id=b style=\"padding:5px\">" + content + "</div>"));
        Assert.Equal("0 0 10 20", padded.Box("b"));
    }

    [Fact]
    public void FirstLineAndFirstLetterDoNotApplyToGridContainers()
    {
        // css-grid-1 3: a grid container is not a block container, so ::first-line (line-height 100px) does not reach the items (WPT grid-container-ignores-first-line-001).
        var lay = new Lay("<!doctype html><style>body{margin:0;font:10px/20px Ahem} #c::first-line{line-height:100px} #c::first-letter{font-size:40px}</style>"
            + "<div id=c style=\"display:grid;width:300px;grid-template-columns:100px 100px\"><div id=a>One</div><div id=b>Two</div></div>", shaper: new AhemTextShaper());
        Assert.Equal("0 0 100 20", lay.Box("a"));
        Assert.Equal("100 0 100 20", lay.Box("b"));
    }

    [Fact]
    public void AutomaticMinimumOfASpanningItemIncludesTheGutters()
    {
        // 6.6: two 10px tracks and a 5px gutter fit 25px, so the 100px of content is clamped to 25px (the area it spans).
        var lay = new Lay(Page("display:grid;width:300px;grid-template-columns:minmax(auto,10px) minmax(auto,10px);column-gap:5px",
            "<div class=i id=a style=\"grid-column:1 / 3\"><div style=\"width:100px;height:10px\"></div></div>"));
        Assert.Equal("0 0 25 10", lay.Box("a"));
    }
}
