using System.Text;

namespace Kweb.Syntax.Html;

/// <summary>The deterministic tree dump used by tests; it is the html5lib <c>#document</c> format.</summary>
public static class HtmlTreeDump
{
    /// <summary>Dumps the children of a document (or the node itself for non-documents), one node per line, each prefixed by <c>| </c>.</summary>
    /// <param name="node">The root.</param>
    /// <returns>The dump without a trailing newline.</returns>
    public static string Dump(HtmlSyntaxNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        var lines = new StringBuilder();
        var work = new Stack<(HtmlSyntaxNode Node, int Depth)>();
        if (node.Kind == HtmlSyntaxKind.Document)
        {
            PushChildren(work, node, 0);
        }
        else
        {
            work.Push((node, 0));
        }

        bool first = true;
        while (work.Count > 0)
        {
            (HtmlSyntaxNode n, int depth) = work.Pop();
            if (!first)
            {
                lines.Append('\n');
            }

            first = false;
            lines.Append("| ").Append(' ', depth * 2);
            switch (n)
            {
                case DoctypeSyntax d:
                    lines.Append("<!DOCTYPE ").Append(d.Name);
                    if (!string.IsNullOrEmpty(d.PublicId) || !string.IsNullOrEmpty(d.SystemId))
                    {
                        lines.Append(" \"").Append(d.PublicId).Append("\" \"").Append(d.SystemId).Append('"');
                    }

                    lines.Append('>');
                    break;
                case CommentSyntax c:
                    lines.Append("<!-- ").Append(c.Data).Append(" -->");
                    break;
                case ProcessingInstructionSyntax pi:
                    lines.Append("<?").Append(pi.Target).Append(' ').Append(pi.Data).Append('>');
                    break;
                case TextSyntax t:
                    lines.Append('"').Append(t.Text).Append('"');
                    break;
                case ElementSyntax e:
                    lines.Append('<');
                    if (e.Namespace == HtmlNamespace.Svg)
                    {
                        lines.Append("svg ");
                    }
                    else if (e.Namespace == HtmlNamespace.MathMl)
                    {
                        lines.Append("math ");
                    }

                    lines.Append(e.Name).Append('>');
                    var attributes = new List<(string Name, string Value)>();
                    foreach (AttributeSyntax a in e.Attributes)
                    {
                        attributes.Add((a.Prefix is { Length: > 0 } p ? p + " " + a.Name : a.Name, a.Value));
                    }

                    attributes.Sort(static (x, y) => string.CompareOrdinal(x.Name, y.Name));
                    foreach ((string name, string value) in attributes)
                    {
                        lines.Append("\n| ").Append(' ', (depth + 1) * 2).Append(name).Append("=\"").Append(value).Append('"');
                    }

                    if (e.IsTemplate)
                    {
                        lines.Append("\n| ").Append(' ', (depth + 1) * 2).Append("content");
                        PushChildren(work, e, depth + 2);
                    }
                    else
                    {
                        PushChildren(work, e, depth + 1);
                    }

                    break;
                default:
                    break;
            }
        }

        return lines.ToString();
    }

    private static void PushChildren(Stack<(HtmlSyntaxNode Node, int Depth)> work, HtmlSyntaxNode parent, int depth)
    {
        var children = parent.Children;
        for (int i = children.Length - 1; i >= 0; i--)
        {
            work.Push((children[i], depth));
        }
    }
}
