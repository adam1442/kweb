using System.Text;
using Kweb.Syntax.Html;

namespace Kweb.Dom;

/// <summary>Node types of the DOM Standard.</summary>
public enum NodeType
{
    /// <summary>Not a node type.</summary>
    None = 0,

    /// <summary>An element.</summary>
    Element = 1,

    /// <summary>A text node.</summary>
    Text = 3,

    /// <summary>A processing instruction.</summary>
    ProcessingInstruction = 7,

    /// <summary>A comment.</summary>
    Comment = 8,

    /// <summary>A document.</summary>
    Document = 9,

    /// <summary>A doctype.</summary>
    DocumentType = 10,

    /// <summary>A document fragment.</summary>
    DocumentFragment = 11,
}

/// <summary>Result of <see cref="Node.CompareDocumentPosition"/> (DOM Standard §4.4).</summary>
[Flags]
public enum DocumentPositions
{
    /// <summary>Same node.</summary>
    None = 0,

    /// <summary>Different trees.</summary>
    Disconnected = 1,

    /// <summary>The other node precedes this one.</summary>
    Preceding = 2,

    /// <summary>The other node follows this one.</summary>
    Following = 4,

    /// <summary>The other node is an ancestor.</summary>
    Contains = 8,

    /// <summary>The other node is a descendant.</summary>
    ContainedBy = 16,

    /// <summary>The order is implementation specific.</summary>
    ImplementationSpecific = 32,
}

/// <summary>A node argument of <c>append()</c> and friends: a node, or a string that becomes a text node.</summary>
public readonly struct NodeOrText : IEquatable<NodeOrText>
{
    private NodeOrText(Node? node, string? text)
    {
        Node = node;
        Text = text;
    }

    /// <summary>The node, if this is a node.</summary>
    public Node? Node { get; }

    /// <summary>The text, if this is a string.</summary>
    public string? Text { get; }

    /// <summary>Wraps a node.</summary>
    /// <param name="node">The node.</param>
    public static implicit operator NodeOrText(Node node) => new(node, null);

    /// <summary>Wraps a string.</summary>
    /// <param name="text">The text.</param>
    public static implicit operator NodeOrText(string text) => new(null, text);

    /// <summary>Wraps a node.</summary>
    /// <param name="node">The node.</param>
    /// <returns>The wrapper.</returns>
    public static NodeOrText FromNode(Node node) => node;

    /// <summary>Wraps a string.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The wrapper.</returns>
    public static NodeOrText FromString(string text) => text;

    /// <summary>Equality.</summary>
    /// <param name="left">Left.</param>
    /// <param name="right">Right.</param>
    /// <returns>Whether equal.</returns>
    public static bool operator ==(NodeOrText left, NodeOrText right) => left.Equals(right);

    /// <summary>Inequality.</summary>
    /// <param name="left">Left.</param>
    /// <param name="right">Right.</param>
    /// <returns>Whether different.</returns>
    public static bool operator !=(NodeOrText left, NodeOrText right) => !left.Equals(right);

    /// <inheritdoc/>
    public bool Equals(NodeOrText other) => ReferenceEquals(Node, other.Node) && string.Equals(Text, other.Text, StringComparison.Ordinal);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is NodeOrText other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Node, Text);
}

/// <summary>A DOM node. Trees are mutable and not thread safe: use a document from one thread.</summary>
public abstract class Node : EventTarget
{
    private Node? _parent;
    private Node? _first;
    private Node? _last;
    private Node? _previous;
    private Node? _next;
    private Dictionary<Element, int>? _elementIndex;

    private bool _connected;

    private protected Node(Document? document)
    {
        NodeDocument = document ?? (Document)this;
        _connected = document is null;
    }

    /// <summary>The node type.</summary>
    public abstract NodeType NodeType { get; }

    /// <summary>The <c>nodeName</c>.</summary>
    public abstract string NodeName { get; }

    /// <summary>The node document; a document is its own node document.</summary>
    public Document NodeDocument { get; private set; }

