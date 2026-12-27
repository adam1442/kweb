using System.Collections.Immutable;

namespace Kweb.Syntax.Html;

/// <summary>The XML namespace an element or attribute belongs to.</summary>
public enum HtmlNamespace
{
    /// <summary>No namespace (ordinary attributes).</summary>
    None = 0,

    /// <summary>The HTML namespace.</summary>
    Html,

    /// <summary>The SVG namespace.</summary>
    Svg,

    /// <summary>The MathML namespace.</summary>
    MathMl,

    /// <summary>The XLink namespace (foreign attributes only).</summary>
    XLink,

    /// <summary>The XML namespace (foreign attributes only).</summary>
    Xml,

    /// <summary>The XMLNS namespace (foreign attributes only).</summary>
    Xmlns,
}

/// <summary>Quirks mode of a parsed document, determined from the DOCTYPE.</summary>
public enum HtmlQuirksMode
{
    /// <summary>Standards mode.</summary>
    NoQuirks = 0,

    /// <summary>Limited-quirks (almost standards) mode.</summary>
    LimitedQuirks,

    /// <summary>Quirks mode.</summary>
    Quirks,
}

/// <summary>Discriminates the concrete type of an <see cref="HtmlSyntaxNode"/>.</summary>
public enum HtmlSyntaxKind
{
    /// <summary>A <see cref="HtmlDocumentSyntax"/>.</summary>
    Document = 0,

    /// <summary>An <see cref="ElementSyntax"/>.</summary>
    Element,

    /// <summary>A <see cref="TextSyntax"/>.</summary>
    Text,

    /// <summary>A <see cref="CommentSyntax"/>.</summary>
    Comment,

    /// <summary>A <see cref="DoctypeSyntax"/>.</summary>
    Doctype,

    /// <summary>A <see cref="ProcessingInstructionSyntax"/>.</summary>
    ProcessingInstruction,
}

/// <summary>
/// Base class of the immutable HTML syntax tree. Nodes hold absolute source offsets and no parent pointer,
/// so a subtree can be reused by an incremental parser (see ADR-0021).
/// </summary>
public abstract class HtmlSyntaxNode
{
    private protected HtmlSyntaxNode(TextSpan span, bool isImplied)
    {
        Span = span;
        IsImplied = isImplied;
    }

    /// <summary>The concrete kind of this node.</summary>
    public abstract HtmlSyntaxKind Kind { get; }

    /// <summary>
    /// The source range covered by this node, including all descendants. Descendant spans are always contained in
    /// the span of their parent; siblings may be out of source order after foster parenting or the adoption agency.
    /// </summary>
    public TextSpan Span { get; }

    /// <summary>True when the node was created by error recovery and has no (or only a duplicated) source token.</summary>
    public bool IsImplied { get; }

    /// <summary>The child nodes (empty for leaf nodes). For a template element these are the template contents.</summary>
    public virtual ImmutableArray<HtmlSyntaxNode> Children => ImmutableArray<HtmlSyntaxNode>.Empty;
}

/// <summary>The root of a parsed document (or of a parsed fragment).</summary>
public sealed class HtmlDocumentSyntax : HtmlSyntaxNode
{
    internal HtmlDocumentSyntax(TextSpan span, ImmutableArray<HtmlSyntaxNode> children, HtmlQuirksMode quirksMode, bool isFragment)
        : base(span, isImplied: false)
    {
        Children = children;
        QuirksMode = quirksMode;
        IsFragment = isFragment;
    }

    /// <inheritdoc />
    public override HtmlSyntaxKind Kind => HtmlSyntaxKind.Document;

    /// <inheritdoc />
    public override ImmutableArray<HtmlSyntaxNode> Children { get; }

    /// <summary>The quirks mode derived from the DOCTYPE (always <see cref="HtmlQuirksMode.NoQuirks"/> for fragments).</summary>
    public HtmlQuirksMode QuirksMode { get; }

    /// <summary>True when the tree is the result of <see cref="HtmlParser.ParseFragment"/>.</summary>
    public bool IsFragment { get; }
}

/// <summary>An attribute of an element with the spans of its name and (raw) value.</summary>
public sealed class AttributeSyntax
{
    internal AttributeSyntax(string name, string? prefix, HtmlNamespace ns, string value, TextSpan nameSpan, TextSpan? valueSpan, TextSpan span)
    {
        Name = name;
        Prefix = prefix;
        Namespace = ns;
        Value = value;
        NameSpan = nameSpan;
        ValueSpan = valueSpan;
        Span = span;
    }

    /// <summary>The local name (lower-cased by the tokenizer; case-adjusted for SVG/MathML elements).</summary>
    public string Name { get; }

    /// <summary>The prefix of a foreign attribute such as <c>xlink:href</c>, or <see langword="null"/>.</summary>
    public string? Prefix { get; }

    /// <summary>The namespace of the attribute.</summary>
    public HtmlNamespace Namespace { get; }

    /// <summary>The value after character-reference decoding (empty for a valueless attribute).</summary>
    public string Value { get; }

    /// <summary>The span of the attribute name.</summary>
    public TextSpan NameSpan { get; }

    /// <summary>The span of the raw value between the quotes, or <see langword="null"/> for a valueless attribute.</summary>
    public TextSpan? ValueSpan { get; }

    /// <summary>The span from the first character of the name to the end of the value (or name).</summary>
    public TextSpan Span { get; }

    /// <summary>The name as written for display: <c>prefix:name</c> or <c>name</c>.</summary>
    public string QualifiedName => Prefix is null ? Name : Prefix + ":" + Name;
}

