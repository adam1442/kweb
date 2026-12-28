using Kweb.Dom;
using Xunit;
using static Kweb.Style.Tests.Util;

namespace Kweb.Style.Tests;

public class CascadeTests
{
    private const string Red = "rgb(255, 0, 0)";
    private const string Green = "rgb(0, 128, 0)";
    private const string Blue = "rgb(0, 0, 255)";

    // css-cascade-5 §6: origin and importance, element-attached styles, layers, specificity, order.
    [Theory]
    [InlineData("#t{color:green} div{color:red}", "", Green)]
    [InlineData("div{color:red} div{color:green}", "", Green)]
    [InlineData("div.a.b{color:green} div.a{color:red}", "", Green)]
    [InlineData("#t{color:red} div{color:green !important}", "", Green)]
    [InlineData("#t{color:red !important} #t{color:green !important}", "", Green)]
    [InlineData("#t{color:red}", "color:green", Green)]
    [InlineData("#t{color:green !important}", "color:red", Green)]
    [InlineData("#t{color:red !important}", "color:green !important", Green)]
    [InlineData("@layer a { #t{color:red} } div{color:green}", "", Green)]
    [InlineData("@layer a, b; @layer b { div{color:green} } @layer a { #t{color:red} }", "", Green)]
    [InlineData("@layer a { div{color:red} } @layer b { div{color:green} }", "", Green)]
    [InlineData("@layer a { div{color:green !important} } @layer b { #t{color:red !important} }", "", Green)]
    [InlineData("@layer a { div{color:green !important} } #t{color:red !important}", "", Green)]
    [InlineData("@layer a { @layer x { #t{color:red} } div{color:green} }", "", Green)]
    [InlineData("@layer a.x { div{color:green !important} } @layer a { #t{color:red !important} }", "", Green)]
    [InlineData("@layer { div{color:red} } @layer { div{color:green} }", "", Green)]
    [InlineData("div, #t {color:green} .a.b {color:red}", "", Green)]
    [InlineData("@layer a {#t{color:red}} @layer b {#t{color:blue; color:revert-layer}} ", "", Red)]
    [InlineData("#t{color:green} #t.a{color:red; color:revert-layer}", "", "rgb(0, 0, 0)")]
    [InlineData("@layer base{div{color:green}} #t{color:revert-layer}", "", Green)]
    [InlineData("#t{color:green}", "color:revert-layer", Green)]
    [InlineData("#p{color:green} #t{color:red} #t.a{color:revert}", "", Green)]
    [InlineData("#p{color:green} #t{color:red; color:inherit}", "", Green)]
    [InlineData("#p{color:green} #t{color:red; color:unset}", "", Green)]
    [InlineData("#p{color:green} #t{color:red; color:initial}", "", "rgb(0, 0, 0)")]
    [InlineData("#t{color:red; all:initial; }", "", "rgb(0, 0, 0)")]
    [InlineData("#p{color:green} #t{all:unset}", "", Green)]
    [InlineData("div { & + & { color: red } &#t { color: green } }", "", Green)]
    [InlineData("#p { > div { color: green } } div div { color: red }", "", Green)]
    [InlineData("#t { @supports (display: grid) { color: green } }", "", Green)]
    [InlineData("#t{color:green} @supports (nope: 1) { #t{color:red} }", "", Green)]
    [InlineData("#t{color:green} @supports not (display: grid) { #t{color:red} }", "", Green)]
    [InlineData("#t{color:green} @media screen { #t{color:red} }", "", Green)]
    public void Cascade_order(string css, string inline, string expected) =>
        Assert.Equal(expected, Get(css, "color", $"<div id=p><div id=t class='a b' style='{inline}'></div></div>"));

    [Fact]
    public void Origins_and_importance()
    {
        var (d, e) = Load("<div id=t></div>");
        e.Add("div{color:red !important; width:1px; height:1px}", CssOrigin.UserAgent);
        e.Add("#t{color:blue !important; width:2px; height:2px !important}", CssOrigin.User);
        e.Add("#t{color:green !important; width:3px; height:3px !important}");
        Element t = d.GetElementById("t")!;
        Assert.Equal(Red, e.GetResolvedValue(t, "color"));
        Assert.Equal("3px", e.GetResolvedValue(t, "width"));
        Assert.Equal("2px", e.GetResolvedValue(t, "height"));
    }

    [Fact]
    public void Revert_goes_to_the_previous_origin()
    {
        var (d, e) = Load("<div id=t></div>", "div{color:green} #t{color:revert}");
        e.Add("div{color:blue}", CssOrigin.UserAgent);
        Assert.Equal(Blue, e.GetResolvedValue(d.GetElementById("t")!, "color"));
    }