    /// <summary>The DOM <c>ownerDocument</c>: null for documents.</summary>
    public Document? OwnerDocument => this is Document ? null : NodeDocument;

    /// <summary>The parent node.</summary>
    public Node? ParentNode => _parent;

    /// <summary>The parent if it is an element.</summary>
    public Element? ParentElement => _parent as Element;

    /// <summary>The first child.</summary>
    public Node? FirstChild => _first;

    /// <summary>The last child.</summary>
    public Node? LastChild => _last;

    /// <summary>The previous sibling.</summary>
    public Node? PreviousSibling => _previous;

    /// <summary>The next sibling.</summary>
    public Node? NextSibling => _next;

    /// <summary>Whether the node has children.</summary>
    public bool HasChildNodes => _first is not null;

    /// <summary>The number of child nodes.</summary>
    public int ChildNodeCount { get; private set; }

    /// <summary>The children; the current child may be removed while enumerating.</summary>
    public IEnumerable<Node> ChildNodes
    {
        get
        {
            for (Node? c = _first; c is not null;)
            {
                Node? next = c._next;
                yield return c;
                c = next;
            }
        }
    }

    /// <summary>The element children.</summary>
    public IEnumerable<Element> Children => ChildNodes.OfType<Element>();

    /// <summary>The first element child.</summary>
    public Element? FirstElementChild
    {
        get
        {
            Node? c = _first;
            while (c is not null and not Element)
            {
                c = c._next;
            }

            return (Element?)c;
        }
    }

    /// <summary>The next sibling that is an element.</summary>
    public Element? NextElementSibling
    {
        get
        {
            Node? c = _next;
            while (c is not null and not Element)
            {
                c = c._next;
            }

            return (Element?)c;
        }
    }

    /// <summary>The previous sibling that is an element.</summary>
    public Element? PreviousElementSibling
    {
        get
        {
            Node? c = _previous;
            while (c is not null and not Element)
            {
                c = c._previous;
            }

            return (Element?)c;
        }
    }

    /// <summary>The root of the tree containing this node.</summary>
    public Node RootNode
    {
        get
        {
            Node n = this;
            while (n._parent is not null)
            {
                n = n._parent;
            }

            return n;
        }
    }

    /// <summary>Whether the node is in a document tree.</summary>
    public bool IsConnected => _connected;

    /// <summary>The <c>textContent</c> of the node (null for documents and doctypes).</summary>
    public virtual string? TextContent
    {
        get
        {
            var sb = new StringBuilder();
            foreach (Node n in Descendants())
            {
                if (n is Text t)
                {
                    sb.Append(t.Data);
                }
            }

            return sb.ToString();
        }

        set => ReplaceAll(string.IsNullOrEmpty(value) ? null : new Text(NodeDocument, value));
    }

    private protected virtual bool CanHaveChildren => false;

    /// <summary>All descendants in tree order. The tree must not be mutated while enumerating.</summary>
    /// <returns>The descendants, excluding this node.</returns>
    public IEnumerable<Node> Descendants()
    {
        Node? n = _first;
        while (n is not null)
        {
            yield return n;
            n = n.NextInTree(this);
        }
    }

    /// <summary>All descendant elements in tree order.</summary>
    /// <returns>The elements.</returns>
    public IEnumerable<Element> DescendantElements()
    {
        for (Node? n = _first; n is not null; n = n.NextInTree(this))
        {
            if (n is Element e)
            {
                yield return e;
            }
        }
    }