/// <summary>An element.</summary>
public sealed class ElementSyntax : HtmlSyntaxNode
{
    internal ElementSyntax(
        TextSpan span,
        bool isImplied,
        string name,
        HtmlNamespace ns,
        TextSpan nameSpan,
        ImmutableArray<AttributeSyntax> attributes,
        TextSpan startTagSpan,
        TextSpan? endTagSpan,
        bool selfClosingSyntax,
        ImmutableArray<HtmlSyntaxNode> children)
        : base(span, isImplied)
    {
        Name = name;
        Namespace = ns;
        NameSpan = nameSpan;
        Attributes = attributes;
        StartTagSpan = startTagSpan;
        EndTagSpan = endTagSpan;
        HasSelfClosingSyntax = selfClosingSyntax;
        Children = children;
    }

    /// <inheritdoc />
    public override HtmlSyntaxKind Kind => HtmlSyntaxKind.Element;

    /// <inheritdoc />
    public override ImmutableArray<HtmlSyntaxNode> Children { get; }

    /// <summary>The local name; case-adjusted for SVG elements, lower-case for HTML elements (custom elements included).</summary>
    public string Name { get; }

    /// <summary>The element namespace.</summary>
    public HtmlNamespace Namespace { get; }

    /// <summary>The span of the tag name in the start tag (empty for implied elements).</summary>
    public TextSpan NameSpan { get; }

    /// <summary>The attributes in source order.</summary>
    public ImmutableArray<AttributeSyntax> Attributes { get; }

    /// <summary>The span of the start tag (empty for implied elements; the original start tag for adoption-agency clones).</summary>
    public TextSpan StartTagSpan { get; }

    /// <summary>The span of the end tag, or <see langword="null"/> when the element was closed implicitly or is void.</summary>
    public TextSpan? EndTagSpan { get; }

    /// <summary>True when the start tag was written with a trailing slash (<c>&lt;x/&gt;</c>).</summary>
    public bool HasSelfClosingSyntax { get; }

    /// <summary>True when the element has no end tag in the source although its content model requires closing.</summary>
    public bool HasImpliedEndTag => EndTagSpan is null && !(Namespace == HtmlNamespace.Html && HtmlParser.IsVoidElement(Name));

    /// <summary>True for an HTML <c>template</c> element, whose <see cref="HtmlSyntaxNode.Children"/> are the template contents.</summary>
    public bool IsTemplate => Namespace == HtmlNamespace.Html && Name == "template";

    /// <summary>Returns the attribute with the given local name (ordinal comparison) or <see langword="null"/>.</summary>
    public AttributeSyntax? GetAttribute(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        foreach (AttributeSyntax attribute in Attributes)
        {
            if (attribute.Prefix is null && string.Equals(attribute.Name, name, StringComparison.Ordinal))
            {
                return attribute;
            }
        }

        return null;
    }
}

/// <summary>A text node. Adjacent text is coalesced; <see cref="Text"/> is the decoded value.</summary>
public sealed class TextSyntax : HtmlSyntaxNode
{
    internal TextSyntax(TextSpan span, string text, bool isImplied)
        : base(span, isImplied)
    {
        Text = text;
    }

    /// <inheritdoc />
    public override HtmlSyntaxKind Kind => HtmlSyntaxKind.Text;

    /// <summary>The text after character-reference decoding and newline normalisation.</summary>
    public string Text { get; }
}

/// <summary>A comment (including bogus comments produced by error recovery).</summary>
public sealed class CommentSyntax : HtmlSyntaxNode
{
    internal CommentSyntax(TextSpan span, string data)
        : base(span, isImplied: false)
    {
        Data = data;
    }

    /// <inheritdoc />
    public override HtmlSyntaxKind Kind => HtmlSyntaxKind.Comment;

    /// <summary>The comment data (without the delimiters).</summary>
    public string Data { get; }
}

/// <summary>A processing instruction (<c>&lt;?target data&gt;</c>) as defined by the current WHATWG tokenizer.</summary>
public sealed class ProcessingInstructionSyntax : HtmlSyntaxNode
{
    internal ProcessingInstructionSyntax(TextSpan span, string target, string data)
        : base(span, isImplied: false)
    {
        Target = target;
        Data = data;
    }

    /// <inheritdoc />
    public override HtmlSyntaxKind Kind => HtmlSyntaxKind.ProcessingInstruction;

    /// <summary>The target.</summary>
    public string Target { get; }

    /// <summary>The data (without the leading whitespace and the closing <c>?&gt;</c>).</summary>
    public string Data { get; }
}

/// <summary>A DOCTYPE.</summary>
public sealed class DoctypeSyntax : HtmlSyntaxNode
{
    internal DoctypeSyntax(TextSpan span, string name, string? publicId, string? systemId, bool forceQuirks)
        : base(span, isImplied: false)
    {
        Name = name;
        PublicId = publicId;
        SystemId = systemId;
        ForceQuirks = forceQuirks;
    }

    /// <inheritdoc />
    public override HtmlSyntaxKind Kind => HtmlSyntaxKind.Doctype;

    /// <summary>The (lower-cased) name; empty when missing.</summary>
    public string Name { get; }

    /// <summary>The public identifier or <see langword="null"/> when missing.</summary>
    public string? PublicId { get; }

    /// <summary>The system identifier or <see langword="null"/> when missing.</summary>
    public string? SystemId { get; }

    /// <summary>The tokenizer's force-quirks flag.</summary>
    public bool ForceQuirks { get; }
}
