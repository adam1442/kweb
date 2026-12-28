using System.Collections.Immutable;
using Kweb.Dom;
using Kweb.Layout;
using Kweb.Style;

namespace Kweb.Paint;

/// <summary>
/// Turns a fragment tree into a display list in the order of CSS 2.1 Appendix E: per stacking context background, negative
/// z-index, in-flow blocks, floats, atomic inlines, positioned and z-index 0, positive z-index, then outlines.
/// </summary>
public static class DisplayListBuilder
{
    /// <summary>Builds the display list of a layout tree.</summary>
    /// <param name="tree">Layout.</param>
    /// <param name="scale">Device pixels per CSS px.</param>
    /// <returns>The list.</returns>
    public static DisplayList Build(LayoutTree tree, double scale = 1) => BuildWithHighlights(tree, scale, []);

    /// <summary>Builds the display list of a layout tree with highlighted text ranges.</summary>
    /// <param name="tree">Layout.</param>
    /// <param name="scale">Device pixels per CSS px.</param>
    /// <param name="highlights">Ranges to paint behind their glyphs.</param>
    /// <returns>The list.</returns>
    public static DisplayList BuildWithHighlights(LayoutTree tree, double scale, IReadOnlyList<TextHighlight> highlights)
    {
        ArgumentNullException.ThrowIfNull(highlights);
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(scale);
        var painter = new BoxPainter((float)scale) { Highlights = highlights };
        var canvas = new RectD(
            0,
            0,
            (float)Math.Ceiling(Math.Max(tree.Viewport.Width, tree.DocumentSize.Width.ToDouble()) * scale),
            (float)Math.Ceiling(Math.Max(tree.Viewport.Height, tree.DocumentSize.Height.ToDouble()) * scale));
        painter.Add(new FillItem(new RRectD(canvas), new Rgba(255, 255, 255)));
        if (tree.Root is { Element: { } rootElement } root && tree.Styles.GetComputedStyle(rootElement) is { } rootStyle)
        {
            // css-backgrounds-3 §2.11: the root background (or else body's) paints the whole canvas.
            Element? canvasSource = rootElement;
            ComputedStyle canvasStyle = rootStyle;
            if (!BoxPainter.HasBackground(rootStyle))
            {
                canvasSource = null;
                Element? body = rootElement.Children.FirstOrDefault(e => e.LocalName == "body");
                if (body is not null && tree.Styles.GetComputedStyle(body) is { } bodyStyle && bodyStyle.GetPropertyValue("display") != "none")
                {
                    canvasSource = body;
                    canvasStyle = bodyStyle;
                }
            }

            var walk = new Walk(tree, painter, canvasSource);
            Node rootNode = walk.Create(root, 0, 0, rootStyle);
            if (canvasSource is not null)
            {
                painter.CanvasBackground(canvasStyle, rootNode.Box, canvas);
            }

            var group = new Group(rootNode, [], isStackingContext: true);
            walk.Collect(rootNode, group, group, []);
            walk.Emit(group);
        }

        return painter.ToDisplayList();
    }

    private sealed record Clip(RRectD Shape, bool ContainsAbsolute);

    private sealed record Node(Fragment Fragment, ComputedStyle Style, double X, double Y, BoxGeometry Box);

    private sealed record Entry(Node Node, ImmutableArray<Clip> Clips);

    private sealed class Group(Node node, ImmutableArray<Clip> clips, bool isStackingContext, int z = 0)
    {
        public Node Node { get; } = node;

        public ImmutableArray<Clip> Clips { get; } = clips;

        public bool IsStackingContext { get; } = isStackingContext;

        public int Z { get; } = z;

        public List<Entry> Blocks { get; } = [];

        public List<Group> Floats { get; } = [];

        public List<Group> Inlines { get; } = [];

        public List<Group> Layers { get; } = [];
    }

    private sealed class Walk(LayoutTree tree, BoxPainter painter, Element? canvasSource)
    {
        private readonly bool _bodyOverflowPropagates = tree.Root?.Element is { } r && tree.Styles.GetComputedStyle(r) is { } s
            && s.GetPropertyValue("overflow-x") == "visible" && s.GetPropertyValue("overflow-y") == "visible";

