using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

namespace Kweb.Syntax.Css;

/// <summary>Converts the component values of a declaration into a typed value (the hook used by the style engine).</summary>
public interface ICssValueParser<T>
{
    bool TryParse(ImmutableArray<CssComponentValue> value, DiagnosticBag? diagnostics, out T result);
}

/// <summary>Base of the typed CSS syntax tree.</summary>
public abstract class CssSyntaxNode
{
    private protected CssSyntaxNode(TextSpan span) => Span = span;

    public TextSpan Span { get; }
}

/// <summary>An entry of a rule list or declaration block: a declaration or a rule.</summary>
public abstract class CssBlockItemSyntax : CssSyntaxNode
{
    private protected CssBlockItemSyntax(TextSpan span)
        : base(span)
    {
    }
}

/// <summary>A declaration. The value is kept as component values (needed for <c>var()</c>).</summary>
public sealed class CssDeclarationSyntax : CssBlockItemSyntax
{
    internal CssDeclarationSyntax(TextSpan span, string name, TextSpan nameSpan, ImmutableArray<CssComponentValue> value, bool important, string? originalText)
        : base(span)
    {
        Name = name;
        NameSpan = nameSpan;
        Value = value;
        Important = important;
        OriginalValueText = originalText;
    }

    /// <summary>Property name as written.</summary>
    public string Name { get; }

    public TextSpan NameSpan { get; }

    public bool IsCustomProperty => Name.StartsWith("--", StringComparison.Ordinal);

    /// <summary>ASCII-lowercase name, except for custom properties which are case-sensitive.</summary>
    public string NormalizedName => IsCustomProperty ? Name : CssAscii.Lower(Name);

    /// <summary>Value component values without leading/trailing whitespace and without <c>!important</c>.</summary>
    public ImmutableArray<CssComponentValue> Value { get; }

    public bool Important { get; }

    /// <summary>For custom properties: the source text of the value (CSS Variables 1 keeps the original text).</summary>
    public string? OriginalValueText { get; }

    /// <summary>Typed parse hook: runs <paramref name="parser"/> over the value.</summary>
    public bool TryParseValue<T>(ICssValueParser<T> parser, DiagnosticBag? diagnostics, out T result)
    {
        ArgumentNullException.ThrowIfNull(parser);
        return parser.TryParse(Value, diagnostics, out result);
    }
}

/// <summary>Base of all rules.</summary>
public abstract class CssRuleSyntax : CssBlockItemSyntax
{
    private protected CssRuleSyntax(TextSpan span)
        : base(span)
    {
    }
}

/// <summary>A style rule with selector list, declarations and nested rules in source order.</summary>
public sealed class CssStyleRuleSyntax : CssRuleSyntax
{
    internal CssStyleRuleSyntax(TextSpan span, ImmutableArray<CssComponentValue> prelude, CssSelectorList selectors, ImmutableArray<CssBlockItemSyntax> items)
        : base(span)
    {
        Prelude = prelude;
        Selectors = selectors;
        Items = items;
    }

    public ImmutableArray<CssComponentValue> Prelude { get; }

    public CssSelectorList Selectors { get; }

    /// <summary>Declarations and nested rules in source order (declarations after a nested rule form a CSSNestedDeclarations rule).</summary>
    public ImmutableArray<CssBlockItemSyntax> Items { get; }

    public IEnumerable<CssDeclarationSyntax> Declarations => Items.OfType<CssDeclarationSyntax>();

    public IEnumerable<CssRuleSyntax> NestedRules => Items.OfType<CssRuleSyntax>();
}

/// <summary>Base of all at-rules.</summary>
public abstract class CssAtRuleSyntax : CssRuleSyntax
{
    private protected CssAtRuleSyntax(TextSpan span, string name, TextSpan nameSpan, ImmutableArray<CssComponentValue> prelude, bool hasBlock)
        : base(span)
    {
        Name = name;
        NameSpan = nameSpan;
        Prelude = prelude;
        HasBlock = hasBlock;
    }

    /// <summary>The at-keyword name without <c>@</c>, as written.</summary>
    public string Name { get; }

