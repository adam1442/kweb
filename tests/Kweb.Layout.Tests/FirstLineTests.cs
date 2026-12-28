using Kweb.Dom;
using Kweb.Style;
using Kweb.Style.Media;
using Kweb.Syntax;
using Kweb.Syntax.Html;

namespace Kweb.Layout.Tests;

public sealed class FirstLineTests
{
    private static List<Fragment> Texts(Fragment fragment) =>
        fragment.Content is null ? [.. fragment.Children.SelectMany(Texts)] : [fragment];

    private static List<Fragment> Layout(string css, string body)
    {
        string html = "<!doctype html><style>body{margin:0;font:20px/20px x}div{width:120px}" + css + "</style>" + body;
        Document document = DomBuilder.FromSyntax(HtmlParser.Parse(SourceText.From(html)).Root).Document;
        var styles = new StyleEngine(document, new StyleEngineOptions { Media = new MediaEnvironment() });
        LayoutTree tree = new LayoutEngine(new LayoutOptions { TextShaper = new FakeTextShaper() }).Layout(document, new Viewport(800, 600), styles);
        return Texts(tree.Root!);
    }

    [Fact]
    public void Only_the_first_line_takes_the_first_line_font()
    {
        List<Fragment> lines = Layout("div::first-line{font-size:40px;line-height:40px}", "<div>ab cd ef gh</div>");

        // The larger font takes fewer words on line one; the rest is laid out with the element's own font.
        Assert.Equal(40, lines[0].Content!.FontSize);
        Assert.All(lines.Skip(1), line => Assert.Equal(20, line.Content!.FontSize));
        Assert.Equal("ab cd ef gh", string.Join(' ', lines.Select(line => line.Content!.Text.Trim())));
    }

    [Fact]
    public void Transform_applies_to_the_first_formatted_line_of_a_descendant_block()
    {
        List<Fragment> lines = Layout("section::first-line{text-transform:uppercase}", "<section><div><p>abc def ghi jkl</p></div><p>mno</p></section>");

        Assert.Equal("ABC DEF GHI", lines[0].Content!.Text.Trim());
        Assert.Equal("jkl", lines[1].Content!.Text);
        Assert.Equal("mno", lines[2].Content!.Text);
    }

    [Fact]
    public void An_inline_box_split_after_the_first_line_returns_to_its_own_style()
    {
        List<Fragment> lines = Layout("div::first-line{letter-spacing:4px}", "<div><span>aaaa bbbb</span></div>");

        Assert.Equal(["aaaa", "bbbb"], lines.Select(line => line.Content!.Text.Trim()));
        Assert.True(lines[0].Rect.Width > lines[1].Rect.Width);
    }

    [Fact]
    public void Emphasis_marks_skip_spaces_and_punctuation()
    {
        List<Fragment> lines = Layout("div{text-emphasis-style:dot}", "<div>a%, c</div>");

        Assert.Equal(3, lines.Sum(line => line.Content!.Emphasis!.Glyphs.Length));
        Assert.All(lines, line => Assert.Equal(10, line.Content!.Emphasis!.Size));
    }
}
