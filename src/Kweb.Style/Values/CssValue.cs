using System.Collections.Immutable;
using System.Globalization;
using System.Text;

namespace Kweb.Style;

/// <summary>Number formatting shared by all serializers.</summary>
internal static class CssFormat
{
    /// <summary>At most six significant decimals, never exponent notation, no negative zero.</summary>
    public static string Number(double v)
    {
        if (double.IsNaN(v))
        {
            return "NaN";
        }

        if (double.IsInfinity(v))
        {
            return v > 0 ? "infinity" : "-infinity";
        }

        if (v == 0)
        {
            return "0";
        }

        int digits = Math.Clamp(5 - (int)Math.Floor(Math.Log10(Math.Abs(v))), 0, 15);
        double r = Math.Round(v, Math.Min(digits, 6), MidpointRounding.AwayFromZero);
        return r == 0 ? "0" : r.ToString("0.######", CultureInfo.InvariantCulture);
    }

    public static string String(string s)
    {
        var b = new StringBuilder("\"");
        foreach (char c in s)
        {
            if (c is '"' or '\\')
            {
                b.Append('\\').Append(c);
            }
            else if (c < 0x20 || c == 0x7f)
            {
                b.Append('\\').Append(((int)c).ToString("x", CultureInfo.InvariantCulture)).Append(' ');
            }
            else
            {
                b.Append(c);
            }
        }

        return b.Append('"').ToString();
    }

    public static string Ident(string s)
    {
        var b = new StringBuilder();
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            bool digitStart = char.IsAsciiDigit(c) && (i == 0 || (i == 1 && s[0] == '-'));
            if (digitStart || c < 0x20 || c == 0x7f)
            {
                b.Append('\\').Append(((int)c).ToString("x", CultureInfo.InvariantCulture)).Append(' ');
            }
            else if (char.IsAsciiLetterOrDigit(c) || c is '-' or '_' || c >= 0x80)
            {
                b.Append(c);
            }
            else
            {
                b.Append('\\').Append(c);
            }
        }

        return b.ToString();
    }
}

/// <summary>A typed, immutable CSS value. Equality is equality of the serialization.</summary>
public abstract class CssValue : IEquatable<CssValue>
{
    private string? _text;

    private protected CssValue()
    {
    }

    /// <summary>The CSSOM serialization.</summary>
    public string Text => _text ??= Serialize();

    private protected abstract string Serialize();

    /// <inheritdoc/>
    public override string ToString() => Text;

    /// <inheritdoc/>
    public bool Equals(CssValue? other) => ReferenceEquals(this, other) || (other is not null && GetType() == other.GetType() && Text == other.Text);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as CssValue);

    /// <inheritdoc/>
    public override int GetHashCode() => string.GetHashCode(Text, StringComparison.Ordinal);
}

/// <summary>A keyword (lower case).</summary>
public sealed class CssKeyword(string name) : CssValue
{
    /// <summary>The keyword.</summary>
    public string Name { get; } = name;

    private protected override string Serialize() => Name;
}

/// <summary>A case-preserving identifier (custom-ident, dashed-ident).</summary>
public sealed class CssIdent(string name) : CssValue
{
    /// <summary>The identifier.</summary>
    public string Name { get; } = name;

    private protected override string Serialize() => CssFormat.Ident(Name);
}

/// <summary>A number.</summary>
public sealed class CssNumber(double value) : CssValue
{
    /// <summary>The number.</summary>
    public double Value { get; } = value;

    private protected override string Serialize() => CssFormat.Number(Value);
}

/// <summary>An integer.</summary>
public sealed class CssInteger(long value) : CssValue
{
    /// <summary>The integer.</summary>
    public long Value { get; } = value;

    private protected override string Serialize() => Value.ToString(CultureInfo.InvariantCulture);
}

/// <summary>A percentage.</summary>
public sealed class CssPercentage(double value) : CssValue
{
    /// <summary>The percentage (50 for 50%).</summary>
    public double Value { get; } = value;

    private protected override string Serialize() => CssFormat.Number(Value) + "%";
}

/// <summary>A number with a unit.</summary>
public abstract class CssDimension : CssValue
{
    private protected CssDimension(double value, string unit)
    {
        Value = value;
        Unit = unit;
    }

    /// <summary>The numeric part.</summary>
    public double Value { get; }

    /// <summary>The lower-case unit.</summary>
    public string Unit { get; }

    private protected override string Serialize() => CssFormat.Number(Value) + Unit;
}

/// <summary>A length; computed values use <c>px</c>.</summary>
public sealed class CssLength(double value, string unit = "px") : CssDimension(value, unit);

/// <summary>An angle.</summary>
public sealed class CssAngle(double value, string unit = "deg") : CssDimension(value, unit);

/// <summary>A time.</summary>
public sealed class CssTime(double value, string unit = "s") : CssDimension(value, unit);

/// <summary>A resolution.</summary>
public sealed class CssResolution(double value, string unit = "dppx") : CssDimension(value, unit);

/// <summary>A flexible length (<c>fr</c>).</summary>
public sealed class CssFlex(double value) : CssDimension(value, "fr");

/// <summary>A string.</summary>
public sealed class CssString(string value) : CssValue
{
    /// <summary>The unescaped value.</summary>
    public string Value { get; } = value;

    private protected override string Serialize() => CssFormat.String(Value);
}

/// <summary>An image reference.</summary>
public abstract class CssImage : CssValue
{
    private protected CssImage()
    {
    }
}

