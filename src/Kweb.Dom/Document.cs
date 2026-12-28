using Kweb.Syntax.Html;

namespace Kweb.Dom;

/// <summary>An HTML document: node factory, id index, focus bookkeeping and mutation queue.</summary>
public sealed class Document : Node
{
    private readonly Dictionary<string, List<Element>> _ids = new(StringComparer.Ordinal);
    private readonly List<IDomObserver> _observers = [];
    private List<DomMutation> _pending = [];

    /// <summary>Creates an empty HTML document.</summary>
    /// <param name="timeProvider">Clock for event time stamps; the system clock when null.</param>
    /// <param name="quirksMode">The quirks mode.</param>
    public Document(TimeProvider? timeProvider = null, HtmlQuirksMode quirksMode = HtmlQuirksMode.NoQuirks)
        : base(null)
    {
        TimeProvider = timeProvider ?? TimeProvider.System;
        TimeOrigin = TimeProvider.GetTimestamp();
        QuirksMode = quirksMode;
    }

    /// <summary>Raised when a listener throws; dispatch continues (DOM "report the exception").</summary>
    public event EventHandler<ListenerErrorEventArgs>? ListenerError;

    /// <summary>Raised when the mutation queue becomes non-empty, so a host can schedule <see cref="FlushMutations"/>.</summary>
    public event EventHandler? MutationsPending;

    /// <summary>The clock.</summary>
    public TimeProvider TimeProvider { get; }

    /// <summary>The quirks mode.</summary>
    public HtmlQuirksMode QuirksMode { get; }

    /// <summary>The target after the document on the event path (the host's window), if any.</summary>
    public EventTarget? EventParent { get; set; }

    /// <summary>Default actions run after dispatch for events that were not canceled.</summary>
    public IDefaultActionHandler? DefaultActions { get; set; }

    /// <summary>The element that has the <see cref="ElementState.Focus"/> flag.</summary>
    public Element? FocusedElement { get; private set; }

    /// <summary>The root element.</summary>
    public Element? DocumentElement => FirstElementChild;

    /// <summary>The <c>head</c> element.</summary>
    public Element? Head => DocumentElement?.Children.FirstOrDefault(e => e.Kind == HtmlElementKind.Head);

    /// <summary>The <c>body</c> element.</summary>
    public Element? Body => DocumentElement?.Children.FirstOrDefault(e => e.Kind == HtmlElementKind.Body);

    /// <inheritdoc/>
    public override NodeType NodeType => NodeType.Document;

    /// <inheritdoc/>
    public override string NodeName => "#document";

    /// <inheritdoc/>
    public override string? TextContent
    {
        get => null;
        set { }
    }

    internal long TimeOrigin { get; }

    private protected override bool CanHaveChildren => true;

    /// <summary>Creates an HTML element; the name is ASCII-lower-cased.</summary>
    /// <param name="localName">The name.</param>
    /// <returns>The element.</returns>
    public Element CreateElement(string localName)
    {
        ArgumentNullException.ThrowIfNull(localName);
        DomNames.ValidateElementName(localName);
        return new Element(this, DomNames.AsciiLower(localName), HtmlNamespace.Html, null);
    }

    /// <summary>Creates an element in a namespace; the name keeps its case.</summary>
    /// <param name="ns">The namespace.</param>
    /// <param name="localName">The local name.</param>
    /// <returns>The element.</returns>
    public Element CreateElementNS(HtmlNamespace ns, string localName)
    {
        ArgumentNullException.ThrowIfNull(localName);
        DomNames.ValidateElementName(localName);
        return new Element(this, localName, ns, null);
    }

    /// <summary>Creates a text node.</summary>
    /// <param name="data">The data.</param>
    /// <returns>The node.</returns>
    public Text CreateTextNode(string data) => new(this, data ?? string.Empty);

    /// <summary>Creates a comment.</summary>
    /// <param name="data">The data.</param>
    /// <returns>The node.</returns>
    public Comment CreateComment(string data) => new(this, data ?? string.Empty);

    /// <summary>Creates a document fragment.</summary>
    /// <returns>The fragment.</returns>
    public DocumentFragment CreateDocumentFragment() => new(this);

    /// <summary>Creates a doctype.</summary>
    /// <param name="name">The name.</param>
    /// <param name="publicId">Public identifier.</param>
    /// <param name="systemId">System identifier.</param>
    /// <returns>The doctype.</returns>
    public DocumentType CreateDocumentType(string name, string publicId = "", string systemId = "") => new(this, name, publicId, systemId);

    /// <summary>The first connected element in tree order with the id.</summary>
    /// <param name="id">The id.</param>
    /// <returns>The element or null.</returns>
    public Element? GetElementById(string id)
    {
        if (string.IsNullOrEmpty(id) || !_ids.TryGetValue(id, out List<Element>? list))
        {
            return null;
        }

        Element best = list[0];
        for (int i = 1; i < list.Count; i++)
        {
            if ((best.CompareDocumentPosition(list[i]) & DocumentPositions.Preceding) != 0)
            {
                best = list[i];
            }
        }

        return best;
    }

