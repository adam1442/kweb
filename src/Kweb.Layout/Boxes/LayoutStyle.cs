using System.Globalization;
using Kweb.Style;

namespace Kweb.Layout.Boxes;

internal enum FloatSide
{
    None,
    Left,
    Right,
}

[Flags]
internal enum ClearSides
{
    None = 0,
    Left = 1,
    Right = 2,
}

internal enum OverflowMode
{
    Visible,
    Clip,
    Hidden,
    Scroll,
    Auto,
}

/// <summary>The properties block layout reads, extracted once per box from the computed style.</summary>
internal sealed record LayoutStyle
{
    public string Display { get; init; } = "block";

    public string Position { get; init; } = "static";

    public FloatSide Float { get; init; }

    public ClearSides Clear { get; init; }

    public CssSize Width { get; init; } = CssSize.Auto;

    public CssSize Height { get; init; } = CssSize.Auto;

    public CssSize MinWidth { get; init; } = CssSize.Auto;

    public CssSize MinHeight { get; init; } = CssSize.Auto;

    public CssSize MaxWidth { get; init; } = new(SizeKind.None);

    public CssSize MaxHeight { get; init; } = new(SizeKind.None);

    public CssSize MarginTop { get; init; } = CssSize.Zero;

    public CssSize MarginRight { get; init; } = CssSize.Zero;

    public CssSize MarginBottom { get; init; } = CssSize.Zero;

    public CssSize MarginLeft { get; init; } = CssSize.Zero;

    public CssSize PaddingTop { get; init; } = CssSize.Zero;

    public CssSize PaddingRight { get; init; } = CssSize.Zero;

    public CssSize PaddingBottom { get; init; } = CssSize.Zero;

    public CssSize PaddingLeft { get; init; } = CssSize.Zero;

    public BoxStrut Border { get; init; }

    public bool BorderBox { get; init; }

    public OverflowMode OverflowX { get; init; }

    public OverflowMode OverflowY { get; init; }

    /// <summary>Space a scrollbar of this box takes; 0 for overlay or hidden scrollbars.</summary>
    public LayoutUnit ScrollbarWidth { get; init; }

    /// <summary>Preferred aspect ratio (width / height).</summary>
    public double? AspectRatio { get; init; }

    /// <summary>True for <c>aspect-ratio: auto w/h</c>: the natural ratio wins and the ratio applies to the content box.</summary>
    public bool AspectRatioAuto { get; init; }

    public bool Rtl { get; init; }

    public bool SizeContainment { get; init; }

    public bool LayoutContainment { get; init; }

    public bool PaintContainment { get; init; }

    public bool Isolation { get; init; }

    public bool PreservesWhiteSpace { get; init; }

    public bool PreservesNewlines { get; init; }

    public bool ListMarkerInside { get; init; }

    public TextStyle TextStyle { get; init; } = new();

    public Kweb.Style.ComputedStyle? Computed { get; init; }

    public bool IsOutOfFlow => Position is "absolute" or "fixed";

    /// <summary>Whether the box is a flex container (<c>display: flex | inline-flex</c>).</summary>
    /// <summary>Whether the box is an in-flow child of a flex container; it establishes an independent formatting context (css-flexbox-1 4).</summary>
    public bool IsFlexItem { get; init; }

    public bool IsFlexContainer => Display is "flex" or "inline-flex";

    /// <summary>Whether the box is a grid container (<c>display: grid | inline-grid</c>).</summary>
    public bool IsGridContainer => Display is "grid" or "inline-grid";

    /// <summary>Whether the box is an in-flow child of a grid container; it establishes an independent formatting context (css-grid-1 6).</summary>
    public bool IsGridItem { get; init; }

    public string FlexDirection { get; init; } = "row";

    public string FlexWrap { get; init; } = "nowrap";

    public int Order { get; init; }

    public double FlexGrow { get; init; }

    public double FlexShrink { get; init; } = 1;

    public CssSize FlexBasis { get; init; } = CssSize.Auto;

    /// <summary><c>flex-basis: content</c>.</summary>
    public bool FlexBasisContent { get; init; }

    public string JustifyContent { get; init; } = "normal";

    public string AlignItems { get; init; } = "normal";

    public string AlignSelf { get; init; } = "auto";

    public string AlignContent { get; init; } = "normal";

    public CssSize RowGap { get; init; } = CssSize.Zero;

    public CssSize ColumnGap { get; init; } = CssSize.Zero;

    /// <summary><c>visibility: collapse</c>.</summary>
    public bool VisibilityCollapse { get; init; }

    public bool IsScrollContainer => OverflowX is OverflowMode.Hidden or OverflowMode.Scroll or OverflowMode.Auto
        || OverflowY is OverflowMode.Hidden or OverflowMode.Scroll or OverflowMode.Auto;

    /// <summary>The inherited part of this style, for anonymous boxes (CSS 2.1 9.2.1.1).</summary>
    public LayoutStyle Anonymous() => new()
    {
        Rtl = Rtl,
        TextStyle = TextStyle with { VerticalAlign = "baseline", CloneDecorationBreak = false },
        Computed = Computed,
        PreservesWhiteSpace = PreservesWhiteSpace,
        PreservesNewlines = PreservesNewlines,
    };

