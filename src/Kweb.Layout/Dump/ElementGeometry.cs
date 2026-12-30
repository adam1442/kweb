using System.Globalization;
using Kweb.Dom;
using Kweb.Style;

namespace Kweb.Layout.Dump;

/// <summary>Integer box metrics as CSSOM View reports them.</summary>
/// <param name="Width">Width.</param>
/// <param name="Height">Height.</param>
/// <param name="Left">Left.</param>
/// <param name="Top">Top.</param>
public readonly record struct BoxMetrics(int Width, int Height, int Left, int Top);

/// <summary>The element to fragment map and the CSSOM View geometry of elements.</summary>
public sealed class ElementGeometry
{
    private sealed record Placed(Fragment Fragment, LayoutUnit X, LayoutUnit Y);

    private readonly Dictionary<Element, List<Placed>> _map = new(ReferenceEqualityComparer.Instance);
    private readonly LayoutTree _tree;

    /// <summary>Indexes a layout tree.</summary>
    /// <param name="tree">The tree.</param>
    public ElementGeometry(LayoutTree tree)
    {
        ArgumentNullException.ThrowIfNull(tree);
        _tree = tree;
        if (tree.Root is not null)
        {
            Index(tree.Root, LayoutUnit.Zero, LayoutUnit.Zero);
        }
    }

    private readonly Dictionary<Kweb.Dom.Text, List<(Fragment Fragment, LayoutUnit X, LayoutUnit Y)>> _text = [];

    /// <summary>The fragments of a DOM text node in viewport coordinates, in line order.</summary>
    /// <param name="node">The text node.</param>
    /// <returns>The fragments.</returns>
    public IReadOnlyList<(Fragment Fragment, LayoutUnit X, LayoutUnit Y)> TextFragments(Kweb.Dom.Text node) =>
        _text.TryGetValue(node, out var runs) ? runs : [];

    private void Index(Fragment fragment, LayoutUnit x, LayoutUnit y)
    {
        x += fragment.Rect.X;
        y += fragment.Rect.Y;
        if (fragment.Element is { } element && fragment.Pseudo is null && fragment.Kind != BoxKind.Text)
        {
            if (!_map.TryGetValue(element, out List<Placed>? list))
            {
                _map[element] = list = [];
            }

            list.Add(new Placed(fragment, x, y));
        }

        if (fragment.Content?.Source is { } source)
        {
            if (!_text.TryGetValue(source, out var runs))
            {
                _text[source] = runs = [];
            }

            runs.Add((fragment, x, y));
        }

        foreach (Fragment child in fragment.Children)
        {
            Index(child, x, y);
        }
    }

    /// <summary>The rectangles covering a range of a DOM text node in viewport coordinates, one per fragment (selection, hit testing).</summary>
    /// <param name="node">The text node.</param>
    /// <param name="start">First UTF-16 offset.</param>
    /// <param name="end">End offset, exclusive.</param>
    /// <returns>The rectangles; empty when nothing in the range is rendered.</returns>
    public IReadOnlyList<LayoutRect> RectsForRange(Kweb.Dom.Text node, int start, int end)
    {
        var rects = new List<LayoutRect>();
        foreach ((Fragment fragment, LayoutUnit x, LayoutUnit y) in TextFragments(node))
        {
            double left = double.MaxValue, right = double.MinValue;
            foreach (Text.PlacedCharacter c in fragment.Content!.Characters.Where(c => c.SourceOffset >= start && c.SourceOffset < end))
            {
                left = Math.Min(left, c.X);
                right = Math.Max(right, c.X + c.Width);
            }

            if (left <= right)
            {
                rects.Add(new LayoutRect(x + LayoutUnit.FromDouble(left), y, LayoutUnit.FromDouble(right - left), fragment.Rect.Height));
            }
        }

        return rects;
    }

    /// <summary>The first fragment of an element.</summary>
    /// <param name="element">The element.</param>
    /// <returns>The fragment, or null when it has no box.</returns>
    public Fragment? Fragment(Element element) => _map.TryGetValue(element, out List<Placed>? list) ? list[0].Fragment : null;

    /// <summary><c>getClientRects()</c>: the border box of each fragment in viewport coordinates.</summary>
    /// <param name="element">The element.</param>
    /// <returns>The rectangles.</returns>
    public IReadOnlyList<LayoutRect> ClientRects(Element element) => _map.TryGetValue(element, out List<Placed>? list)
        ? [.. list.SelectMany(Rects)]
        : [];

