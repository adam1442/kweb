using Kweb.Syntax.Css;

namespace Kweb.Dom.Selectors;

/// <summary>
/// For a set of selectors, answers which elements may change their match result after a DOM change.
/// The answer is a superset of the affected elements.
/// </summary>
public sealed class InvalidationSets
{
    private readonly Dictionary<string, HashSet<Path>> _paths = new(StringComparer.Ordinal);
    private bool _usesHas;
    private bool _usesDirection;
    private bool _usesIndeterminate;

    // A step from the changed element towards the subjects that may be affected.
    private enum Move
    {
        Child,
        Descendant,
        Next,
        Subsequent,
        Parent,
        Ancestor,
        Previous,
        Preceding,
        SelfOrDescendant,
        AnySibling,
    }

    /// <summary>Adds the selectors of a rule.</summary>
    /// <param name="selectors">The selectors.</param>
    /// <param name="parent">The parent rule selectors of a nested rule.</param>
    public void Add(CssSelectorList selectors, CssSelectorList? parent = null)
    {
        ArgumentNullException.ThrowIfNull(selectors);
        foreach (CompiledSelector s in CompiledSelector.CompileList(selectors, parent))
        {
            Collect(s, [], null);
        }
    }

    /// <summary>Elements affected by an attribute change that has already happened.</summary>
    /// <param name="element">The element.</param>
    /// <param name="name">The attribute name.</param>
    /// <param name="oldValue">The value before, or null if it was absent.</param>
    /// <returns>The elements to recompute.</returns>
    public IReadOnlySet<Element> ForAttribute(Element element, string name, string? oldValue)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(name);
        var result = new HashSet<Element>();
        string lower = DomNames.AsciiLower(name);
        if (_usesDirection && lower is "dir" or "type" or "value")
        {
            // dir=auto looks at descendants, so these can change the direction of ancestors too.
            AddSubtree(element.RootNode, result);
            return result;
        }

        Apply("a:" + lower, element, result);
        if (lower == "class")
        {
            // Only classes that were added or removed matter.
            var changed = new HashSet<string>(DomTokenList.Split(oldValue), StringComparer.Ordinal);
            changed.SymmetricExceptWith(element.Classes.ToArray());
            foreach (string c in changed)
            {
                Apply("c:" + DomNames.AsciiLower(c), element, result);
            }
        }
        else if (lower == "id")
        {
            Apply("i:" + DomNames.AsciiLower(oldValue ?? string.Empty), element, result);
            Apply("i:" + DomNames.AsciiLower(element.Id), element, result);
        }

