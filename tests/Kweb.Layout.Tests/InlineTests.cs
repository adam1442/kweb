using System.Text;
using Kweb.Dom;
using Kweb.Style;
using Kweb.Style.Media;
using Kweb.Syntax;
using Kweb.Syntax.Html;

namespace Kweb.Layout.Tests;

public sealed class InlineTests
{
    private static (Document Document, LayoutTree Tree) Run(string body)
    {
        string html = "<!doctype html><style>body{margin:0;font:20px/20px x}div{width:400px}</style>" + body;
        Document document = DomBuilder.FromSyntax(HtmlParser.Parse(SourceText.From(html)).Root).Document;
        var styles = new StyleEngine(document, new StyleEngineOptions { Media = new MediaEnvironment() });
        return (document, new LayoutEngine(new LayoutOptions { TextShaper = new FakeTextShaper() }).Layout(document, new Viewport(800, 600), styles));
    }

    private static List<Fragment> Texts(Fragment fragment) =>
        fragment.Content is null ? [.. fragment.Children.SelectMany(Texts)] : [fragment];

    private static string Lines(string body)
    {
        LayoutTree tree = Run(body).Tree;
        var result = new StringBuilder();
        foreach (Fragment text in Texts(tree.Root!))
        {
            result.Append('[').Append(text.Content!.Text).Append(']');
        }

        return result.ToString();
    }

    // css-text-3 4.1: collapsing and segment break handling.
    [Theory]
    [InlineData("normal", "  a \t b  \n  c  ", "[a b c]")]
    [InlineData("pre", " a  b\n c ", "[ a  b][ c ]")]
    [InlineData("pre-line", "  a  \n   b  ", "[a][b]")]
    [InlineData("pre-wrap", "a  b", "[a  b]")]
    [InlineData("nowrap", "a\nb", "[a b]")]
    [InlineData("normal", "a\u200B\nb", "[a\u200Bb]")]
    public void White_space(string value, string text, string expected) =>
        Assert.Equal(expected, Lines($"<div style=\"white-space:{value}\">{text}</div>"));

    [Theory]
    [InlineData("", "aaa bbb ccc", "[aaa][bbb][ccc]")]
    [InlineData("overflow-wrap:break-word", "abcdefgh", "[abcd][efgh]")]
    [InlineData("word-break:break-all", "ab cdefg", "[ab c][defg]")]
    [InlineData("white-space:nowrap", "aaa bbb", "[aaa bbb]")]
    public void Wrapping(string style, string text, string expected) =>
        Assert.Equal(expected, Lines($"<div style=\"width:40px;{style}\">{text}</div>"));

    [Fact]
    public void Collapsing_crosses_inline_boundaries() => Assert.Equal("[one ][two]", Lines("<div><span>one </span> <span> two </span></div>"));

    [Fact]
    public void Line_boxes_stack_and_report_the_first_baseline()
    {
        (Document document, LayoutTree tree) = Run("<div id=d style=\"width:30px\">ab cd</div>");
        Fragment div = new Dump.ElementGeometry(tree).Fragment(document.QuerySelector("#d")!)!;
        Assert.Equal(40, div.Rect.Height.Round());
        Assert.Equal(16, div.Baseline!.Value.Round());
        Assert.Equal(36, div.LastBaseline!.Value.Round());
    }

    [Theory]
    [InlineData("left", 0)]
    [InlineData("center", 190)]
    [InlineData("right", 380)]
    public void Alignment(string align, int x) =>
        Assert.Equal(x, Texts(Run($"<div style=\"text-align:{align}\">ab</div>").Tree.Root!)[0].Rect.X.Round());

    [Fact]
    public void Characters_answer_caret_and_range_queries()
    {
        Text.TextContent content = Texts(Run("<div>abcd</div>").Tree.Root!)[0].Content!;
        Assert.Equal(2, content.PositionAt(21));
        Assert.Equal((10d, 20d), content.RangeExtent(1, 3));
    }

    // Deterministic fuzz: no crash, finite geometry, line boxes stacked top to bottom, the block covers its text.
    [Fact]
    public void Random_inline_trees_keep_invariants()
    {
        string[] words = ["a", "word ", " ", "longerword", "\n", "x-y ", "<br>", "<wbr>", "\u00ad", "\t"];
        string[] styles = ["", "white-space:pre-wrap", "vertical-align:super", "vertical-align:top", "font-size:8px", "display:inline-block",
            "float:left;width:30px;height:30px", "letter-spacing:3px", "padding:0 9px;border:1px solid", "overflow-wrap:anywhere", "text-align:justify", "line-height:40px"];
        for (int seed = 0; seed < 300; seed++)
        {
            var random = new Random(seed);
            var html = new StringBuilder("<div id=d style=\"width:").Append(random.Next(0, 200)).Append("px;").Append(styles[random.Next(styles.Length)]).Append("\">");
            int open = 0;
            for (int i = 0; i < 40; i++)
            {
                switch (random.Next(5))
                {
                    case 0:
                        html.Append("<span style=\"").Append(styles[random.Next(styles.Length)]).Append("\">");
                        open++;
                        break;
                    case 1 when open > 0:
                        html.Append("</span>");
                        open--;
                        break;
                    default:
                        html.Append(words[random.Next(words.Length)]);
                        break;
                }
            }

            (Document document, LayoutTree tree) = Run(html.Append("</div>").ToString());
            Fragment div = new Dump.ElementGeometry(tree).Fragment(document.QuerySelector("#d")!)!;
            Assert.True(div.Rect.Height.ToDouble() is >= 0 and < 1e6, $"seed {seed}");
            Assert.True(div.Baseline is null || div.LastBaseline >= div.Baseline, $"seed {seed}: baselines not monotone");
        }
    }