    // A ::first-letter box inside a culled inline has no rectangle of its own; it widens the next one (measured in Blink).
    private static IEnumerable<LayoutRect> CulledRects(Placed p)
    {
        LayoutUnit? letterLeft = null;
        foreach (Fragment child in p.Fragment.Children)
        {
            if (child.Pseudo == PseudoElementKind.FirstLetter)
            {
                letterLeft = p.X + child.Rect.X;
                continue;
            }

            foreach (LayoutRect rect in Rects(new Placed(child, p.X + child.Rect.X, p.Y + child.Rect.Y)))
            {
                yield return letterLeft is { } left ? new LayoutRect(left, rect.Y, rect.X + rect.Width - left, rect.Height) : rect;
                letterLeft = null;
            }
        }
    }

    private static IEnumerable<LayoutRect> Rects(Placed p) => p.Fragment.IsCulled && p.Fragment.Children.Length > 0
        ? CulledRects(p)
        : p.Fragment.Truncation is { } cut
        // Blink reports the hidden original, the truncated part and the ellipsis.
        ? [
            new LayoutRect(p.X, p.Y, p.Fragment.Rect.Width, p.Fragment.Rect.Height),
            new LayoutRect(p.X, p.Y, cut.Kept, p.Fragment.Rect.Height),
            new LayoutRect(p.X + cut.Kept, p.Y, cut.Ellipsis, p.Fragment.Rect.Height),
          ]
        : [new LayoutRect(p.X, p.Y, p.Fragment.Rect.Width, p.Fragment.Rect.Height)];

    /// <summary><c>getBoundingClientRect()</c>.</summary>
    /// <param name="element">The element.</param>
    /// <returns>The union of the client rectangles, or zero.</returns>
    public LayoutRect BoundingRect(Element element)
    {
        IReadOnlyList<LayoutRect> rects = ClientRects(element);
        LayoutRect[] visible = [.. rects.Where(r => r.Width > LayoutUnit.Zero && r.Height > LayoutUnit.Zero)];
        return visible.Length > 0 ? visible.Aggregate((a, b) => a.Union(b)) : rects.Count > 0 ? rects[0] : default;
    }

    private Element? OffsetParent(Element element)
    {
        Element? body = element.NodeDocument.Body;
        if (element == body || element == element.NodeDocument.DocumentElement)
        {
            return null;
        }

        for (Element? p = element.ParentNode as Element; p is not null; p = p.ParentNode as Element)
        {
            ComputedStyle? style = _tree.Styles.GetComputedStyle(p);
            if (p == body || style?.GetPropertyValue("position") != "static" || p.LocalName is "table" or "td" or "th")
            {
                return p;
            }
        }

        return null;
    }

    /// <summary><c>offsetWidth/Height/Left/Top</c> (pixel snapped).</summary>
    /// <param name="element">The element.</param>
    /// <returns>The metrics; zero without a box.</returns>
    public BoxMetrics Offset(Element element)
    {
        ArgumentNullException.ThrowIfNull(element);
        if (!_map.TryGetValue(element, out List<Placed>? list))
        {
            return default;
        }

        Placed p = list[0];
        if (p.Fragment.Kind == BoxKind.LineBreak)
        {
            return default;
        }

        LayoutRect bounds = BoundingRect(element);
        LayoutUnit left = p.X, top = p.Y;
        Element? parent = OffsetParent(element);
        if (element == element.NodeDocument.Body)
        {
            left = top = LayoutUnit.Zero;
        }
        else if (parent is not null && _map.TryGetValue(parent, out List<Placed>? parents)
            && !(parent == element.NodeDocument.Body && _tree.Styles.GetComputedStyle(parent)?.GetPropertyValue("position") == "static"))
        {
            // CSSOM View: relative to the padding edge of the offset parent, except for a static body.
            left -= parents[0].X + parents[0].Fragment.Border.Left;
            top -= parents[0].Y + parents[0].Fragment.Border.Top;
        }

        return new BoxMetrics(bounds.Width.Round(), bounds.Height.Round(), left.Round(), top.Round());
    }

