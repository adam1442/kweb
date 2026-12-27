using System.Collections.Immutable;

namespace Kweb.Syntax.Css;

/// <summary>Token types of CSS Syntax Module Level 3 (the 2021 candidate recommendation, which still has match, column and unicode-range tokens).</summary>
public enum CssTokenKind
{
    Ident,
    Function,
    AtKeyword,
    Hash,
    QuotedString,
    BadString,
    Url,
    BadUrl,
    Delim,
    Number,
    Percentage,
    Dimension,
    UnicodeRange,
    Whitespace,
    Cdo,
    Cdc,
    Colon,
    Semicolon,
    Comma,
    LeftBracket,
    RightBracket,
    LeftParen,
    RightParen,
    LeftBrace,
    RightBrace,
    IncludeMatch,
    DashMatch,
    PrefixMatch,
    SuffixMatch,
    SubstringMatch,
    Column,
    Eof,
}

/// <summary>A node of the component-value tree: a preserved token, a simple block or a function.</summary>
public abstract class CssComponentValue
{
    private protected CssComponentValue(TextSpan span) => Span = span;

    /// <summary>The source range of this value (for blocks and functions including the brackets).</summary>
    public TextSpan Span { get; }
}

/// <summary>One CSS token. Leaf component values are tokens themselves.</summary>
public sealed class CssToken : CssComponentValue
{
    internal CssToken(CssTokenKind kind, TextSpan span, string value = "")
        : base(span)
    {
        Kind = kind;
        Value = value;
    }

    public CssTokenKind Kind { get; }

    /// <summary>Ident/function/at-keyword/hash/string/url name or value (unescaped), dimension unit, or the single character of a delim token.</summary>
    public string Value { get; }

    /// <summary>Numeric value of number, percentage and dimension tokens.</summary>
    public double Number { get; internal set; }

    /// <summary>True when the numeric type flag is "integer".</summary>
    public bool IsInteger { get; internal set; }

    /// <summary>True when the numeric representation starts with an explicit sign.</summary>
    public bool HasSign { get; internal set; }

    /// <summary>Length in UTF-16 units of the numeric representation at the start of <see cref="CssComponentValue.Span"/>.</summary>
    public int NumberLength { get; internal set; }

    /// <summary>True for hash tokens whose type flag is "id".</summary>
    public bool IsIdHash { get; internal set; }

    /// <summary>True for string and url tokens that ended at the end of input instead of at their closing delimiter.</summary>
    public bool IsUnterminated { get; internal set; }

    public int RangeStart { get; internal set; }

    public int RangeEnd { get; internal set; }

    /// <summary>The delimiter for <see cref="CssTokenKind.Delim"/> tokens, otherwise U+0000.</summary>
    public char DelimChar => Kind == CssTokenKind.Delim && Value.Length == 1 ? Value[0] : '\0';

    public bool IsDelim(char c) => Kind == CssTokenKind.Delim && Value.Length == 1 && Value[0] == c;

    public bool IsIdent(string lowerAsciiName) => Kind == CssTokenKind.Ident && string.Equals(Value, lowerAsciiName, StringComparison.OrdinalIgnoreCase);

    /// <summary>The numeric part of the source text, e.g. <c>+1.5e3</c> for the dimension <c>+1.5e3px</c>.</summary>
    public string Representation(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.Substring(Span.Start, NumberLength);
    }

    public override string ToString() => $"{Kind} {Value}".TrimEnd();
}

/// <summary>A <c>{}</c>, <c>[]</c> or <c>()</c> block.</summary>
public sealed class CssSimpleBlock : CssComponentValue
{
    internal CssSimpleBlock(TextSpan span, CssTokenKind opener, ImmutableArray<CssComponentValue> value, bool closed)
        : base(span)
    {
        Opener = opener;
        Value = value;
        IsClosed = closed;
    }

    /// <summary><see cref="CssTokenKind.LeftBrace"/>, <see cref="CssTokenKind.LeftBracket"/> or <see cref="CssTokenKind.LeftParen"/>.</summary>
    public CssTokenKind Opener { get; }

    public ImmutableArray<CssComponentValue> Value { get; }

    /// <summary>False when the input ended before the closing bracket.</summary>
    public bool IsClosed { get; }
}

/// <summary>A function: name token, arguments and closing parenthesis.</summary>
public sealed class CssFunction : CssComponentValue
{
    internal CssFunction(TextSpan span, string name, ImmutableArray<CssComponentValue> value, bool closed)
        : base(span)
    {
        Name = name;
        Value = value;
        IsClosed = closed;
    }

    public string Name { get; }

    public ImmutableArray<CssComponentValue> Value { get; }

    public bool IsClosed { get; }
}
