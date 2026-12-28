using System.Globalization;
using Kweb.Layout.Text;
using Kweb.Style;

namespace Kweb.Layout.Boxes;

/// <summary>The properties inline layout reads.</summary>
internal sealed record TextStyle
{
    public FontDescription Font { get; init; } = new("serif", 16);

    /// <summary>null = normal; otherwise px.</summary>
    public double? LineHeight { get; init; }

    public string Collapse { get; init; } = "collapse";

    public bool Wrap { get; init; } = true;

    public string WrapStyle { get; init; } = "auto";

    public string WordBreak { get; init; } = "normal";

    public string OverflowWrap { get; init; } = "normal";

    public string LineBreakStrictness { get; init; } = "auto";

    public bool HyphensNone { get; init; }

    public double TabSize { get; init; } = 8;

    public bool TabSizeIsLength { get; init; }

    public double LetterSpacing { get; init; }

    public double WordSpacing { get; init; }

    public string Transform { get; init; } = "none";

    public string Align { get; init; } = "start";

    public string AlignLast { get; init; } = "auto";

    public CssSize Indent { get; init; } = CssSize.Zero;

    public bool IndentHanging { get; init; }

    public bool IndentEachLine { get; init; }

    public string VerticalAlign { get; init; } = "baseline";

    public bool Ellipsis { get; init; }

    public int LineClamp { get; init; }

    public bool CloneDecorationBreak { get; init; }

    public string Features { get; init; } = string.Empty;

    public static double Px(string value, double fallback = 0) =>
        value.EndsWith("px", StringComparison.Ordinal) && double.TryParse(value.AsSpan(0, value.Length - 2), NumberStyles.Float, CultureInfo.InvariantCulture, out double v)
            ? v : fallback;

    public static TextStyle From(ComputedStyle s)
    {
        string V(string name) => s.GetPropertyValue(name);
        double Number(string value, double fallback) => double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : fallback;

        double size = Px(V("font-size"), 16);
        string weight = V("font-weight");
        string stretch = V("font-width") is { Length: > 0 } w ? w : V("font-stretch");
        string lineHeight = V("line-height");
        string tab = V("tab-size");
        bool tabLength = tab.EndsWith("px", StringComparison.Ordinal);
        string[] indent = V("text-indent").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string letter = V("letter-spacing"), word = V("word-spacing");

        var features = new List<string>();
        if (V("font-kerning") == "none")
        {
            features.Add("kern=0");
        }

        string variant = V("font-variant-ligatures");
        if (variant is "none" or "no-common-ligatures")
        {
            features.Add("liga=0");
            features.Add("clig=0");
        }

        if (V("font-variant-caps") == "small-caps")
        {
            features.Add("smcp=1");
        }

        if (V("font-variant-numeric").Contains("tabular-nums", StringComparison.Ordinal))
        {
            features.Add("tnum=1");
        }

        foreach (string item in V("font-feature-settings").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string[] parts = item.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length > 0 && parts[0] != "normal")
            {
                string setting = parts.Length == 1 || parts[1] == "on" ? "1" : parts[1] == "off" ? "0" : parts[1];
                features.Add(parts[0].Trim('"', '\'') + "=" + setting);
            }
        }

        return new TextStyle
        {
            Font = new FontDescription(
                V("font-family"),
                size,
                (int)Number(weight == "bold" ? "700" : weight == "normal" ? "400" : weight, 400),
                V("font-style") != "normal",
                Number(stretch.TrimEnd('%'), 100)),
            LineHeight = lineHeight == "normal" ? null
                : lineHeight.EndsWith("px", StringComparison.Ordinal) ? Px(lineHeight)
                : lineHeight.Contains('%', StringComparison.Ordinal) ? Number(lineHeight.TrimEnd('%'), 100) / 100 * size
                : Number(lineHeight, 1.2) * size,
            Collapse = V("white-space-collapse"),
            Wrap = V("text-wrap-mode") != "nowrap",
            WrapStyle = V("text-wrap-style"),
            WordBreak = V("word-break"),
            OverflowWrap = V("overflow-wrap"),
            LineBreakStrictness = V("line-break"),
            HyphensNone = V("hyphens") == "none",
            TabSize = tabLength ? Px(tab) : Number(tab, 8),
            TabSizeIsLength = tabLength,
            LetterSpacing = Px(letter),
            WordSpacing = Px(word),
            Transform = V("text-transform"),
            Align = V("text-align"),
            AlignLast = V("text-align-last"),
            Indent = indent.Length > 0 ? CssSize.From(s.GetValue("text-indent")) is { Kind: SizeKind.Length } direct ? direct : ParseIndent(indent) : CssSize.Zero,
            IndentHanging = indent.Contains("hanging"),
            IndentEachLine = indent.Contains("each-line"),
            VerticalAlign = V("vertical-align"),
            Ellipsis = V("text-overflow") == "ellipsis",
            LineClamp = (int)Number(V("max-lines"), 0),
            CloneDecorationBreak = V("box-decoration-break") == "clone",
            Features = string.Join(',', features),
        };
    }

    private static CssSize ParseIndent(string[] parts)
    {
        foreach (string part in parts)
        {
            if (part.Contains('%', StringComparison.Ordinal) && double.TryParse(part.TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out double percent))
            {
                return new CssSize(SizeKind.Length, 0, (float)percent);
            }

            if (part.EndsWith("px", StringComparison.Ordinal))
            {
                return new CssSize(SizeKind.Length, (float)Px(part));
            }
        }

        return CssSize.Zero;
    }
}