    /// <summary>Registers an internal mutation observer.</summary>
    /// <param name="observer">The observer.</param>
    public void AddObserver(IDomObserver observer)
    {
        ArgumentNullException.ThrowIfNull(observer);
        _observers.Add(observer);
    }

    /// <summary>Unregisters an observer.</summary>
    /// <param name="observer">The observer.</param>
    public void RemoveObserver(IDomObserver observer) => _observers.Remove(observer);

    /// <summary>Delivers all queued mutations to the observers in one batch.</summary>
    public void FlushMutations()
    {
        if (_pending.Count == 0)
        {
            return;
        }

        List<DomMutation> batch = _pending;
        _pending = [];
        foreach (IDomObserver observer in _observers.ToArray())
        {
            observer.OnMutations(batch);
        }
    }

    internal override Node CloneShallow(Document document) => new Document(TimeProvider, QuirksMode);

    internal void ReportListenerError(Event e, Exception exception) => ListenerError?.Invoke(this, new ListenerErrorEventArgs(e, exception));

    internal void IdChanged(Element element, string? oldId, string? newId)
    {
        if (!element.IsConnected)
        {
            return;
        }

        Unregister(element, oldId);
        Register(element, newId);
    }

    internal void SetFocused(Element? element)
    {
        Element? old = FocusedElement;
        if (ReferenceEquals(old, element))
        {
            return;
        }

        FocusedElement = element;
        old?.ChangeState(ElementState.Focus | ElementState.FocusVisible, false);
        element?.ChangeState(ElementState.Focus, true);
        var within = new HashSet<Element>();
        for (Element? e = element; e is not null; e = e.ParentElement)
        {
            within.Add(e);
        }

        for (Element? e = old; e is not null; e = e.ParentElement)
        {
            if (!within.Contains(e))
            {
                e.ChangeState(ElementState.FocusWithin, false);
            }
        }

        foreach (Element e in within)
        {
            e.ChangeState(ElementState.FocusWithin, true);
        }
    }

    internal void NodeInserted(Node parent, Node node)
    {
        if (parent.IsConnected)
        {
            ForEachElement(node, e => Register(e, e.Id));
        }

        if (_observers.Count > 0)
        {
            Queue(new DomMutation(DomMutationKind.ChildList, parent)
            {
                AddedNode = node,
                PreviousSibling = node.PreviousSibling,
                NextSibling = node.NextSibling,
            });
        }
    }

    // Focus fix-up: a removed subtree loses focus before it is unlinked.
    internal void NodeRemoving(Node node)
    {
        if (FocusedElement is { } focused && node.Contains(focused))
        {
            SetFocused(null);
        }

        if (node.IsConnected)
        {
            ForEachElement(node, e => Unregister(e, e.Id));
        }
    }

    internal void NodeRemoved(Node parent, Node node, Node? previous, Node? next)
    {
        if (_observers.Count > 0)
        {
            Queue(new DomMutation(DomMutationKind.ChildList, parent) { RemovedNode = node, PreviousSibling = previous, NextSibling = next });
        }
    }

    internal void CharacterDataChanged(CharacterData node, string old)
    {
        if (_observers.Count > 0)
        {
            Queue(new DomMutation(DomMutationKind.CharacterData, node) { OldValue = old });
        }
    }

    internal void AttributeChanged(Element element, string name, string? old)
    {
        if (_observers.Count > 0)
        {
            Queue(new DomMutation(DomMutationKind.Attributes, element) { AttributeName = name, OldValue = old });
        }
    }

    internal void StateChanged(Element element, ElementState old)
    {
        if (_observers.Count > 0)
        {
            Queue(new DomMutation(DomMutationKind.State, element) { OldState = old });
        }
    }

    private static void ForEachElement(Node node, Action<Element> action)
    {
        if (node is Element self)
        {
            action(self);
        }

        foreach (Element e in node.DescendantElements())
        {
            action(e);
        }
    }

    private void Queue(DomMutation mutation)
    {
        _pending.Add(mutation);
        if (_pending.Count == 1)
        {
            MutationsPending?.Invoke(this, EventArgs.Empty);
        }
    }

    private void Register(Element element, string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return;
        }

        if (!_ids.TryGetValue(id, out List<Element>? list))
        {
            _ids[id] = list = [];
        }

        list.Add(element);
    }

    private void Unregister(Element element, string? id)
    {
        if (!string.IsNullOrEmpty(id) && _ids.TryGetValue(id, out List<Element>? list))
        {
            list.Remove(element);
            if (list.Count == 0)
            {
                _ids.Remove(id);
            }
        }
    }
}