    /// <summary><c>clientWidth/Height/Left/Top</c>.</summary>
    /// <param name="element">The element.</param>
    /// <returns>The metrics; zero for inline boxes and elements without a box.</returns>
    public BoxMetrics Client(Element element)
    {
        ArgumentNullException.ThrowIfNull(element);
        if (element == element.NodeDocument.DocumentElement)
        {
            return new BoxMetrics(_tree.ClientSize.Width.Round(), _tree.ClientSize.Height.Round(), 0, 0);
        }

        if (!_map.TryGetValue(element, out List<Placed>? list) || list[0].Fragment.Kind is BoxKind.Inline or BoxKind.LineBreak)
        {
            return default;
        }

        Placed p = list[0];
        Fragment f = p.Fragment;
        LayoutUnit width = (f.Rect.Width - f.Border.Horizontal - f.VerticalScrollbarWidth).ClampNegativeToZero();
        LayoutUnit height = (f.Rect.Height - f.Border.Vertical - f.HorizontalScrollbarHeight).ClampNegativeToZero();
        return new BoxMetrics(width.Round(), height.Round(), f.Border.Left.Round(), f.Border.Top.Round());
    }

    /// <summary>The scrolling area of an element (<c>scrollWidth/Height</c>) before rounding.</summary>
    /// <param name="element">The element.</param>
    /// <returns>The size; zero for inline boxes and elements without a box.</returns>
    public LayoutSize ScrollSizeRaw(Element element)
    {
        ArgumentNullException.ThrowIfNull(element);
        if (element == element.NodeDocument.DocumentElement)
        {
            return _tree.DocumentSize;
        }

        if (Fragment(element) is not { } f || f.Kind is BoxKind.Inline or BoxKind.LineBreak)
        {
            return default;
        }

        LayoutUnit width = (f.Rect.Width - f.Border.Horizontal - f.VerticalScrollbarWidth).ClampNegativeToZero();
        LayoutUnit height = (f.Rect.Height - f.Border.Vertical - f.HorizontalScrollbarHeight).ClampNegativeToZero();
        return new LayoutSize(
            LayoutUnit.Max(width, f.ScrollableOverflow.Right - LayoutUnit.Min(f.Border.Left, f.ScrollableOverflow.X)),
            LayoutUnit.Max(height, f.ScrollableOverflow.Bottom - f.Border.Top));
    }

    /// <summary>CSSOM resolved values: used lengths for sizes, margins and paddings of elements with a box.</summary>
    /// <param name="element">The element.</param>
    /// <param name="name">Property name.</param>
    /// <returns>The value as <c>getComputedStyle</c> reports it.</returns>
    public string ResolvedValue(Element element, string name)
    {
        ArgumentNullException.ThrowIfNull(element);
        if (Fragment(element) is { } f && f.Kind != BoxKind.Inline)
        {
            bool borderBox = _tree.Styles.GetComputedStyle(element)?.GetPropertyValue("box-sizing") == "border-box";
            LayoutUnit? used = name switch
            {
                "width" => borderBox ? f.Rect.Width : f.Rect.Width - f.Border.Horizontal - f.Padding.Horizontal - f.VerticalScrollbarWidth,
                "height" => borderBox ? f.Rect.Height : f.Rect.Height - f.Border.Vertical - f.Padding.Vertical - f.HorizontalScrollbarHeight,
                "margin-top" => f.Margin.Top,
                "margin-right" => f.Margin.Right,
                "margin-bottom" => f.Margin.Bottom,
                "margin-left" => f.Margin.Left,
                "padding-top" => f.Padding.Top,
                "padding-right" => f.Padding.Right,
                "padding-bottom" => f.Padding.Bottom,
                "padding-left" => f.Padding.Left,
                _ => null,
            };
            // Specified lengths of margins and paddings are reported unsnapped (21.44px, not the 1/64 layout value).
            if ((name.StartsWith("margin", StringComparison.Ordinal) || name.StartsWith("padding", StringComparison.Ordinal))
                && _tree.Styles.GetResolvedValue(element, name) is { } computed && computed.EndsWith("px", StringComparison.Ordinal)
                && used is { } snapped && Math.Abs(Boxes.TextStyle.Px(computed, double.MaxValue) - snapped.ToDouble()) < 1.0 / 32)
            {
                return computed;
            }

            if (used is { } u)
            {
                return u.ToDouble().ToString("G6", CultureInfo.InvariantCulture) + "px";
            }
        }

        return _tree.Styles.GetResolvedValue(element, name);
    }
}
