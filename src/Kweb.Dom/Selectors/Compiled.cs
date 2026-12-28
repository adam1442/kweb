using Kweb.Syntax.Css;

namespace Kweb.Dom.Selectors;

internal enum PseudoKind
{
    Default,
    Never, Root, Scope, Empty, FirstChild, LastChild, OnlyChild, FirstOfType, LastOfType, OnlyOfType, Defined, Link,
    Disabled, Enabled, Checked, Required, Optional, ReadOnly, ReadWrite, Open, Indeterminate, State,
}

internal abstract record Simple;

internal sealed record TypeSimple(string? Namespace, string Name, string LowerName) : Simple;

internal sealed record IdSimple(string Id) : Simple;

internal sealed record ClassSimple(string Name) : Simple;

internal sealed record AttributeSimple(string? Namespace, string Name, string LowerName, CssAttributeMatch Match, string Value, CssAttributeCase Case) : Simple;

internal sealed record PseudoSimple(PseudoKind Kind, ElementState State = ElementState.None) : Simple;

internal sealed record NthSimple(int A, int B, bool FromEnd, bool OfType, CompiledSelector[]? Of) : Simple;

internal sealed record IsSimple(CompiledSelector[] List, bool Negated) : Simple;

internal sealed record HasSimple(CompiledSelector[] List) : Simple;

internal sealed record LangSimple(string[] Ranges) : Simple;

internal sealed record DirSimple(TextDirectionality Direction) : Simple;

internal sealed record NestingSimple(CompiledSelector[]? Parent) : Simple;

internal sealed class CompiledSelector
{
    private CompiledSelector(Simple[][] compounds, CssCombinator[] combinators, CssCombinator leading, string? pseudoElement, bool never, CssSpecificity specificity)
    {
        Compounds = compounds;
        Combinators = combinators;
        Leading = leading;
        PseudoElement = pseudoElement;
        NeverMatches = never;
        Specificity = specificity;
        AncestorHashes = CollectAncestorHashes();
    }

    public Simple[][] Compounds { get; }

    public CssCombinator[] Combinators { get; }

    // Only meaningful for the relative selectors of :has().
    public CssCombinator Leading { get; }

    public string? PseudoElement { get; }

    public bool NeverMatches { get; }

    public CssSpecificity Specificity { get; }

    public uint[] AncestorHashes { get; }

    public static CompiledSelector[] CompileList(CssSelectorList list, CssSelectorList? parent = null)
    {
        CompiledSelector[]? compiledParent = parent is null ? null : CompileList(parent);
        return list.Selectors.Select(s => Compile(s, compiledParent, parent, relative: false)).ToArray();
    }

    private static CompiledSelector Compile(CssComplexSelector selector, CompiledSelector[]? parent, CssSelectorList? parentSyntax, bool relative)
    {
        var compounds = new List<Simple[]>();
        var combinators = new List<CssCombinator>(selector.Combinators);
        string? pseudoElement = null;
        bool never = combinators.Contains(CssCombinator.Column);
        foreach (CssCompoundSelector compound in selector.Compounds)
        {
            var parts = new List<Simple>(compound.Parts.Length);
            foreach (CssSimpleSelector part in compound.Parts)
            {
                if (part is CssPseudoElementSelector pe)
                {
                    // ::part() and ::slotted() need shadow trees; anything after a pseudo-element is not supported yet.
                    never |= pseudoElement is not null || pe.IsFunctional;
                    pseudoElement = pe.Name;
                }
                else if (pseudoElement is not null)
                {
                    never = true;
                }
                else
                {
                    parts.Add(CompileSimple(part, parent, parentSyntax));
                }
            }

            // Cheap and selective checks first.
            compounds.Add([.. parts.OrderBy(Cost)]);
        }

        // Nested style rules: "> .a" and ".a" mean "& > .a" and "& .a".
        if (!relative && (selector.IsImplicitlyNested || selector.LeadingCombinator is not null)
            && !(selector.LeadingCombinator is null && selector.Compounds.Any(c => c.Parts.Any(p => p is CssNestingSelector))))
        {
            compounds.Insert(0, [new NestingSimple(parent)]);
            combinators.Insert(0, selector.LeadingCombinator ?? CssCombinator.Descendant);
        }

        return new CompiledSelector(
            [.. compounds], [.. combinators], selector.LeadingCombinator ?? CssCombinator.Descendant, pseudoElement, never, selector.GetSpecificity(parentSyntax));
    }

    private static int Cost(Simple s) => s switch
    {
        IdSimple => 0,
        ClassSimple => 1,
        TypeSimple => 2,
        AttributeSimple => 3,
        PseudoSimple => 4,
        HasSimple => 7,
        _ => 5,
    };