        public Node Create(Fragment fragment, double parentX, double parentY, ComputedStyle style)
        {
            double x = parentX + fragment.Rect.X.ToDouble(), y = parentY + fragment.Rect.Y.ToDouble();
            return new Node(fragment, style, x, y, painter.Geometry(fragment, style, x, y));
        }

        /// <summary>Sorts the descendants of <paramref name="parent"/> into the painting buckets.</summary>
        public void Collect(Node parent, Group flow, Group context, ImmutableArray<Clip> clips)
        {
            ImmutableArray<Clip> inner = WithOwnClip(parent, clips);
            foreach (Fragment fragment in parent.Fragment.Children)
            {
                if (fragment.Content is not null)
                {
                    double tx = parent.X + fragment.Rect.X.ToDouble(), ty = parent.Y + fragment.Rect.Y.ToDouble();
                    flow.Inlines.Add(new Group(new Node(fragment, parent.Style, tx, ty, default), inner, false));
                    continue;
                }

                ComputedStyle? style = StyleOf(fragment);
                if (style is null)
                {
                    // Anonymous boxes have no decorations of their own; their children belong to the parent.
                    Collect(new Node(fragment, parent.Style, parent.X + fragment.Rect.X.ToDouble(), parent.Y + fragment.Rect.Y.ToDouble(), default), flow, context, inner);
                    continue;
                }

                Node node = Create(fragment, parent.X, parent.Y, style);
                string position = style.GetPropertyValue("position");
                bool positioned = position != "static";
                int? z = positioned && style.GetValue("z-index") is CssInteger integer ? (int)Math.Clamp(integer.Value, int.MinValue, int.MaxValue) : null;
                bool stacking = z is not null || position is "fixed" or "sticky" || CreatesStackingContext(style, fragment);
                ImmutableArray<Clip> own = position is "absolute" or "fixed" ? [.. inner.Where(c => c.ContainsAbsolute)] : inner;

                if (positioned || stacking)
                {
                    var layer = new Group(node, own, stacking, z ?? 0);
                    context.Layers.Add(layer);
                    Collect(node, layer, stacking ? layer : context, own);
                }
                else if (style.GetPropertyValue("float") != "none")
                {
                    var group = new Group(node, own, false);
                    flow.Floats.Add(group);
                    Collect(node, group, context, own);
                }
                else if (style.GetPropertyValue("display").StartsWith("inline", StringComparison.Ordinal))
                {
                    var group = new Group(node, own, false);
                    flow.Inlines.Add(group);
                    Collect(node, group, context, own);
                }
                else
                {
                    flow.Blocks.Add(new Entry(node, own));
                    Collect(node, flow, context, own);
                }
            }
        }

        public void Emit(Group group)
        {
            Node node = group.Node;
            if (node.Fragment.Content is { } text)
            {
                Clipped(group.Clips, () => painter.Text(text, node.X, node.Y, node.Fragment.Rect.Width.ToDouble(), node.Fragment.Rect.Height.ToDouble()));
                if (node.Fragment.Element is { } owner && text.Style?.GetPropertyValue("pointer-events") != "none")
                {
                    var area = new RectD(
                        (float)(node.X * painter.DeviceScale),
                        (float)(node.Y * painter.DeviceScale),
                        (float)(node.Fragment.Rect.Width.ToDouble() * painter.DeviceScale),
                        (float)(node.Fragment.Rect.Height.ToDouble() * painter.DeviceScale));
                    painter.Hit(new HitRegion(owner, new RRectD(area), [.. group.Clips.Select(c => c.Shape)]));
                }

                return;
            }
            float opacity = node.Style.GetValue("opacity") switch
            {
                CssNumber n => (float)Math.Clamp(n.Value, 0, 1),
                CssPercentage p => (float)Math.Clamp(p.Value / 100, 0, 1),
                _ => 1,
            };
            if (opacity < 1)
            {
                painter.Add(new OpacityItem(opacity));
            }

            var self = new Entry(node, group.Clips);
            Decorate(self);
            List<Group> layers = [.. group.Layers.OrderBy(l => l.Z)];
            foreach (Group layer in layers.Where(l => l.Z < 0))
            {
                Emit(layer);
            }

            foreach (Entry entry in group.Blocks)
            {
                Decorate(entry);
            }

            foreach (Group child in group.Floats.Concat(group.Inlines))
            {
                Emit(child);
            }

            foreach (Group layer in layers.Where(l => l.Z >= 0))
            {
                Emit(layer);
            }

            foreach (Entry entry in group.Blocks.Prepend(self))
            {
                if (IsVisible(entry.Node.Style) && entry.Node.Style.GetPropertyValue("outline-style") != "none")
                {
                    Clipped(entry.Clips, () => painter.Outline(entry.Node.Style, entry.Node.Box));
                }
            }

            if (opacity < 1)
            {
                painter.Add(new RestoreItem());
            }
        }