    /// <summary>Whether <paramref name="other"/> is this node or a descendant of it.</summary>
    /// <param name="other">The other node.</param>
    /// <returns>Inclusive-descendant test.</returns>
    public bool Contains(Node? other)
    {
        for (; other is not null; other = other._parent)
        {
            if (ReferenceEquals(other, this))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The DOM <c>compareDocumentPosition</c>.</summary>
    /// <param name="other">The other node.</param>
    /// <returns>Position of <paramref name="other"/> relative to this node.</returns>
    public DocumentPositions CompareDocumentPosition(Node other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (ReferenceEquals(other, this))
        {
            return DocumentPositions.None;
        }

        List<Node> mine = Chain(this);
        List<Node> theirs = Chain(other);
        if (!ReferenceEquals(mine[0], theirs[0]))
        {
            // The order between trees must be consistent; hash codes give a stable one.
            return DocumentPositions.Disconnected | DocumentPositions.ImplementationSpecific
                | (mine[0].GetHashCode() < theirs[0].GetHashCode() ? DocumentPositions.Following : DocumentPositions.Preceding);
        }

        int i = 1;
        while (i < mine.Count && i < theirs.Count && ReferenceEquals(mine[i], theirs[i]))
        {
            i++;
        }

        if (i == mine.Count)
        {
            return DocumentPositions.ContainedBy | DocumentPositions.Following;
        }

        if (i == theirs.Count)
        {
            return DocumentPositions.Contains | DocumentPositions.Preceding;
        }

        for (Node? s = mine[i]._next; s is not null; s = s._next)
        {
            if (ReferenceEquals(s, theirs[i]))
            {
                return DocumentPositions.Following;
            }
        }

        return DocumentPositions.Preceding;
    }

    /// <summary>Appends a child.</summary>
    /// <typeparam name="T">Node type.</typeparam>
    /// <param name="node">The node.</param>
    /// <returns><paramref name="node"/>.</returns>
    public T AppendChild<T>(T node)
        where T : Node => InsertBefore(node, null);

    /// <summary>Inserts <paramref name="node"/> before <paramref name="child"/> (DOM "pre-insert").</summary>
    /// <typeparam name="T">Node type.</typeparam>
    /// <param name="node">The node.</param>
    /// <param name="child">The reference child, or null to append.</param>
    /// <returns><paramref name="node"/>.</returns>
    public T InsertBefore<T>(T node, Node? child)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(node);
        EnsureValidity(node, child, replacing: null);
        Insert(node, ReferenceEquals(child, node) ? node._next : child);
        return node;
    }

    /// <summary>Removes a child.</summary>
    /// <typeparam name="T">Node type.</typeparam>
    /// <param name="child">The child.</param>
    /// <returns><paramref name="child"/>.</returns>
    public T RemoveChild<T>(T child)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(child);
        if (!ReferenceEquals(child.ParentNode, this))
        {
            throw new DomException("NotFoundError", "The node is not a child of this node.");
        }

        Unlink(child);
        return child;
    }

    /// <summary>Replaces <paramref name="child"/> with <paramref name="node"/>.</summary>
    /// <param name="node">The replacement.</param>
    /// <param name="child">The child to replace.</param>
    /// <returns>The replaced child.</returns>
    public Node ReplaceChild(Node node, Node child)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(child);
        EnsureValidity(node, child, replacing: child);
        if (ReferenceEquals(node, child))
        {
            return child;
        }