    [Fact]
    public void Inheritance_runs_down_the_tree_and_em_uses_the_right_font()
    {
        var (d, e) = Load("<div id=p><div id=t><span id=s></span></div></div>", "html{font-size:10px} #p{font-size:2em; text-indent:1em; line-height:1.5; border:1px solid} #t{font-size:1.5em; width:2em; margin-left:2rem}");
        Element t = d.GetElementById("t")!, s = d.GetElementById("s")!;
        Assert.Equal("30px", e.GetResolvedValue(t, "font-size"));
        Assert.Equal("60px", e.GetResolvedValue(t, "width"));
        Assert.Equal("20px", e.GetResolvedValue(t, "margin-left"));
        Assert.Equal("20px", e.GetResolvedValue(s, "text-indent"));
        Assert.Equal("45px", e.GetResolvedValue(t, "line-height"));
        Assert.Equal("0px", e.GetResolvedValue(t, "border-top-width"));
    }

    [Theory]
    [InlineData("position:absolute; display:inline; float:left", "display", "block")]
    [InlineData("position:absolute; float:left", "float", "none")]
    [InlineData("float:left; display:inline-flex", "display", "flex")]
    [InlineData("overflow-x:hidden", "overflow-y", "auto")]
    [InlineData("color:red; border-left-style:solid", "border-left-color", Red)]
    public void Computed_adjustments(string declarations, string property, string expected) => Assert.Equal(expected, One(declarations, property));

    [Fact]
    public void Style_elements_are_collected_and_rules_can_be_edited()
    {
        var (d, e) = Load("<style id=s>#t{color:red}</style><div id=t></div>");
        Element t = d.GetElementById("t")!;
        Assert.Equal(Red, e.GetResolvedValue(t, "color"));
        d.GetElementById("s")!.TextContent = "#t{color:green}";
        Assert.Equal(Green, e.GetResolvedValue(t, "color"));
        CssStyleSheet sheet = e.Add("");
        sheet.InsertRule("#t { color: blue; margin: 0 }");
        Assert.Equal("#t { color: blue; margin: 0; }", sheet.CssRules[0].CssText);
        Assert.Equal(Blue, e.GetResolvedValue(t, "color"));
        sheet.DeleteRule(0);
        Assert.Equal(Green, e.GetResolvedValue(t, "color"));
        Assert.Throws<FormatException>(() => sheet.InsertRule("a{} b{}"));
    }

    [Fact]
    public void Inline_style_object_model()
    {
        var (d, e) = Load("<div id=t></div>");
        Element t = d.GetElementById("t")!;
        t.Style.SetProperty("color", "red");
        t.Style.SetProperty("margin", "1px 2px");
        Assert.Equal(Red, e.GetResolvedValue(t, "color"));
        t.Style.SetProperty("margin-left", "5px", "important");
        Assert.Equal("5px", e.GetResolvedValue(t, "margin-left"));
        Assert.Equal("2px", e.GetResolvedValue(t, "margin-right"));
        Assert.Equal("1px 2px 1px 5px", t.Style.GetPropertyValue("margin"));
        t.Style.SetProperty("color", "nonsense");
        Assert.Equal("red", t.Style.GetPropertyValue("color"));
        t.Style.SetProperty("color", "blue !important");
        Assert.Equal("red", t.Style.GetPropertyValue("color"));
        t.Style.RemoveProperty("margin");
        t.Style.SetProperty("--x", " a b ");
        Assert.Equal("color: red; --x: a b;", t.Style.CssText);
        Assert.Equal("0px", e.GetResolvedValue(t, "margin-left"));
    }

    [Fact]
    public void Invalidation_restyles_only_what_changed()
    {
        var (d, e) = Load(string.Concat(Enumerable.Repeat("<div><p></p></div>", 50)) + "<div id=t><p id=c></p></div>", ".on p{color:red} p:hover{color:blue} .x + div {color:green}");
        e.Recalc();
        Assert.True(e.LastRecalcCount > 100);
        Element t = d.GetElementById("t")!, c = d.GetElementById("c")!;
        e.Recalc();
        Assert.Equal(0, e.LastRecalcCount);
        t.SetAttribute("class", "on");
        Assert.Equal(Red, e.GetResolvedValue(c, "color"));
        e.Recalc();
        c.SetState(ElementState.Hover, true);
        Assert.Equal(Blue, e.GetResolvedValue(c, "color"));
        t.SetAttribute("style", "width: 1px");
        e.Recalc();
        Assert.InRange(e.LastRecalcCount, 1, 2);
        Element added = d.CreateElement("p");
        t.AppendChild(added);
        Assert.Equal(Red, e.GetResolvedValue(added, "color"));
    }

    [Fact]
    public void Equal_styles_are_shared()
    {
        var (d, e) = Load("<p id=a class=x></p><p id=b class=x></p>", ".x{margin:3px}");
        Assert.Same(e.GetComputedStyle(d.GetElementById("a")!), e.GetComputedStyle(d.GetElementById("b")!));
    }
}