        return result;
    }

    /// <summary>Elements affected by state flag changes.</summary>
    /// <param name="element">The element.</param>
    /// <param name="changed">The flags that changed.</param>
    /// <returns>The elements to recompute.</returns>
    public IReadOnlySet<Element> ForState(Element element, ElementState changed)
    {
        ArgumentNullException.ThrowIfNull(element);
        var result = new HashSet<Element>();
        for (int bit = 0; bit < 31; bit++)
        {
            if (((int)changed & (1 << bit)) != 0)
            {
                Apply(StateKey((ElementState)(1 << bit)), element, result);
            }
        }

        return result;
    }

    /// <summary>Elements affected by children added to or removed from <paramref name="parent"/> (conservative).</summary>
    /// <param name="parent">The parent.</param>
    /// <returns>The elements to recompute, among those in the parent's tree.</returns>
    public IReadOnlySet<Element> ForChildList(Node parent)
    {
        ArgumentNullException.ThrowIfNull(parent);
        var result = new HashSet<Element>();
        if (_usesHas || _usesDirection || _usesIndeterminate || parent is not Element element)
        {
            AddSubtree(parent.RootNode, result);
            return result;
        }

        for (Element? e = element; e is not null; e = e.NextElementSibling)
        {
            AddSubtree(e, result);
        }

        return result;
    }

    /// <summary>Elements affected by one mutation record.</summary>
    /// <param name="mutation">The record.</param>
    /// <returns>The elements to recompute.</returns>
    public IReadOnlySet<Element> For(DomMutation mutation)
    {
        ArgumentNullException.ThrowIfNull(mutation);
        switch (mutation)
        {
            case { Kind: DomMutationKind.Attributes, Target: Element e, AttributeName: { } name }:
                return WithRadioGroup(e, ForAttribute(e, name, mutation.OldValue));
            case { Kind: DomMutationKind.State, Target: Element e }:
                return WithRadioGroup(e, ForState(e, e.State ^ mutation.OldState));
            case { Kind: DomMutationKind.ChildList }:
                var set = new HashSet<Element>(ForChildList(mutation.Target));
                if (mutation.AddedNode is { } added)
                {
                    AddSubtree(added, set);
                }

                return set;
            case { Kind: DomMutationKind.CharacterData, Target.ParentNode: { } parent }:
                return ForChildList(parent);
            default:
                return new HashSet<Element>();
        }
    }

    // :indeterminate on a radio button depends on the other buttons of its group, wherever they are in the tree (conservative).
    private IReadOnlySet<Element> WithRadioGroup(Element changed, IReadOnlySet<Element> affected)
    {
        if (!_usesIndeterminate || !changed.IsHtml || changed.LocalName != "input")
        {
            return affected;
        }

        var all = new HashSet<Element>(affected);
        AddSubtree(changed.RootNode, all);
        return all;
    }

    private static void AddSubtree(Node root, HashSet<Element> set)
    {
        if (root is Element self)
        {
            set.Add(self);
        }

        set.UnionWith(root.DescendantElements());
    }

    private static string StateKey(ElementState flag) => flag switch
    {
        ElementState.CheckedDirty => "s:" + nameof(ElementState.Checked),
        _ => "s:" + flag,
    };

    private static Move Forward(CssCombinator c) => c switch
    {
        CssCombinator.Child => Move.Child,
        CssCombinator.NextSibling => Move.Next,
        CssCombinator.SubsequentSibling => Move.Subsequent,
        _ => Move.Descendant,
    };

    private static Move Backward(CssCombinator c) => c switch
    {
        CssCombinator.Child => Move.Parent,
        CssCombinator.NextSibling => Move.Previous,
        CssCombinator.SubsequentSibling => Move.Preceding,
        _ => Move.Ancestor,
    };

    private static IEnumerable<Element> Step(Element e, Move move)
    {
        switch (move)
        {
            case Move.Child:
                return e.Children;
            case Move.Descendant:
                return e.DescendantElements();
            case Move.SelfOrDescendant:
                return e.DescendantElements().Prepend(e);
            case Move.Next:
                return e.NextElementSibling is { } next ? [next] : [];
            case Move.Previous:
                return e.PreviousElementSibling is { } previous ? [previous] : [];
            case Move.Parent:
                return e.ParentElement is { } parent ? [parent] : [];
            case Move.AnySibling:
                return e.ParentNode?.Children ?? [e];
            default:
                var list = new List<Element>();
                for (Element? x = Advance(e); x is not null; x = Advance(x))
                {
                    list.Add(x);
                }

                return list;
        }

        Element? Advance(Element x) => move switch
        {
            Move.Ancestor => x.ParentElement,
            Move.Subsequent => x.NextElementSibling,
            _ => x.PreviousElementSibling,
        };
    }

    private void Apply(string key, Element changed, HashSet<Element> result)
    {
        if (!_paths.TryGetValue(key, out HashSet<Path>? paths))
        {
            return;
        }

        foreach (Path path in paths)
        {
            var current = new HashSet<Element> { changed };
            foreach (char step in path.Moves)
            {
                var next = new HashSet<Element>();
                foreach (Element e in current)
                {
                    next.UnionWith(Step(e, (Move)(step - '0')));
                }

                current = next;
            }

            // The filter must not apply to the changed element: it may have just lost the filtered feature.
            result.UnionWith(current.Where(e => ReferenceEquals(e, changed) || path.Accepts(e)));
        }
    }

    // toSubject leads from the element matched by this selector's subject compound to the final subject.
    private void Collect(CompiledSelector selector, Move[] toSubject, Simple? subjectKey)
    {
        subjectKey ??= selector.Compounds[^1].FirstOrDefault(s => s is IdSimple or ClassSimple or TypeSimple { Name: not "*" });
        for (int i = 0; i < selector.Compounds.Length; i++)
        {
            Move[] moves = [.. selector.Combinators.Skip(i).Select(Forward), .. toSubject];
            CollectCompound(selector.Compounds[i], moves, subjectKey);
        }
    }

    private void CollectCompound(Simple[] compound, Move[] moves, Simple? subjectKey)
    {
        foreach (Simple simple in compound)
        {
            switch (simple)
            {
                case IdSimple id:
                    Register("i:" + DomNames.AsciiLower(id.Id), moves, subjectKey);
                    break;
                case ClassSimple c:
                    Register("c:" + DomNames.AsciiLower(c.Name), moves, subjectKey);
                    break;
                case AttributeSimple a:
                    Register("a:" + a.LowerName, moves, subjectKey);
                    break;
                case IsSimple logical:
                    foreach (CompiledSelector s in logical.List)
                    {
                        Collect(s, moves, subjectKey);
                    }

                    break;
                case NestingSimple { Parent: { } parent }:
                    foreach (CompiledSelector s in parent)
                    {
                        Collect(s, moves, subjectKey);
                    }

                    break;
                case NthSimple { Of: { } of }:
                    foreach (CompiledSelector s in of)
                    {
                        Collect(s, [Move.AnySibling, .. moves], subjectKey);
                    }

                    break;
                case HasSimple has:
                    _usesHas = true;
                    foreach (CompiledSelector rel in has.List)
                    {
                        for (int k = 0; k < rel.Compounds.Length; k++)
                        {
                            Move[] back = [.. rel.Combinators.Take(k).Reverse().Select(Backward), Backward(rel.Leading), .. moves];
                            CollectCompound(rel.Compounds[k], back, subjectKey);
                        }
                    }

                    break;
                case LangSimple:
                    Inherited(["a:lang", "a:xml:lang"], moves, subjectKey);
                    break;
                case DirSimple:
                    _usesDirection = true;
                    Inherited(["a:dir", "a:type", "a:value"], moves, subjectKey);
                    break;
                case PseudoSimple p:
                    CollectPseudo(p, moves, subjectKey);
                    break;
                default:
                    break;
            }
        }
    }

    private void CollectPseudo(PseudoSimple p, Move[] moves, Simple? subjectKey)
    {
        string[] own = [];
        string[] inherited = [];
        switch (p.Kind)
        {
            case PseudoKind.State:
                own = [StateKey(p.State)];
                break;
            case PseudoKind.Defined:
                own = [StateKey(ElementState.Defined)];
                break;
            case PseudoKind.Link:
                own = ["a:href"];
                break;
            case PseudoKind.Disabled or PseudoKind.Enabled:
                own = [StateKey(ElementState.Disabled)];
                inherited = ["a:disabled"];
                break;
            case PseudoKind.Checked:
                own = ["a:checked", "a:selected", "a:type", StateKey(ElementState.Checked)];
                break;
            case PseudoKind.Required or PseudoKind.Optional:
                own = ["a:required", StateKey(ElementState.Required)];
                break;
            case PseudoKind.ReadOnly or PseudoKind.ReadWrite:
                own = ["a:readonly", "a:type", StateKey(ElementState.Disabled)];
                inherited = ["a:disabled", "a:contenteditable"];
                break;
            case PseudoKind.Open:
                own = ["a:open"];
                break;
            case PseudoKind.Indeterminate:
                _usesIndeterminate = true;
                own = ["a:value", StateKey(ElementState.Indeterminate)];
                break;
            default:
                break;
        }

        foreach (string key in own)
        {
            Register(key, moves, subjectKey);
        }

        Inherited(inherited, moves, subjectKey);
    }

    private void Inherited(string[] keys, Move[] moves, Simple? subjectKey)
    {
        foreach (string key in keys)
        {
            Register(key, [Move.SelfOrDescendant, .. moves], subjectKey);
        }
    }

    private void Register(string key, Move[] moves, Simple? subjectKey)
    {
        if (!_paths.TryGetValue(key, out HashSet<Path>? set))
        {
            _paths[key] = set = [];
        }

        set.Add(new Path(string.Concat(moves.Select(m => (char)('0' + (int)m))), moves.Length == 0 ? null : subjectKey));
    }

    private sealed record Path(string Moves, Simple? Subject)
    {
        // Loose (case-insensitive) checks: this only narrows the candidate set.
        public bool Accepts(Element e) => Subject switch
        {
            IdSimple id => string.Equals(e.IdValue, id.Id, StringComparison.OrdinalIgnoreCase),
            ClassSimple c => e.Classes.ToArray().Contains(c.Name, StringComparer.OrdinalIgnoreCase),
            TypeSimple t => string.Equals(e.LocalName, t.Name, StringComparison.OrdinalIgnoreCase),
            _ => true,
        };
    }
}
