using System.Collections.Frozen;
using System.Collections.Immutable;
using Kweb.Dom;
using Kweb.Dom.Selectors;
using Kweb.Syntax.Css;

namespace Kweb.Style;

/// <summary>Configuration of a <see cref="StyleEngine"/>.</summary>
public sealed record StyleEngineOptions
{
    /// <summary>Viewport, container and font metric inputs; font sizes are supplied by the engine.</summary>
    public LengthContext Lengths { get; init; } = new();

    /// <summary>Values of <c>env()</c>.</summary>
    public IReadOnlyDictionary<string, string> Environment { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["safe-area-inset-top"] = "0px",
        ["safe-area-inset-right"] = "0px",
        ["safe-area-inset-bottom"] = "0px",
        ["safe-area-inset-left"] = "0px",
    };

    /// <summary>Decides <c>@media</c> rules. Until media queries are implemented (prompt 07) none match.</summary>
    public Func<CssMediaRuleSyntax, bool>? MediaEvaluator { get; init; }
}

/// <summary>A problem found while collecting style rules.</summary>
/// <param name="Code">Diagnostic id.</param>
/// <param name="Message">Text.</param>
public sealed record StyleDiagnostic(string Code, string Message);

/// <summary>Layout-dependent resolved values (CSSOM "resolved value"), filled by the layout engine.</summary>
public interface IUsedValueProvider
{
    /// <summary>The used value of e.g. <c>width</c>, or null to report the computed value.</summary>
    string? GetUsedValue(Element element, string property);
}

/// <summary>The cascade: style sheets plus a document give a <see cref="ComputedStyle"/> per element.</summary>
public sealed class StyleEngine : IDomObserver
{
    private readonly Document _document;
    private readonly StyleEngineOptions _options;
    private readonly List<CssStyleSheet> _sheets = [];
    private readonly Dictionary<Element, ComputedStyle> _styles = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<Element> _dirty = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<string, CustomPropertyRegistration> _scriptRegistrations = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<Declaration>[]> _inlineCache = new(StringComparer.Ordinal);
    private readonly List<StyleDiagnostic> _diagnostics = [];
    private readonly Dictionary<CssValue[], CssValue[]> _groups = new(new GroupComparer());
    private readonly Dictionary<CacheKey, ComputedStyle> _matched = [];
    private Dictionary<string, CustomPropertyRegistration> _registrations = new(StringComparer.Ordinal);
    private RuleIndex<Rule> _index = new();
    private InvalidationSets _invalidation = new();
    private bool _rulesDirty = true;
    private bool _allDirty = true;
    private ComputedStyle? _initial;

    /// <summary>Creates an engine observing a document.</summary>
    /// <param name="document">The document.</param>
    /// <param name="options">Options.</param>
    public StyleEngine(Document document, StyleEngineOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        _document = document;
        _options = options ?? new StyleEngineOptions();
        document.AddObserver(this);
    }

    /// <summary>Style sheets added by the host; <c>&lt;style&gt;</c> elements are collected from the document.</summary>
    public IReadOnlyList<CssStyleSheet> StyleSheets => _sheets;

    /// <summary>Problems found in style sheets and style attributes.</summary>
    public IReadOnlyList<StyleDiagnostic> Diagnostics => _diagnostics;

    /// <summary>Layout hook for resolved values.</summary>
    public IUsedValueProvider? UsedValues { get; set; }

    /// <summary>Number of elements whose style was computed by the last <see cref="Recalc"/>.</summary>
    public int LastRecalcCount { get; private set; }

