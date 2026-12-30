using Kweb.Dom;
using Kweb.Layout.Dump;

namespace Kweb.Layout.Tests;

internal sealed class Lay
{
    public Lay(string html, int width = 800, int height = 600, Kweb.Layout.Text.ITextShaper? shaper = null)
    {
        Document = Parse(html);
        Engine = shaper is null ? new LayoutEngine() : new LayoutEngine(new LayoutOptions { TextShaper = shaper });
        Tree = Engine.Layout(Document, new Viewport(width, height));
        Geometry = new ElementGeometry(Tree);
    }

    public Lay(int scrollbarWidth, string html)
    {
        Document = Parse(html);
        Engine = new LayoutEngine(new LayoutOptions { ScrollbarWidth = scrollbarWidth });
        Tree = Engine.Layout(Document, new Viewport(800, 600));
        Geometry = new ElementGeometry(Tree);
    }

    public Document Document { get; }

    public LayoutEngine Engine { get; }

    public LayoutTree Tree { get; }

    public ElementGeometry Geometry { get; }

    public static Document Parse(string html) => DomBuilder.FromSyntax(Kweb.Syntax.Html.HtmlParser.Parse(Kweb.Syntax.SourceText.From(html)).Root).Document;

    public Element Element(string id) => Document.QuerySelectorAll("#" + id)[0];

    /// <summary>"x y width height" of the border box in px.</summary>
    public string Box(string id)
    {
        LayoutRect r = Geometry.BoundingRect(Element(id));
        return $"{r.X} {r.Y} {r.Width} {r.Height}";
    }
}
