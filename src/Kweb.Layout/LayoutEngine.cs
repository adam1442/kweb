using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Kweb.Dom;
using Kweb.Layout.Block;
using Kweb.Layout.Boxes;
using Kweb.Style;
using Kweb.Style.Media;

namespace Kweb.Layout;

/// <summary>Configuration of a <see cref="LayoutEngine"/>.</summary>
public sealed record LayoutOptions
{
    /// <summary>Thickness of classic scrollbars in px; 0 models overlay scrollbars.</summary>
    public int ScrollbarWidth { get; init; } = LayoutEngine.DefaultScrollbarWidth;

    /// <summary>Natural sizes of replaced elements.</summary>
    public IReplacedSizeProvider? ReplacedSizes { get; init; }
}

/// <summary>The initial containing block size in CSS px.</summary>
/// <param name="Width">Width.</param>
/// <param name="Height">Height.</param>
public readonly record struct Viewport(int Width, int Height);

/// <summary>The result of laying out a document.</summary>
public sealed class LayoutTree
{
    internal LayoutTree(StyleEngine styles, Viewport viewport)
    {
        Styles = styles;
        Viewport = viewport;
    }

    /// <summary>The style engine the tree was built with.</summary>
    public StyleEngine Styles { get; }

    /// <summary>The viewport.</summary>
    public Viewport Viewport { get; }

    /// <summary>The root box, or null when the document generates none.</summary>
    public LayoutBox? RootBox { get; internal init; }

    /// <summary>The root fragment, positioned in the initial containing block.</summary>
    public Fragment? Root { get; internal init; }

    /// <summary>Scrollable size of the viewport.</summary>
    public LayoutSize DocumentSize { get; internal init; }

    /// <summary>Viewport size left after its scrollbars.</summary>
    public LayoutSize ClientSize { get; internal init; }

    /// <summary>Features met in the document that layout does not implement yet.</summary>
    public ImmutableArray<string> Diagnostics { get; internal init; } = [];
}

/// <summary>Turns a styled document into a fragment tree.</summary>
public sealed class LayoutEngine(LayoutOptions? options = null)
{
    /// <summary>Default classic scrollbar thickness.</summary>
    public const int DefaultScrollbarWidth = 15;

    private readonly LayoutOptions _options = options ?? new LayoutOptions();
    private readonly ConditionalWeakTable<Document, StyleEngine> _engines = [];

    /// <summary>Lays out a document for a viewport.</summary>
    /// <param name="document">The document.</param>
    /// <param name="viewport">The viewport.</param>
    /// <param name="styles">A style engine for the document; one is created and reused when omitted.</param>
    /// <returns>The tree.</returns>
    public LayoutTree Layout(Document document, Viewport viewport, StyleEngine? styles = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        var media = new MediaEnvironment { Width = viewport.Width, Height = viewport.Height };
        if (styles is null)
        {
            if (!_engines.TryGetValue(document, out styles))
            {
                styles = new StyleEngine(document, new StyleEngineOptions { Media = media });
                _engines.Add(document, styles);
            }
            else
            {
                styles.SetMediaEnvironment(media);
            }
        }

        var diagnostics = new List<string>();
        LayoutBox? root = new BoxTreeBuilder(styles, _options.ReplacedSizes, diagnostics).Build(document);
        var full = new LayoutSize(LayoutUnit.FromInt(viewport.Width), LayoutUnit.FromInt(viewport.Height));
        if (root is null)
        {
            return new LayoutTree(styles, viewport) { DocumentSize = full, ClientSize = full };
        }

        // css-overflow-3: the overflow of the root element, or else of body, applies to the viewport.
        LayoutBox source = root;
        if (root.Style is { OverflowX: OverflowMode.Visible, OverflowY: OverflowMode.Visible }
            && root.Children.FirstOrDefault(c => c.Element?.LocalName == "body" && c.Pseudo is null) is { } body)
        {
            source = body;
        }

        OverflowMode x = source.Style.OverflowX, y = source.Style.OverflowY;
        source.Style = source.Style with { OverflowX = OverflowMode.Visible, OverflowY = OverflowMode.Visible };

        var bar = LayoutUnit.FromInt(_options.ScrollbarWidth);
        var block = new BlockLayout(bar, diagnostics);
        bool vertical = y == OverflowMode.Scroll, horizontal = x == OverflowMode.Scroll;
        while (true)
        {
            var client = new LayoutSize(full.Width - (vertical ? bar : LayoutUnit.Zero), full.Height - (horizontal ? bar : LayoutUnit.Zero));
            var space = new ConstraintSpace(client.Width, client.Height);
            BoxStrut margins = Sizing.Margins(root, client.Width);
            BoxStrut bp = root.Style.Border + Sizing.Padding(root, client.Width);
            LayoutUnit width = Sizing.Width(root, space, client.Width - margins.Horizontal, bp, stretch: true);
            LayoutUnit left = margins.Left;
            LayoutUnit free = client.Width - width - margins.Horizontal;
            if (root.Style.MarginLeft.IsAuto && free > LayoutUnit.Zero)
            {
                left = root.Style.MarginRight.IsAuto ? free / 2 : free;
            }

            Fragment fragment = block.Independent(root, space, width).Fragment.MoveTo(left, margins.Top, margins with { Left = left });
            LayoutRect overflow = fragment.ScrollableOverflow.Translate(fragment.Rect.X, fragment.Rect.Y);
            LayoutUnit right = LayoutUnit.Max(fragment.Rect.Right, overflow.Right);
            LayoutUnit bottom = LayoutUnit.Max(fragment.Rect.Bottom + margins.Bottom, overflow.Bottom);

            bool needVertical = !vertical && y is OverflowMode.Visible or OverflowMode.Auto && bar > LayoutUnit.Zero && bottom > client.Height;
            bool needHorizontal = !horizontal && x is OverflowMode.Visible or OverflowMode.Auto && bar > LayoutUnit.Zero && right > client.Width;
            if (!needVertical && !needHorizontal)
            {
                return new LayoutTree(styles, viewport)
                {
                    RootBox = root,
                    Root = fragment,
                    ClientSize = client,
                    DocumentSize = new LayoutSize(LayoutUnit.Max(right, client.Width), LayoutUnit.Max(bottom, client.Height)),
                    Diagnostics = [.. diagnostics],
                };
            }

            vertical |= needVertical;
            horizontal |= needHorizontal;
        }
    }
}