    public TextSpan NameSpan { get; }

    public ImmutableArray<CssComponentValue> Prelude { get; }

    public bool HasBlock { get; }
}

/// <summary>An at-rule whose block holds rules (and, inside style rules, declarations).</summary>
public abstract class CssGroupRuleSyntax : CssAtRuleSyntax
{
    private protected CssGroupRuleSyntax(TextSpan span, string name, TextSpan nameSpan, ImmutableArray<CssComponentValue> prelude, bool hasBlock, ImmutableArray<CssBlockItemSyntax> items)
        : base(span, name, nameSpan, prelude, hasBlock) => Items = items;

    public ImmutableArray<CssBlockItemSyntax> Items { get; }

    public IEnumerable<CssRuleSyntax> Rules => Items.OfType<CssRuleSyntax>();

    public IEnumerable<CssDeclarationSyntax> Declarations => Items.OfType<CssDeclarationSyntax>();
}

public sealed class CssMediaRuleSyntax : CssGroupRuleSyntax
{
    internal CssMediaRuleSyntax(TextSpan span, string name, TextSpan nameSpan, ImmutableArray<CssComponentValue> prelude, ImmutableArray<CssMediaQuery> queries, ImmutableArray<CssBlockItemSyntax> items)
        : base(span, name, nameSpan, prelude, true, items) => Queries = queries;

    public ImmutableArray<CssMediaQuery> Queries { get; }
}

public sealed class CssSupportsRuleSyntax : CssGroupRuleSyntax
{
    internal CssSupportsRuleSyntax(TextSpan span, string name, TextSpan nameSpan, ImmutableArray<CssComponentValue> prelude, CssCondition condition, ImmutableArray<CssBlockItemSyntax> items)
        : base(span, name, nameSpan, prelude, true, items) => Condition = condition;

    public CssCondition Condition { get; }
}

public sealed class CssContainerRuleSyntax : CssGroupRuleSyntax
{
    internal CssContainerRuleSyntax(TextSpan span, string name, TextSpan nameSpan, ImmutableArray<CssComponentValue> prelude, CssContainerQuery query, ImmutableArray<CssBlockItemSyntax> items)
        : base(span, name, nameSpan, prelude, true, items) => Query = query;

    public CssContainerQuery Query { get; }
}

/// <summary><c>@layer</c> in block form (zero or one name; zero = anonymous layer) or statement form (one or more names, no block).</summary>
public sealed class CssLayerRuleSyntax : CssGroupRuleSyntax
{
    internal CssLayerRuleSyntax(TextSpan span, string name, TextSpan nameSpan, ImmutableArray<CssComponentValue> prelude, bool hasBlock, ImmutableArray<ImmutableArray<string>> names, ImmutableArray<CssBlockItemSyntax> items)
        : base(span, name, nameSpan, prelude, hasBlock, items) => Names = names;

    public ImmutableArray<ImmutableArray<string>> Names { get; }

    public bool IsStatement => !HasBlock;
}

public sealed class CssScopeRuleSyntax : CssGroupRuleSyntax
{
    internal CssScopeRuleSyntax(TextSpan span, string name, TextSpan nameSpan, ImmutableArray<CssComponentValue> prelude, CssSelectorList? start, CssSelectorList? end, ImmutableArray<CssBlockItemSyntax> items)
        : base(span, name, nameSpan, prelude, true, items)
    {
        Start = start;
        End = end;
    }

    public CssSelectorList? Start { get; }

    public CssSelectorList? End { get; }
}

public sealed class CssStartingStyleRuleSyntax : CssGroupRuleSyntax
{
    internal CssStartingStyleRuleSyntax(TextSpan span, string name, TextSpan nameSpan, ImmutableArray<CssComponentValue> prelude, ImmutableArray<CssBlockItemSyntax> items)
        : base(span, name, nameSpan, prelude, true, items)
    {
    }
}