/// <summary><c>url()</c>.</summary>
public sealed class CssUrl(string url) : CssImage
{
    /// <summary>The URL text.</summary>
    public string Url { get; } = url;

    private protected override string Serialize() => "url(" + CssFormat.String(Url) + ")";
}

/// <summary>A gradient as a parsed tree.</summary>
public sealed class CssGradient : CssImage
{
    internal CssGradient(string function, CssValue? configuration, ImmutableArray<CssGradientStop> stops)
    {
        Function = function;
        Configuration = configuration;
        Stops = stops;
    }

    /// <summary>For example <c>repeating-linear-gradient</c>.</summary>
    public string Function { get; }

    /// <summary>Direction, shape or interpolation before the first comma.</summary>
    public CssValue? Configuration { get; }

    /// <summary>Colour stops and hints.</summary>
    public ImmutableArray<CssGradientStop> Stops { get; }

    private protected override string Serialize() =>
        Function + "(" + (Configuration is null ? string.Empty : Configuration.Text + ", ") + string.Join(", ", Stops) + ")";
}

/// <summary>A colour stop (with colour) or an interpolation hint (position only).</summary>
/// <param name="Color">The colour, or null for a hint.</param>
/// <param name="Positions">Zero to two positions.</param>
public sealed record CssGradientStop(CssValue? Color, ImmutableArray<CssValue> Positions)
{
    /// <inheritdoc/>
    public override string ToString() => string.Join(" ", (Color is null ? Positions : Positions.Insert(0, Color)).Select(v => v.Text));
}

/// <summary>A function kept as a tree.</summary>
public sealed class CssFunctionValue(string name, CssValue? arguments) : CssValue
{
    /// <summary>Function name.</summary>
    public string Name { get; } = name;

    /// <summary>The arguments, or null.</summary>
    public CssValue? Arguments { get; } = arguments;

    private protected override string Serialize() => Name + "(" + Arguments?.Text + ")";
}

/// <summary>List separators.</summary>
public enum CssSeparator
{
    /// <summary>White space.</summary>
    Space,

    /// <summary>Comma.</summary>
    Comma,

    /// <summary>Slash.</summary>
    Slash,
}

/// <summary>A list of values.</summary>
public sealed class CssList(ImmutableArray<CssValue> items, CssSeparator separator) : CssValue
{
    /// <summary>The items.</summary>
    public ImmutableArray<CssValue> Items { get; } = items;

    /// <summary>The separator.</summary>
    public CssSeparator Separator { get; } = separator;

    private protected override string Serialize() =>
        string.Join(Separator switch { CssSeparator.Comma => ", ", CssSeparator.Slash => " / ", _ => " " }, Items.Select(i => i.Text));
}

/// <summary>Named grid lines <c>[a b]</c>.</summary>
public sealed class CssLineNames(ImmutableArray<string> names) : CssValue
{
    /// <summary>The names.</summary>
    public ImmutableArray<string> Names { get; } = names;

    private protected override string Serialize() => "[" + string.Join(" ", Names.Select(CssFormat.Ident)) + "]";
}

/// <summary>A parsed grid track list (line names and track sizes) for layout.</summary>
public sealed class CssTrackList(ImmutableArray<CssValue> items) : CssValue
{
    /// <summary>Line names, track sizes and repeat() functions in order.</summary>
    public ImmutableArray<CssValue> Items { get; } = items;

    private protected override string Serialize() => string.Join(" ", Items.Select(i => i.Text));
}

/// <summary>A font family.</summary>
public sealed class CssFontFamily(string name, bool generic) : CssValue
{
    /// <summary>The family name.</summary>
    public string Name { get; } = name;

    /// <summary>True for generic families such as <c>serif</c>.</summary>
    public bool IsGeneric { get; } = generic;

    // Blink quotes names that are not a single identifier.
    private protected override string Serialize() => IsGeneric || CssFormat.Ident(Name) == Name ? Name : CssFormat.String(Name);
}

/// <summary>A box or text shadow.</summary>
public sealed class CssShadow(CssValue? color, CssValue x, CssValue y, CssValue? blur, CssValue? spread, bool inset) : CssValue
{
    /// <summary>Colour.</summary>
    public CssValue? Color { get; } = color;

    /// <summary>Horizontal offset.</summary>
    public CssValue X { get; } = x;

    /// <summary>Vertical offset.</summary>
    public CssValue Y { get; } = y;

    /// <summary>Blur radius.</summary>
    public CssValue? Blur { get; } = blur;

    /// <summary>Spread distance (box shadows).</summary>
    public CssValue? Spread { get; } = spread;

    /// <summary>Inner shadow.</summary>
    public bool Inset { get; } = inset;

    private protected override string Serialize() =>
        string.Join(" ", new[] { Color?.Text, X.Text, Y.Text, Blur?.Text, Spread?.Text, Inset ? "inset" : null }.Where(s => s is not null));
}

/// <summary>An unparsed token stream: custom property values and values containing <c>var()</c>.</summary>
public sealed class CssUnparsed : CssValue
{
    internal CssUnparsed(ImmutableArray<Kweb.Syntax.Css.CssComponentValue> tokens, string text)
    {
        Tokens = tokens;
        Source = text;
    }

    internal ImmutableArray<Kweb.Syntax.Css.CssComponentValue> Tokens { get; }

    /// <summary>The source text.</summary>
    public string Source { get; }

    private protected override string Serialize() => Source;
}
