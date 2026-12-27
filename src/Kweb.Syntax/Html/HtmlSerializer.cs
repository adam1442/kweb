using System.Text;

namespace Kweb.Syntax.Html;

/// <summary>Serialises syntax trees as HTML following the WHATWG "serializing HTML fragments" algorithm (scripting disabled).</summary>
public static class HtmlSerializer
{
    /// <summary>
    /// Serialises <paramref name="node"/>. For documents and when <paramref name="includeSelf"/> is false only the children are
    /// written (the <c>innerHTML</c> getter); otherwise the node itself is included (<c>outerHTML</c>).
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="includeSelf">Whether to include the node itself.</param>
    /// <returns>The markup.</returns>
    public static string Serialize(HtmlSyntaxNode node, bool includeSelf = false)
    {
        ArgumentNullException.ThrowIfNull(node);
        var sb = new StringBuilder();
        var work = new Stack<(HtmlSyntaxNode Node, bool Exit, bool Raw)>();
        if (includeSelf && node.Kind != HtmlSyntaxKind.Document)
        {
            work.Push((node, false, false));
        }
        else
        {
            PushChildren(work, node, raw: node is ElementSyntax { Namespace: HtmlNamespace.Html } e && IsRawText(e.Name));
        }

        while (work.Count > 0)
        {
            (HtmlSyntaxNode n, bool exit, bool raw) = work.Pop();
            switch (n)
            {
                case ElementSyntax element when exit:
                    sb.Append("</").Append(element.Name).Append('>');
                    break;
                case ElementSyntax element:
                    sb.Append('<').Append(element.Name);
                    foreach (AttributeSyntax a in element.Attributes)
                    {
                        sb.Append(' ').Append(AttributeName(a)).Append("=\"");
                        AppendEscaped(sb, a.Value, attributeMode: true);
                        sb.Append('"');
                    }

                    sb.Append('>');
                    if (element.Namespace == HtmlNamespace.Html && HtmlParser.IsVoidElement(element.Name))
                    {
                        break;
                    }

                    work.Push((element, true, false));
                    PushChildren(work, element, element.Namespace == HtmlNamespace.Html && IsRawText(element.Name));
                    break;
                case TextSyntax text:
                    if (raw)
                    {
                        sb.Append(text.Text);
                    }
                    else
                    {
                        AppendEscaped(sb, text.Text, attributeMode: false);
                    }

                    break;
                case CommentSyntax comment:
                    sb.Append("<!--").Append(comment.Data).Append("-->");
                    break;
                case ProcessingInstructionSyntax pi:
                    sb.Append("<?").Append(pi.Target);
                    if (pi.Data.Length > 0)
                    {
                        sb.Append(' ').Append(pi.Data);
                    }

                    sb.Append('>');
                    break;
                case DoctypeSyntax doctype:
                    sb.Append("<!DOCTYPE ").Append(doctype.Name).Append('>');
                    break;
                default:
                    break;
            }
        }

        return sb.ToString();
    }

    private static void PushChildren(Stack<(HtmlSyntaxNode Node, bool Exit, bool Raw)> work, HtmlSyntaxNode parent, bool raw)
    {
        var children = parent.Children;
        for (int i = children.Length - 1; i >= 0; i--)
        {
            work.Push((children[i], false, raw));
        }
    }

    private static bool IsRawText(string name) => name is "style" or "script" or "xmp" or "iframe" or "noembed" or "noframes" or "plaintext";

    private static string AttributeName(AttributeSyntax a) => a.Namespace switch
    {
        HtmlNamespace.None => a.Name,
        HtmlNamespace.Xmlns => a.Name == "xmlns" ? "xmlns" : "xmlns:" + a.Name,
        _ => a.Prefix is { Length: > 0 } p ? p + ":" + a.Name : a.Name,
    };

    private static void AppendEscaped(StringBuilder sb, string value, bool attributeMode)
    {
        foreach (char c in value)
        {
            switch (c)
            {
                case '&':
                    sb.Append("&amp;");
                    break;
                case '\u00A0':
                    sb.Append("&nbsp;");
                    break;
                case '"' when attributeMode:
                    sb.Append("&quot;");
                    break;
                case '<' when !attributeMode:
                    sb.Append("&lt;");
                    break;
                case '>' when !attributeMode:
                    sb.Append("&gt;");
                    break;
                default:
                    sb.Append(c);
                    break;
            }
        }
    }
}
