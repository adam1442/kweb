using Kweb.Dom;
using Kweb.Layout;

namespace Kweb.Paint.Tests;

/// <summary>Display list contents and order; nothing is rasterised.</summary>
public sealed class DisplayListTests
{
    private static readonly Rgba Red = new(255, 0, 0);
    private static readonly Rgba Lime = new(0, 255, 0);
    private static readonly Rgba Blue = new(0, 0, 255);

    private static DisplayList Build(string body, double scale = 1)
    {
        Document document = DomBuilder.FromSyntax(Kweb.Syntax.Html.HtmlParser.Parse(Kweb.Syntax.SourceText.From(
            "<!doctype html><style>html,body{margin:0}div{width:40px;height:20px}</style>" + body)).Root).Document;
        return DisplayListBuilder.Build(new LayoutEngine().Layout(document, new Viewport(200, 100)), scale);
    }

    private static List<Rgba> Fills(DisplayList list) => [.. list.Items.OfType<FillItem>().Skip(1).Select(f => f.Color)];

    [Fact]
    public void Canvas_is_white_and_takes_the_body_background()
    {
        DisplayList list = Build("<style>body{background:blue}</style><div></div>");

        FillItem[] fills = [.. list.Items.OfType<FillItem>()];
        Assert.Equal(new Rgba(255, 255, 255), fills[0].Color);
        Assert.Equal(Blue, fills[1].Color);
        Assert.Equal(new RectD(0, 0, 200, 100), fills[1].Shape.Rect);
        Assert.Equal(2, fills.Length);
    }

    [Fact]
    public void Negative_z_index_paints_before_blocks_and_positive_after_positioned_boxes()
    {
        DisplayList list = Build(
            "<div style='position:relative;z-index:1;background:red'></div>"
            + "<div style='background:lime'></div>"
            + "<div style='position:relative;z-index:-1;background:blue'></div>");

        Assert.Equal([Blue, Lime, Red], Fills(list));
    }

    [Fact]
    public void Floats_paint_above_in_flow_blocks()
    {
        DisplayList list = Build("<div style='float:left;background:red'></div><div style='background:blue'></div>");

        Assert.Equal([Blue, Red], Fills(list));
    }

    [Fact]
    public void Opacity_wraps_the_whole_subtree()
    {
        DisplayList list = Build("<div style='opacity:.5;background:red'><div style='background:blue'></div></div>");

        List<PaintItem> items = [.. list.Items];
        int start = items.FindIndex(i => i is OpacityItem { Opacity: 0.5f });
        Assert.True(start >= 0);
        Assert.Equal(2, items.Skip(start).OfType<FillItem>().Count());
        Assert.IsType<RestoreItem>(items[^1]);
    }

    [Fact]
    public void Hidden_boxes_are_not_painted_but_visible_children_are()
    {
        DisplayList list = Build("<div style='visibility:hidden;background:red'><div style='visibility:visible;background:blue'></div></div>");

        Assert.Equal([Blue], Fills(list));
    }

    [Fact]
    public void Overflow_hidden_clips_descendants_to_the_padding_box()
    {
        DisplayList list = Build("<div style='overflow:hidden;border:5px solid red'><div style='background:blue'></div></div>");

        ClipItem clip = Assert.Single(list.Items.OfType<ClipItem>());
        Assert.Equal(new RectD(5, 5, 40, 20), clip.Shape.Rect);
    }

    [Fact]
    public void Overlapping_radii_are_scaled_down()
    {
        DisplayList list = Build("<div style='background:red;border-radius:100px'></div>");

        FillItem fill = list.Items.OfType<FillItem>().Last();
        Assert.Equal(new Corner(10, 10), fill.Shape.TopLeft);
    }

    [Theory]
    [InlineData(1, 50, 11)]
    [InlineData(2, 101, 21)]
    public void Edges_snap_to_device_pixels(double scale, float width, float height)
    {
        DisplayList list = Build("<div style='margin-top:3.3px;margin-left:5.5px;width:50.4px;height:10.6px;background:red'></div>", scale);

        RectD rect = list.Items.OfType<FillItem>().Last().Shape.Rect;
        Assert.Equal((width, height), (rect.Width, rect.Height));
        Assert.Equal(rect.X, MathF.Round(rect.X));
        Assert.Equal(rect.Y, MathF.Round(rect.Y));
    }

    [Fact]
    public void Uniform_solid_border_is_one_ring()
    {
        DisplayList list = Build("<div style='border:3px solid red'></div>");

        RingItem ring = Assert.Single(list.Items.OfType<RingItem>());
        Assert.Equal(new RectD(3, 3, 40, 20), ring.Inner.Rect);
    }

    [Fact]
    public void Mixed_solid_colours_are_mitred_polygons()
    {
        DisplayList list = Build("<div style='border-style:solid;border-width:4px;border-color:red lime blue black'></div>");

        PolygonItem top = list.Items.OfType<PolygonItem>().First();
        Assert.Equal([new PointD(0, 0), new PointD(48, 0), new PointD(44, 4), new PointD(4, 4)], top.Points);
        Assert.Equal(4, list.Items.OfType<PolygonItem>().Count());
    }

    [Fact]
    public void Dashes_are_three_widths_long_with_an_adjusted_gap()
    {
        DisplayList list = Build("<div style='border-top:4px dashed red'></div>");

        StrokeItem stroke = Assert.Single(list.Items.OfType<StrokeItem>());
        Assert.Equal(8, stroke.Dash);
        // Blink stretches or shrinks the 4px gap so that whole dashes fit the 40px side.
        Assert.Equal(8f / 3, stroke.Gap, 0.001f);
    }

    [Fact]
    public void Outer_shadow_uses_half_the_blur_radius_as_sigma()
    {
        DisplayList list = Build("<div style='box-shadow:1px 2px 8px 3px red'></div>");

        ShadowItem shadow = Assert.Single(list.Items.OfType<ShadowItem>());
        Assert.Equal(4, shadow.Sigma);
        Assert.Equal(new RectD(-2, -1, 46, 26), shadow.Shape.Rect);
        Assert.Contains(list.Items.OfType<ClipItem>(), c => c.Exclude);
    }

    [Fact]
    public void Gradient_to_right_runs_across_the_tile()
    {
        DisplayList list = Build("<div style='background-image:linear-gradient(to right, red, blue)'></div>");

        GradientItem item = Assert.Single(list.Items.OfType<GradientItem>());
        Assert.Equal(new RectD(0, 0, 40, 20), item.Tile);
        Assert.Equal(0, item.Gradient.Start.X, 0.001f);
        Assert.Equal(40, item.Gradient.End.X, 0.001f);
    }

    [Fact]
    public void Hit_test_returns_the_topmost_element_inside_clips_and_corners()
    {
        DisplayList list = Build(
            "<div id='a' style='border-radius:10px'></div>"
            + "<div id='b' style='overflow:hidden'><div id='c' style='width:80px'></div></div>");

        Assert.Equal("a", list.HitTest(20, 10)?.GetAttribute("id"));
        Assert.NotEqual("a", list.HitTest(0.5f, 0.5f)?.GetAttribute("id"));
        Assert.Equal("c", list.HitTest(20, 30)?.GetAttribute("id"));
        Assert.NotEqual("c", list.HitTest(60, 30)?.GetAttribute("id"));
    }
}