    private static Simple CompileSimple(CssSimpleSelector part, CompiledSelector[]? parent, CssSelectorList? parentSyntax)
    {
        switch (part)
        {
            case CssTypeSelector t:
                return new TypeSimple(t.Namespace, t.LocalName, DomNames.AsciiLower(t.LocalName));
            case CssIdSelector i:
                return new IdSimple(i.Name);
            case CssClassSelector c:
                return new ClassSimple(c.Name);
            case CssAttributeSelector a:
                return new AttributeSimple(a.Namespace, a.Name, DomNames.AsciiLower(a.Name), a.Match, a.Value ?? string.Empty, a.CaseFlag);
            case CssNestingSelector:
                return new NestingSimple(parent);
            case CssPseudoClassSelector p:
                return CompilePseudo(p, parent, parentSyntax);
            default:
                return new PseudoSimple(PseudoKind.Never);
        }
    }

    private static Simple CompilePseudo(CssPseudoClassSelector p, CompiledSelector[]? parent, CssSelectorList? parentSyntax)
    {
        CompiledSelector[]? List(bool relative) => p.Selectors?.Selectors.Select(s => Compile(s, parent, parentSyntax, relative)).ToArray();
        string name = DomNames.AsciiLower(p.Name);
        if (p.IsFunctional)
        {
            switch (name)
            {
                case "is" or "where" or "-webkit-any" or "matches":
                    return new IsSimple(List(false) ?? [], Negated: false);
                case "not":
                    return new IsSimple(List(false) ?? [], Negated: true);
                case "has":
                    return new HasSimple(List(true) ?? []);
                case "nth-child" or "nth-last-child" or "nth-of-type" or "nth-last-of-type" when p.Nth is { } nth:
                    return new NthSimple(nth.A, nth.B, name.Contains("last", StringComparison.Ordinal), name.EndsWith("of-type", StringComparison.Ordinal), List(false));
                case "lang":
                    return new LangSimple(p.RawArguments.OfType<CssToken>()
                        .Where(t => t.Kind is CssTokenKind.Ident or CssTokenKind.QuotedString).Select(t => t.Value).ToArray());
                case "dir":
                    bool rtl = p.RawArguments.OfType<CssToken>().Any(t => string.Equals(t.Value, "rtl", StringComparison.OrdinalIgnoreCase));
                    return new DirSimple(rtl ? TextDirectionality.Rtl : TextDirectionality.Ltr);
                default:
                    return new PseudoSimple(PseudoKind.Never);
            }
        }

        static PseudoSimple Flag(ElementState state) => new(PseudoKind.State, state);
        static PseudoSimple Of(PseudoKind kind) => new(kind);
        return name switch
        {
            "root" => Of(PseudoKind.Root),
            "scope" => Of(PseudoKind.Scope),
            "empty" => Of(PseudoKind.Empty),
            "first-child" => Of(PseudoKind.FirstChild),
            "last-child" => Of(PseudoKind.LastChild),
            "only-child" => Of(PseudoKind.OnlyChild),
            "first-of-type" => Of(PseudoKind.FirstOfType),
            "last-of-type" => Of(PseudoKind.LastOfType),
            "only-of-type" => Of(PseudoKind.OnlyOfType),
            "defined" => Of(PseudoKind.Defined),
            "link" or "any-link" or "-webkit-any-link" => Of(PseudoKind.Link),
            "disabled" => Of(PseudoKind.Disabled),
            "enabled" => Of(PseudoKind.Enabled),
            "checked" => Of(PseudoKind.Checked),
            "required" => Of(PseudoKind.Required),
            "optional" => Of(PseudoKind.Optional),
            "read-only" => Of(PseudoKind.ReadOnly),
            "read-write" => Of(PseudoKind.ReadWrite),
            "open" => Of(PseudoKind.Open),
            "indeterminate" => Of(PseudoKind.Indeterminate),
            "default" => Of(PseudoKind.Default),
            "hover" => Flag(ElementState.Hover),
            "active" => Flag(ElementState.Active),
            "focus" => Flag(ElementState.Focus),
            "focus-visible" => Flag(ElementState.FocusVisible),
            "focus-within" => Flag(ElementState.FocusWithin),
            "valid" => Flag(ElementState.Valid),
            "invalid" => Flag(ElementState.Invalid),
            "user-valid" => Flag(ElementState.UserValid),
            "user-invalid" => Flag(ElementState.UserInvalid),
            "in-range" => Flag(ElementState.InRange),
            "out-of-range" => Flag(ElementState.OutOfRange),
            "placeholder-shown" => Flag(ElementState.PlaceholderShown),
            "target" => Flag(ElementState.Target),
            _ => Of(PseudoKind.Never),
        };
    }

    // A compound left of a descendant or child combinator matches an ancestor of the subject.
    private uint[] CollectAncestorHashes()
    {
        var hashes = new List<uint>();
        for (int i = 0; i < Combinators.Length; i++)
        {
            if (Combinators[i] is not (CssCombinator.Descendant or CssCombinator.Child))
            {
                continue;
            }

            foreach (Simple s in Compounds[i])
            {
                switch (s)
                {
                    case IdSimple id:
                        hashes.Add(AncestorFilter.Hash('#', id.Id));
                        break;
                    case ClassSimple c:
                        hashes.Add(AncestorFilter.Hash('.', c.Name));
                        break;
                    case TypeSimple { Name: not "*" } t:
                        hashes.Add(AncestorFilter.Hash('<', t.Name));
                        break;
                    default:
                        break;
                }
            }
        }

        return [.. hashes.Take(4)];
    }
}
