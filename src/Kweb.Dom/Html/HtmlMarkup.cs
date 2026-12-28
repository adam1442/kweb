using System.Text;
using Kweb.Syntax;
using Kweb.Syntax.Html;

namespace Kweb.Dom;

// HTML Standard "serialising HTML fragments" over the DOM, and the fragment-parsing side of innerHTML.
internal static class HtmlMarkup
{
    public static string Serialize(Node node, bool includeSelf)
    {
        var sb = new StringBuilder();
        var work = new Stack<(Node Node, bool Exit)>();
        if (includeSelf)
        {
            work.Push((node, false));
        }
        else
        {
            PushChildren(work, node);
        }

        while (work.Count > 0)
        {
            (Node n, bool exit) = work.Pop();
            switch (n)
            {
                case Element element when exit:
                    sb.Append("</").Append(element.LocalName).Append('>');
                    break;
                case Element element:
                    sb.Append('<').Append(element.LocalName);
                    foreach (DomAttribute a in element.Attributes)
                    {
                        sb.Append(' ').Append(AttributeName(a)).Append("=\"");
                        Escape(sb, a.Value, attributeMode: true);
                        sb.Append('"');
                    }

                    sb.Append('>');
                    if (element.IsHtml && HtmlParser.IsVoidElement(element.LocalName))
                    {
                        break;
                    }

                    work.Push((element, true));
                    PushChildren(work, element);
                    break;
                case Text text:
                    if (text.ParentNode is Element { IsHtml: true, LocalName: "style" or "script" or "xmp" or "iframe" or "noembed" or "noframes" or "plaintext" })
                    {
                        sb.Append(text.Data);
                    }
                    else
                    {
                        Escape(sb, text.Data, attributeMode: false);
                    }

                    break;
                case Comment comment:
                    sb.Append("<!--").Append(comment.Data).Append("-->");
                    break;
                case ProcessingInstruction pi:
                    sb.Append("<?").Append(pi.Target);
                    if (pi.Data.Length > 0)
                    {
                        sb.Append(' ').Append(pi.Data);
                    }

                    sb.Append('>');
                    break;
                case DocumentType doctype:
                    sb.Append("<!DOCTYPE ").Append(doctype.Name).Append('>');
                    break;
                default:
                    break;
            }
        }

        return sb.ToString();
    }

    public static DocumentFragment ParseFragment(Element context, string markup)
    {
        var options = new HtmlParseOptions { ReportDiagnostics = false };
        ParseResult result = HtmlParser.ParseFragment(SourceText.From(markup), new FragmentContext(context.LocalName, context.Namespace), options);
        DocumentFragment fragment = context.NodeDocument.CreateDocumentFragment();
        DomBuilder.Convert(result.Root, fragment, null);
        return fragment;
    }

    private static void PushChildren(Stack<(Node Node, bool Exit)> work, Node parent)
    {
        Node source = parent is Element { TemplateContent: { } content } ? content : parent;
        for (Node? c = source.LastChild; c is not null; c = c.PreviousSibling)
        {
            work.Push((c, false));
        }
    }

    private static string AttributeName(DomAttribute a) => a.Namespace switch
    {
        HtmlNamespace.Xml => "xml:" + a.LocalName,
        HtmlNamespace.Xmlns => a.LocalName == "xmlns" ? "xmlns" : "xmlns:" + a.LocalName,
        HtmlNamespace.XLink => "xlink:" + a.LocalName,
        _ => a.Name,
    };

    private static void Escape(StringBuilder sb, string value, bool attributeMode)
    {
        foreach (char c in value)
        {
            _ = c switch
            {
                '&' => sb.Append("&amp;"),
                '\u00A0' => sb.Append("&nbsp;"),
                '<' => sb.Append("&lt;"),
                '>' => sb.Append("&gt;"),
                '"' when attributeMode => sb.Append("&quot;"),
                _ => sb.Append(c),
            };
        }
    }
}
