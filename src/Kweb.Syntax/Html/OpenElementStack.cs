using System.Collections;

namespace Kweb.Syntax.Html;

/// <summary>
/// The stack of open elements. Behaves like a list, but additionally tracks how many
/// HTML-namespace elements of each local name are on the stack, so that the "has an element
/// in scope" checks can fail in O(1) instead of scanning the whole stack. Without this, deeply
/// nested hostile input (<c>&lt;div&gt;</c> repeated 100 000 times) would take quadratic time.
/// </summary>
internal sealed class OpenElementStack : IEnumerable<HtmlNode>
{
    private readonly List<HtmlNode> _items = [];
    private readonly HashSet<HtmlNode> _members = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<string, int> _htmlCounts = new(StringComparer.Ordinal);

    public int Count => _items.Count;

    public HtmlNode this[int index]
    {
        get => _items[index];
        set
        {
            HtmlNode old = _items[index];
            _members.Remove(old);
            Track(old, -1);
            _members.Add(value);
            _items[index] = value;
            Track(value, 1);
        }
    }

    public void Add(HtmlNode node)
    {
        _members.Add(node);
        _items.Add(node);
        Track(node, 1);
    }

    public void Insert(int index, HtmlNode node)
    {
        _members.Add(node);
        _items.Insert(index, node);
        Track(node, 1);
    }

    public void RemoveAt(int index)
    {
        HtmlNode node = _items[index];
        _items.RemoveAt(index);
        _members.Remove(node);
        Track(node, -1);
    }

    /// <summary>O(1) membership test (reference equality).</summary>
    public bool Contains(HtmlNode node) => _members.Contains(node);

    public int LastIndexOf(HtmlNode node) => _members.Contains(node) ? _items.LastIndexOf(node) : -1;

    public int FindLastIndex(Predicate<HtmlNode> match) => _items.FindLastIndex(match);

    public HtmlNode? Find(Predicate<HtmlNode> match) => _items.Find(match);

    /// <summary>Number of HTML-namespace elements with this local name currently on the stack.</summary>
    public int HtmlCount(string name) => _htmlCounts.TryGetValue(name, out int count) ? count : 0;

    public List<HtmlNode>.Enumerator GetEnumerator() => _items.GetEnumerator();

    IEnumerator<HtmlNode> IEnumerable<HtmlNode>.GetEnumerator() => _items.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => _items.GetEnumerator();

    private void Track(HtmlNode node, int delta)
    {
        if (node.Kind != HtmlSyntaxKind.Element || node.Namespace != HtmlNamespace.Html || node.Name is null)
        {
            return;
        }

        _htmlCounts[node.Name] = HtmlCount(node.Name) + delta;
    }
}
