using System.Collections.Immutable;
using System.Globalization;
using System.Text;

namespace Kweb.Syntax.Css;

/// <summary>Combinators of Selectors Level 4 (the column combinator is parsed but flagged unsupported).</summary>
public enum CssCombinator
{
    Descendant,
    Child,
    NextSibling,
    SubsequentSibling,
    Column,
}

/// <summary>Selector features that kweb parses but does not support (see KWEB2001/KWEB2002) or that influence matching.</summary>
[Flags]
public enum CssSelectorFeatures
{
    None = 0,
    ColumnCombinator = 1,
    ShadowSelectors = 2,
    NestingSelector = 4,
    Relative = 8,
    PseudoElement = 16,
}

/// <summary>Specificity (a, b, c) of Selectors Level 4 §17.</summary>
public readonly record struct CssSpecificity(int A, int B, int C) : IComparable<CssSpecificity>
{
    public static CssSpecificity Zero => default;

    public int CompareTo(CssSpecificity other) => A != other.A ? A.CompareTo(other.A) : B != other.B ? B.CompareTo(other.B) : C.CompareTo(other.C);

    public static CssSpecificity operator +(CssSpecificity x, CssSpecificity y) => Add(x, y);

    public static CssSpecificity Add(CssSpecificity x, CssSpecificity y) => new(x.A + y.A, x.B + y.B, x.C + y.C);

    public static bool operator <(CssSpecificity x, CssSpecificity y) => x.CompareTo(y) < 0;

    public static bool operator >(CssSpecificity x, CssSpecificity y) => x.CompareTo(y) > 0;

    public static bool operator <=(CssSpecificity x, CssSpecificity y) => x.CompareTo(y) <= 0;

    public static bool operator >=(CssSpecificity x, CssSpecificity y) => x.CompareTo(y) >= 0;

    public static CssSpecificity Max(CssSpecificity x, CssSpecificity y) => x >= y ? x : y;

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"({A},{B},{C})");
}

/// <summary>Base of all selector syntax nodes.</summary>
public abstract class CssSelectorNode
{
    private protected CssSelectorNode(TextSpan span) => Span = span;

    public TextSpan Span { get; }

    /// <summary>The selector in CSSOM <c>selectorText</c> form.</summary>
    public override string ToString()
    {
        var sb = new StringBuilder();
        CssSelectorSerializer.Write(this, sb);
        return sb.ToString();
    }
}

/// <summary>A comma-separated selector list.</summary>
public sealed class CssSelectorList : CssSelectorNode
{
    internal CssSelectorList(TextSpan span, ImmutableArray<CssComplexSelector> selectors, bool forgiving, CssSelectorFeatures features)
        : base(span)
    {
        Selectors = selectors;
        IsForgiving = forgiving;
        Features = features;
    }

    public ImmutableArray<CssComplexSelector> Selectors { get; }

    /// <summary>True for the argument of <c>:is()</c>/<c>:where()</c> (invalid items were dropped).</summary>
    public bool IsForgiving { get; }

    public CssSelectorFeatures Features { get; }

    /// <summary>Largest specificity of the complex selectors; <paramref name="parent"/> supplies the meaning of <c>&amp;</c>.</summary>
    public CssSpecificity GetSpecificity(CssSelectorList? parent = null) => CssSpecificityCalculator.MaxOf(this, parent);
}

/// <summary>A complex selector: compounds joined by combinators; relative selectors have a leading combinator.</summary>
public sealed class CssComplexSelector : CssSelectorNode
{
    internal CssComplexSelector(TextSpan span, CssCombinator? leading, bool implicitNesting, ImmutableArray<CssCompoundSelector> compounds, ImmutableArray<CssCombinator> combinators)
        : base(span)
    {
        LeadingCombinator = leading;
        IsImplicitlyNested = implicitNesting;
        Compounds = compounds;
        Combinators = combinators;
    }

    /// <summary>The combinator written before the first compound of a relative selector, if any.</summary>
    public CssCombinator? LeadingCombinator { get; }

    /// <summary>True for a selector of a nested style rule that has no <c>&amp;</c>: it is relative to the parent with an implied <c>&amp;</c>.</summary>
    public bool IsImplicitlyNested { get; }

    public ImmutableArray<CssCompoundSelector> Compounds { get; }

    /// <summary><c>Combinators[i]</c> sits between <c>Compounds[i]</c> and <c>Compounds[i + 1]</c>.</summary>
    public ImmutableArray<CssCombinator> Combinators { get; }

    public CssSpecificity GetSpecificity(CssSelectorList? parent = null) => CssSpecificityCalculator.Of(this, parent);
}