        Node? reference = ReferenceEquals(child._next, node) ? node._next : child._next;
        Unlink(child);
        Insert(node, reference);
        return child;
    }

    /// <summary>Removes this node from its parent, if any.</summary>
    public void Remove() => _parent?.Unlink(this);

    /// <summary>Appends nodes or strings.</summary>
    /// <param name="nodes">The nodes.</param>
    public void Append(params NodeOrText[] nodes) => InsertConverted(nodes, null);

    /// <summary>Prepends nodes or strings.</summary>
    /// <param name="nodes">The nodes.</param>
    public void Prepend(params NodeOrText[] nodes) => InsertConverted(nodes, _first);

    /// <summary>Replaces all children.</summary>
    /// <param name="nodes">The new children.</param>
    public void ReplaceChildren(params NodeOrText[] nodes)
    {
        Node node = Convert(nodes);
        EnsureValidity(node, null, replacing: null, ignoreChildren: true);
        ReplaceAll(node);
    }

    /// <summary>Inserts nodes before this node.</summary>
    /// <param name="nodes">The nodes.</param>
    public void Before(params NodeOrText[] nodes)
    {
        if (_parent is not { } parent)
        {
            return;
        }

        Node? previous = _previous;
        while (previous is not null && IsAmong(previous, nodes))
        {
            previous = previous._previous;
        }

        Node node = Convert(nodes);
        Node? reference = previous is null ? parent._first : previous._next;
        parent.InsertBefore(node, reference);
    }

    /// <summary>Inserts nodes after this node.</summary>
    /// <param name="nodes">The nodes.</param>
    public void After(params NodeOrText[] nodes)
    {
        if (_parent is not { } parent)
        {
            return;
        }

        Node? next = ViableNext(nodes);
        parent.InsertBefore(Convert(nodes), next);
    }

    /// <summary>Replaces this node with other nodes.</summary>
    /// <param name="nodes">The replacements.</param>
    public void ReplaceWith(params NodeOrText[] nodes)
    {
        if (_parent is not { } parent)
        {
            return;
        }

        Node? next = ViableNext(nodes);
        Node node = Convert(nodes);
        if (ReferenceEquals(_parent, parent))
        {
            parent.ReplaceChild(node, this);
        }
        else
        {
            parent.InsertBefore(node, next);
        }
    }

    /// <summary>Clones the node.</summary>
    /// <param name="deep">Whether to clone descendants.</param>
    /// <returns>The clone, owned by the same document (a cloned document owns itself).</returns>
    public Node CloneNode(bool deep = false)
    {
        Node copy = CloneShallow(NodeDocument);
        if (!deep)
        {
            return copy;
        }

        var work = new Stack<(Node Source, Node Target)>();
        work.Push((this, copy));
        while (work.Count > 0)
        {
            (Node source, Node target) = work.Pop();
            if (source is Element { TemplateContent: { } from } && target is Element { TemplateContent: { } to })
            {
                work.Push((from, to));
            }

            for (Node? c = source._first; c is not null; c = c._next)
            {
                Node childCopy = c.CloneShallow(target.NodeDocument);
                target.Insert(childCopy, null);
                work.Push((c, childCopy));
            }
        }

        return copy;
    }

    internal Node? NextInTree(Node root)
    {
        if (_first is not null)
        {
            return _first;
        }

        for (Node? n = this; n is not null && !ReferenceEquals(n, root); n = n._parent)
        {
            if (n._next is not null)
            {
                return n._next;
            }
        }

        return null;
    }

    internal void ReplaceAll(Node? node)
    {
        while (_first is not null)
        {
            Unlink(_first);
        }

        if (node is not null)
        {
            Insert(node, null);
        }
    }

    // Insertion without validity checks (callers validate; the builder trusts the parser's tree).
    internal void Insert(Node node, Node? before)
    {
        if (node is DocumentFragment)
        {
            while (node._first is { } child)
            {
                node.Unlink(child);
                Insert(child, before);
            }

            return;
        }

        node._parent?.Unlink(node);
        if (!ReferenceEquals(node.NodeDocument, NodeDocument))
        {
            Adopt(node, NodeDocument);
        }

        node._parent = this;
        node._next = before;
        node._previous = before is null ? _last : before._previous;
        if (node._previous is null)
        {
            _first = node;
        }
        else
        {
            node._previous._next = node;
        }

        if (before is null)
        {
            _last = node;
        }
        else
        {
            before._previous = node;
        }

        ChildNodeCount++;
        _elementIndex = null;
        if (_connected)
        {
            SetConnected(node, true);
        }

        NodeDocument.NodeInserted(this, node);
    }

    internal abstract Node CloneShallow(Document document);

    private protected override EventTarget? GetEventParent(Event e) => _parent;

    // 1-based position of an element child, counted from the start or the end.
    internal int ElementChildIndex(Element child, bool fromEnd)
    {
        if (_elementIndex is null)
        {
            _elementIndex = [];
            int i = 0;
            foreach (Element e in Children)
            {
                _elementIndex[e] = ++i;
            }
        }

        return fromEnd ? _elementIndex.Count + 1 - _elementIndex[child] : _elementIndex[child];
    }

    // Cached so that building a tree stays linear however deep it is.
    private static void SetConnected(Node root, bool value)
    {
        for (Node? n = root; n is not null; n = n.NextInTree(root))
        {
            n._connected = value;
        }
    }

    private static List<Node> Chain(Node node)
    {
        var chain = new List<Node>();
        for (Node? n = node; n is not null; n = n._parent)
        {
            chain.Add(n);
        }

        chain.Reverse();
        return chain;
    }

    private static void Adopt(Node root, Document document)
    {
        var work = new Stack<Node>();
        work.Push(root);
        while (work.Count > 0)
        {
            Node n = work.Pop();
            n.NodeDocument = document;
            if (n is Element { TemplateContent: { } content })
            {
                work.Push(content);
            }

            for (Node? c = n._first; c is not null; c = c._next)
            {
                work.Push(c);
            }
        }
    }

    private static bool IsAmong(Node node, NodeOrText[] nodes) => Array.Exists(nodes, n => ReferenceEquals(n.Node, node));

    private Node? ViableNext(NodeOrText[] nodes)
    {
        Node? next = _next;
        while (next is not null && IsAmong(next, nodes))
        {
            next = next._next;
        }

        return next;
    }

    private void InsertConverted(NodeOrText[] nodes, Node? before)
    {
        Node node = Convert(nodes);
        InsertBefore(node, before);
    }

    private Node Convert(NodeOrText[] nodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        if (nodes.Length == 1)
        {
            return nodes[0].Node ?? new Text(NodeDocument, nodes[0].Text ?? string.Empty);
        }

        var fragment = new DocumentFragment(NodeDocument);
        foreach (NodeOrText item in nodes)
        {
            fragment.AppendChild(item.Node ?? new Text(NodeDocument, item.Text ?? string.Empty));
        }

        return fragment;
    }

    private void Unlink(Node child)
    {
        Node? previous = child._previous;
        Node? next = child._next;
        NodeDocument.NodeRemoving(child);
        if (previous is null)
        {
            _first = next;
        }
        else
        {
            previous._next = next;
        }

        if (next is null)
        {
            _last = previous;
        }
        else
        {
            next._previous = previous;
        }

        child._parent = null;
        child._previous = null;
        child._next = null;
        if (child._connected)
        {
            SetConnected(child, false);
        }

        ChildNodeCount--;
        _elementIndex = null;
        NodeDocument.NodeRemoved(this, child, previous, next);
    }

    // DOM Standard "ensure pre-insert validity" and the extra rules of "replace".
    private void EnsureValidity(Node node, Node? child, Node? replacing, bool ignoreChildren = false)
    {
        if (!CanHaveChildren)
        {
            throw Hierarchy("This node type cannot have children.");
        }

        if (node.Contains(this))
        {
            throw Hierarchy("A node cannot be inserted into itself or its descendants.");
        }

        if (child is not null && !ReferenceEquals(child.ParentNode, this))
        {
            throw new DomException("NotFoundError", "The reference node is not a child of this node.");
        }

        if (node is Document)
        {
            throw Hierarchy("A document cannot be a child.");
        }

        if (this is not Document)
        {
            if (node is DocumentType)
            {
                throw Hierarchy("A doctype can only be a child of a document.");
            }

            return;
        }

        IEnumerable<Node> incoming = node is DocumentFragment ? node.ChildNodes : [node];
        int elements = 0;
        foreach (Node n in incoming)
        {
            if (n is Text)
            {
                throw Hierarchy("Text cannot be a child of a document.");
            }

            elements += n is Element ? 1 : 0;
        }

        List<Node> existing = ignoreChildren ? [] : ChildNodes.Where(c => !ReferenceEquals(c, replacing) && !ReferenceEquals(c, node)).ToList();
        int index = child is null ? existing.Count : existing.IndexOf(child);
        if (index < 0)
        {
            // "replace": the reference is the replaced child, which is not in the list.
            index = ChildNodes.TakeWhile(c => !ReferenceEquals(c, child)).Count(c => !ReferenceEquals(c, node));
        }

        if (elements > 1 || (elements == 1 && existing.Exists(c => c is Element)))
        {
            throw Hierarchy("A document can have only one element child.");
        }

        if (elements == 1 && existing.Skip(index).Any(c => c is DocumentType))
        {
            throw Hierarchy("The document element cannot precede the doctype.");
        }

        if (node is DocumentType && (existing.Exists(c => c is DocumentType) || existing.Take(index).Any(c => c is Element)))
        {
            throw Hierarchy("Only one doctype is allowed, before the document element.");
        }
    }

    private static DomException Hierarchy(string message) => new("HierarchyRequestError", message);
}

