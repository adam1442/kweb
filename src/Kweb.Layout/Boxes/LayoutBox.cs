using Kweb.Dom;
using Kweb.Style;

namespace Kweb.Layout;

/// <summary>What a box of the box tree is.</summary>
public enum BoxKind
{
    /// <summary>A block container (CSS 2.1 9.2.1).</summary>
    Block,

    /// <summary>An inline box.</summary>
    Inline,

    /// <summary>A run of text.</summary>
    Text,

    /// <summary>A replaced element.</summary>
    Replaced,

    /// <summary>A forced line break (<c>br</c>).</summary>
    LineBreak,

    /// <summary>A line break opportunity (<c>wbr</c>).</summary>
    WordBreak,
}

/// <summary>Natural dimensions of a replaced element (css-images-3).</summary>
/// <param name="Width">Natural width in px, if any.</param>
/// <param name="Height">Natural height in px, if any.</param>
/// <param name="Ratio">Natural width / height, if any.</param>
public sealed record ReplacedSize(double? Width, double? Height, double? Ratio);

/// <summary>Supplies natural dimensions of replaced elements (images, video, canvas).</summary>
public interface IReplacedSizeProvider
{
    /// <summary>The natural size of an element, or null to use the built-in default.</summary>
    /// <param name="element">A replaced element.</param>
    /// <returns>The natural size.</returns>
    ReplacedSize? GetNaturalSize(Element element);
}

/// <summary>A node of the box tree (CSS 2.1 9.2).</summary>
public sealed class LayoutBox
{
    private readonly List<LayoutBox> _children = [];

    internal LayoutBox(BoxKind kind, Boxes.LayoutStyle style, Element? element = null, PseudoElementKind? pseudo = null)
    {
        Kind = kind;
        Style = style;
        Element = element;
        Pseudo = pseudo;
    }

    /// <summary>Box type.</summary>
    public BoxKind Kind { get; }

    /// <summary>The element that generated the box; null for anonymous and text boxes.</summary>
    public Element? Element { get; }

    /// <summary>The pseudo-element this box represents, if any (with <see cref="Element"/> as originating element).</summary>
    public PseudoElementKind? Pseudo { get; }

    /// <summary>Whether the box is anonymous.</summary>
    public bool IsAnonymous => Element is null;

    /// <summary>Child boxes.</summary>
    public IReadOnlyList<LayoutBox> Children => _children;

    /// <summary>Text of a text box.</summary>
    public string? Text { get; internal init; }

    internal Text.ITextShaper? Shaper { get; set; }

    /// <summary>The DOM text node of a text box.</summary>
    internal Kweb.Dom.Text? Source { get; init; }

    /// <summary>Offset of <see cref="Text"/> in the DOM text node (a node split by <c>::first-letter</c>).</summary>
    internal int SourceStart { get; init; }

    /// <summary>Decorations that apply to the text of this box.</summary>
    internal System.Collections.Immutable.ImmutableArray<Text.TextDecoration> Decorations { get; set; } = [];

    /// <summary>The marker of a list item with <c>list-style-position: outside</c>.</summary>
    internal LayoutBox? OutsideMarker { get; set; }

    /// <summary>
    /// The same inline formatting context styled as the first formatted line (<c>::first-line</c>): a shadow copy of the
    /// inline boxes and text boxes. Atomic, floated and positioned boxes are shared with the real tree.
    /// </summary>
    internal LayoutBox? FirstLine { get; set; }

    /// <summary>For a box of a <see cref="FirstLine"/> copy, the box it was copied from.</summary>
    internal LayoutBox? Original { get; init; }

    /// <summary>Natural size of a replaced box.</summary>
    public ReplacedSize? NaturalSize { get; internal init; }

    /// <summary>True when the children form an inline formatting context.</summary>
    public bool ChildrenAreInline { get; internal set; }

    internal Boxes.LayoutStyle Style { get; set; }

    /// <summary>Cached min-content and max-content content-box widths.</summary>
    internal (LayoutUnit Min, LayoutUnit Max)? IntrinsicCache { get; set; }

    internal bool? CollapsesThroughCache { get; set; }

    internal bool IsFloating => Style.Float != Boxes.FloatSide.None && !Style.IsOutOfFlow;

    internal bool IsInFlow => !IsFloating && !Style.IsOutOfFlow;

    internal bool IsInlineLevel => IsInFlow && (Kind is BoxKind.Text or BoxKind.Inline or BoxKind.LineBreak or BoxKind.WordBreak
        || Style.Display.StartsWith("inline", StringComparison.Ordinal));

    internal void Add(LayoutBox child) => _children.Add(child);

    internal void Replace(int index, IEnumerable<LayoutBox> boxes)
    {
        _children.RemoveAt(index);
        _children.InsertRange(index, boxes);
    }
}