/// <summary>A sequence of simple selectors (type/universal first, then the others in source order).</summary>
public sealed class CssCompoundSelector : CssSelectorNode
{
    internal CssCompoundSelector(TextSpan span, ImmutableArray<CssSimpleSelector> parts)
        : base(span) => Parts = parts;

    public ImmutableArray<CssSimpleSelector> Parts { get; }
}

/// <summary>Base of simple selectors.</summary>
public abstract class CssSimpleSelector : CssSelectorNode
{
    private protected CssSimpleSelector(TextSpan span)
        : base(span)
    {
    }
}

/// <summary>A type or universal selector with optional namespace (<c>null</c>: none written, <c>""</c>: <c>|a</c>, <c>"*"</c>: any).</summary>
public sealed class CssTypeSelector : CssSimpleSelector
{
    internal CssTypeSelector(TextSpan span, string? ns, string name)
        : base(span)
    {
        Namespace = ns;
        LocalName = name;
    }

    public string? Namespace { get; }

    /// <summary>The element name, or <c>*</c> for the universal selector.</summary>
    public string LocalName { get; }

    public bool IsUniversal => LocalName == "*";
}

public sealed class CssClassSelector : CssSimpleSelector
{
    internal CssClassSelector(TextSpan span, string name)
        : base(span) => Name = name;

    public string Name { get; }
}

public sealed class CssIdSelector : CssSimpleSelector
{
    internal CssIdSelector(TextSpan span, string name)
        : base(span) => Name = name;

    public string Name { get; }
}

public sealed class CssNestingSelector : CssSimpleSelector
{
    internal CssNestingSelector(TextSpan span)
        : base(span)
    {
    }
}

/// <summary>Attribute matching operators.</summary>
public enum CssAttributeMatch
{
    Exists,
    Equals,
    Includes,
    DashMatch,
    Prefix,
    Suffix,
    Substring,
}

/// <summary>Case sensitivity flag of an attribute selector.</summary>
public enum CssAttributeCase
{
    Default,
    Insensitive,
    Sensitive,
}

public sealed class CssAttributeSelector : CssSimpleSelector
{
    internal CssAttributeSelector(TextSpan span, string? ns, string name, CssAttributeMatch match, string? value, bool valueWasString, CssAttributeCase caseFlag)
        : base(span)
    {
        Namespace = ns;
        Name = name;
        Match = match;
        Value = value;
        ValueWasString = valueWasString;
        CaseFlag = caseFlag;
    }

    public string? Namespace { get; }

    public string Name { get; }

    public CssAttributeMatch Match { get; }

    public string? Value { get; }

    public bool ValueWasString { get; }

    public CssAttributeCase CaseFlag { get; }
}

/// <summary>A pseudo-class, optionally functional. Arguments are kept in the member that fits the pseudo-class.</summary>
public sealed class CssPseudoClassSelector : CssSimpleSelector
{
    internal CssPseudoClassSelector(TextSpan span, string name, bool functional)
        : base(span)
    {
        Name = name;
        IsFunctional = functional;
    }

    /// <summary>Lowercase name without the colon.</summary>
    public string Name { get; }

    public bool IsFunctional { get; }

    /// <summary>Selector argument of <c>:is :where :not :has :host :host-context :current</c> and the <c>of S</c> part of <c>:nth-child</c>.</summary>
    public CssSelectorList? Selectors { get; internal init; }

    /// <summary>The <c>An+B</c> argument of the <c>:nth-*</c> pseudo-classes.</summary>
    public CssAnPlusB? Nth { get; internal init; }

    /// <summary>Other arguments (<c>:lang</c>, <c>:dir</c>, <c>:state</c>) as trimmed component values.</summary>
    public ImmutableArray<CssComponentValue> RawArguments { get; internal init; }
}

public sealed class CssPseudoElementSelector : CssSimpleSelector
{
    internal CssPseudoElementSelector(TextSpan span, string name, bool functional, bool legacySingleColon)
        : base(span)
    {
        Name = name;
        IsFunctional = functional;
        IsLegacySingleColon = legacySingleColon;
    }

    public string Name { get; }

    public bool IsFunctional { get; }

    /// <summary>Written with one colon (<c>:before</c>); serialized with two.</summary>
    public bool IsLegacySingleColon { get; }

    /// <summary>Argument of <c>::slotted</c> and <c>::cue</c>.</summary>
    public CssSelectorList? Selectors { get; internal init; }

    /// <summary>Other arguments (<c>::part</c>, <c>::highlight</c>, <c>::view-transition-*</c>) as trimmed component values.</summary>
    public ImmutableArray<CssComponentValue> RawArguments { get; internal init; }
}
