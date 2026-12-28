using Kweb.Syntax.Css;

namespace Kweb.Dom.Selectors;

/// <summary>A rule that matched.</summary>
/// <typeparam name="T">Payload type.</typeparam>
/// <param name="Data">The payload.</param>
/// <param name="Specificity">Specificity of the matching complex selector.</param>
/// <param name="Order">Insertion order.</param>
/// <param name="PseudoElement">The pseudo-element the rule styles, if any.</param>
public readonly record struct RuleMatch<T>(T Data, CssSpecificity Specificity, int Order, string? PseudoElement);

/// <summary>Selectors bucketed by the id, class or tag of their subject compound.</summary>
/// <typeparam name="T">Payload type.</typeparam>
public sealed class RuleIndex<T>
{
    private readonly Dictionary<string, List<Entry>> _ids = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<Entry>> _classes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<Entry>> _types = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<Entry> _universal = [];
    private int _order;

    /// <summary>The number of complex selectors.</summary>
    public int Count => _order;

    /// <summary>Adds every complex selector of a rule.</summary>
    /// <param name="selectors">The selectors.</param>
    /// <param name="data">The payload.</param>
    /// <param name="parent">The parent rule selectors of a nested rule.</param>
    public void Add(CssSelectorList selectors, T data, CssSelectorList? parent = null)
    {
        ArgumentNullException.ThrowIfNull(selectors);
        foreach (CompiledSelector s in CompiledSelector.CompileList(selectors, parent))
        {
            var entry = new Entry(s, data, _order++);
            Simple[] subject = s.Compounds[^1];
            if (subject.OfType<IdSimple>().FirstOrDefault() is { } id)
            {
                Bucket(_ids, id.Id).Add(entry);
            }
            else if (subject.OfType<ClassSimple>().FirstOrDefault() is { } c)
            {
                Bucket(_classes, c.Name).Add(entry);
            }
            else if (subject.OfType<TypeSimple>().FirstOrDefault(t => t.Name != "*") is { } t)
            {
                Bucket(_types, t.Name).Add(entry);
            }
            else
            {
                _universal.Add(entry);
            }
        }
    }

    /// <summary>Appends the rules matching an element, in insertion order.</summary>
    /// <param name="element">The element.</param>
    /// <param name="results">Receives the matches.</param>
    /// <param name="context">The context.</param>
    /// <param name="filter">A filter holding exactly the ancestors of <paramref name="element"/>, or null.</param>
    public void Match(Element element, IList<RuleMatch<T>> results, SelectorContext? context = null, AncestorFilter? filter = null)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(results);
        context ??= new SelectorContext();
        int start = results.Count;
        if (element.IdValue is { } id && _ids.TryGetValue(id, out List<Entry>? byId))
        {
            Check(byId, element, results, context, filter);
        }

        ReadOnlySpan<string> classes = element.Classes;
        for (int i = 0; i < classes.Length; i++)
        {
            // "a" and "A" are distinct classes but share a bucket.
            bool seen = false;
            for (int j = 0; j < i; j++)
            {
                seen |= string.Equals(classes[i], classes[j], StringComparison.OrdinalIgnoreCase);
            }

            if (!seen && _classes.TryGetValue(classes[i], out List<Entry>? byClass))
            {
                Check(byClass, element, results, context, filter);
            }
        }

        if (_types.TryGetValue(element.LocalName, out List<Entry>? byType))
        {
            Check(byType, element, results, context, filter);
        }

        Check(_universal, element, results, context, filter);
        // Insertion sort: few matches per element, mostly ordered already.
        for (int i = start + 1; i < results.Count; i++)
        {
            RuleMatch<T> item = results[i];
            int j = i - 1;
            while (j >= start && results[j].Order > item.Order)
            {
                results[j + 1] = results[j];
                j--;
            }

            results[j + 1] = item;
        }
    }

    /// <summary>Walks all descendant elements in tree order, maintaining the ancestor filter.</summary>
    /// <param name="root">The root (a document).</param>
    /// <param name="visit">Receives each element and its matches; the list is reused.</param>
    /// <param name="context">The context.</param>
    public void MatchTree(Node root, Action<Element, IReadOnlyList<RuleMatch<T>>> visit, SelectorContext? context = null)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(visit);
        context ??= new SelectorContext();
        var filter = new AncestorFilter();
        var open = new Stack<Element>();
        for (Element? a = root as Element; a is not null; a = a.ParentElement)
        {
            open.Push(a);
        }

        // Push the root and its ancestors outermost first.
        foreach (Element a in open)
        {
            filter.Push(a);
        }

        open.Clear();
        var results = new List<RuleMatch<T>>();
        foreach (Element e in root.DescendantElements())
        {
            while (open.Count > 0 && !ReferenceEquals(open.Peek(), e.ParentNode))
            {
                open.Pop();
                filter.Pop();
            }

            results.Clear();
            Match(e, results, context, filter);
            visit(e, results);
            open.Push(e);
            filter.Push(e);
        }
    }

    private static List<Entry> Bucket(Dictionary<string, List<Entry>> map, string key)
    {
        if (!map.TryGetValue(key, out List<Entry>? list))
        {
            map[key] = list = [];
        }

        return list;
    }

    private static void Check(List<Entry> entries, Element element, IList<RuleMatch<T>> results, SelectorContext context, AncestorFilter? filter)
    {
        foreach (Entry entry in entries)
        {
            CompiledSelector s = entry.Selector;
            if ((filter is null || filter.MayContainAll(s.AncestorHashes)) && SelectorMatcher.Matches(s, element, context))
            {
                results.Add(new RuleMatch<T>(entry.Data, s.Specificity, entry.Order, s.PseudoElement));
            }
        }
    }

    private readonly record struct Entry(CompiledSelector Selector, T Data, int Order);
}