public sealed class CssImportRuleSyntax : CssAtRuleSyntax
{
    internal CssImportRuleSyntax(TextSpan span, string name, TextSpan nameSpan, ImmutableArray<CssComponentValue> prelude, string url, bool hasLayer, ImmutableArray<string> layerName, CssCondition? supports, ImmutableArray<CssMediaQuery> media)
        : base(span, name, nameSpan, prelude, false)
    {
        Url = url;
        HasLayer = hasLayer;
        LayerName = layerName;
        Supports = supports;
        Media = media;
    }

    [SuppressMessage("Design", "CA1056:URI-like properties should not be strings", Justification = "Relative references and invalid URLs are preserved verbatim; resolution happens in the resource loader.")]
    public string Url { get; }

    /// <summary>True for <c>layer</c> and <c>layer(name)</c>; <see cref="LayerName"/> is empty for the anonymous layer.</summary>
    public bool HasLayer { get; }

    public ImmutableArray<string> LayerName { get; }

    public CssCondition? Supports { get; }

    public ImmutableArray<CssMediaQuery> Media { get; }
}

public sealed class CssNamespaceRuleSyntax : CssAtRuleSyntax
{
    internal CssNamespaceRuleSyntax(TextSpan span, string name, TextSpan nameSpan, ImmutableArray<CssComponentValue> prelude, string? prefix, string namespaceName)
        : base(span, name, nameSpan, prelude, false)
    {
        Prefix = prefix;
        NamespaceName = namespaceName;
    }

    public string? Prefix { get; }

    /// <summary>The namespace name (the string or <c>url()</c> operand).</summary>
    public string NamespaceName { get; }
}

public sealed class CssCharsetRuleSyntax : CssAtRuleSyntax
{
    internal CssCharsetRuleSyntax(TextSpan span, string name, TextSpan nameSpan, ImmutableArray<CssComponentValue> prelude, string encoding)
        : base(span, name, nameSpan, prelude, false) => Encoding = encoding;

    public string Encoding { get; }
}

/// <summary>An at-rule whose block holds declarations: <c>@font-face</c>, <c>@property</c>, <c>@page</c>.</summary>
public sealed class CssDeclarationBlockRuleSyntax : CssAtRuleSyntax
{
    internal CssDeclarationBlockRuleSyntax(TextSpan span, string name, TextSpan nameSpan, ImmutableArray<CssComponentValue> prelude, CssDeclarationBlockKind kind, ImmutableArray<CssBlockItemSyntax> items, string? descriptorName)
        : base(span, name, nameSpan, prelude, true)
    {
        Kind = kind;
        Items = items;
        PropertyName = descriptorName;
    }

    public CssDeclarationBlockKind Kind { get; }

    /// <summary>Declarations (and, for <c>@page</c>, margin at-rules) in source order.</summary>
    public ImmutableArray<CssBlockItemSyntax> Items { get; }

    public IEnumerable<CssDeclarationSyntax> Declarations => Items.OfType<CssDeclarationSyntax>();

    /// <summary>The registered custom property name of <c>@property</c>.</summary>
    public string? PropertyName { get; }
}

public enum CssDeclarationBlockKind
{
    FontFace,
    Property,
    Page,
}

public sealed class CssKeyframesRuleSyntax : CssAtRuleSyntax
{
    internal CssKeyframesRuleSyntax(TextSpan span, string name, TextSpan nameSpan, ImmutableArray<CssComponentValue> prelude, string animationName, ImmutableArray<CssKeyframeRuleSyntax> keyframes)
        : base(span, name, nameSpan, prelude, true)
    {
        AnimationName = animationName;
        Keyframes = keyframes;
    }

    public string AnimationName { get; }

    public ImmutableArray<CssKeyframeRuleSyntax> Keyframes { get; }
}

public sealed class CssKeyframeRuleSyntax : CssRuleSyntax
{
    internal CssKeyframeRuleSyntax(TextSpan span, ImmutableArray<CssComponentValue> prelude, ImmutableArray<double> offsets, ImmutableArray<CssBlockItemSyntax> items)
        : base(span)
    {
        Prelude = prelude;
        Offsets = offsets;
        Items = items;
    }

    public ImmutableArray<CssComponentValue> Prelude { get; }

