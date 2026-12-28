using Kweb.Avalonia.Text;
using Kweb.Dom;
using Kweb.Layout;
using Kweb.Paint;
using Kweb.Style;
using Kweb.Style.Media;
using Kweb.Syntax;
using Kweb.Syntax.Html;
using Kweb.Layout.Text;
using FontFace = Kweb.Layout.Text.FontFace;

namespace Kweb.Avalonia.Tests;

public sealed class TextShaperTests
{
    private static string Font(string name)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, "tests", "conformance", "fonts", name);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException(name);
    }

    [Fact]
    public async Task Matches_weight_and_style_and_synthesizes_missing_ones()
    {
        await KwebViewTests.Session.Dispatch(
            () =>
            {
                var shaper = new AvaloniaTextShaper();
                shaper.AddFace("T", Font("NotoSans-Regular.ttf"));
                shaper.AddFace("T", Font("NotoSans-Bold.ttf"), 700);

                FontFace regular = shaper.Match(new FontDescription("T", 16, 500), 'a');
                FontFace bold = shaper.Match(new FontDescription("T", 16, 600), 'a');
                FontFace oblique = shaper.Match(new FontDescription("T", 16, 400, true), 'a');
                Assert.NotEqual(regular.Key, bold.Key);
                Assert.False(bold.SyntheticBold);
                Assert.True(oblique.SyntheticOblique);

                // The same file must shape again under a synthetic variant.
                Assert.Equal(2, shaper.Shape("ab", oblique, 16, []).Count);
                Assert.Single(shaper.Shape("fi", regular, 16, []));
                Assert.Equal(2, shaper.Shape("fi", regular, 16, ["liga=0"]).Count);
                Assert.True(shaper.Metrics(regular, 16).Ascent > shaper.Metrics(regular, 16).Descent);
                return true;
            },
            TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task A_text_highlight_is_painted_behind_the_selected_glyphs()
    {
        await KwebViewTests.Session.Dispatch(
            () =>
            {
                var shaper = new AvaloniaTextShaper();
                shaper.AddFace("T", Font("NotoSans-Regular.ttf"));
                Document document = DomBuilder.FromSyntax(HtmlParser.Parse(SourceText.From(
                    "<!doctype html><style>body{margin:0;font:16px T}</style><p>abcd</p>")).Root).Document;
                var styles = new StyleEngine(document, new StyleEngineOptions { Media = new MediaEnvironment() });
                LayoutTree tree = new LayoutEngine(new LayoutOptions { TextShaper = shaper }).Layout(document, new Viewport(200, 100), styles);
                var node = (Kweb.Dom.Text)document.Body!.FirstElementChild!.FirstChild!;
                var colour = new Rgba(1, 2, 3);

                var items = DisplayListBuilder.BuildWithHighlights(tree, 1, [new TextHighlight(node, 1, 3, colour)]).Items.ToList();

                int highlight = items.FindIndex(i => i is FillItem fill && fill.Color == colour);
                Assert.True(highlight >= 0 && highlight < items.FindIndex(i => i is GlyphItem));
                FontFace face = shaper.Match(new FontDescription("T", 16), 'a');
                double expected = shaper.Shape("bc", face, 16, []).Sum(g => g.Advance);
                Assert.Equal(expected, ((FillItem)items[highlight]).Shape.Rect.Width, 0.1);
                return true;
            },
            CancellationToken.None);
    }

    [Fact]
    public async Task Font_relative_units_follow_fonts_added_after_parsing()
    {
        await KwebViewTests.Session.Dispatch(
            () =>
            {
                KwebDocument document = KwebDocument.Parse("<!doctype html><div style=\"font: 100px T; width: 1ex\">x</div>");
                Element div = document.Document.QuerySelector("div")!;
                document.TextShaper.AddFace("T", Font("NotoSans-Regular.ttf"));

                // Noto Sans has an x-height of 536 units in 1000, not the 0.5em fallback.
                Assert.Equal("53.6px", document.Styles.GetComputedStyle(div)!.GetPropertyValue("width"));
            },
            CancellationToken.None);
    }

    [Fact]
    public async Task A_second_file_of_an_already_loaded_family_is_not_replaced_by_a_fallback()
    {
        string copy = Path.Combine(Path.GetTempPath(), $"kweb-{Guid.NewGuid():N}.ttf");
        File.Copy(Font("LiberationSerif-Regular.ttf"), copy);
        await KwebViewTests.Session.Dispatch(
            () =>
            {
                var first = new AvaloniaTextShaper();
                first.AddFace("A", Font("LiberationSerif-Regular.ttf"));
                first.Match(new FontDescription("A", 16), -1);

                var second = new AvaloniaTextShaper();
                second.AddFace("B", copy);
                FontFace face = second.Match(new FontDescription("B", 16), -1);

                // Liberation Serif ascends 0.891em.
                Assert.Equal(14.26, second.Metrics(face, 16).Ascent, 2);
            },
            CancellationToken.None);
    }
}