/// <summary>A node holding character data.</summary>
public abstract class CharacterData : Node
{
    private string _data;

    private protected CharacterData(Document document, string data)
        : base(document) => _data = data;

    /// <summary>The character data.</summary>
    public string Data
    {
        get => _data;
        set
        {
            string old = _data;
            _data = value ?? string.Empty;
            NodeDocument.CharacterDataChanged(this, old);
        }
    }

    /// <inheritdoc/>
    public override string? TextContent
    {
        get => Data;
        set => Data = value ?? string.Empty;
    }

    /// <summary>Appends to the data.</summary>
    /// <param name="data">Text to append.</param>
    public void AppendData(string data) => Data = _data + data;
}

/// <summary>A text node.</summary>
public sealed class Text : CharacterData
{
    internal Text(Document document, string data)
        : base(document, data)
    {
    }

    /// <inheritdoc/>
    public override NodeType NodeType => NodeType.Text;

    /// <inheritdoc/>
    public override string NodeName => "#text";

    internal override Node CloneShallow(Document document) => new Text(document, Data);
}

/// <summary>A comment.</summary>
public sealed class Comment : CharacterData
{
    internal Comment(Document document, string data)
        : base(document, data)
    {
    }

    /// <inheritdoc/>
    public override NodeType NodeType => NodeType.Comment;