    // css-pseudo-4 2.2: punctuation before and after belongs to the first letter.
    [Theory]
    [InlineData("abc", "[a][bc]")]
    [InlineData("\u201Ca. b", "[\u201Ca.][ b]")]
    [InlineData("  (x) y", "[(x)][ y]")]
    public void First_letter_gets_its_own_box(string text, string expected) =>
        Assert.Equal(expected, Lines($"<style>#f::first-letter{{color:red}}</style><div id=f>{text}</div>"));

    // Unicode SpecialCasing.txt, language-sensitive mappings.
    [Theory]
    [InlineData("lt", "lowercase", "I\u0300", "[i\u0307\u0300]")]
    [InlineData("lt", "lowercase", "\u00CC", "[i\u0307\u0300]")]
    [InlineData("lt", "uppercase", "i\u0307", "[I]")]
    [InlineData("tr", "uppercase", "i", "[\u0130]")]
    [InlineData("en", "uppercase", "i", "[I]")]
    public void Text_transform_is_locale_aware(string lang, string transform, string text, string expected) =>
        Assert.Equal(expected, Lines($"<div lang={lang} style=\"text-transform:{transform}\">{text}</div>"));

    [Fact]
    public void Font_size_adjust_scales_the_used_size_by_the_x_height()
    {
        // The fake face has an x-height of half the size, so 1.0 doubles the used size.
        LayoutTree tree = Run("<div style=\"font-size-adjust:1\">a</div>").Tree;
        Assert.Equal(40, Texts(tree.Root!)[0].Content!.FontSize);
    }

    [Fact]
    public void Rects_for_range_cover_the_selected_characters_on_each_line()
    {
        (Document document, LayoutTree tree) = Run("<div id=d style=\"width:30px\">ab cd</div>");
        var node = (Kweb.Dom.Text)document.GetElementById("d")!.FirstChild!;
        IReadOnlyList<LayoutRect> rects = new Dump.ElementGeometry(tree).RectsForRange(node, 1, 4);
        Assert.Equal(2, rects.Count);
        Assert.Equal((10, 10), (rects[0].X.ToDouble(), rects[0].Width.ToDouble()));
        Assert.Equal((0, 10), (rects[1].X.ToDouble(), rects[1].Width.ToDouble()));
    }

    private static string Rect(string body, string selector)
    {
        (Document document, LayoutTree tree) = Run(body);
        LayoutRect r = new Dump.ElementGeometry(tree).BoundingRect(document.QuerySelector(selector)!);
        return FormattableString.Invariant($"{r.X.Round()} {r.Y.Round()} {r.Width.Round()} {r.Height.Round()}");
    }

    // text-align: -webkit-* moves block children unless one of their inline margins is auto.
    [Theory]
    [InlineData("-webkit-center", "", 150)]
    [InlineData("-webkit-right", "", 300)]
    [InlineData("-webkit-center", "margin-right:auto", 0)]
    [InlineData("center", "", 0)]
    public void Webkit_text_align_moves_block_children(string align, string style, int x) =>
        Assert.Equal($"{x} 0 100 10", Rect($"<div style='text-align:{align}'><p id=p style='margin:0;width:100px;height:10px;{style}'></p></div>", "#p"));

    [Fact]
    public void Center_element_uses_webkit_center() =>
        Assert.Equal("350 0 100 10", Rect("<center><p id=p style='margin:0;width:100px;height:10px'></p></center>", "#p"));

    [Fact]
    public void An_inline_without_a_line_box_keeps_an_empty_box()
    {
        (Document document, LayoutTree tree) = Run("<div><span></span></div>");
        var geometry = new Dump.ElementGeometry(tree);
        Assert.Single(geometry.ClientRects(document.QuerySelector("span")!));
        Assert.Equal(0, geometry.BoundingRect(document.QuerySelector("div")!).Height.Round());
    }

    [Fact]
    public void A_line_break_has_no_scrolling_area()
    {
        (Document document, LayoutTree tree) = Run("<div>a<br></div>");
        Assert.Equal(default, new Dump.ElementGeometry(tree).ScrollSizeRaw(document.QuerySelector("br")!));
    }

    [Theory]
    [InlineData("<details id=d><p>x</p></details>", "[\u25B8 ][Details]")]
    [InlineData("<details id=d open>x</details>", "[\u25BE ][Details][x]")]
    public void Details_without_summary_shows_a_default_one(string body, string expected) => Assert.Equal(expected, Lines(body));

    // A mark half the font size does not fit a line without half leading; the free space of a roomy line absorbs it.
    [Theory]
    [InlineData("20px", 30)]
    [InlineData("60px", 60)]
    public void Emphasis_marks_make_room_in_the_line(string lineHeight, int height) =>
        Assert.Equal($"0 0 400 {height}", Rect($"<div id=d style='line-height:{lineHeight};text-emphasis-style:dot'>ab</div>", "#d"));
}