    /// <summary>Offsets in percent (<c>from</c> = 0, <c>to</c> = 100).</summary>
    public ImmutableArray<double> Offsets { get; }

    public ImmutableArray<CssBlockItemSyntax> Items { get; }

    public IEnumerable<CssDeclarationSyntax> Declarations => Items.OfType<CssDeclarationSyntax>();
}

/// <summary>An at-rule kweb does not know (or a margin at-rule of <c>@page</c>), preserved verbatim.</summary>
public sealed class CssUnknownAtRuleSyntax : CssAtRuleSyntax
{
    internal CssUnknownAtRuleSyntax(TextSpan span, string name, TextSpan nameSpan, ImmutableArray<CssComponentValue> prelude, CssSimpleBlock? block)
        : base(span, name, nameSpan, prelude, block is not null) => Block = block;

    public CssSimpleBlock? Block { get; }
}

/// <summary>A parsed style sheet.</summary>
public sealed class CssStylesheetSyntax : CssSyntaxNode
{
    internal CssStylesheetSyntax(string text, ImmutableArray<CssRuleSyntax> rules, ImmutableArray<Diagnostic> diagnostics)
        : base(new TextSpan(0, text.Length))
    {
        Text = text;
        Rules = rules;
        Diagnostics = diagnostics;
    }

    public string Text { get; }

    public ImmutableArray<CssRuleSyntax> Rules { get; }

    public ImmutableArray<Diagnostic> Diagnostics { get; }

    /// <summary>Serializes the style sheet (see <see cref="CssSerializer.Serialize(CssStylesheetSyntax, CssSerializationStyle)"/>).</summary>
    public override string ToString() => CssSerializer.Serialize(this, CssSerializationStyle.Pretty);
}

/// <summary>Visits a syntax tree; the default implementation walks all children.</summary>
public abstract class CssSyntaxVisitor
{
    public virtual void Visit(CssSyntaxNode? node)
    {
        switch (node)
        {
            case null:
                return;
            case CssStylesheetSyntax s:
                VisitStylesheet(s);
                break;
            case CssStyleRuleSyntax r:
                VisitStyleRule(r);
                break;
            case CssDeclarationSyntax d:
                VisitDeclaration(d);
                break;
            case CssAtRuleSyntax a:
                VisitAtRule(a);
                break;
            case CssKeyframeRuleSyntax k:
                VisitKeyframe(k);
                break;
            default:
                break;
        }
    }

    public virtual void VisitStylesheet(CssStylesheetSyntax node)
    {
        ArgumentNullException.ThrowIfNull(node);
        foreach (CssRuleSyntax r in node.Rules)
        {
            Visit(r);
        }
    }

    public virtual void VisitStyleRule(CssStyleRuleSyntax node)
    {
        ArgumentNullException.ThrowIfNull(node);
        foreach (CssBlockItemSyntax i in node.Items)
        {
            Visit(i);
        }
    }

    public virtual void VisitDeclaration(CssDeclarationSyntax node)
    {
    }

    public virtual void VisitKeyframe(CssKeyframeRuleSyntax node)
    {
        ArgumentNullException.ThrowIfNull(node);
        foreach (CssBlockItemSyntax i in node.Items)
        {
            Visit(i);
        }
    }

    /// <summary>Called for every at-rule; the default visits the children of group, declaration-block and keyframes rules.</summary>
    public virtual void VisitAtRule(CssAtRuleSyntax node)
    {
        ArgumentNullException.ThrowIfNull(node);
        switch (node)
        {
            case CssGroupRuleSyntax g:
                foreach (CssBlockItemSyntax i in g.Items)
                {
                    Visit(i);
                }

                break;
            case CssDeclarationBlockRuleSyntax b:
                foreach (CssBlockItemSyntax i in b.Items)
                {
                    Visit(i);
                }

                break;
            case CssKeyframesRuleSyntax k:
                foreach (CssKeyframeRuleSyntax i in k.Keyframes)
                {
                    Visit(i);
                }

                break;
            default:
                break;
        }
    }
}