    public static LayoutStyle From(ComputedStyle s, int scrollbarWidth)
    {
        string Text(string name) => s.GetPropertyValue(name);
        CssSize Size(string name) => CssSize.From(s.GetValue(name));
        LayoutUnit Border(string side) => Text($"border-{side}-style") is "none" or "hidden"
            ? LayoutUnit.Zero
            : LayoutUnit.FromDouble((s.GetValue($"border-{side}-width") as CssLength)?.Value ?? 0);

        string display = Text("display");
        string position = Text("position");
        string floatText = Text("float");
        bool rtl = Text("direction") == "rtl";
        OverflowMode x = Overflow(Text("overflow-x")), y = Overflow(Text("overflow-y"));

        // css-overflow-3: visible/clip compute to auto/hidden when the other axis is scrollable.
        if (x is not (OverflowMode.Visible or OverflowMode.Clip) || y is not (OverflowMode.Visible or OverflowMode.Clip))
        {
            x = x == OverflowMode.Visible ? OverflowMode.Auto : x == OverflowMode.Clip ? OverflowMode.Hidden : x;
            y = y == OverflowMode.Visible ? OverflowMode.Auto : y == OverflowMode.Clip ? OverflowMode.Hidden : y;
        }

        (double? ratio, bool ratioAuto) = Ratio(Text("aspect-ratio"));
        string contain = Text("contain");
        bool Contains(string word) => contain.Split(' ').Contains(word);
        string whiteSpace = Text("white-space-collapse");
        string clear = Text("clear");
        return new LayoutStyle
        {
            Display = display,
            TextStyle = TextStyle.From(s),
            Computed = s,
            Position = position,
            Float = floatText switch
            {
                "left" => FloatSide.Left,
                "right" => FloatSide.Right,
                "inline-start" => rtl ? FloatSide.Right : FloatSide.Left,
                "inline-end" => rtl ? FloatSide.Left : FloatSide.Right,
                _ => FloatSide.None,
            },
            Clear = clear switch
            {
                "left" => ClearSides.Left,
                "right" => ClearSides.Right,
                "both" => ClearSides.Left | ClearSides.Right,
                "inline-start" => rtl ? ClearSides.Right : ClearSides.Left,
                "inline-end" => rtl ? ClearSides.Left : ClearSides.Right,
                _ => ClearSides.None,
            },
            Width = Size("width"),
            Height = Size("height"),
            MinWidth = Size("min-width"),
            MinHeight = Size("min-height"),
            MaxWidth = Size("max-width"),
            MaxHeight = Size("max-height"),
            MarginTop = Size("margin-top"),
            MarginRight = Size("margin-right"),
            MarginBottom = Size("margin-bottom"),
            MarginLeft = Size("margin-left"),
            PaddingTop = Size("padding-top"),
            PaddingRight = Size("padding-right"),
            PaddingBottom = Size("padding-bottom"),
            PaddingLeft = Size("padding-left"),
            Border = new BoxStrut(Border("top"), Border("right"), Border("bottom"), Border("left")),
            BorderBox = Text("box-sizing") == "border-box",
            OverflowX = x,
            OverflowY = y,
            ScrollbarWidth = Text("scrollbar-width") == "none" ? LayoutUnit.Zero : LayoutUnit.FromInt(scrollbarWidth),
            AspectRatio = ratio,
            AspectRatioAuto = ratioAuto,
            Rtl = rtl,
            SizeContainment = Contains("size") || contain == "strict",
            LayoutContainment = Contains("layout") || contain is "strict" or "content",
            PaintContainment = Contains("paint") || contain is "strict" or "content",
            Isolation = Text("isolation") == "isolate",
            PreservesWhiteSpace = whiteSpace is "preserve" or "preserve-spaces" or "break-spaces" || Text("white-space") is "pre" or "pre-wrap" or "break-spaces",
            PreservesNewlines = whiteSpace == "preserve-breaks" || Text("white-space") == "pre-line",
            ListMarkerInside = Text("list-style-position") == "inside",
            FlexDirection = Text("flex-direction"),
            FlexWrap = Text("flex-wrap") is { Length: > 0 } wrap ? wrap : "nowrap",
            Order = int.TryParse(Text("order"), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int order) ? order : 0,
            FlexGrow = double.TryParse(Text("flex-grow"), NumberStyles.Float, CultureInfo.InvariantCulture, out double grow) ? grow : 0,
            FlexShrink = double.TryParse(Text("flex-shrink"), NumberStyles.Float, CultureInfo.InvariantCulture, out double shrink) ? shrink : 1,
            FlexBasisContent = Text("flex-basis") == "content",
            FlexBasis = Text("flex-basis") == "content" ? CssSize.Auto : Size("flex-basis"),
            JustifyContent = Text("justify-content"),
            AlignItems = Text("align-items"),
            AlignSelf = Text("align-self"),
            AlignContent = Text("align-content"),
            RowGap = Text("row-gap") == "normal" ? CssSize.Zero : Size("row-gap"),
            ColumnGap = Text("column-gap") == "normal" ? CssSize.Zero : Size("column-gap"),
            VisibilityCollapse = Text("visibility") == "collapse",
        };
    }

    private static OverflowMode Overflow(string value) => value switch
    {
        "hidden" => OverflowMode.Hidden,
        "clip" => OverflowMode.Clip,
        "scroll" => OverflowMode.Scroll,
        "auto" or "overlay" => OverflowMode.Auto,
        _ => OverflowMode.Visible,
    };

    private static (double? Ratio, bool Auto) Ratio(string text)
    {
        bool auto = text.Contains("auto", StringComparison.Ordinal);
        string[] parts = text.Replace("auto", string.Empty, StringComparison.Ordinal).Split('/', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 || !double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double w))
        {
            return (null, auto);
        }

        double h = 1;
        if (parts.Length > 1 && !double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out h))
        {
            return (null, auto);
        }

        return (w > 0 && h > 0 ? w / h : null, auto);
    }
}