        private static bool IsVisible(ComputedStyle style) => style.GetPropertyValue("visibility") == "visible";

        private static bool CreatesStackingContext(ComputedStyle style, Fragment fragment) =>
            fragment.Isolation || fragment.ContainsPaint || fragment.ContainsLayout
            || style.GetValue("opacity") is CssNumber { Value: < 1 } or CssPercentage { Value: < 100 }
            || style.GetPropertyValue("transform") != "none"
            || style.GetPropertyValue("filter") != "none"
            || style.GetPropertyValue("mix-blend-mode") != "normal";

        private ComputedStyle? StyleOf(Fragment fragment)
        {
            if (fragment.PaintStyle is { } own)
            {
                return own;
            }

            if (fragment.Element is not { } element || fragment.Kind is BoxKind.Text)
            {
                return null;
            }

            return fragment.Pseudo is { } pseudo ? tree.Styles.GetPseudoStyle(element, pseudo) : tree.Styles.GetComputedStyle(element);
        }

        private void Decorate(Entry entry)
        {
            Node node = entry.Node;
            if (!IsVisible(node.Style))
            {
                return;
            }

            bool propagated = node.Fragment.Pseudo is null && node.Fragment.Element is { } e && (e == canvasSource || e == tree.Root?.Element);
            Clipped(entry.Clips, () => painter.Box(node.Style, node.Box, !propagated));
            if (node.Fragment.Element is { } element && node.Style.GetPropertyValue("pointer-events") != "none")
            {
                painter.Hit(new HitRegion(element, node.Box.Border, [.. entry.Clips.Select(c => c.Shape)]));
            }
        }

        private void Clipped(ImmutableArray<Clip> clips, Action paint)
        {
            if (clips.IsEmpty)
            {
                paint();
                return;
            }

            painter.Add(new SaveItem());
            foreach (Clip clip in clips)
            {
                painter.Add(new ClipItem(clip.Shape));
            }

            paint();
            painter.Add(new RestoreItem());
        }

        // css-overflow-3: descendants are clipped to the padding box, following the inner border radius.
        private ImmutableArray<Clip> WithOwnClip(Node node, ImmutableArray<Clip> clips)
        {
            Element? element = node.Fragment.Element;
            if (element is null || element == tree.Root?.Element || (_bodyOverflowPropagates && element.LocalName == "body" && element.ParentElement == tree.Root?.Element))
            {
                return clips;
            }

            bool paint = node.Fragment.ContainsPaint;
            bool x = paint || node.Style.GetPropertyValue("overflow-x") != "visible";
            bool y = paint || node.Style.GetPropertyValue("overflow-y") != "visible";
            if (!x && !y)
            {
                return clips;
            }

            RRectD shape = node.Box.Padding;
            if (!x || !y)
            {
                const float Far = 1 << 24;
                RectD r = shape.Rect;
                shape = new RRectD(x ? new RectD(r.X, -Far, r.Width, 2 * Far) : new RectD(-Far, r.Y, 2 * Far, r.Height));
            }

            bool containsAbsolute = node.Style.GetPropertyValue("position") != "static" || node.Style.GetPropertyValue("transform") != "none" || paint;
            return clips.Add(new Clip(shape, containsAbsolute));
        }
    }
}
