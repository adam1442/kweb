using System.Collections.Frozen;

namespace Kweb.Style;

/// <summary>The computed values of one element. Immutable and interned: equal styles are the same object within an engine.</summary>
public sealed class ComputedStyle
{
    internal ComputedStyle(CssValue[] inherited, CssValue[] reset, FrozenDictionary<string, CssValue> custom, double rootFontSize)
    {
        InheritedValues = inherited;
        ResetValues = reset;
        Custom = custom;
        RootFontSize = rootFontSize;
    }

    internal CssValue[] InheritedValues { get; }

    internal CssValue[] ResetValues { get; }

    internal FrozenDictionary<string, CssValue> Custom { get; }

    internal double RootFontSize { get; }

    // True once an absolute length set the size somewhere up the chain.
    internal bool AbsoluteFontSize { get; init; }

    /// <summary>Computed font size in px.</summary>
    public double FontSize => (GetValue("font-size") as CssLength)?.Value ?? 16;

    /// <summary>The computed value of <c>color</c>.</summary>
    public CssColor Color => (GetValue("color") as CssColorValue)?.Color ?? CssColor.FromRgb(0, 0, 0);

    /// <summary>Names of the custom properties in effect.</summary>
    public IEnumerable<string> CustomPropertyNames => Custom.Keys;

    /// <summary>The computed value of a longhand or custom property, or null. Logical names map to physical ones.</summary>
    /// <param name="name">Property name.</param>
    /// <returns>The value.</returns>
    public CssValue? GetValue(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (name.StartsWith("--", StringComparison.Ordinal))
        {
            return Custom.GetValueOrDefault(name);
        }

        PropertyDefinition? p = PropertyRegistry.Find(Logical.ToPhysical(name, Keyword("writing-mode"), Keyword("direction")));
        return p is { Slot: >= 0 } ? (p.Inherited ? InheritedValues : ResetValues)[p.Slot] : null;
    }

    private string Keyword(string name)
    {
        PropertyDefinition p = PropertyRegistry.Find(name)!;
        return InheritedValues[p.Slot].Text;
    }

    /// <summary>Serialization of the computed value, including shorthands; "" when unknown.</summary>
    /// <param name="name">Property name.</param>
    /// <returns>The text.</returns>
    public string GetPropertyValue(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (!name.StartsWith("--", StringComparison.Ordinal) && PropertyRegistry.Find(name) is { IsShorthand: true })
        {
            return Shorthands.Serialize(name, n => GetValue(n)?.Text);
        }

        return GetValue(name)?.Text ?? string.Empty;
    }
}

/// <summary>css-logical-1 mapping of logical names to physical ones.</summary>
internal static class Logical
{
    private static readonly string[] Physical = ["top", "right", "bottom", "left"];

    public static bool IsLogical(string name) => name.Contains("-block", StringComparison.Ordinal) || name.Contains("-inline", StringComparison.Ordinal)
        || name.StartsWith("block-", StringComparison.Ordinal) || name.StartsWith("inline-", StringComparison.Ordinal)
        || name.Contains("-start-", StringComparison.Ordinal) || name.Contains("-end-", StringComparison.Ordinal);

    public static string ToPhysical(string name, string writingMode, string direction)
    {
        if (!IsLogical(name))
        {
            return name;
        }

        bool rtl = direction == "rtl";
        bool vertical = writingMode != "horizontal-tb";

        // Indices into Physical for block-start, block-end, inline-start, inline-end.
        int blockStart = writingMode switch { "horizontal-tb" => 0, "vertical-lr" or "sideways-lr" => 3, _ => 1 };
        int inlineStart = !vertical ? (rtl ? 1 : 3) : (writingMode == "sideways-lr") != rtl ? 2 : 0;
        int Side(string s) => s switch { "block-start" => blockStart, "block-end" => (blockStart + 2) % 4, "inline-start" => inlineStart, _ => (inlineStart + 2) % 4 };

        switch (name)
        {
            case "inline-size" or "min-inline-size" or "max-inline-size":
                return name.Replace("inline-size", vertical ? "height" : "width", StringComparison.Ordinal);
            case "block-size" or "min-block-size" or "max-block-size":
                return name.Replace("block-size", vertical ? "width" : "height", StringComparison.Ordinal);
            case "border-start-start-radius" or "border-start-end-radius" or "border-end-start-radius" or "border-end-end-radius":
                string[] part = name.Split('-');
                int a = Side("block-" + part[1]), b = Side("inline-" + part[2]);
                (int v, int h) = a is 0 or 2 ? (a, b) : (b, a);
                return $"border-{Physical[v]}-{Physical[h]}-radius";
        }

        foreach (string side in (string[])["block-start", "block-end", "inline-start", "inline-end"])
        {
            if (name.StartsWith("inset-" + side, StringComparison.Ordinal))
            {
                return Physical[Side(side)];
            }

            int at = name.IndexOf("-" + side, StringComparison.Ordinal);
            if (at > 0)
            {
                return name[..at] + "-" + Physical[Side(side)] + name[(at + side.Length + 1)..];
            }
        }

        return name;
    }
}
