namespace Kweb.Layout.Tests;

public sealed class EngineTests
{
    private const string Page = "<!doctype html><style>body{margin:8px}div{margin:5px}.f{float:left;width:30%;height:20px}</style>"
        + "<div id=a><div class=f></div><div class=f></div><div style='overflow:auto;height:30px'><div style='height:90px'></div></div></div><div style='width:50vw;height:50vh'></div>";

    [Fact]
    public void Layout_is_deterministic_and_idempotent_and_survives_resizing()
    {
        var lay = new Lay(Page);
        string first = lay.Tree.Root!.Describe();
        Assert.Equal(first, lay.Engine.Layout(lay.Document, new Viewport(800, 600)).Root!.Describe());
        Assert.NotEqual(first, lay.Engine.Layout(lay.Document, new Viewport(317, 200)).Root!.Describe());
        Assert.Equal(first, lay.Engine.Layout(lay.Document, new Viewport(800, 600)).Root!.Describe());
        Assert.Equal(first, new Lay(Page).Tree.Root!.Describe());
    }

    [Fact]
    public void Box_tree_has_anonymous_blocks_and_prunes_white_space()
    {
        var lay = new Lay("<!doctype html><body>\n <div id=a></div>\n text <div></div>\n <span style='display:contents'><div></div></span>\n <p style='display:none'></p>");
        LayoutBox body = lay.Tree.RootBox!.Children[0];
        Assert.Equal(4, body.Children.Count);
        Assert.True(body.Children[1].IsAnonymous);
        Assert.True(body.Children[1].ChildrenAreInline);
        Assert.Contains("inline-content-not-laid-out", lay.Tree.Diagnostics);
    }

    [Fact]
    public void Blocks_split_inline_boxes_and_br_is_a_placeholder()
    {
        var lay = new Lay("<!doctype html><body><span>a<div></div>b</span><p><br><wbr></p>");
        LayoutBox body = lay.Tree.RootBox!.Children[0];
        Assert.Equal([BoxKind.Block, BoxKind.Block, BoxKind.Block, BoxKind.Block], body.Children.Select(c => c.Kind));
        Assert.Equal([BoxKind.LineBreak, BoxKind.WordBreak], body.Children[3].Children.Select(c => c.Kind));
    }

    [Fact]
    public void Generated_block_content_takes_part_in_layout()
    {
        var lay = new Lay("<!doctype html><style>body{margin:0}#a::before,#a::after{content:'';display:block;height:7px}</style><div id=a></div>");
        Assert.Equal("0 0 800 14", lay.Box("a"));
    }

    [Fact]
    public void Scrollbars_take_space_from_the_content_box()
    {
        var lay = new Lay(15, "<!doctype html><style>body{margin:0}#s{width:100px;height:50px;overflow:auto;padding:5px}</style><div id=s><div id=c style='height:80px'></div></div>");
        Assert.Equal("5 5 85 80", lay.Box("c"));
        Assert.Equal("0 0 110 60", lay.Box("s"));
        Assert.Equal(95, lay.Geometry.Client(lay.Element("s")).Width);
        Assert.Equal(90, lay.Geometry.ScrollSizeRaw(lay.Element("s")).Height.Round());
    }

    [Fact]
    public void A_tall_document_narrows_the_viewport_and_body_overflow_propagates()
    {
        var tall = new Lay(15, "<!doctype html><style>body{margin:0}</style><div id=a style='height:900px'></div>");
        Assert.Equal("0 0 785 900", tall.Box("a"));
        var hidden = new Lay(15, "<!doctype html><style>body{margin:0;overflow:hidden}</style><div id=a style='height:900px'></div>");
        Assert.Equal("0 0 800 900", hidden.Box("a"));
    }

    [Fact]
    public void Unimplemented_features_are_reported()
    {
        var lay = new Lay("<!doctype html><div style='display:table'></div><div style='position:relative'></div>");
        Assert.Contains("unsupported-display:table", lay.Tree.Diagnostics);
        Assert.Contains("unsupported-position:relative", lay.Tree.Diagnostics);
    }

    [Fact]
    public void Deeply_nested_documents_do_not_overflow_the_stack()
    {
        var lay = new Lay("<!doctype html>" + string.Concat(Enumerable.Repeat("<div>", 5000)));
        Assert.NotNull(lay.Tree.Root);
    }
}
