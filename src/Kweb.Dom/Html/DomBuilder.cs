using Kweb.Syntax;
using Kweb.Syntax.Html;

namespace Kweb.Dom;

/// <summary>Where a node came from in the source text.</summary>
/// <param name="Span">The whole node.</param>
/// <param name="NameSpan">The tag name (empty for non-elements).</param>
/// <param name="StartTagSpan">The start tag (the node span for non-elements).</param>
/// <param name="EndTagSpan">The end tag, if written.</param>
/// <param name="IsImplied">The parser created the node without a tag in the source.</param>
public readonly record struct NodeSource(TextSpan Span, TextSpan NameSpan, TextSpan StartTagSpan, TextSpan? EndTagSpan, bool IsImplied);

/// <summary>Two-way map between nodes and source spans. It describes the tree as built; later mutations do not update spans.</summary>
public sealed class SourceMap
{
    private readonly Dictionary<Node, NodeSource> _sources = [];

    /// <summary>The number of mapped nodes.</summary>
    public int Count => _sources.Count;

    /// <summary>Gets the source of a node.</summary>
    /// <param name="node">The node.</param>
    /// <param name="source">The source.</param>
    /// <returns>False for nodes without source.</returns>
    public bool TryGetSource(Node node, out NodeSource source) => _sources.TryGetValue(node, out source);

    /// <summary>The innermost written element whose span contains the offset.</summary>
    /// <param name="offset">UTF-16 offset.</param>
    /// <returns>The element or null.</returns>
    public Element? FindElement(int offset)
    {
        Element? best = null;
        int length = int.MaxValue;
        foreach ((Node node, NodeSource source) in _sources)
        {
            if (node is Element e && !source.IsImplied && source.Span.Contains(offset) && source.Span.Length < length)
            {
                best = e;
                length = source.Span.Length;
            }
        }

        return best;
    }

    internal void Add(Node node, NodeSource source) => _sources[node] = source;
}

/// <summary>A built document with its source map.</summary>
/// <param name="Document">The document.</param>
/// <param name="SourceMap">The map.</param>
public sealed record DomBuildResult(Document Document, SourceMap SourceMap);

/// <summary>Builds documents from a syntax tree or from generated code.</summary>
public sealed class DomBuilder
{
    private readonly Document _document;
    private readonly SourceMap _map = new();
    private readonly Stack<(Element Element, Node Parent)> _open = new();

    /// <summary>Creates a builder.</summary>
    /// <param name="timeProvider">Clock of the new document.</param>
    /// <param name="quirksMode">Quirks mode.</param>
    public DomBuilder(TimeProvider? timeProvider = null, HtmlQuirksMode quirksMode = HtmlQuirksMode.NoQuirks) =>
        _document = new Document(timeProvider, quirksMode);

    private Node Current => _open.Count > 0 ? _open.Peek().Parent : _document;

    /// <summary>Builds a document from a parsed (non-fragment) syntax tree.</summary>
    /// <param name="syntax">The tree.</param>
    /// <param name="timeProvider">Clock of the new document.</param>
    /// <returns>The document and source map.</returns>
    public static DomBuildResult FromSyntax(HtmlDocumentSyntax syntax, TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(syntax);
        if (syntax.IsFragment)
        {
            throw new ArgumentException("Fragments are inserted with InnerHtml.", nameof(syntax));
        }

        var document = new Document(timeProvider, syntax.QuirksMode);
        var map = new SourceMap();
        Convert(syntax, document, map);
        return new DomBuildResult(document, map);
    }

    /// <summary>Opens an element; following calls add to it until <see cref="Close"/>.</summary>
    /// <param name="localName">Local name, already in its final case.</param>
    /// <param name="span">Source span.</param>
    /// <param name="ns">Namespace.</param>
    /// <returns>This builder.</returns>
    public DomBuilder Open(string localName, TextSpan? span = null, HtmlNamespace ns = HtmlNamespace.Html)
    {
        ArgumentException.ThrowIfNullOrEmpty(localName);
        var element = new Element(_document, localName, ns, null);
        Current.Insert(element, null);
        Map(element, span);
        _open.Push((element, (Node?)element.TemplateContent ?? element));
        return this;
    }

    /// <summary>Sets an attribute of the open element.</summary>
    /// <param name="name">Name.</param>
    /// <param name="value">Value.</param>
    /// <returns>This builder.</returns>
    public DomBuilder Attribute(string name, string value)
    {
        Top().SetAttribute(name, value);
        return this;
    }

    /// <summary>Adds text.</summary>
    /// <param name="data">Data.</param>
    /// <param name="span">Source span.</param>
    /// <returns>This builder.</returns>
    public DomBuilder Text(string data, TextSpan? span = null)
    {
        Text text = _document.CreateTextNode(data);
        Current.Insert(text, null);
        Map(text, span);
        return this;
    }

    /// <summary>Closes the open element.</summary>
    /// <returns>This builder.</returns>
    public DomBuilder Close()
    {
        Top();
        _open.Pop();
        return this;
    }

    /// <summary>Finishes; every element must be closed.</summary>
    /// <returns>The document and source map.</returns>
    public DomBuildResult Build() => _open.Count == 0
        ? new DomBuildResult(_document, _map)
        : throw new InvalidOperationException("Elements are still open.");

    // Iterative so that hostile nesting cannot overflow the stack. The parser's tree is trusted.
    internal static void Convert(HtmlSyntaxNode root, Node target, SourceMap? map)
    {
        Document document = target.NodeDocument;
        var work = new Stack<(HtmlSyntaxNode Syntax, Node Parent)>();
        Push(root, target);
        while (work.Count > 0)
        {
            (HtmlSyntaxNode syntax, Node parent) = work.Pop();
            Node node;
            NodeSource source = new(syntax.Span, default, syntax.Span, null, syntax.IsImplied);
            switch (syntax)
            {
                case ElementSyntax es:
                    var element = new Element(document, es.Name, es.Namespace, null);
                    foreach (AttributeSyntax a in es.Attributes)
                    {
                        element.AddParsedAttribute(a.Name, a.Prefix, a.Namespace, a.Value);
                    }

                    source = new NodeSource(es.Span, es.NameSpan, es.StartTagSpan, es.EndTagSpan, es.IsImplied);
                    node = element;
                    break;
                case TextSyntax t:
                    node = new Text(document, t.Text);
                    break;
                case CommentSyntax c:
                    node = new Comment(document, c.Data);
                    break;
                case ProcessingInstructionSyntax pi:
                    node = new ProcessingInstruction(document, pi.Target, pi.Data);
                    break;
                case DoctypeSyntax d:
                    node = new DocumentType(document, d.Name, d.PublicId ?? string.Empty, d.SystemId ?? string.Empty);
                    break;
                default:
                    continue;
            }

            parent.Insert(node, null);
            map?.Add(node, source);
            if (node is Element made)
            {
                Push(syntax, (Node?)made.TemplateContent ?? made);
            }
        }

        void Push(HtmlSyntaxNode syntax, Node parent)
        {
            var children = syntax.Children;
            for (int i = children.Length - 1; i >= 0; i--)
            {
                work.Push((children[i], parent));
            }
        }
    }

    private Element Top() => _open.Count > 0 ? _open.Peek().Element : throw new InvalidOperationException("No element is open.");

    private void Map(Node node, TextSpan? span)
    {
        if (span is { } s)
        {
            _map.Add(node, new NodeSource(s, default, s, null, false));
        }
    }
}