    /// <inheritdoc/>
    public override string NodeName => "#comment";

    internal override Node CloneShallow(Document document) => new Comment(document, Data);
}

/// <summary>A processing instruction.</summary>
public sealed class ProcessingInstruction : CharacterData
{
    internal ProcessingInstruction(Document document, string target, string data)
        : base(document, data) => Target = target;

    /// <summary>The target.</summary>
    public string Target { get; }

    /// <inheritdoc/>
    public override NodeType NodeType => NodeType.ProcessingInstruction;

    /// <inheritdoc/>
    public override string NodeName => Target;

    internal override Node CloneShallow(Document document) => new ProcessingInstruction(document, Target, Data);
}

/// <summary>A doctype.</summary>
public sealed class DocumentType : Node
{
    internal DocumentType(Document document, string name, string publicId, string systemId)
        : base(document)
    {
        Name = name;
        PublicId = publicId;
        SystemId = systemId;
    }

    /// <summary>The name.</summary>
    public string Name { get; }

    /// <summary>The public identifier.</summary>
    public string PublicId { get; }

    /// <summary>The system identifier.</summary>
    public string SystemId { get; }

    /// <inheritdoc/>
    public override NodeType NodeType => NodeType.DocumentType;

    /// <inheritdoc/>
    public override string NodeName => Name;

    /// <inheritdoc/>
    public override string? TextContent
    {
        get => null;
        set { }
    }

    internal override Node CloneShallow(Document document) => new DocumentType(document, Name, PublicId, SystemId);
}

/// <summary>A document fragment.</summary>
public sealed class DocumentFragment : Node
{
    internal DocumentFragment(Document document)
        : base(document)
    {
    }

    /// <inheritdoc/>
    public override NodeType NodeType => NodeType.DocumentFragment;

    /// <inheritdoc/>
    public override string NodeName => "#document-fragment";

    private protected override bool CanHaveChildren => true;

    /// <summary>The first descendant element with the given id.</summary>
    /// <param name="id">The id.</param>
    /// <returns>The element or null.</returns>
    public Element? GetElementById(string id) =>
        string.IsNullOrEmpty(id) ? null : DescendantElements().FirstOrDefault(e => string.Equals(e.Id, id, StringComparison.Ordinal));

    internal override Node CloneShallow(Document document) => new DocumentFragment(document);
}
