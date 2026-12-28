using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Kweb.Dom;
using Kweb.Style;

namespace Kweb.Layout;

/// <summary>Reserved for fragmentation (css-break); block layout never produces one yet.</summary>
public sealed class BreakToken
{
    private BreakToken()
    {
    }
}

/// <summary>The immutable geometry of one box (ADR-0006). <see cref="Rect"/> is the border box relative to the parent's border box.</summary>
public sealed class Fragment
{
    private LayoutRect _rect;
    private BoxStrut _margin;

    internal Fragment()
    {
    }

    /// <summary>The element that generated the box.</summary>
    public Element? Element { get; internal init; }

    /// <summary>The pseudo-element, if the box is one.</summary>
    public PseudoElementKind? Pseudo { get; internal init; }

    /// <summary>Box type.</summary>
    public BoxKind Kind { get; internal init; }

    /// <summary>Border box relative to the parent fragment.</summary>
    public LayoutRect Rect
    {
        get => _rect;
        internal init => _rect = value;
    }

    /// <summary>Child fragments in box tree order.</summary>
    public ImmutableArray<Fragment> Children { get; internal init; } = [];

    /// <summary>First baseline relative to the border box top; null when there is none.</summary>
    public LayoutUnit? Baseline { get; internal init; }

    /// <summary>Last baseline relative to the border box top (the baseline of an inline-block); null when there is none.</summary>
    public LayoutUnit? LastBaseline { get; internal init; }

    /// <summary>An inline box without decorations: <c>getClientRects</c> reports its content instead.</summary>
    public bool IsCulled { get; internal init; }

    /// <summary>Preserved spaces hanging past the end of a line; they do not add scrollable overflow.</summary>
    public bool IsHanging { get; internal init; }

    /// <summary>The style to paint an element-less box with (the <c>::first-line</c> background); normally null.</summary>
    public ComputedStyle? PaintStyle { get; internal init; }

    // Set on a text fragment cut by text-overflow or line-clamp.
    internal (LayoutUnit Kept, LayoutUnit Ellipsis)? Truncation { get; init; }

    /// <summary>Glyphs and characters of a text fragment.</summary>
    public Text.TextContent? Content { get; internal init; }

    /// <summary>Scrollable overflow rectangle relative to the border box (css-overflow-3).</summary>
    public LayoutRect ScrollableOverflow { get; internal init; }

    /// <summary>Ink overflow; reserved for paint, currently the border box.</summary>
    public LayoutRect InkOverflow => new(LayoutUnit.Zero, LayoutUnit.Zero, Rect.Width, Rect.Height);

    /// <summary>Used margins.</summary>
    public BoxStrut Margin
    {
        get => _margin;
        internal init => _margin = value;
    }

    /// <summary>Border widths.</summary>
    public BoxStrut Border { get; internal init; }

    /// <summary>Used padding.</summary>
    public BoxStrut Padding { get; internal init; }

    /// <summary>Width taken by a vertical scrollbar.</summary>
    public LayoutUnit VerticalScrollbarWidth { get; internal init; }

    /// <summary>Height taken by a horizontal scrollbar.</summary>
    public LayoutUnit HorizontalScrollbarHeight { get; internal init; }

    /// <summary>Whether the box is a scroll container.</summary>
    public bool IsScrollContainer { get; internal init; }

    /// <summary>Whether the box establishes an independent formatting context.</summary>
    public bool IsFormattingContextRoot { get; internal init; }

    /// <summary><c>isolation: isolate</c>.</summary>
    public bool Isolation { get; internal init; }

    /// <summary>Layout containment.</summary>
    public bool ContainsLayout { get; internal init; }

    /// <summary>Paint containment.</summary>
    public bool ContainsPaint { get; internal init; }

    /// <summary>Always null until fragmentation is implemented.</summary>
    public BreakToken? BreakToken { get; }

    /// <summary>A stable textual form of the tree, in raw layout units, for comparisons.</summary>
    /// <returns>One line per fragment.</returns>
    public string Describe()
    {
        var text = new StringBuilder();
        Describe(text, 0);
        return text.ToString();
    }

    private void Describe(StringBuilder text, int depth)
    {
        text.Append(' ', depth * 2).Append(CultureInfo.InvariantCulture, $"{Kind} {Element?.LocalName}{(Element?.GetAttribute("id") is { } id ? "#" + id : string.Empty)} {Pseudo}")
            .Append(CultureInfo.InvariantCulture, $" {Rect.X} {Rect.Y} {Rect.Width} {Rect.Height} overflow {ScrollableOverflow.Right} {ScrollableOverflow.Bottom} margin {Margin.Top} {Margin.Right} {Margin.Bottom} {Margin.Left}")
            .Append('\n');
        foreach (Fragment child in Children)
        {
            child.Describe(text, depth + 1);
        }
    }

    internal Fragment MoveTo(LayoutUnit x, LayoutUnit y, BoxStrut margin)
    {
        var copy = (Fragment)MemberwiseClone();
        copy.SetPosition(x, y, margin);
        return copy;
    }

    // Only used on the fresh copy made by MoveTo, before it is published.
    private void SetPosition(LayoutUnit x, LayoutUnit y, BoxStrut margin)
    {
        _rect = new LayoutRect(x, y, _rect.Width, _rect.Height);
        _margin = margin;
    }
}