    /// <summary>Adds a style sheet.</summary>
    /// <param name="sheet">The sheet.</param>
    public void Add(CssStyleSheet sheet)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        _sheets.Add(sheet);
        sheet.Changed += Invalidate;
        Invalidate();
    }

    /// <summary>Parses and adds a style sheet.</summary>
    /// <param name="text">CSS.</param>
    /// <param name="origin">Origin.</param>
    /// <returns>The sheet.</returns>
    public CssStyleSheet Add(string text, CssOrigin origin = CssOrigin.Author)
    {
        var sheet = new CssStyleSheet(text, origin);
        Add(sheet);
        return sheet;
    }

    /// <summary>Removes a style sheet.</summary>
    /// <param name="sheet">The sheet.</param>
    /// <returns>Whether it was present.</returns>
    public bool Remove(CssStyleSheet sheet)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        sheet.Changed -= Invalidate;
        bool removed = _sheets.Remove(sheet);
        Invalidate();
        return removed;
    }

    /// <summary>Registers a custom property (<c>CSS.registerProperty</c>); it wins over <c>@property</c>.</summary>
    /// <param name="registration">The registration.</param>
    public void Register(CustomPropertyRegistration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);
        if (!registration.IsValid() || !_scriptRegistrations.TryAdd(registration.Name, registration))
        {
            throw new ArgumentException("Invalid or duplicate custom property registration.", nameof(registration));
        }

        Invalidate();
    }

    private void Invalidate() => _rulesDirty = _allDirty = true;

    void IDomObserver.OnMutations(IReadOnlyList<DomMutation> mutations)
    {
        foreach (DomMutation m in mutations)
        {
            // <style> content changes rebuild the rules.
            if (IsStyle(m.Target) || IsStyle(m.Target.ParentNode) || IsStyle(m.AddedNode) || IsStyle(m.RemovedNode))
            {
                Invalidate();
                continue;
            }

            if (m is { Kind: DomMutationKind.Attributes, Target: Element e, AttributeName: "style" })
            {
                _dirty.Add(e);
            }

            _dirty.UnionWith(_invalidation.For(m));
            if (m.RemovedNode is Element removed)
            {
                _styles.Remove(removed);
                foreach (Element d in removed.DescendantElements())
                {
                    _styles.Remove(d);
                }
            }
        }
    }

    private static bool IsStyle(Node? n) => n is Element { LocalName: "style" };

    /// <summary>Brings every connected element's style up to date.</summary>
    public void Recalc()
    {
        _document.FlushMutations();
        if (_rulesDirty)
        {
            Rebuild();
        }

        _matched.Clear();
        LastRecalcCount = 0;
        if (_allDirty)
        {
            _styles.Clear();
            _groups.Clear();
            _initial = null;
        }

        if (_document.DocumentElement is { } root)
        {
            Walk(root);
        }

        _dirty.Clear();
        _allDirty = false;
    }

    private void Walk(Element root)
    {
        var filter = new AncestorFilter();
        var context = new SelectorContext();
        var matches = new List<RuleMatch<Rule>>();
        var stack = new Stack<(Element? Element, ComputedStyle? Parent, bool Force)>();
        stack.Push((root, null, false));
        ComputedStyle? rootStyle = null;
        while (stack.Count > 0)
        {
            (Element? e, ComputedStyle? parent, bool force) = stack.Pop();
            if (e is null)
            {
                filter.Pop();
                continue;
            }

            _styles.TryGetValue(e, out ComputedStyle? old);
            ComputedStyle style = old!;
            bool changed = false;
            if (force || old is null || _dirty.Contains(e))
            {
                matches.Clear();
                _index.Match(e, matches, context, filter);
                style = Cascade(e, parent, rootStyle, matches);
                _styles[e] = style;
                LastRecalcCount++;
                changed = !ReferenceEquals(style, old);
            }

            // A new root style can change rem units anywhere.
            bool forceChildren = (force || changed) && (old is not null || force);
            rootStyle ??= style;
            stack.Push((null, null, false));
            filter.Push(e);
            for (Node? c = e.LastChild; c is not null; c = c.PreviousSibling)
            {
                if (c is Element child)
                {
                    stack.Push((child, style, forceChildren));
                }
            }
        }
    }

    /// <summary>The computed style of an element; recalculates when needed.</summary>
    /// <param name="element">A connected element.</param>
    /// <returns>The style, or null for a disconnected element.</returns>
    public ComputedStyle? GetComputedStyle(Element element)
    {
        ArgumentNullException.ThrowIfNull(element);
        Recalc();
        return _styles.GetValueOrDefault(element);
    }

    /// <summary><c>getComputedStyle(element).getPropertyValue(name)</c>: the resolved value.</summary>
    /// <param name="element">The element.</param>
    /// <param name="name">Property.</param>
    /// <returns>The value, or "".</returns>
    public string GetResolvedValue(Element element, string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (GetComputedStyle(element) is not { } style)
        {
            return string.Empty;
        }

        if (UsedValues?.GetUsedValue(element, name) is { } used)
        {
            return used;
        }

        if (name.StartsWith("--", StringComparison.Ordinal))
        {
            return style.GetPropertyValue(name);
        }

        // Blink reports no transform for an element without a box.
        if (name == "transform" && !IsRendered(element))
        {
            return "none";
        }

        string? Resolve(string n)
        {
            CssValue? v = style.GetValue(n);
            return v switch
            {
                // The automatic minimum size only exists for flex and grid items (css-sizing-3 §5.1).
                CssKeyword { Name: "auto" } when n.StartsWith("min-", StringComparison.Ordinal) && !IsItem(element) => "0px",
                // text-decoration omits a colour that is still currentcolor.
                CssColorKeyword { Name: "currentcolor" } when name == "text-decoration" => "currentcolor",
                CssColorKeyword { Name: "currentcolor" } => style.Color.ToString(),
                CssKeyword { Name: "auto" } when n == "caret-color" => style.Color.ToString(),
                CssNumber number when n == "line-height" => CssFormat.Number(number.Value * style.FontSize) + "px",
                _ => v?.Text,
            };
        }

        return PropertyRegistry.Find(name) is { IsShorthand: true } ? Shorthands.Serialize(name, Resolve) : Resolve(name) ?? string.Empty;
    }

    private bool IsRendered(Element element)
    {
        for (Element? e = element; e is not null; e = e.ParentElement)
        {
            if (_styles.GetValueOrDefault(e)?.GetPropertyValue("display") == "none")
            {
                return false;
            }
        }

        return true;
    }

    private bool IsItem(Element element) => element.ParentElement is { } p && _styles.GetValueOrDefault(p)?.GetPropertyValue("display") is "flex" or "inline-flex" or "grid" or "inline-grid";

    private void Rebuild()
    {
        _rulesDirty = false;
        _allDirty = true;
        _diagnostics.Clear();
        _inlineCache.Clear();
        _index = new RuleIndex<Rule>();
        _invalidation = new InvalidationSets();
        _registrations = new(StringComparer.Ordinal);

        var sheets = new List<(CssStyleSheet Sheet, int Position)>();
        foreach (Element e in _document.DescendantElements())
        {
            if (e.LocalName == "style")
            {
                sheets.Add((new CssStyleSheet(e.TextContent ?? string.Empty), sheets.Count));
            }
        }

        foreach (CssStyleSheet s in _sheets)
        {
            sheets.Add((s, sheets.Count));
        }

        var layers = new Dictionary<CssOrigin, Layer>();
        var pending = new List<(CssSelectorList Selectors, CssSelectorList? Parent, Rule Rule)>();
        foreach ((CssStyleSheet sheet, _) in sheets.OrderBy(s => s.Sheet.Origin).ThenBy(s => s.Position))
        {
            if (!layers.TryGetValue(sheet.Origin, out Layer? layer))
            {
                layers[sheet.Origin] = layer = new Layer();
            }

            foreach (CssRule r in sheet.CssRules)
            {
                Collect(r.Syntax, sheet.Origin, layer, null, pending);
            }
        }

        foreach (Layer root in layers.Values)
        {
            int rank = 0;
            root.Number(ref rank);
        }

        foreach ((CssSelectorList selectors, CssSelectorList? parent, Rule rule) in pending)
        {
            _index.Add(selectors, rule, parent);
            _invalidation.Add(selectors, parent);
        }

        foreach ((string name, CustomPropertyRegistration r) in _scriptRegistrations)
        {
            _registrations[name] = r;
        }
    }

    private void Report(string code, string message) => _diagnostics.Add(new StyleDiagnostic(code, message));

    private void Collect(CssBlockItemSyntax item, CssOrigin origin, Layer layer, CssSelectorList? parent, List<(CssSelectorList, CssSelectorList?, Rule)> into)
    {
        switch (item)
        {
            case CssStyleRuleSyntax style:
                Block(style.Items, origin, layer, style.Selectors, parent, into);
                break;
            case CssLayerRuleSyntax l when l.IsStatement:
                foreach (ImmutableArray<string> name in l.Names)
                {
                    layer.Child(name);
                }

                break;
            case CssLayerRuleSyntax l:
                Layer target = layer.Child(l.Names.IsEmpty ? default : l.Names[0]);
                Group(l.Items, origin, target, parent, into);
                break;
            case CssSupportsRuleSyntax s:
                if (Supports(s.Condition))
                {
                    Group(s.Items, origin, layer, parent, into);
                }

                break;
            case CssMediaRuleSyntax m:
                if (_options.MediaEvaluator is null)
                {
                    Report("KWEB2103", "@media is not evaluated yet; the rule was skipped.");
                }
                else if (_options.MediaEvaluator(m))
                {
                    Group(m.Items, origin, layer, parent, into);
                }

                break;
            case CssDeclarationBlockRuleSyntax { Kind: CssDeclarationBlockKind.Property, PropertyName: { } property } block:
                RegisterRule(property, block);
                break;
            case CssDeclarationBlockRuleSyntax or CssKeyframesRuleSyntax or CssCharsetRuleSyntax:
                break;
            case CssAtRuleSyntax at:
                Report("KWEB2104", $"@{at.Name} is not supported; the rule was skipped.");
                break;
        }
    }

    // The contents of a grouping rule: rules, plus bare declarations when nested in a style rule.
    private void Group(ImmutableArray<CssBlockItemSyntax> items, CssOrigin origin, Layer layer, CssSelectorList? parent, List<(CssSelectorList, CssSelectorList?, Rule)> into)
    {
        if (parent is not null && items.Any(i => i is CssDeclarationSyntax))
        {
            Block([.. items], origin, layer, parent, null, into);
            return;
        }

        foreach (CssBlockItemSyntax i in items)
        {
            Collect(i, origin, layer, parent, into);
        }
    }

    // Declarations and nested rules of a style rule, keeping source order.
    private void Block(ImmutableArray<CssBlockItemSyntax> items, CssOrigin origin, Layer layer, CssSelectorList selectors, CssSelectorList? parent, List<(CssSelectorList, CssSelectorList?, Rule)> into)
    {
        var run = new List<Declaration>();
        void Flush()
        {
            if (run.Count > 0)
            {
                into.Add((selectors, parent, new Rule(origin, layer, into.Count, run.Where(d => !d.Important).ToList(), run.Where(d => d.Important).ToList())));
                run = [];
            }
        }

        foreach (CssBlockItemSyntax i in items)
        {
            if (i is CssDeclarationSyntax d)
            {
                Declarations.Add(run, d.NormalizedName, d.Value, d.Important, Report, d.OriginalValueText);
            }
            else
            {
                Flush();
                Collect(i, origin, layer, selectors, into);
            }
        }

        Flush();
    }

    private bool Supports(CssCondition c)
    {
        switch (c.Kind)
        {
            case CssConditionKind.Not:
                return !Supports(c.Children[0]);
            case CssConditionKind.And:
                return c.Children.All(Supports);
            case CssConditionKind.Or:
                return c.Children.Any(Supports);
            default:
                if (c.Selectors is not null)
                {
                    return true;
                }

                if (c.Name.Length == 0 || c.Values.IsDefaultOrEmpty)
                {
                    return false;
                }

                var test = new List<Declaration>();
                Declarations.Add(test, c.Name.StartsWith("--", StringComparison.Ordinal) ? c.Name : c.Name.ToLowerInvariant(), c.Values, false, null);
                return test.Count > 0;
        }
    }

    private void RegisterRule(string name, CssDeclarationBlockRuleSyntax block)
    {
        CssDeclarationSyntax? Find(string d) => block.Declarations.LastOrDefault(x => x.NormalizedName == d);
        string? syntax = Find("syntax") is { } s && GrammarMatcher.Significant(s.Value) is [CssToken { Kind: CssTokenKind.QuotedString } q] ? q.Value : null;
        string? inherits = Find("inherits") is { } i ? Declarations.Text(i.Value) : null;
        string? initial = Find("initial-value") is { } v ? Declarations.Text(v.Value) : null;
        var r = new CustomPropertyRegistration(name, syntax ?? string.Empty, inherits == "true", initial);
        if (syntax is null || inherits is not ("true" or "false") || !r.IsValid())
        {
            Report("KWEB2105", "Invalid @property " + name);
            return;
        }

        _registrations[name] = r;
    }

    private List<Declaration>[] Inline(Element e)
    {
        string text = e.GetAttribute("style") ?? string.Empty;
        if (!_inlineCache.TryGetValue(text, out List<Declaration>[]? cached))
        {
            var all = new List<Declaration>();
            foreach (CssDeclarationSyntax d in CssStylesheetParser.ParseDeclarations(text, null))
            {
                Declarations.Add(all, d.NormalizedName, d.Value, d.Important, Report, d.OriginalValueText);
            }

            _inlineCache[text] = cached = [all.Where(d => !d.Important).ToList(), all.Where(d => d.Important).ToList()];
        }

        return cached;
    }

    private ComputedStyle Initial()
    {
        if (_initial is null)
        {
            var inherited = new CssValue[PropertyRegistry.InheritedSlots.Length];
            var reset = new CssValue[PropertyRegistry.ResetSlots.Length];
            LengthContext context = _options.Lengths;
            CssColor black = CssColor.FromRgb(0, 0, 0);
            foreach (PropertyDefinition p in PropertyRegistry.InheritedSlots.Concat(PropertyRegistry.ResetSlots))
            {
                CssValue specified = ValueParser.Parse(p, Shorthands.Tokens(p.Initial ?? string.Empty)) ?? new CssKeyword(p.Initial ?? string.Empty);
                CssValue computed = p.Name switch
                {
                    "font-size" => Computer.FontSize(specified, 16, context),
                    "font-weight" => Computer.FontWeight(specified, 400),
                    _ => p.Syntax is null ? specified : Computer.Compute(p, specified, context, black),
                };
                (p.Inherited ? inherited : reset)[p.Slot] = computed;
            }

            // Widths of invisible borders compute to zero.
            foreach (PropertyDefinition p in PropertyRegistry.ResetSlots.Where(p => Computer.IsWidthProperty(p.Name)))
            {
                // Chromium does not zero outline and column-rule widths when the style is none.
                reset[p.Slot] = new CssLength(p.Name is "outline-width" or "column-rule-width" ? 3 : 0);
            }

            _initial = new ComputedStyle(Intern(inherited), Intern(reset), FrozenDictionary<string, CssValue>.Empty, 16);
        }

        return _initial;
    }

    private CssValue[] Intern(CssValue[] group)
    {
        if (!_groups.TryGetValue(group, out CssValue[]? existing))
        {
            _groups[group] = existing = group;
        }

        return existing;
    }

    private ComputedStyle Cascade(Element element, ComputedStyle? parentStyle, ComputedStyle? rootStyle, List<RuleMatch<Rule>> matches)
    {
        // One entry per rule with its highest specificity.
        var best = new Dictionary<Rule, CssSpecificity>(ReferenceEqualityComparer.Instance);
        foreach (RuleMatch<Rule> m in matches)
        {
            if (m.PseudoElement is null && (!best.TryGetValue(m.Data, out CssSpecificity s) || m.Specificity > s))
            {
                best[m.Data] = m.Specificity;
            }
        }

        List<Declaration>[] inline = Inline(element);
        var ordered = new List<Applied>();
        List<KeyValuePair<Rule, CssSpecificity>> rules = [.. best];

        // Normal: origin ascending, then layer, specificity, order; the style attribute beats author rules.
        rules.Sort((a, b) => Compare(a, b, false));
        foreach (CssOrigin origin in (ReadOnlySpan<CssOrigin>)[CssOrigin.UserAgent, CssOrigin.User, CssOrigin.Author])
        {
            foreach ((Rule r, _) in rules)
            {
                if (r.Origin == origin && r.Normal.Count > 0)
                {
                    ordered.Add(new Applied(r.Normal, origin, r.Layer.Rank));
                }
            }
        }

        if (inline[0].Count > 0)
        {
            ordered.Add(new Applied(inline[0], CssOrigin.Author, int.MaxValue - 1));
        }

        // Important: author, user, UA; earlier layers win.
        rules.Sort((a, b) => Compare(a, b, true));
        foreach (CssOrigin origin in (ReadOnlySpan<CssOrigin>)[CssOrigin.Author, CssOrigin.User, CssOrigin.UserAgent])
        {
            foreach ((Rule r, _) in rules)
            {
                if (r.Origin == origin && r.Important.Count > 0)
                {
                    ordered.Add(new Applied(r.Important, origin, r.Layer.Rank));
                }
            }

            if (origin == CssOrigin.Author && inline[1].Count > 0)
            {
                ordered.Add(new Applied(inline[1], CssOrigin.Author, int.MaxValue - 1));
            }
        }

        ComputedStyle parent = parentStyle ?? Initial();
        var key = new CacheKey(parent, rootStyle, [.. ordered.Select(a => a.Declarations)]);
        if (rootStyle is not null && _matched.TryGetValue(key, out ComputedStyle? cached))
        {
            return cached;
        }

        ComputedStyle result = new Resolution(this, parent, parentStyle is null, rootStyle, ordered).Run();
        _matched[key] = result;
        return result;
    }

    private static int Compare(KeyValuePair<Rule, CssSpecificity> a, KeyValuePair<Rule, CssSpecificity> b, bool important)
    {
        int layer = a.Key.Layer.Rank.CompareTo(b.Key.Layer.Rank);
        if (layer != 0)
        {
            return important ? -layer : layer;
        }

        int specificity = a.Value.CompareTo(b.Value);
        return specificity != 0 ? specificity : a.Key.Order.CompareTo(b.Key.Order);
    }

    private sealed class Rule(CssOrigin origin, Layer layer, int order, List<Declaration> normal, List<Declaration> important)
    {
        public CssOrigin Origin { get; } = origin;

        public Layer Layer { get; } = layer;

        public int Order { get; } = order;

        public List<Declaration> Normal { get; } = normal;

        public List<Declaration> Important { get; } = important;
    }

    // css-cascade-5 §6.4: sublayers order before the styles directly in their parent; unlayered is last.
    private sealed class Layer
    {
        private readonly List<Layer> _children = [];
        private readonly Dictionary<string, Layer> _named = new(StringComparer.Ordinal);

        public int Rank { get; private set; }

        public Layer Child(ImmutableArray<string> path)
        {
            if (path.IsDefaultOrEmpty)
            {
                var anonymous = new Layer();
                _children.Add(anonymous);
                return anonymous;
            }

            Layer current = this;
            foreach (string part in path)
            {
                if (!current._named.TryGetValue(part, out Layer? next))
                {
                    current._named[part] = next = new Layer();
                    current._children.Add(next);
                }

                current = next;
            }

            return current;
        }

        public void Number(ref int rank)
        {
            foreach (Layer c in _children)
            {
                c.Number(ref rank);
            }

            Rank = rank++;
        }
    }

    private readonly record struct Applied(List<Declaration> Declarations, CssOrigin Origin, int Layer);

    private sealed class CacheKey(ComputedStyle parent, ComputedStyle? root, List<Declaration>[] blocks) : IEquatable<CacheKey>
    {
        private readonly ComputedStyle _parent = parent;
        private readonly ComputedStyle? _root = root;
        private readonly List<Declaration>[] _blocks = blocks;

        public bool Equals(CacheKey? other) => other is not null && ReferenceEquals(_parent, other._parent) && ReferenceEquals(_root, other._root)
            && _blocks.AsSpan().SequenceEqual(other._blocks);

        public override bool Equals(object? obj) => Equals(obj as CacheKey);

        public override int GetHashCode()
        {
            var h = default(HashCode);
            h.Add(_parent);
            foreach (List<Declaration> b in _blocks)
            {
                h.Add(b);
            }

            return h.ToHashCode();
        }
    }

    private sealed class GroupComparer : IEqualityComparer<CssValue[]>
    {
        public bool Equals(CssValue[]? x, CssValue[]? y) => ReferenceEquals(x, y) || (x is not null && y is not null && x.AsSpan().SequenceEqual(y));

        public int GetHashCode(CssValue[] obj)
        {
            var h = default(HashCode);
            foreach (CssValue v in obj)
            {
                h.Add(v);
            }

            return h.ToHashCode();
        }
    }

    // The per-element computation: custom properties, then the properties others depend on, then the rest.
    private sealed class Resolution
    {
        private readonly StyleEngine _engine;
        private readonly ComputedStyle _parent;
        private readonly bool _isRoot;
        private readonly ComputedStyle? _root;
        private readonly List<Applied> _ordered;
        private readonly Dictionary<string, List<(Declaration Declaration, CssOrigin Origin, int Layer)>> _winners = new(StringComparer.Ordinal);
        private FrozenDictionary<string, CssValue> _custom = FrozenDictionary<string, CssValue>.Empty;
        private Dictionary<string, string> _customText = new(StringComparer.Ordinal);

        public Resolution(StyleEngine engine, ComputedStyle parent, bool isRoot, ComputedStyle? root, List<Applied> ordered)
        {
            _engine = engine;
            _parent = parent;
            _isRoot = isRoot;
            _root = root;
            _ordered = ordered;
        }

        private void Gather(Func<string, string?> map)
        {
            _winners.Clear();
            foreach (Applied a in _ordered)
            {
                foreach (Declaration d in a.Declarations)
                {
                    if (d.Property == "all")
                    {
                        foreach (PropertyDefinition p in PropertyRegistry.InheritedSlots.Concat(PropertyRegistry.ResetSlots))
                        {
                            if (p.Name is not ("direction" or "unicode-bidi") && map(p.Name) is { } n)
                            {
                                Push(n, (d with { Property = p.Name, Shorthand = d.Shorthand }, a.Origin, a.Layer));
                            }
                        }
                    }
                    else if (map(d.Property) is { } name)
                    {
                        Push(name, (d, a.Origin, a.Layer));
                    }
                }
            }

            void Push(string name, (Declaration, CssOrigin, int) entry)
            {
                if (!_winners.TryGetValue(name, out var list))
                {
                    _winners[name] = list = new(2);
                }

                list.Add(entry);
            }
        }

        // Applies revert and revert-layer (css-cascade-5 §7.3).
        private Declaration? Winner(string name)
        {
            if (!_winners.TryGetValue(name, out var list))
            {
                return null;
            }

            int i = list.Count - 1;
            while (i >= 0)
            {
                (Declaration d, CssOrigin origin, int layer) = list[i];
                if (d.Wide == "revert")
                {
                    CssOrigin limit = origin == CssOrigin.UserAgent ? CssOrigin.UserAgent : origin;
                    do
                    {
                        i--;
                    }
                    while (i >= 0 && list[i].Origin >= limit);
                }
                else if (d.Wide == "revert-layer")
                {
                    do
                    {
                        i--;
                    }
                    while (i >= 0 && list[i].Origin == origin && list[i].Layer == layer);
                }
                else
                {
                    return d;
                }
            }

            return null;
        }

        public ComputedStyle Run()
        {
            Gather(n => n.StartsWith("--", StringComparison.Ordinal) ? n : null);
            CustomProperties();

            var inherited = (CssValue[])_parent.InheritedValues.Clone();
            var reset = (CssValue[])_engine.Initial().ResetValues.Clone();
            LengthContext context = _engine._options.Lengths;
            double parentSize = _parent.FontSize;
            double rootSize = _root?.FontSize ?? 16;
            context = context with { FontSize = parentSize, RootFontSize = rootSize };

            // Direction and writing mode decide what logical names mean.
            Gather(n => n is "writing-mode" or "direction" ? n : null);
            Apply("writing-mode", inherited, reset, context, CssColor.FromRgb(0, 0, 0));
            Apply("direction", inherited, reset, context, CssColor.FromRgb(0, 0, 0));
            string mode = inherited[PropertyRegistry.Find("writing-mode")!.Slot].Text;
            string direction = inherited[PropertyRegistry.Find("direction")!.Slot].Text;
            context = context with { Vertical = mode != "horizontal-tb" };
            Gather(n => n.StartsWith("--", StringComparison.Ordinal) ? null : Logical.ToPhysical(n, mode, direction));

            // font-size: lh inside it refers to the parent.
            context = context with { LineHeight = UsedLineHeight(_parent.GetValue("line-height")!, parentSize, context), RootLineHeight = _root is null ? context.Metrics.NormalLineHeight(16) : UsedLineHeight(_root.GetValue("line-height")!, rootSize, context) };
            Apply("font-weight", inherited, reset, context, CssColor.FromRgb(0, 0, 0));
            Apply("font-size", inherited, reset, context, CssColor.FromRgb(0, 0, 0));
            double size = ((CssLength)inherited[PropertyRegistry.Find("font-size")!.Slot]).Value;
            context = context with { FontSize = size, RootFontSize = _isRoot ? size : rootSize };
            Apply("line-height", inherited, reset, context, CssColor.FromRgb(0, 0, 0));
            double line = UsedLineHeight(inherited[PropertyRegistry.Find("line-height")!.Slot], size, context);
            context = context with { LineHeight = line, RootLineHeight = _isRoot ? line : context.RootLineHeight };
            ComputeRegistered(context);
            Apply("color", inherited, reset, context, _parent.Color);
            CssColor color = (inherited[PropertyRegistry.Find("color")!.Slot] as CssColorValue)?.Color ?? _parent.Color;

            foreach (string name in _winners.Keys)
            {
                if (name is not ("writing-mode" or "direction" or "font-weight" or "font-size" or "line-height" or "color"))
                {
                    Apply(name, inherited, reset, context, color);
                }
            }

            Adjust(inherited, reset);
            return new ComputedStyle(_engine.Intern(inherited), _engine.Intern(reset), _custom, context.RootFontSize);
        }

        private static double UsedLineHeight(CssValue v, double size, LengthContext context) => v switch
        {
            CssNumber n => n.Value * size,
            CssLength l => l.Value,
            _ => context.Metrics.NormalLineHeight(size),
        };

        private void Apply(string name, CssValue[] inherited, CssValue[] reset, LengthContext context, CssColor color)
        {
            if (PropertyRegistry.Find(name) is not { Slot: >= 0 } p || Winner(name) is not { } d)
            {
                return;
            }

            CssValue[] group = p.Inherited ? inherited : reset;
            CssValue Inherit() => (p.Inherited ? _parent.InheritedValues : _parent.ResetValues)[p.Slot];
            CssValue Default() => (p.Inherited ? _engine.Initial().InheritedValues : _engine.Initial().ResetValues)[p.Slot];
            CssValue? specified = d.Value;
            string? wide = d.Wide;
            if (d.Shorthand is not null)
            {
                (specified, wide) = Pending(d, p);
                if (specified is null && wide is null)
                {
                    wide = "unset";
                }
            }

            if (wide is not null)
            {
                group[p.Slot] = wide switch
                {
                    "inherit" => Inherit(),
                    "initial" => Default(),
                    _ => p.Inherited ? Inherit() : Default(),
                };
                return;
            }

            group[p.Slot] = name switch
            {
                "font-size" => Computer.FontSize(specified!, context.FontSize, context),
                "font-weight" => Computer.FontWeight(specified!, (_parent.GetValue("font-weight") as CssNumber)?.Value ?? 400),
                "color" when specified is CssColorKeyword { Name: "currentcolor" } => Inherit(),
                _ => Computer.Compute(p, specified!, context, color),
            };
        }

        // A value containing var(): substitute, then parse; failure is "invalid at computed-value time".
        private (CssValue? Value, string? Wide) Pending(Declaration d, PropertyDefinition longhand)
        {
            string? text = Variables.Substitute(d.Tokens, n => _customText.GetValueOrDefault(n), _engine._options.Environment);
            if (text is null)
            {
                return (null, null);
            }

            ImmutableArray<CssComponentValue> tokens = Shorthands.Tokens(text);
            if (Declarations.WideKeyword(tokens) is { } wide)
            {
                return (null, wide);
            }

            if (d.Shorthand == "all")
            {
                return (null, null);
            }

            if (PropertyRegistry.Find(d.Shorthand!) is { IsShorthand: true } shorthand)
            {
                if (Shorthands.Expand(shorthand.Name, tokens) is not { } expanded)
                {
                    return (null, null);
                }

                // The declaration may name a logical longhand while the property is physical.
                string key = expanded.ContainsKey(d.Property) ? d.Property : longhand.Name;
                return expanded.TryGetValue(key, out ImmutableArray<CssComponentValue> part) ? (ValueParser.Parse(longhand, part), null) : (null, null);
            }

            return (ValueParser.Parse(longhand, tokens), null);
        }

        private void CustomProperties()
        {
            Dictionary<string, CustomPropertyRegistration> registrations = _engine._registrations;
            if (_winners.Count == 0 && registrations.Count == 0 && _parent.Custom.Count == 0)
            {
                return;
            }

            var values = new Dictionary<string, CssValue>(StringComparer.Ordinal);
            foreach ((string name, CssValue value) in _parent.Custom)
            {
                if (!registrations.TryGetValue(name, out CustomPropertyRegistration? r) || r.Inherits)
                {
                    values[name] = value;
                }
            }

            CssValue? Initial(CustomPropertyRegistration r) => r.InitialValue is null ? null
                : new CssUnparsed(Shorthands.Tokens(r.InitialValue), r.InitialValue.Trim());

            foreach ((string name, CustomPropertyRegistration r) in registrations)
            {
                if (!values.ContainsKey(name) && Initial(r) is { } init)
                {
                    values[name] = init;
                }
            }

            var declared = new Dictionary<string, ImmutableArray<CssComponentValue>>(StringComparer.Ordinal);
            var sources = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string name in _winners.Keys)
            {
                if (Winner(name) is not { } d)
                {
                    continue;
                }

                registrations.TryGetValue(name, out CustomPropertyRegistration? r);
                if (d.Wide is null)
                {
                    declared[name] = d.Tokens;
                    if (d.Source is not null)
                    {
                        sources[name] = d.Source;
                    }

                    values.Remove(name);
                    continue;
                }

                bool inherit = d.Wide == "inherit" || (d.Wide != "initial" && (r?.Inherits ?? true));
                CssValue? v = inherit ? _parent.Custom.GetValueOrDefault(name) : null;
                v ??= r is null ? null : Initial(r);
                if (v is null)
                {
                    values.Remove(name);
                }
                else
                {
                    values[name] = v;
                }
            }

            HashSet<string> cyclic = Variables.Cyclic(declared);
            var resolved = new HashSet<string>(StringComparer.Ordinal);

            string? Lookup(string name)
            {
                if (declared.ContainsKey(name) && !resolved.Contains(name))
                {
                    Resolve(name);
                }

                return values.TryGetValue(name, out CssValue? v) ? ((CssUnparsed)v).Source : null;
            }

            void Resolve(string name)
            {
                resolved.Add(name);
                registrations.TryGetValue(name, out CustomPropertyRegistration? r);
                string? text = null;
                if (!cyclic.Contains(name))
                {
                    ImmutableArray<CssComponentValue> tokens = declared[name];
                    text = Declarations.HasSubstitution(tokens) ? Variables.Substitute(tokens, Lookup, _engine._options.Environment) : sources.GetValueOrDefault(name) ?? Declarations.Text(tokens);
                }

                text = text?.Replace("/**/", string.Empty, StringComparison.Ordinal).Trim();
                if (text is not null && r is { IsUniversal: false } && r.Parse(Shorthands.Tokens(text)) is null)
                {
                    text = null;
                }

                if (text is not null)
                {
                    values[name] = new CssUnparsed(Shorthands.Tokens(text), text);
                }
                else if (r is not null)
                {
                    // Invalid at computed-value time: the property behaves as unset.
                    CssValue? fallback = r.Inherits ? _parent.Custom.GetValueOrDefault(name) : null;
                    if ((fallback ?? Initial(r)) is { } f)
                    {
                        values[name] = f;
                    }
                }
            }

            foreach (string name in declared.Keys)
            {
                if (!resolved.Contains(name))
                {
                    Resolve(name);
                }
            }

            _customText = values.ToDictionary(p => p.Key, p => ((CssUnparsed)p.Value).Source, StringComparer.Ordinal);
            _custom = values.ToFrozenDictionary(StringComparer.Ordinal);
        }

        // Registered values are computed against the element's own font, so this runs after font-size and line-height.
        private void ComputeRegistered(LengthContext context)
        {
            Dictionary<string, CssValue>? changed = null;
            foreach ((string name, CustomPropertyRegistration r) in _engine._registrations)
            {
                if (!r.IsUniversal && _custom.GetValueOrDefault(name) is CssUnparsed raw && r.Parse(raw.Tokens) is { } typed)
                {
                    string text = Computer.Compute(PropertyRegistry.Find("text-indent")!, typed, context, _parent.Color).Text;
                    if (text != raw.Source)
                    {
                        changed ??= new(_custom, StringComparer.Ordinal);
                        changed[name] = new CssUnparsed(Shorthands.Tokens(text), text);
                        _customText[name] = text;
                    }
                }
            }

            if (changed is not null)
            {
                _custom = changed.ToFrozenDictionary(StringComparer.Ordinal);
            }
        }

        // Computed-value adjustments that depend on several properties.
        private void Adjust(CssValue[] inherited, CssValue[] reset)
        {
            static PropertyDefinition P(string n) => PropertyRegistry.Find(n)!;
            string Get(string n) => (P(n).Inherited ? inherited : reset)[P(n).Slot].Text;
            void Set(string n, CssValue v) => (P(n).Inherited ? inherited : reset)[P(n).Slot] = v;

            foreach (string side in (ReadOnlySpan<string>)["border-top", "border-right", "border-bottom", "border-left"])
            {
                if (Get(side + "-style") is "none" or "hidden")
                {
                    Set(side + "-width", new CssLength(0));
                }
                else if (!_winners.ContainsKey(side + "-width"))
                {
                    Set(side + "-width", new CssLength(3));
                }
            }

            bool positioned = Get("position") is "absolute" or "fixed";
            if (positioned && Get("float") != "none")
            {
                Set("float", new CssKeyword("none"));
            }

            // css-display-3 §2.7 blockification.
            if (positioned || _isRoot || Get("float") != "none")
            {
                string display = Get("display");
                string? block = display switch
                {
                    "inline" or "inline-block" or "run-in" or "table-row-group" or "table-header-group" or "table-footer-group" or "table-row" or "table-cell"
                        or "table-column-group" or "table-column" or "table-caption" or "ruby-base" or "ruby-text" => "block",
                    "inline-table" => "table",
                    "inline-flex" => "flex",
                    "inline-grid" => "grid",
                    _ => null,
                };
                if (block is not null)
                {
                    Set("display", new CssKeyword(block));
                }
            }

            string x = Get("overflow-x"), y = Get("overflow-y");
            static bool Scrolls(string v) => v is not ("visible" or "clip");
            if (Scrolls(x) != Scrolls(y))
            {
                if (!Scrolls(x))
                {
                    Set("overflow-x", new CssKeyword(x == "visible" ? "auto" : "hidden"));
                }
                else
                {
                    Set("overflow-y", new CssKeyword(y == "visible" ? "auto" : "hidden"));
                }
            }
        }
    }
}
